"""Elder variant: direct canonical-template inheritance, no Unity modifications."""
import bpy,sys,json,math,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder');BASE.mkdir(exist_ok=True)
OUT=Path('E:/Portfolio4/Documentation/Verification/ElderRoom_20261024');OUT.mkdir(exist_ok=True)
TEMPLATE=BASE.parent/'Templates/MirrorOfLife_RoomTemplate.blend'
A={'__name__':'helpers'}
exec(compile((BASE.parent/'Adult/10_template_rebase.py').read_text(encoding='utf-8'),'helpers','exec'),A)
fingerprint=A['fingerprint'];bounds=A['bounds'];M=A['M']
assert Path(bpy.data.filepath).resolve()==TEMPLATE.resolve()
s=bpy.context.scene;s.frame_set(1);bpy.context.view_layer.update()
old=list(s.objects);before={o.name:{'hashes':fingerprint(o),'matrix':[list(r) for r in o.matrix_world]} for o in old}
sourcehash=hashlib.sha256(TEMPLATE.read_bytes()).hexdigest()
s.name='MOL_ElderBedroom'
root=bpy.data.objects.new('MOL_ElderRoom_Root',None);s.collection.objects.link(root)
shell=s.objects['MOL_SharedRoom_Root'];shell.name='Elder_TemplateShell';shell.parent=root;shell.matrix_world=M
for o in old:
 if o.type in {'LIGHT','CAMERA'} or o.name=='Presentation_Ground':bpy.data.objects.remove(o,do_unlink=True)
bpy.context.view_layer.update()
template=[o for o in s.objects if o.type=='MESH'];assert len(template)==94
for o in template:
 o['template_source_object']=o.name
 o['unity_collider']='mesh' if o.name.startswith(('Wall_','Window_','Door_','WritingDesk_')) or o.name in {'Bed_Main','Chair_Desk','Room_Roof_Optional','Mirror_BackPanel'} else 'none'
 if o.name in {'Door_Handle','Window_Rail','WritingDesk_Drawer_Recess'} or o.name.startswith(('WritingDesk_Handle_','Mirror_InnerBrass')):o['unity_collider']='none'
for name in ['Mirror_Surface','Anchor_PlayerStart','Anchor_MirrorReturn']:s.objects[name]['elder_export_exclude']=True
reuse=[]

def source_scene(path,scene_name):
 with bpy.data.libraries.load(str(path),link=False) as (a,b):b.scenes=[scene_name]
 src=b.scenes[0];bpy.context.window.scene=src;src.frame_set(1);bpy.context.view_layer.update()
 world={o:o.matrix_world.copy() for o in src.objects}
 bpy.context.window.scene=s;bpy.context.view_layer.update()
 return src,world

def take(src,world,name,newname):
 r=src.objects[name];branch=[r,*r.children_recursive]
 for o in branch:
  if o.name not in s.objects:s.collection.objects.link(o)
  o.animation_data_clear();o.hide_render=False;o.hide_set(False)
  o['elder_reuse_source']=str(src.get('file',''))+':'+o.name
  o['unity_collider']='none'
  if o.type=='MESH':o.data=o.data.copy()
 r.parent=root;r.matrix_world=world[r]
 for o in branch:o.name='Elder_Reuse_'+o.name
 r.name=newname
 reuse.append({'sourceObject':name,'root':newname,'objects':len(branch)})
 return r

def cleanup(src):
 for o in list(src.objects):
  if o.name not in s.objects:bpy.data.objects.remove(o,do_unlink=True)
 bpy.data.scenes.remove(src);bpy.context.view_layer.update()

def fit(r,lo,hi,rz=0):
 r.matrix_world=Matrix.Rotation(rz,4,'Z')@r.matrix_world;bpy.context.view_layer.update()
 b=bounds([r,*r.children_recursive]);a=Vector(b['min']);z=Vector(b['max'])
 scale=Vector([(hi[i]-lo[i])/(z[i]-a[i]) for i in range(3)])
 t=Matrix.Translation(Vector(lo))@Matrix.Diagonal((*scale,1))@Matrix.Translation(-a)
 r.matrix_world=t@r.matrix_world;bpy.context.view_layer.update()

src,world=source_scene(BASE.parent/'Childhood/MirrorOfLife_ChildhoodRoom.blend','MOL_ChildhoodBedroom')
curt=take(src,world,'Child_WindowCurtains_Root','Elder_WindowCurtains');curt.matrix_world=M@world[next(o for o in world if o==curt)]
night=take(src,world,'Child_BedsideTable_Root','Elder_BedsideTable')
fit(night,(-6.22,2.03,0),(-5.50,2.77,.67),-math.pi/2)
alarm=take(src,world,'Child_BedsideAlarm_Root','Elder_BedsideClock');fit(alarm,(-6.05,2.24,.67),(-5.78,2.52,.92),-math.pi/2)
shelf=take(src,world,'Child_Bookshelf_Root','Elder_Bookshelf');fit(shelf,(5.04,4.75,0),(5.53,6.45,2.40),-math.pi/2)
cab=take(src,world,'Child_GameCabinet_Root','Elder_ClueCabinet')
for o in list(cab.children_recursive):
 if any(token in o.name for token in ['Child_PS_','Child_GBA_']):bpy.data.objects.remove(o,do_unlink=True)
fit(cab,(4.45,.9,0),(5.50,2.50,.8),-math.pi/2)
for r in [night,cab,shelf]:
 for o in r.children_recursive:
  if o.type=='MESH' and any(k in o.name for k in ['Body','Top','Frame','Shelf','Side','DrawerFront','DrawerBase']):o['unity_collider']='mesh'
clock=take(src,world,'Child_DoorClock_Root','Elder_DoorClock');clock.matrix_world=M@world[clock]
ceiling=take(src,world,'Child_CeilingTube_Root','Elder_CeilingLight');ceiling.matrix_world=M@world[ceiling]
cleanup(src)
src,world=source_scene(BASE.parent/'Student/MirrorOfLife_StudentRoom.blend','MOL_StudentBedroom')
batname=next(o.name for o in src.objects if o.name=='Visual_baseball_bat')
bat=take(src,world,batname,'Elder_Functional_InheritedBat')
fit(bat,(4.91674,2.71720,.02),(4.98326,2.78280,.77))
for o in [bat,*bat.children_recursive]:o['elder_export_exclude']=True
# Independent visual root agrees with original functional-root centre.
mw={o:o.matrix_world.copy() for o in bat.children}
bat.matrix_world=Matrix.Translation((4.95,2.75,.395))
for o,m in mw.items():o.matrix_world=m
cleanup(src)
src,world=source_scene(BASE.parent/'Adult/MirrorOfLife_AdultOffice.blend','MOL_AdultOffice')
lamps=[o.name for o in src.objects if o.name.startswith('Adult_ReadingLamp_')]
group=bpy.data.objects.new('Elder_DeskLamp',None);s.collection.objects.link(group);group.parent=root
for n in lamps:
 o=take(src,world,n,'Elder_'+n);w=o.matrix_world.copy();o.parent=group;o.matrix_world=w
fit(group,(-6.29,6.78,.80),(-5.87,7.25,1.35),0)
cleanup(src)
# Reused furniture is static in Level04; no additional E interactions are introduced.
for o in s.objects:
 for k in list(o.keys()):
  if k.startswith(('adult_motion','motion_','pair_','adult_pickup')):del o[k]
# Dedicated materials/helpers only; template material IDs are never recolored.
helper=(BASE.parent/'Adult/adult_common.py').read_text(encoding='utf-8').replace("SharedRoom/Adult","SharedRoom/Elder").replace("'ADULT_'","'ELDER_'")
(BASE/'elder_common.py').write_text(helper,encoding='utf-8')
if str(BASE) not in sys.path:sys.path.insert(0,str(BASE))
import elder_common as C
# Materials for unchanged runtime projection cubes; previews are excluded from static FBX.
positions={'ProjectionBlock_Long':(-5.85,6.10,.86),'ProjectionBlock_Longer':(-5.85,7.65,.86)}
for name,pos in positions.items():
 o=C.box('Elder_Preview_'+name,pos,(.8,.45,.12),'OakLight' if name.endswith('_Long') else 'Walnut',root,bevel=0)
 o['elder_export_exclude']=True;o['elder_functional_root']='_Room3D/ElderSupplies/'+name
 # Distinct material names allow material-only runtime replacement.
 mat=o.data.materials[0].copy();mat.name='ELDER_'+name;o.data.materials[0]=mat
# A small rug lies only under the sitting area, outside the mirror return corridor.
for name,r,z,mat in [('Border',1.25,.005,'Carpet'),('Inner',1.20,.009,'SageLight')]:
 C.cyl('Elder_ReadingRug_'+name,(4.25,6.7,z),r,.006,mat,root,vertices=48)
# Decorative books inside the reused open low cabinet, facing inward.
for i in range(5):
 b=C.book('Elder_StoredBook_'+str(i),(4.68,1.20+i*.2,.33),(.34,.16,.055),['Navy','Sage','Terracotta','Walnut','Mustard'][i],root,rot=math.pi/2)
s['elder_room_revision']=1;s['elder_template_source']=str(TEMPLATE);s['elder_mirror_contract']='6.72 x 3.70; Unity centre (0,2,8.4)'
s['unity_live_edit_authority']='Project coordination chat only'
report={'templateFile':str(TEMPLATE),'templateSHA256':sourcehash,'templateToBlenderWorld':[list(r) for r in M],'templateMeshCount':94,'objects':[],'reused':reuse}
for o in template:
 name=o['template_source_object'];after=fingerprint(o);assert after==before[name]['hashes'],name
 report['objects'].append({'sourceName':name,'before':before[name],'after':{'hashes':after,'matrix':[list(r) for r in o.matrix_world],'boundsBlender':bounds([o])},'exported':not o.get('elder_export_exclude',False)})
assert sourcehash==hashlib.sha256(TEMPLATE.read_bytes()).hexdigest()
(OUT/'Template_Inheritance.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
s.objects['Room_Roof_Optional'].hide_set(True);s.objects['Room_Roof_Optional'].hide_render=False
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ElderRoom.blend'))
print(json.dumps({'objects':len(s.objects),'reused':reuse,'functionalBatBounds':bounds([bat,*bat.children_recursive]),'templatePreserved':94}))
