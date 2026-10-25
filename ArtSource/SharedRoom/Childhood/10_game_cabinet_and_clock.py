"""Half-height storage beside the library, classic console props, and door clock."""
import bpy,math,json
from pathlib import Path
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom');P=BASE/'Childhood'
H={};exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
s=bpy.context.scene;root=s.objects['MOL_SharedRoom_Root'];H.update(scene=s,root=root)
assert s.name=='MOL_ChildhoodBedroom' and 'Child_GameCabinet_Root' not in s.objects
col=H['collection']('16_Childhood_GameCabinet');clockcol=H['collection']('17_Childhood_DoorClock')
M=bpy.data.materials
white=M['MOL_Desk_PaintedWhite'];oak=M['MOL_HoneyOak'];teal=M['CHILD_Box_teal'];paper=M['CHILD_Box_label'];ink=M['CHILD_Box_ink'];coral=M['CHILD_Box_coral']
def linear(h):
 vals=[int(h[i:i+2],16)/255 for i in (0,2,4)]
 return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in vals)
def mat(n,h,rough=.66):return H['material'](n,linear(h),rough)
grey=mat('CHILD_GameConsole_LightGrey','B7B8B2');grey2=mat('CHILD_GameConsole_Lid','C8C9C2');dark=mat('CHILD_GameConsole_Charcoal','363D46')
violet=mat('CHILD_GBA_Indigo','71659D');violetback=mat('CHILD_GBA_Back','514A79');screen=mat('CHILD_GBA_Screen','91A995',.45)
button=mat('CHILD_GBA_Buttons','4B5060');red=mat('CHILD_GameConsole_Red','C47771');green=mat('CHILD_GameConsole_Green','86AC91')
def empty(n,loc,col=col,parent=root):
 o=bpy.data.objects.new(n,None);col.objects.link(o);o.parent=parent;o.location=loc;o['decorative_only']=True;return o
def cube(n,loc,size,ma,parent,col=col,bevel=0):
 o=H['cube'](n,loc,size,ma,col,bevel);o.parent=parent;o['decorative_only']=True;return o
def mesh(n,vs,fs,ma,parent,col=col):
 o=H['mesh'](n,vs,fs,ma,col);o.parent=parent;o['decorative_only']=True;return o
def cyl(n,loc,r,depth,ma,parent,col=col,vertices=16):
 o=H['cylinder'](n,loc,r,depth,ma,col,vertices);o.parent=parent;o['decorative_only']=True;return o
def src(short):
 name='SM_Prop_'+short
 if name not in bpy.data.objects:
  before=set(bpy.data.objects)
  bpy.ops.import_scene.fbx(filepath='E:/Portfolio4/Assets/Synty/PolygonTown/Models/Props/'+name+'.fbx',use_image_search=False)
  bpy.context.view_layer.update()
  for o in set(bpy.data.objects)-before:o['gamecabinet_inspection_asset']=True
 return bpy.data.objects[name]
def adapt(source,n,loc,size,parent,mats,choose=None,col=col):
 pts=[source.matrix_world@v.co for v in source.data.vertices]
 lo=Vector([min(p[i] for p in pts) for i in range(3)]);hi=Vector([max(p[i] for p in pts) for i in range(3)])
 center=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
 verts=[tuple((p[i]-center[i])*size[i]/(hi[i]-lo[i]) for i in range(3)) for p in pts]
 o=mesh(n,verts,[tuple(f.vertices) for f in source.data.polygons],None,parent,col);o.location=loc
 for ma in mats:o.data.materials.append(ma)
 uv=source.data.uv_layers.active
 for f in o.data.polygons:
  sf=source.data.polygons[f.index]
  u=tuple(sum(uv.data[i].uv[a] for i in sf.loop_indices)/len(sf.loop_indices) for a in (0,1)) if uv else (0,0)
  if choose:f.material_index=choose(f,u)
 o['source_asset']='Assets/Synty/PolygonTown/Models/Props/'+source.name+'.fbx';o['asset_owner']='Synty Studios / existing project assets'
 return o

# Matches the library depth and faces +X, without entering the window or rug area.
cab=empty('Child_GameCabinet_Root',(-3.85,-1.30,.015));cab.rotation_euler.z=math.pi/2
cab['dimensions_m']=[1.26,.46,.98];cab['contents']='Grey PS-inspired console and controller; indigo GBA-inspired handheld'
body=adapt(src('TVCabinet_02'),'Child_GameCabinet_Body',(0,0,0),(1.26,.46,.98),cab,[white,oak,teal],
 lambda f,u:1 if f.center.z>.86 else 2 if f.center.y>.17 and abs(f.normal.y)>.75 else 0)
cube('Child_GameCabinet_MidShelf',(0,-.012,.526),(1.09,.402,.028),oak,cab,bevel=.003)
cab['upper_shelf_top_local_z']=.54
cab['lower_shelf_top_local_z']=.1964749247*.98/.7434840202
# A modest pair of bottom drawers keeps it a storage cabinet, while games remain visible above.
for i,x in enumerate([-.273,.273]):
 drawer=empty('Child_GameCabinet_Drawer_%02d'%i,(x,-.008,.265),parent=cab)
 cube('Child_GameCabinet_DrawerBase_%02d'%i,(0,0,.013),(.508,.365,.026),white,drawer)
 cube('Child_GameCabinet_DrawerFront_%02d'%i,(0,-.185,.114),(.508,.025,.228),white,drawer,bevel=.004)
 cube('Child_GameCabinet_DrawerBack_%02d'%i,(0,.167,.114),(.508,.02,.228),white,drawer)
 for side in [-1,1]:cube('Child_GameCabinet_DrawerSide_%02d_%s'%(i,side),(side*.244,0,.114),(.02,.335,.228),white,drawer)
 cube('Child_GameCabinet_DrawerPull_%02d'%i,(0,-.207,.133),(.13,.025,.019),oak,drawer,bevel=.003)

# Classic grey PS silhouette, adapted from a project console shell.
ps=empty('Child_PS_Console',(-.295,.042,.54),parent=cab)
ps['design_reference']='Classic grey PlayStation: disc lid, ports and controller; stylized interpretation'
adapt(src('Game_Console_01'),'Child_PS_Shell',(0,0,0),(.33,.235,.062),ps,[grey])
cube('Child_PS_TopPlate',(0,0,.0635),(.316,.224,.009),grey,ps,bevel=.004)
cyl('Child_PS_DiscSeam',(0,.006,.0687),.092,.0014,dark,ps,vertices=24)
cyl('Child_PS_DiscLid',(0,.006,.0708),.0895,.003,grey2,ps,vertices=24)
for n,x in [('Power',-.126),('Open',.126)]:cyl('Child_PS_'+n+'Button',(x,-.049,.0715),.013,.004,grey2,ps,vertices=12)
cyl('Child_PS_ResetButton',(-.126,.001,.071),.0075,.003,grey2,ps,vertices=12)
cyl('Child_PS_PowerLED',(-.126,-.078,.069),.0028,.001,green,ps,vertices=8)
for i,x in enumerate([-.069,.069]):
 cube('Child_PS_ControllerPort_%02d'%i,(x,-.1183,.023),(.052,.002,.016),dark,ps,bevel=.002)
 cube('Child_PS_MemorySlot_%02d'%i,(x,-.1185,.046),(.057,.002,.006),dark,ps)
for side in [-1,1]:
 for j in range(6):cube('Child_PS_Vent_%s_%02d'%(side,j),(side*.157,.035+j*.011,.039),(.0015,.006,.015),dark,ps)
# Small restrained geometric maker mark on the disc lid.
cube('Child_PS_DiscMark',(0,.016,.0728),(.021,.012,.0007),dark,ps,bevel=.001)

controller=empty('Child_PS_Controller',(-.295,-.132,.54),parent=cab)
adapt(src('Game_Controller_01'),'Child_PS_ControllerBody',(0,0,0),(.17,.116,.039),controller,[grey,dark],lambda f,u:1 if .29<u[1]<.315 else 0)
cube('Child_PS_DPad_V',(-.046,.017,.035),(.008,.025,.004),dark,controller,bevel=.001)
cube('Child_PS_DPad_H',(-.046,.017,.035),(.025,.008,.004),dark,controller,bevel=.001)
for name,x,y,ma in [('Triangle',.046,.029,green),('Circle',.058,.017,red),('Cross',.046,.005,M['CHILD_Block_Blue']),('Square',.034,.017,violet)]:
 cyl('Child_PS_Controller_'+name,(x,y,.036),.0048,.003,ma,controller,vertices=10)
for x in [-.012,.012]:cube('Child_PS_ControllerStart_%s'%x,(x,.014,.034),(.009,.004,.003),dark,controller)

# GBA: a bevelled horizontally oriented handheld, screen and controls toward the open front.
gba=empty('Child_GBA_Handheld',(.29,-.035,.587),parent=cab)
gba.rotation_euler.x=math.radians(-15)
gba['design_reference']='Original horizontal Game Boy Advance silhouette, indigo shell and L/R shoulders'
outline=[(-.078,.055),(.078,.055),(.095,.047),(.103,.030),(.101,-.025),(.090,-.043),(.067,-.055),(-.067,-.055),(-.090,-.043),(-.101,-.025),(-.103,.030),(-.095,.047)]
# Extruded polygon in the XZ plane; -Y is the face. Small nested bevel rings soften the silhouette.
vs=[]
for scale,y in [(.93,.016),(1,.011),(1,-.011),(.94,-.017)]:vs.extend((x*scale,y,z*scale) for x,z in outline)
N=len(outline);fs=[]
fs.append(tuple(range(N-1,-1,-1)))
for k in range(3):
 for i in range(N):fs.append((k*N+i,k*N+(i+1)%N,(k+1)*N+(i+1)%N,(k+1)*N+i))
fs.append(tuple(range(3*N,4*N)))
shell=mesh('Child_GBA_Shell',vs,fs,violet,gba);shell.data.materials.append(violetback)
for f in shell.data.polygons:
 if f.index<=N:f.material_index=1
cube('Child_GBA_ScreenBezel',(0,-.019,.006),(.111,.005,.080),dark,gba,bevel=.004)
cube('Child_GBA_LCD',(0,-.022,.010),(.088,.001,.058),screen,gba,bevel=.002)
# A few simple pixel-shaped elements read as a paused game screen.
cube('Child_GBA_ScreenHorizon',(0,-.0228,-.009),(.082,.0005,.003),teal,gba)
for j,(x,z,w,h) in enumerate([(-.029,-.005,.015,.009),(-.007,-.003,.013,.013),(.017,-.005,.017,.009),(.029,.024,.009,.008)]):
 cube('Child_GBA_ScreenPixel_%02d'%j,(x,-.0229,z),(w,.0005,h),ink if j<3 else paper,gba)
cube('Child_GBA_Dpad_V',(-.075,-.020,.005),(.009,.006,.031),button,gba,bevel=.001)
cube('Child_GBA_Dpad_H',(-.075,-.020,.005),(.031,.006,.009),button,gba,bevel=.001)
for n,x,z in [('A',.082,.018),('B',.065,.002)]:
 o=cyl('Child_GBA_'+n,(x,-.020,z),.007,.006,button,gba,vertices=12);o.rotation_euler.x=math.pi/2
for i,x in enumerate([-.080,-.060]):cube('Child_GBA_SelectStart_%02d'%i,(x,-.019,-.034),(.012,.004,.004),button,gba,bevel=.001)
for side in [-1,1]:cube('Child_GBA_Shoulder_%s'%side,(side*.071,.003,.052),(.040,.026,.009),grey2,gba,bevel=.003)
for i in range(4):cube('Child_GBA_Speaker_%02d'%i,(.065+i*.006,-.0198,-.030),(.002,.001,.016),dark,gba)
led=cyl('Child_GBA_PowerLED',(.094,-.018,.038),.002,.002,green,gba,vertices=8);led.rotation_euler.x=math.pi/2
cube('Child_GBA_StandBase',(.29,-.022,.546),(.16,.09,.012),oak,cab,bevel=.004)
stand=cube('Child_GBA_StandBack',(.29,.016,.583),(.13,.012,.063),oak,cab,bevel=.002);stand.rotation_euler.x=math.radians(-15)
cube('Child_GBA_StandLip',(.29,-.063,.558),(.16,.009,.025),oak,cab,bevel=.002)
# Settle the tilted handheld on the stand and keep the lip outside its front shell.
bpy.context.view_layer.update();inv=cab.matrix_world.inverted()
points=[inv@(o.matrix_world@v.co) for o in gba.children_recursive if o.type=='MESH' for v in o.data.vertices]
gba.location.z+=.552-min(p.z for p in points)
stand.location=gba.location+gba.rotation_euler.to_matrix()@Vector((0,.024,-.027));stand.rotation_euler=gba.rotation_euler
s.objects['Child_GBA_StandLip'].location.y=-.072
standbase=s.objects['Child_GBA_StandBase'];standbase.location.y=-.025
for v in standbase.data.vertices:v.co.y*=.11/.09
controllerbody=s.objects['Child_PS_ControllerBody']
for o in controller.children:
 if o==controllerbody or o.type!='MESH':continue
 hit,p,n,idx=controllerbody.ray_cast(Vector((o.location.x,o.location.y,.2)),Vector((0,0,-1)))
 if hit:o.location.z=p.z-min(v.co.z for v in o.data.vertices)+.0005

# Reuse the wall-clock housing, with crisp geometry for the dial and hands.
clock=empty('Child_DoorClock_Root',(0,-3.720,2.48),clockcol);clock.rotation_euler.z=math.pi
clock['placement']='Centered above the entry door';clock['diameter_m']=.44;clock['display_time']='10:10, decorative static hands'
clockbody=adapt(src('Clock_01'),'Child_DoorClock_Body',(0,0,0),(.44,.049,.44),clock,[white,paper],lambda f,u:1 if 24<=f.index<=35 else 0,clockcol)
for i in range(12):
 a=i*math.pi/6
 tick=cube('Child_DoorClock_Tick_%02d'%i,(.166*math.sin(a),-.0254,.22+.166*math.cos(a)),(.008,.0015,.026 if i%3==0 else .018),ink,clock,clockcol)
 tick.rotation_euler.y=a
for name,angle,length,width,ma in [('Hour',-55,.102,.010,ink),('Minute',60,.142,.0075,ink),('Second',185,.156,.003,coral)]:
 a=math.radians(angle);o=cube('Child_DoorClock_'+name,(length*.44*math.sin(a),-.028-(.001 if name=='Second' else 0),.22+length*.44*math.cos(a)),(width,.002,length),ma,clock,clockcol)
 o.rotation_euler.y=a
hub=cyl('Child_DoorClock_Hub',(0,-.031,.22),.009,.004,oak,clock,clockcol,12);hub.rotation_euler.x=math.pi/2

# Remove only the temporary inspection assets and the isolated preview scene.
pv=bpy.data.scenes.get('_GameCabinet_AssetPreview')
if pv:
 for o in list(pv.objects):bpy.data.objects.remove(o,do_unlink=True)
 bpy.data.scenes.remove(pv)
for o in list(bpy.data.objects):
 if o.get('gamecabinet_inspection_asset'):bpy.data.objects.remove(o,do_unlink=True)
for name,loc,target,lens in [
 ('Camera_GameCabinet',(-1.65,-.90,1.34),(-3.82,-1.34,.56),48),
 ('Camera_DoorClock',(1.65,-.10,2.4),(0,-3.67,2.32),42),
 ('Camera_LibraryStorage',(-.35,.16,2.15),(-3.86,-2.02,.98),35),
]:
 cd=bpy.data.cameras.new(name);c=bpy.data.objects.new(name,cd);bpy.data.collections['99_Cameras'].objects.link(c)
 c.location=loc;H['aim'](c,target);cd.lens=lens
s['childhood_game_corner']='Half-height cabinet next to library, PS-inspired console and GBA-inspired handheld; clock above entry'
s.camera=s.objects['Camera_LibraryStorage'];s.render.resolution_x=1400;s.render.resolution_y=1100
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':
  space=area.spaces.active;space.use_local_camera=False;space.region_3d.view_perspective='CAMERA'
  space.region_3d.view_camera_zoom=0;space.region_3d.view_camera_offset=(0,0)
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(P/'MirrorOfLife_ChildhoodRoom.blend'))
print(json.dumps({'cabinet':list(cab.location),'size':[1.26,.46,.98],'clock':list(clock.location),'objects':len(s.objects)}))
