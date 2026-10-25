"""Move the study left, loosen book arrangements, and add a small zip pencil case.

Execute run() inside the existing childhood Blender scene. Does not save/export.
All additions stay below Child_StudyExpansion_Root so exporter 39 includes them.
Stored baseline/report make successful reruns idempotent. A partial run fails
explicitly so a caller can restore its source backup rather than double-shift.
"""
import json
import math
import bpy
from mathutils import Matrix, Vector

BASELINE = 'MOL_StudyRefinement40_Baseline'
REPORT = 'MOL_StudyRefinement40_Report'
TOP = .895
SHIFT_X = -.220
ROOTS = ['Desk_Main', 'Child_Study_Root', 'Child_DeskBookStack_Root',
         'Child_Desk_ExtraBook_04'] + ['Child_Desk_NewBook_%02d' % i for i in range(1, 7)] + [
             'Child_SchoolBackpack_Root', 'Child_StudyExpansion_Root']


def _text(name, data):
    text = bpy.data.texts.get(name) or bpy.data.texts.new(name)
    text.clear()
    text.write(json.dumps(data, ensure_ascii=False, indent=2))


def _bounds(objects):
    points = [o.matrix_world @ v.co for o in objects if o.type == 'MESH'
              for v in o.data.vertices]
    return {'min': [min(p[i] for p in points) for i in range(3)],
            'max': [max(p[i] for p in points) for i in range(3)]}


def _tree(root):
    return [root, *root.children_recursive]


def _nudge(obj, x=0, y=0, yaw=0):
    matrix = obj.matrix_world.copy()
    center = matrix.translation.copy()
    obj.matrix_world = (Matrix.Translation(Vector((x, y, 0))) @
                        Matrix.Translation(center) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @
                        Matrix.Translation(-center) @ matrix)


def run():
    scene = bpy.context.scene
    assert scene.name == 'MOL_ChildhoodBedroom', scene.name
    if bpy.data.texts.get(REPORT):
        assert scene.objects.get('Child_PencilCase_Root'), 'Report exists but pencil case is missing.'
        return json.loads(bpy.data.texts[REPORT].as_string())
    assert not bpy.data.texts.get(BASELINE), 'Partial refinement: restore the pre-refinement backup first.'
    assert all(name in scene.objects for name in ROOTS), ROOTS
    assert not scene.objects.get('Child_PencilCase_Root')
    expansion = scene.objects['Child_StudyExpansion_Root']
    assert abs(expansion.matrix_world.translation.x) < .001, 'Expected unshifted study expansion.'
    assert abs(_bounds(_tree(scene.objects['Desk_Main']))['max'][2]-TOP) < .001
    bpy.context.view_layer.update()
    before = {name: {'matrixWorld': [list(row) for row in scene.objects[name].matrix_world],
                     'bounds': _bounds(_tree(scene.objects[name]))} for name in ROOTS}
    book_names = ['Child_ExamBook_%02d' % i for i in range(1, 37)] + [
        'Child_Desk_NewBook_%02d' % i for i in range(1, 7)] + ['Child_Desk_OpenBook']
    _text(BASELINE, {'roots': before, 'bookMatrices': {
        n: [list(r) for r in scene.objects[n].matrix_world] for n in book_names}})
    for name in ROOTS:
        obj = scene.objects[name]
        obj.matrix_world = Matrix.Translation((SHIFT_X, 0, 0)) @ obj.matrix_world
    bpy.context.view_layer.update()

    # Keep upright books vertical and separated in X; irregular depth alone
    # breaks the perfect row without making neighboring books intersect.
    depths = [0, -.026, -.008, -.038, -.015, -.032]
    for i in range(1, 19):
        book = scene.objects['Child_ExamBook_%02d' % i]
        book.location.y += depths[(i-1) % len(depths)]

    # Eighteen workbooks become unequal piles (8 / 4 / 6), with visibly
    # fanned corners. Z is rebuilt from each actual mesh thickness.
    angles = [-7, 13, -17, 9, 19, -12, 5, -20]
    offsets_x = [-.018, .028, -.032, .014, -.010, .031, -.024, .017]
    offsets_y = [0, .019, -.014, .025, -.021, .007, -.017, .015]
    pile_specs = [(2.88, 8), (2.33, 4), (1.92, 6)]
    index = 19
    support = []
    for pile, (center_y, count) in enumerate(pile_specs):
        z = TOP + .001
        for level in range(count):
            obj = scene.objects['Child_ExamBook_%02d' % index]
            own_min_z = min(v.co.z for v in obj.data.vertices)
            own_max_z = max(v.co.z for v in obj.data.vertices)
            thickness = own_max_z-own_min_z
            k = (level+pile*2) % len(angles)
            obj.location = (4.11+offsets_x[k], center_y+offsets_y[k], z-own_min_z)
            obj.rotation_euler.z = math.radians(angles[k])
            obj['support_z'] = z
            support.append({'name': obj.name, 'supportZ': z, 'pile': pile+1,
                            'yawDegrees': angles[k], 'thickness': thickness})
            z += thickness+.0025
            index += 1
    assert index == 37

    # Loosen the two older stacks on the main desktop as well.
    for i, (dx, dy, yaw) in enumerate([
            (-.016, -.018, -9), (.021, -.026, 14), (-.024, -.036, -17),
            (.018, -.013, 11), (-.021, .014, -14), (.026, -.018, 19)], 1):
        _nudge(scene.objects['Child_Desk_NewBook_%02d' % i], dx, dy, yaw)
    _nudge(scene.objects['Child_Desk_OpenBook'], y=-.014, yaw=5)
    bpy.context.view_layer.update()

    # A low-poly fabric pouch, with a flat bottom and softly tapered upper
    # section. Mesh geometry avoids operator state and unstable modifier enums.
    col = expansion.users_collection[0]
    root = bpy.data.objects.new('Child_PencilCase_Root', None)
    col.objects.link(root)
    root.parent = expansion
    root.location = (3.020, 3.292, TOP+.001)
    root.rotation_euler.z = math.radians(-12)
    root['kind'] = 'Small fabric pencil case with zip track and pull'
    root['decorative_only'] = True
    mats = bpy.data.materials
    cloth = mats['CHILD_Box_teal']
    lining = mats['MOL_Linen']
    ink = mats['CHILD_Box_ink']
    metal = mats['CHILD_Textile_Mustard']
    made = [root.name]

    def mesh(name, vertices, faces, material):
        data = bpy.data.meshes.new(name+'_Mesh')
        data.from_pydata(vertices, [], faces)
        data.materials.append(material)
        data.update()
        obj = bpy.data.objects.new(name, data)
        col.objects.link(obj)
        obj.parent = root
        obj['decorative_only'] = True
        made.append(name)
        return obj

    def cube(name, position, size, material):
        x, y, z = (s/2 for s in size)
        vertices = [(a*x, b*y, c*z) for c in (-1, 1) for b in (-1, 1) for a in (-1, 1)]
        faces = [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4),
                 (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]
        obj = mesh(name, vertices, faces, material)
        obj.location = position
        return obj

    def ring(width, depth, radius, z):
        return [(-width+radius, -depth, z), (width-radius, -depth, z),
                (width, -depth+radius, z), (width, depth-radius, z),
                (width-radius, depth, z), (-width+radius, depth, z),
                (-width, depth-radius, z), (-width, -depth+radius, z)]

    vertices = (ring(.101, .033, .009, 0) + ring(.110, .0425, .012, .012) +
                ring(.106, .036, .010, .041) + ring(.096, .007, .004, .060))
    faces = [tuple(reversed(range(8))), tuple(range(24, 32))]
    for layer in range(3):
        for i in range(8):
            j = (i+1) % 8
            faces.append((layer*8+i, layer*8+j, (layer+1)*8+j, (layer+1)*8+i))
    mesh('Child_PencilCase_FabricBody', vertices, faces, cloth)
    cube('Child_PencilCase_ZipperTape', (0, 0, .0605), (.188, .012, .0017), lining)
    cube('Child_PencilCase_ZipperCenter', (0, 0, .0615), (.181, .0015, .001), ink)
    # Teeth are one combined mesh, to avoid separate renderer overhead.
    teeth_vertices, teeth_faces = [], []
    base_faces = [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4),
                  (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]
    for i in range(23):
        for side in (-1, 1):
            off = len(teeth_vertices)
            x = -.086+i*.0076
            teeth_vertices.extend([(x+a*.0012, side*.0023+b*.0012, .0618+c*.0006)
                                   for c in (-1, 1) for b in (-1, 1) for a in (-1, 1)])
            teeth_faces.extend([tuple(off+n for n in face) for face in base_faces])
    mesh('Child_PencilCase_ZipperTeeth', teeth_vertices, teeth_faces, metal)
    cube('Child_PencilCase_ZipperSlider', (.070, 0, .064), (.011, .010, .004), metal)
    cube('Child_PencilCase_PullBridge', (.075, -.008, .065), (.005, .014, .003), metal)
    for suffix, pos, size in [
            ('L', (.0665, -.019, .064), (.003, .018, .0028)),
            ('R', (.0805, -.019, .064), (.003, .018, .0028)),
            ('End', (.0735, -.027, .064), (.017, .003, .0028))]:
        cube('Child_PencilCase_Pull_'+suffix, pos, size, metal)
    # Sewn name label on the flat front panel, plus two restrained stitch bars.
    cube('Child_PencilCase_NamePatch', (-.018, -.0396, .026), (.060, .0012, .016), lining)
    cube('Child_PencilCase_LabelMark1', (-.025, -.0404, .027), (.027, .0005, .0016), ink)
    cube('Child_PencilCase_LabelMark2', (-.029, -.0404, .023), (.019, .0005, .0012), ink)
    bpy.context.view_layer.update()

    errors = []
    for rec in support:
        obj = scene.objects[rec['name']]
        actual = _bounds([obj])['min'][2]
        if abs(actual-rec['supportZ']) > .0001:
            errors.append([obj.name, actual, rec['supportZ']])
        bounds = _bounds(_tree(obj))
        if not (bounds['min'][0] > 3.80+SHIFT_X-.003 and
                bounds['max'][0] < 4.3975+SHIFT_X+.003 and
                bounds['min'][1] > 1.696-.003 and bounds['max'][1] < 3.15):
            errors.append([obj.name, 'outside return surface', bounds])
    pencil_bounds = _bounds(_tree(root))
    assert abs(pencil_bounds['min'][2]-(TOP+.001)) < .0001
    # Pouch lies in the clear desktop strip between open book and homework.
    open_bounds = _bounds(_tree(scene.objects['Child_Desk_OpenBook']))
    homework_bounds = _bounds(_tree(scene.objects['Child_Homework_LooseSheets']))
    assert pencil_bounds['min'][0] > open_bounds['max'][0]+.002, (pencil_bounds, open_bounds)
    assert pencil_bounds['max'][0] < homework_bounds['min'][0]-.002, (pencil_bounds, homework_bounds)
    assert not errors, errors
    report = {'success': True, 'rootShiftX': SHIFT_X, 'shiftedRoots': ROOTS,
              'chairAndFloorBooksUnchanged': True, 'newObjects': made,
              'pencilCaseBounds': pencil_bounds, 'flatPileCounts': [8, 4, 6],
              'uprightBooksStaggered': 18, 'oldStackBooksFanned': 6,
              'supportChecks': support, 'supportErrors': errors,
              'after': {n: _bounds(_tree(scene.objects[n])) for n in ROOTS},
              'exportNote': 'Exporter 39 already includes pencil case below Child_StudyExpansion_Root.'}
    _text(REPORT, report)
    return report
