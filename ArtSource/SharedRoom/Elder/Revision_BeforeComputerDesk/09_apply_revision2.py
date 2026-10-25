"""User revision: reclining chair, wheelchair, and a 20% larger template desk."""
import bpy,sys,json,math,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder')
QA=Path('E:/Portfolio4/Documentation/Verification/ElderRoom_20261024/Revision2');QA.mkdir(exist_ok=True)
s=bpy.context.scene;assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==1
backup=BASE/'Revision_BeforeReclinerWheelchair';assert (backup/'MirrorOfLife_ElderRoom.blend').exists()
bpy.ops.wm.save_as_mainfile(filepath=str(backup/'MirrorOfLife_ElderRoom_Live.blend'),copy=True)
H={'__name__':'helpers'};exec(compile((BASE.parent/'Adult/10_template_rebase.py').read_text(encoding='utf-8'),'helpers','exec'),H)
bounds=H['bounds'];fingerprint=H['fingerprint']
s.frame_set(1);bpy.context.view_layer.update()
original={o.name:{'hashes':fingerprint(o),'matrixWorld':[list(r) for r in o.matrix_world]} for o in s.objects}
desk=s.objects['Desk_Main'];deskparts=[desk,*desk.children_recursive];old_desk=bounds(deskparts);top=s.objects['WritingDesk_Top'];old_top=bounds([top])
anchor=Vector((old_top['min'][0],old_top['max'][1],0))
delta=Matrix.Translation(anchor)@Matrix.Diagonal((1.2,1.2,1,1))@Matrix.Translation(-anchor)
desk.matrix_world=delta@desk.matrix_world
chair=s.objects['Chair_Desk'];chair.matrix_world=Matrix.Translation((.24,0,0))@chair.matrix_world
lamp=s.objects['Elder_FloorLamp_Root'];lamp.location.x+=.15
s.objects['Elder_TeaTable_Root'].location.y-=.7
for name in ['Elder_ReadingRug_Border','Elder_ReadingRug_Inner']:
 o=s.objects[name]
 o.matrix_world=Matrix.Translation((4.35,7.0,0))@Matrix.Diagonal((1,1.18,1,1))@Matrix.Translation((-4.25,-6.7,0))@o.matrix_world
old=s.objects['Elder_ReadingArmchair_Root'];removed=[o.name for o in [old,*old.children_recursive]]
for o in list(old.children_recursive):bpy.data.objects.remove(o,do_unlink=True)
bpy.data.objects.remove(old,do_unlink=True)
if str(BASE) not in sys.path:sys.path.insert(0,str(BASE))
import elder_common as C
module={'__name__':'mobility'};exec(compile((BASE/'08_mobility_furniture.py').read_text(encoding='utf-8'),'08_mobility_furniture.py','exec'),module)
result=module['build'](C,s.objects['MOL_ElderRoom_Root'])
bpy.context.view_layer.update()
report=json.loads((backup/'Verification/Template_Inheritance.json').read_text(encoding='utf-8'))
report['revision']=2;report['sourceBlend']=str(BASE/'MirrorOfLife_ElderRoom.blend')
report['authorizedTransformExceptions']={
 'userRequest':'老年房要有躺椅、轮椅、桌子大一些',
 'desk':{'root':'Desk_Main','sourceMeshes':[o.name for o in deskparts if o.type=='MESH'],'planeScale':[1.2,1.2],'heightScale':1,'fixedAnchorBlender':list(anchor),'deltaWorldBlender':[list(r) for r in delta],'preserveOriginalMeshUvModifierMaterial':True},
 'chair':{'sourceObject':'Chair_Desk','worldTranslationBlender':[.24,0,0],'preserveOriginalMeshUvModifierMaterial':True}}
for row in report['objects']:
 o=s.objects[row['finalName']];after=fingerprint(o);assert after==row['before']['hashes'],o.name
 row['after']={'hashes':after,'matrix':[list(r) for r in o.matrix_world],'matrixWorld':[list(r) for r in o.matrix_world],'boundsBlender':bounds([o])}
assert hashlib.sha256(Path(report['templateFile']).read_bytes()).hexdigest()==report['templateSHA256']
(QA/'Template_Inheritance.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
changes={'revision':2,'userRequest':report['authorizedTransformExceptions']['userRequest'],
 'previousVersionFolder':str(backup),'deskBeforeBoundsBlender':old_desk,'deskAfterBoundsBlender':bounds(deskparts),'tabletopBeforeBoundsBlender':old_top,'tabletopAfterBoundsBlender':bounds([top]),
 'deskPlaneScale':1.2,'deskHeightUnchanged':True,'chairTranslationBlender':[.24,0,0],
 'removedChairObjects':removed,'reclinerBoundsBlender':bounds([s.objects['Elder_Recliner_Root'],*s.objects['Elder_Recliner_Root'].children_recursive]),
 'wheelchairBoundsBlender':bounds([s.objects['Elder_Wheelchair_Root'],*s.objects['Elder_Wheelchair_Root'].children_recursive]),
 'lampTranslationBlender':[.15,0,0],'teaTableTranslationBlender':[0,-.7,0],
 'fourFunctionalObjectsUnchanged':True,'mirrorRoomAlignmentUnchanged':True,'newGameplay':False}
for name in ['Elder_Functional_BookAnnotations','Elder_Functional_InheritedBat','Elder_Preview_ProjectionBlock_Long','Elder_Preview_ProjectionBlock_Longer','Mirror_Surface']:
 assert [list(r) for r in s.objects[name].matrix_world]==original[name]['matrixWorld'],name
(QA/'Revision_Changes.json').write_text(json.dumps(changes,ensure_ascii=False,indent=2),encoding='utf-8')
s['elder_room_revision']=2;s['elder_revision_changes']=json.dumps(changes);s['elder_inheritance_report']='Documentation/Verification/ElderRoom_20261024/Revision2/Template_Inheritance.json'
s.objects['Room_Roof_Optional'].hide_set(True);s.objects['Room_Roof_Optional'].hide_render=False
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ElderRoom.blend'))
print(json.dumps(changes,ensure_ascii=False))
