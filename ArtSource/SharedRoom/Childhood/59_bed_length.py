"""Lengthen the whole existing bed, preserving headboard, width and height."""
import bpy,json
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
OUT=Path('E:/Portfolio4/Documentation/Verification/ChildhoodBedLength370_20261021')
TAG='MOL_BedLength59_Report'

def bounds(o):
    points=[x.matrix_world@v.co for x in [o,*o.children_recursive] if x.type=='MESH' for v in x.data.vertices]
    lo=[min(p[i] for p in points) for i in range(3)];hi=[max(p[i] for p in points) for i in range(3)]
    return {'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}

def run():
    s=bpy.context.scene
    assert s.name=='MOL_ChildhoodBedroom' and s.frame_current==1
    assert bpy.data.texts.get(TAG) is None
    assert Path(bpy.data.filepath).resolve()==(BASE/'MirrorOfLife_ChildhoodRoom.blend').resolve()
    bed=s.objects['Bed_Main'];before=bounds(bed)
    assert abs(before['size'][1]-3.4)<.001
    delta=3.7-before['size'][1]
    factor=3.7/before['size'][1]
    rugs=[o for o in s.objects['MOL_SharedRoom_Root'].children if o.name.startswith('Child_Rug_')]
    assert len(rugs)==6
    allowed={bed.name,*[o.name for o in rugs]}
    matrices={o.name:o.matrix_world.copy() for o in s.objects}
    actions=sorted(a.name for a in bpy.data.actions)
    oldgap=before['min'][1]-bounds(s.objects['Child_Rug_Base'])['max'][1]
    backup=BASE/'MirrorOfLife_ChildhoodRoom_PreBedLength59.blend'
    assert not backup.exists()
    bpy.ops.wm.save_as_mainfile(filepath=str(backup),copy=True)
    pivot=Vector((0,before['max'][1],0))
    bed.matrix_world=Matrix.Translation(pivot)@Matrix.Diagonal((1,factor,1,1))@Matrix.Translation(-pivot)@matrices[bed.name]
    for rug in rugs:rug.matrix_world=Matrix.Translation((0,-delta,0))@matrices[rug.name]
    bpy.context.view_layer.update()
    after=bounds(bed);rug=bounds(s.objects['Child_Rug_Base'])
    assert abs(after['size'][1]-3.7)<1e-5
    assert abs(after['max'][1]-before['max'][1])<1e-5
    for axis in (0,2):
        assert abs(after['min'][axis]-before['min'][axis])<1e-6
        assert abs(after['max'][axis]-before['max'][axis])<1e-6
    assert abs((after['min'][1]-rug['max'][1])-oldgap)<1e-5
    assert after['min'][1]>2.0 and rug['min'][1]>.3
    assert actions==sorted(a.name for a in bpy.data.actions)
    assert set(matrices)==set(o.name for o in s.objects)
    for o in s.objects:
        if o.name not in allowed:assert o.matrix_world==matrices[o.name],o.name
    result={'success':True,'before':before,'after':after,'lengthDelta':delta,'lengthFactor':factor,'rugBoundsAfter':rug,'bedFootToRugGap':oldgap,'changedRoots':{n:{'beforeWorldBlender':[list(r) for r in matrices[n]],'afterWorldBlender':[list(r) for r in s.objects[n].matrix_world]} for n in sorted(allowed)},'sourceObjects':len(s.objects),'actionsUnchanged':len(actions),'allOtherObjectWorldMatricesUnchanged':True,'backup':str(backup)}
    OUT.mkdir(parents=True,exist_ok=True)
    (OUT/'Source_BedLength.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    txt=bpy.data.texts.new(TAG);txt.write(json.dumps(result,indent=2))
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ChildhoodRoom.blend'))
    return result

def export():
    scope={'__name__':'bed_length_export'}
    exec(compile((BASE/'34_export_full_room_unity.py').read_text(encoding='utf-8'),'bed_length_export','exec'),scope)
    scope['run']()
