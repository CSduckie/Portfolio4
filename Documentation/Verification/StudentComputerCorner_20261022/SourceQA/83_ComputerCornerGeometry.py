"""Saved-source QA. Run only after the owner confirms the final source is saved.

Opens the Before backup and the final source in an independent Blender process.
Changes evaluation visibility in memory only; never saves/exports either blend.
No Unity calls, asset writes, or assumptions that AABB overlap is a mesh collision.
"""
import bpy
import hashlib
import json
import math
import time
from pathlib import Path
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

BASE = Path('E:/Portfolio4')
OUT = BASE / 'Documentation/Verification/StudentComputerCorner_20261022/SourceQA'
BEFORE = OUT.parent / 'Before/MirrorOfLife_StudentRoom.blend'
SOURCE = BASE / 'ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend'
EXPECTED_IDS = {'game_console', 'lighter', 'baseball_bat', 'suitcase',
                'student_weight_1', 'student_weight_2', 'student_weight_3'}
NEW_ROOT = 'StudentV3_ComputerDesk_Root'
MOVED_GAMING = 'StudentV2_Gaming'
MAT = 'StudentV2_Gaming_DeskMat'
REMOVED_ROOTS = ['StudentV2_BlueSneaker_Left', 'StudentV2_BlueSneaker_Right',
                 'StudentV2_BrickTrainer_Left', 'StudentV2_BrickTrainer_Right',
                 'StudentV2_DecorativeGameSystem', 'StudentV2_DecorativeGamepad',
                 'StudentV2_Gaming_Cable']
MOVE = (Matrix.Translation((-4.40, -.85, .895)) @ Matrix.Rotation(math.pi / 2, 4, 'Z')
        @ Matrix.Translation((-2.40, -5.425874, -.895)))
MONITOR_CLEARANCE_OBJECTS = {
    'StudentV2_Monitor_Body', 'StudentV2_Monitor_Brand', 'StudentV2_Monitor_Display',
    'StudentV2_Monitor_Stand', 'StudentV2_Monitor_StandBase',
    'StudentV2_Screen_Continue', 'StudentV2_Screen_MountainBack', 'StudentV2_Screen_Paused',
    'StudentV2_Screen_PixelCloud_0', 'StudentV2_Screen_PixelCloud_1', 'StudentV2_Screen_PixelCloud_2',
    'StudentV2_Screen_Platform', 'StudentV2_Screen_Player', 'StudentV2_Screen_Save'}
MONITOR_CLEARANCE_MOVE = Matrix.Translation((.01, 0, 0))
GEOM_TOL = .00002
CROSSING_TOL = .0002  # 0.2 mm numerical/line-decoration tolerance, not 2 mm furniture gaps.


def file_sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def digest(value):
    return hashlib.sha256(json.dumps(value, separators=(',', ':')).encode()).hexdigest()


def branch(root):
    return [root, *root.children_recursive]


def branch_names(name):
    root = bpy.context.scene.objects.get(name)
    return {o.name for o in branch(root)} if root else set()


def expose(layer):
    layer.exclude = False
    layer.hide_viewport = False
    for child in layer.children:
        expose(child)


def snapshot(path):
    bpy.ops.wm.open_mainfile(filepath=str(path), load_ui=False, use_scripts=False)
    scene = bpy.context.scene
    scene.frame_set(1)
    if 'Complete_Room' in scene.view_layers:
        bpy.context.window.view_layer = scene.view_layers['Complete_Room']
    expose(bpy.context.view_layer.layer_collection)
    for obj in scene.objects:
        obj.hide_viewport = False
        obj.hide_set(False)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    result = {}
    for obj in scene.objects:
        row = {'name': obj.name, 'type': obj.type,
               'parent': obj.parent.name if obj.parent else None,
               'matrix': [[float(c) for c in r] for r in obj.matrix_world],
               'excluded': bool(obj.get('student_export_exclude')) or obj.name.startswith('Presentation_')}
        if obj.type == 'MESH':
            mesh = obj.data
            raw = {'vertices': [[round(float(c), 8) for c in v.co] for v in mesh.vertices],
                   'polygons': [[list(p.vertices), p.material_index, p.use_smooth] for p in mesh.polygons],
                   'uv': [[[round(float(c), 8) for c in d.uv] for d in u.data] for u in mesh.uv_layers],
                   'materials': [s.material.name if s.material else None for s in obj.material_slots]}
            row['localMeshSHA256'] = digest(raw)
            ev = obj.evaluated_get(dg)
            em = ev.to_mesh()
            verts = [ev.matrix_world @ v.co for v in em.vertices]
            polys = [list(p.vertices) for p in em.polygons]
            if verts:
                row['verts'] = verts
                row['edges'] = [(verts[e.vertices[0]], verts[e.vertices[1]]) for e in em.edges]
                row['min'] = [min(v[i] for v in verts) for i in range(3)]
                row['max'] = [max(v[i] for v in verts) for i in range(3)]
                row['evaluatedTopologySHA256'] = digest(polys)
                row['bvh'] = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=.000001)
            ev.to_mesh_clear()
        result[obj.name] = row
    groups = {name: branch_names(name) for name in REMOVED_ROOTS + [MOVED_GAMING, 'Visual_game_console', NEW_ROOT]}
    pickups = {str(o.get('student_pickup_id')): o.name for o in scene.objects if o.get('unity_independent_pickup')}
    return result, groups, pickups


def bounds(names):
    gs = [current[n] for n in names if n in current and 'verts' in current[n]]
    if not gs:
        return None
    lo = [min(g['min'][i] for g in gs) for i in range(3)]
    hi = [max(g['max'][i] for g in gs) for i in range(3)]
    return {'min': lo, 'max': hi, 'size': [hi[i] - lo[i] for i in range(3)]}


def overlaps(a, b):
    return [min(a['max'][i], b['max'][i]) - max(a['min'][i], b['min'][i]) for i in range(3)]


def unique(points):
    return list({tuple(round(float(c), 7) for c in p): p for p in points}.values())


def max_point_delta(a, b, transform=None):
    if len(a) != len(b):
        return None
    return max(((transform @ x if transform else x) - y).length for x, y in zip(a, b)) if a else 0.0


def matrix_delta(a, b):
    return max(abs(a[r][c] - b[r][c]) for r in range(4) for c in range(4))


def intersections(names):
    """Actual evaluated BVH triangle contacts after a 0.2-mm broad-phase filter.

    Internal assembly meshes are excluded. Intentional desk grain lines beneath
    the mat are recorded separately, never silently classed as a furniture pass.
    """
    hits = []
    intentional = []
    for name in sorted(names):
        a = current.get(name)
        if not a or 'bvh' not in a or a['excluded']:
            continue
        for other, b in current.items():
            if other in names or 'bvh' not in b or b['excluded']:
                continue
            ov = overlaps(a, b)
            if min(ov) <= CROSSING_TOL:
                continue
            pairs = a['bvh'].overlap(b['bvh'])
            if not pairs:
                continue
            entry = {'mesh': name, 'other': other, 'aabbOverlap': ov, 'trianglePairCount': len(pairs)}
            if (name.startswith('StudentV3_ComputerDesk_Grain_') and other == MAT
                    and ov[2] < .0003):
                entry['reason'] = 'Intentional tabletop grain detail, at most 0.3 mm beneath the mat.'
                intentional.append(entry)
            else:
                hits.append(entry)
    return {'pass': not hits, 'surfaceIntersections': hits, 'intentionalSurfaceDetails': intentional}


def bottom_support(names, exclude, expected):
    b = bounds(names)
    if not b:
        return {'pass': False, 'reason': 'No mesh vertices'}
    points = unique([v for n in names if n in current and 'verts' in current[n]
                     for v in current[n]['verts'] if abs(v.z - b['min'][2]) < .00002])
    if points:
        centre = sum(points, Vector()) / len(points)
        # A centre is only a valid sample if an actual own underside exists there.
        if any(current[n]['bvh'].ray_cast(centre - Vector((0, 0, .01)), Vector((0, 0, 1)), .02)[0] is not None
               for n in names if n in current and 'bvh' in current[n]):
            points.insert(0, centre)
    samples = []
    for p in unique(points):
        candidates = []
        for other, g in current.items():
            if other in exclude or 'bvh' not in g or g['excluded']:
                continue
            if not (g['min'][0] - .0001 <= p.x <= g['max'][0] + .0001
                    and g['min'][1] - .0001 <= p.y <= g['max'][1] + .0001):
                continue
            hit, normal, index, distance = g['bvh'].ray_cast(p + Vector((0, 0, .01)), Vector((0, 0, -1)), 2.0)
            if hit is not None:
                candidates.append((distance, other, hit, normal))
        if candidates:
            distance, other, hit, normal = min(candidates, key=lambda x: x[0])
            gap = p.z - hit.z
            valid = -.0002 <= gap <= .005 and normal.z > .5 and expected(other)
            samples.append({'sample': list(p), 'surface': other, 'point': list(hit), 'normal': list(normal),
                            'gap': gap, 'expectedSurface': expected(other), 'pass': valid})
        else:
            samples.append({'sample': list(p), 'surface': None, 'pass': False})
    return {'bounds': b, 'actualBottomVertexCount': len(points), 'samples': samples,
            'supportedSampleCount': sum(bool(s['pass']) for s in samples),
            'pass': any(s['pass'] for s in samples)}


def horizontal_gap(a, b):
    return [max(b['min'][i] - a['max'][i], a['min'][i] - b['max'][i], 0.0) for i in range(2)]


def segment_nearest(p1, q1, p2, q2):
    # Closest points on finite edges; complements vertex-to-face distances when
    # wide parallel surfaces overlap in projection but neither has a nearby vertex.
    d1, d2, r = q1 - p1, q2 - p2, p1 - p2
    a, e, f = d1.dot(d1), d2.dot(d2), d2.dot(r)
    clamp = lambda value: max(0.0, min(1.0, value))
    if a <= 1e-18 and e <= 1e-18:
        return p1, p2
    if a <= 1e-18:
        s, t = 0.0, clamp(f / e)
    else:
        c = d1.dot(r)
        if e <= 1e-18:
            t, s = 0.0, clamp(-c / a)
        else:
            b = d1.dot(d2)
            denom = a * e - b * b
            s = clamp((b * f - c * e) / denom) if abs(denom) > 1e-18 else 0.0
            t = (b * s + f) / e
            if t < 0.0:
                t, s = 0.0, clamp(-c / a)
            elif t > 1.0:
                t, s = 1.0, clamp((b - c) / a)
    return p1 + s * d1, p2 + t * d2


OUT.mkdir(parents=True, exist_ok=True)
source_before = file_sha(SOURCE)
baseline_before = file_sha(BEFORE)
baseline, base_groups, base_pickups = snapshot(BEFORE)
current, current_groups, current_pickups = snapshot(SOURCE)
assert NEW_ROOT in current, 'Final ComputerCorner source is not integrated; do not run on old main source.'
assert set(current_pickups) == EXPECTED_IDS and len(current_pickups) == 7, 'Seven original pickup IDs required.'

removed = set().union(*(base_groups[n] for n in REMOVED_ROOTS))
moved = (base_groups[MOVED_GAMING] | base_groups['Visual_game_console']) - removed
protected = set(baseline) - removed - moved
failures = []
preserved = []
for name in sorted(protected):
    a = baseline[name]
    b = current.get(name)
    reasons = []
    if b is None:
        reasons.append('missing')
    else:
        if a['type'] != b['type']:
            reasons.append('type changed')
        if a['parent'] != b['parent']:
            reasons.append('parent changed')
        if matrix_delta(a['matrix'], b['matrix']) > GEOM_TOL:
            reasons.append('world matrix changed')
        if a.get('localMeshSHA256') != b.get('localMeshSHA256'):
            reasons.append('local vertices/topology/UV/material slots changed')
        if a.get('evaluatedTopologySHA256') != b.get('evaluatedTopologySHA256'):
            reasons.append('evaluated topology changed')
        if 'verts' in a and 'verts' in b:
            delta = max_point_delta(a['verts'], b['verts'])
            if delta is None or delta > GEOM_TOL:
                reasons.append('evaluated world vertices changed')
    if reasons:
        failures.append({'name': name, 'reasons': reasons})
    else:
        preserved.append(name)

removed_remaining = sorted(removed & set(current))
new_names = set(current) - set(baseline)
unexpected_new = sorted(new_names - current_groups[NEW_ROOT])
moved_checks = []
gba_move = Matrix(current['Visual_game_console']['matrix']) @ Matrix(baseline['Visual_game_console']['matrix']).inverted()
for name in sorted(moved):
    a, b = baseline[name], current.get(name)
    reasons = []
    delta = None
    if b is None:
        reasons.append('missing')
    elif name != MAT:
        if a.get('localMeshSHA256') != b.get('localMeshSHA256'):
            reasons.append('moved object local geometry/material changed')
        expected_move = MOVE if name in base_groups[MOVED_GAMING] else gba_move
        if name in MONITOR_CLEARANCE_OBJECTS:
            expected_move = MONITOR_CLEARANCE_MOVE @ expected_move
        if matrix_delta(expected_move @ Matrix(a['matrix']), b['matrix']) > GEOM_TOL:
            reasons.append('moved object world matrix differs from rigid move')
        if a['parent'] != b['parent']:
            reasons.append('moved object parent changed')
        if 'verts' in a and 'verts' in b:
            delta = max_point_delta(a['verts'], b['verts'], expected_move)
            if delta is None or delta > GEOM_TOL:
                reasons.append('geometry differs from authorized rigid move')
    moved_checks.append({'name': name, 'pass': not reasons, 'reasons': reasons, 'rigidMoveMaxVertexDelta': delta})

gba = current_groups['Visual_game_console']
keyboard = branch_names('StudentV3_ComputerDesk_Keyboard_Root')
mouse = branch_names('StudentV3_ComputerDesk_Mouse_Root')
tower = branch_names('StudentV3_ComputerDesk_Tower_Root')
frame = branch_names('StudentV3_ComputerDesk_Frame_Root')
monitor = {n for n in current if n.startswith(('StudentV2_Monitor_', 'StudentV2_Screen_'))}
groups = {'game_console': gba, 'keyboard': keyboard, 'mouse': mouse,
          'monitor': monitor, 'tower': tower, 'desk_frame': frame}
crossings = {label: intersections(names) for label, names in groups.items()}
supports = {
    'game_console': bottom_support(gba, gba, lambda n: n == 'StudentV3_ComputerDesk_Top' or n.startswith('StudentV3_ComputerDesk_Grain_')),
    'keyboard_body': bottom_support({'StudentV3_ComputerDesk_Keyboard_Body'}, keyboard, lambda n: n == MAT),
    'mouse_body': bottom_support({'StudentV3_ComputerDesk_Mouse_Body'}, mouse, lambda n: n == MAT),
    'monitor_base': bottom_support({'StudentV2_Monitor_StandBase'}, monitor, lambda n: n == 'StudentV3_ComputerDesk_Top' or n.startswith('StudentV3_ComputerDesk_Grain_')),
}
for name in sorted(current):
    if name.startswith(('StudentV3_ComputerDesk_Foot_', 'StudentV3_ComputerDesk_Tower_Foot_')):
        supports[name] = bottom_support({name}, frame | tower, lambda n: n.startswith('Floor_'))

mat_bounds = bounds({MAT})
mat_expected = {'min': [-4.52, -1.26, .895], 'max': [-4.08, -.44, .8986]}
mat_pass = mat_bounds is not None and all(abs(mat_bounds[k][i] - mat_expected[k][i]) < GEOM_TOL for k in ('min', 'max') for i in range(3))
root_matrix = Matrix(current['Visual_game_console']['matrix'])
gba_position = list(root_matrix.translation)
gba_axis_x = list(root_matrix.to_3x3() @ Vector((1, 0, 0)))
gba_pose_pass = (Vector(gba_position) - Vector((-4.22, -.20, .898))).length < GEOM_TOL and (Vector(gba_axis_x) - Vector((0, 1, 0))).length < GEOM_TOL

clearances = {}
desk_bounds = bounds(frame)
for name in ('Visual_baseball_bat', 'StudentV2_BaseballGlove_Root', 'Child_GameCabinet_Root'):
    other = bounds(branch_names(name))
    clearances[name] = {'bounds': other, 'horizontalAABBGap': horizontal_gap(desk_bounds, other) if other else None}
monitor_bounds = bounds(monitor)
west_names = {n for n in current if n.startswith(('Wall_West', 'Dado_West', 'Dado_Cap_West',
                                               'Dado_UnderWindow', 'Skirt_West', 'Skirting_West', 'Cornice_West'))}
west_bounds = bounds(west_names)
if west_bounds:
    west_rays = []
    nearest_wall = []
    for name in sorted(monitor):
        if 'verts' not in current[name]:
            continue
        for p in current[name]['verts']:
            for wall in sorted(west_names):
                g = current[wall]
                if 'bvh' not in g or g['excluded']:
                    continue
                hit, normal, index, distance = g['bvh'].ray_cast(p, Vector((-1, 0, 0)), 2.0)
                if hit is not None:
                    west_rays.append({'mesh': name, 'wall': wall, 'sample': list(p), 'point': list(hit), 'gapX': distance})
                hit, normal, index, distance = g['bvh'].find_nearest(p)
                if hit is not None:
                    nearest_wall.append({'mesh': name, 'wall': wall, 'sample': list(p), 'point': list(hit), 'distance': distance})
    exact_nearest = min(nearest_wall, key=lambda x: x['distance']) if nearest_wall else None
    if exact_nearest:
        for name in sorted(monitor):
            a = current[name]
            if 'bvh' not in a:
                continue
            for wall in sorted(west_names):
                b = current[wall]
                if 'bvh' not in b or b['excluded']:
                    continue
                for p in b['verts']:
                    hit, normal, index, distance = a['bvh'].find_nearest(p)
                    if hit is not None and distance < exact_nearest['distance']:
                        exact_nearest = {'mesh': name, 'wall': wall, 'sample': list(hit), 'point': list(p), 'distance': distance}
                for p1, q1 in a['edges']:
                    for p2, q2 in b['edges']:
                        lower = sum(max(min(p1[i], q1[i]) - max(p2[i], q2[i]), min(p2[i], q2[i]) - max(p1[i], q1[i]), 0.0) ** 2 for i in range(3))
                        if lower >= exact_nearest['distance'] ** 2:
                            continue
                        pa, pb = segment_nearest(p1, q1, p2, q2)
                        distance = (pa - pb).length
                        if distance < exact_nearest['distance']:
                            exact_nearest = {'mesh': name, 'wall': wall, 'sample': list(pa), 'point': list(pb), 'distance': distance}
    clearances['monitorToWestWall'] = {'monitorBounds': monitor_bounds, 'wallBounds': west_bounds,
                                      'minimumActualWestRay': min(west_rays, key=lambda x: x['gapX']) if west_rays else None,
                                      'minimumVertexToWallSurface': min(nearest_wall, key=lambda x: x['distance']) if nearest_wall else None,
                                      'minimumSurfaceDistance': exact_nearest,
                                      'note': 'Whole-wall AABBs include the distant window/sill; use local triangle-ray distances, not union bounds, for clearance.'}

counts = {'pickupIDs': sorted(current_pickups), 'gameConsoleRoots': sum(n == 'Visual_game_console' for n in current),
          'monitorBodies': sum(n.startswith('StudentV2_Monitor_Body') for n in current),
          'monitorDisplays': sum(n.startswith('StudentV2_Monitor_Display') for n in current),
          'decorativeConsoleOrGamepadNodes': sorted(n for n in current if n.startswith(('StudentV2_DecorativeGameSystem', 'StudentV2_DecorativeGamepad', 'StudentV2_System_', 'StudentV2_Gamepad_'))),
          'oldGamingCableNodes': sorted(n for n in current if n.startswith('StudentV2_Gaming_Cable'))}
count_pass = counts['gameConsoleRoots'] == counts['monitorBodies'] == counts['monitorDisplays'] == 1 and not counts['decorativeConsoleOrGamepadNodes'] and not counts['oldGamingCableNodes']
checks = {'protectedObjectsUnchanged': not failures, 'removedObjectsAbsent': not removed_remaining,
          'newObjectsOnlyInDeskModule': not unexpected_new, 'movedGamingAndConsoleGeometryPreserved': all(c['pass'] for c in moved_checks),
          'consolePose': gba_pose_pass, 'matFinalBounds': mat_pass, 'oneOriginalConsoleAndMonitor': count_pass,
          'exactFourteenMonitorObjectsAdjusted': monitor == MONITOR_CLEARANCE_OBJECTS,
          'actualExternalSurfaceCrossings': all(c['pass'] for c in crossings.values()),
          'actualUndersidesSupported': all(s['pass'] for s in supports.values()),
          'sourceUnchanged': file_sha(SOURCE) == source_before, 'backupUnchanged': file_sha(BEFORE) == baseline_before}
report = {'generatedAtUTC': time.strftime('%Y-%m-%dT%H:%M:%SZ', time.gmtime()),
          'source': str(SOURCE), 'sourceSHA256': source_before, 'baseline': str(BEFORE), 'baselineSHA256': baseline_before,
          'coordinateSystem': 'Blender X,Y horizontal; Z up. Unity=(X,Z,Y).',
          'scope': 'Read-only saved Blender source; evaluates meshes and BVH surfaces. Does not certify Unity gameplay, colliders, lighting or render appearance.',
          'tolerancesMetres': {'protectedWorldGeometry': GEOM_TOL, 'surfaceCrossingBroadPhase': CROSSING_TOL, 'supportMaxGap': .005},
          'objectCounts': {'before': len(baseline), 'after': len(current), 'protected': len(protected), 'preserved': len(preserved), 'new': len(new_names), 'removed': len(removed)},
          'checks': checks, 'geometryPass': all(checks.values()), 'protectedFailures': failures,
          'preservedNames': preserved, 'removedRemaining': removed_remaining, 'unexpectedNewNames': unexpected_new,
          'movedChecks': moved_checks, 'intersections': crossings, 'support': supports, 'clearances': clearances,
          'authorizedMonitorClearanceAdjustment': {'objects': sorted(MONITOR_CLEARANCE_OBJECTS), 'translationBlender': [.01, 0, 0]},
          'consolePose': {'position': gba_position, 'localXAxisWorld': gba_axis_x}, 'matBounds': mat_bounds, 'counts': counts}
(OUT / 'Blender_ComputerCornerGeometryQA.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
compact = {'geometryPass': report['geometryPass'], 'checks': checks, 'sourceSHA256': source_before,
           'objectCounts': report['objectCounts'], 'protectedFailures': failures, 'removedRemaining': removed_remaining,
           'unexpectedNewNames': unexpected_new,
           'surfaceIntersections': {k: v['surfaceIntersections'] for k, v in crossings.items()},
           'unsupported': [k for k, v in supports.items() if not v['pass']], 'clearances': clearances}
(OUT / 'Blender_ComputerCornerGeometryQA_Summary.txt').write_text(json.dumps(compact, indent=2), encoding='utf-8')
print('COMPUTER_CORNER_GEOMETRY_QA ' + json.dumps(compact), flush=True)
