"""Synchronize the reusable template with the enlarged childhood room.

Run only in a separate background Blender process opening the template file.
Preserves its simple bed/desk contents and creates an exact source-file backup.
"""
import bpy
import hashlib
import json
import shutil
from pathlib import Path
from mathutils import Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom')
MAIN = BASE / 'Templates/MirrorOfLife_RoomTemplate.blend'
BACKUP = BASE / 'Templates/MirrorOfLife_RoomTemplate_PreRefinement41.blend'
OUT = Path('E:/Portfolio4/Documentation/Verification/ChildhoodRefinement_20261022')
REPORT_TEXT = 'MOL_TemplateRefinement43_Report'
WIDTH, DEPTH, HEIGHT = 9.35, 11.65, 4.50
MIRROR_WIDTH, MIRROR_HEIGHT = 6.72, 3.70
MIRROR_CENTER = Vector((4.4295, -.45, 2.23))


def bounds(objects):
    pts = [o.matrix_world @ v.co for o in objects if o.type == 'MESH' for v in o.data.vertices]
    lo = [min(p[i] for p in pts) for i in range(3)]
    hi = [max(p[i] for p in pts) for i in range(3)]
    return {'min': lo, 'max': hi, 'size': [hi[i]-lo[i] for i in range(3)],
            'center': [(hi[i]+lo[i])/2 for i in range(3)]}


def mesh_box(name, center, size, material, parent, collection):
    x, y, z = [v/2 for v in size]
    verts = [(a*x, b*y, c*z) for c in (-1, 1) for b in (-1, 1) for a in (-1, 1)]
    faces = [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4),
             (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]
    data = bpy.data.meshes.new(name+'_Mesh')
    data.from_pydata(verts, [], faces)
    data.materials.append(material)
    data.update()
    obj = bpy.data.objects.new(name, data)
    collection.objects.link(obj)
    obj.parent = parent
    obj.location = center
    return obj


def set_world_bounds(obj, center, dimensions):
    """Resize existing cuboid/plane vertices, preserving transforms and materials."""
    if obj.data.users > 1:
        obj.data = obj.data.copy()
    world = obj.matrix_world.copy()
    inverse = world.inverted()
    points = [world @ v.co for v in obj.data.vertices]
    lo = [min(p[i] for p in points) for i in range(3)]
    hi = [max(p[i] for p in points) for i in range(3)]
    for vertex, point in zip(obj.data.vertices, points):
        result = Vector([center[i] + (((point[i]-lo[i])/(hi[i]-lo[i])-.5)*dimensions[i]
                         if hi[i]-lo[i] > 1e-5 else 0) for i in range(3)])
        vertex.co = inverse @ result
    obj.data.update()


def run():
    assert Path(bpy.data.filepath).resolve() == MAIN.resolve(), bpy.data.filepath
    scene = bpy.context.scene
    assert scene.name == 'MOL_VillaBedroom', scene.name
    if bpy.data.texts.get(REPORT_TEXT):
        return json.loads(bpy.data.texts[REPORT_TEXT].as_string())
    assert len(scene.objects) == 108, len(scene.objects)
    before_hash = hashlib.sha256(MAIN.read_bytes()).hexdigest()
    expected_original = '85da5328ab1326527ac31f2fafaa152d70d6a53ad0eb3411bb8b98184e2f679b'
    assert before_hash == expected_original, 'Template changed since read-only audit.'
    if not BACKUP.exists():
        shutil.copy2(MAIN, BACKUP)
    backup_hash = hashlib.sha256(BACKUP.read_bytes()).hexdigest()
    assert backup_hash == before_hash, 'Backup differs from source; do not overwrite.'
    bpy.context.view_layer.update()
    root = scene.objects['MOL_SharedRoom_Root']
    roof = mesh_box('Room_Roof_Optional', (-.05, 0, HEIGHT+.08),
                    (WIDTH+.54, DEPTH+.44, .16), scene.objects['Wall_North'].data.materials[0],
                    root, root.users_collection[0])
    helpers = {'__name__': 'template_refinement_helpers'}
    path = BASE/'Childhood/35_room_refinement.py'
    exec(compile(path.read_text(encoding='utf-8'), str(path), 'exec'), helpers)
    helpers['HEIGHT'] = HEIGHT
    recipe = helpers['plan'](scene, WIDTH, DEPTH)
    # Helper 35's footprint plan preserves door/window apertures. Extend only
    # the wall above them and move the cornice to the new ceiling height.
    for name, box in recipe['boxes'].items():
        if name in {'Wall_North', 'Wall_East', 'Wall_South', 'Wall_South.001',
                    'Wall_West_Solid', 'Wall_West_Solid.001'}:
            box['location'][2] = HEIGHT/2
            box['dimensions'][2] = HEIGHT
        elif name == 'Wall_South_Lintel':
            box['location'][2] = (2.25+HEIGHT)/2
            box['dimensions'][2] = HEIGHT-2.25
        elif name == 'Wall_West_AboveWindow':
            box['location'][2] = (2.9+HEIGHT)/2
            box['dimensions'][2] = HEIGHT-2.9
        elif name.startswith('Cornice_'):
            box['location'][2] = HEIGHT-.17
        elif name == 'Room_Roof_Optional':
            box['location'][2] = HEIGHT+.08
    baseline = {name: helpers['object_state'](scene.objects[name])
                for name in set(recipe['boxes']) | set(recipe['moves'])}
    for name, delta in recipe['moves'].items():
        scene.objects[name].location = Vector(baseline[name]['location'])+Vector(delta)
    for name, box in recipe['boxes'].items():
        helpers['set_box'](scene.objects[name], box, baseline[name])
    floor_report = helpers['rebuild_floor'](scene.objects['Floor_OakPlanks'], WIDTH, DEPTH)

    # Correct the mounting origin, accounting for this template's different
    # local surface center (Z=1.125). The real plane matches childhood exactly.
    mount = scene.objects['Mirror_WallMount']
    mount.location = (4.505, -.45, 1.105)
    bpy.context.view_layer.update()
    surface = scene.objects['Mirror_Surface']
    set_world_bounds(surface, MIRROR_CENTER, (0, MIRROR_WIDTH, MIRROR_HEIGHT))
    surface['opening_width'] = MIRROR_WIDTH
    surface['opening_height'] = MIRROR_HEIGHT
    set_world_bounds(scene.objects['Mirror_BackPanel'], (4.5225, -.45, 2.23), (.17, 6.835, 3.825))
    for suffix, sign in [('', 1), ('.001', -1)]:
        set_world_bounds(scene.objects['Mirror_Oak_Side'+suffix],
                         (4.475, -.45+sign*3.43, 2.23), (.21, .14, 3.70))
        set_world_bounds(scene.objects['Mirror_InnerBrass'+suffix],
                         (4.410, -.45+sign*3.37, 2.23), (.0225, .0125, 3.71))
    for suffix, brass_suffix, sign in [('', '.002', -1), ('.001', '.003', 1)]:
        set_world_bounds(scene.objects['Mirror_Oak_Rail'+suffix],
                         (4.475, -.45, 2.23+sign*1.92), (.21, 7.00, .14))
        set_world_bounds(scene.objects['Mirror_InnerBrass'+brass_suffix],
                         (4.410, -.45, 2.23+sign*1.86), (.0225, 6.735, .0125))
    mount['opening_width'] = MIRROR_WIDTH
    mount['opening_height'] = MIRROR_HEIGHT
    mount['mirror_frame_border'] = .14
    mount['reference_surface_center_blender'] = list(MIRROR_CENTER)
    scene.objects['Anchor_MirrorReturn'].location.y = -.45
    roof.hide_set(True)
    roof.hide_render = False
    roof['default_hidden'] = False
    roof['unity_default_visible'] = True
    roof['visibility_help'] = 'Hidden in Blender viewport for interior editing; visible in renders and Unity.'
    root['room_footprint'] = '9.35 x 11.65 Unity-scale units'
    root['room_height'] = HEIGHT
    root['layout_version'] = 'Template refinement 43: shared large mirror and expanded architectural shell'
    scene['room_enclosure'] = 'Four walls, complete 16cm roof, closed door and glazing.'
    scene['presentation_note'] = 'Roof hidden only in viewport; toggle it for an interior overview render.'
    scene['template_role'] = 'Shared base room with 6.72 x 3.70 meter mirror, before age-specific customizations'
    bpy.context.view_layer.update()

    mirror_bounds = bounds([surface])
    assert max(abs(mirror_bounds['center'][i]-MIRROR_CENTER[i]) for i in range(3)) < .00001
    assert abs(mirror_bounds['size'][1]-MIRROR_WIDTH) < .00001
    assert abs(mirror_bounds['size'][2]-MIRROR_HEIGHT) < .00001
    frame_bounds = bounds([mount, *mount.children_recursive])
    assert frame_bounds['min'][2] > .23 and frame_bounds['max'][2] < HEIGHT-.1
    assert frame_bounds['min'][1] > -DEPTH/2+.1 and frame_bounds['max'][1] < DEPTH/2-.1
    assert abs(bounds([roof])['min'][2]-HEIGHT) < .00001
    assert len(scene.objects) == 109
    report = {'success': True, 'sourceFile': str(MAIN), 'backup': str(BACKUP),
              'backupSHA256': backup_hash, 'interiorDimensions': [WIDTH, DEPTH, HEIGHT],
              'mirrorBounds': mirror_bounds, 'mirrorFrameBounds': frame_bounds,
              'mirrorFrameBorder': .14, 'mirrorMountLocation': list(mount.location),
              'roofBounds': bounds([roof]), 'roofViewportHidden': roof.hide_get(),
              'roofRenderVisible': not roof.hide_render, 'roofUnityDefaultVisible': True,
              'floor': floor_report, 'objectCount': len(scene.objects),
              'movedRoots': recipe['moves'],
              'furniture': {n: bounds([scene.objects[n], *scene.objects[n].children_recursive])
                            for n in ['Bed_Main', 'Desk_Main', 'Chair_Desk']}}
    text = bpy.data.texts.new(REPORT_TEXT)
    text.write(json.dumps(report, ensure_ascii=False, indent=2))
    OUT.mkdir(parents=True, exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(MAIN))
    assert hashlib.sha256(BACKUP.read_bytes()).hexdigest() == before_hash
    report['savedSHA256'] = hashlib.sha256(MAIN.read_bytes()).hexdigest()
    (OUT/'Template_After.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    return report


if __name__ == '__main__':
    print('TEMPLATE_REFINED '+json.dumps(run(), ensure_ascii=False))
