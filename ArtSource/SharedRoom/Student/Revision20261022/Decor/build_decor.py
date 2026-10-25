"""Independent Student V2 decor module. Never open/save the main room or edit Unity assets."""
import bpy, math, random, json, hashlib, bmesh
from pathlib import Path
from mathutils import Vector, Matrix
OUT=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Revision20261022/Decor')
CHILD=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend')
MAIN=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend')
HASHES={str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in (CHILD,MAIN)}
random.seed(32622)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene;scene.name='Student_Decor_Revision'
col=bpy.data.collections.new('Student_Decor_Revision');scene.collection.children.link(col)
def empty(name,parent=None,pos=(0,0,0),rot=0):
 o=bpy.data.objects.new('StudentV2_'+name,None);col.objects.link(o);o.parent=parent;o.location=pos;o.rotation_euler.z=rot;return o
ROOT=empty('Decor_Root');ROOT['module']='Student_Decor_Revision';ROOT['unit']='metre'
def mat(name,c,rough=.8,metal=0):
 m=bpy.data.materials.new('StudentV2_'+name);m.diffuse_color=(*c,1);m.use_nodes=True
 n=m.node_tree.nodes.get('Principled BSDF');n.inputs['Base Color'].default_value=(*c,1);n.inputs['Roughness'].default_value=rough;n.inputs['Metallic'].default_value=metal
 return m
P={n:mat(n,c) for n,c in {'Paper':(.79,.73,.60),'Chalk':(.87,.85,.75),'Ink':(.025,.043,.055),'Navy':(.043,.087,.12),'Teal':(.075,.25,.25),'Cobalt':(.11,.24,.37),'Sky':(.38,.58,.60),'Ochre':(.63,.40,.12),'Clay':(.48,.16,.11),'Coral':(.68,.30,.21),'Blush':(.65,.43,.39),'Sage':(.32,.43,.27),'Moss':(.13,.23,.14),'Sand':(.54,.43,.28),'Purple':(.26,.19,.31),'Tape':(.67,.59,.39)}.items()}
def mesh(name,verts,faces,material,parent=ROOT):
 me=bpy.data.meshes.new('StudentV2_'+name+'_Mesh');me.from_pydata(verts,[],faces);me.materials.append(material)
 bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(me);bm.free()
 o=bpy.data.objects.new('StudentV2_'+name,me);col.objects.link(o);o.parent=parent;return o
def box(name,center,size,material,parent=ROOT,bevel=0):
 x,y,z=center;hx,hy,hz=[v/2 for v in size]
 v=[(x+a*hx,y+b*hy,z+c*hz) for a,b,c in [(-1,-1,-1),(-1,-1,1),(-1,1,-1),(-1,1,1),(1,-1,-1),(1,-1,1),(1,1,-1),(1,1,1)]]
 o=mesh(name,v,[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)],material,parent)
 if bevel:
  mod=o.modifiers.new('One_segment_soft_edge','BEVEL');mod.width=bevel;mod.segments=1
 return o
def panel(name,pts,material,parent,depth=.001,y=-.009):
 n=len(pts);vs=[(x,y,z) for x,z in pts]+[(x,y+depth,z) for x,z in pts]
 return mesh(name,vs,[tuple(range(n)),tuple(reversed(range(n,2*n)))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],material,parent)
def disc(name,x,z,r,material,parent,y=-.011,sy=1,segments=32):
 return panel(name,[(x+r*math.cos(i*math.tau/segments),z+r*sy*math.sin(i*math.tau/segments)) for i in range(segments)],material,parent,y=y)
def line(name,points,width,material,parent,y=-.014):
 for k,((a,b),(c,d)) in enumerate(zip(points,points[1:])):
  dx,dz=c-a,d-b;l=math.hypot(dx,dz)
  if l<1e-6:continue
  ox,oz=-dz/l*width/2,dx/l*width/2
  panel(name+str(k),[(a+ox,b+oz),(c+ox,d+oz),(c-ox,d-oz),(a-ox,b-oz)],material,parent,y=y)
def ring(name,x,z,r,width,material,parent,y=-.014,sy=1,a0=0,a1=math.tau):
 points=[(x+r*math.cos(a0+(a1-a0)*i/48),z+r*sy*math.sin(a0+(a1-a0)*i/48)) for i in range(49)]
 line(name,points,width,material,parent,y)
font=bpy.data.fonts.load('C:/Windows/Fonts/msyhbd.ttc')
font_regular=bpy.data.fonts.load('C:/Windows/Fonts/msyh.ttc')
def text(name,body,pos,size,material,parent,max_width=None,bold=False):
 c=bpy.data.curves.new('StudentV2_'+name+'_Type','FONT');c.body=body;c.font=font if bold else font_regular;c.size=size;c.align_x='CENTER';c.align_y='CENTER';c.extrude=.00025;c.resolution_u=2
 o=bpy.data.objects.new('StudentV2_'+name,c);col.objects.link(o);o.parent=parent;o.location=pos;o.rotation_euler.x=math.pi/2;c.materials.append(material)
 bpy.context.view_layer.update()
 if max_width and o.dimensions.x>max_width:o.scale*=max_width/o.dimensions.x
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH');return bpy.context.object
def poster_art(root,idx):
 # Each design uses its own illustrated silhouette/composition, not a recoloured blank.
 ink=P['Ink'];cream=P['Chalk'];orange=P['Ochre'];coral=P['Coral'];blue=P['Cobalt'];teal=P['Teal']
 if idx==0: # lunar courier: lunar horizon, lander and orbital trail
  disc('Lunar_Moon',.10,.17,.28,cream,root);disc('Lunar_Crater',.22,.25,.065,P['Sand'],root,y=-.013)
  panel('Lunar_Horizon',[(-.44,-.23),(-.44,-.07),(-.22,.02),(.06,-.08),(.30,.02),(.44,-.06),(.44,-.23)],blue,root,y=-.016)
  panel('Lunar_Lander',[(-.13,-.05),(-.06,.13),(.02,.13),(.09,-.05)],coral,root,y=-.019)
  box('Lunar_Window',(-.02,-.023,.065),(.04,.002,.035),cream,root)
  line('Lunar_Legs',[(-.12,-.04),(-.17,-.12),(-.22,-.12)],.018,cream,root);line('Lunar_Legs2',[(.08,-.04),(.13,-.12),(.18,-.12)],.018,cream,root)
  ring('Lunar_Orbit',-.06,.21,.36,.009,orange,root,sy=.36,a0=.2,a1=2.8)
 elif idx==1: # rainy noir cinema
  for i in range(9):
   h=.15+.05*((i*7)%5);x=-.43+i*.105;box('Rain_Building'+str(i),(x,-.01,-.05+h/2),(.077,.002,h),P['Cobalt'] if i%2 else P['Ink'],root)
   for z in (.03,.10,.17):box('Rain_Window', (x,-.014,z),(.015,.002,.022),orange,root)
  for i in range(12):line('Rain_Streak',[(-.42+i*.075,.42),(-.47+i*.075,.20)],.006,P['Sky'],root,y=-.017)
  panel('Rain_Umbrella',[(-.22,.01),(-.18,.11),(-.08,.17),(.02,.11),(.06,.01)],coral,root,y=-.022)
  line('Rain_Person',[(-.08,.01),(-.08,-.20)],.026,cream,root,y=-.023);line('Rain_Puddle',[(-.25,-.22),(.14,-.22)],.015,P['Sky'],root)
 elif idx==2: # ocean whale/sonar
  for z in (-.17,-.06,.05):line('Sea_Wave',[(x,z+.035*math.sin(x*13)) for x in [-.43+i*.02 for i in range(44)]],.014,P['Sky'],root)
  panel('Sea_Whale',[(-.33,.17),(-.20,.30),(.02,.30),(.20,.20),(.29,.29),(.33,.39),(.39,.23),(.31,.12),(.16,.10),(-.08,.07),(-.27,.10)],P['Chalk'],root,y=-.019)
  disc('Sea_Eye',-.22,.20,.012,ink,root,y=-.023);ring('Sea_Sonar',.11,.24,.29,.009,orange,root,sy=.75,a0=-1.2,a1=.5)
 elif idx==3: # ochre mountain pilgrimage
  disc('Mountain_Sun',.20,.32,.10,coral,root)
  panel('Mountain_Back',[(-.44,-.22),(-.15,.40),(.23,-.22)],P['Sand'],root,y=-.013)
  panel('Mountain_Main',[(-.18,-.22),(.17,.33),(.43,-.22)],P['Ink'],root,y=-.017)
  panel('Mountain_Snow',[(-.008,.05),(.17,.33),(.30,.06),(.14,.14)],cream,root,y=-.02)
  line('Mountain_Path',[(-.35,-.23),(-.13,-.12),(-.19,-.04),(-.04,.02)],.017,orange,root,y=-.024)
  disc('Mountain_Hiker',-.2,-.045,.022,coral,root,y=-.025)
 elif idx==4: # orbit racing game
  for r in (.16,.27,.38):ring('Orbit_Track',0,.10,r,.025,cream,root,sy=.64)
  panel('Orbit_Ship',[(.09,.05),(.16,.32),(.22,.05),(.16,.10)],coral,root,y=-.020)
  line('Orbit_Trail',[(.16,.03),(.12,-.04),(.08,-.09)],.023,orange,root,y=-.021)
  for x,z in [(-.34,.36),(.33,.38),(-.25,-.21)]:disc('Orbit_Star',x,z,.012,orange,root)
 elif idx==5: # perspective puzzle staircase
  for i in range(6):
   x=-.32+i*.09;z=-.18+i*.09
   panel('Stair_Front',[(x,z),(x+.17,z),(x+.17,z+.065),(x,z+.065)],P['Cobalt'],root,y=-.011-i*.001)
   panel('Stair_Top',[(x,z+.065),(x+.17,z+.065),(x+.23,z+.12),(x+.06,z+.12)],cream,root,y=-.018-i*.001)
  disc('Stair_Door',.27,.43,.07,orange,root,y=-.025)
  line('Stair_Traveler',[(-.20,-.03),(-.20,.025)],.02,coral,root,y=-.028)
 elif idx==6: # botanical game: growing planet
  disc('Garden_Planet',0,-.03,.22,P['Sage'],root);panel('Garden_PlanetShadow',[(-.21,-.03),(.21,-.03),(.14,-.20),(-.11,-.23)],teal,root,y=-.014)
  line('Garden_Stem',[(0,.01),(-.03,.19),(0,.38)],.018,cream,root,y=-.020)
  for x,z,s in [(-.09,.16,-1),(.07,.24,1),(-.06,.32,-1)]:panel('Garden_Leaf',[(0,z-.04),(x+s*.07,z+.04),(x+s*.025,z+.075)],orange,root,y=-.024)
  ring('Garden_Atmosphere',0,-.03,.31,.01,P['Sky'],root,sy=.72)
 elif idx==7: # desert road film
  disc('Road_Sunset',0,.29,.17,coral,root)
  panel('Road_Mesa',[(-.44,-.05),(-.44,.13),(-.34,.13),(-.32,.24),(-.17,.24),(-.13,-.05)],P['Sand'],root)
  panel('Road_Mesa2',[(.18,-.05),(.22,.18),(.38,.18),(.44,.04),(.44,-.05)],P['Clay'],root)
  panel('Road_Perspective',[(-.31,-.24),(-.025,.13),(.025,.13),(.30,-.24)],P['Ink'],root,y=-.019)
  for i in range(5):line('Road_Mark',[(0,-.21+i*.058),(0,-.18+i*.058)],.008+i*.001,cream,root,y=-.023)
  box('Road_Car',(.08,-.026,-.15),(.11,.002,.06),P['Sky'],root)
 elif idx==8: # game submarine ruins
  for i in range(5):
   x=-.35+i*.17;box('Ruins_Pillar',(x,-.011,.02),(.055,.002,.33+.04*(i%2)),teal,root)
  ring('Ruins_Gate',0,.15,.22,.027,orange,root,sy=1.0,a0=0,a1=math.pi)
  panel('Ruins_Sub',[(-.25,-.12),(-.19,-.04),(-.01,-.04),(.08,-.11),(.01,-.17),(-.18,-.17)],cream,root,y=-.022)
  for x in (-.16,-.08):disc('Ruins_Port',x,-.10,.025,blue,root,y=-.026)
  for x,z in [(.11,.04),(.18,.17),(.12,.29)]:ring('Ruins_Bubble',x,z,.023,.006,P['Sky'],root)
 elif idx==9: # moonlit train cinema
  disc('Train_Moon',.20,.31,.12,cream,root)
  for i in range(6):
   x=-.42+i*.16;panel('Train_Pine',[(x-.10,-.12),(x,.20+(i%2)*.1),(x+.10,-.12)],P['Moss'],root)
  box('Train_Car',(-.06,-.020,-.07),(.52,.003,.16),coral,root)
  for x in (-.24,-.10,.04):box('Train_Window',(x,-.024,-.03),(.075,.002,.065),orange,root)
  for x in (-.25,-.10,.05):disc('Train_Wheel',x,-.17,.035,ink,root,y=-.025)
  line('Train_Rail',[(-.43,-.22),(.43,-.22)],.016,cream,root,y=-.023)
 elif idx==10: # broadcast tower science fiction
  for r in (.12,.24,.35):ring('Signal_Radio',0,.24,r,.012,P['Sky'],root,sy=.6,a0=.1,a1=3.04)
  panel('Signal_Tower',[(-.12,-.23),(-.025,.30),(.025,.30),(.12,-.23)],cream,root,y=-.02)
  for z,w in [(-.12,.17),(.0,.12),(.13,.07)]:line('Signal_Cross',[(-w/2,z),(w/2,z)],.018,ink,root,y=-.024)
  disc('Signal_Lamp',0,.33,.035,coral,root,y=-.026)
 elif idx==11: # phoenix flight platform game
  disc('Bird_Sun',0,.18,.23,orange,root)
  panel('Bird_Wing',[(-.40,.29),(-.11,.13),(0,.02),(.10,.14),(.40,.34),(.20,.03),(.06,-.08),(0,-.19),(-.09,-.05),(-.28,.02)],P['Clay'],root,y=-.019)
  panel('Bird_Body',[(-.045,.16),(.045,.16),(.07,-.05),(0,-.18),(-.055,-.04)],cream,root,y=-.022)
  panel('Bird_Beak',[(.02,.17),(.10,.13),(.025,.105)],ink,root,y=-.026)
 elif idx==12: # mystery eye / concentric camera shutter
  panel('Eye_Outline',[(-.41,.10),(-.22,.28),(0,.34),(.24,.26),(.41,.10),(.22,-.08),(0,-.14),(-.25,-.06)],cream,root)
  disc('Eye_Iris',0,.10,.17,teal,root,y=-.019);disc('Eye_Pupil',0,.10,.08,ink,root,y=-.023)
  disc('Eye_Glint',-.045,.16,.025,orange,root,y=-.025)
  for i in range(8):a=i*math.tau/8;line('Eye_Shutter',[(.1*math.cos(a),.10+.1*math.sin(a)),(.17*math.cos(a+.25),.10+.17*math.sin(a+.25))],.012,blue,root,y=-.022)
 elif idx==13: # tabletop adventure game map / fortress
  for x in (-.24,0,.24):box('Castle_Tower',(x,-.012,.09),(.13,.002,.32),P['Sand'],root)
  box('Castle_Wall',(0,-.014,.015),(.64,.002,.17),orange,root)
  for x in (-.30,-.18,-.06,.06,.18,.30):box('Castle_Crenel',(x,-.015,.13),(.07,.003,.06),cream,root)
  panel('Castle_Gate',[(-.055,-.07),(-.055,.04),(0,.08),(.055,.04),(.055,-.07)],ink,root,y=-.02)
  line('Castle_MapPath',[(-.37,-.22),(-.12,-.17),(.02,-.23),(.34,-.17)],.012,coral,root)
  text('Castle_Die','20',(.27,-.027,.34),.10,cream,root,.18,True)

titles=[('LUNAR POST','月面邮差','AN ORIGINAL SCI-FI FILM','Navy'),('RAIN AT NINE','九点的雨','A CITY AFTER DARK','Sky'),('BLUE BELOW','深蓝之下','AN OCEAN JOURNEY','Teal'),('THE LAST RIDGE','最后一座山','A JOURNEY ON FOOT','Paper'),('ORBIT RUNNER','环轨竞速','AN ORIGINAL RACING GAME','Navy'),('PAPER STAIRS','纸上阶梯','A PERSPECTIVE PUZZLE','Purple'),('SMALL PLANET','小小星球','GROW A WORLD OF YOUR OWN','Navy'),('DUST ROAD','尘土公路','AN ORIGINAL ROAD FILM','Paper'),('TIDE VAULT','潮汐秘境','EXPLORE THE LOST DEPTHS','Cobalt'),('MIDNIGHT LINE','午夜列车','THE FINAL TRAIN HOME','Navy'),('THE SIGNAL','远方信号','SOMEONE IS LISTENING','Purple'),('EMBER FLIGHT','余烬之翼','AN ORIGINAL ADVENTURE','Paper'),('AFTERIMAGE','视线之外','AN ORIGINAL MYSTERY','Clay'),('TINY KINGDOM','袖珍王国','ROLL INTO AN ADVENTURE','Moss')]
posters=[]
for i,(title,zh,subtitle,bg) in enumerate(titles):
 if i<6:pos=(-3.80+1.50*i,6.085,3.59);rot=0
 elif i<10:pos=(-4.875,-5.0+1.90*(i-6),3.50);rot=math.pi/2
 else:pos=([-3.65,-2.10,1.80,3.55][i-10],-6.085,3.46);rot=math.pi
 r=empty('Poster_%02d_%s'%(i+1,title.replace(' ','_')),ROOT,pos,rot);r.scale=(1.06,1,1.06)
 box('Poster_Paper_%02d'%i,(0,0,0),(1.02,.005,1.34),P['Paper'],r)
 box('Poster_Print_%02d'%i,(0,-.0045,0),(.96,.002,1.28),P[bg],r)
 poster_art(r,i)
 light=P['Ink'] if bg in ('Paper','Sky') else P['Chalk']
 text('Poster_Title_%02d'%i,title,(0,-.035,-.365),.093,light,r,.88,True)
 text('Poster_Chinese_%02d'%i,zh,(0,-.035,-.485),.053,light,r,.82)
 text('Poster_Subtitle_%02d'%i,subtitle,(0,-.035,.565),.033,light,r,.88)
 text('Poster_Credits_%02d'%i,'STUDENT CINEMA / PLAY CLUB  ·  %02d'%(i+1),(0,-.035,-.575),.024,light,r,.88)
 for x,z in [(-.39,.61),(.39,.61)]:box('Poster_Tape_%02d'%i,(x,-.042,z),(.12,.002,.045),P['Tape'],r)
 r['original_poster_title']=title;r['poster_kind']='film' if i in (0,1,2,3,7,9,10,12) else 'game'
 posters.append(r)

def hprism(name,outline,z0,z1,material,parent):
 n=len(outline);vs=[(x,y,z) for z in (z0,z1) for x,y in outline]
 return mesh(name,vs,[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],material,parent)
def ellipsoid(name,pos,radii,material,parent,segments=12,rings=6):
 vs=[(pos[0]+radii[0]*math.sin(math.pi*j/rings)*math.cos(math.tau*i/segments),pos[1]+radii[1]*math.sin(math.pi*j/rings)*math.sin(math.tau*i/segments),pos[2]+radii[2]*math.cos(math.pi*j/rings)) for j in range(rings+1) for i in range(segments)]
 fs=[(j*segments+i,j*segments+(i+1)%segments,(j+1)*segments+(i+1)%segments,(j+1)*segments+i) for j in range(rings) for i in range(segments)]
 return mesh(name,vs,fs,material,parent)
def tube(name,a,b,r,material,parent,sides=6):
 a,b=Vector(a),Vector(b);d=(b-a).normalized();u=d.cross(Vector((0,0,1)))
 if u.length<1e-6:u=d.cross(Vector((0,1,0)))
 u.normalize();v=d.cross(u);vs=[p+r*(math.cos(i*math.tau/sides)*u+math.sin(i*math.tau/sides)*v) for p in (a,b) for i in range(sides)]
 fs=[tuple(reversed(range(sides))),tuple(range(sides,2*sides))]+[(i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides)]
 return mesh(name,vs,fs,material,parent)
def htube(name,points,r,material,parent):
 for i,(a,b) in enumerate(zip(points,points[1:])):tube(name+str(i),a,b,r,material,parent)

sole=mat('Footwear_Rubber',(.70,.67,.55),.93);fabric=mat('Footwear_OffWhiteCanvas',(.69,.70,.65),.93)
bluecloth=mat('Footwear_MutedBlue',(.10,.23,.30),.88);brick=mat('Footwear_BrickSuede',(.40,.19,.14),.94)
inside=mat('Footwear_InnerShadow',(.035,.045,.035),1);laces=mat('Footwear_Laces',(.83,.80,.69),.95)
def shoe(name,pos,rot,style=0):
 r=empty(name,ROOT,pos,rot);length=.32 if style==0 else .305;width=.126
 outline=[(-.045,-length*.48),(-.060,-length*.27),(-.062,length*.15),(-.045,length*.43),(0,length*.51),(.046,length*.43),(.063,length*.15),(.055,-length*.32),(.04,-length*.48)]
 hprism(name+'_Outsole',outline,0,.025,sole,r);hprism(name+'_Midsole',[(x*.98,y*.99) for x,y in outline],.025,.044,fabric,r)
 ellipsoid(name+'_Toe',(0,.080,.072),(.060,.086,.037),fabric if style==0 else brick,r)
 ellipsoid(name+'_Heel',(0,-.080,.090),(.059,.062,.063 if style==0 else .045),bluecloth if style==0 else brick,r)
 box(name+'_Tongue',(0,-.001,.112),(.048,.100,.028),fabric,r,.008)
 # Dark recessed cuff bounded by visible padded collar.
 ellipsoid(name+'_CuffHole',(0,-.080,.130 if style==0 else .113),(.039,.039,.005),inside,r)
 for i in range(13):
  a=math.tau*i/12;b=math.tau*(i+1)/12;z=.133 if style==0 else .116
  tube(name+'_Collar',(math.cos(a)*.049,-.08+math.sin(a)*.047,z),(math.cos(b)*.049,-.08+math.sin(b)*.047,z),.009,fabric if style==0 else brick,r)
 for j in range(5):
  y=-.045+j*.019;z=.128-abs(y)*.08
  tube(name+'_LaceA',(-.025,y,z),(.025,y+.013,z),.0023,laces,r)
  tube(name+'_LaceB',(.025,y,z),(-.025,y+.013,z),.0023,laces,r)
 for side in (-1,1):
  # Graphic side panels and segmented sole tread make the pair read as trainers.
  box(name+'_SideStripe',(side*.060,.015,.074),(.005,.104,.018),bluecloth if style==0 else P['Sand'],r)
  for j in range(7):box(name+'_SoleTread',(side*.059,-.105+j*.034,.013),(.008,.016,.014),P['Sand'],r)
 r['decor_type']='high_top_canvas_sneaker' if style==0 else 'low_top_running_shoe';return r
shoes=[shoe('BlueSneaker_Left',(-4.53,-1.53,.017),-.08,0),shoe('BlueSneaker_Right',(-4.27,-1.57,.017),.10,0),shoe('BrickTrainer_Left',(-4.50,-.98,.017),.17,1),shoe('BrickTrainer_Right',(-4.24,-1.04,.017),-.15,1)]

leather=mat('Glove_WornTanLeather',(.38,.22,.10),.92);leatherlight=mat('Glove_EdgeLeather',(.52,.34,.17),.90);leatherdark=mat('Glove_Pocket',(.16,.078,.032),.97)
glove=empty('BaseballGlove_Root',ROOT,(-4.04,-2.09,.017),-.36)
ellipsoid('Glove_Palm',(0,-.015,.063),(.105,.11,.055),leather,glove)
ellipsoid('Glove_DeepPocket',(-.012,.018,.105),(.069,.073,.012),leatherdark,glove)
for i in range(4):
 x=-.080+i*.05;y=.100+(.017 if i in (1,2) else 0);finger=ellipsoid('Glove_Finger_%d'%i,(x,y,.080),(.027,.103-.008*abs(i-1.5),.033),leather,glove)
 for s in (-1,1):htube('Glove_FingerSeam',[(x+s*.022,y-.07,.098),(x+s*.022,y+.045,.105),(x+s*.016,y+.078,.096)],.0023,leatherlight,glove)
ellipsoid('Glove_Thumb',(.115,.005,.079),(.043,.085,.038),leather,glove)
for i in range(5):
 y=.025+i*.018;tube('Glove_WebLace',(.069,y,.096),(.132,y-.028,.102),.0038,leatherlight,glove)
for i in range(16):
 a=math.tau*i/16;b=a+.11
 tube('Glove_PalmStitch',(math.cos(a)*.088,-.014+math.sin(a)*.095,.104),(math.cos(b)*.088,-.014+math.sin(b)*.095,.104),.002, P['Paper'],glove)
box('Glove_WristStrap',(0,-.101,.055),(.12,.04,.025),leatherlight,glove,.008)
glove['decor_type']='baseball_glove_with_pocket_fingers_web_and_stitches'

clog=mat('Slipper_QuiltedOlive',(.19,.25,.18),.98);rim=mat('Slipper_FleeceLining',(.67,.62,.48),1)
slippers=[]
for side,pos,rot in [('L',(-1.68,2.45,.017),-.16),('R',(-1.30,2.42,.017),.12)]:
 r=empty('AdultSlipper_'+side,ROOT,pos,rot)
 outline=[(-.052,-.17),(-.074,-.12),(-.077,.07),(-.059,.15),(-.025,.18),(.026,.18),(.062,.145),(.077,.06),(.071,-.125),(.047,-.17)]
 hprism('Slipper_'+side+'_ThickSole',outline,0,.028,sole,r)
 ellipsoid('Slipper_'+side+'_ClosedToe',(0,.073,.063),(.074,.109,.043),clog,r)
 ellipsoid('Slipper_'+side+'_HeelInsole',(0,-.09,.036),(.063,.071,.008),inside,r)
 for i in range(20):
  a=math.tau*i/20;b=math.tau*(i+1)/20
  tube('Slipper_'+side+'_FleeceCollar',(math.cos(a)*.065,-.058+math.sin(a)*.058,.062),(math.cos(b)*.065,-.058+math.sin(b)*.058,.062),.009,rim,r)
 for x in (-.043,-.014,.014,.043):htube('Slipper_'+side+'_QuiltSeam',[(x,.015,.097),(x,.055,.104),(x,.11,.098),(x,.145,.080)],.0018,P['Sage'],r)
 r['decor_type']='adult_closed_toe_fleece_clog_slipper';r['size_note']='0.154m wide x 0.350m long, visibly larger than old childhood slippers';slippers.append(r)

# Append only the existing violin branch as independent, copied mesh/material data.
before=set(bpy.data.objects)
with bpy.data.libraries.load(str(CHILD),link=False) as (src,dst):dst.objects=[n for n in src.objects if n.startswith('Child_Violin')]
loaded=[o for o in dst.objects if o]
case=next(o for o in loaded if o.name=='Child_ViolinCase_Root')
for o in loaded:
 col.objects.link(o);o.animation_data_clear()
 if o.type=='MESH':o.data=o.data.copy()
 if o.name=='Child_ViolinCase_Lid':o.rotation_euler=(0,0,0)
 for k in list(o.keys()):del o[k]
 o.name='StudentV2_Aged_'+o.name.replace('Child_','')
case.parent=ROOT;case.matrix_parent_inverse=Matrix.Identity(4);case.location=(-1.62,3.48,.017);case.rotation_euler=(0,0,math.pi/2);case.scale=(1,1,1)
copies={}
for o in loaded:
 if o.type!='MESH':continue
 for i,m in enumerate(o.data.materials):
  if m not in copies:
   copies[m]=m.copy();copies[m].name='StudentV2_Aged_'+m.name
  o.data.materials[i]=copies[m]
lid=next(o for o in loaded if o.name=='StudentV2_Aged_ViolinCase_Lid')
top_panel=next(o for o in loaded if o.name=='StudentV2_Aged_ViolinCase_TopPanel')
base_color=tuple(next(n for n in top_panel.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value[:3])
def linear_to_srgb(v):return 12.92*v if v<=.0031308 else 1.055*v**(1/2.4)-.055
def srgb_to_linear(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
dust_color=tuple(srgb_to_linear(min(.85,linear_to_srgb(c)*1.20)) for c in base_color)
dust=mat('Case_AccumulatedDust',dust_color,1)
dustlight=mat('Case_DustSpeckles',tuple(c*1.16 for c in dust_color),1)
clean=mat('Case_FingerWipedFabric',base_color,.95)
top_panel.data.materials[0]=dust
hinge=Vector((0,-.160,.094))
bpy.context.view_layer.update()
top_z=max((case.matrix_world.inverted()@top_panel.matrix_world@v.co).z for v in top_panel.data.vertices)
specks=[]
for attempt in range(1200):
 if len(specks)>=90:break
 x=random.uniform(-.31,.28);y=random.uniform(-.052,.052)
 if -.245<x<.105 and -.004<y<.074:continue
 if any((x-a)**2+(y-b)**2<.006**2 for a,b in specks):continue
 specks.append((x,y));radius=random.uniform(.0008,.0018)
 pts=[(x+radius*math.cos(j*math.tau/7),y+radius*.72*math.sin(j*math.tau/7)) for j in range(7)]
 o=hprism('Case_DustMicroSpeck_%03d'%len(specks),pts,top_z+.00022,top_z+.00026,dustlight,case)
 o.parent=lid;o.location=-hinge
for k in range(3):
 points=[(-.225+i*.024,.008+k*.019+.009*math.sin(i/4)) for i in range(13)]
 outline=[(x,y+.0036) for x,y in points]+[(x,y-.0036) for x,y in reversed(points)]
 o=hprism('Case_FingerWipe_%d'%k,outline,top_z+.00056,top_z+.00060,clean,case);o.parent=lid;o.location=-hinge
case['decor_type']='dusty_closed_violin_case_with_original_violin_inside';case['animation_note']='separate lid retained; no student gameplay/animation binding added'

def merge_children(root,name):
 objects=[o for o in root.children_recursive if o.type=='MESH']
 if not objects:return
 bpy.ops.object.select_all(action='DESELECT')
 for o in objects:o.select_set(True)
 bpy.context.view_layer.objects.active=objects[0]
 # Apply bevels now so Unity sees final geometry.
 for o in objects:
  bpy.context.view_layer.objects.active=o
  for mod in list(o.modifiers):bpy.ops.object.modifier_apply(modifier=mod.name)
 bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();bpy.context.object.name='StudentV2_'+name
for i,r in enumerate(posters):merge_children(r,'Poster_%02d_Artwork'%(i+1))
for r in shoes+slippers+[glove]:merge_children(r,r.name.replace('StudentV2_','')+'_Mesh')
# Keep violin root/lid hierarchy, but merge patches into a single lid decoration draw mesh.
dustobjs=[o for o in lid.children if o.name.startswith(('StudentV2_Case_Dust','StudentV2_Case_Finger'))]
if dustobjs:
 bpy.ops.object.select_all(action='DESELECT')
 for o in dustobjs:o.select_set(True)
 bpy.context.view_layer.objects.active=dustobjs[0];bpy.ops.object.join();bpy.context.object.name='StudentV2_AgedCase_DustAndFingerWipes'
bpy.context.view_layer.update()
for o in col.objects:
 o['unity_collider']='mesh' if o.name in {'StudentV2_Aged_ViolinCase_BaseFloor','StudentV2_Aged_ViolinCase_BaseShell','StudentV2_Aged_ViolinCase_LidRoof','StudentV2_Aged_ViolinCase_LidShell'} else 'none'
# Library parent dependencies must not leak into this independent module.
for o in list(bpy.data.objects):
 if o.name not in col.objects:bpy.data.objects.remove(o,do_unlink=True)
def bounds(root):
 pts=[o.matrix_world@v.co for o in [root,*root.children_recursive] if o.type=='MESH' for v in o.data.vertices]
 lo=[min(p[i] for p in pts) for i in range(3)];hi=[max(p[i] for p in pts) for i in range(3)]
 return {'minimumBlender':lo,'maximumBlender':hi,'sizeBlender':[hi[i]-lo[i] for i in range(3)]}
newroots=posters+shoes+[glove]+slippers+[case]
report={'schemaVersion':1,'module':'Student_Decor_Revision','root':ROOT.name,'rootTRSIdentity':True,'coordinateNote':'Blender global XYZ; Unity=(X,Z,Y), wrapper identity','sourceBlend':str(OUT/'StudentDecorRevision.blend'),
 'replaceOldRoots':['Student_WallArt_Root','Child_BedsideSlipper_L','Child_BedsideSlipper_R'],
 'preserveOldRoots':['Visual_baseball_bat','Child_BedsideTable_Root','Bed_Main','Student_Study_Noticeboard','Mirror_Surface'],
 'posters':[{'name':r.name,'title':r['original_poster_title'],'kind':r['poster_kind'],'positionBlender':list(r.location),'bounds':bounds(r)} for r in posters],
 'floorProps':[{'name':r.name,'positionBlender':list(r.location),'bounds':bounds(r)} for r in shoes+[glove]+slippers+[case]],
 'meshOnly':all(o.type in ('MESH','EMPTY') for o in col.objects),'texturesRequired':False,'allTextConvertedToMesh':not any(o.type=='FONT' for o in col.objects),
 'posterCount':len(posters),'sneakerCount':len(shoes),'slipperCount':len(slippers),'materialNames':sorted({m.name for o in col.objects if o.type=='MESH' for m in o.data.materials if m}),
 'sourceHashesBefore':HASHES,'collisionPolicy':'Only four larger violin case shell/floor/roof meshes have unity_collider=mesh; posters, footwear, glove, dust and tiny details have none. Existing pickup roots remain owned by integration.'}
for p,h in HASHES.items():assert hashlib.sha256(Path(p).read_bytes()).hexdigest()==h
report['mainAndChildSourcesUnchanged']=True
scene['module_manifest']=json.dumps({'root':ROOT.name,'posterCount':14,'sourceUnchanged':True})
for o in col.objects:
 if o.type=='MESH':o.data.calc_loop_triangles()
report['meshObjects']=sum(o.type=='MESH' for o in col.objects);report['triangles']=sum(len(o.data.loop_triangles) for o in col.objects if o.type=='MESH')
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'StudentDecorRevision.blend'))
(OUT/'Decor_Manifest.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('DECOR_MODULE_READY '+json.dumps({'posters':len(posters),'shoes':len(shoes),'slippers':len(slippers),'meshes':report['meshObjects'],'triangles':report['triangles'],'sourceUnchanged':True}),flush=True)

# Temporary contact-sheet render scene: copies only, never saved back into module.
preview=bpy.data.scenes.new('Preview_Posters');bpy.context.window.scene=preview
for i,r in enumerate(posters):
 artwork=next(o for o in r.children_recursive if o.type=='MESH');c=artwork.copy();c.data=artwork.data;preview.collection.objects.link(c);c.parent=None
 c.matrix_world=Matrix.Translation(Vector(((i%7-3)*1.16,0,(1-i//7)*1.56)))@artwork.matrix_local
preview.world=bpy.data.worlds.new('Preview_World');preview.world.use_nodes=True;preview.world.node_tree.nodes['Background'].inputs[0].default_value=(.18,.18,.18,1);preview.world.node_tree.nodes['Background'].inputs[1].default_value=.5
def camera(scene,name,pos,target,ortho):
 data=bpy.data.cameras.new(name);o=bpy.data.objects.new(name,data);scene.collection.objects.link(o);o.location=pos;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();data.type='ORTHO';data.ortho_scale=ortho;scene.camera=o
def area(scene,name,pos,power,size,target):
 d=bpy.data.lights.new(name,'AREA');o=bpy.data.objects.new(name,d);scene.collection.objects.link(o);o.location=pos;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();d.energy=power;d.shape='DISK';d.size=size
camera(preview,'Poster_Preview_Camera',(0,-12,.8),(0,0,.8),8.35);area(preview,'Poster_Preview_Key',(0,-5,3),700,8,(0,0,.8))
preview.render.engine='CYCLES';preview.cycles.samples=24;preview.cycles.use_denoising=True;preview.render.resolution_x=1800;preview.render.resolution_y=760;preview.render.resolution_percentage=100;preview.render.image_settings.file_format='PNG';preview.render.filepath=str(OUT/'Poster_ContactSheet.png');preview.view_settings.view_transform='Standard';bpy.ops.render.render(write_still=True)
print('POSTER_PREVIEW_READY',flush=True)

propscene=bpy.data.scenes.new('Preview_Props');bpy.context.window.scene=propscene;propscene.world=preview.world
arrange=[(case,(-.72,.57,.017),0),(shoes[0],(.02,.65,.017),0),(shoes[1],(.27,.65,.017),.10),(shoes[2],(.02,.08,.017),-.10),(shoes[3],(.27,.08,.017),.10),(glove,(.77,.25,.017),-.28),(slippers[0],(-.77,-.34,.017),-.13),(slippers[1],(-.38,-.34,.017),.10)]
for source,pos,yaw in arrange:
 desired=Matrix.Translation(Vector(pos))@Matrix.Rotation(yaw,4,'Z');inv=source.matrix_world.inverted()
 for old in source.children_recursive:
  if old.type!='MESH':continue
  obj=old.copy();obj.data=old.data;propscene.collection.objects.link(obj);obj.parent=None;obj.matrix_world=desired@inv@old.matrix_world
groundmesh=bpy.data.meshes.new('Preview_Ground');groundmesh.from_pydata([(-2,-1.5,0),(2,-1.5,0),(2,1.5,0),(-2,1.5,0)],[],[(0,1,2,3)]);groundmesh.materials.append(P['Sand']);ground=bpy.data.objects.new('Preview_Ground',groundmesh);propscene.collection.objects.link(ground)
camera(propscene,'Props_Preview_Camera',(2.3,-3.4,3.3),(-.10,.12,.04),2.38);area(propscene,'Props_Key',(-2,-3,4),350,3,(-.1,.1,0));area(propscene,'Props_Fill',(2,3,3),180,3,(-.1,.1,0))
propscene.render.engine='CYCLES';propscene.cycles.samples=32;propscene.cycles.use_denoising=True;propscene.render.resolution_x=1200;propscene.render.resolution_y=800;propscene.render.resolution_percentage=100;propscene.render.image_settings.file_format='PNG';propscene.render.filepath=str(OUT/'FloorProps_Review.png');propscene.view_settings.view_transform='AgX';bpy.ops.render.render(write_still=True)
print('PROPS_PREVIEW_READY',flush=True)
