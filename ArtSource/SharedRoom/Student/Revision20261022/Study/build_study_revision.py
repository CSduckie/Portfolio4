"""Standalone decorative study revision. Run with Blender -b --factory-startup.
Only writes this Study directory. No original room or gameplay assets are saved.
"""
import bpy, bmesh, json, math, hashlib, random
from pathlib import Path
from mathutils import Vector, Matrix

OUT=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Revision20261022/Study')
SOURCE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend')
FILE=OUT/'StudentStudyRevision.blend'
TOP=.895
FLOOR=.015
R=random.Random(20261022)
OUT.mkdir(parents=True,exist_ok=True)
source_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
for c in list(bpy.data.collections): bpy.data.collections.remove(c)
col=bpy.data.collections.new('Student_Study_Revision')
bpy.context.scene.collection.children.link(col)
scene=bpy.context.scene
scene.name='Student_Study_Revision'
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
font=bpy.data.fonts.load('C:/Windows/Fonts/simhei.ttf')

def material(name,hexv,rough=.65,metal=0,emission=0):
    m=bpy.data.materials.new('StudentV2_'+name);m.use_nodes=True
    raw=[int(hexv[i:i+2],16)/255 for i in (0,2,4)]
    rgb=[v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in raw]
    m.diffuse_color=(*rgb,1)
    p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*rgb,1)
    p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    if emission:
        p.inputs['Emission Color'].default_value=(*rgb,1);p.inputs['Emission Strength'].default_value=emission
    return m
M={n:material(n,h,r,me,e) for n,h,r,me,e in [
('Walnut','8D6345',.67,0,0),('WalnutEdge','684B39',.72,0,0),('OakGrain','AB8058',.8,0,0),
('Steel','354449',.43,.48,0),('SteelHighlight','647579',.42,.4,0),('Rubber','242E32',.85,0,0),
('SeatTeal','41676A',.88,0,0),('SeatSeam','779693',.9,0,0),('MeshDark','334C50',.9,0,0),
('Paper','E9E0C9',.88,0,0),('PageEdge','CFC4AB',.9,0,0),('Ink','3B4F59',.85,0,0),
('Cream','D8CEB7',.8,0,0),('Blue','63899A',.72,0,0),('Teal','437E80',.76,0,0),
('Ochre','C29750',.75,0,0),('Rust','A96048',.75,0,0),('Sage','82947A',.85,0,0),
('LampShade','D4BF8B',.54,.22,0),('LampGlow','F3DDB1',.5,0,.35),
('Screen','1D3B47',.38,0,.16),('ScreenBlue','739AA4',.5,0,.25),
('ScreenLight','CEE0C2',.5,0,.4),('WhiteMark','E8E4D3',.7,0,0),
('RedMark','AD5E49',.8,0,0),('Bin','748B83',.55,.3,0)]}

def link(o,parent):
    col.objects.link(o);o.parent=parent;o['decorative_only']=True
    o['module']='StudentStudyRevision';o['collider']='none'
    return o
def empty(name,loc=(0,0,0),rot=(0,0,0),parent=None):
    o=link(bpy.data.objects.new('StudentV2_'+name,None),parent)
    o.location=loc;o.rotation_euler=rot;return o
root=empty('Study_Root')
root['placement']='Identity, authored in existing global Blender XY horizontal/Z up coordinates'
groups={n:empty(n,parent=root) for n in ['Desk','Chair','Lamp','DesktopBooks','DesktopStationery','FloorStudy','Wastebasket','Gaming','Pinboard']}
colliders=[]
def mesh(name,verts,faces,mat,parent):
    me=bpy.data.meshes.new('StudentV2_'+name+'_Mesh');me.from_pydata(verts,[],faces);me.update()
    me.materials.append(M[mat] if isinstance(mat,str) else mat)
    o=link(bpy.data.objects.new('StudentV2_'+name,me),parent);return o
def bevel(o,width=.01,segments=2):
    if width<=0:return o
    bpy.context.view_layer.objects.active=o;o.select_set(True)
    mod=o.modifiers.new('Soft manufactured edge','BEVEL');mod.width=width;mod.segments=segments
    bpy.ops.object.modifier_apply(modifier=mod.name);o.select_set(False);return o
def box(name,pos,size,mat,parent=None,roundness=0,rot=(0,0,0),solid=False):
    x,y,z=[s/2 for s in size]
    verts=[(a*x,b*y,c*z) for c in (-1,1) for b in (-1,1) for a in (-1,1)]
    faces=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)]
    o=mesh(name,verts,faces,mat,parent or root);o.location=pos;o.rotation_euler=rot
    bevel(o,roundness)
    if solid:o['collider']='box';colliders.append(o.name)
    return o
def cyl(name,pos,radius,depth,mat,parent=None,vertices=12,axis=(0,0,1),r2=None):
    rt=radius if r2 is None else r2
    vs=[(r*math.cos(i*2*math.pi/vertices),r*math.sin(i*2*math.pi/vertices),z) for z,r in [(-depth/2,radius),(depth/2,rt)] for i in range(vertices)]
    fs=[tuple(reversed(range(vertices))),tuple(range(vertices,vertices*2))]
    fs += [(i,(i+1)%vertices,(i+1)%vertices+vertices,i+vertices) for i in range(vertices)]
    o=mesh(name,vs,fs,mat,parent or root);o.location=pos
    o.rotation_euler=Vector(axis).to_track_quat('Z','Y').to_euler();return o
def bar(name,a,b,r,mat,parent=None,vertices=8):
    a,b=Vector(a),Vector(b)
    return cyl(name,(a+b)/2,r,(b-a).length,mat,parent,vertices,b-a)
def text(name,value,pos,size,mat,parent=None,rot=(0,0,0),align='LEFT'):
    cu=bpy.data.curves.new('StudentV2_'+name+'_Text','FONT');cu.body=value;cu.font=font
    cu.size=size;cu.align_x=align;cu.resolution_u=1;cu.space_character=1.05
    o=link(bpy.data.objects.new('StudentV2_'+name,cu),parent or root)
    o.location=pos;o.rotation_euler=rot;cu.materials.append(M[mat])
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    bpy.ops.object.convert(target='MESH');o=bpy.context.object;o.select_set(False)
    o['printed_content']=value;return o
def rectline(name,a,b,width,mat,parent):
    a,b=Vector(a),Vector(b);d=b-a
    o=box(name,(a+b)/2,(d.length,width,.00065),mat,parent)
    o.rotation_euler.z=math.atan2(d.y,d.x);return o
def torusring(name,pos,major,minor,mat,parent,segments=16,sides=6):
    vs=[];fs=[]
    for i in range(segments):
        a=i*2*math.pi/segments
        for j in range(sides):
            b=j*2*math.pi/sides;r=major+minor*math.cos(b)
            vs.append((r*math.cos(a),r*math.sin(a),minor*math.sin(b)))
    for i in range(segments):
        for j in range(sides):
            fs.append((i*sides+j,((i+1)%segments)*sides+j,((i+1)%segments)*sides+(j+1)%sides,i*sides+(j+1)%sides))
    o=mesh(name,vs,fs,mat,parent);o.location=pos;return o

# Same two support surfaces, a visibly different timber/steel structure.
g=groups['Desk']
box('Desk_MainTop',(3.14845,5.425874,.8675),(2.5256,.989912,.055),'Walnut',g,.012,solid=True)
box('Desk_ReturnTop',(4.07665,4.17699,.8675),(.6692,1.51648,.055),'Walnut',g,.011,solid=True)
box('Desk_MainFrontEdge',(3.14845,4.939,.862),(2.50,.012,.045),'WalnutEdge',g,.003)
box('Desk_ReturnInnerEdge',(3.7485,4.170,.862),(.012,1.48,.045),'WalnutEdge',g,.003)
for i in range(6):
    # Narrow offset grain, never a blank single-color slab.
    y=5.04+i*.145
    box('Desk_WoodGrain_%02d'%i,(3.08,y,.89515),(1.78+(i%2)*.45,.0024,.0003),'OakGrain',g)
for x in [1.976,4.322]:
    for y in [5.035,5.815]:
        box('Desk_Leg_%s_%s'%(x,y),(x,y,.4375),(.055,.055,.845),'Steel',g,.005,solid=True)
        box('Desk_Foot_%s_%s'%(x,y),(x,y,.027),(.072,.072,.024),'Rubber',g,.005)
    box('Desk_SideRail_%s'%x,(x,5.425,.758),(.047,.82,.055),'Steel',g,.004)
box('Desk_RearRail',(3.148,5.815,.758),(2.36,.046,.055),'Steel',g,.004)
for x in [3.815,4.325]:
    box('Return_Leg_%s'%x,(x,3.51,.4375),(.05,.05,.845),'Steel',g,.004,solid=True)
box('Return_Stretcher',(4.07,3.51,.19),(.56,.04,.04),'Steel',g,.004)
box('Desk_CableTray',(3.0,5.77,.779),(1.25,.13,.06),'Steel',g,.007)
box('Desk_DrawerCarcass',(2.236,5.465,.405),(.43,.70,.66),'Steel',g,.012,solid=True)
for i,z in enumerate([.205,.418,.631]):
    box('Desk_DrawerFace_%d'%i,(2.236,5.107,z),(.401,.022,.193),'WalnutEdge',g,.007)
    box('Desk_DrawerPull_%d'%i,(2.236,5.084,z+.036),(.12,.018,.014),'SteelHighlight',g,.003)
    if i==2: text('Drawer_Index','01  /  NOTES',(2.12,5.093,z-.055),.018,'Cream',g,(math.pi/2,0,0))

# Five-star / ten-wheel ergonomic chair, facing the desk (+Y).
g=groups['Chair'];cx,cy=3.06445,4.36963
for i in range(5):
    a=2*math.pi*i/5+math.pi/2;d=Vector((math.cos(a),math.sin(a),0));t=Vector((-d.y,d.x,0))
    hub=Vector((cx,cy,.183));end=Vector((cx,cy,.113))+d*.365
    bar('Chair_StarArm_%d'%i,hub,end,.028,'Steel',g,8)
    cyl('Chair_CasterFork_%d'%i,(end.x,end.y,.102),.027,.065,'SteelHighlight',g,8)
    for side in [-1,1]:
        p=Vector((end.x,end.y,.071))+t*(side*.037)
        cyl('Chair_DoubleWheel_%d_%s'%(i,'L' if side<0 else 'R'),p,.056,.029,'Rubber',g,12,t)
        cyl('Chair_WheelHub_%d_%s'%(i,side),p+t*(side*.015),.022,.002,'SteelHighlight',g,10,t)
cyl('Chair_BaseHub',(cx,cy,.180),.07,.078,'Steel',g,12)
cyl('Chair_GasLift',(cx,cy,.318),.032,.23,'SteelHighlight',g,12)
cyl('Chair_GasLiftBoot',(cx,cy,.245),.045,.14,'Rubber',g,12)
box('Chair_UnderSeat',(cx,cy,.458),(.36,.33,.065),'Steel',g,.018)
box('Chair_SeatCushion',(cx,cy+.035,.526),(.545,.505,.095),'SeatTeal',g,.047,solid=True)
box('Chair_SeatFrontPiping',(cx,cy+.267,.532),(.447,.012,.013),'SeatSeam',g,.005)
bar('Chair_AdjustLever',(cx+.17,cy+.04,.454),(cx+.318,cy+.09,.441),.012,'SteelHighlight',g)
box('Chair_AdjustHandle',(cx+.326,cy+.09,.441),(.075,.035,.024),'Rubber',g,.009)
# Back support, contoured upholstered lumbar section and a ribbed mesh upper back.
bar('Chair_BackStem',(cx,cy-.13,.43),(cx,cy-.253,1.06),.025,'Steel',g)
box('Chair_LumbarCushion',(cx,cy-.211,.735),(.445,.095,.23),'SeatTeal',g,.038,rot=(math.radians(-8),0,0))
box('Chair_LumbarSeam',(cx,cy-.157,.746),(.33,.008,.012),'SeatSeam',g,.004)
for side in [-1,1]:
    bar('Chair_BackSideFrame_%s'%side,(cx+side*.232,cy-.245,.70),(cx+side*.211,cy-.315,1.23),.024,'Steel',g)
bar('Chair_BackTopFrame',(cx-.211,cy-.315,1.23),(cx+.211,cy-.315,1.23),.025,'Steel',g)
bar('Chair_BackMidFrame',(cx-.228,cy-.26,.864),(cx+.228,cy-.26,.864),.018,'Steel',g)
for i in range(10):
    z=.875+i*.032;y=cy-.264-(z-.875)*.13
    box('Chair_BackMeshWeft_%02d'%i,(cx,y,z),(.410,.012,.010),'MeshDark',g,.003)
for i in range(9):
    x=cx-.195+i*.04875
    bar('Chair_BackMeshWarp_%02d'%i,(x,cy-.261,.872),(x*.0+cx+(x-cx)*.91,cy-.305,1.18),.0043,'SeatSeam',g,4)
bar('Chair_HeadrestSupport',(cx,cy-.312,1.17),(cx,cy-.335,1.33),.019,'SteelHighlight',g)
box('Chair_Headrest',(cx,cy-.325,1.342),(.34,.095,.145),'SeatTeal',g,.045,rot=(math.radians(-8),0,0))
for s in [-1,1]:
    bar('Chair_ArmStem_%s'%s,(cx+s*.23,cy,.46),(cx+s*.309,cy-.008,.705),.020,'Steel',g)
    box('Chair_ArmPad_%s'%s,(cx+s*.309,cy+.015,.740),(.075,.31,.047),'Rubber',g,.018)

# A new articulated anglepoise lamp with visible joint hardware, springs and shade.
g=groups['Lamp'];x,y=3.55,5.70
cyl('Lamp_WeightedBase',(x,y,.913),.104,.036,'Steel',g,16)
cyl('Lamp_BaseCap',(x,y,.934),.065,.013,'SteelHighlight',g,12)
A=(x,y,.952);B=(x+.105,y-.035,1.255);C=(x-.09,y-.18,1.445)
for n,a,b in [('Lower',A,B),('Upper',B,C)]:
    for dy in [-.020,.020]:bar('Lamp_'+n+'Link_'+str(dy),Vector(a)+Vector((0,dy,0)),Vector(b)+Vector((0,dy,0)),.009,'Steel',g)
for i,p in enumerate([A,B,C]):
    cyl('Lamp_Joint_%d'%i,p,.028,.064,'LampShade',g,12,(0,1,0))
    cyl('Lamp_JointScrew_%d'%i,Vector(p)+Vector((0,-.035,0)),.012,.009,'SteelHighlight',g,8,(0,1,0))
for i in range(9):
    p=Vector(A).lerp(Vector(B),.22+i*.045)+Vector((-.012,0,0))
    cyl('Lamp_SpringCoil_%d'%i,p,.015,.006,'SteelHighlight',g,8,Vector(B)-Vector(A))
cyl('Lamp_Shade',(C[0]-.025,C[1]-.035,C[2]-.042),.090,.12,'LampShade',g,12,(.2,.25,1),r2=.040)
cyl('Lamp_Diffuser',(C[0]-.037,C[1]-.050,C[2]-.10),.076,.008,'LampGlow',g,12,(.2,.25,1))
bar('Lamp_Cord_1',(x+.05,y+.04,.907),(x+.14,y+.15,.902),.0035,'Rubber',g,6)
bar('Lamp_Cord_2',(x+.14,y+.15,.902),(x+.19,5.911,.899),.0035,'Rubber',g,6)
bar('Lamp_Cord_3',(x+.19,5.911,.899),(x+.19,5.936,.899),.0035,'Rubber',g,6)
bar('Lamp_Cord_4',(x+.19,5.936,.899),(x+.19,5.940,.81),.0035,'Rubber',g,6)

# Books have actual cover/spine information, layered covers and page edge lines.
subjects=['数学·专题','物理·习题','英语阅读','线性代数','设计笔记','错题整理','化学实验','程序设计']
bookrecords=[]
def book(name,center,width,depth,height,angle,subject,color,parent):
    g=empty(name,center,(0,0,angle),parent)
    box(name+'_Pages',(0,0,height/2),(width-.012,depth-.009,height-.009),'PageEdge',g,.002)
    for z in [.003,height-.003]:box(name+'_Cover_'+str(z),(0,0,z),(width,depth,.006),color,g,.002)
    box(name+'_Spine',(-width/2+.003,0,height/2),(.006,depth,height),color,g,.001)
    z=height+.0008
    text(name+'_Title',subject,(-width*.40,depth*.17,z),min(width*.10,.027),'Paper',g)
    text(name+'_Sub','STUDY  /  '+str(len(bookrecords)+1).zfill(2),(-width*.40,-depth*.04,z),.012,'Paper',g)
    box(name+'_CoverRule',(0,-depth*.14,z),(width*.78,.003,.0006),'Paper',g)
    for i in range(3):box(name+'_PageLine_'+str(i),(width/2-.005,0,.012+(height-.021)*i/2),(.0007,depth-.018,.0006),'Paper',g)
    bookrecords.append({'name':g.name,'supportZ':center[2],'height':height,'subject':subject})
    return g
g=groups['DesktopBooks']
for pi,(x,y,count,baseangle) in enumerate([(4.077,3.72,7,-.07),(4.073,4.32,6,.04),(3.95,5.68,5,-.02),(2.82,5.68,4,.07)]):
    z=TOP+.001
    for j in range(count):
        h=R.uniform(.032,.059);a=baseangle+R.uniform(-.19,.19)
        book('DeskBook_%02d_%02d'%(pi,j),(x+R.uniform(-.017,.017),y+R.uniform(-.023,.023),z),R.uniform(.245,.30),R.uniform(.32,.37),h,a,subjects[(pi*3+j)%len(subjects)],['Teal','Rust','Ochre','Blue','Sage'][(pi+j)%5],g)
        z+=h+.001
# A short tilted upright run on the far edge; free neighboring books never penetrate.
for i in range(5):
    b=book('UprightText_%d'%i,(3.04+i*.077,5.81,.897),.25,.18,.048,0,subjects[i],['Blue','Ochre','Sage','Rust','Teal'][i],g)
    b.rotation_euler=(0,math.pi/2,0)
    b.location.z=.897+.25/2
    # Raising half-width makes the original left edge sit on the table.

# Printed exercise sheets, two open notebook pages and working stationery.
g=groups['DesktopStationery']
def paper(name,pos,yaw,parent,kind='math',size=(.21,.297)):
    p=empty(name,pos,(0,0,yaw),parent);w,h=size
    box(name+'_Sheet',(0,0,.0007),(w,h,.0014),'Paper',p)
    head='专题训练  04' if kind=='math' else '复习记录'
    text(name+'_Header',head,(-w*.43,h*.36,.0016),.017,'Ink',p)
    box(name+'_Rule',(0,h*.29,.0017),(w*.87,.001,.0005),'Ink',p)
    for i,s in enumerate(['1. f(x) = x² - 2x','2. x = 1,  y = -1','3. F = ma','4. E = mv² / 2']):
        text(name+'_Line_%d'%i,s,(-w*.43,h*(.17-i*.12),.0018),.010,'Ink',p)
    text(name+'_Note','订正  /  REVIEW',(-w*.40,-h*.34,.0018),.010,'RedMark',p)
    return p
for i,(x,y,a) in enumerate([(3.02,5.17,-.10),(3.15,5.23,.14),(3.18,5.12,-.19)]):
    paper('DeskWorksheet_%d'%i,(x,y,TOP+.001+i*.0018),a,g)
nb=empty('OpenNotebook',(3.37,5.34,TOP+.010),(0,0,.09),g)
box('Notebook_Cover',(0,0,.007),(.385,.255,.014),'Rust',nb,.003)
for s in [-1,1]:
    box('Notebook_Pages_'+str(s),(s*.094,0,.021),(.184,.244,.019),'Paper',nb,.002,rot=(0,s*-.025,0))
    for i in range(7):box('Notebook_Rule_%s_%s'%(s,i),(s*.094,.083-i*.028,.032),(.156,.00065,.0004),'Blue',nb)
text('Notebook_Title','函数与图像',(-.170,.075,.033),.017,'Ink',nb)
text('Notebook_Equation','y = (x - 1)² - 1',(-.170,.035,.033),.010,'Ink',nb)
for a,b in [((.04,-.085,.033),(.04,.070,.033)),((.025,-.045,.033),(.163,-.045,.033))]:
    rectline('Notebook_Axis',a,b,.0013,'Ink',nb)
last=None
for i in range(13):
    xx=-1.05+i*.175;p=(.096+xx*.05,-.06+xx*xx*.06,.034)
    if last:rectline('Notebook_Parabola_%d'%i,last,p,.0015,'RedMark',nb)
    last=p
# Pencil pouch, zipper teeth/pull, ruler, pens and an actual hollow pencil cup.
pg=empty('PencilPouch',(3.50,4.99,.895),(0,0,-.12),g)
box('Pouch_Body',(0,0,.032),(.235,.087,.064),'Sage',pg,.028)
box('Pouch_ZipperTape',(0,0,.064),(.205,.011,.003),'Cream',pg,.002)
for i in range(18):box('Pouch_ZipperTooth_%d'%i,(-.095+i*.011,0,.066),(.004,.011,.002),'SteelHighlight',pg)
torusring('Pouch_Pull',(.105,0,.065),.012,.0025,'SteelHighlight',pg,10,4)
text('Pouch_Label','TOOLS',(-.035,-.043,.026),.012,'Paper',pg,(math.pi/2,0,0))
for i,(x,y,a,mat) in enumerate([(2.94,5.01,.4,'Ochre'),(3.48,5.12,-.3,'Ink')]):
    p=empty('LoosePen_%d'%i,(x,y,TOP+.007),(0,0,a),g)
    bar('Pen_Barrel_%d'%i,(-.074,0,0),(.074,0,0),.0045,mat,p)
    cyl('Pen_Point_%d'%i,(.082,0,0),.0045,.016,'SteelHighlight',p,6,(1,0,0),r2=0)
box('Ruler',(3.65,5.38,TOP+.003),(.028,.27,.005),'Cream',g,.001,rot=(0,0,.20))
for i in range(11):box('Ruler_Mark_%d'%i,(3.648+.025*math.sin(.2)*(i-5),5.38-.025*math.cos(.2)*(i-5),TOP+.006),(.010,.001,.0005),'Ink',g,rot=(0,0,.20))
cyl('PencilCup_Bottom',(3.52,5.855,.903),.042,.016,'Teal',g,12)
for i in range(12):
    a=i*2*math.pi/12
    bar('PencilCup_Side_%d'%i,(3.52+.040*math.cos(a),5.855+.040*math.sin(a),.906),(3.52+.044*math.cos(a),5.855+.044*math.sin(a),1.010),.006,'Teal',g,6)
torusring('PencilCup_Rim',(3.52,5.855,1.010),.044,.006,'Teal',g,12,4)
for i in range(5):
    dx=(i%3-1)*.019;dy=(i//3-.5)*.025
    a=(3.52+dx,5.855+dy,.915);b=(3.52+dx*1.8,5.855+dy*1.8,1.080+(i%2)*.028)
    bar('CupPencil_%d'%i,a,b,.004,['Ochre','Rust','Blue','Ink','Sage'][i],g,6)

# Dedicated decorative gaming station: not the functional handheld pickup.
g=groups['Gaming']
box('Gaming_DeskMat',(2.40,5.30,.8968),(.82,.61,.0036),'Rubber',g,.018)
box('Monitor_StandBase',(2.40,5.70,.907),(.26,.18,.021),'Steel',g,.011)
bar('Monitor_Stand',(2.40,5.73,.915),(2.40,5.75,1.14),.023,'SteelHighlight',g)
box('Monitor_Body',(2.40,5.76,1.339),(.69,.055,.414),'Rubber',g,.018)
box('Monitor_Display',(2.40,5.729,1.347),(.638,.004,.348),'Screen',g,.005)
text('Monitor_Brand','NOVA  24',(2.40,5.725,1.153),.012,'SteelHighlight',g,(math.pi/2,0,0),'CENTER')
# Pixel-like mountain scene and a real pause menu painted in mesh geometry.
mesh('Screen_MountainBack',[(2.10,5.725,1.20),(2.27,5.725,1.45),(2.43,5.725,1.20),(2.50,5.725,1.43),(2.69,5.725,1.20)],[(2,1,0),(4,3,2)],'ScreenBlue',g)
box('Screen_Platform',(2.40,5.722,1.221),(.57,.001,.024),'Sage',g)
box('Screen_Player',(2.19,5.720,1.253),(.023,.002,.041),'Ochre',g)
for i in range(3):box('Screen_PixelCloud_%d'%i,(2.17+i*.21,5.721,1.465-(i%2)*.020),(.054,.002,.013),'ScreenLight',g)
text('Screen_Paused','PAUSED',(2.43,5.718,1.425),.040,'ScreenLight',g,(math.pi/2,0,0),'CENTER')
text('Screen_Continue','> CONTINUE',(2.43,5.717,1.372),.022,'ScreenLight',g,(math.pi/2,0,0),'CENTER')
text('Screen_Save','SAVE / EXIT',(2.43,5.717,1.335),.015,'ScreenBlue',g,(math.pi/2,0,0),'CENTER')
console=empty('DecorativeGameSystem',(2.01,5.68,.897),(0,0,.03),g)
box('System_Case',(0,0,.145),(.15,.27,.29),'Cream',console,.014)
box('System_Front',(0,-.138,.145),(.126,.009,.255),'Steel',console,.008)
for i in range(8):box('System_Vent_%d'%i,(-.041+i*.0117,-.144,.205),(.004,.002,.091),'Rubber',console)
cyl('System_Power',(0,-.146,.063),.010,.003,'ScreenLight',console,12,(0,1,0))
text('System_Label','NOVA',(-.033,-.147,.10),.016,'Paper',console,(math.pi/2,0,0))
controller=empty('DecorativeGamepad',(2.40,5.13,.906),(0,0,-.10),g)
box('Gamepad_Bridge',(0,0,.022),(.174,.091,.038),'Cream',controller,.025)
for s in [-1,1]:
    box('Gamepad_Grip_%s'%s,(s*.084,-.026,.019),(.070,.12,.048),'Cream',controller,.027,rot=(0,0,s*-.28))
    cyl('Gamepad_Stick_%s'%s,(s*.040,-.024,.051),.015,.016,'Rubber',controller,12)
box('Gamepad_DpadH',(-.075,.023,.045),(.037,.011,.007),'Rubber',controller,.001)
box('Gamepad_DpadV',(-.075,.023,.045),(.011,.037,.007),'Rubber',controller,.001)
for i,(dx,dy) in enumerate([(0,.016),(.016,0),(0,-.016),(-.016,0)]):
    cyl('Gamepad_FaceButton_%d'%i,(.075+dx,.025+dy,.047),.0065,.009,['Rust','Blue','Ochre','Sage'][i],controller,10)
box('Gamepad_Center',(0,.017,.047),(.030,.018,.006),'SteelHighlight',controller,.004)
for x in [2.12,2.71]:
    box('Speaker_'+str(x),(x,5.48,.964),(.075,.077,.13),'Steel',g,.008)
    cyl('Speaker_Driver_'+str(x),(x,5.438,.974),.023,.004,'Rubber',g,12,(0,1,0))
bar('Gaming_Cable',(2.01,5.82,.91),(2.40,5.83,.91),.003,'Rubber',g,6)

# Ground study clutter: a substantial book pile and visibly printed loose exam sheets.
g=groups['FloorStudy'];z=FLOOR+.002
for j in range(8):
    h=.047+(j%3)*.007
    book('FloorTextbook_%02d'%j,(2.17+R.uniform(-.012,.012),4.03+R.uniform(-.020,.020),z),.30,.40,h,R.uniform(-.12,.12),subjects[j%8],['Rust','Blue','Ochre','Sage'][j%4],g)
    z+=h+.0012
for i,(x,y,a) in enumerate([(2.48,3.72,.21),(2.40,3.53,-.19),(2.04,3.50,.31),(2.15,3.64,-.28),(2.45,4.14,-.16)]):
    paper('FloorExam_%02d'%i,(x,y,FLOOR+.001+i*.0008),a,g)

# Open slatted wastebasket with visible crumpled paper (not a solid capped cylinder).
g=groups['Wastebasket'];bx,by=1.665,4.99
cyl('Bin_Bottom',(bx,by,FLOOR+.012),.123,.020,'Bin',g,16)
for i in range(16):
    a=i*2*math.pi/16
    bar('Bin_Slat_%02d'%i,(bx+.123*math.cos(a),by+.123*math.sin(a),.040),(bx+.151*math.cos(a),by+.151*math.sin(a),.365),.008,'Bin',g,6)
for z,r in [(.038,.125),(.19,.138),(.365,.152)]:torusring('Bin_Ring_'+str(z),(bx,by,z),r,.009,'Bin',g,16,5)
def crumpled(name,p,r):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=r,location=p)
    o=bpy.context.object;o.name='StudentV2_'+name
    for c in list(o.users_collection):c.objects.unlink(o)
    col.objects.link(o);o.parent=g;o.data.materials.append(M['Paper']);o.data.materials.append(M['PageEdge'])
    for v in o.data.vertices:v.co*=R.uniform(.77,1.15)
    for f in o.data.polygons:f.material_index=1 if R.random()<.3 else 0
    o['decorative_only']=True;o['collider']='none';return o
for i in range(7):
    crumpled('CrumpledPaper_%d'%i,(bx+R.uniform(-.075,.075),by+R.uniform(-.075,.075),.18+i*.020),R.uniform(.037,.054))
crumpled('DiscardedPaperBall',(1.87,4.62,.066),.05)

# Pinboard containing a readable study schedule, formulas and small real diagrams.
g=groups['Pinboard'];bg=empty('Noticeboard',(3.17,6.064,2.02),parent=g)
box('Board_Back',(0,0,0),(1.63,.028,.86),'WalnutEdge',bg,.012)
box('Board_Surface',(0,-.018,0),(1.57,.008,.80),'Cream',bg,.006)
for i,(x,z,w,h) in enumerate([(-.43,.05,.58,.60),(.27,.12,.55,.45),(.48,-.25,.34,.18)]):
    box('Board_Note_%d'%i,(x,-.025,z),(w,.0018,h),'Paper' if i<2 else 'Ochre',bg)
    cyl('Board_Pin_%d'%i,(x,-.030,z+h/2-.022),.008,.005,'Rust',bg,8,(0,1,0))
text('Board_WeekTitle','本周计划',(-.68,-.027,.283),.040,'Ink',bg,(math.pi/2,0,0))
for i,s in enumerate(['MON  数学  /  专题 04','TUE  英语  /  阅读','WED  物理  /  复习','THU  实验  /  记录','FRI  订正  /  总结']):
    text('Board_Schedule_%d'%i,s,(-.68,-.027,.19-i*.073),.024,'Ink',bg,(math.pi/2,0,0))
text('Board_FormulaTitle','函数与极值',(.03,-.027,.28),.038,'Ink',bg,(math.pi/2,0,0))
for i,s in enumerate(['f(x) = x² - 2x','f′(x) = 2x - 2','x = 1  →  min']):
    text('Board_Formula_%d'%i,s,(.03,-.027,.18-i*.066),.029,'Ink',bg,(math.pi/2,0,0))
text('Board_Reminder','先复习，再休息',(.34,-.027,-.24),.027,'Ink',bg,(math.pi/2,0,0))
text('Board_StickySub','REVIEW / REST',(.34,-.027,-.28),.017,'Ink',bg,(math.pi/2,0,0))

# Save only model data. Mesh normals are recalculated; all text is real geometry.
bpy.context.view_layer.update()
for o in col.objects:
    if o.type=='MESH':
        bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(o.data);bm.free();o.data.update()
        assert len(o.data.materials)>0 and all(m is not None for m in o.data.materials)
        solid=o.get('collider')=='box' or any(key in o.name for key in ['Chair_LumbarCushion','Chair_BackSideFrame','Chair_BackTopFrame','Chair_BackMidFrame','Chair_BackMesh','Chair_Headrest','Bin_Bottom','Bin_Slat','Bin_Ring']) or (o.name.startswith('StudentV2_FloorTextbook_') and any(key in o.name for key in ['_Pages','_Cover_','_Spine']))
        o['unity_collider']='mesh' if solid else 'none'
    assert o.name.startswith('StudentV2_') and o.type in ['MESH','EMPTY']
def bounds(objects):
    ps=[o.matrix_world@v.co for o in objects if o.type=='MESH' for v in o.data.vertices]
    lo=[min(p[i] for p in ps) for i in range(3)];hi=[max(p[i] for p in ps) for i in range(3)]
    return {'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}
groupbounds={n:bounds([o,*o.children_recursive]) for n,o in groups.items()}
# Upper handheld envelope must remain free: static mesh vertices projected into it.
pickupBox={'min':[3.925,5.020,.897],'max':[4.275,5.160,1.083]}
near=[]
for o in col.objects:
    if o.type!='MESH':continue
    b=bounds([o])
    if all(b['max'][i]>pickupBox['min'][i]+1e-5 and b['min'][i]<pickupBox['max'][i]-1e-5 for i in range(3)):
        near.append(o.name)
assert not near,('Handheld clearance collision',near)
report={'schemaVersion':1,'module':str(FILE),'collection':col.name,'root':root.name,'rootIdentity':True,
 'sourceReadOnly':str(SOURCE),'sourceSHA256Before':source_hash,'sourceSHA256After':hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
 'axis':'Unity=(Blender X, Blender Z, Blender Y)','globalAuthoredCoordinates':True,
 'replaceSourceRoots':['Student_Study_Root','Chair_Desk'],'notIncluded':['7 gameplay roots','weights','main room','mirror','lights','camera'],
 'tableTopBlenderZ':TOP,'finishedFloorBlenderZ':FLOOR,'boundsBlender':bounds(list(col.objects)),'groupsBlender':groupbounds,
 'gameConsolePickup':{'itemId':'game_console','positionBlender':[4.1,5.09,.898],'positionUnity':[4.1,.898,5.09],'reservedEnvelopeBlender':pickupBox,'staticIntrusions':near},
 'chair':{'fiveStarArms':5,'doubleCasterPairs':5,'wheels':10,'seatTopZ':.5735,'headrestTopZ':groupbounds['Chair']['max'][2],'armrests':2},
 'books':bookrecords,'objects':[{'name':o.name,'parent':o.parent.name if o.parent else None,'type':o.type,'collider':o.get('collider','none'),'unity_collider':o.get('unity_collider','none')} for o in col.objects],
 'colliderRecommendations':{'authoritativeField':'unity_collider=mesh on each selected solid mesh; none otherwise','boxSimplificationCandidates':colliders,'chair':'Seat, lumbar, upper-back ribs/frame and headrest have mesh collision; no individual wheel/spoke colliders.','desk':'Support surfaces, legs and drawer carcass have mesh collision. Leave knee space and chair approach open.','floorDecor':'Thick book stack covers/pages/spines and open wastebasket shell have mesh collision; paper, lettering and wastepaper have none.','booksLampGamingPinboard':'Decorative only, no individual colliders; no LabInteractable, no duplicate GBA.'},
 'objectCount':len(col.objects),'meshCount':sum(o.type=='MESH' for o in col.objects),'vertices':sum(len(o.data.vertices) for o in col.objects if o.type=='MESH'),'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in col.objects if o.type=='MESH')}
assert report['sourceSHA256Before']==report['sourceSHA256After']
assert root.matrix_world==Matrix.Identity(4)
assert len(root.children_recursive)==len(col.objects)-1
scene['module_only']=True
manifest_text=bpy.data.texts.new('StudentStudyRevision_Manifest');manifest_text.write(json.dumps(report,ensure_ascii=False,indent=2))
for cu in list(bpy.data.curves):
    bpy.data.curves.remove(cu,do_unlink=True)
for f in list(bpy.data.fonts):
    if f.name!='Bfont':bpy.data.fonts.remove(f,do_unlink=True)
scene.render.engine='BLENDER_WORKBENCH'
# Engine choice is preview-only and may differ across Blender versions.
bpy.ops.wm.save_as_mainfile(filepath=str(FILE))
report['moduleSHA256']=hashlib.sha256(FILE.read_bytes()).hexdigest()
(OUT/'StudentStudyRevision_Manifest.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('STUDY_REVISION_SAVED',json.dumps({k:report[k] for k in ['objectCount','meshCount','vertices','triangles','boundsBlender','moduleSHA256']},ensure_ascii=False))
