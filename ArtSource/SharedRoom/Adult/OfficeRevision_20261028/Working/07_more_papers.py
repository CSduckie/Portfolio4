"""Add restrained overtime paper dressing. No save/export/live-editor calls.

Call apply(scene) on a NEW working source copied from frozen OfficeRevision v9.
Every new object/data block starts ADULT_OvertimePaper_; materials are reused.
Coordinates are template-native Blender metres (x, depth, height).
The paper piles are decorative, never copies of the work_documents pickup.
"""
import bpy
import json
import math
import random
from pathlib import Path
from mathutils import Matrix, Vector

PREFIX = 'ADULT_OvertimePaper_'
OUT = Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/OfficeRevision_20261028/Working')
MATERIALS = ('ADULT_Paper', 'ADULT_PaperEdge', 'ADULT_Ink', 'ADULT_Sage',
             'ADULT_Navy', 'ADULT_Terracotta', 'ADULT_Graphite', 'ADULT_Metal')


class MeshBuilder:
    """Batch small flat-shaded solids into one mesh per paper group."""
    def __init__(self):
        self.vertices, self.faces, self.indices = [], [], []

    def mesh(self, vertices, faces, material, matrix=None):
        matrix = matrix or Matrix.Identity(4)
        start = len(self.vertices)
        self.vertices.extend(tuple(matrix @ Vector(v)) for v in vertices)
        self.faces.extend(tuple(start+i for i in f) for f in faces)
        self.indices.extend([MATERIALS.index(material)] * len(faces))

    def box(self, pos, size, material, yaw=0):
        x,y,z = (s*.5 for s in size)
        verts = [(-x,-y,-z),(-x,-y,z),(-x,y,-z),(-x,y,z),
                 (x,-y,-z),(x,-y,z),(x,y,-z),(x,y,z)]
        # Outward-facing solid, no coplanar paperprint surfaces.
        faces = [(0,2,6,4),(1,5,7,3),(0,4,5,1),(2,3,7,6),(0,1,3,2),(4,6,7,5)]
        self.mesh(verts, faces, material, Matrix.Translation(pos) @ Matrix.Rotation(yaw,4,'Z'))

    def rod(self, a, b, radius, material, sides=6):
        a,b = Vector(a),Vector(b)
        delta = b-a
        transform = Matrix.Translation((a+b)*.5) @ delta.to_track_quat('Z','Y').to_matrix().to_4x4()
        n=sides
        vs=[(radius*math.cos(i*math.tau/n),radius*math.sin(i*math.tau/n),z)
            for z in (-delta.length*.5,delta.length*.5) for i in range(n)]
        fs=[tuple(reversed(range(n))),tuple(range(n,2*n))]
        fs += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        self.mesh(vs,fs,material,transform)

    def build(self, scene, name, parent):
        data=bpy.data.meshes.new(name+'_Mesh')
        data.from_pydata(self.vertices,[],self.faces)
        for n in MATERIALS:data.materials.append(bpy.data.materials[n])
        for p,idx in zip(data.polygons,self.indices):p.material_index=idx;p.use_smooth=False
        data.update()
        obj=bpy.data.objects.new(name,data);scene.collection.objects.link(obj);obj.parent=parent
        obj['unity_collider']='none'
        obj['adult_decorative_only']=True
        obj['purpose']='Ordinary office drafts; no interaction, quest content, or pickup identity'
        return obj


def _empty(scene,name,pos,parent,yaw=0):
    obj=bpy.data.objects.new(name,None);scene.collection.objects.link(obj);obj.parent=parent
    obj.matrix_world=Matrix.Translation(pos) @ Matrix.Rotation(yaw,4,'Z')
    obj['unity_collider']='none'
    obj['adult_decorative_only']=True
    return obj


def _print(builder,x,y,z,width,depth,seed):
    """Small abstract report layout; intentionally no task label or icon."""
    rng=random.Random(seed)
    builder.box((x-width*.13,y+depth*.32,z),(width*.53,.007,.00035),'ADULT_Ink')
    for i in range(5):
        w=width*rng.uniform(.45,.70)
        builder.box((x-width*.05,y+depth*.20-i*depth*.087,z),(w,.0018,.00025),'ADULT_PaperEdge')
    for j in range(3):
        builder.box((x-width*.27+j*width*.20,y-depth*.25,z),(width*.13,.025+.007*j,.0003),'ADULT_PaperEdge')


def _clip(builder,x,y,z):
    """Folded black binder clip with two small metal wire handles."""
    builder.box((x,y,z+.003),(.033,.014,.006),'ADULT_Graphite')
    for sign in (-1,1):
        yy=y+sign*.006
        points=[(x-.011,yy,z+.006),(x-.010,yy+sign*.019,z+.020),
                (x+.010,yy+sign*.019,z+.020),(x+.011,yy,z+.006)]
        for a,b in zip(points,points[1:]):builder.rod(a,b,.0014,'ADULT_Metal')


def _packet(builder,xy,z,height,width,depth,color,seed,clip=False,folder=True):
    """A closed packet with fine visible paper edges and skewed top leaves.

    Internal page bundles are solid. Twelve shallow side seams suggest many
    sheets without generating hundreds of independent paper objects.
    """
    rng=random.Random(seed);x,y=xy
    cover=.0022 if folder else .0008
    builder.box((x,y,z+cover*.5),(width,depth,cover),color if folder else 'ADULT_Paper')
    core=max(.002,height-cover-.007)
    builder.box((x,y,z+cover+core*.5),(width-.010,depth-.010,core),'ADULT_PaperEdge')
    seams=min(12,max(3,int(core/.004)))
    for i in range(seams):
        zz=z+cover+core*(i+.5)/seams
        offset=rng.uniform(-.002,.002)
        builder.box((x+offset,y-depth*.5+.0035,zz),(width-.012,.0017,.00065),'ADULT_Paper')
        builder.box((x+width*.5-.0035,y+offset,zz),(.0017,depth-.012,.00065),'ADULT_Paper')
    top=z+cover+core
    for i in range(3):
        jitter=(rng.uniform(-.003,.003),rng.uniform(-.004,.004))
        builder.box((x+jitter[0],y+jitter[1],top+.0009+i*.0013),
                    (width-.008,depth-.012,.0012),'ADULT_Paper',rng.uniform(-.018,.018))
    top=top+.0042
    if folder:
        builder.box((x,y,top+.0011),(width,depth,.0022),color)
        top+=.0022
        builder.box((x-width*.10,y+depth*.14,top+.0007),(width*.58,depth*.29,.0014),'ADULT_Paper')
        builder.box((x-width*.14,y+depth*.19,top+.0016),(width*.38,.004,.0003),'ADULT_Ink')
        builder.box((x-width*.16,y+depth*.11,top+.0016),(width*.31,.002,.0003),'ADULT_PaperEdge')
        # Narrow index tab peeks from the side rather than resembling a book spine.
        builder.box((x+width*.5+.005,y-depth*.20,top-.001),(.019,.047,.0018),'ADULT_Paper')
    else:
        _print(builder,x,y,top+.0001,width-.025,depth-.025,seed)
    if clip:_clip(builder,x-width*.30,y+depth*.44,top+.002)
    return top


def _leaf(builder,xy,z,yaw,seed):
    # Folded corner is an actual raised triangle, not a hovering full sheet.
    w,d=.224,.294;x,y=xy;fold=.031
    verts=[(-w/2,-d/2,0),(w/2,-d/2,0),(w/2,d/2-fold,0),
           (w/2-fold,d/2,0),(-w/2,d/2,0),(w/2-fold,d/2-fold,.009)]
    mat=Matrix.Translation((x,y,z+.0007)) @ Matrix.Rotation(yaw,4,'Z')
    builder.mesh(verts,[(0,1,2,3,4),(2,5,3)],'ADULT_Paper',mat)
    # Low solid substrate makes the flat leaf visible from beneath too.
    builder.box((x,y,z+.0003),(w-.001,d-.001,.0006),'ADULT_PaperEdge',yaw)
    # Abstract marks are rotated with the leaf by authoring a small local mesh.
    tiny=MeshBuilder();_print(tiny,0,0,.0010,w,d,seed)
    base=len(builder.vertices)
    builder.vertices.extend(tuple(mat@Vector(v)) for v in tiny.vertices)
    builder.faces.extend(tuple(base+i for i in f) for f in tiny.faces)
    builder.indices.extend(tiny.indices)


def _bounds(objs):
    pts=[o.matrix_world@v.co for o in objs if o.type=='MESH' for v in o.data.vertices]
    return {'min':[min(v[i] for v in pts) for i in range(3)],
            'max':[max(v[i] for v in pts) for i in range(3)]}


def apply(scene):
    if scene.name!='MOL_AdultOffice':raise RuntimeError('Wrong source scene')
    existing=scene.objects.get(PREFIX+'Root')
    if existing:return json.loads(existing['addition_report'])
    if any(o.name.startswith(PREFIX) for o in scene.objects):raise RuntimeError('Partial paper dressing already exists')
    missing=[n for n in MATERIALS if n not in bpy.data.materials]
    if missing:raise RuntimeError('Reuse materials missing: '+str(missing))
    root=scene.objects['MOL_AdultRoom_Root']
    original=set(o.name for o in scene.objects)
    addition=_empty(scene,PREFIX+'Root',(0,0,0),root)
    groups=[]

    def group(label,pos,yaw,kind):
        obj=_empty(scene,PREFIX+label,pos,addition,yaw)
        obj['placement_kind']=kind
        return obj,MeshBuilder()

    # 1. Tall uneven bundles tucked beside the computer desk/back wall.
    g,b=group('Floor_WorkDeskSide',(.66,5.60,.015),-.045,'floor')
    z=0
    for i,(h,c) in enumerate(((.080,'ADULT_Sage'),(.094,'ADULT_Navy'),(.075,'ADULT_Terracotta'))):
        z=_packet(b,((i%2)*.008,(i-1)*.006),z,h,.320,.420,c,100+i,clip=i==2)+.001
    _packet(b,(.238,-.313),0,.049,.253,.316,'ADULT_Sage',110,clip=True,folder=False)
    groups.append((g,b.build(scene,g.name+'_Visual',g)))

    # 2. A medium pile at the file-desk wall; south edge stays clear of moved bin.
    g,b=group('Floor_FileCorner',(-4.47,-2.02,.015),.075,'floor')
    z=0
    for i,(h,c) in enumerate(((.052,'ADULT_Navy'),(.065,'ADULT_Sage'),(.043,'ADULT_Terracotta'))):
        z=_packet(b,((i-1)*.006,(i%2)*.008),z,h,.312,.390,c,200+i,clip=i==2)+.001
    _packet(b,(.150,-.337),0,.022,.239,.296,'ADULT_Sage',210,folder=False)
    _leaf(b,(.237,-.319),.024,.19,211)
    groups.append((g,b.build(scene,g.name+'_Visual',g)))

    # 3. A low wall-side backlog by the file-desk return, outside the door lane.
    g,b=group('Floor_SouthWall',(-1.90,-5.61,.015),-.035,'floor')
    z=0
    for i,(h,c) in enumerate(((.043,'ADULT_Terracotta'),(.054,'ADULT_Sage'),(.047,'ADULT_Navy'))):
        z=_packet(b,((i-1)*.008,-i*.004),z,h,.316,.393,c,300+i,clip=i==2)+.001
    _leaf(b,(-.174,.247),0,-.18,310)
    groups.append((g,b.build(scene,g.name+'_Visual',g)))

    # 4. Main desktop front/right: separate from task document and relocated mouse.
    g,b=group('Desk_ComputerDrafts',(3.84,4.55,1.035),math.pi/2+.025,'desktop')
    z=_packet(b,(0,0),0,.021,.267,.355,'ADULT_Sage',400,folder=True)
    _packet(b,(.004,-.003),z+.001,.025,.254,.343,'ADULT_Navy',401,clip=True,folder=False)
    groups.append((g,b.build(scene,g.name+'_Visual',g)))

    # 5. White return desk: useful small pile beside existing open file, not on books.
    g,b=group('Desk_FileDrafts',(-2.77,-5.49,.895),-.055,'desktop')
    z=_packet(b,(0,0),0,.026,.296,.376,'ADULT_Terracotta',500,folder=True)
    _packet(b,(.004,-.004),z+.001,.030,.282,.358,'ADULT_Sage',501,clip=True,folder=False)
    groups.append((g,b.build(scene,g.name+'_Visual',g)))

    bpy.context.view_layer.update()
    added=sorted(set(o.name for o in scene.objects)-original)
    assert all(n.startswith(PREFIX) for n in added)
    report={'status':'APPLIED','prefix':PREFIX,'addedObjects':added,
            'materialsReused':list(MATERIALS),'floorGroups':3,'desktopGroups':2,
            'newInteractions':0,'colliders':'none; all papers decorative',
            'taskDocumentPolicy':'No existing pickup object, mesh, custom property, or task label copied',
            'groups':[{'name':g.name,'kind':g['placement_kind'],'boundsBlender':_bounds([m]),
                       'vertices':len(m.data.vertices),'triangles':sum(len(p.vertices)-2 for p in m.data.polygons)}
                      for g,m in groups],
            'reservedNewMouseUnity':[3.16,1.115,4.99],
            'reservedNewBinUnityXZ':[-4.78,-4.29,-3.20,-2.70],
            'sourceSaved':False,'exported':False}
    addition['addition_report']=json.dumps(report)
    OUT.mkdir(parents=True,exist_ok=True)
    (OUT/'Overtime_Papers_Changes.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    return report
