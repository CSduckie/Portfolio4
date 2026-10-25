"""Reuse the supply cabinet's complete left drawer as an independent animated part."""
import bpy
import json
from pathlib import Path
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Student')

def run():
    scene = bpy.context.scene
    scene.frame_set(1)
    bpy.context.view_layer.update()
    drawer = scene.objects['Child_GameCabinet_Drawer_00']
    assert not drawer.get('student_independent_drawer')
    cabinet = scene.objects['Child_GameCabinet_Root']
    mesh_worlds = {o: o.matrix_world.copy() for o in drawer.children}
    assert len(mesh_worlds) == 6
    closed = drawer.matrix_world.translation.copy()
    # Bake the existing parent's rotation/scale into the children's local poses, without
    # changing geometry. The new animation root has world-aligned metre units.
    drawer.animation_data_clear()
    drawer.parent = scene.objects['MOL_SharedRoom_Root']
    drawer.matrix_parent_inverse = Matrix.Identity(4)
    drawer.matrix_world = Matrix.Translation(closed)
    bpy.context.view_layer.update()
    for obj, matrix in mesh_worlds.items():
        obj.matrix_parent_inverse = Matrix.Identity(4)
        obj.matrix_world = matrix
    bpy.context.view_layer.update()
    drawer['student_independent_drawer'] = True
    drawer['drawer_id'] = 'Drawer_GameCabinet_Left'
    drawer['drawer_travel_m'] = .32
    drawer['drawer_duration_frames'] = 15
    drawer['drawer_take_prefix'] = 'StudentSupply_Drawer_Left'
    old_layout = json.loads((BASE / 'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
    old_names = {drawer.name, 'StudentV2_LighterTray', *[o.name for o in mesh_worlds]}
    drawer['drawer_removed_static_export_paths'] = json.dumps(
        [r['exportPath'] for r in old_layout['objects'] if r['sourceName'] in old_names])
    drawer['unity_component_fbx'] = 'Models/Drawer_GameCabinet_Left.fbx'
    drawer['animation_open_frame'] = 16
    drawer['animation_closed_frames'] = [1]
    if 'preview_action' in drawer:
        del drawer['preview_action']
    base = scene.objects['Child_GameCabinet_DrawerBase_00']
    floor = max((base.matrix_world @ vertex.co).z for vertex in base.data.vertices)
    tray = scene.objects['StudentV2_LighterTray']
    tray.parent = drawer
    tray.matrix_parent_inverse = Matrix.Identity(4)
    tray.matrix_world = Matrix.Translation((-4.44, closed.y, floor + .001 + .0065))
    lighter = scene.objects['Visual_lighter']
    lighter_pose = lighter.matrix_world.copy()
    lighter_pose.translation = (-4.41, closed.y, floor + .001 + .013 + .002)
    anchor = bpy.data.objects.new('StudentV9_PickupAnchor_Lighter', None)
    drawer.users_collection[0].objects.link(anchor)
    anchor.parent = drawer
    anchor.matrix_parent_inverse = Matrix.Identity(4)
    anchor.matrix_world = lighter_pose
    anchor['student_pickup_anchor'] = True
    anchor['unity_anchor_name'] = 'PickupAnchor_Lighter'
    anchor['unity_collider'] = 'none'
    lighter.parent = anchor
    lighter.matrix_parent_inverse = Matrix.Identity(4)
    lighter.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()

    helpers = {'__name__': 'drawer_curve_helpers'}
    exec(compile((BASE / '09_computer_drawers.py').read_text(encoding='utf-8'), 'drawer_curve_helpers', 'exec'), helpers)
    actions, slots = {}, {}
    animation = drawer.animation_data_create()
    for kind in ('Open', 'Close'):
        animation.action = None
        for frame in range(1, 17):
            t = (frame - 1) / 15
            smooth = t * t * (3 - 2 * t)
            drawer.location = closed
            drawer.location.x = closed.x + .32 * (smooth if kind == 'Open' else 1 - smooth)
            drawer.keyframe_insert(data_path='location', index=0, frame=frame)
        action = animation.action
        action.name = 'StudentSupply_Drawer_Left_' + kind
        action.use_fake_user = True
        for curve in helpers['curves'](action):
            curve.extrapolation = 'CONSTANT'
            for key in curve.keyframe_points:
                key.interpolation = 'LINEAR'
        actions[kind] = action.name
        slots[kind] = animation.action_slot
    animation.action = bpy.data.actions[actions['Open']]
    animation.action_slot = slots['Open']
    drawer['drawer_actions'] = json.dumps(actions)
    drawer['open_action'] = actions['Open']
    drawer['close_action'] = actions['Close']
    channel = {'path': 'location', 'axis': 0, 'closed': closed.x,
               'opened': closed.x + .32, 'open_start': 1, 'open_end': 16}
    drawer['animation_channels'] = json.dumps([channel])
    entries = json.loads(cabinet['interaction_components_json'])
    for entry in entries:
        if entry['object'] == drawer.name:
            entry['channels'] = [channel]
            entry['actions'] = {kind: {'name': name, 'slot': 'OB' + drawer.name,
                                      'frames': [1, 16]} for kind, name in actions.items()}
    cabinet['interaction_components_json'] = json.dumps(entries)
    scene.frame_set(1)
    bpy.context.view_layer.update()
    assert all(max(abs(obj.matrix_world[r][c] - matrix[r][c]) for r in range(4) for c in range(4)) < 1e-6
               for obj, matrix in mesh_worlds.items())
    # Check the tray and lighter against the inner bottom/walls, not just the outer cabinet.
    bounds = helpers['bounds']
    inside = bounds([tray, *lighter.children_recursive])
    assert inside['min'][0] > -4.6290 and inside['max'][0] < -4.2331
    assert inside['min'][1] > -3.9694 and inside['max'][1] < -3.3930
    assert inside['min'][2] > floor and inside['max'][2] < .6223
    result = {'drawerId': drawer['drawer_id'], 'sourceRoot': drawer.name,
              'closedPositionBlender': list(closed), 'travelWorldUnity': [0.32, 0, 0],
              'durationSeconds': .625, 'actions': actions,
              'anchorSource': anchor.name, 'anchorExportPath': 'AssetRoot/Motion/PickupAnchor_Lighter',
              'anchorWorldMatrixBlender': [list(r) for r in anchor.matrix_world],
              'anchorLocalMatrixBlender': [list(r) for r in anchor.matrix_local],
              'trayWorldPositionBlender': list(tray.matrix_world.translation),
              'lighterWorldPositionBlender': list(lighter.matrix_world.translation),
              'lighterWorldBoundsBlender': bounds(lighter.children_recursive),
              'contentsFitInsideDrawer': True, 'originalDrawerMeshesUnchanged': True,
              'pickupExcludedFromDrawerFBX': True}
    return result

if __name__ == '__main__':
    print(json.dumps(run()))
