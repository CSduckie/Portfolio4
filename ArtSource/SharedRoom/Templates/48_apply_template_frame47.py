"""Apply the approved frame-47 parity to the template in background Blender."""
import bpy
import hashlib
import json
import shutil
from pathlib import Path

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom')
MAIN = BASE/'Templates/MirrorOfLife_RoomTemplate.blend'
BACKUP = BASE/'Templates/MirrorOfLife_RoomTemplate_PreFrame47.blend'
OUT = Path('E:/Portfolio4/Documentation/Verification/ChildhoodRefinement_20261022/BedPSMirror_Final/Template_Frame47.json')
assert Path(bpy.data.filepath).resolve() == MAIN.resolve()
assert bpy.context.scene.name == 'MOL_VillaBedroom'
helpers = {'__name__': 'template_frame47_helpers'}
source = BASE/'47_mirror_frame_standard.py'
exec(compile(source.read_text(encoding='utf-8'), str(source), 'exec'), helpers)
scene = bpy.context.scene
bpy.context.view_layer.update()
floor_top = helpers['_bounds']([scene.objects['Floor_OakPlanks']])['max'][2]
assert abs(floor_top-.015) < .00001, floor_top
target_center = floor_top+2.0
mirror_names = {obj.name for obj in helpers['_tree'](scene.objects['Mirror_WallMount'])}

def other_geometry_hash():
    values = {}
    for obj in sorted(scene.objects, key=lambda o:o.name):
        if obj.name in mirror_names:
            continue
        values[obj.name] = {'matrix': [list(row) for row in obj.matrix_world],
                            'hideRender': obj.hide_render, 'hideViewport': obj.hide_get(),
                            'vertices': [list(v.co) for v in obj.data.vertices] if obj.type=='MESH' else [],
                            'materialNames': [m.name if m else None for m in obj.data.materials] if obj.type=='MESH' else []}
    return hashlib.sha256(json.dumps(values, sort_keys=True).encode('utf-8')).hexdigest()

original_file_hash = hashlib.sha256(MAIN.read_bytes()).hexdigest()
if not BACKUP.exists():
    shutil.copy2(MAIN, BACKUP)
backup_hash = hashlib.sha256(BACKUP.read_bytes()).hexdigest()
assert backup_hash == '74c5ee051930887184132fb4c2daefe02e0dcbff54fd1f17ea47846232b125c8'
other_before = other_geometry_hash()
report = helpers['run'](apply=True, center_height=target_center)
assert other_geometry_hash() == other_before, 'Unrelated template geometry changed.'
after = helpers['audit']()
frame = after['oakFrameBounds']
surface = after['surfaceBounds']
assert abs(frame['min'][2]-floor_top) < .00001
assert abs(frame['max'][2]-(floor_top+4.0)) < .00001
assert abs(surface['min'][2]-(floor_top+.15)) < .00001
assert abs(surface['max'][2]-(floor_top+3.85)) < .00001
assert abs(surface['center'][2]-target_center) < .00001
report.update(success=True, finishedFloorTop=floor_top,
              installationCenterAboveFinishedFloor=2.0, targetCenterHeight=target_center,
              backup=str(BACKUP), backupSHA256=backup_hash,
              beforeFileSHA256=original_file_hash, unrelatedGeometrySHA256=other_before,
              unrelatedGeometryUnchanged=True, objectCount=len(scene.objects), saved=True)
helpers['_write_text']('MOL_TemplateFrame47_Final', report)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(MAIN))
assert hashlib.sha256(BACKUP.read_bytes()).hexdigest() == backup_hash
report['savedFileSHA256'] = hashlib.sha256(MAIN.read_bytes()).hexdigest()
OUT.parent.mkdir(parents=True, exist_ok=True)
OUT.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
print('TEMPLATE_FRAME47_SAVED '+json.dumps({
    'finishedFloorTop': floor_top, 'mirrorBounds': surface, 'frameBounds': frame,
    'backupSHA256': backup_hash, 'savedFileSHA256': report['savedFileSHA256'],
    'unrelatedGeometryUnchanged': True, 'report': str(OUT)}, ensure_ascii=False))
