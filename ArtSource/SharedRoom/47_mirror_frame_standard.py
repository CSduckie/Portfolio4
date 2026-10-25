"""Prepare/synchronize the wall-mounted art mirror with the Level02 frame size.

Both childhood and template are supported despite their different mount pivots.
Only five frame/backing meshes change. The live mirror aperture remains 6.72x3.70.
Default execution is read-only. Call run(apply=True, center_height=...) explicitly
to apply; saving, backups and export remain the caller's responsibility.
The Level02 center is 2.00m above the finished floor: Z=2.015m for the current
15mm floor finish. Pass None to preserve the current height.

Background CLI execution prints a read-only audit and plan and never saves.
"""
import bpy
import json
from mathutils import Matrix, Vector

BASELINE = 'MOL_MirrorFrame47_Baseline'
REPORT = 'MOL_MirrorFrame47_Report'
FRAME_WIDTH = 7.14
FRAME_HEIGHT = 4.00
APERTURE_WIDTH = 6.72
APERTURE_HEIGHT = 3.70
DEFAULT_CENTER_HEIGHT = 2.015
MOUNT = 'Mirror_WallMount'
SURFACE = 'Mirror_Surface'
BACK = 'Mirror_BackPanel'
SIDES = ['Mirror_Oak_Side', 'Mirror_Oak_Side.001']
RAILS = ['Mirror_Oak_Rail', 'Mirror_Oak_Rail.001']
BRASS = ['Mirror_InnerBrass', 'Mirror_InnerBrass.001',
         'Mirror_InnerBrass.002', 'Mirror_InnerBrass.003']
EXPECTED_MESHES = {SURFACE, BACK, *SIDES, *RAILS, *BRASS}


def _bounds(objects):
    points = [obj.matrix_world @ v.co for obj in objects if obj.type == 'MESH'
              for v in obj.data.vertices]
    lo = [min(p[i] for p in points) for i in range(3)]
    hi = [max(p[i] for p in points) for i in range(3)]
    return {'min': lo, 'max': hi, 'size': [hi[i]-lo[i] for i in range(3)],
            'center': [(hi[i]+lo[i])/2 for i in range(3)]}


def _tree(obj):
    return [obj, *obj.children_recursive]


def _write_text(name, data):
    text = bpy.data.texts.get(name) or bpy.data.texts.new(name)
    text.clear()
    text.write(json.dumps(data, ensure_ascii=False, indent=2))


def audit():
    scene = bpy.context.scene
    assert scene.name in {'MOL_ChildhoodBedroom', 'MOL_VillaBedroom'}, scene.name
    assert MOUNT in scene.objects and SURFACE in scene.objects
    mount = scene.objects[MOUNT]
    meshes = [o for o in mount.children_recursive if o.type == 'MESH']
    assert {o.name for o in meshes} == EXPECTED_MESHES, [o.name for o in meshes]
    bpy.context.view_layer.update()
    surface = _bounds([scene.objects[SURFACE]])
    assert surface['size'][0] < .00001, 'Mirror is no longer parallel to the east wall.'
    assert abs(surface['size'][1]-APERTURE_WIDTH) < .0001, surface
    assert abs(surface['size'][2]-APERTURE_HEIGHT) < .0001, surface
    oak = _bounds([scene.objects[n] for n in SIDES+RAILS])
    return {'scene': scene.name, 'sourceFile': bpy.data.filepath,
            'mountWorld': [list(row) for row in mount.matrix_world],
            'mountLocalPosition': list(mount.location),
            'surfaceBounds': surface, 'oakFrameBounds': oak, 'wholeMirrorBounds': _bounds(meshes),
            'objects': {obj.name: {'bounds': _bounds([obj]), 'vertices': len(obj.data.vertices),
                                  'localPosition': list(obj.location), 'localScale': list(obj.scale),
                                  'materials': [m.name if m else None for m in obj.data.materials]}
                        for obj in meshes}}


def preview(center_height=DEFAULT_CENTER_HEIGHT):
    before = audit()
    scene = bpy.context.scene
    surface = before['surfaceBounds']
    center = list(surface['center'])
    if center_height is not None:
        center[2] = float(center_height)
    delta_z = center[2]-surface['center'][2]
    side_width = (FRAME_WIDTH-APERTURE_WIDTH)/2
    rail_height = (FRAME_HEIGHT-APERTURE_HEIGHT)/2
    assert side_width > 0 and rail_height > 0
    targets = {}
    # Each target is expressed in world space, avoiding assumptions about
    # childhood/template object scales or the mounting origin's local Z offset.
    for name in SIDES:
        old = before['objects'][name]['bounds']
        sign = 1 if old['center'][1] > surface['center'][1] else -1
        targets[name] = {'center': [old['center'][0], center[1]+sign*(APERTURE_WIDTH/2+side_width/2), center[2]],
                         'size': [old['size'][0], side_width, APERTURE_HEIGHT]}
    for name in RAILS:
        old = before['objects'][name]['bounds']
        sign = 1 if old['center'][2] > surface['center'][2] else -1
        targets[name] = {'center': [old['center'][0], center[1], center[2]+sign*(APERTURE_HEIGHT/2+rail_height/2)],
                         'size': [old['size'][0], FRAME_WIDTH, rail_height]}
    old_back = before['objects'][BACK]['bounds']
    frame = before['oakFrameBounds']
    # Preserve the original concealed inset: the backing remains behind the
    # wooden silhouette rather than projecting at the corners.
    inset_width = frame['size'][1]-old_back['size'][1]
    inset_height = frame['size'][2]-old_back['size'][2]
    assert inset_width > 0 and inset_height > 0
    targets[BACK] = {'center': [old_back['center'][0], center[1], center[2]],
                     'size': [old_back['size'][0], FRAME_WIDTH-inset_width, FRAME_HEIGHT-inset_height]}
    lower, upper = center[2]-FRAME_HEIGHT/2, center[2]+FRAME_HEIGHT/2
    y_low, y_high = center[1]-FRAME_WIDTH/2, center[1]+FRAME_WIDTH/2
    clearances = {'frameBottomAboveFloor': lower-.015}
    conflicts = []
    notes = []
    # Formal parity uses the finished floor, not the structural floor. With
    # the current 15mm floor finish, center Z=2.015 puts the 4m frame base
    # exactly on its surface and the mirror aperture lower edge at Z=.165.
    if lower < .015-.0001:
        conflicts.append('Frame bottom is below the finished floor; use finished-floor height + 2.00m for its center.')
    if 'Room_Roof_Optional' in scene.objects:
        ceiling = _bounds([scene.objects['Room_Roof_Optional']])['min'][2]
        clearances['frameTopToRoof'] = ceiling-upper
        if ceiling-upper < .01:
            conflicts.append('Target center height requires more room height or a lower mirror.')
    if 'Cornice_East' in scene.objects:
        cornice = _bounds([scene.objects['Cornice_East']])
        body = before['wholeMirrorBounds']
        if body['max'][0] >= cornice['min'][0] and body['min'][0] <= cornice['max'][0]:
            clearances['frameTopToEastCornice'] = cornice['min'][2]-upper
            if cornice['min'][2]-upper < .01:
                conflicts.append('Target frame intersects or approaches the east-wall cornice.')
    if 'Child_LDesk_ReturnTop' in scene.objects:
        desk = _bounds([scene.objects['Child_LDesk_ReturnTop']])
        clearances['frameToDeskAlongWall'] = desk['min'][1]-y_high
    if 'Child_Wardrobe_Root' in scene.objects:
        wardrobe = _bounds(_tree(scene.objects['Child_Wardrobe_Root']))
        clearances['wardrobeToFrameAlongWall'] = y_low-wardrobe['max'][1]
    return {'before': before, 'targetFrameWidthHeight': [FRAME_WIDTH, FRAME_HEIGHT],
            'preservedApertureWidthHeight': [APERTURE_WIDTH, APERTURE_HEIGHT],
            'targetSurfaceCenterBlender': center, 'mountShiftZ': delta_z,
            'sideBorderWidth': side_width, 'topBottomBorderHeight': rail_height,
            'targets': targets, 'clearancesMeters': clearances, 'conflicts': conflicts, 'notes': notes,
            'surfaceGeometryChanged': False, 'brassGeometryChanged': False,
            'wallMountStylePreserved': True, 'freestandingBaseAdded': False,
            'saved': False}


def _set_world_bounds(obj, target):
    world = obj.matrix_world.copy()
    inverse = world.inverted()
    points = [world @ v.co for v in obj.data.vertices]
    old = _bounds([obj])
    assert all(size > 1e-6 for size in old['size']), obj.name
    if obj.data.users > 1:
        obj.data = obj.data.copy()
    for vertex, point in zip(obj.data.vertices, points):
        mapped = Vector([target['center'][i] +
                         ((point[i]-old['min'][i])/old['size'][i]-.5)*target['size'][i]
                         for i in range(3)])
        vertex.co = inverse @ mapped
    obj.data.update()


def run(apply=False, center_height=DEFAULT_CENTER_HEIGHT):
    plan = preview(center_height)
    if not apply:
        return plan
    assert not plan['conflicts'], plan['conflicts']
    scene = bpy.context.scene
    before = plan['before']
    frame = before['oakFrameBounds']
    if (abs(frame['size'][1]-FRAME_WIDTH) < 1e-5 and
            abs(frame['size'][2]-FRAME_HEIGHT) < 1e-5 and abs(plan['mountShiftZ']) < 1e-6):
        return dict(plan, alreadyApplied=True)
    if bpy.data.texts.get(BASELINE) and not bpy.data.texts.get(REPORT):
        raise AssertionError('Partial frame refinement: restore the caller backup before retrying.')
    if not bpy.data.texts.get(BASELINE):
        _write_text(BASELINE, {'audit': before,
                              'vertices': {n: [list(v.co) for v in scene.objects[n].data.vertices]
                                           for n in plan['targets']}})
    untouched = {n: [list(v.co) for v in scene.objects[n].data.vertices] for n in [SURFACE, *BRASS]}
    materials = {n: [m.name if m else None for m in scene.objects[n].data.materials]
                 for n in EXPECTED_MESHES}
    mount = scene.objects[MOUNT]
    if abs(plan['mountShiftZ']) > 1e-7:
        mount.matrix_world = Matrix.Translation((0, 0, plan['mountShiftZ'])) @ mount.matrix_world
    bpy.context.view_layer.update()
    for name, target in plan['targets'].items():
        _set_world_bounds(scene.objects[name], target)
    bpy.context.view_layer.update()
    after = audit()
    assert abs(after['oakFrameBounds']['size'][1]-FRAME_WIDTH) < 1e-5
    assert abs(after['oakFrameBounds']['size'][2]-FRAME_HEIGHT) < 1e-5
    assert max(abs(after['surfaceBounds']['center'][i]-plan['targetSurfaceCenterBlender'][i])
               for i in range(3)) < 1e-5
    for name, vertices in untouched.items():
        assert vertices == [list(v.co) for v in scene.objects[name].data.vertices], name
    for name, slots in materials.items():
        assert slots == [m.name if m else None for m in scene.objects[name].data.materials], name
    # A uniform border no longer describes the standard: sides are 21cm,
    # top/bottom are 15cm, while the reflective aperture stays unchanged.
    if 'mirror_frame_border' in mount:
        del mount['mirror_frame_border']
    mount['mirror_frame_side_border'] = plan['sideBorderWidth']
    mount['mirror_frame_rail_border'] = plan['topBottomBorderHeight']
    mount['mirror_frame_outer_width_height'] = [FRAME_WIDTH, FRAME_HEIGHT]
    mount['reference_surface_center_blender'] = after['surfaceBounds']['center']
    mount['frame_reference'] = 'Level02 body 7.14 x 4.00; aperture 6.72 x 3.70; center 2.00m above finished floor; wall-mounted art, no floor base.'
    result = dict(plan, success=True, after=after)
    _write_text(REPORT, result)
    return result


if __name__ == '__main__':
    print('MIRROR_FRAME47_READ_ONLY '+json.dumps(preview(), ensure_ascii=False))
