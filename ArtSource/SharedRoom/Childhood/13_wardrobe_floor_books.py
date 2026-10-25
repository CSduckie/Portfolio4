"""Openable wardrobe beside mirror and three scattered floor books.
Furniture and closed books adapted from the project's licensed Synty assets.
Clothes and hangers are original low-poly meshes.
"""
import bpy,bmesh,math,json
from pathlib import Path
from mathutils import Vector,Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom');P=BASE/'Childhood'
H={};exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
s=bpy.context.scene;root=s.objects['MOL_SharedRoom_Root'];H.update(scene=s,root=root)
assert s.name=='MOL_ChildhoodBedroom' and 'Child_Wardrobe_Root' not in s.objects
col=H['collection']('19_Childhood_Wardrobe');bookcol=H['collection']('21_Childhood_FloorBooks')
M=bpy.data.materials;white=M['MOL_Desk_PaintedWhite'];oak=M['MOL_HoneyOak'];ivory=M['MOL_IvoryTrim'];brass=M['MOL_BrushedBrass']
teal=M['CHILD_Backpack_Teal'];coral=M['CHILD_Box_coral'];cream=M['CHILD_Textile_Cream'];mustard=M['CHILD_Textile_Mustard'];ink=M['CHILD_Box_ink']

def empty(n,loc,parent=root,c=col):
 o=bpy.data.objects.new(n,None);c.objects.link(o);o.parent=parent;o.location=loc;return o
def mesh(n,vs,fs,ma,parent,c=col):
 o=H['mesh'](n,vs,fs,ma,c);o.parent=parent;return o
def cube(n,loc,sz,ma,parent,bevel=0,c=col):
 o=H['cube'](n,loc,sz,ma,c,bevel);o.parent=parent;return o
def rod(n,a,b,r,ma,parent):
 o=H['rod'](n,a,b,r,ma,col);o.parent=parent;return o
def record(n):
 o=bpy.data.objects[n];uv=o.data.uv_layers.active
 return {'v':[o.matrix_world@v.co for v in o.data.vertices], 'f':[tuple(f.vertices) for f in o.data.polygons],
 'uv':[tuple(sum(uv.data[i].uv[a] for i in f.loop_indices)/len(f.loop_indices) for a in (0,1)) for f in o.data.polygons] if uv else []}
def source_prop(o,n):
 o['source_asset']='Assets/Synty/PolygonTown/Models/Props/'+n+'.fbx';o['asset_owner']='Synty Studios / existing project assets'
sources={n:record(n) for n in ['SM_Prop_Wardrobe_02','SM_Prop_Wardrobe_02_Door_01','SM_Prop_Wardrobe_02_Door_02','SM_Prop_Wardrobe_01_Drawer_03','SM_Prop_Book_01']}

# Entry-side corner beside the mirror, against the south wall and facing +Y.
cab=empty('Child_Wardrobe_Root',(3.30,-3.30,.015));cab.rotation_euler.z=math.pi
cab['dimensions_m']=[1.18,.60,2.26];cab['placement']='South wall, entry-side corner beside mirror, facing into the room'
cab['closed_frame']=1;cab['open_frame']=36;cab['closed_again_frame']=95
cab['contents']='Three hanging garments; folded clothes in the lower pull-out drawer'
d=sources['SM_Prop_Wardrobe_02'];fac=Vector((1.18/1.1996594,.60/.6869507,2.26/2.0501864))
vs=[Vector((p.x*fac.x,p.y*fac.y,max(0,p.z)*fac.z)) for p in d['v']]
# Lower the source divider to make a single bottom drawer and a tall hanging bay.
for i in range(8):vs[i].z=.548 if i in [2,3,4,5] else .518
body=mesh('Child_Wardrobe_Case',vs,d['f'],white,cab);body.data.materials.append(oak);body.data.materials.append(ivory)
for f in body.data.polygons:f.material_index=1 if f.index in [0,1,2,19] else 2 if f.index==13 else 0
source_prop(body,'SM_Prop_Wardrobe_02')
cube('Child_Wardrobe_OakTop',(0,0,2.276),(1.20,.62,.032),oak,cab,.005)
cube('Child_Wardrobe_UpperShelf',(0,-.012,2.069),(1.07,.48,.026),oak,cab,.002)
rod('Child_Wardrobe_ClothesRail',(-.536,.018,1.973),(.536,.018,1.973),.009,brass,cab)
for sign in [-1,1]:
 rod('Child_Wardrobe_RailSocket_%s'%sign,(sign*.524,.018,1.973),(sign*.537,.018,1.973),.018,oak,cab)

doors=[]
for side,src,sign in [('L','SM_Prop_Wardrobe_02_Door_01',-1),('R','SM_Prop_Wardrobe_02_Door_02',1)]:
 d=sources[src];pts=d['v'];loz=min(p.z for p in pts);hiz=max(p.z for p in pts)
 outer=sign*.537;hinge=Vector((outer,-.321,1.37));verts=[]
 for p in pts:
  x=p.x*fac.x
  # Small center reveal and forward shift avoid the carcass throughout the swing.
  x=outer+(x-outer)*(.531/.537)
  y=-.307+(p.y+.267853856)*.84
  z=.563+(p.z-loz)*(2.191-.563)/(hiz-loz)
  verts.append(Vector((x,y,z))-hinge)
 door=mesh('Child_Wardrobe_Door_'+side,verts,d['f'],white,cab);door.location=hinge
 door.data.materials.append(oak)
 for f in door.data.polygons:
  if f.index in [4,10,11,12,13]:f.material_index=1
 source_prop(door,src);door['hinge_axis']='local Z';door['open_angle_degrees']=sign*97
 # Shallow inset face panel, child of the actual hinge object.
 center=sign*(-.266)
 panel=cube('Child_Wardrobe_DoorPanel_'+side,(center,-.034,.039),(.427,.008,1.40),ivory,door,.005)
 # Position panel toward the center of each door, with a slight recess around its edges.
 for frame,angle in [(1,0),(36,sign*97),(60,sign*97),(95,0)]:
  door.rotation_euler.z=math.radians(angle);door.keyframe_insert(data_path='rotation_euler',index=2,frame=frame,group='Wardrobe Door')
 door.animation_data.action.name='Child_Wardrobe_OpenClose_'+side;doors.append(door)

# Single real open-top drawer, adapted from a source drawer and widened.
drawer=empty('Child_Wardrobe_Drawer',(0,0,0),cab)
d=sources['SM_Prop_Wardrobe_01_Drawer_03'];pts=d['v'];lo=Vector([min(p[i] for p in pts) for i in range(3)]);hi=Vector([max(p[i] for p in pts) for i in range(3)])
vs=[]
for p in pts:
 vs.append(((p.x-lo.x)/(hi.x-lo.x)*1.054-.527,(p.y-lo.y)/(hi.y-lo.y)*.51-.31,.225+(p.z-lo.z)/(hi.z-lo.z)*.274))
drawbody=mesh('Child_Wardrobe_DrawerBox',vs,d['f'],white,drawer);drawbody.data.materials.append(oak)
for f in drawbody.data.polygons:
 if f.index<=12:f.material_index=1 if f.index in [0,9,10,11,12] else 0
source_prop(drawbody,'SM_Prop_Wardrobe_01_Drawer_03')
drawer['pull_axis']='local -Y';drawer['travel_m']=.36
for frame,y in [(1,0),(36,-.36),(60,-.36),(95,0)]:
 drawer.location.y=y;drawer.keyframe_insert(data_path='location',index=1,frame=frame,group='Wardrobe Drawer')
drawer.animation_data.action.name='Child_Wardrobe_DrawerOpenClose'

# Child-sized hanging clothes use deliberately broad silhouettes and flat facets.
def extruded_outline(n,outline,depth,ma,parent):
 N=len(outline);vs=[(x,y,z) for y in [-depth/2,depth/2] for x,z in outline]
 fs=[tuple(range(N-1,-1,-1)),tuple(range(N,2*N))]+[(i,(i+1)%N,(i+1)%N+N,i+N) for i in range(N)]
 return mesh(n,vs,fs,ma,parent)
for j,(x,ma,long) in enumerate([(-.345,teal,True),(0,cream,False),(.345,coral,False)],1):
 garment=empty('Child_Wardrobe_Garment_%02d'%j,(x,.018,0),cab)
 # A small hook sits over the rail, then a triangular wooden hanger.
 hook=[(.018*math.cos(math.radians(a)),.018*math.sin(math.radians(a))+1.958) for a in range(-45,226,45)]
 for k,((xx,zz),(xx2,zz2)) in enumerate(zip(hook,hook[1:])):rod('Child_Wardrobe_HangerHook_%02d_%02d'%(j,k),(xx,0,zz),(xx2,0,zz2),.0025,brass,garment)
 rod('Child_Wardrobe_HookConnector_%02d'%j,(-.012728,0,1.945272),(0,0,1.934),.0025,brass,garment)
 rod('Child_Wardrobe_HangerNeck_%02d'%j,(0,0,1.934),(0,0,1.894),.0025,brass,garment)
 for k,(a,b) in enumerate([((0,0,1.898),(-.136,0,1.810)),((-.136,0,1.810),(.136,0,1.810)),((.136,0,1.810),(0,0,1.898))]):rod('Child_Wardrobe_Hanger_%02d_%02d'%(j,k),a,b,.004,oak,garment)
 ztop=1.833;bottom=1.02 if long else 1.36
 outline=[(-.035,ztop),(-.100,1.814),(-.158,1.735),(-.153,1.505 if long else 1.655),(-.112,1.493 if long else 1.625),(-.098,1.70),(-.108,bottom),(.108,bottom),(.098,1.70),(.112,1.493 if long else 1.625),(.153,1.505 if long else 1.655),(.158,1.735),(.100,1.814),(.035,ztop),(.020,1.800),(-.020,1.800)]
 clothing=extruded_outline('Child_Wardrobe_Clothing_%02d'%j,outline,.047,ma,garment);clothing['garment_type']='long cardigan' if long else 'short-sleeve shirt'
 if long:
  cube('Child_Wardrobe_CardiganPlacket',(0,-.025,1.407),(.012,.003,.72),ink,garment)
  for b in range(5):
   o=H['cylinder']('Child_Wardrobe_CardiganButton_%02d'%b,(0,-.028,1.68-b*.13),.004,.003,oak,col,8);o.parent=garment;o.rotation_euler.x=math.pi/2
 else:
  cube('Child_Wardrobe_ShirtHem_%02d'%j,(0,-.025,bottom+.018),(.205,.002,.014),ivory if j==2 else cream,garment,.001)
  if j==2:
   for stripe in range(3):cube('Child_Wardrobe_ShirtStripe_%02d'%stripe,(0,-.025,1.44+stripe*.067),(.194,.002,.018),teal,garment)
 # Folded V collar, readable even at room-view distance.
 for sign in [-1,1]:
  collar=extruded_outline('Child_Wardrobe_Collar_%02d_%s'%(j,sign),[(sign*.031,1.833),(sign*.060,1.815),(sign*.041,1.767),(0,1.800)],.004,ivory,garment);collar.location.y=-.026

# Two tidy stacks remain parented to the drawer when it is pulled out.
for stack,x in enumerate([-.255,.255],1):
 for level,ma in enumerate([cream,mustard,teal] if stack==1 else [coral,cream]):
  z=.310+level*.044
  cube('Child_Wardrobe_Folded_%02d_%02d'%(stack,level),(x,-.010,z),(.32,.282,.042),ma,drawer,.012)
  cube('Child_Wardrobe_FoldSeam_%02d_%02d'%(stack,level),(x,-.152,z),(.28,.001,.003),ivory,drawer)

# Three deliberately sparse floor books, away from the entry and mirror return path.
d=sources['SM_Prop_Book_01'];pts=d['v'];lo=Vector([min(p[i] for p in pts) for i in range(3)]);hi=Vector([max(p[i] for p in pts) for i in range(3)])
for j,(loc,angle,ma) in enumerate([((-3.12,-1.89,.016),-18,coral),((-2.71,-1.63,.016),24,mustard)],1):
 # Thin source X becomes vertical, source Z becomes horizontal X.
 vs=[((p.z-(lo.z+hi.z)/2)*.28/(hi.z-lo.z),(p.y-(lo.y+hi.y)/2)*.23/(hi.y-lo.y),(p.x-lo.x)*.022/(hi.x-lo.x)) for p in pts]
 o=mesh('Child_FloorBook_%02d'%j,vs,d['f'],ma,root,bookcol);o.location=loc;o.rotation_euler.z=math.radians(angle);o.data.materials.append(M['CHILD_Art_Paper'])
 for f,u in zip(o.data.polygons,d['uv']):f.material_index=1 if u[0]<.1 else 0
 source_prop(o,'SM_Prop_Book_01');o['decorative_only']=True
# Reuse the open book and its page print geometry already on the writing desk.
orig=s.objects['Child_Desk_OpenBook'];copy=orig.copy();copy.data=orig.data.copy();bookcol.objects.link(copy);copy.name='Child_FloorBook_03_Open';copy.parent=root
copy.location=(-1.91,-.94,.016);copy.rotation_euler.z=math.radians(-24)
for v in copy.data.vertices:v.co*=.80
for child in orig.children:
 cp=child.copy();cp.data=child.data.copy();bookcol.objects.link(cp);cp.name=child.name.replace('Child_Desk_BookPrint','Child_FloorBook_Print');cp.parent=copy;cp.location*=.80
 for v in cp.data.vertices:v.co*=.80
copy['decorative_only']=True

# Correct winding after axis remapping and silhouette extrusion for game-engine culling.
for o in s.objects:
 if o.type=='MESH' and (o.name.startswith(('Child_Wardrobe_Clothing_','Child_Wardrobe_Collar_')) or o.name in ['Child_FloorBook_01','Child_FloorBook_02']):
  bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free();o.data.update()

for o in list(bpy.data.objects):
 if o.get('wardrobe_inspection_asset'):bpy.data.objects.remove(o,do_unlink=True)
for name,loc,target,lens in [
 ('Camera_Wardrobe',(3.10,-.10,1.60),(3.30,-3.23,1.17),38),
 ('Camera_EastWall',(-1.65,-.42,2.05),(4.00,-.37,1.35),25),
 ('Camera_FloorBooks',(-.50,-2.65,2.25),(-2.65,-1.55,.35),35),
 ('Camera_EntryWall',(.75,.95,1.85),(1.7,-3.65,1.35),30),
]:
 cd=bpy.data.cameras.new(name);c=bpy.data.objects.new(name,cd);bpy.data.collections['99_Cameras'].objects.link(c);c.location=loc;H['aim'](c,target);cd.lens=lens
s.frame_set(36);bpy.context.view_layer.update()
s['childhood_wardrobe']='Hinged doors and pull-out drawer: frame 1 closed, 36 open, 60 hold, 95 closed; three hanging garments and five folded clothes'
print(json.dumps({'wardrobe':cab.name,'floor_book_count':3,'objects':len(s.objects)}))
