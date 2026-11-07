"""Export the complete OfficeRevision package without touching frozen inputs.

Run ``run()`` only after the modeling modules have finished.  The live scene is
read for geometry; all FBX export/animation work occurs in disposable scenes.
This module writes only this revision directory, never Assets or old sources.
"""
import bpy
import copy
import hashlib
import json
import math
import shutil
import sys
from pathlib import Path
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
ROOT = BASE / 'OfficeRevision_20261028'
OUT = ROOT / 'UnityExport'
SOURCE = ROOT / 'MirrorOfLife_Adult_OfficeRevision.blend'
OLD = BASE / 'ViewfinderStyle_20261027/UnityExport'
MOUSE = BASE / 'MouseReference_20261027/UnityExport'
CASE = BASE / 'SuitcaseConnected_20261027/UnityExport'


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def write(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding='utf-8')


def helpers():
    ns = {'__name__': 'office_revision_export_helpers'}
    exec(compile((BASE / '06_export_room.py').read_text(encoding='utf-8'),
                 'adult_export_helpers', 'exec'), ns)
    return ns


def snapshot(scene):
    ns = {'__name__': 'office_revision_snapshot'}
    exec(compile((BASE / 'ViewfinderStyle_20261027/25_style_adult.py').read_text(encoding='utf-8'),
                 'snapshot_helpers', 'exec'), ns)
    return ns['snapshot'](scene)


def delta_matrix(a, b):
    return max(abs(a[i][j] - b[i][j]) for i in range(4) for j in range(4))


def material_slots(obj, path, model):
    return {'sourceName': obj.get('source_object_name', obj.name),
            'exportPath': path, 'model': model,
            'materialSlots': [m.name if m else None for m in obj.data.materials],
            'usedSlotIndices': sorted({p.material_index for p in obj.data.polygons})}


def frozen_inputs():
    dirs = [OLD, MOUSE, CASE, BASE / 'NotebookPatch']
    files = {str(p): sha(p) for d in dirs for p in d.rglob('*') if p.is_file()}
    p = BASE / 'SuitcaseConnected_20261027/MirrorOfLife_Adult_Connected.blend'
    files[str(p)] = sha(p)
    return files


def assert_source_contract(scene, before):
    after = snapshot(scene)
    errors = []
    # The fixed room shell and mirror retain their original geometry and pose.
    # Floor material slots may change to the explicitly requested red timber.
    protected = [n for n in before if n.startswith(('Wall_', 'Ceiling_', 'Mirror_', 'Floor_', 'Window_', 'Baseboard_', 'Room_Roof'))]
    for name in protected:
        b = before[name]
        a = after.get(name)
        if not a:
            errors.append(name + ': missing protected shell/mirror node')
            continue
        if a['parent'] != b['parent'] or a['type'] != b['type']:
            errors.append(name + ': hierarchy/type')
        if delta_matrix(a['world'], b['world']) > 2e-5:
            errors.append(name + ': shell/mirror pose')
        # The accepted red-timber revision adds the floor's missing UV layer;
        # its modeling report separately verifies unchanged vertices/topology.
        allow_floor_uv = name == 'Floor_OakPlanks'
        if allow_floor_uv:
            living = json.loads((ROOT / 'QA/Living_Changes.json').read_text(encoding='utf-8'))
            assert living.get('floorGeometryUnchanged') is True
            assert living.get('floorUVAdded') == 'TimberGrain'
            assert 'TimberGrain' in scene.objects[name].data.uv_layers
        if a.get('meshHash') != b.get('meshHash') and not allow_floor_uv:
            errors.append(name + ': shell/mirror mesh/UV')
    protected_roots = ['MOL_AdultRoom_Root', 'Adult_TemplateShell',
                       'Adult_Archive_Door_Left', 'Adult_Archive_Door_Right',
                       'Adult_WorkDesk_Drawer_Lower', 'Adult_WorkDesk_Drawer_Upper',
                       'Adult_Pickup_mouse', 'Adult_Pickup_work_documents',
                       'Adult_Pickup_suitcase']
    for name in protected_roots:
        if name not in before or name not in after:
            errors.append(name + ': missing required functional root')
            continue
        a, b = after[name], before[name]
        if a['parent'] != b['parent'] or a['type'] != b['type']:
            errors.append(name + ': functional hierarchy/type')
        # Mouse/doc positions may rise with the desk. No root rotation/scale change.
        aa, bb = Matrix(a['world']), Matrix(b['world'])
        if max(abs(aa[i][j] - bb[i][j]) for i in range(3) for j in range(3)) > 2e-5:
            errors.append(name + ': functional rotation/scale')
        if name not in ('Adult_Pickup_mouse', 'Adult_Pickup_work_documents') and delta_matrix(a['world'], b['world']) > 2e-5:
            errors.append(name + ': unrequested functional root movement')
    # Latest independent suitcase source must stay exact, including its rig.
    case = scene.objects['Adult_Pickup_suitcase']
    for o in [case, *case.children_recursive]:
        a, b = after[o.name], before[o.name]
        if any(a.get(k) != b.get(k) for k in ('type', 'parent', 'meshHash', 'slots', 'modifiers')) or delta_matrix(a['world'], b['world']) > 2e-6:
            errors.append(o.name + ': latest suitcase source changed')
    # Mouse geometry/hierarchy stays exact; its source may translate with desktop.
    mouse = scene.objects['Adult_Pickup_mouse']
    for o in [mouse, *mouse.children_recursive]:
        a, b = after[o.name], before[o.name]
        if any(a.get(k) != b.get(k) for k in ('type', 'parent', 'meshHash', 'slots', 'modifiers')):
            errors.append(o.name + ': frozen mouse mesh/hierarchy')
    assert not errors, errors
    return {'protectedShellNodes': len(protected), 'functionalRoots': protected_roots,
            'latestSuitcaseNodesExact': len(case.children_recursive) + 1,
            'latestMouseGeometryExact': len(mouse.children_recursive) + 1}


def export_static(scene, layout, ns, slots):
    H, Scratch = ns['H'], ns['Scratch']
    independent = [o for o in scene.objects if o.get('adult_motion') or o.get('adult_pickup')]
    excluded = {o for root in independent for o in [root, *root.children_recursive]}
    # Preview exclusions are branches, so newly parented preview children cannot leak.
    for root in scene.objects:
        if root.get('adult_export_exclude'):
            excluded.update([root, *root.children_recursive])
    included = {o for o in scene.objects if o.type in {'MESH', 'EMPTY'} and o not in excluded}
    root = scene.objects['MOL_AdultRoom_Root']
    included.add(root)
    cached = {o.name: ns['bounds']([o]) for o in included}
    scratch = Scratch(scene)
    layout['objects'] = []
    try:
        asset = scratch.empty('AssetRoot')
        copies = {root: asset}
        for obj in sorted(included - {root}, key=lambda o: (H['source_depth'](o), o.name)):
            parent = obj.parent
            while parent is not None and parent not in copies:
                parent = parent.parent
            local = parent.matrix_world.inverted() @ obj.matrix_world if parent else obj.matrix_world.copy()
            clone = scratch.clone(obj, copies.get(parent, asset), local)
            copies[obj] = clone
            clone['source_object_name'] = obj.name
            path = H['relative_path'](clone, asset)
            layout['objects'].append({'sourceName': obj.name, 'exportName': clone.name,
                'exportPath': path, 'type': obj.type, 'defaultVisible': True,
                'collider': ns['collision'](obj), 'boundsUnity': cached[obj.name],
                **ns['transform'](obj.matrix_world)})
            if clone.type == 'MESH':
                slots.append(material_slots(clone, path, layout['staticModel']))
        scratch.export(OUT / layout['staticModel'], False)
    finally:
        scratch.close()
    return cached


def export_moving(scene, ns, slots):
    H, Scratch = ns['H'], ns['Scratch']
    moving = sorted([o for o in scene.objects if o.get('adult_motion')], key=lambda o: o.name)
    names = {o.name for o in moving}
    assert names == {'Adult_Archive_Door_Left', 'Adult_Archive_Door_Right',
                     'Adult_WorkDesk_Drawer_Lower', 'Adult_WorkDesk_Drawer_Upper'}, names
    manifest = {'schemaVersion': 1, 'revision': 9, 'initialState': 'closed',
                'frameRate': 24, 'interactionAgeMask': 4, 'parts': [],
                'pairs': [{'pairId': 'Adult_ArchivePair',
                           'members': ['Adult_Archive_Door_Left', 'Adult_Archive_Door_Right'],
                           'labelZh': '衣柜', 'interaction': 'one E press toggles both doors'}]}
    for src in moving:
        axis = src['motion_axis']
        axis = 'XYZ'.index(axis.upper()) if isinstance(axis, str) else int(axis)
        rotating = src['motion_kind'] == 'rotation'
        path = 'rotation_euler' if rotating else 'location'
        amount = float(src['motion_amount'])
        closed = src.matrix_world.copy()
        delta = Matrix.Rotation(amount, 4, 'XYZ'[axis]) if rotating else Matrix.Translation(Vector([amount if i == axis else 0 for i in range(3)]))
        opened = closed @ delta
        model = 'Models/' + src.name + '.fbx'
        rec = {'id': src.name, 'sourceObject': src.name, 'model': model,
               'sourceRoot': 'AssetRoot', 'motionPath': 'AssetRoot/Motion',
               'openTake': src.name + '_Open', 'closeTake': src.name + '_Close',
               'openFrames': [0, 15], 'closeFrames': [0, 15],
               'exportedClipFramesZeroBased': [0, 15],
               'sourceNlaOpenFrames': [1, 16], 'sourceNlaCloseFrames': [33, 48],
               'durationSeconds': .625, 'pairId': str(src.get('pair_id', '')),
               'pairSide': str(src.get('pair_side', '')), 'interactionAgeMask': 4,
               'initialState': 'closed', 'kind': 'rotation' if rotating else 'translation',
               'motionAxisBlender': 'XYZ'[axis], 'motionAmountBlender': amount,
               'closedTransformUnity': ns['transform'](closed),
               'openedTransformUnity': ns['transform'](opened),
               'rotationAxisUnity': ns['xyz']((0, 1, 0)) if rotating else None,
               'angleDegreesUnity': -math.degrees(amount) if rotating else 0,
               'travelUnity': ns['xyz'](((opened.translation - closed.translation)[i] if not rotating else 0 for i in (0, 2, 1))),
               'travelLocalUnity': ns['xyz']((amount if axis == 0 and not rotating else 0,
                                             amount if axis == 2 and not rotating else 0,
                                             amount if axis == 1 and not rotating else 0)),
               'closedBoundsUnity': ns['bounds']([src, *src.children_recursive]),
               'labelZh': ('衣柜左门' if src.get('pair_side') == 'left' else '衣柜右门') if rotating else src.get('motion_label_zh', '书桌抽屉'),
               'objects': []}
        scratch = Scratch(scene)
        try:
            asset = scratch.empty('AssetRoot')
            motion = scratch.clone(src, asset, Matrix.Identity(4), 'Motion')
            motion.rotation_mode = 'XYZ'
            def branch(obj, parent):
                clone = scratch.clone(obj, parent)
                clone['source_object_name'] = obj.name
                export_path = H['relative_path'](clone, asset)
                rec['objects'].append({'sourceName': obj.name, 'exportPath': export_path,
                                       'type': obj.type, 'collider': ns['collision'](obj)})
                if clone.type == 'MESH':
                    slots.append(material_slots(clone, export_path, model))
                for child in obj.children:
                    branch(child, clone)
            for child in src.children:
                branch(child, motion)
            anim = motion.animation_data_create()
            for kind in ('Open', 'Close'):
                anim.action = None
                motion.location = (0, 0, 0)
                motion.rotation_euler = (0, 0, 0)
                for frame in range(1, 17):
                    t = (frame - 1) / 15
                    value = t * t * (3 - 2 * t)
                    getattr(motion, path)[axis] = amount * (value if kind == 'Open' else 1 - value)
                    motion.keyframe_insert(data_path=path, index=axis, frame=frame)
                action = anim.action
                scratch.actions.append(action)
                action.name = '__Export_' + src.name + '_' + kind
                for fc in H['HELPERS']['action_curves'](action):
                    for key in fc.keyframe_points:
                        key.interpolation = 'LINEAR'
                slot = anim.action_slot
                anim.action = None
                track = anim.nla_tracks.new()
                track.name = src.name + '_' + kind
                strip = track.strips.new(track.name, 1 if kind == 'Open' else 33, action)
                strip.action_slot = slot
                strip.name = track.name
                strip.blend_type = 'REPLACE'
                strip.extrapolation = 'NOTHING'
            scratch.scene.frame_end = 48
            scratch.export(OUT / model, True)
        finally:
            scratch.close()
        manifest['parts'].append(rec)
    return manifest


def export_notebooks(scene, ns):
    notebook_out = OUT / 'NotebookVisuals'
    notebook_out.mkdir(exist_ok=True)
    # This existing authoring helper converts source metres to the established
    # Book-local space and keeps the original six material slots and proxies.
    helper = {'__name__': 'notebook_visual_export_helpers'}
    if str(BASE) not in sys.path:
        sys.path.insert(0, str(BASE))
    exec(compile((BASE / '12_notebook_visuals.py').read_text(encoding='utf-8'),
                 'notebook_helpers', 'exec'), helper)
    helper['OUT'] = notebook_out
    entries = []
    for kind in ('Climb', 'Islands'):
        obj = scene.objects['Preview_ProjectionBook_' + kind]
        assert len(obj.data.materials) == 6, obj.name
        entry = helper['write_unity_mesh'](obj, kind)
        entry['worldBoundsUnity'] = ns['bounds']([obj])
        entry['sourceObject'] = obj.name
        entry['sourceWorldTransform'] = ns['transform'](obj.matrix_world)
        entry['visualChange'] = 'Notebook cover and print rotated 180 degrees inside the original Book-local envelope. Functional Book and ProjectionShape transforms remain unchanged.'
        scratch = ns['Scratch'](scene)
        try:
            asset = scratch.empty('AssetRoot')
            scratch.clone(obj, asset, Matrix.Identity(4), 'Notebook')
            scratch.export(notebook_out / ('Notebook_' + kind + '.fbx'), False)
        finally:
            scratch.close()
        entry['previewFbx'] = 'Notebook_' + kind + '.fbx'
        entries.append(entry)
    manifest = {'patchVersion': 2, 'baseRoomRevision': 9,
                'patchId': 'paper-notebooks-seated-facing-20261028', 'entries': entries,
                'targetScene': 'Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity',
                'authoritativeMeshFormat': 'Climb_Mesh.json and Islands_Mesh.json are normalized Unity Book-local XYZ; FBX files are metre-scale authoring previews only.',
                'integration': 'Replace only the two Book visual meshes and their six ordered material slots. Preserve Book identities, local TRS, collider and renderless original ProjectionShape proxies. Use Room_Layout relocation targets to raise both functional root/homePosition with the desk. Do not rotate the gameplay root.'}
    write(notebook_out / 'Notebook_Manifest.json', manifest)
    return manifest


def textures_and_materials(scene, ns):
    materials = sorted({m for o in scene.objects if o.type == 'MESH' for m in o.data.materials if m}, key=lambda m: m.name)
    records = []
    textures = {}
    texture_dir = OUT / 'Textures'
    for mat in materials:
        rec = ns['material_record'](mat)
        rec['textureBindings'] = []
        for node in mat.node_tree.nodes if mat.node_tree else []:
            if node.type != 'TEX_IMAGE' or node.image is None:
                continue
            img = node.image
            if img.name not in textures:
                source = Path(bpy.path.abspath(img.filepath)) if img.filepath else None
                suffix = source.suffix if source and source.suffix else '.png'
                safe_name = ''.join(c if c.isalnum() or c in '-_.' else '_' for c in img.name)
                if not Path(safe_name).suffix:
                    safe_name += suffix
                texture_dir.mkdir(exist_ok=True)
                target = texture_dir / safe_name
                if source and source.is_file():
                    if source.resolve() != target.resolve():
                        shutil.copy2(source, target)
                elif img.packed_file:
                    target.write_bytes(img.packed_file.data)
                else:
                    raise AssertionError('Texture must be saved or packed before export: ' + img.name)
                textures[img.name] = {'imageName': img.name,
                                      'relativePath': target.relative_to(OUT).as_posix(),
                                      'sha256': sha(target), 'colorSpace': img.colorspace_settings.name}
            rec['textureBindings'].append({**textures[img.name], 'nodeName': node.name,
                                           'extension': node.extension,
                                           'interpolation': node.interpolation,
                                           'vectorInputLinked': bool(node.inputs['Vector'].is_linked)})
        if mat.name.startswith('ADULT_Redwood_') and rec['textureBindings']:
            rec['unityBaseColorWhenAlbedoTexture'] = [1, 1, 1, 1]
            rec['unityBaseColorTexture'] = rec['textureBindings'][0]['relativePath']
            rec['textureUsage'] = 'The albedo already includes deep red timber tint. Use white material Base Color multiplier, sRGB texture import, existing TimberGrain UV0, Repeat and bilinear/trilinear filtering; do not multiply by the flat fallback tint again.'
        records.append(rec)
    return {'schemaVersion': 1, 'revision': 9, 'scope': 'Adult-only scene instances',
            'materials': records, 'textures': list(textures.values()),
            'policy': 'Use ordered Renderer_MaterialSlots, not global material array indices. Do not recolor materials shared with other levels. Import packaged texture bindings and preserve UVs; source shader node networks are not automatically reproduced by FBX.'}


def run():
    scene = bpy.context.scene
    assert scene.name == 'MOL_AdultOffice'
    assert int(scene.get('adult_room_version', 0)) >= 9, 'Apply revision modeling before export'
    assert Path(bpy.data.filepath).resolve() == SOURCE.resolve(), bpy.data.filepath
    assert not bpy.app.is_job_running('RENDER')
    assert not (ROOT / 'QA/Export_QA.json').exists(), 'Final export already verified; preserve frozen output'
    before = json.loads((ROOT / 'QA/Before.json').read_text(encoding='utf-8'))
    frozen = frozen_inputs()
    old_frame, old_sub = scene.frame_current, scene.frame_subframe
    hidden = {o.name: (o.hide_get(), o.hide_viewport) for o in scene.objects}
    ns = helpers()
    ns['H']['HELPERS']['enum_check']()
    scene.frame_set(1)
    for obj in scene.objects:
        obj.hide_viewport = False
        obj.hide_set(False)
    bpy.context.view_layer.update()
    source_before_export = snapshot(scene)
    source_contract = assert_source_contract(scene, before)
    old_layout = json.loads((OLD / 'Room_Layout.json').read_text(encoding='utf-8'))
    layout = copy.deepcopy(old_layout)
    layout.update({'revision': 9, 'layoutRevision': 'adult-office-living-20261028',
                   'sourceBlend': str(SOURCE), 'sourceScene': scene.name,
                   'sourceObjectCount': len(scene.objects),
                   'roofDefaultVisible': True,
                   'integrationBaselinePolicy': 'Incremental update to the existing canonical Level03 room. Do not reapply historical coordinate migration. Keep current functional roots, scripts, collider identities, camera and all 2D content.',
                   'protectedRootPolicy': 'Keep original root identities, rotations and scales; only authorized desktop pickup/root homePositions change according to relocation records. Preserve latest suitcase runtime calibration and existing game logic.'})
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / 'Models').mkdir(exist_ok=True)
    slots = []
    try:
        cached = export_static(scene, layout, ns, slots)
        animation = export_moving(scene, ns, slots)
        # Copy accepted independent visuals exactly; avoid regressing suitcase rig.
        copied = {}
        for source, target in [(MOUSE / 'Models/Pickup_mouse.fbx', OUT / 'Models/Pickup_mouse.fbx'),
                               (MOUSE / 'Mouse_Patch.json', OUT / 'Mouse_Patch.json'),
                               (CASE / 'Models/Pickup_suitcase.fbx', OUT / 'Models/Pickup_suitcase.fbx'),
                               (CASE / 'Suitcase_Packing.json', OUT / 'Suitcase_Packing.json'),
                               (OLD / 'Models/Pickup_work_documents.fbx', OUT / 'Models/Pickup_work_documents.fbx')]:
            shutil.copy2(source, target)
            assert sha(source) == sha(target)
            copied[target.relative_to(OUT).as_posix()] = {'source': str(source), 'sha256': sha(target)}
        positions = json.loads(scene['adult_functional_positions'])
        layout['pickups'] = []
        old_pickups = {r['itemId']: r for r in old_layout['pickups']}
        for src in sorted([o for o in scene.objects if o.get('adult_pickup')], key=lambda o: o.name):
            item = src['adult_pickup']
            rec = copy.deepcopy(old_pickups[item])
            rec.update(ns['transform'](src.matrix_world))
            rec['localBoundsUnity'] = ns['bounds']([src, *src.children_recursive], src.matrix_world.inverted())
            rec['preserveCurrentRuntime'] = True
            positions[item] = rec['positionUnity']
            layout['pickups'].append(rec)
        for row, key in zip(layout['relocations'], ['book_climb', 'book_islands', 'mouse', 'work_documents', 'suitcase']):
            oldpos = copy.deepcopy(row['positionUnity'])
            row['previousRevision8PositionUnity'] = oldpos
            row['positionUnity'] = positions[key]
            row['incrementalDeltaFromRevision8Unity'] = {a: positions[key][a] - oldpos[a] for a in 'xyz'}
            row['updateHomePosition'] = key != 'suitcase'
            row['rotationPolicy'] = 'Preserve current canonical functional root rotation and scale. Notebook orientation is corrected inside its visual mesh, not by rotating gameplay roots.'
            row.pop('incrementalDeltaFromRevision5Unity', None)
        for surf in layout['supportSurfaces']:
            b = cached.get(surf['sourceName'])
            if b:
                lo, hi = b['minimumUnity'], b['maximumUnity']
                surf.update({'topY': hi['y'], 'xMin': lo['x'], 'xMax': hi['x'], 'zMin': lo['z'], 'zMax': hi['z']})
        # New writing return tops can be picked up by declared support tag.
        known = {r['sourceName'] for r in layout['supportSurfaces']}
        for obj in scene.objects:
            if obj.type == 'MESH' and obj.get('office_support_surface') and obj.name not in known:
                b = cached[obj.name]; lo, hi = b['minimumUnity'], b['maximumUnity']
                layout['supportSurfaces'].append({'id': str(obj['office_support_surface']), 'sourceName': obj.name,
                    'topY': hi['y'], 'xMin': lo['x'], 'xMax': hi['x'], 'zMin': lo['z'], 'zMax': hi['z']})
        notebook_manifest = export_notebooks(scene, ns)
        layout['notebookPatch'] = {'manifest': 'NotebookVisuals/Notebook_Manifest.json',
                                   'useNewNormalizedMeshes': True, 'preserveSixMaterialSlots': True,
                                   'preserveProjectionShapeAndGameplayTRS': True,
                                   'placementFromRelocations': True}
        layout['bookPolicy'] = notebook_manifest['integration']
        layout['independentVisualContracts'] = {
            'mouse': {'manifest': 'Mouse_Patch.json', 'copiedModelByteIdentical': True,
                      'placementAuthority': 'Room_Layout pickups/relocations; copied patch position is historical'},
            'suitcase': {'manifest': 'Suitcase_Packing.json', 'copiedModelByteIdentical': True,
                         'preserveImportedEndpointsAndContentsTargetCorrection': True,
                         'positionUnchanged': True}}
        oldmap = {r['sourceName']: r for r in old_layout['objects']}
        newmap = {r['sourceName']: r for r in layout['objects']}
        removed, added = sorted(set(oldmap) - set(newmap)), sorted(set(newmap) - set(oldmap))
        changed = [n for n in sorted(set(newmap) & set(oldmap)) if
                   newmap[n].get('boundsUnity') != oldmap[n].get('boundsUnity') or
                   delta_matrix(newmap[n]['worldMatrixBlender'], oldmap[n]['worldMatrixBlender']) > 1e-6]
        layout['previousRevisionChange'] = layout.get('currentRevisionChange')
        layout['currentRevisionChange'] = {'baseRevision': 8, 'report': '../QA/Export_QA.json',
            'changedFiles': ['Models/AdultRoom_Static.fbx', 'Room_Layout.json', 'Materials.json',
                             'Furniture_Animations.json', 'NotebookVisuals/*'],
            'removedSourceNames': removed, 'newSourceNames': added, 'changedStaticSourceNames': changed,
            'removedObjectPolicy': 'Retire only listed obsolete visual nodes. Preserve all functional roots and current runtime components.',
            'functionalPolicy': layout['protectedRootPolicy']}
        layout['removedSourceNames'] = removed
        layout['materialScope'] = 'Adult-only; preserve packaged UVs and ordered material slots'
        if 'templateInheritance' in layout:
            layout['templateInheritance']['preserveMeshUvModifiersMaterials'] = False
            layout['templateInheritance']['revision9Exception'] = 'Room shell/mirror geometry and transforms retained. Floor uses Adult-scoped red timber materials/textures. Office furniture and contents explicitly revised.'
        materials = textures_and_materials(scene, ns)
        write(OUT / 'Room_Layout.json', layout)
        write(OUT / 'Furniture_Animations.json', animation)
        write(OUT / 'Materials.json', materials)
        write(ROOT / 'Renderer_MaterialSlots.json', {'renderers': slots,
            'note': 'Ordered slots are per-renderer. The global material array is a name palette, not a slot order. Independent mouse/suitcase retain the frozen patch renderer contracts. NotebookVisuals has six named slots in its JSON.'})
        write(OUT / 'Renderer_MaterialSlots.json', {'renderers': slots})
        write(ROOT / 'Geometry_Changes.json', {'removedSourceNames': removed, 'newSourceNames': added,
            'changed': [{'sourceName': n, 'previousBoundsUnity': oldmap[n]['boundsUnity'],
                         'boundsUnity': newmap[n]['boundsUnity'], 'exportPath': newmap[n]['exportPath']} for n in changed]})
        after_export = snapshot(scene)
        assert after_export == source_before_export, 'Exporter altered source geometry/hierarchy/transforms'
        assert all(sha(p) == h for p, h in frozen.items()), 'A frozen input changed during export'
        path_changes = [{'sourceName': n, 'previousExportPath': oldmap[n]['exportPath'],
                         'exportPath': newmap[n]['exportPath']} for n in sorted(set(newmap) & set(oldmap))
                        if oldmap[n]['exportPath'] != newmap[n]['exportPath']]
        report = {'status': 'PASS', 'revision': 9, 'sourceContract': source_contract,
                  'staticNodes': len(layout['objects']), 'staticMeshes': sum(r['type'] == 'MESH' for r in layout['objects']),
                  'movingParts': len(animation['parts']), 'independentFurnitureClips': len(animation['parts']) * 2,
                  'copiedLatestVisualFiles': copied, 'notebooks': [e['kind'] for e in notebook_manifest['entries']],
                  'sourceUnaffectedByExport': True, 'frozenInputs': frozen,
                  'removedSourceNames': removed, 'newSourceNames': added,
                  'existingExportPathChanges': path_changes,
                  'materials': len(materials['materials']), 'textures': materials['textures'],
                  'files': {p.relative_to(OUT).as_posix(): sha(p) for p in OUT.rglob('*') if p.is_file()},
                  'unityIntegrationAndPlayVerification': 'Pending; this is a Blender source/export verification only'}
        write(ROOT / 'QA/Export_QA.json', report)
    finally:
        for name, (hidden_get, hidden_viewport) in hidden.items():
            obj = scene.objects.get(name)
            if obj:
                obj.hide_viewport = hidden_viewport
                obj.hide_set(hidden_get)
        scene.frame_set(old_frame, subframe=old_sub)
        bpy.context.view_layer.update()
    # Save only this new full source, never a historical .blend.
    scene.frame_set(1)
    scene.objects[scene.get('adult_roof_name', 'Room_Roof_Optional')].hide_set(True)
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
    print(json.dumps({'status': 'PASS', 'folder': str(OUT), 'source': str(SOURCE),
                      'staticNodes': report['staticNodes'], 'movingParts': 4,
                      'furnitureClips': 8, 'latestMouseAndSuitcaseCopiedExactly': True,
                      'removedStaticNodes': len(report['removedSourceNames']),
                      'newStaticNodes': len(report['newSourceNames'])}, ensure_ascii=False))
    return report


if __name__ == '__main__':
    run()
