"""Replace only the left cardigan with trousers; add folded clothes below hanging bay.

Run once inside MOL_ChildhoodBedroom. Does not render or save the blend file.
The original hangers, other garments, drawer clothes, wardrobe and animation stay intact.
"""
import bpy, bmesh, math, json
from pathlib import Path
from mathutils import Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom')
H = {}
exec(compile((BASE / 'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],
             'room_helpers', 'exec'), H)
s = bpy.context.scene
assert s.name == 'MOL_ChildhoodBedroom', s.name
root = s.objects['MOL_SharedRoom_Root']
H.update(scene=s, root=root)
cab = s.objects['Child_Wardrobe_Root']
garment = s.objects['Child_Wardrobe_Garment_01']
col = bpy.data.collections['19_Childhood_Wardrobe']
assert 'Child_Wardrobe_Trousers' not in s.objects, 'Already refined; do not run twice.'
assert 'Child_Wardrobe_ShelfFolded_Root' not in s.objects
M = bpy.data.materials
cream = M['CHILD_Textile_Cream']
ivory = M['MOL_IvoryTrim']
mustard = M['CHILD_Textile_Mustard']
coral = M['CHILD_Box_coral']
brass = M['MOL_BrushedBrass']

def linear(h):
    v = [int(h[i:i+2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055)**2.4 for x in v)

denim = M.get('CHILD_Trousers_BlueGrey') or H['material']('CHILD_Trousers_BlueGrey', linear('647B8C'), .94)
seam = M.get('CHILD_Trousers_Seam') or H['material']('CHILD_Trousers_Seam', linear('96A4AB'), .94)
dark = M.get('CHILD_Trousers_Shadow') or H['material']('CHILD_Trousers_Shadow', linear('4D6272'), .94)
created = []

def empty(name, location, parent):
    o = bpy.data.objects.new(name, None)
    col.objects.link(o)
    o.parent = parent
    o.location = location
    o['decorative_only'] = True
    return o

def mesh(name, verts, faces, mat, parent):
    o = H['mesh'](name, verts, faces, mat, col)
    o.parent = parent
    o['decorative_only'] = True
    created.append(o)
    return o

def cube(name, location, size, mat, parent, bevel=0):
    o = H['cube'](name, location, size, mat, col, bevel)
    o.parent = parent
    o['decorative_only'] = True
    created.append(o)
    return o

def rod(name, a, b, radius, mat, parent):
    o = H['rod'](name, a, b, radius, mat, col)
    o.parent = parent
    o['decorative_only'] = True
    created.append(o)
    return o

# Remove only the original left cardigan and its own decorative pieces.
remove_names = ['Child_Wardrobe_Clothing_01', 'Child_Wardrobe_CardiganPlacket',
                'Child_Wardrobe_Collar_01_-1', 'Child_Wardrobe_Collar_01_1']
remove_names += ['Child_Wardrobe_CardiganButton_%02d' % i for i in range(5)]
for name in remove_names:
    obj = s.objects.get(name)
    if obj:
        assert obj.parent == garment, (name, 'unexpected parent; aborting targeted removal')
        bpy.data.objects.remove(obj, do_unlink=True)

trousers = empty('Child_Wardrobe_Trousers', (0, 0, 0), garment)
trousers['garment_type'] = 'Child-sized blue-grey trousers with separate legs'
trousers['placement'] = 'Leftmost hanger, viewed from the wardrobe front'
trousers['asset_source'] = 'Original low-poly geometry'
outline = [(-.132, 1.800), (-.145, 1.712), (-.139, 1.510), (-.126, 1.080),
           (-.034, 1.080), (-.025, 1.472), (0, 1.566), (.025, 1.472),
           (.034, 1.080), (.126, 1.080), (.139, 1.510), (.145, 1.712), (.132, 1.800)]
N = len(outline)
verts = [(x, y, z) for y in [-.025, .025] for x, z in outline]
faces = [tuple(range(N)), tuple(range(2*N-1, N-1, -1))]
faces += [(i, i+N, (i+1) % N+N, (i+1) % N) for i in range(N)]
body = mesh('Child_Wardrobe_TrousersBody', verts, faces, denim, trousers)
cube('Child_Wardrobe_TrousersWaistband', (0, -.001, 1.785), (.272, .054, .030), dark, trousers, .003)
for side in [-1, 1]:
    # Clips physically meet the existing lower hanger bar at z=1.810.
    cube('Child_Wardrobe_TrousersClip_%s' % side, (side*.096, -.002, 1.800),
         (.019, .019, .046), brass, trousers, .002)
    cube('Child_Wardrobe_TrousersCuff_%s' % side, (side*.080, -.001, 1.091),
         (.095, .054, .023), dark, trousers, .002)
    rod('Child_Wardrobe_TrousersPocket_%s' % side,
        (side*.115, -.027, 1.745), (side*.076, -.027, 1.678), .0018, seam, trousers)
    rod('Child_Wardrobe_TrousersCrease_%s' % side,
        (side*.078, -.0265, 1.151), (side*.074, -.0265, 1.512), .0010, seam, trousers)
for i, x in enumerate([-.102, -.047, .047, .102]):
    cube('Child_Wardrobe_TrousersBeltLoop_%02d' % i, (x, -.030, 1.784),
         (.007, .004, .035), denim, trousers, .001)
cube('Child_Wardrobe_TrousersFly', (.004, -.027, 1.725), (.002, .002, .071), seam, trousers)
button = H['cylinder']('Child_Wardrobe_TrousersWaistButton', (0, -.032, 1.785), .0035, .002, brass, col, 8)
button.parent = trousers
button.rotation_euler.x = math.pi/2
button['decorative_only'] = True
created.append(button)

# Reuse the existing cloth mesh, including its simple bevel, for a supported stack.
stack = empty('Child_Wardrobe_ShelfFolded_Root', (.12, -.04, .549), cab)
stack['placement'] = 'Open shelf immediately below hanging clothes'
stack['garment_count'] = 3
stack['support_top_local_z'] = .548
source = s.objects['Child_Wardrobe_Folded_01_00']
for level, mat in enumerate([mustard, coral, cream]):
    o = source.copy()
    o.data = source.data.copy()
    col.objects.link(o)
    o.name = 'Child_Wardrobe_ShelfFolded_%02d' % (level+1)
    o.parent = stack
    o.animation_data_clear()
    o.location = ((level-1)*.005, (1-level)*.004, .021+level*.042)
    o.rotation_euler = (0, 0, math.radians((level-1)*1.5))
    o.scale = (1, 1, 1)
    for v in o.data.vertices:
        v.co.x *= .35/.32
        v.co.y *= .28/.282
    o.data.materials.clear()
    o.data.materials.append(mat)
    for f in o.data.polygons:
        f.material_index = 0
    o['decorative_only'] = True
    o['garment_type'] = 'Folded shirt'
    created.append(o)
    # A narrow doubled front hem and tucked side folds distinguish fabric from boxes.
    cube('Child_Wardrobe_ShelfFoldHem_%02d' % level,
         (0, -.141, -.007), (.304, .002, .0025), ivory, o)
    for side in [-1, 1]:
        rod('Child_Wardrobe_ShelfFoldSide_%02d_%s' % (level, side),
            (side*.166, -.106, .0209), (side*.147, .070, .0209), .0012, ivory, o)
    if level == 2:
        # Collar stitched on the top-facing folded shirt, lifted just above its surface.
        for side in [-1, 1]:
            vs = [(side*.011, .075, .022), (side*.040, .091, .022),
                  (side*.052, .056, .022), (side*.025, .039, .022)]
            vs += [(x, y, z+.003) for x, y, z in vs]
            fs = [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4),
                  (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
            mesh('Child_Wardrobe_ShelfFoldCollar_%s' % side, vs, fs, ivory, o)
        cube('Child_Wardrobe_ShelfFoldPlacket', (0, .005, .0218),
             (.007, .064, .0015), ivory, o)

# Verify all added solids have outward-facing normals, including the concave trouser outline.
for obj in created:
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
bpy.context.view_layer.update()
inv = cab.matrix_world.inverted()
def bounds(objects):
    points = [inv @ (o.matrix_world @ v.co) for o in objects if o.type == 'MESH' for v in o.data.vertices]
    return [(min(p[i] for p in points), max(p[i] for p in points)) for i in range(3)]
pb = bounds(trousers.children_recursive)
fb = bounds(stack.children_recursive)
assert pb[0][0] > -.537 and pb[0][1] < .537, pb
assert pb[2][0] > 1.0 and pb[2][1] < 1.84, pb
assert fb[2][0] >= .548 and fb[2][1] < .74, fb
assert fb[0][0] > -.50 and fb[0][1] < .50 and fb[1][0] > -.30 and fb[1][1] < .20, fb
cab['contents'] = 'Leftmost trousers and two hanging shirts; three folded clothes on open shelf; five folded clothes in pull-out drawer'
s['childhood_wardrobe_clothing'] = 'Left trousers, two shirts; three folded shirts below hanging clothes; existing drawer clothes retained'
print(json.dumps({'new_meshes': len(created), 'pants_bounds_local': pb,
                  'folded_shelf_bounds_local': fb, 'shelf_folded_count': 3,
                  'wardrobe_original_hangers_preserved': True}, ensure_ascii=False))
