"""Add a reusable computer workstation at the user-indicated blank wall."""
import bpy,sys,json,hashlib
from pathlib import Path
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder')
QA=Path('E:/Portfolio4/Documentation/Verification/ElderRoom_20261024/Revision4');QA.mkdir(exist_ok=True)
s=bpy.context.scene
assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==3
backup=BASE/'Revision_BeforeComputerDesk';assert (backup/'MirrorOfLife_ElderRoom.blend').exists()
bpy.ops.wm.save_as_mainfile(filepath=str(backup/'MirrorOfLife_ElderRoom_Live.blend'),copy=True)
H={'__name__':'helpers'}
exec(compile((BASE.parent/'Adult/10_template_rebase.py').read_text(encoding='utf-8'),'helpers','exec'),H)
bounds=H['bounds'];fingerprint=H['fingerprint']
s.frame_set(1);bpy.context.view_layer.update()
original={o.name:{'hashes':fingerprint(o),'matrixWorld':[list(r) for r in o.matrix_world]} for o in s.objects}
if str(BASE) not in sys.path:sys.path.insert(0,str(BASE))
import elder_common as C
module={'__name__':'computer_corner'}
exec(compile((BASE/'16_computer_corner.py').read_text(encoding='utf-8'),'16_computer_corner.py','exec'),module)
result=module['build'](C,s.objects['MOL_ElderRoom_Root'])
assert bpy.context.scene==s
bpy.context.view_layer.update()
for name,record in original.items():
 o=s.objects[name]
 assert fingerprint(o)==record['hashes'],name+' data changed'
 assert [list(r) for r in o.matrix_world]==record['matrixWorld'],name+' transform changed'
report=json.loads((backup/'Verification/Template_Inheritance.json').read_text(encoding='utf-8'))
report['revision']=4
report['revision4Note']='All template data and transforms and all pre-existing revision3 objects are unchanged. This revision only adds a separate computer workstation at the user-indicated front wall.'
assert hashlib.sha256(Path(report['templateFile']).read_bytes()).hexdigest()==report['templateSHA256']
(QA/'Template_Inheritance.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
new=[o for o in s.objects if o.name not in original]
changes={'revision':4,'userRequest':'这里加点东西，建议是使用电脑桌',
 'previousVersionFolder':str(backup),'previousRevisionChanges':json.loads(s['elder_revision_changes']),
 'targetWall':{'sourceName':'Wall_West_Solid','depthBlender':-1.172,'confirmation':'Current viewport centre ray hit (2.322339,-1.172002,1.836792), matches user screenshot.'},
 'computerCornerRoot':'Elder_ComputerCorner_Root','addedObjects':[o.name for o in new],
 'computerCornerBoundsBlender':bounds(new),'existingObjectCountUnchanged':len(original),
 'fourFunctionalObjectsUnchanged':True,'templateTransformsUnchangedFromRevision3':True,
 'mirrorRoomAlignmentUnchanged':True,'newGameplay':False,'computerScreen':'decorative display; no live mirror or new interaction binding'}
for name in ['Elder_ComputerDesk_Frame','Elder_ComputerDesk_Equipment','Elder_ComputerDesk_Tower','Elder_ComputerDesk_Chair']:
 r=s.objects.get(name)
 if r:changes[name+'BoundsBlender']=bounds([r,*r.children_recursive])
(QA/'Revision_Changes.json').write_text(json.dumps(changes,ensure_ascii=False,indent=2),encoding='utf-8')
s['elder_room_revision']=4;s['elder_revision_changes']=json.dumps(changes)
s['elder_inheritance_report']='Documentation/Verification/ElderRoom_20261024/Revision4/Template_Inheritance.json'
s.objects['Room_Roof_Optional'].hide_set(True);s.objects['Room_Roof_Optional'].hide_render=False
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ElderRoom.blend'))
print(json.dumps({k:v for k,v in changes.items() if k not in ('previousRevisionChanges','addedObjects')},ensure_ascii=False))
