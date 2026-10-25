"""Enlarge the child's bed modestly, retaining its height and headboard edge.

Run run() in the existing childhood scene after the room-41 enlargement.
No save, export, animation change, Unity operation, or template edit is made.
preview() performs the same placement/collision checks without mutating Blender.
"""
import bpy
import json
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

BASELINE = 'MOL_BedRefinement45_Baseline'
REPORT = 'MOL_BedRefinement45_Report'
WIDTH = 2.30
LENGTH = 2.70
LEFT_GROWTH = .050
RIGHT_GROWTH = .150


def _bounds(points):
    lo = [min(p[i] for p in points) for i in range(3)]
    hi = [max(p[i] for p in points) for i in range(3)]
    return {'min': lo, 'max': hi, 'size': [hi[i]-lo[i] for i in range(3)]}


def _vertices(obj):
    return [obj.matrix_world @ v.co for v in obj.data.vertices]


def _tree_bounds(root):
    return _bounds([point for obj in [root, *root.children_recursive]
                    if obj.type == 'MESH' for point in _vertices(obj)])


def _write_text(name, data):
    text = bpy.data.texts.get(name) or bpy.data.texts.new(name)
    text.clear()
    text.write(json.dumps(data, ensure_ascii=False, indent=2))


def _move_for(obj, moves):
    current = obj
    while current is not None:
        if current.name in moves:
            return Vector(moves[current.name])
        current = current.parent
    return Vector((0, 0, 0))


def _overlap(a, b):
    return all(a['max'][i] >= b['min'][i] and a['min'][i] <= b['max'][i]
               for i in range(3))


def _predict(scene):
    assert scene.name == 'MOL_ChildhoodBedroom', scene.name
    assert scene.objects['Wall_North'].location.y > 5.90, 'Run the larger-room pass first.'
    bed = scene.objects['Bed_Main']
    assert bed.type == 'MESH' and not bed.children
    original = _vertices(bed)
    before = _bounds(original)
    assert abs(before['size'][0]-2.10) < .001, before
    assert abs(before['size'][1]-2.45) < .001, before
    assert abs(before['max'][1]-5.4994125366) < .002, before
    lo, hi = Vector(before['min']), Vector(before['max'])
    target = [Vector((lo.x-LEFT_GROWTH+(p.x-lo.x)*WIDTH/(hi.x-lo.x),
                      hi.y+(p.y-hi.y)*LENGTH/(hi.y-lo.y), p.z)) for p in original]
    after = _bounds(target)
    moves = {
        'Child_BedsideTable_Root': [RIGHT_GROWTH, 0, 0],
        'Child_BedsideAlarm_Root': [RIGHT_GROWTH, 0, 0],
        'Child_BedsideSlipper_L': [RIGHT_GROWTH, -.25, 0],
        'Child_BedsideSlipper_R': [RIGHT_GROWTH, -.25, 0],
    }
    # Preserve the established clear strip between the bed's foot and small rug.
    # The central round rug is a separate hierarchy and is intentionally unchanged.
    for obj in scene.objects['MOL_SharedRoom_Root'].children:
        if obj.name.startswith('Child_Rug_'):
            moves[obj.name] = [0, -.25, 0]
    assert len([name for name in moves if name.startswith('Child_Rug_')]) == 6
    assert all(name in scene.objects for name in moves)

    # Test actual mesh surfaces in the predicted arrangement, without touching
    # the live source's frame, pose, selection, or transforms.
    faces = [tuple(p.vertices) for p in bed.data.polygons]
    bed_tree = BVHTree.FromPolygons(target, faces)
    intersections = []
    candidates = []
    for obj in scene.objects:
        if obj.type != 'MESH' or obj == bed or obj.hide_render or obj.name.startswith('Presentation_'):
            continue
        delta = _move_for(obj, moves)
        points = [p+delta for p in _vertices(obj)]
        if not points or not _overlap(after, _bounds(points)):
            continue
        candidates.append(obj.name)
        tree = BVHTree.FromPolygons(points, [tuple(p.vertices) for p in obj.data.polygons])
        if bed_tree.overlap(tree):
            intersections.append(obj.name)
    assert not intersections, intersections

    curtains = _tree_bounds(scene.objects['Child_WindowCurtains_Root'])
    night = _tree_bounds(scene.objects['Child_BedsideTable_Root'])
    toy = _tree_bounds(scene.objects['Child_Cabinet_Root'])
    rug = _tree_bounds(scene.objects['Child_Rug_Base'])
    gaps = {'bedToCurtainX': after['min'][0]-curtains['max'][0],
            'bedToBedsideX': night['min'][0]+RIGHT_GROWTH-after['max'][0],
            'bedsideToToyCabinetX': toy['min'][0]-(night['max'][0]+RIGHT_GROWTH),
            'headboardToNorthWall': 5.825-after['max'][1],
            'bedFootToSmallRugY': after['min'][1]-(rug['max'][1]-.25)}
    assert gaps['bedToCurtainX'] > .03, gaps
    assert gaps['bedToBedsideX'] > .085, gaps
    assert gaps['bedsideToToyCabinetX'] > .30, gaps
    assert gaps['bedFootToSmallRugY'] > .18, gaps
    assert abs(after['min'][2]-before['min'][2]) < 1e-6
    assert abs(after['max'][2]-before['max'][2]) < 1e-6
    material_names = [material.name if material else None for material in bed.data.materials]
    textured = [material.name for material in bed.data.materials if material and material.node_tree
                and any(node.type.startswith('TEX_') for node in material.node_tree.nodes)]
    assert not textured, 'Inspect texture density before resizing a newly textured bed: '+str(textured)
    report = {'success': True, 'before': before, 'after': after,
              'targetWidth': WIDTH, 'targetLength': LENGTH, 'heightUnchanged': True,
              'headboardEdgeYUnchanged': True, 'growthLeft': LEFT_GROWTH,
              'growthRight': RIGHT_GROWTH, 'movedRoots': moves, 'clearancesMeters': gaps,
              'bedMeshIntersections': intersections, 'meshCollisionCandidates': candidates,
              'materialsUnchanged': material_names, 'bedTexturedMaterials': textured,
              'UVsUnchanged': True, 'templateUnchanged': True,
              'animationKeysAndDrawerTravelUnchanged': True,
              'centralRoundRugUnchanged': True,
              'unityIntegration': 'Re-export static bed/alarm/slippers/small rug; translate the independent BedsideTable wrapper +0.15m in Unity X. Drawer animation assets need no change.'}
    return report, target


def preview():
    bpy.context.view_layer.update()
    return _predict(bpy.context.scene)[0]


def run():
    scene = bpy.context.scene
    assert scene.name == 'MOL_ChildhoodBedroom'
    if bpy.data.texts.get(REPORT):
        result = json.loads(bpy.data.texts[REPORT].as_string())
        current = _tree_bounds(scene.objects['Bed_Main'])
        assert abs(current['size'][0]-WIDTH) < .001 and abs(current['size'][1]-LENGTH) < .001
        return result
    assert not bpy.data.texts.get(BASELINE), 'Partial bed refinement: restore its backup before retrying.'
    bpy.context.view_layer.update()
    report, target = _predict(scene)
    bed = scene.objects['Bed_Main']
    baseline = {'bedVertices': [list(v.co) for v in bed.data.vertices],
                'bedMatrixWorld': [list(row) for row in bed.matrix_world],
                'rootMatricesWorld': {name: [list(row) for row in scene.objects[name].matrix_world]
                                      for name in report['movedRoots']},
                'beforeBounds': report['before'], 'frame': scene.frame_current}
    _write_text(BASELINE, baseline)
    vertex_count = len(bed.data.vertices)
    polygon_materials = [p.material_index for p in bed.data.polygons]
    uv_before = [[tuple(item.uv) for item in layer.data] for layer in bed.data.uv_layers]
    if bed.data.users > 1:
        bed.data = bed.data.copy()
    inverse = bed.matrix_world.inverted()
    for vertex, point in zip(bed.data.vertices, target):
        vertex.co = inverse @ point
    bed.data.update()
    for name, delta in report['movedRoots'].items():
        obj = scene.objects[name]
        obj.matrix_world = Matrix.Translation(Vector(delta)) @ obj.matrix_world
    bpy.context.view_layer.update()
    actual = _tree_bounds(bed)
    assert max(abs(actual['size'][i]-report['after']['size'][i]) for i in range(3)) < .00001
    assert len(bed.data.vertices) == vertex_count
    assert polygon_materials == [p.material_index for p in bed.data.polygons]
    assert uv_before == [[tuple(item.uv) for item in layer.data] for layer in bed.data.uv_layers]
    assert scene.frame_current == baseline['frame']
    bed['authored_dimensions_m'] = [WIDTH, LENGTH, actual['size'][2]]
    bed['size_revision'] = '2.30m wide x 2.70m long; original height and headboard edge retained; bedside props moved to preserve clearance.'
    bed['enlarged_refinement45'] = True
    report['after'] = actual
    _write_text(REPORT, report)
    return report
