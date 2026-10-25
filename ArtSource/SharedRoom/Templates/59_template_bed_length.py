"""Background template-only bed extension; never controls live Blender or Unity.

Length is 3.700m, with the current headboard edge fixed. Width, height,
all mesh/material/UV data, and every other object's state are preserved.
"""
import bpy
import hashlib
import json
import shutil
from pathlib import Path
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Templates')
MAIN = BASE/'MirrorOfLife_RoomTemplate.blend'
BACKUP = BASE/'MirrorOfLife_RoomTemplate_PreBedLength59.blend'
OUT = Path('E:/Portfolio4/Documentation/Verification/ChildhoodBedLength370_20261021')
REPORT = 'MOL_TemplateBedLength59_Report'
EXPECTED_SOURCE_SHA = 'd93bc1a43fb395efd7abee0dcc77101cee978141d793373c1d4b793bb0453cd0'

helpers = {'__name__': 'template_bed59_common_helpers'}
helper_source = BASE/'56_template_furniture_sync.py'
exec(compile(helper_source.read_text(encoding='utf-8'), str(helper_source), 'exec'), helpers)
bounds = helpers['bounds']
normalize = helpers['normalize']
geometry_hash = helpers['geometry_hash']


def unaffected_state():
    data = {}
    for obj in bpy.context.scene.objects:
        if obj.name == 'Bed_Main':
            continue
        state = {'type': obj.type, 'parent': obj.parent.name if obj.parent else None,
                 'matrixWorld': [list(row) for row in obj.matrix_world],
                 'hideGet': obj.hide_get(), 'hideRender': obj.hide_render,
                 'hideViewport': obj.hide_viewport,
                 'properties': {k: normalize(v) for k, v in obj.items()}}
        if obj.type == 'CAMERA':
            state['camera'] = {n: normalize(getattr(obj.data, n)) for n in
                               ('type', 'lens', 'ortho_scale', 'clip_start', 'clip_end', 'shift_x', 'shift_y')}
        elif obj.type == 'LIGHT':
            state['light'] = {n: normalize(getattr(obj.data, n)) for n in ('type', 'energy', 'color')}
        data[obj.name] = state
    return data


def audit():
    bpy.context.view_layer.update()
    scene = bpy.context.scene
    states = unaffected_state()
    return {'objectCount': len(scene.objects), 'unaffectedObjectCount': len(states),
            'unaffectedObjectNames': sorted(states),
            'unaffectedObjectStateSHA256': hashlib.sha256(json.dumps(states, sort_keys=True).encode()).hexdigest(),
            'geometryMaterialsUVSHA256': geometry_hash(),
            'bedBounds': bounds([scene.objects['Bed_Main']]),
            'bedWorldMatrix': [list(row) for row in scene.objects['Bed_Main'].matrix_world],
            'deskBounds': bounds(helpers['tree'](scene.objects['Desk_Main'])),
            'activeCamera': scene.camera.name if scene.camera else None}


def verify(report):
    after = audit()
    before = report['before']
    assert after['objectCount'] == before['objectCount'] == 109
    assert after['unaffectedObjectCount'] == before['unaffectedObjectCount'] == 108
    for key in ('unaffectedObjectNames', 'unaffectedObjectStateSHA256', 'geometryMaterialsUVSHA256',
                'deskBounds', 'activeCamera'):
        assert after[key] == before[key], key
    old, new = before['bedBounds'], after['bedBounds']
    assert abs(new['size'][1]-3.7) < 1e-5
    assert abs(new['max'][1]-old['max'][1]) < 1e-5
    for axis in (0, 2):
        for key in ('min', 'max', 'size', 'center'):
            assert abs(new[key][axis]-old[key][axis]) < 1e-5, (key, axis)
    assert abs(new['min'][2]-.025) < 1e-5
    return after


def run():
    assert Path(bpy.data.filepath).resolve() == MAIN.resolve()
    scene = bpy.context.scene
    assert scene.name == 'MOL_VillaBedroom'
    if bpy.data.texts.get(REPORT):
        report = json.loads(bpy.data.texts[REPORT].as_string())
        return dict(report, reopened=verify(report), alreadyApplied=True)
    before = audit()
    bed = scene.objects['Bed_Main']
    assert bed.type == 'MESH' and len(bed.children_recursive) == 0
    assert before['objectCount'] == 109 and before['unaffectedObjectCount'] == 108
    assert abs(before['bedBounds']['size'][1]-3.4) < 1e-5
    assert abs(before['bedBounds']['size'][0]-2.53) < 1e-5
    assert abs(before['bedBounds']['size'][2]-1.181804) < 1e-5
    assert abs(before['bedBounds']['max'][1]-5.7906618) < 1e-5
    original_hash = hashlib.sha256(MAIN.read_bytes()).hexdigest()
    assert original_hash == EXPECTED_SOURCE_SHA, 'Template changed; re-audit before saving.'
    if not BACKUP.exists():
        shutil.copy2(MAIN, BACKUP)
    backup_hash = hashlib.sha256(BACKUP.read_bytes()).hexdigest()
    assert backup_hash == original_hash, 'Existing backup differs; do not overwrite.'

    head_y = before['bedBounds']['max'][1]
    ratio = 3.7/before['bedBounds']['size'][1]
    pivot = Vector((0, head_y, 0))
    affine = Matrix.Translation(pivot) @ Matrix.Diagonal((1, ratio, 1, 1)) @ Matrix.Translation(-pivot)
    bed.matrix_world = affine @ bed.matrix_world.copy()
    bpy.context.view_layer.update()
    bed['authored_dimensions_m'] = bounds([bed])['size']
    bed['template_bed59_note'] = 'Length 3.700m with headboard maxY fixed; width, height and other objects preserved.'
    report = {'success': True, 'sourceFile': str(MAIN), 'backup': str(BACKUP),
              'backupSHA256': backup_hash, 'before': before,
              'requestedLengthM': 3.7, 'fixedHeadboardY': head_y,
              'lengthFactor': ratio, 'appliedAffine': [list(row) for row in affine],
              'changedObjectNames': ['Bed_Main'], 'noObjectsAddedOrRemoved': True,
              'widthAndHeightPreserved': True, 'allOther108ObjectsUnchanged': True}
    report['after'] = verify(report)
    bpy.data.texts.new(REPORT).write(json.dumps(report, ensure_ascii=False, indent=2))
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(MAIN))
    assert hashlib.sha256(BACKUP.read_bytes()).hexdigest() == backup_hash
    report['savedFileSHA256'] = hashlib.sha256(MAIN.read_bytes()).hexdigest()
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT/'Template_BedLength.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    return report


if __name__ == '__main__':
    hash_on_open = hashlib.sha256(MAIN.read_bytes()).hexdigest()
    report = run()
    if report.get('alreadyApplied'):
        assert hashlib.sha256(MAIN.read_bytes()).hexdigest() == hash_on_open
        report['savedFileSHA256'] = hash_on_open
        report['savedSHA256Unchanged'] = True
        OUT.mkdir(parents=True, exist_ok=True)
        (OUT/'Template_BedLength_Reopen.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    print('TEMPLATE_BED59_SAVED '+json.dumps({
        'after': report['after'], 'backupSHA256': report['backupSHA256'],
        'savedFileSHA256': report.get('savedFileSHA256'),
        'alreadyApplied': report.get('alreadyApplied', False)}, ensure_ascii=False))
