"""Add contained household details to the approved full Elder source, via live MCP."""
import bpy, bmesh, math, json, hashlib
from pathlib import Path
from mathutils import Vector, Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/LifeDetails_20261029')
P='ELDERLIFE_'
S=bpy.context.scene

def digest(o):
    payload={'matrix':[list(r) for r in o.matrix_world],'type':o.type,'parent':o.parent.name if o.parent else None}
    if o.type=='MESH':
        payload.update(v=[list(v.co) for v in o.data.vertices],p=[(list(p.vertices),p.material_index) for p in o.data.polygons],m=[m.name if m else None for m in o.data.materials])
    return hashlib.sha256(json.dumps(payload,sort_keys=True).encode()).hexdigest()

def material(name,h,rough=.75,metal=0):
    m=bpy.data.materials.new(P+name);m.use_nodes=True
    rgb=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    rgba=[c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in rgb]+[1]
    m.diffuse_color=rgba;p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=rgba;p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    return m

def mesh(name,verts,faces,mat):
    me=bpy.data.meshes.new(P+name);me.from_pydata(verts,[],faces);me.update()
    o=bpy.data.objects.new(P+name,me);COL.objects.link(o);o.data.materials.append(mat);PARTS.append(o);return o

def box(name,loc,size,mat,bevel=.006,rot=(0,0,0)):
    x,y,z=[v/2 for v in size];vs=[(-x,-y,-z),(-x,-y,z),(-x,y,-z),(-x,y,z),(x,-y,-z),(x,-y,z),(x,y,-z),(x,y,z)]
    o=mesh(name,vs,[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)],mat)
    o.location=loc;o.rotation_euler=rot
    if bevel:
        m=o.modifiers.new('Soft edges','BEVEL');m.width=min(bevel,min(size)*.3);m.segments=2
        bpy.context.view_layer.objects.active=o
        bpy.ops.object.modifier_apply(modifier=m.name)
    return o

def tube(name,points,r,mat,sides=6):
    verts=[]
    for i,p in enumerate(points):
        a=Vector(points[max(0,i-1)]);b=Vector(points[min(len(points)-1,i+1)]);t=(b-a).normalized()
        u=t.cross(Vector((0,0,1)))
        if u.length<.01:u=t.cross(Vector((0,1,0)))
        u.normalize();v=t.cross(u).normalized()
        for k in range(sides):verts.append(Vector(p)+r*(math.cos(k*math.tau/sides)*u+math.sin(k*math.tau/sides)*v))
    faces=[tuple(reversed(range(sides))),tuple((len(points)-1)*sides+k for k in range(sides))]
    for i in range(len(points)-1):
        for k in range(sides):faces.append((i*sides+k,i*sides+(k+1)%sides,(i+1)*sides+(k+1)%sides,(i+1)*sides+k))
    return mesh(name,verts,faces,mat)

def lathe(name,loc,profile,mat,n=16):
    vs=[(loc[0]+r*math.cos(k*math.tau/n),loc[1]+r*math.sin(k*math.tau/n),loc[2]+z) for r,z in profile for k in range(n)]
    fs=[tuple(reversed(range(n))),tuple((len(profile)-1)*n+k for k in range(n))]
    for j in range(len(profile)-1):
        for k in range(n):fs.append((j*n+k,j*n+(k+1)%n,(j+1)*n+(k+1)%n,(j+1)*n+k))
    return mesh(name,vs,fs,mat)

def finish(name,loc=(0,0,0),angle=0):
    global PARTS
    bpy.ops.object.select_all(action='DESELECT')
    for o in PARTS:o.select_set(True)
    bpy.context.view_layer.objects.active=PARTS[0];bpy.ops.object.join();o=bpy.context.object;o.name=P+name
    # Bake all local construction transforms and orient the assembled prop.
    o.data.transform(o.matrix_world);o.matrix_world=Matrix.Identity(4)
    o.data.transform(Matrix.Translation(Vector(loc))@Matrix.Rotation(angle,4,'Z'))
    bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()
    o.parent=ROOT;o['unity_collider']='none';o['elder_life_detail']=True
    # Deterministic FBX triangulation, preserving material semantics.
    mod=o.modifiers.new('Export triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
    o.select_set(False);PARTS=[];return o

def book(name,w,d,t,mat,z=0,x=0,y=0,angle=0):
    start=len(PARTS)
    box(name+'Paper',(x,y,z+t/2),(w-.012,d-.008,t-.008),M['Paper'],.002)
    for h in (z+.002,z+t-.002):box(name+'Cover',(x,y,h),(w,d,.004),mat,.001)
    box(name+'Spine',(x-w/2+.002,y,z+t/2),(.005,d,t),mat,.001)
    for h in (.32,.62):box(name+'PageEdge',(x+w/2-.005,y,z+t*h),(.0015,d-.018,.001),M['PaperEdge'],0)
    for dx in (-.025,0,.025):box(name+'TitleRule',(x+dx,y+.035,z+t+.001),(.009,d*.27,.0015),M['Paper'],0)
    if angle:
        bpy.context.view_layer.update()
        A=Matrix.Translation(Vector((x,y,0)))@Matrix.Rotation(angle,4,'Z')@Matrix.Translation(Vector((-x,-y,0)))
        for o in PARTS[start:]:o.matrix_world=A@o.matrix_world

def basket(name,w,d,h,loc):
    box('BasketBase',(0,0,.025),(w-.026,d-.026,.05),M['WickerDark'])
    for side in (-1,1):
        box('BasketWall',(0,side*(d/2-.014),h/2),(w,.024,h),M['WickerDark'])
        box('BasketEnd',(side*(w/2-.014),0,h/2),(.024,d,h),M['WickerDark'])
    for j in range(1,9):
        z=j*h/9
        for side in (-1,1):
            box('WovenHorizontal',(0,side*d/2,z),(w,.012,.011),M['Wicker'])
            box('WovenEnd',(side*w/2,0,z),(.012,d,.011),M['Wicker'])
    for side in (-1,1):
        for j in range(10):box('WovenVertical',(-w*.46+j*w*.92/9,side*(d/2+.005),h/2),(.01,.01,h-.018),M['Wicker'])
        for j in range(6):box('WovenVerticalEnd',(side*(w/2+.005),-d*.42+j*d*.84/5,h/2),(.01,.01,h-.018),M['Wicker'])
        box('BasketRim',(0,side*d/2,h),(w+.025,.025,.026),M['Wicker'],.009)
        box('BasketRimEnd',(side*w/2,0,h),(.025,d+.025,.026),M['Wicker'],.009)
        # Leather loop handles lie against the end walls.
        pts=[(side*(w/2+.017),-.055,h*.7),(side*(w/2+.03),-.055,h*.92),(side*(w/2+.045),0,h*1.02),(side*(w/2+.03),.055,h*.92),(side*(w/2+.017),.055,h*.7)]
        tube('BasketHandle',pts,.009,M['Leather'])

def run():
    global M,COL,ROOT,PARTS
    assert S.name=='MOL_ElderBedroom' and S.get('elder_room_revision')==6
    assert not any(o.name.startswith(P) for o in S.objects),'Do not duplicate additions'
    BASE.mkdir(parents=True,exist_ok=True);(BASE/'QA').mkdir(exist_ok=True)
    baseline={o.name:digest(o) for o in S.objects}
    (BASE/'QA/Original_Source_Fingerprints.json').write_text(json.dumps(baseline,indent=2))
    COL=bpy.data.collections.new('Elder_LifeDetails_20261029');S.collection.children.link(COL)
    ROOT=bpy.data.objects.new('Elder_LifeDetails_Root',None);COL.objects.link(ROOT)
    PARTS=[]
    M={k:material(k,v) for k,v in {'Linen':'D2C5A8','Sage':'899782','SageDark':'677B72','Rust':'B48269','Paper':'E9E3D3','PaperEdge':'C3BBA7','Ink':'505C5B','Wicker':'B99C70','WickerDark':'8B7355','Leather':'816454','Ceramic':'C8CFBD','Ochre':'C3A268','Blue':'6E8790'}.items()}
    M['Metal']=material('Metal','9D967F',.34,.55)

    # Reading chair: shaped cushion with piping, tucked against existing slats.
    box('Cushion',(0,0,0),(.16,.50,.30),M['Linen'],.066,rot=(0,-.18,0))
    for y in (-.23,.23):tube('PillowSeam',[(-.092,y,-.105),(-.108,y,0),(-.073,y,.109)],.003,M['Ochre'])
    for y in (-.085,.085):lathe('Button',(-.086,y,-.015),[(.008,0),(.008,.003)],M['Linen'],8)
    finish('RockingChair_LumbarPillow',(3.645,-4.8,.686))

    # Magazine basket is beside the chair, against the rear wall outside walk routes.
    basket('MagazineBasket',.49,.30,.31,(0,0,0))
    book('MagazineOne',.215,.25,.020,M['Blue'],z=.08,x=-.09,y=.01)
    # Standing magazines have distinct bound spines and offset heights.
    for i,(h,mat) in enumerate(((.30,M['Rust']),(.34,M['Sage']),(.285,M['Ochre']))):
        start=len(PARTS);book('Magazine',.23,h,.025,mat)
        bpy.context.view_layer.update()
        A=Matrix.Translation(Vector((.01+i*.042,.015,.065+h/2)))@Matrix.Rotation(math.radians(82+i*2),4,'X')
        for o in PARTS[start:]:o.matrix_world=A@o.matrix_world
    finish('Reading_MagazineBasket',(3.39,-5.71,.015))

    # Folded reading paper on the existing tea table, clear of the tea set.
    book('ReadingPaper',.19,.15,.009,M['Paper'])
    for j in range(5):box('PrintedColumn',(-.035+j*.02,-.01,.010),(.002,.09,.001),M['PaperEdge'],0)
    box('PrintedHeading',(0,.05,.011),(.12,.007,.001),M['Ink'],0)
    finish('Reading_FoldedPaper',(1.015,-4.90,.635),-.13)

    # Bed foot blanket follows the top surface then drapes over both sides.
    xs=[-1.26,-1.22,-1.16,-.95,-.65,-.3,0,.3,.65,.95,1.16,1.22,1.26]
    verts=[]
    for j in range(9):
        y=-.36+j*.09
        for x in xs:
            z=(.876 if abs(x)<=1.16 else (.838 if abs(x)<1.25 else .64))+.008*math.cos(j*1.7+x*13)
            verts.append((x,y,z))
    n=len(xs);faces=[(j*n+i,j*n+i+1,(j+1)*n+i+1,(j+1)*n+i) for j in range(8) for i in range(n-1)]
    cloth=mesh('BedBlanket',verts,faces,M['Sage']);mod=cloth.modifiers.new('Fabric thickness','SOLIDIFY');mod.thickness=.008;bpy.context.view_layer.objects.active=cloth;bpy.ops.object.modifier_apply(modifier=mod.name)
    for j in (1,7):tube('BlanketBinding',[Vector(verts[j*n+i])+Vector((0,0,.008)) for i in range(n)],.006,M['Linen'])
    for side in (-1,1):
        for j in range(10):tube('BlanketFringe',[(side*1.26,-.34+j*.075,.651),(side*1.268,-.34+j*.075,.602)],.0025,M['Linen'])
    blanket=finish('Bed_FootBlanket',(-3.28,2.77,0))
    bed=S.objects['Bed_Main'];inv=bed.matrix_world.inverted()
    for v in blanket.data.vertices:
        x=max(-4.42,min(-2.14,v.co.x));start=inv@Vector((x,v.co.y,2))
        hit,p,n,index=bed.ray_cast(start,(inv.to_3x3()@Vector((0,0,-1))).normalized())
        assert hit
        v.co.z+=(bed.matrix_world@p).z+.019-.876
    blanket.data.update()

    # Bedside personal items fit within the narrow free strips beside the clock.
    box('GlassesCaseBase',(0,0,.017),(.105,.225,.034),M['Leather'],.022)
    box('GlassesCaseLid',(0,0,.035),(.103,.222,.018),M['Ochre'],.016)
    box('CaseClasp',(.046,-.005,.031),(.013,.026,.013),M['Metal'])
    finish('Bedside_GlassesCase',(-1.596,5.40,.685))
    for i in range(3):box('Handkerchief',(0,0,.006+i*.012),(.12,.16,.012),M['Linen'],.008)
    for x in (-.042,.042):box('Hem',(x,0,.037),(.003,.145,.002),M['Sage'],0)
    finish('Bedside_FoldedHandkerchief',(-1.095,5.43,.685))

    # A notebook and pencil, placed on the free left end of the computer desk.
    book('Notebook',.30,.22,.024,M['Sage'])
    tube('NotebookPencil',[(-.08,-.062,.033),(.093,-.04,.033)],.004,M['Ochre'])
    tube('PencilTip',[(.093,-.04,.033),(.105,-.039,.033)],.002,M['Ink'])
    finish('ComputerDesk_Notebook',(2.85,5.40,.7952),-.10)

    # Small flip calendar, front readable from the chair (-Y).
    box('CalendarBase',(0,0,.007),(.23,.15,.014),M['Leather'])
    box('CalendarBack',(0,.035,.105),(.216,.012,.205),M['Sage'],.004,rot=(math.radians(15),0,0))
    page=box('CalendarPage',(0,.016,.112),(.200,.007,.177),M['Paper'],.002,rot=(math.radians(15),0,0))
    bpy.context.view_layer.update()
    A=page.matrix_world.copy()
    for row in range(5):
        for col in range(7):
            day=row*7+col+1
            if day>31:continue
            o=box('CalendarDay',(-.077+col*.025,-.005,.040-row*.024),(.008,.0015,.011),M['Rust'] if col==6 else M['Ink'],0)
            bpy.context.view_layer.update()
            o.matrix_world=A@o.matrix_world
    o=box('CalendarHeader',(0,-.005,.070),(.15,.0015,.008),M['Rust'],0);bpy.context.view_layer.update();o.matrix_world=A@o.matrix_world
    for x in (-.068,.068):tube('CalendarRing',[(x,-.018,.193),(x,-.012,.218),(x,.014,.219),(x,.023,.193)],.004,M['Metal'])
    finish('ComputerDesk_FlipCalendar',(2.83,5.73,.7952),-.08)

    # Open pen pot with pencils and an eraser; visible hollow top.
    lathe('PenPot',(0,0,0),[(.038,0),(.045,.008),(.045,.105),(.040,.110),(.034,.106),(.033,.014)],M['Ceramic'])
    for i,(x,y,h) in enumerate(((-.017,0,.18),(.014,.012,.158),(.006,-.012,.165))):
        tube('Pen',[(x,y,.028),(x+(i-1)*.018,y+.009,h)],.004,M['Ochre'] if i!=1 else M['Blue'])
        tube('PenTip',[(x+(i-1)*.018,y+.009,h),(x+(i-1)*.019,y+.010,h+.012)],.002,M['Ink'])
    finish('ComputerDesk_PencilPot',(3.08,5.74,.7952))

    # Right side: ceramic lidded cup on a warm cork coaster.
    lathe('Coaster',(0,0,0),[(.072,0),(.072,.006)],M['Wicker'])
    lathe('Cup',(0,0,.006),[(.040,0),(.049,.014),(.052,.114),(.047,.120),(.041,.116),(.039,.015)],M['Ceramic'])
    lathe('Lid',(0,0,.123),[(.056,0),(.056,.007),(.014,.014),(.012,.030)],M['Ceramic'])
    pts=[(.049+.040*math.sin(t),0,.073+.040*math.cos(t)) for t in [j*math.pi/10 for j in range(11)]]
    tube('MugHandle',pts,.008,M['Ceramic'])
    finish('ComputerDesk_CoveredMug',(4.40,5.52,.7952))

    # Two lidded fabric boxes under the right end of the desk; clear chair and tower.
    for i,mat in enumerate((M['SageDark'],M['Linen'])):
        h=.23 if i==0 else .19;w=.43 if i==0 else .40;d=.39 if i==0 else .36
        box('FabricBox',(0,0,h/2),(w,d,h),mat,.025)
        box('BoxLid',(0,0,h-.006),(w+.016,d+.016,.029),mat,.010)
        box('LabelFrame',(0,-d/2-.005,h*.55),(.115,.008,.049),M['Leather'],.004)
        box('PaperLabel',(0,-d/2-.010,h*.55),(.094,.002,.031),M['Paper'],.002)
        box('LabelRule',(0,-d/2-.012,h*.55),(.064,.001,.003),M['PaperEdge'],0)
        finish('Storage_FabricBox_'+str(i),(4.38,5.67,.015 if i==0 else .26),.025 if i==1 else 0)

    # Bookcase top: two family albums and a small keepsake box.
    book('Album',.33,.245,.042,M['Rust']);book('Album',.31,.23,.038,M['Sage'],z=.043,x=.012,angle=-.035)
    finish('Storage_FamilyAlbums',(1.48,-5.73,2.415),.035)
    box('KeepsakeBase',(0,0,.07),(.27,.24,.14),M['Wicker'],.01)
    box('KeepsakeLid',(0,0,.145),(.282,.252,.022),M['Ochre'],.009)
    box('KeepsakeClasp',(0,.125,.104),(.028,.009,.031),M['Metal'])
    finish('Storage_KeepsakeBox',(2.13,-5.73,2.415))

    # A modest wall photo pair above the left end of the computer corner.
    for i in range(2):
        w=.29 if i==0 else .24;h=.36 if i==0 else .30
        box('PhotoBack',(0,0,h/2),(w,.023,h),M['Leather'])
        box('PhotoMat',(0,-.015,h/2),(w-.025,.006,h-.025),M['Paper'])
        box('PhotoArt',(0,-.020,h/2),(w-.07,.003,h-.07),M['Blue'] if i==0 else M['Sage'])
        for j in range(2):
            xx=(-.046 if j==0 else .046);zz=h*.51
            box('PersonShoulder',(xx,-.024,zz-.036),(.075,.004,.075),M['Rust'] if j==0 else M['Ochre'],.022)
            # A 12 sided flat silhouette head, front normal -Y.
            head=lathe('PersonHead',(0,0,0),[(.024,0),(.024,.003)],M['Linen'],12)
            head.rotation_euler=(math.pi/2,0,0);head.location=(xx,-.026,zz+.024)
        finish('ComputerCorner_FamilyPhoto_'+str(i),(1.72+i*.39,6.055,1.87+i*.16),0)

    S.frame_set(1);bpy.context.view_layer.update()
    drift=[name for name,val in baseline.items() if digest(S.objects[name])!=val]
    assert not drift,drift
    new=[o for o in S.objects if o.name.startswith(P)]
    S['elder_room_revision']=7;S['elder_life_details']='LifeDetails_20261029: reading/bedside/computer desk/storage'
    report={'oldObjectsUnchanged':len(baseline),'newMeshes':len(new),'newTriangles':sum(len(o.data.polygons) for o in new),'newMaterials':len(M),'drift':drift,'sourcePrevious':'Refinement_20261028/MirrorOfLife_ElderRoom_Refined.blend'}
    (BASE/'QA/Source_Additions.json').write_text(json.dumps(report,indent=2))
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Level04_ElderRoom_Current.blend'))
    print(json.dumps(report))

if __name__=='__main__':run()
