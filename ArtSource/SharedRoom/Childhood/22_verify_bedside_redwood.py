"""Focused checks for the bedside additions, narrowed toy cabinet and red wood floor.

Run after the current modeling edits. Writes check reports only, never saves the scene.
Internal joins within a furniture/prop assembly are intentionally not collision-tested.
"""
import bpy, json, hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

P = Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
s = bpy.context.scene
assert s.name == 'MOL_ChildhoodBedroom', s.name
root = s.objects['MOL_SharedRoom_Root']
cab = s.objects['Child_Cabinet_Root']
table = s.objects['Child_BedsideTable_Root']
alarm = s.objects['Child_BedsideAlarm_Root']
bed = s.objects['Bed_Main']
backpack = s.objects['Child_SchoolBackpack_Root']
tray = s.objects['Child_Box_Blocks']
old_frame = s.frame_current
issues = []

def meshes(parent):
    return [o for o in [parent] + list(parent.children_recursive) if o.type == 'MESH']

def geom(o):
    points = [o.matrix_world @ v.co for v in o.data.vertices]
    bounds = [(min(v[i] for v in points), max(v[i] for v in points)) for i in range(3)]
    return bounds, BVHTree.FromPolygons(points, [tuple(f.vertices) for f in o.data.polygons])

def combined_bounds(objects):
    points = [o.matrix_world @ v.co for o in objects for v in o.data.vertices]
    return [(min(v[i] for v in points), max(v[i] for v in points)) for i in range(3)]

def overlap(a, b):
    # Touching support surfaces are not penetrating intersections.
    return all(min(a[i][1], b[i][1]) - max(a[i][0], b[i][0]) > 1e-5 for i in range(3))

def intersect(a, b):
    ba, ta = geom(a)
    bb, tb = geom(b)
    return overlap(ba, bb) and bool(ta.overlap(tb))

def check(condition, label, details=None):
    if not condition:
        issues.append({'check': label, 'details': details})

table_parts = meshes(table)
alarm_parts = meshes(alarm)
backpack_parts = meshes(backpack)
box_roots = [o for o in s.objects if o.parent == root and o.name.startswith('Child_Box_') and o.type == 'EMPTY']
box_parts = list({o for r in box_roots for o in meshes(r)})
blocks = sorted([o for o in s.objects if o.type == 'MESH' and o.name.startswith('Child_Block_')], key=lambda o: o.name)
door_roots = [s.objects['Child_Cabinet_Door_L'], s.objects['Child_Cabinet_Door_R']]
door_parts = list({o for r in door_roots for o in meshes(r)})
wand = s.objects['Child_BubbleWand']
wand_parts = meshes(wand)
targets = list({bed, *table_parts, *alarm_parts, *backpack_parts, *box_parts, *blocks, *wand_parts})

# Static geometry is fixed while the doors animate. There is no need to test unrelated walls.
s.frame_set(1)
bpy.context.view_layer.update()
target_geom = {o.name: geom(o) for o in targets}
door_hits = []
try:
    for frame in range(1, 37):
        s.frame_set(frame)
        bpy.context.view_layer.update()
        for door in door_parts:
            a, ta = geom(door)
            for name, (b, tb) in target_geom.items():
                if overlap(a, b) and ta.overlap(tb):
                    door_hits.append([frame, door.name, name])
finally:
    s.frame_set(old_frame)
    bpy.context.view_layer.update()
check(not door_hits, 'Toy cabinet door clearance, every frame 1 through 36', door_hits)

# Bedside carcass/drawer/clock are one assembly: only test against neighboring furniture.
cab_static = [o for o in meshes(cab) if o not in door_parts]
nearby = [bed] + cab_static + backpack_parts
static_hits = []
for added in table_parts + alarm_parts:
    for other in nearby:
        if intersect(added, other):
            static_hits.append([added.name, other.name])
check(not static_hits, 'Bedside assembly clears bed, toy cabinet and backpack', static_hits)

# Gameplay block identities, original 20 cm dimensions and independent root parenting.
expected_ids = {'Child_Block_Cube_01': 'cube_0', 'Child_Block_Cube_02': 'cube_1',
                'Child_Block_Ramp_01': 'ramp_4', 'Child_Block_Ramp_02': 'ramp_5',
                'Child_Block_Ramp_03': 'ramp_6'}
check({o.name for o in blocks} == set(expected_ids), 'Exactly five gameplay blocks', [o.name for o in blocks])
liner = s.objects['Child_Box_Blocks_BaseLiner']
liner_bounds = geom(liner)[0]
support_z = liner_bounds[2][1]
tray_parts = [o for o in meshes(tray) if o != liner]
block_records, tray_hits = [], []
baseline = json.loads((P / 'Model_Checks.json').read_text(encoding='utf-8'))
old_records = {r['name']: r for r in baseline.get('blocks', [])}
for o in blocks:
    bounds = geom(o)[0]
    dimensions = [bounds[i][1]-bounds[i][0] for i in range(3)]
    check(all(abs(d-.20) < 1e-5 for d in dimensions), 'Block keeps 0.20 metre dimensions', [o.name, dimensions])
    check(o.parent == root, 'Block remains independent of cabinet and box hierarchy', o.name)
    check(o.get('block_id') == expected_ids[o.name] and o.get('puzzle_id') == 'level1_blocks',
          'Block gameplay metadata preserved', [o.name, o.get('block_id'), o.get('puzzle_id')])
    check(max(abs(v-1) for v in o.scale) < 1e-6, 'Block has unit scale', [o.name, list(o.scale)])
    check(abs(bounds[2][0]-support_z) < .001, 'Block rests on inner cardboard liner', [o.name, bounds[2][0], support_z])
    check(all(bounds[i][0] >= liner_bounds[i][0]-.001 and bounds[i][1] <= liner_bounds[i][1]+.001 for i in [0, 1]),
          'Block footprint fits liner', [o.name, bounds, liner_bounds])
    old = old_records.get(o.name)
    if old and baseline.get('bedside_redwood') is None:
        expected = [old['bounds'][0][0]+.20, old['bounds'][0][1]+.20]
        check(all(abs(bounds[0][i]-expected[i]) < 1e-5 for i in [0, 1]), 'Block moved +0.20 metres in X only', [o.name, bounds[0], expected])
    for p in tray_parts:
        if intersect(o, p):
            tray_hits.append([o.name, p.name])
    block_records.append({'name': o.name, 'block_id': o.get('block_id'), 'puzzle_id': o.get('puzzle_id'),
                          'dimensions_m': dimensions, 'bounds_world': bounds, 'support_top_world_z': support_z,
                          'parent': o.parent.name})
check(not tray_hits, 'Blocks clear cardboard tray walls and flaps', tray_hits)
check(wand.get('item_id') == 'bubble_wand' and wand.get('age_mask') == 1,
      'Bubble-wand gameplay metadata preserved', [wand.get('item_id'), wand.get('age_mask')])

# Clock feet should meet the table top, with no floating or sink-through.
tb = combined_bounds(table_parts)
ab = combined_bounds(alarm_parts)
check(abs(tb[2][1]-.595) < .002, 'Bedside table top at planned 0.595 metres', tb)
check(abs(ab[2][0]-tb[2][1]) <= .001, 'Alarm clock feet supported by tabletop', [ab[2][0], tb[2][1]])
check(all(ab[i][0] >= tb[i][0] and ab[i][1] <= tb[i][1] for i in [0, 1]),
      'Alarm clock footprint stays on tabletop', [ab, tb])

slipper_records = []
for name in ['Child_BedsideSlipper_L', 'Child_BedsideSlipper_R']:
    slipper = s.objects[name]
    parts = meshes(slipper)
    bounds = combined_bounds(parts)
    check(abs(bounds[2][0]-.015) < 1e-5, 'Slipper rests on floor', [name, bounds])
    hits = [[p.name, bed.name] for p in parts if intersect(p, bed)]
    check(not hits, 'Slipper clears bed', hits)
    slipper_records.append({'name': name, 'bounds_world': bounds})

knob = s.objects['Door_Handle']
knob_bounds = geom(knob)[0]
knob_size = [b-a for a, b in knob_bounds]
knob_center = [(a+b)/2 for a, b in knob_bounds]
knob_ancestors = []
ancestor = knob.parent
while ancestor is not None:
    knob_ancestors.append(ancestor)
    ancestor = ancestor.parent
check(s.objects['Door_Knob_Root'] in knob_ancestors, 'Door sphere is attached to knob root', knob.parent.name if knob.parent else None)
check(all(.052 <= d <= .066 for d in knob_size), 'Door handle has a sphere-sized 6.4 cm envelope', knob_size)
check(all(abs(a-b) < .003 for a, b in zip(knob_center, [.38, -3.680, 1.10])), 'Door sphere center', knob_center)
floor = s.objects['Floor_OakPlanks']
floor_mats = [m.name for m in floor.data.materials]
expected_mats = ['CHILD_Redwood_%02d' % i for i in range(5)]
check(floor_mats == expected_mats, 'Floor uses five dedicated redwood material slots', floor_mats)

template_path = P.parent / 'Templates/MirrorOfLife_RoomTemplate.blend'
digest = hashlib.sha256(template_path.read_bytes()).hexdigest().upper()
check(digest == '85DA5328AB1326527AC31F2FAFAA152D70D6A53AD0EB3411BB8B98184E2F679B', 'Original template unchanged', digest)
report = {'passed': not issues, 'objects': len(s.objects), 'issues': issues,
          'toy_cabinet_root': list(cab.location), 'toy_cabinet_width_factor': .84,
          'door_frames_checked': [1, 36], 'door_collision_issues': door_hits,
          'bedside_furniture_intersections': static_hits, 'blocks': block_records,
          'tray_block_intersections': tray_hits, 'bedside_table_bounds': tb, 'alarm_clock_bounds': ab,
          'slippers': slipper_records, 'door_ball_dimensions_m': knob_size,
          'floor_materials': floor_mats, 'template_sha256': digest}
(P / 'Bedside_Redwood_Checks.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
baseline['bedside_redwood'] = report
baseline['objects'] = len(s.objects)
(P / 'Model_Checks.json').write_text(json.dumps(baseline, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps(report, ensure_ascii=False))
assert not issues, 'Bedside/redwood checks failed; see Bedside_Redwood_Checks.json: ' + json.dumps(issues, ensure_ascii=False)
