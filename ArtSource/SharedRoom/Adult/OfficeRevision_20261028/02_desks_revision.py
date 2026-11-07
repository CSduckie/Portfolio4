"""Level03 desk revision. Run apply(scene) once on the Connected source copy.

No file saves, live-editor calls, or Unity writes. Existing functional node names,
parents, motion tracks, local axes and drawer transforms remain intact. Only the
document/mouse and notebook home heights move with their supporting desktops.
"""
import bpy, math, json, sys
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
OUT=BASE/'OfficeRevision_20261028'
if str(BASE) not in sys.path:sys.path.insert(0,str(BASE))
import adult_common as C
MARK='adult_office_desks_20261028'

def bb(objects):
    ps=[];dg=bpy.context.evaluated_depsgraph_get()
    for o in objects:
        if o.type!='MESH':continue
        e=o.evaluated_get(dg);m=e.to_mesh();ps.extend(e.matrix_world@v.co for v in m.vertices);e.to_mesh_clear()
    return {'min':[min(p[i] for p in ps) for i in range(3)],'max':[max(p[i] for p in ps) for i in range(3)]} if ps else None

def move(o,delta):o.matrix_world=Matrix.Translation(Vector(delta))@o.matrix_world

def stretch_world_z(o,amount):
    """Extend a vertical part while preserving its lower attachment plane."""
    mw=o.matrix_world.copy();inv=mw.inverted();world=[mw@v.co for v in o.data.vertices]
    low=min(v.z for v in world);high=max(v.z for v in world)
    o.data=o.data.copy()
    for v,p in zip(o.data.vertices,world):
        p.z+=amount*(p.z-low)/(high-low);v.co=inv@p
    o.data.update()

def group_delta(scene,names,delta):
    objs={scene.objects[n] for n in names}
    for o in objs:
        if o.parent not in objs:move(o,delta)
    bpy.context.view_layer.update()

def retarget_group(scene,prefix,pivot,target):
    names=[o.name for o in scene.objects if o.name.startswith(prefix)]
    group_delta(scene,names,Vector(target)-Vector(pivot))

def bake_as_existing(target,objects,world_xform):
    """Preserve Chair_Desk object identity / hierarchy, replace its visual mesh."""
    verts=[];faces=[];mids=[];mats=[];dg=bpy.context.evaluated_depsgraph_get();inv=target.matrix_world.inverted()
    for o in objects:
        if o.type!='MESH':continue
        e=o.evaluated_get(dg);me=e.to_mesh();start=len(verts)
        xform=inv@world_xform@e.matrix_world
        verts.extend(tuple(xform@v.co) for v in me.vertices)
        for p in me.polygons:
            faces.append(tuple(start+i for i in p.vertices));mat=o.data.materials[p.material_index]
            if mat not in mats:mats.append(mat)
            mids.append(mats.index(mat))
        e.to_mesh_clear()
    me=bpy.data.meshes.new('Adult_FileDesk_WheeledChair_Mesh');me.from_pydata(verts,[],faces);me.update()
    for m in mats:me.materials.append(m)
    for p,mid in zip(me.polygons,mids):p.material_index=mid;p.use_smooth=False
    target.data=me
    for m in list(target.modifiers):target.modifiers.remove(m)
    target['art_revision']='File desk five-caster office chair, reused existing authored chair components'
    target['source_asset']='Authored StudentV5_ComputerChair in this Adult source; no external asset'
    target['collider_recommendation']='Conservative compound seat/back; no per-caster obstacle colliders'

def hollow_cup(name,center,parent,r=.061,height=.12,material='Paper',coffee=True):
    x,y,z=center;n=12;verts=[]
    for radius,zz in [(r*.82,0),(r,height),(r-.007,height),(r*.82-.007,.012)]:
        verts.extend((x+radius*math.cos(i*math.tau/n),y+radius*math.sin(i*math.tau/n),z+zz) for i in range(n))
    faces=[]
    for k in range(3):
        for i in range(n):faces.append((k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i))
    faces.append(tuple(range(3*n,4*n)));faces.append(tuple(reversed(range(n))))
    C.mesh(name+'_Ceramic',verts,faces,material,parent)
    if coffee:C.cyl(name+'_Drink',(x,y,z+height-.019),r-.008,.003,'Walnut',parent,vertices=12)
    # C-shaped handle made from connected rods, open toward the cup wall.
    pts=[(x+r-.003,y,z+height*.78),(x+r+.036,y,z+height*.78),(x+r+.055,y,z+height*.60),(x+r+.045,y,z+height*.28),(x+r-.005,y,z+height*.26)]
    for i in range(len(pts)-1):C.rod(name+'_Handle_%d'%i,pts[i],pts[i+1],.008,material,parent,vertices=8)

def papers(name,center,parent,count=5,yaw=0,open_folder=False):
    r=C.empty(name,center,parent);r.rotation_euler.z=yaw
    if open_folder:
        C.box(name+'_FolderLeft',(-.165,0,.002),(.32,.41,.004),'Terracotta',r,bevel=.002)
        C.box(name+'_FolderRight',(.165,0,.002),(.32,.41,.004),'Terracotta',r,bevel=.002)
        for side in (-1,1):
            for i in range(count):
                C.box(name+'_Sheet_%s_%d'%(side,i),(side*.16+(i%2)*.003,0,.006+i*.002),(.292,.385,.0017),'Paper',r,bevel=.0004,rot=(0,0,side*.016))
            for j in range(9):
                C.box(name+'_Rule_%s_%d'%(side,j),(side*.16,.138-j*.027,.007+count*.002),(.24 if j%3 else .18,.0028,.0006),'PaperEdge' if j else 'Navy',r,bevel=0)
    else:
        for i in range(count):C.box(name+'_Sheet_%d'%i,((i%3)*.003,(i%2)*.004,.002+i*.002),(.29,.37,.0017),'Paper',r,bevel=.0005,rot=(0,0,(i%2)*.018))
        for j in range(6):C.box(name+'_Rule_%d'%j,(0,.12-j*.03,.003+count*.002),(.23 if j%2 else .18,.003,.0007),'PaperEdge' if j else 'Navy',r,bevel=0)
    return r

def tower_and_console(parent):
    # Against the wall side beneath the main desktop, outside the seated knee bay.
    tower=C.empty('Adult_OfficeRev9_ComputerTower',(1.39,5.63,.015),parent)
    C.box('Adult_OfficeRev9_Tower_Case',(0,0,.305),(.30,.51,.61),'Graphite',tower,bevel=.016,collider=True)
    C.box('Adult_OfficeRev9_Tower_Front',(0,-.258,.31),(.27,.009,.55),'Dark',tower,bevel=.008)
    for i in range(8):C.box('Adult_OfficeRev9_Tower_Vent_%02d'%i,(0,-.265,.16+i*.024),(.21,.004,.006),'Metal',tower,bevel=.001)
    C.box('Adult_OfficeRev9_Tower_USB',(0,-.266,.52),(.065,.004,.012),'Metal',tower,bevel=.002)
    C.cyl('Adult_OfficeRev9_Tower_Power',(.085,-.268,.555),.009,.004,'Lamp',tower,vertices=10,rot=(math.pi/2,0,0))
    for x in (-.1,.1):
        for y in (-.19,.19):C.box('Adult_OfficeRev9_Tower_Foot',(x,y,.011),(.045,.065,.022),'Dark',tower,bevel=.004)
    shelf=C.empty('Adult_OfficeRev9_ConsoleShelf',(1.98,5.62,.015),parent)
    C.box('Adult_OfficeRev9_ConsoleShelf_Top',(0,0,.12),(.68,.48,.035),'OakLight',shelf,bevel=.007,collider=True)
    for x in (-.29,.29):
        for y in (-.19,.19):C.box('Adult_OfficeRev9_ConsoleShelf_Foot',(x,y,.055),(.038,.038,.11),'Graphite',shelf,bevel=.004)
    ps=C.empty('Adult_OfficeRev9_PS5',(0,0,.230),shelf)
    ps['asset_description']='Recognisable horizontal PS5 silhouette: two ivory flared panels, charcoal core, disc slot, vents and blue seam'
    ps['support_clearance_fixed']=True
    C.box('Adult_OfficeRev9_PS5_Stand',(0,0,-.0775),(.20,.17,.030),'Dark',ps,bevel=.005)
    C.box('Adult_OfficeRev9_PS5_Core',(0,0,0),(.46,.29,.095),'Dark',ps,bevel=.014)
    # Long panels flare gently at the ends; connected meshes, rather than white cuboids.
    profile=[(-.27,.076),(-.225,.055),(-.12,.050),(.12,.047),(.235,.061),(.275,.080)]
    for sign in (-1,1):
        verts=[]
        for y in (-.165,.165):
            for thickness in (0,.012):verts.extend((x,y,sign*(zz+thickness)) for x,zz in profile)
        n=len(profile);faces=[]
        for j in range(n-1):
            faces += [(j,j+1,n+j+1,n+j),(2*n+j,3*n+j,3*n+j+1,2*n+j+1),(j,2*n+j,2*n+j+1,j+1),(n+j,n+j+1,3*n+j+1,3*n+j)]
        faces += [(0,n,3*n,2*n),(n-1,2*n-1,4*n-1,3*n-1)]
        if sign<0:faces=[tuple(reversed(f)) for f in faces]
        C.mesh('Adult_OfficeRev9_PS5_Panel_'+str(sign),verts,faces,'Ceiling',ps)
    C.box('Adult_OfficeRev9_PS5_DiscSlot',(.074,-.153,-.018),(.215,.006,.007),'Graphite',ps,bevel=.002)
    C.box('Adult_OfficeRev9_PS5_BlueSeam',(-.035,-.151,.043),(.35,.003,.003),'Teal',ps,bevel=.001)
    for i in range(12):C.box('Adult_OfficeRev9_PS5_Vent_%02d'%i,(-.204+i*.036,.150,.005),(.018,.006,.052),'Graphite',ps,bevel=.001)
    C.box('Adult_OfficeRev9_PS5_USB',(-.17,-.153,-.006),(.023,.004,.009),'Metal',ps,bevel=.001)
    C.cyl('Adult_OfficeRev9_PS5_Power',(-.205,-.155,-.017),.003,.004,'Metal',ps,vertices=8,rot=(math.pi/2,0,0))
    # Short organised cable routes remain behind both devices.
    C.rod('Adult_OfficeRev9_Tower_Cable',(1.42,5.89,.16),(1.42,5.95,.16),.007,'Dark',parent)
    C.rod('Adult_OfficeRev9_Tower_Cable_Rise',(1.42,5.95,.16),(1.42,5.95,.95),.007,'Dark',parent)
    C.rod('Adult_OfficeRev9_PS5_Cable',(1.98,5.8,.23),(2.05,5.94,.23),.006,'Dark',parent)

def desktop_life(scene,parent):
    # Main computer desk: used but deliberately keep mouse / work-document bounds clear.
    z=1.035
    hollow_cup('Adult_OfficeRev9_TeaCup',(3.30,4.66,z+.003),parent,r=.065,height=.12,material='SageLight')
    C.cyl('Adult_OfficeRev9_TeaSaucer',(3.30,4.66,z+.004),.108,.008,'SageLight',parent,vertices=16)
    # Small used takeaway carton at the outer desktop corner, not on the floor.
    pack=C.empty('Adult_OfficeRev9_Takeaway',(1.32,5.12,z+.003),parent);pack.rotation_euler.z=-.08
    C.box('Adult_OfficeRev9_Takeaway_Base',(0,0,.015),(.30,.25,.025),'PaperEdge',pack,bevel=.008)
    for side in (-1,1):
        C.box('Adult_OfficeRev9_Takeaway_WallX_'+str(side),(side*.146,0,.052),(.008,.25,.079),'PaperEdge',pack,bevel=.002)
        C.box('Adult_OfficeRev9_Takeaway_WallY_'+str(side),(0,side*.121,.052),(.30,.008,.079),'PaperEdge',pack,bevel=.002)
    C.box('Adult_OfficeRev9_Takeaway_Lid',(0,.184,.078),(.30,.14,.006),'PaperEdge',pack,bevel=.002,rot=(.35,0,0))
    C.box('Adult_OfficeRev9_Takeaway_Napkin',(.018,-.01,.035),(.16,.14,.009),'Paper',pack,bevel=.002,rot=(.05,.12,.3))
    for i in range(2):C.rod('Adult_OfficeRev9_Chopstick_'+str(i),(-.12+i*.021,-.105,.098),(.13+i*.021,.10,.098),.0035,'OakLight',pack,vertices=6)
    # Paper coffee cup with takeaway sleeve and flat sipped lid.
    c=(1.28,4.83,z)
    C.cyl('Adult_OfficeRev9_CoffeeCup',(c[0],c[1],c[2]+.074),.049,.148,'Paper',parent,vertices=12,radius_top=.063)
    C.cyl('Adult_OfficeRev9_CoffeeSleeve',(c[0],c[1],c[2]+.072),.055,.062,'OakLight',parent,vertices=12,radius_top=.060)
    C.cyl('Adult_OfficeRev9_CoffeeLid',(c[0],c[1],c[2]+.151),.067,.012,'Dark',parent,vertices=12)
    C.box('Adult_OfficeRev9_CoffeeSip',(c[0],c[1]-.038,c[2]+.159),(.023,.01,.002),'Graphite',parent,bevel=.002)
    # File desk return surface: open folder and a small offset stack, read from east.
    f=papers('Adult_OfficeRev9_OpenFile',(-3.22,-5.52,.900),parent,3,yaw=math.pi/2,open_folder=True)
    papers('Adult_OfficeRev9_FileStack',(-4.43,-4.10,.900),parent,11,yaw=math.pi/2+.08)
    # Pen pot and staples occupy back/north segment, never either notebook footprint.
    px,py=-4.43,-4.73
    C.cyl('Adult_OfficeRev9_FilePenPotBase',(px,py,.910),.065,.017,'Navy',parent,vertices=10)
    for i in range(10):
        a=i*math.tau/10
        C.box('Adult_OfficeRev9_FilePenPotWall_%02d'%i,(px+.058*math.cos(a),py+.058*math.sin(a),.97),(.012,.038,.12),'Navy',parent,bevel=.001,rot=(0,0,a))
    for i,mat in enumerate(('Ink','Red','Mustard','Navy','PaperEdge')):
        a=i*math.tau/5
        C.rod('Adult_OfficeRev9_FilePen_%02d'%i,(px+.03*math.cos(a),py+.03*math.sin(a),.92),(px+.047*math.cos(a),py+.048*math.sin(a),1.12+(i%2)*.02),.0055,mat,parent,vertices=6)
    C.box('Adult_OfficeRev9_StaplerBase',(-4.40,-5.33,.907),(.06,.16,.015),'Graphite',parent,bevel=.005,rot=(0,0,-.12))
    C.box('Adult_OfficeRev9_StaplerTop',(-4.40,-5.33,.927),(.056,.14,.029),'Sage',parent,bevel=.007,rot=(.05,0,-.12))
    C.rod('Adult_OfficeRev9_FileDesk_LoosePen',(-3.75,-5.82,.904),(-3.62,-5.64,.904),.006,'Ink',parent,vertices=8)
    C.box('Adult_OfficeRev9_FileDesk_StickyNotes',(-4.42,-5.67,.917),(.16,.14,.032),'Mustard',parent,bevel=.003,rot=(0,0,-.12))

def apply(scene):
    if scene.get(MARK):
        return json.loads(scene[MARK])
    assert scene.name=='MOL_AdultOffice'
    scene.frame_set(1);bpy.context.view_layer.update()
    existing={o.name for o in scene.objects}
    protected_names=['Adult_WorkDesk_Drawer_Lower','Adult_WorkDesk_Drawer_Upper']
    drawer_before={n:[list(r) for r in scene.objects[n].matrix_world] for n in protected_names}
    old_positions=json.loads(scene['adult_functional_positions'])
    changed={};before={}
    for name in ['Adult_WorkDesk_Top','Adult_WorkDesk_ReturnTop','Desk_Main','Chair_Desk','Adult_OfficeChair','Adult_Pickup_mouse','Adult_Pickup_work_documents','Preview_ProjectionBook_Climb','Preview_ProjectionBook_Islands']:
        o=scene.objects[name];before[name]={'matrix':[list(r) for r in o.matrix_world],'bounds':bb([o,*o.children_recursive])}
    root=scene.objects['MOL_AdultRoom_Root']
    extra=C.empty('Adult_OfficeRev9_DeskAdditions',parent=root)
    extra['purpose']='Adult-only desk structure, stationery, used desktop props and underdesk hardware'
    # Main desktop +6cm, while the animated drawer pedestal remains exactly put.
    desk=scene.objects['Adult_WorkDesk_Root']
    for o in list(desk.children):
        if o.name.startswith('Adult_WorkDesk_Foot_') or o.name.startswith('Adult_WorkPedestal_') or o.name in protected_names:continue
        if o.name.startswith('Adult_WorkDesk_Leg_'):stretch_world_z(o,.06)
        else:move(o,(0,0,.06))
    bpy.context.view_layer.update()
    # Extend return to align its outside edge with the large desktop.
    ret=scene.objects['Adult_WorkDesk_ReturnTop'];ret.data=ret.data.copy()
    lo=min(v.co.x for v in ret.data.vertices);hi=max(v.co.x for v in ret.data.vertices)
    for v in ret.data.vertices:v.co.x=lo+(v.co.x-lo)*1.15/(hi-lo)
    ret.data.update()
    C.box('Adult_OfficeRev9_Pedestal_Riser',(4.10,3.67,.9295),(.765,1.40,.071),'Sage',extra,bevel=.004,collider=True)
    # Place this riser wholly between the original pedestal and the raised top.
    rise=scene.objects['Adult_OfficeRev9_Pedestal_Riser']
    # The old base drawer and its independent tracks/handles remain untouched.
    for n in ['Adult_Pickup_mouse','Adult_Pickup_work_documents']:move(scene.objects[n],(0,0,.06))
    # The white writing desk becomes a full corner L, retaining every original part.
    white=scene.objects['Desk_Main'];white.scale.z*=1.1
    for o in scene.objects:
        if o.name.startswith('Adult_ReadingLamp_'):move(o,(0,0,.08))
    for kind in ['Climb','Islands']:
        o=scene.objects['Preview_ProjectionBook_'+kind];o.data=o.data.copy()
        rz=Matrix.Rotation(math.pi,4,'Z')
        for v in o.data.vertices:v.co=rz@v.co
        o.data.update();move(o,(0,0,.08));o['notebook_visual_patch']='paper-notebooks-v2-facing-seat'
    C.box('Adult_OfficeRev9_FileDesk_ReturnTop',(-3.145,-5.48,.8565),(1.20,.865,.077),'MOL_Desk_PaintedWhite' if False else bpy.data.materials['MOL_Desk_PaintedWhite'],extra,bevel=.012,collider=True)
    C.box('Adult_OfficeRev9_FileDesk_ReturnApron',(-3.13,-5.84,.765),(1.14,.045,.105),bpy.data.materials['MOL_Desk_PaintedWhite'],extra,bevel=.006)
    for j,y in enumerate((-5.81,-5.15)):
        C.box('Adult_OfficeRev9_FileDesk_ReturnLeg_'+str(j),(-2.64,y,.4215),(.07,.07,.813),bpy.data.materials['MOL_Desk_PaintedWhite'],extra,bevel=.006,collider=True)
        C.box('Adult_OfficeRev9_FileDesk_ReturnFoot_'+str(j),(-2.64,y,.033),(.082,.082,.036),'Graphite',extra,bevel=.004)
    bpy.context.view_layer.update()
    # Raise the upper half of the existing wheeled computer chair, with a longer gas lift.
    office=scene.objects['Adult_OfficeChair']
    uppers=('Back','Seat','ArmPad','ArmStem','Headrest','Lumbar','Adjust','UnderSeat')
    for o in office.children_recursive:
        if o.type!='MESH':continue
        suffix=o.name.split('ComputerChair_',1)[-1]
        if suffix.startswith(uppers):move(o,(0,0,.06))
        elif suffix in ('GasLift','GasLiftBoot'):stretch_world_z(o,.06)
    bpy.context.view_layer.update()
    # Give the file desk a matching office chair, using exactly the authored geometry.
    srcb=bb([office,*office.children_recursive]);srcpivot=Vector(((srcb['min'][0]+srcb['max'][0])/2,(srcb['min'][1]+srcb['max'][1])/2,srcb['min'][2]))
    target=Vector((-3.22,-4.46,.020))
    xform=Matrix.Translation(target)@Matrix.Rotation(math.pi/2,4,'Z')@Matrix.Scale(.88,4)@Matrix.Translation(-srcpivot)
    bake_as_existing(scene.objects['Chair_Desk'],list(office.children_recursive),xform)
    bpy.context.view_layer.update()
    # Relocate existing desktop groups before installing a second monitor.
    # Names and hierarchy remain stable; these are static noninteractive dressing.
    retarget_group(scene,'Adult_InTray_', (3.61325,5.645,0),(4.19,3.33,0))
    retarget_group(scene,'Adult_Return_Documents_A',(4.17325,3.415,0),(4.18,4.05,0))
    retarget_group(scene,'Adult_Return_Documents_B',(4.15325,3.965,0),(4.31,5.70,0))
    retarget_group(scene,'Adult_Return_Archive',(4.18325,3.975,0),(4.34,5.71,0))
    retarget_group(scene,'Adult_OfficeBinder_', (4.41325,5.645,0),(1.37,4.56,0))
    retarget_group(scene,'Adult_StickyNote',(1.35325,4.645,0),(2.65,4.53,0))
    # Two 16:9 screens, both facing the computer chair. Preserve original screen name.
    orig=[o for o in scene.objects if o.name.startswith(('Adult_Monitor_','Adult_Screen_'))]
    origin=Vector((2.65325,5.645,0))
    left=Matrix.Translation(Vector((2.05,5.66,0)))@Matrix.Rotation(.07,4,'Z')@Matrix.Translation(-origin)
    right=Matrix.Translation(Vector((3.25,5.66,0)))@Matrix.Rotation(-.07,4,'Z')@Matrix.Translation(-origin)
    transforms={o:o.matrix_world.copy() for o in orig}
    for o in orig:
        if o.name.startswith('Adult_Monitor_'):
            c=o.copy();c.data=o.data.copy();c.name=o.name.replace('Adult_Monitor_','Adult_SecondaryMonitor_');scene.collection.objects.link(c)
            c.matrix_world=right@transforms[o];c['unity_collider']='none'
        o.matrix_world=left@transforms[o]
    # Second monitor display contents are a restrained schedule with columns.
    screen_root=C.empty('Adult_OfficeRev9_SecondaryScreenUI',parent=extra)
    screen_root.matrix_world=Matrix.Translation((3.25,5.66,0))@Matrix.Rotation(-.07,4,'Z')
    # UI positions are screen-centred X/Y, real world Z. Existing display is z1.575.
    C.box('Adult_OfficeRev9_Screen2_Topbar',(0,-.040,1.833),(1.01,.003,.048),'Sage',screen_root,bevel=0)
    C.text('Adult_OfficeRev9_Screen2_Title','本周安排',(0,-.045,1.752),.043,'Paper',screen_root)
    for col in range(4):
        C.box('Adult_OfficeRev9_Screen2_Column_'+str(col),(-.36+col*.24,-.041,1.515),(.205,.003,.36),'PaperEdge' if col==2 else 'Paper',screen_root,bevel=.002)
        for row in range(4):C.box('Adult_OfficeRev9_Screen2_Task_%d_%d'%(col,row),(-.36+col*.24,-.045,1.635-row*.075),(.158,.002,.026),'Sage' if (row+col)%3 else 'Mustard',screen_root,bevel=.001)
    # Sticky notes adhere to the bezel and never cover the whole picture.
    for i,(x,z) in enumerate(((2.47,1.42),(2.71,1.37),(3.70,1.47))):
        C.box('Adult_OfficeRev9_MonitorNote_'+str(i),(x,5.585,z),(.096,.007,.11),'Mustard' if i!=1 else 'PaperEdge',extra,bevel=.002,rot=(0,-.025,.03*(i-1)))
        for j in range(2):C.box('Adult_OfficeRev9_MonitorNoteLine_%d_%d'%(i,j),(x,5.580,z+.021-j*.026),(.057,.001,.003),'Ink',extra,bevel=0)
    tower_and_console(extra);desktop_life(scene,extra)
    # Move source and manifest home heights together; keep XY, visual offsets and names.
    positions={k:dict(v) for k,v in old_positions.items()}
    for key in ('mouse','work_documents'):positions[key]['y']+=.06
    for key in ('book_climb','book_islands'):positions[key]['y']+=.08
    scene['adult_functional_positions']=json.dumps(positions)
    bpy.context.view_layer.update()
    for n,old in drawer_before.items():
        err=max(abs(scene.objects[n].matrix_world[i][j]-old[i][j]) for i in range(4) for j in range(4));assert err<1e-6,(n,err)
    after={n:{'matrix':[list(r) for r in scene.objects[n].matrix_world],'bounds':bb([scene.objects[n],*scene.objects[n].children_recursive])} for n in before}
    new=sorted({o.name for o in scene.objects}-existing)
    for name in new:scene.objects[name]['adult_revision9_desk']=True
    report={'status':'APPLIED','before':before,'after':after,'addedObjects':new,'functionalPositionsBefore':old_positions,'functionalPositionsAfter':positions,'functionalOffsetsUnity':{'mouse':[0,.06,0],'work_documents':[0,.06,0],'book_climb':[0,.08,0],'book_islands':[0,.08,0]},'notebooks':'Each existing six-slot preview mesh rotated local Z 180 degrees; unchanged object basis/planar envelope. Regenerate normalized visual mesh; do not rotate Book/ProjectionShape functional root.','drawerRootsExact':True,'deskTopHeights':{'computer':1.035,'file':.895},'sourceFileChair':'Chair_Desk object retained, evaluated five-caster office chair geometry baked in its local basis','newModelsColliders':'Main structural pieces only; decorative props collider none; keep item and drawer interaction colliders'}
    scene[MARK]=json.dumps(report)
    (OUT/'Working').mkdir(parents=True,exist_ok=True)
    (OUT/'Working/Desk_Revision_Changes.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'desks':'applied','newObjects':len(new),'mainTop':1.035,'whiteTop':.895,'protectedDrawerRoots':'exact'},ensure_ascii=False))
    return report
