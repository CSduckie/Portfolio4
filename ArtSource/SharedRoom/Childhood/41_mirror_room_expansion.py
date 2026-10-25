"""Fit the standard 6.72 x 3.70 m mirror into the childhood bedroom.

Import in Blender, inspect run(), then call run(apply=True, save=True).
Only the childhood main file is modified. Run after 40_study_refinement.py.
The saved baseline and completion report prevent accumulated furniture offsets.
No furniture dimensions, drawer fits, materials or animation curves are changed.
"""
import importlib.util
import json
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
MAIN = BASE / 'MirrorOfLife_ChildhoodRoom.blend'
BACKUP = BASE / 'MirrorOfLife_ChildhoodRoom_PreMirrorExpansion41.blend'
BASELINE = 'MOL_MirrorRoom41_Baseline'
REPORT = 'MOL_MirrorRoom41_Report'
WIDTH, DEPTH, HEIGHT = 9.35, 11.65, 4.50
OLD_WIDTH, OLD_DEPTH, OLD_HEIGHT = 9.35, 8.25, 3.20
MIRROR_WIDTH, MIRROR_HEIGHT = 6.72, 3.70
MIRROR_PIVOT = (4.505, -.45, 2.23)


def helpers():
    spec = importlib.util.spec_from_file_location('room41_helpers35', BASE / '35_room_refinement.py')
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def write_text(name, value):
    text = bpy.data.texts.get(name) or bpy.data.texts.new(name)
    text.clear()
    text.write(json.dumps(value, ensure_ascii=False, indent=2))


def architecture_plan(scene, width=WIDTH, depth=DEPTH, height=HEIGHT):
    """The measured box layout from pass 35, with variable wall/ceiling height."""
    hx, hy = width / 2, depth / 2
    boxes = {}

    def box(name, location, dimensions):
        assert name in scene.objects, name
        assert min(dimensions) > 0, (name, dimensions)
        boxes[name] = {'location': list(location), 'dimensions': list(dimensions)}

    def pair(name, ranges, create):
        for index, (a, b) in enumerate(ranges):
            create(name + ('.001' if index else ''), a, b)

    box('Floor_Substrate', (0, 0, -.14), (width + .52, depth + .44, .28))
    box('Floor_Fascia', (0, 0, -.17), (width + .56, depth + .48, .12))
    box('Wall_North', (-.05, hy + .11, height / 2), (width + .54, .22, height))
    box('Wall_East', (hx + .11, 0, height / 2), (.22, depth, height))
    pair('Wall_South', [(-hx - .32, -.55), (.55, hx + .22)],
         lambda n, a, b: box(n, ((a + b) / 2, -hy - .11, height / 2), (b - a, .22, height)))
    # Door opening remains 1.10 x 2.25 m; only the plaster above it grows.
    box('Wall_South_Lintel', (0, -hy - .11, (height + 2.25) / 2), (1.1, .22, height - 2.25))
    end, start = hy - .45, hy - .45 - 3.60
    center = (start + end) / 2
    pair('Wall_West_Solid', [(-hy, start), (end, hy)],
         lambda n, a, b: box(n, (-hx - .16, (a + b) / 2, height / 2), (.32, b - a, height)))
    box('Wall_West_BelowWindow', (-hx - .16, center, .475), (.32, 3.6, .95))
    # Keep the 3.60 x 1.95 m aperture at z=.95..2.90, translating it north.
    box('Wall_West_AboveWindow', (-hx - .16, center, (2.9 + height) / 2), (.32, 3.6, height - 2.9))
    box('Dado_North', (0, hy - .035, .70), (width, .05, 1.40))
    box('Dado_Cap_North', (0, hy - .08, 1.415), (width, .14, .06))
    box('Skirting_North', (0, hy - .08, .08), (width, .14, .14))
    box('Dado_East', (hx - .035, 0, .70), (.05, depth - .14, 1.40))
    box('Dado_Cap_East', (hx - .07, -.025, 1.415), (.14, depth - .21, .06))
    box('Skirting_East', (hx - .07, -.025, .08), (.14, depth - .21, .14))
    pair('Dado_West_Solid', [(-hy + .07, start - .075), (end + .075, hy - .14)],
         lambda n, a, b: box(n, (-hx + .035, (a + b) / 2, .70), (.05, b - a, 1.40)))
    pair('Dado_Cap_West', [(-hy + .07, start - .075), (end + .075, hy - .14)],
         lambda n, a, b: box(n, (-hx + .07, (a + b) / 2, 1.415), (.14, b - a, .06)))
    box('Dado_UnderWindow', (-hx + .035, center, .455), (.05, 3.75, .91))
    box('Skirting_West', (-hx + .07, -.025, .08), (.14, depth - .21, .14))
    for prefix, y, z, thickness, panel_height in [
            ('Dado_South', -hy + .035, .70, .05, 1.40),
            ('Dado_Cap_South', -hy + .08, 1.415, .14, .06),
            ('Skirting_South', -hy + .08, .08, .14, .14)]:
        pair(prefix, [(-hx, -.68), (.68, hx)],
             lambda n, a, b: box(n, ((a + b) / 2, y, z), (b - a, thickness, panel_height)))
    cornice_z = height - .17
    box('Cornice_North', (0, hy - .06, cornice_z), (width, .12, .10))
    box('Cornice_South', (0, -hy + .06, cornice_z), (width, .12, .10))
    box('Cornice_West', (-hx + .06, -.03, cornice_z), (.12, depth - .18, .10))
    box('Cornice_East', (hx - .06, -.03, cornice_z), (.12, depth - .18, .10))
    box('Room_Roof_Optional', (-.05, 0, height + .08), (width + .54, depth + .44, .16))
    return boxes


def movement_plan(scene, boxes):
    """Move each furnishing subtree once; compound decorative roots stay separate."""
    delta_y = (DEPTH - OLD_DEPTH) / 2
    moves = {}
    north_names = {'Bed_Main', 'Desk_Main', 'Chair_Desk', 'Child_BedsideTable_Root',
                   'Child_BedsideAlarm_Root', 'Child_Cabinet_Root', 'Child_BubbleWand',
                   'Child_Study_Root', 'Child_SchoolBackpack_Root', 'Child_StudyExpansion_Root'}
    south_names = {'Child_Bookshelf_Root', 'Child_GameCabinet_Root', 'Child_PottedGrass_Root',
                   'Child_Wardrobe_Root', 'Child_DoorClock_Root', 'Anchor_PlayerStart',
                   'Child_AwardsDisplay_Root', 'Child_ViolinCase_Root'}
    stationary = {'Floor_OakPlanks', 'Presentation_Ground', 'Mirror_WallMount',
                  'Anchor_MirrorReturn', 'Child_RoomDecor_Root'}
    unknown = []
    for obj in scene.objects['MOL_SharedRoom_Root'].children:
        name = obj.name
        if name in boxes or name in stationary:
            continue
        if name in north_names or name.startswith(('Window_', 'Child_WindowCurtains_',
                'Child_Art_', 'Child_Rug_', 'Child_BedsideSlipper_', 'Child_Box_',
                'Child_Block_', 'Child_Desk', 'Child_FloorBook_', 'Child_Floor_NewBook_')):
            moves[name] = [0, delta_y, 0]
        elif name in south_names or name.startswith(('Door_', 'Child_Award_')):
            moves[name] = [0, -delta_y, 0]
        else:
            unknown.append(name)
    assert not unknown, 'Assign new top-level objects before execution: ' + str(unknown)
    moves['Child_AdditionalClothes_Root'] = [0, -delta_y, 0]
    moves['Child_CeilingTube_Root'] = [0, 0, HEIGHT - OLD_HEIGHT]
    if 'Window_SoftLight' in scene.objects:
        moves['Window_SoftLight'] = [0, delta_y, 0]
    for name in moves:
        assert name in scene.objects, name
        obj = scene.objects[name]
        parent = obj.parent
        while parent:
            assert parent.name not in moves, 'Double movement: ' + name
            parent = parent.parent
    return moves


def capture_mirror(mount, surface):
    """Generic geometry baseline: also usable with a non-normalized template mirror."""
    inv = mount.matrix_world.inverted()
    meshes = {}
    for obj in mount.children_recursive:
        if obj.type != 'MESH':
            continue
        transform = inv @ obj.matrix_world
        meshes[obj.name] = {'toMount': [list(row) for row in transform],
                            'vertices': [list(v.co) for v in obj.data.vertices]}
    assert surface.name in meshes and meshes
    points = [Matrix(meshes[surface.name]['toMount']) @ Vector(p)
              for p in meshes[surface.name]['vertices']]
    aperture = [[min(p[i] for p in points), max(p[i] for p in points)] for i in range(3)]
    return {'mount': mount.name, 'surface': surface.name,
            'mountWorld': [list(row) for row in mount.matrix_world],
            'apertureMountBounds': aperture, 'meshes': meshes}


def stretch_coordinate(value, low, high, target_size):
    """Stretch the aperture, translating outer frame edges to retain border width."""
    centered, half = value - (low + high) / 2, (high - low) / 2
    target_half = target_size / 2
    assert half > 0
    if centered < -half:
        return centered + half - target_half
    if centered > half:
        return centered - half + target_half
    return centered * target_half / half


def world_bounds(objects):
    points = [obj.matrix_world @ v.co for obj in objects if obj.type == 'MESH'
              for v in obj.data.vertices]
    assert points
    low = [min(p[i] for p in points) for i in range(3)]
    high = [max(p[i] for p in points) for i in range(3)]
    return {'minimumBlender': low, 'maximumBlender': high,
            'sizeBlender': [b - a for a, b in zip(low, high)],
            'centerBlender': [(a + b) / 2 for a, b in zip(low, high)]}


def resize_mirror(scene, baseline, width=MIRROR_WIDTH, height=MIRROR_HEIGHT,
                  pivot_world=MIRROR_PIVOT):
    """Apply from a captured baseline; preserves thickness, materials and frame border.

    The aperture is centered in mount-local X/Z. Its local Y depth is retained,
    so pivot_world is the mounting pivot, not the front reflective plane.
    This helper does not save, export or edit the surrounding architecture.
    """
    mount = scene.objects[baseline['mount']]
    original_bounds = baseline['apertureMountBounds']
    for name, state in baseline['meshes'].items():
        obj = scene.objects[name]
        assert obj.type == 'MESH' and len(obj.data.vertices) == len(state['vertices']), name
        if obj.data.users > 1:
            obj.data = obj.data.copy()
        to_mount = Matrix(state['toMount'])
        to_object = to_mount.inverted()
        for vertex, original in zip(obj.data.vertices, state['vertices']):
            p = to_mount @ Vector(original)
            p.x = stretch_coordinate(p.x, *original_bounds[0], width)
            p.z = stretch_coordinate(p.z, *original_bounds[2], height)
            vertex.co = to_object @ p
        obj.data.update()
    placement = Matrix(baseline['mountWorld'])
    placement.translation = Vector(pivot_world)
    mount.matrix_world = placement
    surface = scene.objects[baseline['surface']]
    surface['opening_width'] = width
    surface['opening_height'] = height
    mount['alignment'] = 'Standard mirror aperture; frame thickness retained; vertical and parallel to east wall'
    bpy.context.view_layer.update()
    aperture = world_bounds([surface])
    full = world_bounds([scene.objects[name] for name in baseline['meshes']])
    assert abs(aperture['sizeBlender'][1] - width) < 1e-4
    assert abs(aperture['sizeBlender'][2] - height) < 1e-4
    return {'openingWidthHeight': [width, height], 'mountPivotBlender': list(pivot_world),
            'surfaceBounds': aperture, 'frameBounds': full,
            'borderMetres': .14, 'thicknessPreserved': True}


def run(apply=False, save=False):
    scene = bpy.context.scene
    assert scene.name == 'MOL_ChildhoodBedroom', scene.name
    assert Path(bpy.data.filepath).resolve() == MAIN.resolve(), 'Only edit the childhood main blend.'
    assert scene.frame_current == 1 and abs(scene.frame_subframe) < 1e-7, 'Use closed pose frame 1.'
    completed = bpy.data.texts.get(REPORT)
    if completed:
        report = json.loads(completed.as_string())
        if apply and save:
            report['saved'] = True
            write_text(REPORT, report)
            bpy.ops.wm.save_as_mainfile(filepath=str(MAIN))
        return dict(report, alreadyApplied=True)
    h = helpers()
    boxes = architecture_plan(scene)
    moves = movement_plan(scene, boxes)
    recipe = {'sourceInterior': [OLD_WIDTH, OLD_DEPTH, OLD_HEIGHT],
              'targetInterior': [WIDTH, DEPTH, HEIGHT], 'boxes': boxes, 'moves': moves,
              'mirrorOpeningWidthHeight': [MIRROR_WIDTH, MIRROR_HEIGHT],
              'mirrorPivotBlender': list(MIRROR_PIVOT)}
    if not apply:
        return recipe
    assert bpy.data.texts.get('MOL_StudyRefinement40_Report'), 'Run study refinement 40 before expansion 41.'
    root = scene.objects['MOL_SharedRoom_Root']
    assert max(abs(root.matrix_world[i][j] - (i == j)) for i in range(4) for j in range(4)) < 1e-6
    baseline_text = bpy.data.texts.get(BASELINE)
    if baseline_text:
        baseline = json.loads(baseline_text.as_string())
        assert set(baseline['objects']) == set(boxes) | set(moves)
    else:
        if not BACKUP.exists():
            bpy.ops.wm.save_as_mainfile(filepath=str(BACKUP), copy=True)
        assert Path(bpy.data.filepath).resolve() == MAIN.resolve()
        baseline = {'sourceObjectNames': sorted(o.name for o in scene.objects),
                    'objects': {}, 'recipe': recipe,
                    'mirror': capture_mirror(scene.objects['Mirror_WallMount'], scene.objects['Mirror_Surface'])}
        for name in sorted(set(boxes) | set(moves)):
            obj = scene.objects[name]
            baseline['objects'][name] = h.object_state(obj) if name in boxes else {
                'location': list(obj.location), 'rotation': list(obj.rotation_euler), 'scale': list(obj.scale)}
        write_text(BASELINE, baseline)
    action_names = sorted(a.name for a in bpy.data.actions)
    move_report = {}
    for name, delta in moves.items():
        obj = scene.objects[name]
        before = baseline['objects'][name]
        obj.location = Vector(before['location']) + Vector(delta)
        move_report[name] = {'beforeLocation': before['location'], 'delta': delta,
                             'afterLocation': list(obj.location)}
        assert list(obj.scale) == before['scale'] and list(obj.rotation_euler) == before['rotation']
    for name, target in boxes.items():
        h.set_box(scene.objects[name], target, baseline['objects'][name])
    floor_report = h.rebuild_floor(scene.objects['Floor_OakPlanks'], WIDTH, DEPTH)
    mirror_report = resize_mirror(scene, baseline['mirror'])
    assert abs(mirror_report['surfaceBounds']['minimumBlender'][2] - .38) < 1e-4
    assert abs(mirror_report['surfaceBounds']['maximumBlender'][2] - 4.08) < 1e-4
    assert mirror_report['frameBounds']['maximumBlender'][2] < HEIGHT - .17 - .05
    roof = scene.objects['Room_Roof_Optional']
    roof.hide_set(True)
    roof.hide_render = False
    roof['default_hidden'] = False
    roof['unity_default_visible'] = True
    roof['visibility_help'] = 'Hidden only in Blender viewport; visible in renders and Unity.'
    root['room_footprint'] = '%g x %g Unity-scale units' % (WIDTH, DEPTH)
    root['room_height'] = HEIGHT
    root['layout_version'] = '41: standard 6.72 x 3.70 mirror, expanded room, translated furniture'
    scene['room_enclosure'] = 'Four walls, complete 16cm roof, closed door and 3.60 x 1.95 window glazing.'
    scene['refinement41_applied'] = True
    bpy.context.view_layer.update()
    assert sorted(o.name for o in scene.objects) == baseline['sourceObjectNames']
    assert sorted(a.name for a in bpy.data.actions) == action_names
    report = {'success': True, 'targetInterior': [WIDTH, DEPTH, HEIGHT],
              'sourceInterior': [OLD_WIDTH, OLD_DEPTH, OLD_HEIGHT],
              'movedRoots': move_report, 'architecture': boxes, 'floor': floor_report,
              'mirror': mirror_report, 'roofDefaultVisibleUnity': True,
              'roofHiddenBlenderViewport': roof.hide_get(), 'furnitureDimensionsPreserved': True,
              'animationActionsPreserved': action_names, 'backup': str(BACKUP), 'saved': save}
    write_text(REPORT, report)
    (BASE / 'Mirror_Room_Expansion41_Report.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    if save:
        bpy.ops.wm.save_as_mainfile(filepath=str(MAIN))
    return report


if __name__ == '__main__':
    print(json.dumps(run(), ensure_ascii=False, indent=2))
