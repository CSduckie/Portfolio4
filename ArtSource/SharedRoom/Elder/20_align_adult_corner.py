"""Align computer desk with the Adult corner; relocate the occupied white desk."""
import bpy,json,math,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder')
QA=Path('E:/Portfolio4/Documentation/Verification/ElderRoom_20261024/Revision5');QA.mkdir(exist_ok=True)
s=bpy.context.scene;assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==4
backup=BASE/'Revision_BeforeAdultCornerAlignment';assert (backup/'MirrorOfLife_ElderRoom.blend').exists()
bpy.ops.wm.save_as_mainfile(filepath=str(backup/'MirrorOfLife_ElderRoom_Live.blend'),copy=True)
H={'__name__':'helpers'};exec(compile((BASE.parent/'Adult/10_template_rebase.py').read_text(encoding='utf-8'),'helpers','exec'),H)
bounds=H['bounds'];fingerprint=H['fingerprint'];s.frame_set(1);bpy.context.view_layer.update()
original={o.name:{'hashes':fingerprint(o),'matrix':o.matrix_world.copy()} for o in s.objects}
expected={name:r['matrix'].copy() for name,r in original.items()};moved=set()
adult_file=BASE.parent/'Adult/UnityExport/Room_Layout.json'
adult=json.loads(adult_file.read_text(encoding='utf-8'))
adult_top=next(r for r in adult['objects'] if r['sourceName']=='Adult_WorkDesk_Top')['boundsUnity']
corner=Vector((adult_top['minimumUnity']['x'],adult_top['maximumUnity']['z'],0))
pc_center=corner+Vector((.40,-1.125,0))
pc_delta=Matrix.Translation(pc_center)@Matrix.Rotation(-math.pi/2,4,'Z')@Matrix.Translation((-2.1,.55,0))
top_before=bounds([s.objects['WritingDesk_Top']]);white_old=Vector(((top_before['min'][0]+top_before['max'][0])/2,(top_before['min'][1]+top_before['max'][1])/2,0))
white_center=Vector((2.15,-.40,0));white_delta=Matrix.Translation(white_center)@Matrix.Rotation(math.pi/2,4,'Z')@Matrix.Translation(-white_old)
def move_branch(name,delta):
 r=s.objects[name];branch=[r,*r.children_recursive]
 for o in branch:expected[o.name]=delta@expected[o.name];moved.add(o.name)
 r.matrix_world=delta@r.matrix_world
 bpy.context.view_layer.update()
move_branch('Elder_ComputerCorner_Root',pc_delta)
for name in ['Elder_ComputerDesk_Leg_0_0','Elder_ComputerDesk_Leg_0_1','Elder_ComputerDesk_Foot_0_0','Elder_ComputerDesk_Foot_0_1']:
 move_branch(name,Matrix.Translation((.035,0,0)))
move_branch('Elder_ComputerDesk_Tower',Matrix.Translation((.015,0,0)))
for name in ['Desk_Main','Chair_Desk','Elder_DeskLamp']:move_branch(name,white_delta)
move_branch('Elder_DeskLamp',Matrix.Translation((.08,0,0)))
old_layout=json.loads((backup/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
functional={}
def unity(p):return {'x':float(p.x),'y':float(p.z),'z':float(p.y)}
for row in old_layout['relocations'][:2]:
 key=row['rootPath'].split('/')[-1];p=row['positionUnity'];st=row['standingRootUnity']
 pos=white_delta@Vector((p['x'],p['z'],p['y']));stand=white_delta@Vector((st['x'],st['z'],st['y']))
 functional[key]={'positionUnity':unity(pos),'standingRootUnity':unity(stand),'preserveOriginalRotationScale':True,'updateHomePosition':True}
 preview=s.objects['Elder_Preview_'+key]
 m=preview.matrix_world.copy();m.translation=pos;preview.matrix_world=m;expected[preview.name]=m;moved.add(preview.name)
bpy.context.view_layer.update()
errors=[]
for name,row in original.items():
 o=s.objects[name];assert fingerprint(o)==row['hashes'],name+' geometry/material changed'
 err=max(abs(o.matrix_world[i][j]-expected[name][i][j]) for i in range(4) for j in range(4))
 if err>2e-5:errors.append([name,err])
assert not errors,errors
report=json.loads((backup/'Verification/Template_Inheritance.json').read_text(encoding='utf-8'))
report['revision']=5
report['revision5Note']='User requested Adult computer-desk corner alignment. Occupying white template desk and chair relocate to the front wall, retaining all mesh data and existing scale.'
report['authorizedTransformExceptions']['revision5Relocation']={'deskAndChairDeltaWorldBlender':[list(r) for r in white_delta],'request':'桌子靠墙角；然后电脑桌跟中年电脑桌放在相同位置','preserveOriginalMeshUvModifierMaterial':True}
for row in report['objects']:
 o=s.objects[row['finalName']];assert fingerprint(o)==row['before']['hashes'],o.name
 row['after']={'hashes':fingerprint(o),'matrix':[list(r) for r in o.matrix_world],'matrixWorld':[list(r) for r in o.matrix_world],'boundsBlender':bounds([o])}
assert hashlib.sha256(Path(report['templateFile']).read_bytes()).hexdigest()==report['templateSHA256']
(QA/'Template_Inheritance.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
pcchair=pc_delta@Vector((2.1,.65,0))
computer={'wall':'Same left/rear corner as Adult_WorkDesk_Top','deskPositionUnity':unity(pc_center),'chairPositionUnity':unity(pcchair),'viewingPointUnity':{'x':-4.0,'y':.05,'z':6.50},
 'adultCornerAlignment':{'sourceManifest':str(adult_file),'sourceSHA256':hashlib.sha256(adult_file.read_bytes()).hexdigest(),'sourceObject':'Adult_WorkDesk_Top','backOuterCornerUnity':unity(corner),'frontUnity':'+X','deskSizePreserved':True,'rearLegAndFeetOffsetWorldUnity':{'x':.035,'y':0,'z':0},'towerOffsetWorldUnity':{'x':.015,'y':0,'z':0}}}
changes={'revision':5,'userRequest':'桌子靠墙角；然后电脑桌跟中年电脑桌放在相同位置','previousVersionFolder':str(backup),
 'previousRevisionChanges':json.loads(s['elder_revision_changes']),'computerCornerDeltaWorldBlender':[list(r) for r in pc_delta],'whiteDeskDeltaWorldBlender':[list(r) for r in white_delta],
 'computerCornerAlignment':computer,'computerRearLegFeetShiftWorldBlender':[.035,0,0],'computerTowerShiftWorldBlender':[.015,0,0],'whiteDeskLampAdditionalShiftWorldBlender':[.08,0,0],
 'functionalPositionUpdates':functional,'functionalRootRotationScaleUnchanged':True,'projectionParametersUnchanged':True,'bookAndBatUnchanged':True,
 'changedObjects':[{'name':name,'beforeWorldMatrixBlender':[list(r) for r in original[name]['matrix']],'afterWorldMatrixBlender':[list(r) for r in s.objects[name].matrix_world]} for name in sorted(moved)],
 'allExistingGeometryMaterialHashesUnchanged':True,'mirrorRoomAlignmentUnchanged':True,'newGameplay':False}
for name in ['Elder_ComputerCorner_Root','Elder_ComputerDesk_Frame','Elder_ComputerDesk_Tower','Elder_ComputerDesk_Chair','Desk_Main','Chair_Desk','Elder_DeskLamp']:
 r=s.objects[name];changes[name+'BoundsBlender']=bounds([r,*r.children_recursive])
(QA/'Revision_Changes.json').write_text(json.dumps(changes,ensure_ascii=False,indent=2),encoding='utf-8')
s['elder_room_revision']=5;s['elder_revision_changes']=json.dumps(changes);s['elder_functional_layout']=json.dumps(functional);s['elder_computer_layout']=json.dumps(computer)
s['elder_inheritance_report']='Documentation/Verification/ElderRoom_20261024/Revision5/Template_Inheritance.json'
s.objects['Room_Roof_Optional'].hide_set(True);s.objects['Room_Roof_Optional'].hide_render=False
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ElderRoom.blend'))
print(json.dumps({'revision':5,'computer':computer,'functional':functional,'changedObjectCount':len(moved),'geometryUnchanged':True},ensure_ascii=False))
