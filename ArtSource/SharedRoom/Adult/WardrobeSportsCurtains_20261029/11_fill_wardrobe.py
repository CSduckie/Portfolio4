"""Add folded garments to the adult wardrobe without editing existing objects.

apply(scene) is incremental and idempotent. It does not save, export, use Unity,
modify an action, or overwrite a source. Added pieces use existing cloth materials
and one combined mesh per stack. Run in background Blender for isolated QA only.
"""
import bpy
import math
import json
import hashlib
import sys
from pathlib import Path
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

PREFIX = 'ADULT_WardrobeFill_'
MARK = 'adult_wardrobe_fill_20261029'
HERE = Path(__file__).resolve().parent
CLOTH = ['ADULT_Cloth_Navy', 'ADULT_Cloth_Shirt',
         'ADULT_Cloth_Grey', 'ADULT_Cloth_Stone']


def existing_fingerprint(scene):
    values = {}
    for o in scene.objects:
        if o.name.startswith(PREFIX):
            continue
        d = dict(parent=o.parent.name if o.parent else None,
                 basis=[list(row) for row in o.matrix_basis],
                 props={k: str(v) for k, v in o.items()})
        if o.type == 'MESH':
            d.update(vertices=[list(v.co) for v in o.data.vertices],
                     polygons=[list(p.vertices) for p in o.data.polygons],
                     material_indices=[p.material_index for p in o.data.polygons],
                     materials=[m.name if m else None for m in o.data.materials])
        if o.animation_data:
            ad = o.animation_data
            d['animation'] = dict(action=ad.action.name if ad.action else None,
                nla=[(t.name, [(s.name, s.action.name if s.action else None,
                                float(s.frame_start), float(s.frame_end))
                               for s in t.strips]) for t in ad.nla_tracks])
        values[o.name] = hashlib.sha256(json.dumps(d, sort_keys=True).encode()).hexdigest()
    return values


def bounds(objects, coordinate_root=None):
    points = []
    dg = bpy.context.evaluated_depsgraph_get()
    inv = coordinate_root.matrix_world.inverted() if coordinate_root else Matrix.Identity(4)
    for o in objects:
        if o.type != 'MESH':
            continue
        e = o.evaluated_get(dg)
        me = e.to_mesh()
        transform = inv @ e.matrix_world
        points.extend(transform @ v.co for v in me.vertices)
        e.to_mesh_clear()
    return dict(min=[min(p[i] for p in points) for i in range(3)],
                max=[max(p[i] for p in points) for i in range(3)]) if points else None


def world_bvh(objects):
    verts, faces = [], []
    dg = bpy.context.evaluated_depsgraph_get()
    for o in objects:
        if o.type != 'MESH':
            continue
        e = o.evaluated_get(dg)
        me = e.to_mesh()
        offset = len(verts)
        verts.extend(e.matrix_world @ v.co for v in me.vertices)
        faces.extend(tuple(offset+i for i in p.vertices) for p in me.polygons)
        e.to_mesh_clear()
    return BVHTree.FromPolygons(verts,faces)


class GarmentMesh:
    def __init__(self):
        self.v, self.f, self.mi = [], [], []

    def faces(self, verts, faces, material):
        offset = len(self.v)
        self.v.extend(verts)
        self.f.extend([tuple(offset + i for i in face) for face in faces])
        self.mi.extend([material] * len(faces))

    def pillow(self, pos, size, material, yaw=0, radius=.024):
        """Four faceted rings give a soft swollen cross section, no book spine."""
        w, d, h = size
        bevel = min(radius, w * .14, d * .19)
        c, s = math.cos(yaw), math.sin(yaw)
        verts = []
        # Narrowed bottom/top and bulging middle imply compressible cloth.
        for z, inset in [(-h/2, .012), (-h*.27, 0),
                         (h*.25, 0), (h/2, .013)]:
            a, b = w/2-inset, d/2-inset
            r = min(bevel, a*.4, b*.4)
            outline = [(-a+r,-b),(a-r,-b),(a,-b+r),(a,b-r),
                       (a-r,b),(-a+r,b),(-a,b-r),(-a,-b+r)]
            for x, y in outline:
                verts.append((pos[0]+c*x-s*y, pos[1]+s*x+c*y, pos[2]+z))
        fs = [tuple(reversed(range(8))), tuple(range(24,32))]
        fs.extend((r*8+i, r*8+(i+1)%8, (r+1)*8+(i+1)%8, (r+1)*8+i)
                  for r in range(3) for i in range(8))
        self.faces(verts, fs, material)

    def tube(self, points, radius, material, sides=5):
        verts = []
        for i, p in enumerate(points):
            tangent = Vector(points[min(i+1,len(points)-1)])-Vector(points[max(i-1,0)])
            tangent.normalize()
            helper = Vector((0,0,1)) if abs(tangent.z) < .9 else Vector((0,1,0))
            u = tangent.cross(helper).normalized()
            v = tangent.cross(u).normalized()
            for j in range(sides):
                a = j * math.tau/sides
                verts.append(Vector(p) + radius*(u*math.cos(a)+v*math.sin(a)))
        fs = [tuple(reversed(range(sides))),
              tuple(range((len(points)-1)*sides, len(points)*sides))]
        fs.extend((r*sides+j,r*sides+(j+1)%sides,
                   (r+1)*sides+(j+1)%sides,(r+1)*sides+j)
                  for r in range(len(points)-1) for j in range(sides))
        self.faces(verts,fs,material)

    def transformed(self, fn, pos, yaw):
        start = len(self.v)
        fn()
        c, s = math.cos(yaw), math.sin(yaw)
        for i in range(start,len(self.v)):
            x,y,z = self.v[i]
            self.v[i] = (pos[0]+c*x-s*y,pos[1]+s*x+c*y,pos[2]+z)

    def shirt_top(self, pos, width, depth, material, yaw=0):
        """A folded sleeve across the torso and raised open collar read as fabric."""
        def details():
            self.pillow((-.050,-.012,.008), (width*.68,depth*.30,.016),
                        material,yaw=-.28,radius=.014)
            # Short cuff over the folded sleeve, same cloth with visible thickness.
            self.pillow((width*.12,-depth*.12,.014), (.057,depth*.30,.014),
                        material,yaw=-.28,radius=.009)
            collar_mat = 1 if material != 1 else 3
            cy = depth*.25
            collar = [(-.053,cy-.008,.014),(-.041,cy+.030,.025),
                      (0,cy+.045,.029),(.041,cy+.030,.025),(.053,cy-.008,.014)]
            self.tube(collar,.009,collar_mat,sides=5)
            self.tube([(-.053,cy-.008,.014),(-.022,cy-.029,.009),(0,cy-.010,.006)],
                      .005,material,sides=4)
            self.tube([(.053,cy-.008,.014),(.022,cy-.029,.009),(0,cy-.010,.006)],
                      .005,material,sides=4)
            self.tube([(0,cy-.014,.008),(0,-depth*.26,.008)],.0025,collar_mat,sides=4)
        self.transformed(details,pos,yaw)

    def trouser_top(self, pos, width, depth, material, yaw=0):
        def details():
            # Two overlapping folded trouser legs and a thicker waistband.
            self.pillow((-.052,-.005,.010),(width*.56,depth*.83,.022),material,
                        yaw=.07,radius=.012)
            self.pillow((.052,.005,.017),(width*.56,depth*.83,.022),material,
                        yaw=-.065,radius=.012)
            self.pillow((0,depth*.33,.030),(width*.80,.038,.018),material,radius=.009)
            self.tube([(-.038,depth*.36,.041),(-.039,depth*.23,.030)],.0025,2,sides=4)
            self.tube([(.061,-depth*.28,.030),(.052,depth*.20,.031)],.002,2,sides=4)
        self.transformed(details,pos,yaw)

    def finish(self, name, parent):
        me = bpy.data.meshes.new(name+'_Mesh')
        me.from_pydata(self.v, [], self.f)
        me.update()
        for n in CLOTH:
            me.materials.append(bpy.data.materials[n])
        for p, mi in zip(me.polygons,self.mi):
            p.material_index = mi
        o = bpy.data.objects.new(name,me)
        bpy.context.scene.collection.objects.link(o)
        o.parent = parent
        o['unity_collider'] = 'none'
        o['adult_wardrobe_fill'] = True
        return o


def apply(scene):
    if scene.get(MARK):
        return json.loads(scene[MARK])
    assert not any(o.name.startswith(PREFIX) for o in scene.objects), 'Partial wardrobe fill already exists.'
    assert scene.objects.get('Adult_Wardrobe_Contents'), 'Requires completed v10 wardrobe.'
    assert all(bpy.data.materials.get(n) for n in CLOTH), 'Reuse original four cloth materials.'
    old_frame = scene.frame_current
    scene.frame_set(1)
    bpy.context.view_layer.update()
    frozen = existing_fingerprint(scene)
    archive = scene.objects['Adult_Archive_Root']
    root = bpy.data.objects.new(PREFIX+'Root',None)
    scene.collection.objects.link(root)
    root.parent = archive
    root['unity_collider'] = 'none'
    created = []
    stack_records = []
    # These coordinates are in the existing archive root, whose real transform
    # carries the entire wardrobe into the completed compact adult room.
    columns = [5.99,6.47,6.95,7.43]
    for row, y in enumerate((8.978,9.285)):
        for col,x in enumerate(columns):
            b = GarmentMesh()
            layers = 4 if row == 0 else 6
            bottom = .278
            for level in range(layers):
                h = .060 if row == 0 else .056
                width = .389 + .008*((col+level)%3)
                depth = .245 - .006*((level+row)%3)
                dx = .006*((level+col)%3-1)
                dy = .003*(level%2)
                yaw = (.018 if level%2 else -.016)*(1 if col%2 else -1)
                tone = ([0,2,0,3,2,1][(level+col)%6] if row else
                        [1,3,2,0,1,2][(level+col*2)%6])
                z = bottom+h/2
                b.pillow((x+dx,y+dy,z),(width,depth,h),tone,yaw=yaw)
                # A curved cloth fold runs only around the lower front edge.
                # No paper-edge slabs, rigid spine or contrasting book cover.
                fold = [(x+dx-width*.36,y-depth/2+.004,z-.008),
                        (x+dx-width*.13,y-depth/2-.001,z-.012),
                        (x+dx+width*.17,y-depth/2-.001,z-.010),
                        (x+dx+width*.36,y-depth/2+.005,z-.006)]
                b.tube(fold,.0024,tone,sides=4)
                bottom += h-.001
                if level == layers-1:
                    details_pos = (x+dx,y+dy,z+h/2-.003)
                    if col in (0,3):
                        b.trouser_top(details_pos,width,depth,tone,yaw)
                    else:
                        b.shirt_top(details_pos,width,depth,tone,yaw)
            name = PREFIX+'Lower_%s_%02d' % ('Front' if row == 0 else 'Back',col)
            obj = b.finish(name,root)
            obj['garment_count'] = layers
            obj['garment_kind'] = 'folded trousers' if col in (0,3) else 'folded shirts and knits'
            created.append(obj)
            stack_records.append(dict(name=name,garments=layers,row=row,column=col))

    # Existing upper blocks keep their original data and transform; softly folded
    # top caps add sleeve/neckline cues, rather than altering any old mesh.
    for i,top_index in enumerate((2,3,2)):
        old = scene.objects['Adult_Wardrobe_Folded_%d_%d' % (i,top_index)]
        local_bounds = bounds([old],archive)
        x = (local_bounds['min'][0]+local_bounds['max'][0])/2
        y = (local_bounds['min'][1]+local_bounds['max'][1])/2
        top = local_bounds['max'][2]
        tone = (i+top_index)%4
        b = GarmentMesh()
        b.pillow((x,y,top+.008),(.425,.386,.022),tone,radius=.025)
        b.shirt_top((x,y,top+.017),.425,.386,tone,yaw=.012*(i-1))
        obj = b.finish(PREFIX+'Upper_ClothCue_%02d' % i,root)
        obj['garment_kind'] = 'soft folded sleeve and collar on original garment'
        created.append(obj)
    bpy.context.view_layer.update()
    lower = [o for o in created if '_Lower_' in o.name]
    lb = bounds(lower,archive)
    assert lb['min'][0] > 5.75 and lb['max'][0] < 7.70,lb
    assert lb['min'][1] > 8.82 and lb['max'][1] < 9.43,lb
    assert lb['min'][2] >= .274 and lb['max'][2] < .775,lb
    # Closed door back surface is archive Y=8.737; opening swings outward -Y.
    closed_door_clearance = lb['min'][1] - 8.737
    assert closed_door_clearance > .075
    assert existing_fingerprint(scene) == frozen,'Existing source object was modified.'
    lower_tree = world_bvh(lower)
    structure = [scene.objects[n] for n in (
        'Adult_Archive_LeftSide','Adult_Archive_Divider','Adult_Archive_RightSide',
        'Adult_Archive_Back','Adult_Archive_Platform','Adult_Archive_Crown',
        'Adult_Archive_InnerShelf_00')]
    assert not lower_tree.overlap(world_bvh(structure)), 'New cloth intersects carcase.'
    sampled_frames = []
    for frame in (1,4,8,12,16):
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        cloth_tree = world_bvh(created)
        for name in ('Adult_Archive_Door_Left','Adult_Archive_Door_Right'):
            door = scene.objects[name]
            hits = cloth_tree.overlap(world_bvh(door.children_recursive))
            assert not hits, (name,frame,len(hits))
        sampled_frames.append(frame)
    scene.frame_set(1)
    bpy.context.view_layer.update()
    assert existing_fingerprint(scene) == frozen,'Door sampling modified existing objects.'
    report = dict(status='PASS',newRoot=root.name,
                  newNames=[root.name]+[o.name for o in created],
                  addedFoldedStacks=8,addedGarments=sum(r['garments'] for r in stack_records),
                  upperVisualCues=3,stackRecords=stack_records,
                  lowerBoundsArchiveLocal=lb,worldBounds=bounds(created),
                  rootMatrixWorld=[list(row) for row in root.matrix_world],
                  closedDoorClearanceArchiveLocal=closed_door_clearance,
                  lowerShelfClearanceArchiveLocal=.775-lb['max'][2],
                  lowerCompartmentHeightUsage=(lb['max'][2]-.275)/.50,
                  carcaseMeshIntersectionCount=0,doorMeshIntersectionCount=0,
                  doorFramesTested=sampled_frames,
                  reusedMaterials=CLOTH,newMaterials=0,allNewColliders='none',
                  meshCount=len(created),vertices=sum(len(o.data.vertices) for o in created),
                  polygons=sum(len(o.data.polygons) for o in created),
                  existingObjectsUnchanged=len(frozen),
                  protectedDoors=['Adult_Archive_Door_Left','Adult_Archive_Door_Right'])
    scene[MARK] = json.dumps(report,ensure_ascii=False)
    scene.frame_set(old_frame)
    return report


def standalone_qa():
    """Isolated background-only execution; never saves or exports the blend."""
    scene = bpy.context.scene
    base = Path(bpy.data.filepath)
    before_hash = hashlib.sha256(base.read_bytes()).hexdigest()
    if '--inspect' in sys.argv:
        scene.frame_set(1)
        bpy.context.view_layer.update()
        names = ['Adult_Archive_Root','Adult_Wardrobe_Contents',
                 'Adult_Archive_Platform','Adult_Archive_InnerShelf_00',
                 'Adult_Archive_Door_Left','Adult_Archive_Door_Right','Preview_Archive']
        print('WARDROBE_INSPECT',json.dumps({n:dict(
            matrix=[list(row) for row in scene.objects[n].matrix_world],
            local=[list(row) for row in scene.objects[n].matrix_basis],
            dimensions=list(scene.objects[n].dimensions)) for n in names}))
        return
    report = apply(scene)
    assert apply(scene) == report,'Not idempotent.'
    qa = HERE/'QA'
    qa.mkdir(parents=True,exist_ok=True)
    report['sourcePath'] = str(base)
    report['sourceHash'] = before_hash
    scene.frame_set(16)
    bpy.context.view_layer.update()
    root = scene.objects['Adult_Archive_Root']
    for o in scene.objects:
        if o.name == 'Room_Roof_Optional':
            o.hide_render = True
    # Match the archive's actual world matrix rather than old canonical room axes.
    camera_data = bpy.data.cameras.new(PREFIX+'QACamera_Data')
    camera = bpy.data.objects.new(PREFIX+'QACamera',camera_data)
    scene.collection.objects.link(camera)
    pos = root.matrix_world @ Vector((6.80,5.70,2.13))
    target = root.matrix_world @ Vector((6.74,9.10,1.29))
    camera.matrix_world = Matrix.Translation(pos) @ (target-pos).to_track_quat('-Z','Y').to_matrix().to_4x4()
    camera_data.lens = 55
    scene.camera = camera
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 1280
    scene.render.resolution_percentage = 100
    # A weak soft fill only for the inspection render, never included in source.
    ld = bpy.data.lights.new(PREFIX+'QAFill_Data','AREA')
    light = bpy.data.objects.new(PREFIX+'QAFill',ld)
    scene.collection.objects.link(light)
    light.location = root.matrix_world @ Vector((6.60,6.9,2.70))
    light.rotation_euler = (target-light.location).to_track_quat('-Z','Y').to_euler()
    ld.energy = 55
    ld.shape = 'DISK'
    ld.size = 2.0
    scene.render.filepath = str(qa/'Wardrobe_Filled_Open.png')
    bpy.ops.render.render(write_still=True)
    report['sourceUnchanged'] = hashlib.sha256(base.read_bytes()).hexdigest() == before_hash
    assert report['sourceUnchanged']
    (qa/'WardrobeFill_GeometryQA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print('WARDROBE_FILL_QA',json.dumps(report,ensure_ascii=False))


if __name__ == '__main__':
    standalone_qa()
