"""Background template-only sync of the existing bed and simple writing desk.

Bed matches the child's final bounds. Desk matches X/Y bounds only, preserving
the template's 80cm height and original 17-piece rectangular structure.
No architectural, mirror, camera, lighting, chair or age-specific object changes.
"""
import bpy
import hashlib
import json
import shutil
from pathlib import Path
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Templates')
MAIN = BASE/'MirrorOfLife_RoomTemplate.blend'
BACKUP = BASE/'MirrorOfLife_RoomTemplate_PreFurniture56.blend'
OUT = Path('E:/Portfolio4/Documentation/Verification/ChildhoodFurnitureGlobe_20261021')
SOURCE = OUT/'Source_Furniture_Report.json'
REPORT = 'MOL_TemplateFurniture56_Report'
EXPECTED_SOURCE_SHA = '39dceaae8da43343a2b2f6084125194ccfcfc241e12cb382353056ec24e7b623'


def tree(o):
    return [o, *o.children_recursive]


def bounds(objects):
    points = [o.matrix_world@v.co for o in objects if o.type == 'MESH' for v in o.data.vertices]
    lo = [min(p[i] for p in points) for i in range(3)]
    hi = [max(p[i] for p in points) for i in range(3)]
    return {'min': lo, 'max': hi, 'size': [hi[i]-lo[i] for i in range(3)],
            'center': [(hi[i]+lo[i])/2 for i in range(3)]}


def normalize(value):
    if hasattr(value, 'to_dict'):
        return {k: normalize(v) for k, v in value.to_dict().items()}
    if hasattr(value, 'to_list'):
        return [normalize(v) for v in value.to_list()]
    if isinstance(value, bpy.types.ID):
        return value.name_full
    if isinstance(value, (str, bool, int, float)) or value is None:
        return value
    if isinstance(value, dict):
        return {k: normalize(v) for k, v in value.items()}
    try:
        return [normalize(v) for v in value]
    except TypeError:
        return str(value)


def geometry_hash():
    data = {}
    for o in bpy.context.scene.objects:
        if o.type == 'MESH':
            data[o.name] = {'vertices': [list(v.co) for v in o.data.vertices],
                'polygons': [list(p.vertices) for p in o.data.polygons],
                'materialIndices': [p.material_index for p in o.data.polygons],
                'materials': [m.name if m else None for m in o.data.materials],
                'uv': {l.name: [list(v.uv) for v in l.data] for l in o.data.uv_layers}}
    return hashlib.sha256(json.dumps(data, sort_keys=True).encode()).hexdigest()


def unaffected_hash():
    s = bpy.context.scene
    excluded = {o.name for n in ('Bed_Main', 'Desk_Main') for o in tree(s.objects[n])}
    data = {}
    for o in s.objects:
        if o.name in excluded:
            continue
        state = {'parent': o.parent.name if o.parent else None,
                 'matrixWorld': [list(row) for row in o.matrix_world],
                 'hideGet': o.hide_get(), 'hideRender': o.hide_render,
                 'properties': {k: normalize(v) for k, v in o.items()}}
        if o.type == 'CAMERA':
            state['camera'] = {n: normalize(getattr(o.data, n))
                for n in ('type', 'lens', 'ortho_scale', 'clip_start', 'clip_end', 'shift_x', 'shift_y')}
        elif o.type == 'LIGHT':
            state['light'] = {n: normalize(getattr(o.data, n)) for n in ('type', 'energy', 'color')}
        data[o.name] = state
    return hashlib.sha256(json.dumps(data, sort_keys=True).encode()).hexdigest()


def audit():
    bpy.context.view_layer.update()
    s = bpy.context.scene
    return {'objectCount': len(s.objects),
            'bounds': {n: bounds(tree(s.objects[n])) for n in
                ('Bed_Main', 'Desk_Main', 'Chair_Desk', 'Room_Roof_Optional', 'Floor_OakPlanks', 'Mirror_Surface')},
            'bedSourceAsset': s.objects['Bed_Main'].get('source_asset', ''),
            'deskPurpose': s.objects['Desk_Main'].get('purpose', ''),
            'deskChildren': sorted(o.name for o in s.objects['Desk_Main'].children_recursive),
            'geometryMaterialsUVSHA256': geometry_hash(),
            'unaffectedObjectStateSHA256': unaffected_hash()}


def verify(report):
    after = audit()
    assert after['objectCount'] == report['before']['objectCount'] == 109
    assert after['geometryMaterialsUVSHA256'] == report['before']['geometryMaterialsUVSHA256']
    assert after['unaffectedObjectStateSHA256'] == report['before']['unaffectedObjectStateSHA256']
    assert after['deskChildren'] == report['before']['deskChildren']
    for name, target in report['targets'].items():
        for key in ('min', 'max', 'size', 'center'):
            assert max(abs(a-b) for a, b in zip(after['bounds'][name][key], target[key])) < 1e-5, (name, key)
    assert abs(after['bounds']['Bed_Main']['min'][2]-.025) < 1e-5
    assert abs(after['bounds']['Desk_Main']['min'][2]-.015) < 1e-5
    assert abs(after['bounds']['Desk_Main']['size'][2]-.8) < 1e-5
    chair_gap = after['bounds']['Desk_Main']['min'][1]-after['bounds']['Chair_Desk']['max'][1]
    assert chair_gap > .06, chair_gap
    return after


def run():
    assert Path(bpy.data.filepath).resolve() == MAIN.resolve()
    s = bpy.context.scene
    assert s.name == 'MOL_VillaBedroom'
    if bpy.data.texts.get(REPORT):
        report = json.loads(bpy.data.texts[REPORT].as_string())
        return dict(report, reopened=verify(report), alreadyApplied=True)
    before = audit()
    assert before['objectCount'] == 109
    assert before['bedSourceAsset'].endswith('SM_Prop_Bed_Double_01.fbx')
    assert before['deskPurpose'].startswith('White writing desk')
    assert len(before['deskChildren']) == 17 and all(n.startswith('WritingDesk_') for n in before['deskChildren'])
    assert abs(before['bounds']['Bed_Main']['size'][0]-1.802) < 1e-5
    assert abs(before['bounds']['Desk_Main']['size'][0]-2.05) < 1e-5
    original_hash = hashlib.sha256(MAIN.read_bytes()).hexdigest()
    assert original_hash == EXPECTED_SOURCE_SHA, 'Template changed; re-audit before saving.'
    if not BACKUP.exists():
        shutil.copy2(MAIN, BACKUP)
    backup_hash = hashlib.sha256(BACKUP.read_bytes()).hexdigest()
    assert backup_hash == original_hash, 'Existing backup differs; do not overwrite.'

    child = json.loads(SOURCE.read_text(encoding='utf-8-sig'))
    bed_target = child['bounds']['Bed_Main']
    desk_target = json.loads(json.dumps(child['bounds']['Desk_Main']))
    for key in ('min', 'max', 'size', 'center'):
        desk_target[key][2] = before['bounds']['Desk_Main'][key][2]
    targets = {'Bed_Main': bed_target, 'Desk_Main': desk_target}
    matrices = {}
    for name, target in targets.items():
        obj = s.objects[name]
        old = before['bounds'][name]
        ratios = [target['size'][i]/old['size'][i] for i in range(3)]
        transform = Matrix.Translation(Vector(target['min'])) @ Matrix.Diagonal((*ratios, 1.0)) @ Matrix.Translation(-Vector(old['min']))
        previous = obj.matrix_world.copy()
        obj.matrix_world = transform @ previous
        matrices[name] = {'beforeWorldMatrix': [list(row) for row in previous],
                          'appliedAffine': [list(row) for row in transform], 'sizeFactors': ratios}
    bpy.context.view_layer.update()
    s.objects['Bed_Main']['authored_dimensions_m'] = bed_target['size']
    s.objects['Bed_Main']['template_furniture56_note'] = 'Matches childhood final bed size and placement, including 2.5cm support height.'
    s.objects['Desk_Main']['template_furniture56_note'] = 'Matches childhood main writing-desk XY bounds; original 80cm template height and rectangular structure preserved.'
    report = {'success': True, 'sourceFile': str(MAIN), 'backup': str(BACKUP),
              'backupSHA256': backup_hash, 'childSourceReport': str(SOURCE),
              'childSourceReportSHA256': hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
              'before': before, 'targets': targets, 'transforms': matrices,
              'changedRootGroups': ['Bed_Main', 'Desk_Main'], 'noObjectsAddedOrRemoved': True,
              'bedFullBoundsMatchChild': True, 'deskHorizontalBoundsMatchChild': True,
              'deskOriginalHeightPreserved': True, 'noLDeskOrChildPropsAdded': True}
    report['after'] = verify(report)
    t = bpy.data.texts.new(REPORT)
    t.write(json.dumps(report, ensure_ascii=False, indent=2))
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(MAIN))
    assert hashlib.sha256(BACKUP.read_bytes()).hexdigest() == backup_hash
    report['savedFileSHA256'] = hashlib.sha256(MAIN.read_bytes()).hexdigest()
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT/'Template_Furniture_Report.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    return report


if __name__ == '__main__':
    report = run()
    print('TEMPLATE_FURNITURE56_SAVED '+json.dumps({
        'after': report['after'], 'savedFileSHA256': report.get('savedFileSHA256'),
        'backupSHA256': report['backupSHA256'], 'alreadyApplied': report.get('alreadyApplied', False)}, ensure_ascii=False))
