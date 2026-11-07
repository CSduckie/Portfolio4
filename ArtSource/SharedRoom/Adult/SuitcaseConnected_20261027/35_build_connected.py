"""Split the existing telescopic handle without changing its extended shape."""
import bpy, json, math, hashlib
from pathlib import Path
from mathutils import Matrix

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
OLD=BASE/'SuitcaseSideHinge_20261027'
OUT=BASE/'SuitcaseConnected_20261027'

def run(resume=False):
    assert not bpy.app.is_job_running('RENDER')
    source=OUT/'MirrorOfLife_Adult_Connected.blend'
    assert Path(bpy.data.filepath).resolve()==(source if resume else OLD/'MirrorOfLife_Adult_SideHinge.blend').resolve(),bpy.data.filepath
    assert 'Suitcase_HandleSlide' not in bpy.data.objects
    (OUT/'QA').mkdir(exist_ok=True);(OUT/'Previews').mkdir(exist_ok=True)
    # Preserve the current live state, including a user-scrubbed animation frame.
    if not resume:
        assert not source.exists()
        bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'QA/Live_Before.blend'),copy=True)
    s=bpy.context.scene;s.frame_set(1)
    snap={'__name__':'snapshot'}
    exec(compile((BASE/'ViewfinderStyle_20261027/25_style_adult.py').read_text(encoding='utf8'),'snapshot','exec'),snap)
    if not resume:
        (OUT/'QA/Source_Before.json').write_text(json.dumps(snap['snapshot'](s),indent=2),encoding='utf8')
        frozen={str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in OLD.rglob('*') if p.is_file()}
        (OUT/'QA/Previous_Package_FrozenInputs.json').write_text(json.dumps(frozen,indent=2),encoding='utf8')
        bpy.ops.wm.save_as_mainfile(filepath=str(source))
    body=s.objects['Suitcase_Body'];assembly=s.objects['Suitcase_Assembly']
    assert max(abs(body.matrix_local[i][j]-(1 if i==j else 0)) for i in range(4) for j in range(4))<1e-6
    comps=json.loads((OUT/'QA/Connected_Components_Before.json').read_text())['Suitcase_Body']['parts']
    moving={v for p in comps if p['part'] in (60,63,65,66) for v in p['vertices']}
    assert len(moving)==96
    data=body.data
    builders={'__name__':'builders'}
    exec(compile((BASE/'SuitcasePacking_20261027/29_build_openable_suitcase.py').read_text(encoding='utf8'),'builders','exec'),builders)
    Build=builders['Build'];fixed=Build(data,list(data.materials));slide=Build(data,list(data.materials))
    for poly in data.polygons:
        flags=[v in moving for v in poly.vertices]
        assert all(flags) or not any(flags),'Handle split crosses a face'
        (slide if all(flags) else fixed).original(poly)
    handle_root=bpy.data.objects.new('Suitcase_HandleSlide',None);s.collection.objects.link(handle_root)
    handle_root.parent=assembly;handle_root.matrix_parent_inverse=Matrix.Identity(4);handle_root.matrix_basis=Matrix.Identity(4)
    handle_root['motion_axis']='local Z';handle_root['retract_distance_raw']=.22770
    fixed_obj,fixed_rec=fixed.object('__Temporary_FixedBody',assembly)
    handle_obj,handle_rec=slide.object('Suitcase_TelescopicHandle',handle_root)
    handle_obj.matrix_local=body.matrix_local.copy()
    body.data=fixed_obj.data;bpy.data.objects.remove(fixed_obj,do_unlink=True)
    body.data.name='Suitcase_Body_Connected_Mesh'
    prov=json.loads((OLD/'QA/Exterior_Provenance.json').read_text())
    previous=prov['Suitcase_Body']
    for name,rec in [('Suitcase_Body',fixed_rec),('Suitcase_TelescopicHandle',handle_rec)]:
        mapping={int(k):v for k,v in rec['sourceVertexMap'].items()}
        rec['sourceFacesRetained']=[previous['sourceFacesRetained'][i] for i in rec['sourceFacesRetained']]
        rec['sourceVertexMap']={k:mapping[v] for k,v in previous['sourceVertexMap'].items() if v in mapping}
        rec['offsetRaw']=[0,0,0];prov[name]=rec
    (OUT/'QA/Exterior_Provenance.json').write_text(json.dumps(prov,indent=2),encoding='utf8')
    cfg=json.loads((OLD/'Rig_Config.json').read_text())
    cfg.update(sourceBlend=str(source),sourceBaseline=str(OLD/'MirrorOfLife_Adult_SideHinge.blend'),revision='connected-hinge-retracting-handle',handleSlide='Suitcase_HandleSlide',handleMesh='Suitcase_TelescopicHandle',handleAxisRaw='Z',handleExtendedLocalRaw=[0,0,0],handleRetractedLocalRaw=[0,0,-.22770],handleRetractDistanceRaw=.22770,handleDurationSeconds=.25,handleFrames=[0,6],lidHinge='Suitcase_LidHinge')
    cfg['newSourceNames']+=['Suitcase_HandleSlide','Suitcase_TelescopicHandle','Suitcase_LidHinge']
    (OUT/'Rig_Config.json').write_text(json.dumps(cfg,indent=2),encoding='utf8')
    bpy.context.view_layer.update()
    checks={'movingVertices':len(moving),'movingPolygons':len(handle_obj.data.polygons),'fixedPolygons':len(body.data.polygons),'extendedVertexError':max((data.vertices[old].co-handle_obj.data.vertices[new].co).length for old,new in slide.mapping.items()),'rawRetractDelta':[0,0,-.22770],'worldRetractDistance':.22770*.8347827196121216,'gripRetractedTopRawZ':1.149999976158142-.22770,'housingTopRawZ':.8748587965965271}
    assert checks['extendedVertexError']<1e-7
    (OUT/'QA/Handle_Split_QA.json').write_text(json.dumps(checks,indent=2),encoding='utf8')
    bpy.ops.wm.save_as_mainfile(filepath=str(source))
    print(json.dumps(checks))

if __name__=='__main__':run()
