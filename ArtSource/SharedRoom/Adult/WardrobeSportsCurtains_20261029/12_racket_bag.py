"""Add a static, low-poly badminton sleeve by the bed; never save/export here.

apply(scene) is the only entry point. Coordinates are Blender metres (X, depth, Z).
The revision-10 source contains no object named racket/badminton/球拍/羽毛球.
All existing objects, materials, animations and functional roots remain untouched.
"""
import bpy
import math
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

PREFIX = 'ADULT_BadmintonBag_'
FLOOR = .015


def apply(scene):
    assert scene.name == 'MOL_AdultOffice', scene.name
    assert not any(o.name.startswith(PREFIX) for o in scene.objects), 'Already installed'
    original = list(scene.objects)
    original_names = {o.name for o in original}
    collection = bpy.data.collections.new(PREFIX + 'Collection')
    scene.collection.children.link(collection)
    created = []
    materials = {k: bpy.data.materials['ADULT_' + k]
                 for k in ('Teal', 'Navy', 'Graphite', 'PaperEdge', 'Brass', 'Dark')}

    def empty(suffix, parent=None):
        o = bpy.data.objects.new(PREFIX + suffix, None)
        collection.objects.link(o)
        o.parent = parent
        o['unity_collider'] = 'none'
        o['adult_decoration'] = True
        created.append(o)
        return o

    root = empty('Root')
    root.location = (-.70, 5.84, FLOOR)
    root['placement_note'] = 'North wall, visible beside bed/bedside table; static decoration'
    lean = empty('Lean', root)
    lean.rotation_euler.x = math.radians(-8)

    def mesh(suffix, vertices, faces, material, parent=lean):
        data = bpy.data.meshes.new(PREFIX + suffix + '_Mesh')
        data.from_pydata(vertices, [], faces)
        data.update()
        ob = bpy.data.objects.new(PREFIX + suffix, data)
        collection.objects.link(ob)
        ob.parent = parent
        data.materials.append(materials[material])
        ob['unity_collider'] = 'none'
        ob['adult_decoration'] = True
        created.append(ob)
        return ob

    def box(suffix, position, size, material, parent=lean):
        x, y, z = [v / 2 for v in size]
        verts = [(-x,-y,-z),(-x,-y,z),(-x,y,-z),(-x,y,z),
                 (x,-y,-z),(x,-y,z),(x,y,-z),(x,y,z)]
        faces = [(2,6,4,0),(5,7,3,1),(4,5,1,0),
                 (3,7,6,2),(1,3,2,0),(6,7,5,4)]
        ob = mesh(suffix, verts, faces, material, parent)
        ob.location = position
        return ob

    def tubes(suffix, paths, radius, material, sides=6):
        # Batched short, low-sided tubes. No curves/modifiers or export dependency.
        verts, faces = [], []
        for path in paths:
            for a, b in zip(path, path[1:]):
                a, b = Vector(a), Vector(b)
                tangent = b-a
                if tangent.length < 1e-7:
                    continue
                q = tangent.to_track_quat('Z', 'Y')
                start = len(verts)
                for point in (a,b):
                    for j in range(sides):
                        angle = 2*math.pi*j/sides
                        verts.append(tuple(point + q @ Vector((radius*math.cos(angle),radius*math.sin(angle),0))))
                faces.extend([tuple(start+j for j in reversed(range(sides))),
                              tuple(start+sides+j for j in range(sides))])
                faces.extend((start+j,start+(j+1)%sides,start+sides+(j+1)%sides,start+sides+j) for j in range(sides))
        return mesh(suffix, verts, faces, material)

    # An asymmetric soft teardrop silhouette: covered oval racket head at bottom,
    # tapered throat above, exposed grip at the neck. Flat-shaded shallow facets.
    outline = [(-.065,.004),(.065,.004),(.127,.036),(.157,.120),
               (.163,.232),(.145,.325),(.108,.415),(.067,.505),
               (.050,.635),(-.050,.635),(-.067,.505),(-.108,.415),
               (-.145,.325),(-.163,.232),(-.157,.120),(-.127,.036)]
    count = len(outline)
    verts = [(x,-.043,z) for x,z in outline]
    verts += [(x*.89,-.060,.30+(z-.30)*.94) for x,z in outline]
    verts.append((.014,-.068,.285))
    faces = []
    for i in range(count):
        j=(i+1)%count
        faces.extend([(i,j,count+j,count+i),(count+i,count+j,2*count)])
    front = mesh('Fabric_Front',verts,faces,'Teal')
    backverts = [(x,.046,z) for x,z in outline]
    backverts.append((0,.048,.29))
    mesh('Fabric_Back',backverts,[(i,count,(i+1)%count) for i in range(count)],'Navy')
    mesh('Fabric_Gusset',[(x,y,z) for y in (-.043,.046) for x,z in outline],
         [(i,i+count,(i+1)%count+count,(i+1)%count) for i in range(count)],'Navy')
    closed_path = [(x,-.045,z) for x,z in outline] + [(outline[0][0],-.045,outline[0][1])]
    tubes('Edge_Piping',[closed_path],.0028,'Navy',5)
    # Zipper follows one side of the throat and rounded head, with a warm pull.
    zipper = [(x-.003,-.049,z) for x,z in outline[3:9]]
    tubes('Zipper_Tape',[zipper],.0045,'Graphite',5)
    teeth=[]
    for a,b in zip(zipper,zipper[1:]):
        a,b=Vector(a),Vector(b)
        for k in range(max(1,int((b-a).length/.019))):
            p=a.lerp(b,(k+.5)/max(1,int((b-a).length/.019)))
            teeth.append([tuple(p+Vector((-.003,-.003,0))),tuple(p+Vector((.003,-.003,0)))])
    tubes('Zipper_Teeth',teeth,.0014,'Brass',4)
    tubes('Zipper_Pull',[[ (.047,-.056,.606),(.062,-.064,.591),(.062,-.064,.573),
                          (.049,-.064,.570),(.045,-.064,.588),(.047,-.056,.606)]],.0025,'Brass',5)
    # Soft webbing ribbon, attached at both ends; compact so it stays by the wall.
    strap=[(-.12,-.049,.13),(-.135,-.091,.23),(-.12,-.103,.36),
           (-.087,-.099,.50),(-.049,-.053,.582)]
    sv=[]
    for x,y,z in strap:
        sv.extend([(x-.013,y-.002,z),(x+.013,y-.002,z),
                   (x-.013,y+.002,z),(x+.013,y+.002,z)])
    sf=[]
    for i in range(len(strap)-1):
        a,b=4*i,4*(i+1)
        sf.extend([(a,a+1,b+1,b),(a+2,b+2,b+3,a+3),
                   (a,a+4,a+6,a+2),(a+1,a+3,a+7,a+5)])
    sf += [(0,2,3,1),(16,17,19,18)]
    mesh('Shoulder_Webbing',sv,sf,'Graphite')
    tubes('Shoulder_Stitch',[[tuple(Vector(p)+Vector((.009,-.004,0))) for p in strap]],.0009,'PaperEdge',4)
    box('Webbing_Adjuster',(-.113,-.106,.38),(.036,.009,.027),'Brass')
    box('Webbing_Adjuster_Inset',(-.113,-.111,.38),(.021,.002,.014),'Graphite')
    # Full racket frame/shaft inside the sleeve; the exposed wrapped handle is
    # recognizable above the narrow neck. Shaft/head are intentionally covered.
    oval=[(.116*math.sin(i*2*math.pi/18),0,.233+.174*math.cos(i*2*math.pi/18)) for i in range(19)]
    tubes('Racket_Frame',[oval],.006,'Graphite',6)
    tubes('Racket_Shaft',[[ (0,0,.402),(0,0,.686)]],.004,'Brass',6)
    tubes('Racket_Grip',[[ (0,0,.678),(0,0,.825)]],.017,'Graphite',8)
    tubes('Racket_GripCap',[[ (0,0,.824),(0,0,.839)]],.021,'Navy',8)
    helix=[]
    for i in range(49):
        t=i/48; angle=t*math.pi*2*6
        helix.append((.0175*math.cos(angle),.0175*math.sin(angle),.683+t*.138))
    tubes('Racket_GripWrap',[helix],.0012,'PaperEdge',4)
    box('Neck_Reinforcement',(0,-.065,.601),(.105,.007,.049),'Navy')
    # Small warm label and a simple shuttlecock emblem, no imitation logo.
    box('Label',( .047,-.068,.277),(.064,.004,.043),'Brass')
    tubes('Label_Shuttle',[[ (.047,-.071,.267),(.047,-.071,.277)],
                           [(.047,-.071,.277),(.033,-.071,.289)],
                           [(.047,-.071,.277),(.047,-.071,.292)],
                           [(.047,-.071,.277),(.061,-.071,.289)]],.0018,'PaperEdge',5)

    bpy.context.view_layer.update()
    # Ground the leaned textile and add two level, dark rubber wear patches.
    dg=bpy.context.evaluated_depsgraph_get()
    allpoints=[o.matrix_world@v.co for o in created if o.type=='MESH' for v in o.data.vertices]
    lean.location.z += FLOOR-min(p.z for p in allpoints)
    bpy.context.view_layer.update()
    for side in (-1,1):
        p=lean.matrix_world@Vector((side*.047,0,.007))
        box('Base_Patch_'+str(side),(p.x-root.location.x,p.y-root.location.y,.004),
            (.048,.072,.008),'Dark',root)
    bpy.context.view_layer.update()

    def evaluated(ob):
        eo=ob.evaluated_get(dg); data=eo.to_mesh()
        vertices=[eo.matrix_world@v.co for v in data.vertices]
        faces=[tuple(p.vertices) for p in data.polygons]
        eo.to_mesh_clear()
        return vertices,faces

    points=[]; bverts=[]; bfaces=[]
    for o in created:
        if o.type!='MESH':continue
        v,f=evaluated(o); offset=len(bverts)
        bverts.extend(v); bfaces.extend(tuple(offset+i for i in face) for face in f)
        points.extend(v)
    lo=[min(p[i] for p in points) for i in range(3)]
    hi=[max(p[i] for p in points) for i in range(3)]
    bag_bvh=BVHTree.FromPolygons(bverts,bfaces,all_triangles=False)
    overlap=[]
    near=[]
    for o in original:
        if o.type!='MESH' or o.hide_render or o.get('adult_export_exclude',False):continue
        v,f=evaluated(o)
        if not v:continue
        mn=[min(p[i] for p in v) for i in range(3)]
        mx=[max(p[i] for p in v) for i in range(3)]
        if any(mx[i]<lo[i]-.003 or mn[i]>hi[i]+.003 for i in range(3)):continue
        near.append(o.name)
        # Exact ground contact is intentional; all other old meshes are checked.
        if mx[2]<=FLOOR+.0001:continue
        pairs=bag_bvh.overlap(BVHTree.FromPolygons(v,f,all_triangles=False))
        if pairs:overlap.append({'name':o.name,'facePairs':len(pairs)})
    assert not overlap, 'Bag intersects existing geometry: '+str(overlap)
    assert abs(lo[2]-FLOOR)<1e-5, (lo,FLOOR)
    assert hi[2]<1.09, 'Must remain below curtains'
    assert hi[0]<-.3 and lo[1]>5.6, 'Must stay outside the central passage'
    assert all(o.animation_data is None for o in created)
    assert {o.name for o in original}==original_names
    # Ground support uses actual old floor BVH, at both added rubber soles.
    support=[]
    for o in created:
        if not o.name.startswith(PREFIX+'Base_Patch_'):continue
        v,f=evaluated(o)
        center=sum(v,Vector())/len(v)
        candidates=[]
        for floor in original:
            if floor.type!='MESH' or 'floor' not in floor.name.lower():continue
            fv,ff=evaluated(floor)
            hit=BVHTree.FromPolygons(fv,ff,all_triangles=False).ray_cast(Vector((center.x,center.y,.20)),Vector((0,0,-1)),.25)
            if hit[0] is not None and abs(hit[0].z-FLOOR)<.003:candidates.append({'floor':floor.name,'height':hit[0].z})
        assert candidates, 'Wear patch has no floor support: '+o.name
        support.append({'name':o.name,'hits':candidates})
    return {'module':'12_racket_bag','root':root.name,
            'addedNames':[o.name for o in created],'changedNames':[],
            'existingRacketMatches':[o.name for o in original if any(s in o.name.lower() for s in ('racket','badminton','球拍','羽毛球'))],
            'boundsBlender':{'min':lo,'max':hi},'groundSupport':support,
            'externalGeometryIntersections':overlap,'nearbyCheckedMeshes':near,
            'staticMeshCount':sum(o.type=='MESH' for o in created),
            'triangleCount':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in created if o.type=='MESH'),
            'materials':[m.name for m in materials.values()],
            'colliderPolicy':'No collider/interaction/animation; floor-side wall decoration',
            'coordinateNote':'Blender X,depth,Z; Unity X,height,Z=(X,Z,Y)'}
