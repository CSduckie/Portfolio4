"""Background-only template phase two: shared room affine, fixed calibrated mirror.

Usage: blender -b MirrorOfLife_RoomTemplate.blend --python 49_template_phase2.py
Backs up the latest frame-47 template. Applying twice does not accumulate scale.
Only complete assembly transforms change; mesh data and material UVs stay intact.
"""
import bpy
import hashlib
import json
import shutil
from pathlib import Path
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Templates')
MAIN = BASE/'MirrorOfLife_RoomTemplate.blend'
BACKUP = BASE/'MirrorOfLife_RoomTemplate_PrePhase2_49.blend'
OUT = Path('E:/Portfolio4/Documentation/Verification/ChildhoodPhase2_20261021')
REPORT = 'MOL_TemplatePhase2_49_Report'
BASELINE = 'MOL_TemplatePhase2_49_Baseline'
SOURCE_SHA = '9c0c3e4420caa1a1642261f81684d8036394307053d26576c35f0139bc6c834d'
FLOOR, SCALE = .015, 1.05
DX, DY = 9.35*.05/2, 11.65*.05/2


def tree(obj):
    return [obj, *obj.children_recursive]


def bounds(objects):
    points = [obj.matrix_world @ v.co for obj in objects if obj.type == 'MESH' for v in obj.data.vertices]
    lo = [min(p[i] for p in points) for i in range(3)]
    hi = [max(p[i] for p in points) for i in range(3)]
    return {'min': lo, 'max': hi, 'size': [hi[i]-lo[i] for i in range(3)],
            'center': [(hi[i]+lo[i])/2 for i in range(3)]}


def affine(scale=1.0, pivot=(0, 0, FLOOR), delta=(0, 0, 0)):
    p, d = Vector(pivot), Vector(delta)
    return Matrix.Translation(p+d) @ Matrix.Scale(scale, 4) @ Matrix.Translation(-p)


def write_text(name, data):
    t = bpy.data.texts.get(name) or bpy.data.texts.new(name)
    t.clear()
    t.write(json.dumps(data, ensure_ascii=False, indent=2))


def mesh_hash():
    data = {}
    for o in bpy.context.scene.objects:
        if o.type == 'MESH':
            data[o.name] = {
                'vertices': [list(v.co) for v in o.data.vertices],
                'polygons': [list(p.vertices) for p in o.data.polygons],
                'materials': [m.name if m else None for m in o.data.materials],
                'uv': {layer.name: [list(d.uv) for d in layer.data] for layer in o.data.uv_layers},
            }
    return hashlib.sha256(json.dumps(data, sort_keys=True).encode()).hexdigest()


def chair_seat_height():
    # Largest upward-facing horizontal surface in the expected seat-height band.
    candidates = []
    for obj in tree(bpy.context.scene.objects['Chair_Desk']):
        if obj.type != 'MESH':
            continue
        normal_matrix = obj.matrix_world.to_3x3().inverted().transposed()
        for face in obj.data.polygons:
            normal = (normal_matrix @ face.normal).normalized()
            points = [obj.matrix_world @ obj.data.vertices[i].co for i in face.vertices]
            z = sum(p.z for p in points)/len(points)
            if normal.z > .995 and .25 < z < .65 and max(p.z for p in points)-min(p.z for p in points) < 1e-4:
                area = sum((points[i]-points[0]).cross(points[i+1]-points[0]).length/2
                           for i in range(1, len(points)-1))
                candidates.append((area, z, obj.name))
    assert candidates
    area, z, name = max(candidates)
    return {'worldZ': z, 'aboveFinishedFloor': z-FLOOR, 'surfaceArea': area, 'mesh': name}


def audit():
    s = bpy.context.scene
    bpy.context.view_layer.update()
    b = lambda name: bounds(tree(s.objects[name]))
    mirror = bounds([s.objects['Mirror_Surface']])
    frame = bounds([s.objects[n] for n in ('Mirror_Oak_Side', 'Mirror_Oak_Side.001',
                                         'Mirror_Oak_Rail', 'Mirror_Oak_Rail.001')])
    roof = s.objects['Room_Roof_Optional']
    east, north = b('Wall_East'), b('Wall_North')
    floor = b('Floor_OakPlanks')
    return {
        'finishedFloorTop': floor['max'][2],
        'interiorWidthDepth': [2*east['min'][0], 2*north['min'][1]],
        'ceilingUndersideZ': b('Room_Roof_Optional')['min'][2],
        'clearHeightAboveFinishedFloor': b('Room_Roof_Optional')['min'][2]-floor['max'][2],
        'roofBounds': b('Room_Roof_Optional'),
        'roofViewportHidden': roof.hide_get(), 'roofRenderVisible': not roof.hide_render,
        'roofUnityDefaultVisible': bool(roof['unity_default_visible']),
        'mirrorBounds': mirror, 'frameBounds': frame,
        'furniture': {n: b(n) for n in ('Bed_Main', 'Desk_Main', 'Chair_Desk')},
        'chairSeat': chair_seat_height(),
        'objectCount': len(s.objects),
    }


def verify(after, before=None):
    close = lambda a, b: abs(a-b) < 1e-5
    assert after['objectCount'] == 109
    assert close(after['finishedFloorTop'], FLOOR)
    assert all(close(a, b) for a, b in zip(after['interiorWidthDepth'], (9.8175, 12.2325)))
    assert close(after['ceilingUndersideZ'], 4.72425)
    assert close(after['clearHeightAboveFinishedFloor'], 4.70925)
    assert close(after['roofBounds']['size'][2], .168)
    m, f = after['mirrorBounds'], after['frameBounds']
    assert all(close(a, b) for a, b in zip(m['center'], (4.66325, -.45, 2.015)))
    assert close(m['size'][1], 6.72) and close(m['size'][2], 3.7)
    assert close(f['size'][1], 7.14) and close(f['size'][2], 4.0)
    assert close(m['min'][2], FLOOR+.15) and close(f['min'][2], FLOOR)
    assert after['roofViewportHidden'] and after['roofRenderVisible'] and after['roofUnityDefaultVisible']
    assert .44 < after['chairSeat']['aboveFinishedFloor'] < .46
    for name, furniture in after['furniture'].items():
        assert furniture['min'][0] > -4.90875 and furniture['max'][0] < 4.90875, name
        assert furniture['min'][1] > -6.11625 and furniture['max'][1] < 6.11625, name
        assert furniture['min'][2] >= FLOOR-1e-5, name
    if before:
        for name in ('Bed_Main', 'Desk_Main'):
            assert all(close(a, b) for a, b in zip(after['furniture'][name]['size'], before['furniture'][name]['size']))
        for a, b in zip(after['furniture']['Chair_Desk']['size'], before['furniture']['Chair_Desk']['size']):
            assert close(a, b*1.15)


def run():
    assert Path(bpy.data.filepath).resolve() == MAIN.resolve()
    s = bpy.context.scene
    assert s.name == 'MOL_VillaBedroom'
    if bpy.data.texts.get(REPORT):
        report = json.loads(bpy.data.texts[REPORT].as_string())
        verify(audit(), report['before'])
        return dict(report, alreadyApplied=True)
    source_hash = hashlib.sha256(MAIN.read_bytes()).hexdigest()
    assert source_hash == SOURCE_SHA, 'Template changed since the frame-47 verification.'
    if not BACKUP.exists():
        shutil.copy2(MAIN, BACKUP)
    backup_hash = hashlib.sha256(BACKUP.read_bytes()).hexdigest()
    assert backup_hash == source_hash, 'Backup differs; never overwrite it.'
    before = audit()
    geometry_hash = mesh_hash()
    root = s.objects['MOL_SharedRoom_Root']
    top = {o.name: o for o in root.children}
    transforms = {}
    architecture = [n for n in top if n.startswith(('Floor_', 'Wall_', 'Dado_', 'Skirting_',
                        'Cornice_', 'Window_', 'Door_')) or n == 'Room_Roof_Optional']
    for name in architecture:
        transforms[name] = affine(SCALE)
    transforms['Mirror_WallMount'] = affine(delta=(DX, 0, 0))
    transforms['Anchor_MirrorReturn'] = affine(delta=(DX, 0, 0))
    transforms['Anchor_PlayerStart'] = affine(delta=(0, -DY, 0))
    transforms['Bed_Main'] = affine(delta=(-DX, DY, 0))
    transforms['Desk_Main'] = affine(delta=(DX, DY, 0))
    chair = s.objects['Chair_Desk']
    assert .38 < before['chairSeat']['aboveFinishedFloor'] < .40
    transforms['Chair_Desk'] = affine(1.15,
        (chair.matrix_world.translation.x, chair.matrix_world.translation.y, before['furniture']['Chair_Desk']['min'][2]),
        (DX, DY, 0))
    assert set(top)-set(transforms) == {'Presentation_Ground'}, sorted(set(top)-set(transforms))
    if 'Window_SoftLight' in s.objects and 'Window_SoftLight' not in transforms:
        transforms['Window_SoftLight'] = affine(SCALE)
    for name in transforms:
        p = s.objects[name].parent
        while p:
            assert p.name not in transforms, 'Double affine: '+name
            p = p.parent
    baseline = {name: {'matrixWorld': [list(row) for row in s.objects[name].matrix_world],
                       'appliedAffine': [list(row) for row in matrix]}
                for name, matrix in transforms.items()}
    write_text(BASELINE, baseline)
    for name, matrix in transforms.items():
        s.objects[name].matrix_world = matrix @ Matrix(baseline[name]['matrixWorld'])
    bpy.context.view_layer.update()
    root['room_footprint'] = '9.8175 x 12.2325 Unity-scale units'
    root['room_height'] = 4.72425
    root['room_clear_height_above_finished_floor'] = 4.70925
    root['finished_floor_z'] = FLOOR
    root['layout_version'] = 'Template phase 2 / 49: 5% larger shared architecture, fixed calibrated mirror'
    s.objects['Mirror_WallMount']['reference_surface_center_blender'] = [4.66325, -.45, 2.015]
    s['room_enclosure'] = 'Four walls, complete 16.8cm roof, closed door and glazing.'
    s['phase2_scale_note'] = 'Architecture 1.05 about finished floor; chair 1.15; bed, desk and calibrated mirror sizes preserved.'
    after = audit()
    verify(after, before)
    assert mesh_hash() == geometry_hash, 'Mesh, materials or UVs unexpectedly changed.'
    report = {
        'success': True, 'sourceFile': str(MAIN), 'backup': str(BACKUP), 'backupSHA256': backup_hash,
        'beforeFileSHA256': source_hash, 'before': before, 'after': after,
        'architectureScale': SCALE, 'architecturePivot': [0, 0, FLOOR],
        'architectureRoots': architecture, 'transforms': baseline,
        'meshMaterialUVSHA256': geometry_hash, 'meshMaterialUVUnchanged': True,
        'mirrorDimensionsAndHeightPreserved': True, 'bedAndDeskSizesPreserved': True,
        'childPropsAdded': False,
    }
    write_text(REPORT, report)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(MAIN))
    assert hashlib.sha256(BACKUP.read_bytes()).hexdigest() == backup_hash
    report['savedFileSHA256'] = hashlib.sha256(MAIN.read_bytes()).hexdigest()
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT/'Template_Phase2.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    return report


if __name__ == '__main__':
    result = run()
    print('TEMPLATE_PHASE2_SAVED '+json.dumps({
        'after': result['after'], 'backupSHA256': result['backupSHA256'],
        'savedFileSHA256': result.get('savedFileSHA256'), 'alreadyApplied': result.get('alreadyApplied', False),
        'report': str(OUT/'Template_Phase2.json')}, ensure_ascii=False))
