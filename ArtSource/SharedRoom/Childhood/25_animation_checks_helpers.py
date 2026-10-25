"""Read-only geometry/action helpers for the room interaction pass.

Import/exec this file to define helpers. Nothing is automatically changed or saved.
Timeline sampling changes the current frame temporarily and restores it in finally.
BVH intersections describe crossing surfaces, not general solid containment; use
bounds_in_space separately when verifying objects enclosed by a box.
"""
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def mesh_objects(parent):
    """Return an object's mesh descendants, including itself if appropriate."""
    return [o for o in [parent] + list(parent.children_recursive) if o.type == 'MESH']


def geometry(obj, depsgraph=None):
    """Copy evaluated world geometry, including bevels, without retaining temp meshes."""
    if obj.type != 'MESH':
        raise TypeError('geometry expects a mesh: ' + obj.name)
    depsgraph = depsgraph or bpy.context.evaluated_depsgraph_get()
    evaluated = obj.evaluated_get(depsgraph)
    mesh = evaluated.to_mesh()
    try:
        vertices = [evaluated.matrix_world @ v.co for v in mesh.vertices]
        faces = [tuple(p.vertices) for p in mesh.polygons]
        if not vertices or not faces:
            return None
        bounds = [(min(v[i] for v in vertices), max(v[i] for v in vertices)) for i in range(3)]
        return {'name': obj.name, 'vertices': vertices, 'faces': faces, 'bounds': bounds,
                'bvh': BVHTree.FromPolygons(vertices, faces)}
    finally:
        evaluated.to_mesh_clear()


def bounds_overlap(a, b, epsilon=1e-5):
    """Exclude exact support contacts and separated bounding boxes."""
    return all(min(a[i][1], b[i][1]) - max(a[i][0], b[i][0]) > epsilon for i in range(3))


def bounds_in_space(objects, space=None, depsgraph=None):
    """Bounds of mesh objects in world space, or relative to the supplied object."""
    depsgraph = depsgraph or bpy.context.evaluated_depsgraph_get()
    inverse = space.matrix_world.inverted() if space is not None else None
    points = []
    for obj in objects:
        data = geometry(obj, depsgraph)
        if data:
            points.extend(inverse @ v if inverse is not None else v for v in data['vertices'])
    if not points:
        raise ValueError('No mesh vertices supplied')
    return [(min(p[i] for p in points), max(p[i] for p in points)) for i in range(3)]


def bounds_contained(inner, outer, epsilon=1e-5, axes=(0, 1, 2)):
    return all(inner[i][0] >= outer[i][0] - epsilon and inner[i][1] <= outer[i][1] + epsilon
               for i in axes)


def current_intersections(moving, targets, ignored_pairs=(), epsilon=1e-5):
    """Report mesh pairs crossing at the current evaluated pose.

    Pass component joins/intentional contacts as ignored_pairs of exact object names.
    This deliberately never blanket-excludes objects just because they share a root.
    """
    moving, targets = list(moving), list(targets)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    names = {o.name: o for o in moving + targets}
    data = {name: geometry(obj, depsgraph) for name, obj in names.items()}
    ignored = {frozenset(pair) for pair in ignored_pairs}
    visited, result = set(), []
    for a in moving:
        for b in targets:
            pair = frozenset((a.name, b.name))
            if len(pair) < 2 or pair in ignored or pair in visited:
                continue
            visited.add(pair)
            ga, gb = data[a.name], data[b.name]
            if ga and gb and bounds_overlap(ga['bounds'], gb['bounds'], epsilon):
                hits = ga['bvh'].overlap(gb['bvh'])
                if hits:
                    result.append({'objects': sorted(pair), 'crossing_face_pairs': len(hits)})
    return result


def sample_timeline(scene, frames, moving, targets, ignored_pairs=(), epsilon=1e-5):
    """Check the active timeline, restoring the original frame/subframe afterward."""
    old_frame, old_subframe = scene.frame_current, scene.frame_subframe
    result = []
    try:
        for frame in frames:
            whole = int(frame)
            scene.frame_set(whole, subframe=float(frame)-whole)
            bpy.context.view_layer.update()
            hits = current_intersections(moving, targets, ignored_pairs, epsilon)
            if hits:
                result.append({'frame': frame, 'intersections': hits})
    finally:
        scene.frame_set(old_frame, subframe=old_subframe)
        bpy.context.view_layer.update()
    return result


def action_fcurves(obj, action=None, slot=None):
    """Resolve the correct Blender 5.x Action slot; never choose the first of many.

    A single-slot action can be inspected while inactive. For an inactive multi-slot
    action, the caller must supply its exact ActionSlot. This prevents accidentally
    validating the left door's channels against the right door's expected endpoint.
    """
    anim = obj.animation_data
    action = action or (anim.action if anim else None)
    if action is None:
        return None, None, []
    if slot is None and anim and action == anim.action:
        slot = anim.action_slot
    if slot is None:
        slots = list(action.slots)
        if len(slots) != 1:
            raise ValueError('Provide an explicit slot for multi-slot action: ' + action.name)
        slot = slots[0]
    curves = []
    for layer in action.layers:
        for strip in layer.strips:
            for channelbag in strip.channelbags:
                if channelbag.slot == slot:
                    curves.extend(channelbag.fcurves)
    return action, slot, curves


def action_endpoints(obj, action=None, slot=None, frames=None):
    """Return authored channel values and keys at the chosen clip endpoints."""
    action, slot, curves = action_fcurves(obj, action, slot)
    if action is None:
        return {'object': obj.name, 'action': None, 'channels': []}
    frames = list(frames) if frames is not None else list(action.frame_range)
    channels = []
    for curve in curves:
        # Validate the channel's RNA path against its intended owner.
        obj.path_resolve(curve.data_path)
        channels.append({'path': curve.data_path, 'index': curve.array_index,
                         'key_frames': [float(p.co.x) for p in curve.keyframe_points],
                         'values': [float(curve.evaluate(frame)) for frame in frames]})
    return {'object': obj.name, 'action': action.name, 'slot': slot.identifier,
            'frames': frames, 'channels': channels}


def endpoint_mismatches(obj, frame, expected, action=None, slot=None, epsilon=1e-5):
    """Compare a clip's authored values with {(RNA_path, array_index): expected}.

    This does not activate the action and does not modify the object. It verifies
    curves rather than constraints/NLA, which should be tested via sample_timeline.
    """
    action, slot, curves = action_fcurves(obj, action, slot)
    indexed = {(curve.data_path, curve.array_index): curve for curve in curves}
    issues = []
    for (path, index), value in expected.items():
        curve = indexed.get((path, index))
        actual = float(curve.evaluate(frame)) if curve is not None else None
        if actual is None or abs(actual-value) > epsilon:
            issues.append({'object': obj.name, 'action': action.name if action else None,
                           'frame': frame, 'path': path, 'index': index,
                           'expected': value, 'actual': actual})
    return issues
