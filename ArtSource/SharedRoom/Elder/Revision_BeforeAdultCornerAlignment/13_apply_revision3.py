"""Replace the recliner with a traditional rocking chair; park wheelchair at wall."""
import bpy,sys,json,math,hashlib
from pathlib import Path
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder')
QA=Path('E:/Portfolio4/Documentation/Verification/ElderRoom_20261024/Revision3');QA.mkdir(exist_ok=True)
s=bpy.context.scene
assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==2
backup=BASE/'Revision_BeforeRockingChair'
assert (backup/'MirrorOfLife_ElderRoom.blend').exists()
bpy.ops.wm.save_as_mainfile(filepath=str(backup/'MirrorOfLife_ElderRoom_Live.blend'),copy=True)
H={'__name__':'helpers'}
exec(compile((BASE.parent/'Adult/10_template_rebase.py').read_text(encoding='utf-8'),'helpers','exec'),H)
bounds=H['bounds'];fingerprint=H['fingerprint']
s.frame_set(1);bpy.context.view_layer.update()
original={o.name:{'hashes':fingerprint(o),'matrixWorld':[list(r) for r in o.matrix_world]} for o in s.objects}
old=s.objects['Elder_Recliner_Root'];removed=[o.name for o in [old,*old.children_recursive]]
for o in list(old.children_recursive):bpy.data.objects.remove(o,do_unlink=True)
bpy.data.objects.remove(old,do_unlink=True)
wheel=s.objects['Elder_Wheelchair_Root'];wheel_before=[list(r) for r in wheel.matrix_world]
wheel.location=(-5.83,3.4,0);wheel.rotation_euler=(0,0,-math.pi/2)
wheel['front_blender']='+X';wheel['placement']='Back and push handles near left wall; front faces into room'
if str(BASE) not in sys.path:sys.path.insert(0,str(BASE))
import elder_common as C
module={'__name__':'rocking_chair'}
exec(compile((BASE/'12_rocking_chair.py').read_text(encoding='utf-8'),'12_rocking_chair.py','exec'),module)
result=module['build'](C,s.objects['MOL_ElderRoom_Root'])
bpy.context.view_layer.update()
report=json.loads((backup/'Verification/Template_Inheritance.json').read_text(encoding='utf-8'))
report['revision']=3
report['revision3Note']='Template mesh data and all transforms are unchanged from revision2. This revision replaces standalone recliner and relocates standalone wheelchair only.'
for row in report['objects']:
 o=s.objects[row['finalName']]
 assert fingerprint(o)==row['after']['hashes'],o.name
 assert [list(r) for r in o.matrix_world]==row['after']['matrixWorld'],o.name
assert hashlib.sha256(Path(report['templateFile']).read_bytes()).hexdigest()==report['templateSHA256']
(QA/'Template_Inheritance.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
wheel_names={o.name for o in [wheel,*wheel.children_recursive]}
unchanged=[]
for name,record in original.items():
 if name in removed or name in wheel_names:continue
 o=s.objects[name]
 assert fingerprint(o)==record['hashes'] and [list(r) for r in o.matrix_world]==record['matrixWorld'],name
 unchanged.append(name)
rock=s.objects['Elder_RockingChair_Root']
changes={'revision':3,'userRequest':'把躺椅换成老人那种摇摇椅。然后轮椅放置在墙边',
 'previousVersionFolder':str(backup),'previousRevisionChanges':json.loads(s['elder_revision_changes']),
 'removedReclinerObjects':removed,'rockingChairBoundsBlender':bounds([rock,*rock.children_recursive]),
 'wheelchairBeforeMatrixBlender':wheel_before,'wheelchairAfterMatrixBlender':[list(r) for r in wheel.matrix_world],
 'wheelchairBoundsBlender':bounds([wheel,*wheel.children_recursive]),'wheelchairFrontUnity':'+X',
 'unchangedSourceObjects':unchanged,'fourFunctionalObjectsUnchanged':True,'templateTransformsUnchangedFromRevision2':True,
 'mirrorRoomAlignmentUnchanged':True,'newGameplay':False,'rockingAnimation':False}
(QA/'Revision_Changes.json').write_text(json.dumps(changes,ensure_ascii=False,indent=2),encoding='utf-8')
s['elder_room_revision']=3;s['elder_revision_changes']=json.dumps(changes)
s['elder_inheritance_report']='Documentation/Verification/ElderRoom_20261024/Revision3/Template_Inheritance.json'
s.objects['Room_Roof_Optional'].hide_set(True);s.objects['Room_Roof_Optional'].hide_render=False
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ElderRoom.blend'))
print(json.dumps({k:v for k,v in changes.items() if k not in ('previousRevisionChanges','unchangedSourceObjects','removedReclinerObjects')},ensure_ascii=False))
