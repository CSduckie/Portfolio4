"""File-only independent verification of OfficeRevision's real binary FBX.

No Blender, Unity, importers, or source scene mutations. Writes this QA report.
"""
from pathlib import Path
import collections
import hashlib
import importlib.util
import json
import math
import struct
import sys

sys.dont_write_bytecode = True
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT.parent
OUT = ROOT / 'UnityExport'
OLD = BASE / 'ViewfinderStyle_20261027/UnityExport'
PARSER = Path('E:/Portfolio4/Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py')
spec = importlib.util.spec_from_file_location('office_readonly_fbx', PARSER)
B = importlib.util.module_from_spec(spec)
spec.loader.exec_module(B)


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def maxerr(a, b):
    if isinstance(a, dict):
        return max((maxerr(a[k], b[k]) for k in a), default=0) if set(a) == set(b) else float('inf')
    if isinstance(a, (list, tuple)):
        return max((maxerr(x, y) for x, y in zip(a, b)), default=0) if len(a) == len(b) else float('inf')
    if isinstance(a, (int, float)):
        return abs(a - b)
    return 0 if a == b else float('inf')


def used_slots(fbx, model):
    result = set()
    for geometry in fbx.geometry[model]:
        layer = geometry.child('LayerElementMaterial')
        if layer:
            result.update(layer.child('Materials').values[0])
    return sorted(result)


def normalized_vertex_bag(data, rotation=False):
    # Compare per-material triangles independent of serialized loop order.
    vertices = np.asarray(data['vertices'], dtype=float)
    if rotation:
        vertices[:, (0, 2)] *= -1
    result = collections.Counter()
    for sm in data['submeshes']:
        triangles = np.asarray(sm['triangles'], dtype=int).reshape(-1, 3)
        for tri in triangles:
            points = tuple(sorted(tuple(round(float(v), 5) for v in vertices[i]) for i in tri))
            result[(sm['materialName'], points)] += 1
    return result


def main():
    layout = read(OUT / 'Room_Layout.json')
    animation = read(OUT / 'Furniture_Animations.json')
    source_qa = read(ROOT / 'QA/Export_QA.json')
    materials = read(OUT / 'Materials.json')
    palette = {r['name']: r for r in materials['materials']}
    slots = read(OUT / 'Renderer_MaterialSlots.json')['renderers']
    watch = [p for p in OUT.rglob('*') if p.is_file()]
    initial_hashes = {str(p): sha(p) for p in watch}
    checks, issues = [], []

    def check(name, passed, detail=None):
        checks.append({'check': name, 'passed': bool(passed), **({'detail': detail} if detail is not None else {})})
        if not passed:
            issues.append(name)

    check('Revision9 canonical shell dimensions and roof contract',
          layout['revision'] == 9 and layout['roofDefaultVisible'] is True and
          maxerr(layout['dimensionsUnity'], read(OLD / 'Room_Layout.json')['dimensionsUnity']) < 1e-6)
    check('Mirror functional integration and canonical migration remain unchanged',
          layout['mirrorIntegration'] == read(OLD / 'Room_Layout.json')['mirrorIntegration'] and
          layout['coordinateMigration'] == read(OLD / 'Room_Layout.json')['coordinateMigration'])
    check('All recorded frozen historical inputs are byte-identical',
          all(Path(p).is_file() and sha(Path(p)) == h for p, h in source_qa['frozenInputs'].items()),
          {'files': len(source_qa['frozenInputs'])})

    files = {p.relative_to(OUT).as_posix(): B.Fbx(p) for p in sorted((OUT / 'Models').glob('*.fbx'))}
    check('Eight primary model files: static, four furniture and three pickups', len(files) == 8, sorted(files))
    static = files[layout['staticModel']]
    rows = {r['sourceName']: r for r in layout['objects']}
    old_rows = {r['sourceName']: r for r in read(OLD / 'Room_Layout.json')['objects']}
    check('Actual static FBX paths exactly match manifest plus AssetRoot',
          set(static.paths) == {'AssetRoot'} | {r['exportPath'] for r in layout['objects']})
    check('Static FBX contains no animation', not static.animations())
    check('Removed static source names are explicitly and completely listed',
          sorted(set(old_rows) - set(rows)) == sorted(layout['removedSourceNames']))
    check('Original static hierarchy paths remain stable for retained names',
          all(old_rows[n]['exportPath'] == rows[n]['exportPath'] for n in set(old_rows) & set(rows)),
          source_qa.get('existingExportPathChanges', []))
    bounds_errors = []
    for row in layout['objects']:
        if row['type'] != 'MESH':
            continue
        actual = static.bounds([static.paths[row['exportPath']]])
        error = B.bounds_error(actual, row['boundsUnity'])
        if error > .0001:
            bounds_errors.append({'sourceName': row['sourceName'], 'errorMetres': error})
    check('Actual static mesh bounds agree with manifest within0.1mm', not bounds_errors, bounds_errors)
    forbidden = {'Adult_Pickup_mouse', 'Adult_Pickup_suitcase', 'Adult_Pickup_work_documents',
                 'Adult_Archive_Door_Left', 'Adult_Archive_Door_Right',
                 'Adult_WorkDesk_Drawer_Upper', 'Adult_WorkDesk_Drawer_Lower',
                 'Preview_ProjectionBook_Climb', 'Preview_ProjectionBook_Islands'}
    check('No independent moving/pickup/preview branch leaks into static FBX',
          not any(any(n.startswith('Preview_') or n in forbidden for n in path.split('/')) for path in static.paths))

    slot_errors, palette_errors, invalid_geometry = [], [], []
    slot_map = {(r['model'], r['exportPath']): r for r in slots}
    for model_name, fbx in files.items():
        for mid, node in fbx.models.items():
            if not fbx.geometry[mid]:
                continue
            path = fbx.path_of(mid)
            used = used_slots(fbx, mid)
            if any(i < 0 or i >= len(fbx.materials[mid]) for i in used):
                slot_errors.append([model_name, path, 'invalid material index'])
            if any(n not in palette for n in fbx.materials[mid]):
                palette_errors.append([model_name, path, fbx.materials[mid]])
            if not model_name.startswith('Models/Pickup_'):
                r = slot_map.get((model_name, path))
                if not r or r['materialSlots'] != fbx.materials[mid] or r['usedSlotIndices'] != used:
                    slot_errors.append([model_name, path, 'ordered slot manifest mismatch'])
            for g in fbx.geometry[mid]:
                verts = list(g.child('Vertices').values[0])
                indices = list(g.child('PolygonVertexIndex').values[0])
                if len(verts) % 3 or not all(math.isfinite(v) for v in verts) or any(not 0 <= (i if i >= 0 else -i - 1) < len(verts) // 3 for i in indices):
                    invalid_geometry.append([model_name, path])
    check('All real FBX meshes have finite vertices and valid topology', not invalid_geometry, invalid_geometry)
    check('All real FBX material slots resolve to current Adult palette', not palette_errors, palette_errors)
    check('Every static/moving renderer has correct ordered slot and used index mapping', not slot_errors, slot_errors)

    motion_rows = []
    for part in animation['parts']:
        fbx = files[part['model']]
        takes = fbx.animations()
        take_map = {r['name']: r for r in takes}
        expected_names = {part['openTake'], part['closeTake']}
        errors = []
        if set(take_map) != expected_names:
            errors.append('take names')
        expected_paths = {'AssetRoot', part['motionPath']} | {r['exportPath'] for r in part['objects']}
        if set(fbx.paths) != expected_paths:
            errors.append('hierarchy')
        for take in takes:
            if abs(take['durationSeconds'] - .625) > 1e-7 or abs(take['firstFrameZeroBased']) > 1e-7 or abs(take['lastFrameZeroBased'] - 15) > 1e-6 or not take['allCurvesHaveDeclaredRange']:
                errors.append(take['name'] + ':range')
            curves = take['varyingCurves']
            amount = part['motionAmountBlender'] * (180 / math.pi if part['kind'] == 'rotation' else 1)
            a, b = (0, amount) if take['name'] == part['openTake'] else (amount, 0)
            if len(curves) != 1:
                errors.append(take['name'] + ':varying curve count')
            else:
                c = curves[0]
                if c['modelPath'] != part['motionPath'] or c['axis'] != 'd|' + part['motionAxisBlender'] or c['property'] != ('Lcl Rotation' if part['kind'] == 'rotation' else 'Lcl Translation') or max(abs(c['first'] - a), abs(c['last'] - b)) > 1e-4:
                    errors.append(take['name'] + ':axis or endpoints')
        endpoint = B.motion_endpoint_check(fbx, part, take_map[part['openTake']]) if part['openTake'] in take_map else None
        if not endpoint or endpoint['worldOpenedMatrixMaximumError'] > .0001 or endpoint['worldTravelMaximumError'] > .0001 or not endpoint['openFirstFrameMatchesClosedModelMatrix']:
            errors.append('world endpoint / default closed bind')
        world = B.transform_points(fbx.all_points_unity(), B.unity_pose_matrix(part['closedTransformUnity']))
        bound_error = B.bounds_error(B.make_bounds(world.min(0), world.max(0)), part['closedBoundsUnity'])
        if bound_error > .0001:
            errors.append('closed placed bounds')
        motion_rows.append({'part': part['id'], 'errors': errors, 'takes': takes,
                            'worldEndpoint': endpoint, 'closedBoundsError': bound_error})
    check('Four furniture assets have eight genuine separate correctly hinged takes',
          len(motion_rows) == 4 and all(not r['errors'] for r in motion_rows), motion_rows)
    pair = animation['pairs'][0]
    check('Wardrobe paired doors preserve existing IDs and one-E pairing',
          pair['pairId'] == 'Adult_ArchivePair' and pair['labelZh'] == '衣柜' and
          set(pair['members']) == {'Adult_Archive_Door_Left', 'Adult_Archive_Door_Right'})

    frozen_case = BASE / 'SuitcaseConnected_20261027/UnityExport'
    frozen_mouse = BASE / 'MouseReference_20261027/UnityExport'
    check('Latest connected suitcase and mouse FBXs copied byte-identically',
          sha(OUT / 'Models/Pickup_suitcase.fbx') == sha(frozen_case / 'Models/Pickup_suitcase.fbx') and
          sha(OUT / 'Models/Pickup_mouse.fbx') == sha(frozen_mouse / 'Models/Pickup_mouse.fbx'))
    case = files['Models/Pickup_suitcase.fbx']
    cm = read(OUT / 'Suitcase_Packing.json')
    case_takes = case.animations()
    expected_case_names = {cm['lidAnimation']['openTake'], cm['lidAnimation']['closeTake'],
                           cm['handleAnimation']['retractTake'], cm['handleAnimation']['extendTake']}
    check('Copied suitcase has four actual separate handle/lid takes',
          len(case.models) == 15 and sum(bool(v) for v in case.geometry.values()) == 8 and
          {r['name'] for r in case_takes} == expected_case_names, case_takes)
    case_layout = next(r for r in layout['pickups'] if r['itemId'] == 'suitcase')
    check('Current suitcase actual envelope uses top-level fresh bounds, not inherited historical metadata',
          B.bounds_error(case.bounds(), cm['standingClosedBoundsPickupLocalUnity']) < .0001 and
          B.bounds_error(case.bounds(), case_layout['localBoundsUnity']) < .0001)
    check('Mouse keeps current five separated meshes and frozen material array',
          sum(bool(v) for v in files['Models/Pickup_mouse.fbx'].geometry.values()) == 5 and
          not files['Models/Pickup_mouse.fbx'].animations())

    floor = rows['Floor_OakPlanks']
    fid = static.paths[floor['exportPath']]
    floor_geometries = static.geometry[fid]
    uv_rows = []
    for g in floor_geometries:
        for layer in [n for n in g.children if n.name == 'LayerElementUV']:
            uv = np.asarray(layer.child('UV').values[0])
            uv_rows.append({'name': layer.child('Name').values[0], 'entries': len(uv) // 2,
                            'finite': bool(np.isfinite(uv).all()), 'range': float(np.ptp(uv))})
    check('Timber floor exports real nondegenerate finite UV coordinates',
          any(r['name'] == 'TimberGrain' and r['finite'] and r['range'] > .5 for r in uv_rows), uv_rows)
    old_static = B.Fbx(OLD / 'Models/AdultRoom_Static.fbx')
    old_floor = old_static.model_points_unity(old_static.paths[old_rows['Floor_OakPlanks']['exportPath']])
    new_floor = static.model_points_unity(fid)
    check('Original timber floor evaluated geometry and plank proportions stay unchanged',
          old_floor.shape == new_floor.shape and np.max(np.abs(old_floor - new_floor)) < .00002)
    redwoods = [palette['ADULT_Redwood_%02d' % i] for i in range(5)]
    texture_rows = []
    for mat in redwoods:
        path = OUT / mat['unityBaseColorTexture']
        data = path.read_bytes()
        is_png = data.startswith(b'\x89PNG\r\n\x1a\n')
        size = struct.unpack_from('>II', data, 16) if is_png else (0, 0)
        texture_rows.append({'material': mat['name'], 'path': str(path), 'png': is_png,
                             'dimensions': list(size), 'sha256': sha(path)})
    check('Five red timber albedo PNGs are packaged with usable dimensions',
          len({r['path'] for r in texture_rows}) == 5 and all(r['png'] and min(r['dimensions']) >= 128 for r in texture_rows), texture_rows)
    check('Redwood albedo uses white multiplier to avoid duplicate red tint',
          all(m['unityBaseColorWhenAlbedoTexture'] == [1, 1, 1, 1] and
              m['baseColorLinear'][0] > m['baseColorLinear'][1] > m['baseColorLinear'][2] for m in redwoods))

    notebook = read(OUT / 'NotebookVisuals/Notebook_Manifest.json')
    notebook_rows = []
    for row in notebook['entries']:
        new = read(OUT / 'NotebookVisuals' / row['meshFile'])
        old = read(BASE / 'NotebookPatch' / row['meshFile'])
        bounds = new['bounds']
        expected_vertices = np.asarray(old['vertices'], dtype=float)
        expected_vertices[:, (0, 2)] *= -1
        actual_vertices = np.asarray(new['vertices'], dtype=float)
        vertex_error = float(np.max(np.abs(expected_vertices - actual_vertices))) if expected_vertices.shape == actual_vertices.shape else float('inf')
        expected_normals = np.asarray(old['normals'], dtype=float)
        expected_normals[:, (0, 2)] *= -1
        actual_normals = np.asarray(new['normals'], dtype=float)
        normal_error = float(np.max(np.abs(expected_normals - actual_normals))) if expected_normals.shape == actual_normals.shape else float('inf')
        # Direct arrays are stable here. Tolerance comparison avoids a false
        # failure from equal vertices falling on opposite decimal-rounding sides.
        item = {'kind': row['kind'], 'sixSlots': len(new['submeshes']) == 6,
                'sameNamedSlotOrder': [r['materialName'] for r in old['submeshes']] == [r['materialName'] for r in new['submeshes']],
                'sameProxyContract': new['projectionProxy'] == old['projectionProxy'],
                'sameGameplayLocalTRS': new['expectedBookLocalScale'] == old['expectedBookLocalScale'] and new['expectedBookLocalPosition'] == old['expectedBookLocalPosition'],
                'sameEnvelope': maxerr(bounds, old['bounds']) < 1e-5,
                'allFacesRotated180WithOriginalMaterials': new['submeshes'] == old['submeshes'] and vertex_error < 1e-6,
                'normalsRotatedWithMesh': normal_error < 5e-5,
                'vertexMaximumErrorNormalizedUnits': vertex_error,
                'normalMaximumError': normal_error}
        notebook_rows.append(item)
    check('Notebook visuals rotate180 while six slots, projection proxies and gameplay TRS stay intact',
          len(notebook_rows) == 2 and all(all(v for k, v in r.items() if k not in ('kind', 'vertexMaximumErrorNormalizedUnits', 'normalMaximumError')) for r in notebook_rows), notebook_rows)

    relocation_errors = []
    pickup_map = {r['itemId']: r for r in layout['pickups']}
    expected_dy = {'book_climb': .08, 'book_islands': .08, 'mouse': .06, 'work_documents': .06, 'suitcase': 0}
    keys = ['book_climb', 'book_islands', 'mouse', 'work_documents', 'suitcase']
    for row, key in zip(layout['relocations'], keys):
        delta = row['incrementalDeltaFromRevision8Unity']
        if abs(delta['y'] - expected_dy[key]) > .0001 or abs(delta['x']) > .0001 or abs(delta['z']) > .0001:
            relocation_errors.append([key, 'unexpected relocation', delta])
        if key in pickup_map and maxerr(row['positionUnity'], pickup_map[key]['positionUnity']) > .0001:
            relocation_errors.append([key, 'pickup and relocation disagreement'])
        if key != 'suitcase' and not row['updateHomePosition']:
            relocation_errors.append([key, 'homePosition update missing'])
    check('Only authorized pickup/desk height changes with matching homePosition targets',
          len(layout['relocations']) == 5 and not relocation_errors, relocation_errors)
    check('Audit leaves all exported files untouched',
          initial_hashes == {str(p): sha(p) for p in watch})
    report = {'status': 'PASS' if not issues else 'FAIL', 'checks': checks, 'issues': issues,
              'primaryModelHashes': {name: f.hash for name, f in files.items()},
              'scope': 'Independent file-only actual FBX/JSON/PNG audit. Not a Unity import/playtest or furniture collision proof.'}
    (ROOT / 'QA/Independent_Export_QA.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps({'status': report['status'], 'checks': len(checks), 'issues': issues}, ensure_ascii=False))
    return report


if __name__ == '__main__':
    result = main()
    raise SystemExit(0 if result['status'] == 'PASS' else 1)
