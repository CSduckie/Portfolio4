"""Revise only suitcase hinge, retaining every closed exterior vertex."""
import bpy, json, math, hashlib
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
OLD=BASE/'SuitcasePacking_20261027'
OUT=BASE/'SuitcaseSideHinge_20261027'

def run():
    assert Path(bpy.data.filepath).resolve()==(OLD/'MirrorOfLife_Adult_Packing.blend').resolve()
    assert not bpy.data.is_dirty and not bpy.app.is_job_running('RENDER')
    source=OUT/'MirrorOfLife_Adult_SideHinge.blend'
    assert not source.exists()
    (OUT/'QA').mkdir(parents=True,exist_ok=True);(OUT/'Previews').mkdir(exist_ok=True)
    s=bpy.context.scene;p=s.objects['Suitcase_LidPivot'];s.frame_set(1)
    assert max(abs(v) for v in p.rotation_euler)<1e-6
    snap={'__name__':'snapshot'}
    exec(compile((BASE/'ViewfinderStyle_20261027/25_style_adult.py').read_text(),'snapshot','exec'),snap)
    before=snap['snapshot'](s)
    (OUT/'QA/Source_Before.json').write_text(json.dumps(before,indent=2))
    names=['Suitcase_Lid','Suitcase_LidInterior']
    old_world={n:[s.objects[n].matrix_world@v.co for v in s.objects[n].data.vertices] for n in names}
    old=p.location.copy();new=Vector((-.28,.006313620135188103,.48736427))
    bpy.ops.wm.save_as_mainfile(filepath=str(source))
    p.animation_data_clear();p.rotation_euler=(0,0,0);p.location=new
    for name in names:
        o=s.objects[name]
        for v in o.data.vertices:v.co+=old-new
        o.data.update()
    # Turn the existing three metal knuckles to the long seam; retain materials.
    hinge=s.objects['Suitcase_Hinge'];turn=Matrix.Rotation(-math.pi/2,3,'Y')
    for v in hinge.data.vertices:
        q=v.co-old
        if q.x<-.06:q.x-=.10
        elif q.x>.06:q.x+=.10
        v.co=new+turn@q
    hinge.data.update();bpy.context.view_layer.update()
    error=max((s.objects[n].matrix_world@v.co-old_world[n][i]).length for n in names for i,v in enumerate(s.objects[n].data.vertices))
    assert error<2e-6,error
    cfg=json.loads((OLD/'Rig_Config.json').read_text())
    cfg.update(sourceBlend=str(source),sourceBaseline=str(OLD/'MirrorOfLife_Adult_Packing.blend'),
        hingeRaw=list(new),hingeAxisRaw='Z',openRadians=math.radians(-110),openDegreesBlender=-110,
        revision='long-side-hinge',hingeSide='raw negative X long edge, opposite side carry handle',
        hingeClearanceCorrectionRawZ=0,hingeClearanceNote='Raw X=-.28 clears the original wrapped strap while retaining closed appearance.')
    (OUT/'Rig_Config.json').write_text(json.dumps(cfg,indent=2),encoding='utf-8')
    prov=json.loads((OLD/'QA/Exterior_Provenance.json').read_text())
    for n in names:prov[n]['offsetRaw']=list(new)
    (OUT/'QA/Exterior_Provenance.json').write_text(json.dumps(prov,indent=2))
    after=snap['snapshot'](s);allow=set(names+['Suitcase_LidPivot','Suitcase_Hinge']);changes=[]
    for n,r in before.items():
        if n in allow:continue
        if r!=after[n]:changes.append(n)
    report={'pass':not changes,'closedLidVertexWorldErrorMetres':error,'preservedObjects':len(before)-len(allow),
        'changedWhitelist':sorted(allow),'unexpectedChanges':changes,'objectCount':len(s.objects),
        'hinge':list(new),'axis':'Z','openDegrees':-110}
    assert not changes,changes
    (OUT/'QA/Source_Isolation_QA.json').write_text(json.dumps(report,indent=2))
    bpy.ops.wm.save_as_mainfile(filepath=str(source));print(json.dumps(report))

if __name__=='__main__':run()
