"""Build the standalone west-wall computer desk; no room/gameplay edits.
Run with Blender --background --factory-startup --python this_file.
"""
import bpy, bmesh, math, json, hashlib
from pathlib import Path
from mathutils import Vector, Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Revision20261022')
OUT=BASE/'ComputerCorner';OUT.mkdir(parents=True,exist_ok=True)
SOURCE=BASE/'Study/StudentStudyRevision.blend'
FILE=OUT/'ComputerDesk.blend'
manifest=json.loads((BASE/'Study/StudentStudyRevision_Manifest.json').read_text(encoding='utf-8'))
source_sha=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
assert source_sha==manifest['moduleSHA256'],'Study dependency changed; inspect before reuse.'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene;scene.name='Student_ComputerCorner_20261022'
scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
col=bpy.data.collections.new('Student_ComputerCorner_20261022');scene.collection.children.link(col)
prefix='StudentV3_ComputerDesk_'
names=['Walnut','WalnutEdge','OakGrain','Steel','SteelHighlight','Rubber','Cream','Ink','Teal','ScreenLight','Paper']
with bpy.data.libraries.load(str(SOURCE),link=False) as (src,dst):
    desired=['StudentV2_'+n for n in names]
    assert all(n in src.materials for n in desired)
    dst.materials=desired
M=dict(zip(names,dst.materials))
M['WhiteMark']=M['Paper']
def link(o,parent=None):
    col.objects.link(o);o.parent=parent;o['decorative_only']=True;o['unity_collider']='none';return o
def group(name):return link(bpy.data.objects.new(prefix+name,None),root)
root=link(bpy.data.objects.new(prefix+'Root',None));root['placement']='Global Blender coordinates; keep identity'
table=group('Frame_Root');keyboard=group('Keyboard_Root');mouse=group('Mouse_Root');tower=group('Tower_Root')
def mesh(name,vs,fs,mat,parent):
    me=bpy.data.meshes.new(prefix+name+'_Mesh');me.from_pydata(vs,[],fs);me.update();me.materials.append(M[mat])
    return link(bpy.data.objects.new(prefix+name,me),parent)
def box(name,pos,size,mat,parent,bevel=0,solid=False):
    x,y,z=[v/2 for v in size]
    vs=[(a*x,b*y,c*z) for c in [-1,1] for b in [-1,1] for a in [-1,1]]
    fs=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)]
    o=mesh(name,vs,fs,mat,parent);o.location=pos
    if bevel:
        bpy.context.view_layer.objects.active=o;o.select_set(True);m=o.modifiers.new('Small manufactured edge','BEVEL');m.width=bevel;m.segments=2;bpy.ops.object.modifier_apply(modifier=m.name);o.select_set(False)
    if solid:o['unity_collider']='mesh'
    return o
def cyl(name,pos,r,depth,mat,parent,axis=(0,0,1),segments=12):
    vs=[(r*math.cos(i*math.tau/segments),r*math.sin(i*math.tau/segments),z) for z in [-depth/2,depth/2] for i in range(segments)]
    fs=[tuple(reversed(range(segments))),tuple(range(segments,segments*2))]+[(i,(i+1)%segments,(i+1)%segments+segments,i+segments) for i in range(segments)]
    o=mesh(name,vs,fs,mat,parent);o.location=pos;o.rotation_euler=Vector(axis).to_track_quat('Z','Y').to_euler();return o
def bar(name,a,b,r,mat,parent):
    a,b=Vector(a),Vector(b);return cyl(name,(a+b)/2,r,(b-a).length,mat,parent,b-a,8)
def text(name,body,pos,size,parent,rot=(0,0,math.pi/2),mat='WhiteMark'):
    cu=bpy.data.curves.new(prefix+name+'_Text','FONT');cu.body=body;cu.size=size;cu.align_x='CENTER';cu.align_y='CENTER';cu.resolution_u=1;cu.materials.append(M[mat])
    o=link(bpy.data.objects.new(prefix+name,cu),parent);o.location=pos;o.rotation_euler=rot
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH');o=bpy.context.object;o.select_set(False);o['printed_content']=body;return o

# Desk: deep wood slab, four narrow legs, leveling feet and a rear steel brace.
box('Top',(-4.40,-.85,.8675),(.72,1.80,.055),'Walnut',table,.010,True)
box('FrontEdge',(-4.045,-.85,.863),(.010,1.77,.045),'WalnutEdge',table,.002)
for i,x in enumerate([-4.695,-4.585,-4.475,-4.365,-4.255]):
    box('Grain_%02d'%i,(x,-.86,.89512),(.0018,1.35+(i%2)*.16,.00024),'OakGrain',table)
for xi,x in enumerate([-4.70,-4.10]):
    for yi,y in enumerate([-1.65,-.05]):
        box('Leg_%d_%d'%(xi,yi),(x,y,.4375),(.045,.045,.805),'Steel',table,.004,True)
        box('Foot_%d_%d'%(xi,yi),(x,y,.025),(.058,.058,.020),'Rubber',table,.004)
for i,y in enumerate([-1.65,-.05]):
    box('EndRail_%d'%i,(-4.40,y,.772),(.645,.036,.044),'Steel',table,.003)
box('RearBrace',(-4.70,-.85,.610),(.038,1.64,.042),'Steel',table,.003)
box('RearTopRail',(-4.70,-.85,.772),(.038,1.64,.044),'Steel',table,.003)
box('CableTray',(-4.66,-.82,.801),(.12,.68,.047),'Steel',table,.007)

# Tower sits under the back/south section and presents its panel toward +X.
tx,ty=-4.56,-1.36
box('Tower_Case',(tx,ty,.295),(.38,.235,.50),'Steel',tower,.012,True)
for i,(x,y) in enumerate([(tx-.145,ty-.080),(tx-.145,ty+.080),(tx+.145,ty-.080),(tx+.145,ty+.080)]):
    box('Tower_Foot_%d'%i,(x,y,.030),(.040,.035,.030),'Rubber',tower,.005)
box('Tower_FrontTrim',(tx+.192,ty,.295),(.009,.214,.472),'Cream',tower,.009)
box('Tower_FrontGrille',(tx+.198,ty,.280),(.008,.174,.365),'Rubber',tower,.007)
for i,z in enumerate([.185,.365]):
    cyl('Tower_FanDisk_%d'%i,(tx+.204,ty,z),.070,.003,'SteelHighlight',tower,(1,0,0),16)
    cyl('Tower_FanInner_%d'%i,(tx+.206,ty,z),.060,.003,'Rubber',tower,(1,0,0),16)
    cyl('Tower_FanHub_%d'%i,(tx+.209,ty,z),.018,.005,'Teal',tower,(1,0,0),12)
    for k in range(5):
        a=k*math.tau/5
        bar('Tower_FanBlade_%d_%d'%(i,k),(tx+.209,ty+.020*math.cos(a),z+.020*math.sin(a)),(tx+.209,ty+.053*math.cos(a+.32),z+.053*math.sin(a+.32)),.008,'SteelHighlight',tower)
for i in range(7):
    box('Tower_GrilleBar_%d'%i,(tx+.215,ty-.071+i*.0237,.280),(.003,.003,.342),'Steel',tower)
cyl('Tower_Power',(tx+.200,ty-.063,.495),.010,.008,'ScreenLight',tower,(1,0,0),12)
for i,y in enumerate([ty+.005,ty+.043]):
    box('Tower_USB_%d'%i,(tx+.201,y,.494),(.003,.023,.009),'Rubber',tower,.001)
text('Tower_Label','NOVA', (tx+.201,ty,.458),.014,tower,(math.pi/2,0,math.pi/2),'Ink')
# Side plate, hardware and subtle cooling slots make the tower readable in profile.
box('Tower_SidePlate',(tx,ty+.118,.296),(.335,.004,.439),'WalnutEdge',tower,.006)
for i in range(6):box('Tower_SideVent_%d'%i,(tx-.085+i*.027,ty+.121,.420),(.015,.002,.092),'Rubber',tower,.001)
for i,(x,z) in enumerate([(tx-.148,.100),(tx+.148,.100),(tx-.148,.490),(tx+.148,.490)]):
    cyl('Tower_SideScrew_%d'%i,(x,ty+.122,z),.004,.003,'SteelHighlight',tower,(0,1,0),8)

# Compact 65-percent keyboard. Front is +X, each label reads from that side.
kx,ky=-4.23,-.95;hw,hl=.075,.220
kb=mesh('Keyboard_Body',[(kx+a*hw,ky+b*hl,z) for z in [.899] for b in [-1,1] for a in [-1,1]]+
    [(kx-hw,ky-hl,.925),(kx+hw,ky-hl,.915),(kx-hw,ky+hl,.925),(kx+hw,ky+hl,.915)],
    [(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)],'Steel',keyboard)
keyRows=['1234567890-=','QWERTYUIOP[]','ASDFGHJKL;\'','ZXCVBNM,./']
for row,chars in enumerate(keyRows):
    x=kx-.052+row*.025
    for j,ch in enumerate(chars):
        y=ky-.181+j*.030+(row*.004)
        z=.920-(x-kx)/.15*.010
        box('Keyboard_Key_%d_%02d'%(row,j),(x,y,z+.0024),(.020,.026,.0048),'WalnutEdge' if row==0 else 'Rubber',keyboard,.002)
        text('Keyboard_Legend_%d_%02d'%(row,j),ch,(x,y,z+.0051),.010,keyboard)
    # A full-height enter/backspace column gives a recognizable keyboard silhouette.
    if row<3:
        box('Keyboard_RightKey_%d'%row,(x,ky+.190,z+.0024),(.020,.035,.0048),'Cream' if row==1 else 'Rubber',keyboard,.002)
        text('Keyboard_RightLegend_%d'%row,['DEL','ENT','END'][row],(x,ky+.190,z+.0051),.0065,keyboard,mat='Ink' if row==1 else 'WhiteMark')
fx=kx+.050;fz=.920-(fx-kx)/.15*.010
for i,(y,w,label) in enumerate([(ky-.177,.030,'CTL'),(ky-.140,.030,'ALT'),(ky-.025,.184,''),(ky+.096,.032,'FN'),(ky+.140,.030,'<'),(ky+.177,.030,'>')]):
    box('Keyboard_FrontKey_%d'%i,(fx,y,fz+.0024),(.020,w,.0048),'Rubber',keyboard,.002)
    if label:text('Keyboard_FrontLegend_%d'%i,label,(fx,y,fz+.0051),.0065,keyboard)
box('Keyboard_BackAccent',(kx-.073,ky,.922),(.003,.410,.005),'Teal',keyboard,.001)
bar('Keyboard_Cord_A',(kx-.075,ky,.911),(kx-.15,ky+.005,.902),.0025,'Rubber',keyboard)
bar('Keyboard_Cord_B',(kx-.15,ky+.005,.902),(-4.56,ky+.005,.901),.0025,'Rubber',keyboard)

# Mouse rests on the migrated mat; no new mat or monitor is included.
mx,my=-4.23,-.60
box('Mouse_Body',(mx,my,.914),(.095,.055,.030),'Cream',mouse,.022)
box('Mouse_Base',(mx,my,.901),(.078,.047,.004),'Rubber',mouse,.010)
box('Mouse_ButtonSplit',(mx-.020,my,.9292),(.038,.0012,.0008),'Steel',mouse)
cyl('Mouse_Wheel',(mx-.022,my,.932),.007,.008,'Rubber',mouse,(0,1,0),10)
box('Mouse_BackBadge',(mx+.020,my,.9291),(.013,.008,.0008),'Teal',mouse,.002)
bar('Mouse_Cord_A',(mx-.048,my,.913),(mx-.096,my-.020,.902),.0022,'Rubber',mouse)
bar('Mouse_Cord_B',(mx-.096,my-.020,.902),(-4.50,my-.020,.901),.0022,'Rubber',mouse)

# Validate mesh-only assets, outward normals, support and reserved handheld space.
bpy.context.view_layer.update()
for o in col.objects:
    if o.type=='MESH':
        bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(o.data);bm.free();o.data.update()
        assert all(m for m in o.data.materials)
def bounds(objects):
    ps=[o.matrix_world@v.co for o in objects if o.type=='MESH' for v in o.data.vertices]
    lo=[min(v[i] for v in ps) for i in range(3)];hi=[max(v[i] for v in ps) for i in range(3)]
    return {'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}
bb={n:bounds([o,*o.children_recursive]) for n,o in [('desk',table),('tower',tower),('keyboard',keyboard),('mouse',mouse)]}
reserved={'min':[-4.30,-.39,.897],'max':[-4.14,-.01,1.083]}
intrusions=[]
for o in col.objects:
    if o.type!='MESH':continue
    b=bounds([o])
    if all(b['max'][i]>reserved['min'][i]+.00001 and b['min'][i]<reserved['max'][i]-.00001 for i in range(3)):intrusions.append(o.name)
assert not intrusions
assert abs(bounds([bpy.data.objects[prefix+'Top']])['max'][2]-.895)<1e-5
assert all(abs(v)<1e-5 for v in root.location) and root.matrix_world==Matrix.Identity(4)
assert len(root.children_recursive)==len(col.objects)-1
for cu in list(bpy.data.curves):bpy.data.curves.remove(cu,do_unlink=True)
assert source_sha==hashlib.sha256(SOURCE.read_bytes()).hexdigest()
report={'schemaVersion':1,'module':str(FILE),'collection':col.name,'root':root.name,'rootIdentity':True,
 'axis':'Unity=(Blender X,Z,Y)','sourceMaterialLibrary':str(SOURCE),'sourceMaterialLibrarySHA256':source_sha,'sourceUnchanged':True,
 'boundsBlender':bounds(list(col.objects)),'groupsBlender':bb,'tableTopZ':.895,'floorZ':.015,
 'frontBlender':[1,0,0],'keyboardBottomZ':.899,'mouseBottomZ':.899,'expectedExistingMatTopZ':.8986,
 'gameConsoleReserved':{'positionBlender':[-4.22,-.20,.898],'envelopeBlender':reserved,'intrusions':intrusions},
 'existingMatAdvice':{'centerBlender':[-4.30,-.85,.8968],'depthX':.44,'lengthY':.82,'notIncludedInModule':True},
 'notIncluded':['monitor','speakers','GBA','gameplay roots','mat','existing L desk/chair/lamp','room shell','lights','camera'],
 'materials':sorted({m.name for m in M.values()}),'meshColliders':[o.name for o in col.objects if o.get('unity_collider')=='mesh'],
 'objectCount':len(col.objects),'meshCount':sum(o.type=='MESH' for o in col.objects),'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in col.objects if o.type=='MESH')}
bpy.ops.wm.save_as_mainfile(filepath=str(FILE))
report['moduleSHA256']=hashlib.sha256(FILE.read_bytes()).hexdigest()
(OUT/'ComputerDesk_Manifest.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('COMPUTER_DESK_SAVED '+json.dumps(report,ensure_ascii=False))
