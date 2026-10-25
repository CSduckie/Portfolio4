"""A pair of low-poly open-toe house slippers beside the bed.

Only adds the requested props; does not save, render, or call a Blender operator.
Each slipper is three closed meshes: bevelled sole, footbed and hollow broad strap.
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
assert 'Child_BedsideSlipper_L' not in s.objects, 'Slippers already exist; do not duplicate.'
assert 'Child_BedsideSlipper_R' not in s.objects
col = H['collection']('26_Childhood_Slippers')
M = bpy.data.materials
sole_mat = M['CHILD_Textile_Cream']
footbed_mat = M['MOL_Linen']
strap_mat = M['CHILD_Backpack_Teal']
roots, parts = [], []

# Toe points towards +Y. Subtle asymmetry is mirrored for the other foot.
outline = [(-.020, -.125), (.020, -.125), (.039, -.112), (.046, -.078),
           (.049, -.035), (.0575, .018), (.055, .068), (.044, .108),
           (.020, .125), (-.014, .124), (-.038, .111), (-.051, .079),
           (-.057, .033), (-.048, -.020), (-.040, -.078), (-.034, -.108)]

def mesh(name, vertices, faces, material, parent):
    o = H['mesh'](name, vertices, faces, material, col)
    o.parent = parent
    o['decorative_only'] = True
    o['asset_source'] = 'Original low-poly geometry'
    parts.append(o)
    return o

def ring_solid(name, outline, rings, material, parent, mirror=1):
    # Rings are pairs of profile scale and height; the resulting shape is watertight.
    count = len(outline)
    vertices = [(mirror*x*scale, y*scale, z) for scale, z in rings for x, y in outline]
    faces = [tuple(range(count-1, -1, -1))]
    for level in range(len(rings)-1):
        for i in range(count):
            faces.append((level*count+i, level*count+(i+1) % count,
                          (level+1)*count+(i+1) % count, (level+1)*count+i))
    faces.append(tuple(range((len(rings)-1)*count, len(rings)*count)))
    return mesh(name, vertices, faces, material, parent)

for side, location, angle, mirror in [
    ('L', (-1.43, 1.27, .015), -7, 1),
    ('R', (-1.16, 1.32, .015), 7, -1),
]:
    slipper = bpy.data.objects.new('Child_BedsideSlipper_' + side, None)
    col.objects.link(slipper)
    slipper.parent = root
    slipper.location = location
    slipper.rotation_euler.z = math.radians(angle)
    slipper['asset_source'] = 'Original low-poly house slipper geometry'
    slipper['decorative_only'] = True
    slipper['placement'] = 'Beside the right side of the bed, towards the foot'
    slipper['design'] = 'Open heel and open toe; cream soft sole and hollow teal broad strap'
    slipper['approximate_dimensions_m'] = [.115, .25, .068]
    roots.append(slipper)

    ring_solid('Child_Slipper_%s_Sole' % side, outline,
               [(.95, 0), (1, .0035), (1, .0125), (.92, .016)], sole_mat, slipper, mirror)
    # Slightly inset footbed remains visible at both heel and toe.
    ring_solid('Child_Slipper_%s_Footbed' % side, outline,
               [(.85, .016), (.88, .018), (.84, .021)], footbed_mat, slipper, mirror)

    # Curved annular cross-section extruded along Y. There is actual free space under
    # the strap, rather than a solid block filling the foot opening.
    segments = 10
    profile = []
    for i in range(segments+1):
        a = math.pi*i/segments
        profile.append((.055*math.cos(a), .0155+.052*math.sin(a)))
    for i in range(segments, -1, -1):
        a = math.pi*i/segments
        profile.append((.049*math.cos(a), .0155+.046*math.sin(a)))
    count = len(profile)
    vertices = [(mirror*x, y, z) for y in [-.009, .062] for x, z in profile]
    faces = [tuple(range(count-1, -1, -1)), tuple(range(count, 2*count))]
    for i in range(count):
        faces.append((i, (i+1) % count, (i+1) % count+count, i+count))
    strap = mesh('Child_Slipper_%s_BroadStrap' % side, vertices, faces, strap_mat, slipper)
    strap.data.materials.append(sole_mat)
    # Thin cream edging across the two arch openings, without adding extra objects.
    strap.data.polygons[0].material_index = 1
    strap.data.polygons[1].material_index = 1
    strap['opening'] = 'Hollow arch, inner peak local z .0615; exposed heel and toe'

# Recalculate after mirroring, so every solid has outward normals for game export.
volumes = {}
for o in parts:
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    volume = bm.calc_volume(signed=True)
    assert volume > 1e-8, (o.name, 'non-positive volume', volume)
    assert all(e.is_manifold for e in bm.edges), (o.name, 'open mesh edge')
    volumes[o.name] = volume
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()

bpy.context.view_layer.update()
report = []
for slipper in roots:
    ps = [o.matrix_world @ v.co for o in slipper.children for v in o.data.vertices]
    bounds = [[min(p[i] for p in ps), max(p[i] for p in ps)] for i in range(3)]
    assert abs(bounds[2][0]-.015) < 1e-5, (slipper.name, bounds)
    assert bounds[2][1] < .09, (slipper.name, bounds)
    assert bounds[0][0] > -1.77, (slipper.name, 'intersects bed-side X range')
    assert len(slipper.children) == 3
    report.append({'name': slipper.name, 'bounds_world': bounds, 'closed_mesh_parts': 3})
s['childhood_bedside_slippers'] = 'Two open-toe teal house slippers with cream soles beside bed; original geometry'
print(json.dumps({'slippers': report, 'positive_solid_volumes': volumes}, ensure_ascii=False))
