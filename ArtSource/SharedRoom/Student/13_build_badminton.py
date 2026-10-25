"""Add the south-wall badminton set; run() never saves or exports the scene.

Placement uses Blender metres.  The inspected Room_Layout.json has the bookshelf
at X[-4.74875,-4.28059], Y[-5.90875,-4.24555]; the adjacent south-wall strip
X[-4.25,-2.70], Y[-6.15,-5.40] contains only floor, wall and skirting.
The two rackets are separate single meshes, with physical strings (no textures).
Existing materials and the Builder from script 10 are reused without running 10.
"""
import math
import runpy
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
PREFIX = 'StudentV9_Badminton_'
MAT = {
    'blue': 'StudentV2_Teal', 'red': 'StudentV2_RedMark',
    'ink': 'StudentV2_Ink', 'rubber': 'StudentV2_Rubber',
    'cream': 'StudentV2_Cream', 'white': 'StudentV2_Paper',
    'metal': 'StudentV2_SteelHighlight', 'ochre': 'StudentV2_Ochre',
}


def bounds(obj):
    pts = [obj.matrix_world @ v.co for v in obj.data.vertices]
    return {'min': [min(p[i] for p in pts) for i in range(3)],
            'max': [max(p[i] for p in pts) for i in range(3)]}


def annulus(b, outer, inner, z0, z1, mat, n=24):
    """Closed annular solid with a real, uncapped central opening."""
    v = [(r * math.cos(i * math.tau / n), r * math.sin(i * math.tau / n), z)
         for z, r in [(z0, outer), (z1, outer), (z0, inner), (z1, inner)] for i in range(n)]
    f = []
    for i in range(n):
        j = (i + 1) % n
        f += [(i, j, n+j, n+i), (2*n+j, 2*n+i, 3*n+i, 3*n+j),
              (n+i, n+j, 3*n+j, 3*n+i), (j, i, 2*n+i, 2*n+j)]
    b.add(v, f, mat)


def racket(Builder, color, grip_color):
    b = Builder()
    # Full size is 0.675 m high, with an oval 0.227 m wide.
    # XZ is the string plane; room-facing normal is local +Y.
    rx, rz, cz, radius, n, sides = .108, .137, .532, .0055, 40, 6
    verts = []
    for i in range(n):
        a = i * math.tau / n
        p = Vector((rx * math.cos(a), 0, cz + rz * math.sin(a)))
        outward = Vector((math.cos(a)/rx, 0, math.sin(a)/rz)).normalized()
        for j in range(sides):
            angle = j * math.tau / sides
            verts.append(tuple(p + radius * (outward * math.cos(angle)
                                             + Vector((0, 1, 0)) * math.sin(angle))))
    faces = [(i*sides+j, i*sides+(j+1)%sides,
              ((i+1)%n)*sides+(j+1)%sides, ((i+1)%n)*sides+j)
             for i in range(n) for j in range(sides)]
    b.add(verts, faces, color)
    b.mats.append(MAT['cream'])
    for i in (3, 4, 15, 16, 28, 29, 30, 31):
        for j in range(sides):
            b.mi[i*sides+j] = b.mats.index(MAT['cream'])
    # Narrow graphite shaft meets the throat, rather than a tennis-racket fork.
    b.tube([(0, 0, .140), (0, 0, .401)], .0043, MAT['metal'], 8)
    b.tube([(0, 0, .371), (0, 0, .406)], .0060, color, 8)
    b.tube([(0, 0, .012), (0, 0, .143)], .0135, grip_color, 8)
    b.disc((0, 0, .0055), .0160, .011, MAT['rubber'], 8)
    b.disc((0, 0, .146), .0140, .007, color, 8)
    # Fine diagonal overgrip seam, intentionally a little thicker for low-poly readability.
    wrap = [( .0139*math.cos(i*math.tau/16), .0139*math.sin(i*math.tau/16),
              .018 + i/160*.115) for i in range(161)]
    b.tube(wrap, .00075, MAT['cream'] if grip_color == MAT['ink'] else MAT['ink'], 4)
    # The 15 x 19 string grid has open holes; ends overlap the frame by <2 mm.
    irx, irz = .1038, .1328
    for k in range(-7, 8):
        x = k * .013
        dz = irz * math.sqrt(max(0, 1 - (x/irx)**2))
        b.tube([(x, .0004, cz-dz), (x, .0004, cz+dz)], .00065, MAT['white'], 4)
    for k in range(-9, 10):
        dz = k * .013
        x = irx * math.sqrt(max(0, 1 - (dz/irz)**2))
        b.tube([(-x, -.0004, cz+dz), (x, -.0004, cz+dz)], .00065, MAT['white'], 4)
    return b


def shuttle(Builder):
    b = Builder()
    b.disc((0, 0, .010), .012, .020, MAT['cream'], 12)
    b.disc((0, 0, .023), .013, .008, MAT['ochre'], 12)
    # Sixteen tapered solid feathers: a rib plus a very thin closed feather vane.
    # They form a genuine open conical skirt, not a solid white cone.
    for i in range(16):
        a = i * math.tau / 16
        radial = Vector((math.cos(a), math.sin(a), 0))
        tangent = Vector((-math.sin(a), math.cos(a), 0))
        low = radial * .011 + Vector((0, 0, .025))
        high = radial * .030 + Vector((0, 0, .073))
        b.tube([tuple(low), tuple(high)], .00065, MAT['cream'], 4)
        centers = [radial*r + Vector((0, 0, z))
                   for r, z in [(.015, .034), (.026, .062), (.030, .073)]]
        widths = [.0014, .0049, .0040]
        outline = [centers[j] - tangent*widths[j] for j in range(3)]
        outline += [centers[j] + tangent*widths[j] for j in reversed(range(3))]
        v = [tuple(p + radial*side*.00035) for side in (-1, 1) for p in outline]
        f = [tuple(reversed(range(6))), tuple(range(6, 12))]
        f += [(j, (j+1)%6, (j+1)%6+6, j+6) for j in range(6)]
        b.add(v, f, MAT['white'])
    # Two binding rings remain visible between the feather stems.
    for radius, z in [(.018, .043), (.024, .058)]:
        points = [(radius*math.cos(i*math.tau/16), radius*math.sin(i*math.tau/16), z)
                  for i in range(17)]
        b.tube(points, .00065, MAT['cream'], 4)
    return b


def shuttle_tube(Builder):
    b = Builder()
    annulus(b, .039, .0345, .011, .389, MAT['blue'])
    b.disc((0, 0, .006), .040, .012, MAT['ink'], 24)
    annulus(b, .040, .0345, .382, .394, MAT['cream'])
    for z in (.035, .332, .355):
        annulus(b, .0394, .0389, z, z+.006, MAT['ochre'])
    # Front label is a molded shuttlecock pictogram and fine stripes, not blank paper.
    # It sits on the +Y-facing side of the tube and remains part of this one mesh.
    b.box((0, .0395, .210), (.028, .0016, .142), MAT['cream'])
    b.box((0, .0407, .189), (.008, .0014, .013), MAT['ink'])
    for k in range(-2, 3):
        b.tube([(k*.0012, .0415, .196), (k*.0044, .0415, .229)],
               .0008, MAT['blue'], 4)
    for z, width in [(.253, .019), (.261, .019), (.269, .012), (.162, .020), (.155, .012)]:
        b.box((0, .041, z), (width, .001, .0018), MAT['ink'])
    return b


def run():
    assert bpy.context.scene.name == 'MOL_StudentBedroom', 'Open the student source first.'
    assert not any(o.name.startswith(PREFIX) for o in bpy.data.objects), 'Badminton set already exists.'
    assert all(name in bpy.data.materials for name in MAT.values()), 'Required existing material missing.'
    Builder = runpy.run_path(str(BASE/'10_drawer_contents_monitor.py'),
                             run_name='student_badminton_builder_dependency')['Builder']
    bpy.context.view_layer.update()
    prior = {o.name: o.matrix_world.copy() for o in bpy.context.scene.objects}
    materials_before = set(bpy.data.materials.keys())
    actions_before = set(bpy.data.actions.keys())
    floor_top = bounds(bpy.data.objects['Floor_OakPlanks'])['max'][2]
    wall_front = bounds(bpy.data.objects['Dado_South'])['max'][1]
    skirt = bounds(bpy.data.objects['Skirting_South'])
    shelf = bounds(bpy.data.objects['Child_Bookshelf_Case'])
    collection = bpy.data.collections.new('Student_Badminton_20261023')
    bpy.context.scene.collection.children.link(collection)
    root = bpy.data.objects.new(PREFIX+'Root', None)
    collection.objects.link(root)
    root['unity_collider'] = 'none'
    root['decorative_only'] = True
    root['student_badminton'] = True
    added = []

    def make(builder, suffix, position=(0, 0, 0)):
        obj = builder.make(PREFIX+suffix, root, position)
        # Builder 10 tags its usual drawer props: these are unrelated floor decorations.
        if 'student_drawer_content' in obj:
            del obj['student_drawer_content']
        obj['student_badminton'] = True
        added.append(obj)
        return obj

    for suffix, color, grip, x, lean, fan in [
            ('Racket_Teal', MAT['blue'], MAT['ink'], -3.82, 14, -8),
            ('Racket_Clay', MAT['red'], MAT['cream'], -3.43, 18, 7)]:
        obj = make(racket(Builder, color, grip), suffix)
        rotation = (Matrix.Rotation(math.radians(lean), 4, 'X') @
                    Matrix.Rotation(math.radians(fan), 4, 'Y'))
        points = [rotation @ v.co for v in obj.data.vertices]
        pos = Vector((x, wall_front+.005-min(p.y for p in points),
                      floor_top+.001-min(p.z for p in points)))
        obj.matrix_world = Matrix.Translation(pos) @ rotation
        obj['length_m'] = .6745
        obj['design'] = 'Single mesh: oval frame, woven strings, shaft, wrapped grip; leaning south.'

    tube_xy = (-3.11, -5.84)
    make(shuttle_tube(Builder), 'Tube', (*tube_xy, floor_top+.001))
    # A nested upper shuttle protrudes 30 mm above the open storage rim.
    make(shuttle(Builder), 'Shuttle_Visible', (*tube_xy, floor_top+.351))
    cap = Builder()
    cap.disc((0, 0, .0045), .0405, .009, MAT['cream'], 24)
    cap.disc((0, 0, .0095), .035, .001, MAT['blue'], 24)
    make(cap, 'Tube_Cap', (-3.00, -5.74, floor_top+.001))
    bpy.context.view_layer.update()

    records = []
    for obj in added:
        box = bounds(obj)
        assert box['min'][2] >= floor_top+.0009, (obj.name, 'below floor')
        assert box['min'][0] > shelf['max'][0]+.20, (obj.name, 'too close to bookshelf')
        assert box['min'][1] >= wall_front+.0049, (obj.name, 'wall penetration')
        low = [obj.matrix_world@v.co for v in obj.data.vertices
               if (obj.matrix_world@v.co).z < skirt['max'][2]+.002]
        assert not low or min(p.y for p in low) > skirt['max'][1]+.003, (obj.name, 'skirting penetration')
        records.append({'name': obj.name, 'boundsBlender': box,
                        'triangles': sum(len(p.vertices)-2 for p in obj.data.polygons),
                        'materials': [m.name for m in obj.data.materials], 'collider': 'none'})
    assert set(bpy.data.materials.keys()) == materials_before
    assert set(bpy.data.actions.keys()) == actions_before
    assert all(max(abs(bpy.data.objects[name].matrix_world[r][c]-matrix[r][c])
                   for r in range(4) for c in range(4)) < 1e-7 for name, matrix in prior.items())
    report = {'success': True, 'saved': False, 'exported': False,
              'root': root.name, 'collection': collection.name, 'newMeshCount': len(added),
              'floorTop': floor_top, 'wallFront': wall_front, 'objects': records,
              'allPriorTransformsPreserved': True, 'allMaterialsAndActionsPreserved': True}
    print(report)
    return report


if __name__ == '__main__':
    run()
