"""One-time removal of the selected formula note; exports only static FBX/layout."""
import bpy
import hashlib
import json
from pathlib import Path
from mathutils import Matrix

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
OUT = BASE / 'UnityExport'
EVIDENCE = Path('E:/Portfolio4/Documentation/Verification/StudentFormulaNoteRemoval_20261023')
SOURCE = BASE / 'MirrorOfLife_StudentRoom.blend'
REMOVE = {
    'StudentV2_Board_Note_1', 'StudentV2_Board_Pin_1',
    'StudentV2_Board_FormulaTitle', 'StudentV2_Board_Formula_0',
    'StudentV2_Board_Formula_1', 'StudentV2_Board_Formula_2',
}

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def run():
    scene = bpy.context.scene
    assert Path(bpy.data.filepath).resolve() == SOURCE.resolve()
    assert (EVIDENCE / 'Before' / SOURCE.name).exists()
    assert len(scene.objects) == 1599
    old_names = set(scene.objects.keys())
    old_layout = json.loads((OUT / 'Room_Layout.json').read_text(encoding='utf-8'))
    old_records = {r['sourceName']: r for r in old_layout['objects']}
    assert REMOVE <= old_names and REMOVE <= old_records.keys()
    for name in REMOVE:
        obj = scene.objects[name]
        assert obj.parent.name == 'StudentV2_Noticeboard' and not obj.children
        assert old_records[name]['collider'] == 'none'
    unchanged_exports = {str(p.relative_to(OUT)): sha(p) for p in OUT.rglob('*')
                         if p.is_file() and p.name not in ('StudentRoom_Static.fbx', 'Room_Layout.json')}
    for name in sorted(REMOVE):
        bpy.data.objects.remove(scene.objects[name], do_unlink=True)
    assert old_names - set(scene.objects.keys()) == REMOVE
    assert len(scene.objects) == 1593

    ns = {'__name__': 'student_export_helpers'}
    exec(compile((BASE / '03_export_student_room.py').read_text(encoding='utf-8'),
                 '03_export_student_room.py', 'exec'), ns)
    H = ns['HELP']
    H['HELPERS']['enum_check']()
    previous_layer = bpy.context.window.view_layer
    bpy.context.window.view_layer = scene.view_layers['Complete_Room']
    visibility = {o: (o.hide_viewport, o.hide_get()) for o in scene.objects}
    layer_visibility = []
    def expose(layer):
        layer_visibility.append((layer, layer.exclude, layer.hide_viewport))
        layer.exclude = False
        layer.hide_viewport = False
        for child in layer.children:
            expose(child)
    expose(bpy.context.view_layer.layer_collection)
    try:
        for obj in scene.objects:
            obj.hide_viewport = False
            obj.hide_set(False)
        scene.frame_set(1)
        bpy.context.view_layer.update()
        roots = [o for o in scene.objects
                 if o.get('unity_independent_pickup') or o.get('student_independent_drawer')]
        excluded = {o for r in roots for o in [r, *r.children_recursive]}
        included = {o for o in scene.objects if o.type in {'MESH', 'EMPTY'}
                    and o not in excluded and not o.get('student_export_exclude')
                    and not o.name.startswith('Presentation_')}
        source_root = scene.objects['MOL_SharedRoom_Root']
        included.add(source_root)
        assert {o.name for o in included - {source_root}} == old_records.keys() - REMOVE
        scratch = ns['Scratch'](scene)
        try:
            root = scratch.empty('AssetRoot')
            copies = {source_root: root}
            for obj in sorted(included - {source_root}, key=lambda o: (H['source_depth'](o), o.name)):
                parent = obj.parent
                while parent is not None and parent not in copies:
                    parent = parent.parent
                local = parent.matrix_world.inverted() @ obj.matrix_world if parent else obj.matrix_world.copy()
                clone = scratch.clone(obj, copies.get(parent, root), local)
                copies[obj] = clone
                clone['source_object_name'] = obj.name
                assert H['relative_path'](clone, root) == old_records[obj.name]['exportPath'], obj.name
            scratch.export(OUT / 'Models' / 'StudentRoom_Static.fbx', False)
        finally:
            scratch.close()
    finally:
        for obj, (hidden, local_hidden) in visibility.items():
            obj.hide_viewport = hidden
            obj.hide_set(local_hidden)
        for layer, excluded, hidden in reversed(layer_visibility):
            layer.exclude = excluded
            layer.hide_viewport = hidden
        bpy.context.window.view_layer = previous_layer
        bpy.context.view_layer.update()

    layout = dict(old_layout)
    layout['objects'] = [r for r in old_layout['objects'] if r['sourceName'] not in REMOVE]
    (OUT / 'Room_Layout.json').write_text(json.dumps(layout, ensure_ascii=False, indent=2), encoding='utf-8')
    assert all(sha(OUT / name) == digest for name, digest in unchanged_exports.items())

    # A separate Before backup already exists; avoid Windows .blend1 rename conflicts.
    save_versions = bpy.context.preferences.filepaths.save_version
    try:
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
    finally:
        bpy.context.preferences.filepaths.save_version = save_versions
    handoff = {
        'sourceBlend': str(SOURCE), 'sourceSHA256': sha(SOURCE),
        'sceneObjects': len(scene.objects),
        'removedObjects': [old_records[n] for n in sorted(REMOVE)],
        'filesToCopy': [{'path': name, 'sha256': sha(OUT / name)}
                        for name in ('Models/StudentRoom_Static.fbx', 'Room_Layout.json')],
        'remainingLayoutRecordsUnchanged': True, 'allOtherExportsUnchanged': True,
        'remainingBoardObjects': sorted(o.name for o in scene.objects['StudentV2_Noticeboard'].children),
        'note': 'Delete only these six static meshes. Keep board, other notes, materials, all pickups, '
                'drawers, monitor feed, headphones, navy wall and current Unity lighting. '
                'Do not run full-room integration or copy a scene backup.',
    }
    (EVIDENCE / 'Export_Handoff.json').write_text(json.dumps(handoff, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps({'success': True, 'sourceSHA256': handoff['sourceSHA256'],
                      'sceneObjects': len(scene.objects), 'removed': sorted(REMOVE),
                      'filesToCopy': handoff['filesToCopy']}, ensure_ascii=False))

if __name__ == '__main__':
    run()
