"""Offline additive application QA; frozen source files are never saved."""
import bpy,json,hashlib,runpy
from pathlib import Path
from mathutils import Matrix,Vector
from mathutils.bvhtree import BVHTree

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom');OUT=BASE/'Curtains_20261029'
source_audit=json.loads((OUT/'Source_Audit.json').read_text(encoding='utf-8'))
module=runpy.run_path(str(OUT/'13_add_curtains.py'))
cache=json.loads((OUT/'Curtain_Donor_Cache.json').read_text(encoding='utf-8'))
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
sources={k:Path(v['source']) for k,v in source_audit.items() if isinstance(v,dict)}
frozen={k:sha(v) for k,v in sources.items()}

def snapshot(scene):
    result={}
    for o in scene.objects:
        d={'type':o.type,'data':o.data.name if o.data else None,'parent':o.parent.name if o.parent else None,
           'world':[list(r) for r in o.matrix_world],'props':{k:str(v) for k,v in o.items()},
           'visibility':[o.hide_render,o.hide_viewport,o.hide_get()],
           'modifiers':[(m.name,m.type) for m in o.modifiers]}
        if o.type=='MESH':
            d.update(vertices=[list(v.co) for v in o.data.vertices],
                     faces=[(list(p.vertices),p.material_index,p.use_smooth) for p in o.data.polygons],
                     slots=[m.name if m else None for m in o.data.materials],
                     uv={u.name:[list(x.uv) for x in u.data] for u in o.data.uv_layers})
        result[o.name]=hashlib.sha256(json.dumps(d,sort_keys=True).encode()).hexdigest()
    return result

reports={}
for room,path in sources.items():
    bpy.ops.wm.open_mainfile(filepath=str(path));s=bpy.context.scene;s.frame_set(1);bpy.context.view_layer.update()
    before=snapshot(s)
    mats={m.name:(list(m.diffuse_color),module['_mat_parameters'](m)) for m in bpy.data.materials}
    r=module['apply'](s);after=snapshot(s);checks={}
    checks['allOriginalObjectsUnchanged']=all(after.get(n)==h for n,h in before.items())
    checks['allOriginalMaterialParametersUnchanged']=all(
        (list(bpy.data.materials[n].diffuse_color),module['_mat_parameters'](bpy.data.materials[n]))==v for n,v in mats.items())
    checks['expectedApplyOrPreserve']=r['status']==('APPLIED' if room in ('Adult','Template') else 'SKIP_EXISTING')
    if r['status']=='APPLIED':
        objects=[s.objects[n] for n in r['addedObjects'] if s.objects[n].type=='MESH']
        checks['exactlySixNewObjectsFiveMeshes']=len(set(after)-set(before))==6 and len(objects)==5
        checks['onlyRequestedPrefixAdded']=all(n.startswith(module['PREFIX']) for n in set(after)-set(before))
        checks['allNewMeshesVisibleAndNoncolliding']=all(o.visible_get() and not o.hide_render and o.get('unity_collider')=='none' and not o.animation_data for o in objects)
        checks['evaluatedDonorGeometryExact']=all(
            [list(v.co) for v in o.data.vertices]==next(c['vertices'] for c in cache['objects'] if c['sourceName']==o['curtain_donor_source']) and
            [list(p.vertices) for p in o.data.polygons]==next(c['faces'] for c in cache['objects'] if c['sourceName']==o['curtain_donor_source']) for o in objects)
        maxerr=0
        for o in objects:
            donor=next(c for c in cache['objects'] if c['sourceName']==o['curtain_donor_source'])
            expected=Matrix.Translation(r['windowDeltaBlender'])@Matrix(donor['worldMatrixBlender'])
            maxerr=max(maxerr,max(abs(o.matrix_world[i][j]-expected[i][j]) for i in range(4) for j in range(4)))
        checks['worldMatricesWithinMicrometre']=maxerr<1e-6
        win=module['_bounds'](s,s.objects['Window_Glass_Closed']);wc=(Vector(win['min'])+Vector(win['max']))*.5
        width=win['max'][1]-win['min'][1];height=win['max'][2]-win['min'][2]
        trees=[BVHTree.FromPolygons([o.matrix_world@v.co for v in o.data.vertices],[list(p.vertices) for p in o.data.polygons]) for o in objects]
        hitcount=0
        for yi in range(5):
            for zi in range(3):
                eye=Vector((-4.25,wc.y+width*(-.25+.125*yi),wc.z+height*(-.32+.32*zi)))
                hitcount+=sum(t.ray_cast(eye,Vector((-1,0,0)),1.5)[0] is not None for t in trees)
        checks['windowCentral50PercentUnobstructed15Rays']=hitcount==0
        again=module['apply'](s)
        checks['idempotentSecondApplyPreservesExisting']=again['status']=='SKIP_EXISTING' and len(s.objects)==len(after)
        r['worldMatrixMaximumError']=maxerr;r['centralWindowRayHits']=hitcount
    else:
        checks['noObjectsCreatedForExistingCurtains']=set(before)==set(after)
    reports[room]={'status':'PASS' if all(checks.values()) else 'FAIL','checks':checks,'apply':r}
    # Visual checks after immutable-state audit; these render-only edits are unsaved.
    if room in ('Adult','Template') and all(checks.values()):
        camdata=bpy.data.cameras.new('QA_CurtainCamera');cam=bpy.data.objects.new('QA_CurtainCamera',camdata);s.collection.objects.link(cam)
        eye=Vector((-1.65,3.75,2.10));target=Vector((-4.68,3.75,2.08))
        cam.matrix_world=Matrix.Translation(eye)@(target-eye).to_track_quat('-Z','Y').to_matrix().to_4x4();camdata.lens=23;s.camera=cam
        s.render.engine='CYCLES';s.cycles.samples=16;s.cycles.use_denoising=True
        s.render.resolution_x=1100;s.render.resolution_y=800;s.render.resolution_percentage=100
        s.render.image_settings.file_format='PNG';s.render.filepath=str(OUT/(room+'_Curtains_Preview.png'))
        bpy.ops.render.render(write_still=True)

report={'status':'PASS' if all(r['status']=='PASS' for r in reports.values()) else 'FAIL',
        'rooms':reports,'sourceFilesUnchanged':frozen=={k:sha(v) for k,v in sources.items()},
        'sourceSHA256':frozen,'scope':'Offline in-memory application and render; no source saves, no export, no Unity writes.'}
(OUT/'Apply_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'status':report['status'],'sourceFilesUnchanged':report['sourceFilesUnchanged'],'failed':{k:v for k,v in reports.items() if v['status']!='PASS'}},ensure_ascii=False))
assert report['status']=='PASS' and report['sourceFilesUnchanged']
