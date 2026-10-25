"""Add study props and a reading corner; store the smaller bubble wand in its box."""
from pathlib import Path
import bpy, math, json
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom')
H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
s=bpy.context.scene;root=s.objects['MOL_SharedRoom_Root']
assert s.name=='MOL_ChildhoodBedroom'
assert 'Child_Study_Root' not in s.objects
H.update(scene=s,root=root)
studycol=H['collection']('14_Childhood_StudyDetails')
libcol=H['collection']('15_Childhood_ReadingCorner')
boxcol=bpy.data.collections['13_Childhood_StorageBoxes']
M=bpy.data.materials
paper=M['CHILD_Box_label'];ink=M['CHILD_Box_ink'];white=M['MOL_Desk_PaintedWhite']
teal=M['CHILD_Box_teal'];oak=M['MOL_HoneyOak'];coral=M['CHILD_Box_coral']
ochre=M['CHILD_Box_ochre'];sage=M['CHILD_Box_sage']
def empty(name,loc,col,parent=root):
 o=bpy.data.objects.new(name,None);col.objects.link(o);o.parent=parent;o.location=loc;o['decorative_only']=True;return o
def part(name,loc,size,mat,col,parent=root,bevel=0):
 o=H['cube'](name,loc,size,mat,col,bevel);o.parent=parent;o['decorative_only']=True;return o
def mesh(name,verts,faces,mat,col,parent=root):
 o=H['mesh'](name,verts,faces,mat,col);o.parent=parent;o['decorative_only']=True;return o
def source(name):
 n='SM_Prop_'+name
 if n not in bpy.data.objects:
  bpy.ops.import_scene.fbx(filepath='E:/Portfolio4/Assets/Synty/PolygonTown/Models/Props/'+n+'.fbx',use_image_search=False)
  bpy.context.view_layer.update();bpy.data.objects[n]['inspection_asset']=True
 return bpy.data.objects[n]
def adapt(src,name,loc,size,col,parent=root,rot=0,materials=None,face_material=None):
 pts=[src.matrix_world@v.co for v in src.data.vertices]
 lo=Vector([min(p[i] for p in pts) for i in range(3)]);hi=Vector([max(p[i] for p in pts) for i in range(3)])
 origin=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
 verts=[tuple((p[i]-origin[i])*size[i]/(hi[i]-lo[i]) for i in range(3)) for p in pts]
 o=mesh(name,verts,[tuple(p.vertices) for p in src.data.polygons],None,col,parent)
 o.location=loc;o.rotation_euler.z=math.radians(rot)
 for m in materials or [white]:o.data.materials.append(m)
 u=src.data.uv_layers.active
 for f in o.data.polygons:
  sf=src.data.polygons[f.index]
  uv=tuple(sum(u.data[i].uv[a] for i in sf.loop_indices)/len(sf.loop_indices) for a in (0,1)) if u else (0,0)
  if face_material:f.material_index=face_material(f,uv)
 o['source_asset']=src.name+'.fbx';o['asset_owner']='Synty Studios / existing project package'
 return o

# Red box is an actual five-sided tray. Its detached lid rests behind it.
red=s.objects['Child_Box_04_Coral'];cab=s.objects['Child_Cabinet_Root']
bpy.data.objects.remove(s.objects['Child_Box_04_Coral_Body'],do_unlink=True)
for nm,loc,size in [
 ('Base',(0,0,.006),(.50,.34,.012)),
 ('SideL',(-.245,0,.076),(.01,.34,.128)),('SideR',(.245,0,.076),(.01,.34,.128)),
 ('Back',(0,.165,.076),(.48,.01,.128)),('Front',(0,-.165,.056),(.48,.01,.088)),
]:part('Child_Box_04_Coral_'+nm,loc,size,coral,boxcol,red,.001)
part('Child_Box_04_Coral_Lining',(0,0,.013),(.478,.318,.002),M['CHILD_Box_inner'],boxcol,red)
lid=s.objects['Child_Box_04_Coral_Lid'];lid.rotation_euler.x=math.radians(90);lid.location=(0,.19,.179)
red['kind']='Open paperboard toy box with detached lid';red['contents']='Child_BubbleWand'
s.objects['Child_Box_05_Cream'].location=cab.location+Vector((-.43,-.01,1.36))
wand=s.objects['Child_BubbleWand']
for o in wand.children:
 o.location*=.40
 if o.type=='MESH':
  for v in o.data.vertices:v.co*=.40
  o.data.update()
wand.rotation_euler=(math.pi/2,0,math.pi/2)
wand.location=red.location+Vector((-.0566,-.015,.0256))
wand['art_length_m']=.3172;wand['storage_location']='Inside Child_Box_04_Coral'
bpy.data.objects.remove(s.objects['Child_Wand_DisplaySocket'],do_unlink=True)

# Study area. Keep the active writing position at the front centre.
study=empty('Child_Study_Root',(0,0,0),studycol)
lamp=adapt(source('Lamp_03'),'Child_DeskLamp',(2.12,3.24,.815),(.2214,.1727,.45),studycol,study,-35,
 [teal,ink,white,paper],lambda f,uv:3 if uv[0]>.5 else 2 if uv[1]>.36 else 1 if .29<uv[1]<.32 else 0)
book=adapt(source('BookOpen_01'),'Child_Desk_OpenBook',(2.27,2.88,.815),(.42,.2412,.0405),studycol,study,-7,
 [coral,paper],lambda f,uv:1 if uv[0]<.1 else 0)
# Page graphics follow the sloping faces of the existing open-book asset.
bpy.context.view_layer.update()
for side in [-1,1]:
 for j in range(7):
  ya=.066-j*.019;xa=side*.043;xb=side*(.174 if j%3 else .15)
  corners=[]
  for x,y in [(xa,ya),(xb,ya),(xb,ya+.0018),(xa,ya+.0018)]:
   hit,pos,normal,idx=book.ray_cast(Vector((x,y,.20)),Vector((0,0,-1)))
   if not hit:raise RuntimeError('Book page graphic missed surface')
   corners.append((x,y,pos.z+.00035))
  mesh('Child_Desk_BookPrint_%s_%02d'%(side,j),corners,[(0,1,2,3)],teal if j==0 else ink,studycol,book)

papers=bpy.data.objects.get('SM_Gen_Prop_Papers_01')
if papers is None:
 bpy.ops.import_scene.fbx(filepath='E:/Portfolio4/Assets/Synty/PolygonGeneric/Models/SM_Gen_Prop_Papers_01.fbx',use_image_search=False)
 bpy.context.view_layer.update();papers=bpy.data.objects['SM_Gen_Prop_Papers_01']
if papers:
 papers['inspection_asset']=True
 adapt(papers,'Child_Homework_LooseSheets',(2.93,2.95,.815),(.31,.293,.0026),studycol,study,8,[paper])
notebook=empty('Child_Homework_Notebook',(2.91,2.92,.818),studycol,study);notebook.rotation_euler.z=math.radians(-4)
part('Child_Homework_Cover',(0,0,.002),(.236,.308,.004),teal,studycol,notebook,.001)
part('Child_Homework_Pages',(0,0,.0065),(.226,.298,.005),paper,studycol,notebook)
for j in range(10):part('Child_Homework_Rule_%02d'%j,(0,.09-j*.021,.0095),(.194,.00065,.0003),M['CHILD_Cabinet_PowderBlue'],studycol,notebook)
part('Child_Homework_Margin',(-.077,0,.0096),(.00065,.27,.0003),coral,studycol,notebook)
def lettering(name,body,loc,size,parent):
 c=bpy.data.curves.new(name,'FONT');c.body=body;c.size=size;c.resolution_u=1
 o=bpy.data.objects.new(name,c);studycol.objects.link(o);o.parent=parent;o.location=loc;c.materials.append(ink)
 # Convert letters to meshes so the decorative homework travels with exported geometry.
 bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get();me=bpy.data.meshes.new_from_object(o.evaluated_get(dg))
 ob=bpy.data.objects.new(name+'_Mesh',me);studycol.objects.link(ob);ob.parent=parent;ob.location=loc;ob['decorative_only']=True
 bpy.data.objects.remove(o,do_unlink=True)
 return ob
lettering('Child_Homework_Title','MATH',(-.066,.112,.0099),.017,notebook)
for i,t in enumerate(['2 + 3 = 5','7 - 4 = 3','3 + 6 = 9','8 - 2 = 6']):lettering('Child_Homework_Sum_%02d'%i,t,(-.065,.075-i*.042,.0099),.014,notebook)

# Low polygon hollow pencil cup, sharpened pencils, ruler and eraser.
cup=empty('Child_PencilCup',(3.53,3.21,.815),studycol,study)
N=10;verts=[]
for r,z in [(.053,0),(.053,.105),(.047,.105),(.047,.009)]:
 verts.extend((r*math.cos(i*2*math.pi/N),r*math.sin(i*2*math.pi/N),z) for i in range(N))
faces=[]
for k in range(3):
 for i in range(N):faces.append((k*N+i,k*N+(i+1)%N,(k+1)*N+(i+1)%N,(k+1)*N+i))
faces.extend([tuple(range(N-1,-1,-1)),tuple(range(3*N,4*N))])
mesh('Child_PencilCup_Body',verts,faces,ochre,studycol,cup)
def pencil(name,a,b,mat,parent=study):
 a=Vector(a);b=Vector(b);d=(b-a).normalized()
 o=H['rod'](name,a,b,.0042,mat,studycol);o.parent=parent;o['decorative_only']=True
 # Two taper rings form a visible wooden point and graphite tip.
 q=d.to_track_quat('Z','Y');vs=[]
 for radius,z in [(.0042,0),(.0012,.012),(0,.016)]:
  for i in range(6):vs.append(tuple(b+q@Vector((radius*math.cos(i*math.pi/3),radius*math.sin(i*math.pi/3),z))))
 fs=[]
 for k in range(2):
  for i in range(6):fs.append((k*6+i,k*6+(i+1)%6,(k+1)*6+(i+1)%6,(k+1)*6+i))
 tip=mesh(name+'_Point',vs,fs,oak,studycol,parent);tip.data.materials.append(ink)
 for f in tip.data.polygons:f.material_index=1 if f.index>=6 else 0
 return o
for i,(a,b,m) in enumerate([
 ((-.02,-.01,.011),(-.034,-.016,.177),coral),((.012,.018,.011),(.026,.029,.188),teal),
 ((.016,-.018,.011),(.026,-.03,.165),sage),((-.012,.02,.011),(-.019,.027,.164),ochre)]):pencil('Child_Cup_Pencil_%02d'%i,a,b,m,cup)
pencil('Child_Desk_Pencil',(3.105,2.79,.820),(3.165,2.95,.820),ochre)
eraser=part('Child_Desk_Eraser',(3.35,2.89,.8244),(.049,.027,.018),paper,studycol,study,.002)
part('Child_Desk_EraserSleeve',(3.35,2.89,.8244),(.025,.0276,.0186),coral,studycol,study)
ruler=empty('Child_Desk_Ruler',(3.40,3.04,.815),studycol,study);ruler.rotation_euler.z=math.radians(9)
part('Child_Desk_RulerWood',(0,0,.002),(.23,.026,.004),oak,studycol,ruler,.001)
for i in range(21):part('Child_Desk_RulerTick_%02d'%i,(-.10+i*.01,.009-(.004 if i%5==0 else .002),.0043),(.0006,.008 if i%5==0 else .004,.0003),ink,studycol,ruler)

# A separate bookshelf in the front-left corner; front faces room (+X).
library=empty('Child_Bookshelf_Root',(-3.90,-2.70,.015),libcol);library.rotation_euler.z=math.pi/2
case=adapt(source('Bookshelf_01'),'Child_Bookshelf_Case',(0,0,0),(1.35,.38,1.95),libcol,library,0,
 [white,oak,M['CHILD_Cabinet_PowderBlue']],lambda f,uv:2 if f.center.y>.145 and abs(f.normal.y)>.8 else 1 if abs(f.normal.z)>.8 and f.center.z<1.90 else 0)
levels=[.041,.4739,.9019,1.3299,1.7579];levels=[v*1.95/2.18510437 for v in levels]
covermats=[teal,coral,ochre,sage,M['MOL_Linen'],M['CHILD_Block_Blue']]
def bookface(f,uv):
 if uv[0]<.07 and uv[1]>.34:return 6
 # Stable palette groups preserve different covers from the source book arrangements.
 return int(round(uv[0]*1000)+round(uv[1]*1000))%6
for i,z in enumerate(levels):
 rowmats=[covermats[(j+i)%6] for j in range(6)]+[paper]
 if i in (0,2,4):
  adapt(source('Book_Group_01'),'Child_Library_Books_%02d_A'%i,(-.27,-.012,z),(.49,.266,.292*(.90 if i==0 else .95 if i==2 else 1)),libcol,library,0,rowmats,bookface)
  adapt(source('Book_Group_04'),'Child_Library_Books_%02d_B'%i,(.32,-.035,z),(.34,.28,.135),libcol,library,(-5 if i==2 else 3),rowmats,bookface)
 else:
  adapt(source('Book_Group_06'),'Child_Library_Books_%02d_A'%i,(-.33,-.025,z),(.32,.265,.12),libcol,library,4,rowmats,bookface)
  adapt(source('Book_Group_01'),'Child_Library_Books_%02d_B'%i,(.24,-.012,z),(.48,.262,.28),libcol,library,0,rowmats,bookface)
library['location_description']='Front-left corner, against west wall, facing +X'
library['dimensions_m']=[1.35,.38,1.95]
library['shelf_tops_local_m']=levels

# Remove only the temporary asset inspection objects created for this pass.
for o in list(bpy.data.objects):
 if o.get('inspection_asset'):bpy.data.objects.remove(o,do_unlink=True)
cam=s.objects['Camera_ChildProps'];cam.location=(1.68,1.65,2.14);H['aim'](cam,(2.85,3.03,.94));cam.data.lens=34
cdata=bpy.data.cameras.new('Camera_ReadingCorner');c=bpy.data.objects.new('Camera_ReadingCorner',cdata);bpy.data.collections['99_Cameras'].objects.link(c)
c.location=(-.85,-.55,1.70);H['aim'](c,(-3.80,-2.55,1.04));cdata.lens=40
cd=bpy.data.cameras.new('Camera_WandBox');c=bpy.data.objects.new('Camera_WandBox',cd);bpy.data.collections['99_Cameras'].objects.link(c)
c.location=(.55,1.72,2.03);H['aim'](c,(.18,3.27,1.23));cd.lens=58
s.frame_set(36);s.camera=s.objects['Camera_ChildProps'];s.render.resolution_x=1400;s.render.resolution_y=1000
s['childhood_prop_manifest']='Five .20m blocks in one cardboard tray; .3172m bubble wand in open coral box; study desk and front-left library shelf'
bpy.context.view_layer.update()
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':area.spaces.active.region_3d.view_perspective='CAMERA'
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Childhood/MirrorOfLife_ChildhoodRoom.blend'))
print(json.dumps({'objects':len(s.objects),'wand_length_m':.3172,'study':'book, lamp, homework, pencils, ruler, eraser','bookshelf':list(library.location)}))
