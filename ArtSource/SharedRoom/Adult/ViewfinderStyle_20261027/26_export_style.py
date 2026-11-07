"""Export independent rev8; preserve rev7 animated and pickup files byte-for-byte."""
import bpy,json,hashlib,shutil
from pathlib import Path
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
ROOT=BASE/'ViewfinderStyle_20261027';OLD=BASE/'BedOrientation_20261026/UnityExport';OUT=ROOT/'UnityExport'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run():
    s=bpy.context.scene;assert s.name=='MOL_AdultOffice' and s.get('adult_room_version')==8
    assert not bpy.app.is_job_running('RENDER')
    assert not OUT.exists(),'Do not overwrite a delivered package'
    frozen={p.relative_to(OLD).as_posix():sha(p) for p in OLD.rglob('*') if p.is_file()}
    shutil.copytree(OLD,OUT)
    ns={'__name__':'export_helpers'};exec(compile((BASE/'06_export_room.py').read_text(encoding='utf-8'),'helpers','exec'),ns)
    H=ns['H'];Scratch=ns['Scratch'];bounds=ns['bounds'];transform=ns['transform']
    hidden={o.name:(o.hide_get(),o.hide_viewport) for o in s.objects}
    for o in s.objects:o.hide_viewport=False;o.hide_set(False)
    bpy.context.view_layer.update()
    branches=[o for o in s.objects if o.get('adult_motion') or o.get('adult_pickup')]
    excluded={o for r in branches for o in [r,*r.children_recursive]}|{o for o in s.objects if o.get('adult_export_exclude')}
    included={o for o in s.objects if o.type in {'MESH','EMPTY'} and o not in excluded};root=s.objects['MOL_AdultRoom_Root'];included.add(root)
    cached={o:bounds([o]) for o in included};layout=json.loads((OLD/'Room_Layout.json').read_text(encoding='utf-8'));oldlayout=json.loads((OLD/'Room_Layout.json').read_text(encoding='utf-8'))
    layout['revision']=8;layout['sourceBlend']=str(ROOT/'MirrorOfLife_Adult_Viewfinder.blend');layout['objects']=[]
    slots=[];scratch=Scratch(s)
    try:
        asset=scratch.empty('AssetRoot');copies={root:asset}
        for o in sorted(included-{root},key=lambda o:(H['source_depth'](o),o.name)):
            p=o.parent
            while p is not None and p not in copies:p=p.parent
            local=p.matrix_world.inverted()@o.matrix_world if p else o.matrix_world.copy()
            c=scratch.clone(o,copies.get(p,asset),local);copies[o]=c;c['source_object_name']=o.name
            path=H['relative_path'](c,asset)
            layout['objects'].append({'sourceName':o.name,'exportName':c.name,'exportPath':path,'type':o.type,'defaultVisible':True,'collider':ns['collision'](o),'boundsUnity':cached[o],**transform(o.matrix_world)})
            if c.type=='MESH':slots.append({'sourceName':o.name,'exportPath':path,'materialSlots':[m.name if m else None for m in c.data.materials],'usedSlotIndices':sorted(set(p.material_index for p in c.data.polygons))})
        scratch.export(OUT/layout['staticModel'],False)
    finally:scratch.close()
    layout['previousRevisionChange']=oldlayout.get('currentRevisionChange')
    if layout['previousRevisionChange']:layout['previousRevisionChange']['report']='../../BedOrientation_20261026/Changes.json'
    layout['currentRevisionChange']={'baseRevision':7,'report':'../Changes.json','changedFiles':['Models/AdultRoom_Static.fbx','Room_Layout.json','Materials.json'],'functionalPolicy':'All revision7 functional, room/mirror, furniture, motion and pickup transforms and references remain unchanged. Only static visual refinement and Adult-scoped materials.','newSourceNames':['Adult_VF_WorkDeskPad'],'rendererMaterialSlots':'../Renderer_MaterialSlots.json','materialScope':'Create Adult-only material instances; never recolor a shared material used by other levels.'}
    if 'templateInheritance' in layout:
        layout['templateInheritance']['preserveMeshUvModifiersMaterials']=False
        layout['templateInheritance']['revision8Exception']='Source mesh vertices/UV and shell geometry retained. Adult-only material recolor; furniture bevel segments refined; Bed_Main material slot partition changed; new desk pad. Template source and other levels untouched.'
    materials={m for o in s.objects if o.type=='MESH' for m in o.data.materials if m}
    (OUT/'Materials.json').write_text(json.dumps({'schemaVersion':1,'revision':8,'scope':'Adult-only scene instances','materials':[ns['material_record'](m) for m in sorted(materials,key=lambda m:m.name)]},ensure_ascii=False,indent=2),encoding='utf-8')
    (OUT/'Room_Layout.json').write_text(json.dumps(layout,ensure_ascii=False,indent=2),encoding='utf-8')
    (ROOT/'Renderer_MaterialSlots.json').write_text(json.dumps({'model':layout['staticModel'],'note':'Use these per-renderer ordered slots; Materials.json is a name-indexed global palette, not slot order. Copied pickup/animation FBX retain original slot names; update their material instances by name. NotebookPatch retains its six-slot semantics.','renderers':slots},indent=2),encoding='utf-8')
    oldmap={o['sourceName']:o for o in oldlayout['objects']};newmap={o['sourceName']:o for o in layout['objects']}
    assert set(oldmap).issubset(newmap)
    for name in oldmap:
        assert oldmap[name]['exportPath']==newmap[name]['exportPath'],name
        assert oldmap[name]['collider']==newmap[name]['collider'],name
    unchanged=[p for p in frozen if p not in ['Models/AdultRoom_Static.fbx','Room_Layout.json','Materials.json']]
    assert len(unchanged)==8 and all(sha(OUT/p)==frozen[p] for p in unchanged)
    assert all(sha(OLD/p)==h for p,h in frozen.items())
    for name,(hv,hvp) in hidden.items():s.objects[name].hide_viewport=hvp;s.objects[name].hide_set(hv)
    # Source topology/UV and all original transforms remain exact except preview cameras/lights.
    st={'__name__':'style_helpers'};exec(compile((ROOT/'25_style_adult.py').read_text(encoding='utf-8'),'style','exec'),st)
    before=json.loads((ROOT/'QA/Source_Before.json').read_text(encoding='utf-8'));after=st['snapshot'](s)
    errors=[];maxerr=0;rawmesh=0
    for name,b in before.items():
        a=after[name]
        if b['type'] not in ('LIGHT','CAMERA'):
            err=max(abs(a['world'][i][j]-b['world'][i][j]) for i in range(4) for j in range(4));maxerr=max(maxerr,err)
            if err>1e-6:errors.append(name+' world')
        if a['parent']!=b['parent']:errors.append(name+' parent')
        if 'meshHash' in b:
            rawmesh+=1
            if a['meshHash']!=b['meshHash']:errors.append(name+' source mesh/UV')
    assert not errors,errors
    fs=json.loads((ROOT/'QA/FrozenSource.json').read_text(encoding='utf-8'));assert sha(Path(fs['path']))==fs['sha256']
    report={'status':'PASS','revision':8,'staticNodes':len(layout['objects']),'staticMeshes':len(slots),'materialCount':len(materials),'unchangedOriginalPaths':len(oldmap),'sourceObjects':len(s.objects),'originalSourceObjects':len(before),'sourceRawMeshesAndUVUnchanged':rawmesh,'originalNonPreviewWorldMatrixMaxError':maxerr,'unchangedFiles':unchanged,'frozenRev7':frozen,'packageFiles':{p.relative_to(OUT).as_posix():sha(p) for p in OUT.rglob('*') if p.is_file()},'newSourceObjects':list(set(after)-set(before))}
    (ROOT/'QA/Export_Source_QA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    changes=json.loads((ROOT/'Changes.json').read_text(encoding='utf-8'))
    changednames=set(changes['beveledObjects'])|set(changes['newObjects'])|{'Bed_Main'}
    (ROOT/'Geometry_Changes.json').write_text(json.dumps({'note':'Bevels evaluated at export. Raw original vertices and UV unchanged. Bed_Main adds cloth material partition only. All original collider kinds and transforms retained.','objects':[{'sourceName':n,'oldBoundsUnity':oldmap[n]['boundsUnity'] if n in oldmap else None,'newBoundsUnity':newmap[n]['boundsUnity'],'exportPath':newmap[n]['exportPath'],'reason':'new desk pad' if n in changes['newObjects'] else 'cloth material partition only' if n=='Bed_Main' else 'bevel segments 1 to 2'} for n in sorted(changednames)]},indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'MirrorOfLife_Adult_Viewfinder.blend'))
    print(json.dumps({k:report[k] for k in ['status','staticNodes','staticMeshes','materialCount','unchangedOriginalPaths','originalNonPreviewWorldMatrixMaxError','newSourceObjects']}))
if __name__=='__main__':run()
