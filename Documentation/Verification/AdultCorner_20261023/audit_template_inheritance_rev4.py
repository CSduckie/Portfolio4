"""Prepare-only Adult template revision4 inheritance QA; never opens Blender/Unity.

Run after the owner freezes revision4 exports and supplies Template_Rebase_Report.
The observed owner report revision4 schema is adapted explicitly below. Missing
evidence fails closed. --source-only checks the rebase report and canonical
template evidence without opening or reading any export FBX/manifest.

Normalized contract:
  qaSchema: AdultTemplateRebaseQA1
  templateFile, templateSHA256
  objects: [{sourceName, finalName, before, after}, ...]
  each state: matrixWorldBlender (4x4), boundsBlender ({min,max}), and either
    meshSHA256 / uvSHA256 / modifiersSHA256 / materialsSHA256, or
    dataSHA256 plus dataHashCovers=[mesh,uv,modifiers,materials].

All94 template room meshes are required, INCLUDING Bed_Main. Mirror_Surface is
source preview only; the other93 must appear exactly once in the static export.
Bed/Chair/17 desk parts may be rigidly restaged. The remaining75 use the exact
common shell transform M=Rz90 + (-.45,3.73675,-.015). Desk parts share one delta.
Only verification files in this new evidence directory can be written.
"""
from pathlib import Path
import argparse
import hashlib
import importlib.util
import json
import re
import numpy as np

OUT = Path(__file__).resolve().parent
WORKSPACE = OUT.parents[2]
TEMPLATE = WORKSPACE / 'ArtSource/SharedRoom/Templates/MirrorOfLife_RoomTemplate.blend'
TEMPLATE_SHA = '52d008545f2f9633fc2a80e4646858c7401cbe47549df72b1c48e95733363114'
INVENTORY = WORKSPACE / 'Documentation/Verification/StudentRoom_20261022/Template_Objects.json'
M = np.array([[0., -1., 0., -.45], [1., 0., 0., 3.73675],
              [0., 0., 1., -.015], [0., 0., 0., 1.]])
EPS = 1e-4
HEX64 = re.compile(r'^[0-9a-fA-F]{64}$')
HASH_FIELDS = ('meshSHA256', 'uvSHA256', 'modifiersSHA256', 'materialsSHA256')


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def normalize_owner_report(report):
    """Exact field mapping from the observed Template_Rebase_Report.json."""
    assert report['revision'] == 4 and isinstance(report['layoutRevision'], str) and report['layoutRevision']
    assert report['templateMeshCount'] == 94 and report['templateExportedMeshCount'] == 93
    assert report['templateUnchanged'] is True
    assert np.max(np.abs(matrix(report['templateToBlenderWorld'])-M)) < EPS
    records = []
    for obj in report['objects']:
        record = {'sourceName': obj['sourceName'], 'finalName': obj['finalName'], 'exported': obj['exported']}
        for phase in ('before', 'after'):
            state = obj[phase]; hashes = state['hashes']
            record[phase] = {'matrixWorldBlender': state['matrixWorld'], 'boundsBlender': state['bounds'],
                             'meshSHA256': hashes['meshSHA256'], 'uvSHA256': hashes['uvSHA256'],
                             'modifiersSHA256': hashes['modifierSHA256'], 'materialsSHA256': hashes['materialSHA256'],
                             'dataSHA256': hashes['dataSHA256']}
        records.append(record)
    assert len(records) == 94 and sum(o['exported'] is True for o in records) == 93
    return {'templateFile': report['templateFile'], 'templateSHA256': report['templateSHA256'],
            'sourceBlend': report['sourceBlend'], 'objects': records}


def matrix(value):
    value = np.asarray(value, dtype=float)
    assert value.shape == (4, 4) and np.all(np.isfinite(value))
    assert np.max(np.abs(value[3] - [0., 0., 0., 1.])) < 1e-6
    assert abs(np.linalg.det(value[:3, :3])) > 1e-9
    return value


def limits(value):
    lo, hi = np.asarray(value['min'], dtype=float), np.asarray(value['max'], dtype=float)
    assert lo.shape == hi.shape == (3,)
    assert np.all(np.isfinite(lo)) and np.all(np.isfinite(hi)) and np.all(hi >= lo)
    return lo, hi


def transformed_bounds(bounds, pose):
    lo, hi = limits(bounds)
    corners = np.array([[x, y, z] for x in [lo[0], hi[0]]
                        for y in [lo[1], hi[1]] for z in [lo[2], hi[2]]])
    points = corners @ pose[:3, :3].T + pose[:3, 3]
    return points.min(axis=0), points.max(axis=0)


def inherited_data_equal(before, after):
    if all(k in before and k in after for k in HASH_FIELDS):
        for k in HASH_FIELDS:
            assert HEX64.fullmatch(before[k]) and HEX64.fullmatch(after[k]), k
        return all(before[k].lower() == after[k].lower() for k in HASH_FIELDS)
    required = {'mesh', 'uv', 'modifiers', 'materials'}
    assert required <= set(before.get('dataHashCovers', [])), 'Before data hash does not cover all required data'
    assert required <= set(after.get('dataHashCovers', [])), 'After data hash does not cover all required data'
    assert HEX64.fullmatch(before.get('dataSHA256', '')) and HEX64.fullmatch(after.get('dataSHA256', ''))
    return before['dataSHA256'].lower() == after['dataSHA256'].lower()


def verify_inheritance(normalized, layout=None, static_fbx=None):
    assert (layout is None) == (static_fbx is None), 'Supply both actual export inputs or neither'
    with_export = layout is not None
    inventory = json.loads(INVENTORY.read_text(encoding='utf8'))
    original = {o['name']: o for o in inventory if o['type'] == 'MESH' and o['name'] != 'Presentation_Ground'}
    assert len(original) == 94 and 'Bed_Main' in original and 'Mirror_Surface' in original
    assert normalized['templateSHA256'].lower() == TEMPLATE_SHA
    assert Path(normalized['templateFile']).resolve() == TEMPLATE.resolve()
    assert sha(TEMPLATE) == TEMPLATE_SHA, 'Canonical template changed since saved baseline'
    records = normalized['objects']
    records = list(records.values()) if isinstance(records, dict) else records
    by_source = {r['sourceName']: r for r in records}
    assert len(by_source) == len(records), 'Duplicate inheritance records'
    missing = sorted(set(original) - set(by_source))
    assert not missing, 'Missing template inheritance: ' + repr(missing)
    by_final = {r['finalName']: r for r in records if r['sourceName'] in original}
    assert len(by_final) == 94, 'Multiple inherited meshes renamed to the same object'
    layout_by_source = {}
    for item in (layout['objects'] if with_export else []):
        layout_by_source.setdefault(item['sourceName'], []).append(item)

    fresh_inventory_path = WORKSPACE/'Documentation/Verification/AdultTemplate_20261023/Template_Inventory.json'
    fresh = json.loads(fresh_inventory_path.read_text(encoding='utf8'))
    assert fresh['sha256'] == TEMPLATE_SHA and Path(fresh['source']).resolve() == TEMPLATE.resolve()
    fresh_objects = {o['name']: o for o in fresh['objects']}
    assert set(original) == {o['name'] for o in fresh['objects'] if o['type'] == 'MESH' and o['name'] != 'Presentation_Ground'}

    rows, issues, desk_deltas = [], [], []
    expected_exported = set(original) - {'Mirror_Surface'}
    for source_name in sorted(original):
        record = by_source[source_name]
        before, after = record['before'], record['after']
        bmat, amat = matrix(before['matrixWorldBlender']), matrix(after['matrixWorldBlender'])
        blo, bhi = limits(before['boundsBlender'])
        alo, ahi = limits(after['boundsBlender'])
        reference = original[source_name]
        original_bounds_error = max(np.max(np.abs(blo-reference['min'])), np.max(np.abs(bhi-reference['max'])))
        data_equal = inherited_data_equal(before, after)
        combined_hash_equal = before['dataSHA256'] == after['dataSHA256'] and bool(HEX64.fullmatch(before['dataSHA256']))
        fresh_before = fresh_objects[source_name]
        fresh_before_error = max(float(np.max(np.abs(bmat-matrix(fresh_before['matrix'])))),
                                 float(np.max(np.abs(blo-fresh_before['bounds']['min']))),
                                 float(np.max(np.abs(bhi-fresh_before['bounds']['max']))))
        furniture = source_name in ('Bed_Main', 'Chair_Desk') or source_name.startswith('WritingDesk_')
        delta = amat @ np.linalg.inv(M @ bmat)
        orthogonal_error = float(np.max(np.abs(delta[:3, :3].T @ delta[:3, :3] - np.eye(3))))
        rigid = bool(orthogonal_error < EPS and abs(np.linalg.det(delta[:3, :3])-1.) < EPS)
        transform_error = float(np.max(np.abs(amat-M@bmat)))
        if source_name.startswith('WritingDesk_'):
            desk_deltas.append(delta)
        if not data_equal or not combined_hash_equal:
            issues.append(source_name + ': inherited mesh/UV/modifier/material data changed')
        if fresh_before_error > EPS:
            issues.append(source_name + ': before state differs from the independently captured template inventory')
        if original_bounds_error > EPS:
            issues.append(source_name + ': before bounds differ from canonical saved inventory')
        if not (rigid if furniture else transform_error < EPS):
            issues.append(source_name + ': unauthorized scale/shear or noncommon shell transform')
        if not furniture:
            expected_lo, expected_hi = transformed_bounds(before['boundsBlender'], M)
            if max(np.max(np.abs(expected_lo-alo)), np.max(np.abs(expected_hi-ahi))) > EPS:
                issues.append(source_name + ': reported shell bounds differ from M times original bounds')
        exported = layout_by_source.get(record['finalName'], [])
        fbx_error = None
        if record['exported'] is not (source_name in expected_exported):
            issues.append(source_name + ': source report export policy differs from required93 mesh subset')
        if with_export and source_name in expected_exported:
            if len(exported) != 1 or exported[0].get('type') != 'MESH':
                issues.append(source_name + ': expected exactly one inherited static mesh')
            else:
                path = exported[0]['exportPath']
                if path not in static_fbx.paths:
                    issues.append(source_name + ': inherited path missing in actual FBX')
                else:
                    pts = static_fbx.model_points_unity(static_fbx.paths[path])
                    if not len(pts):
                        issues.append(source_name + ': inherited FBX mesh has no vertices')
                    else:
                        expected_lo, expected_hi = alo[[0, 2, 1]], ahi[[0, 2, 1]]
                        fbx_error = float(max(np.max(np.abs(pts.min(axis=0)-expected_lo)), np.max(np.abs(pts.max(axis=0)-expected_hi))))
                        if fbx_error > EPS:
                            issues.append(source_name + ': true FBX geometry bounds differ from inherited source')
        elif with_export and exported:
            issues.append('Mirror_Surface preview leaked into static export')
        rows.append({'sourceName': source_name, 'finalName': record['finalName'],
                     'dataPreserved': data_equal, 'beforeBoundsMaximumError': float(original_bounds_error),
                     'combinedDataHashPreserved': combined_hash_equal, 'freshInventoryBeforeMaximumError': fresh_before_error,
                     'allowedRigidFurnitureMove': furniture, 'rigidDeltaValid': rigid,
                     'rigidOrthogonalError': orthogonal_error, 'shellMatrixMaximumError': transform_error,
                     'actualFbxWorldBoundsMaximumError': fbx_error, 'expectedExported': source_name in expected_exported})
    assert len(desk_deltas) == 17
    common_desk_error = max(float(np.max(np.abs(d-desk_deltas[0]))) for d in desk_deltas)
    if common_desk_error > EPS:
        issues.append('Original 17-part desk was not moved as one rigid assembly')
    surface_lo, surface_hi = limits(by_source['Mirror_Surface']['after']['boundsBlender'])
    mirror_size = surface_hi-surface_lo
    mirror_center = (surface_lo+surface_hi)/2
    if max(np.max(np.abs(mirror_center-[0, 8.4, 2])), abs(mirror_size[0]-6.72), abs(mirror_size[2]-3.7), abs(surface_lo[2]-.15)) > EPS:
        issues.append('Template source mirror does not align to original Level03 surface plane/size/height')
    floor_lo, floor_hi = limits(by_source['Floor_OakPlanks']['after']['boundsBlender'])
    roof_lo, roof_hi = limits(by_source['Room_Roof_Optional']['after']['boundsBlender'])
    if abs(floor_hi[2]) > EPS or abs(roof_lo[2]-4.7092494) > EPS:
        issues.append('Template floor/roof height no longer follows the approved shell transform')
    bed_lo, bed_hi = limits(by_source['Bed_Main']['after']['boundsBlender'])
    expected_bed_lo = np.array([2.935, -.95, .01]); expected_bed_hi = np.array([5.465, 2.75, 1.191804])
    if max(np.max(np.abs(bed_lo-expected_bed_lo)), np.max(np.abs(bed_hi-expected_bed_hi))) > 2e-3:
        issues.append('Bed restaging bounds differ from the approved approximate front-right target')
    bed_record = by_source['Bed_Main']
    old_bed_lo, old_bed_hi = limits(bed_record['before']['boundsBlender'])
    old_head_center = (old_bed_lo+old_bed_hi)/2
    old_head_center[1] = old_bed_hi[1]
    bed_world_delta = matrix(bed_record['after']['matrixWorldBlender']) @ np.linalg.inv(matrix(bed_record['before']['matrixWorldBlender']))
    new_head_center = bed_world_delta[:3, :3] @ old_head_center + bed_world_delta[:3, 3]
    if abs(new_head_center[1]-bed_lo[1]) > 2e-3:
        issues.append('Original bed headboard is not facing the new front wall/minY edge')
    if with_export and not layout.get('roofDefaultVisible', False):
        issues.append('Roof must remain visible by default in Unity')
    return {'scope': ('Recorded source data preservation plus actual independent FBX world geometry validation; no live scene calls.' if with_export else
                      'Source-only: recorded inherited data/TRS against canonical template hash and saved inventories. No export FBX or manifest read; no live calls.'),
            'actualFbxVerified': with_export, 'freshTemplateInventorySHA256': sha(fresh_inventory_path),
            'templateSHA256': TEMPLATE_SHA, 'inheritedMeshCount': 94, 'expectedInheritedExportMeshCount': 93,
            'bedPreserved': 'Bed_Main' in by_source, 'shellTransformBlender': M.tolist(),
            'common17PartDeskRigidDeltaMaximumError': common_desk_error,
            'mirrorCenterBlender': mirror_center.tolist(), 'mirrorSizeBlender': mirror_size.tolist(),
            'floorTopZ': float(floor_hi[2]), 'roofUndersideZ': float(roof_lo[2]),
            'bedBoundsBlender': {'min': bed_lo.tolist(), 'max': bed_hi.tolist()},
            'bedOriginalHeadboardEdgeAfterRestage': new_head_center.tolist(),
            'issueCount': len(issues), 'issues': issues, 'objects': rows}


def run_source_only(rebase_report):
    rebase_report = Path(rebase_report).resolve()
    owner_hash = sha(rebase_report)
    normalized = normalize_owner_report(json.loads(rebase_report.read_text(encoding='utf8')))
    result = verify_inheritance(normalized)
    assert sha(rebase_report) == owner_hash, 'Source rebase report changed during audit'
    assert sha(TEMPLATE) == TEMPLATE_SHA
    result['templateRebaseReportSHA256'] = owner_hash
    result['sourceBlend'] = normalized['sourceBlend']
    result['finalSourceOrExportAcceptance'] = False
    (OUT/'TemplateInheritance_Rev4_SourceOnly_Data.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf8')
    lines = [
        'Adult template revision4 SOURCE-ONLY audit, 2026-10-23',
        'Result: ' + ('PASS' if not result['issues'] else 'FAIL') + ' for recorded inheritance; NOT final export or Unity acceptance.',
        'No Blender/Unity calls. No export FBX or Room_Layout manifest was read.',
        '94 inherited meshes required, including Bed_Main; recorded export subset93, excluding only Mirror_Surface.',
        'Before states compared with both historical canonical inventory and newly captured Template_Inventory.json.',
        'Canonical template SHA256: ' + TEMPLATE_SHA,
        'Rebase report SHA256: ' + owner_hash,
        'Issue count: ' + str(result['issueCount']),
        *result['issues'],
        'Every inherited mesh/UV/modifier/material hash and combined data hash checked separately.',
        'Shell75 follow M. Bed,Chair,17 desk parts may move rigidly; all17 desk parts require the same rigid delta.',
        'Bed headboard must face new minY/front edge; mirror center(0,8.4,2), aperture6.72x3.70, floor0, roof underside4.70925.',
        'Source is still under preview/layout review. Rerun after the final source report and revision4 exports are frozen.'
    ]
    (OUT/'TemplateInheritance_Rev4_SourceOnly.txt').write_text('\n'.join(lines)+'\n', encoding='utf8')
    print(json.dumps({k: result[k] for k in ['actualFbxVerified', 'inheritedMeshCount', 'expectedInheritedExportMeshCount', 'bedPreserved', 'issueCount', 'issues']}, ensure_ascii=False))
    return result


def run(export_dir, rebase_report):
    export_dir, rebase_report = Path(export_dir).resolve(), Path(rebase_report).resolve()
    owner_hash = sha(rebase_report)
    normalized = normalize_owner_report(json.loads(rebase_report.read_text(encoding='utf8')))
    layout = json.loads((export_dir/'Room_Layout.json').read_text(encoding='utf8'))
    assert layout.get('revision') == 4, 'Refusing old adult export'
    spec = importlib.util.spec_from_file_location('adult_template_rev4_fbx', OUT/'audit_export_fbx_rev4.py')
    core = importlib.util.module_from_spec(spec); spec.loader.exec_module(core)
    result = core.run(export_dir)
    fbx = core.Fbx(export_dir/layout['staticModel'])
    inheritance = verify_inheritance(normalized, layout, fbx)
    assert sha(rebase_report) == owner_hash, 'Source rebase report changed during audit'
    assert sha(TEMPLATE) == TEMPLATE_SHA
    assert all(sha(export_dir/name) == h for name, h in result['allInputHashes'].items()), 'Exports changed during inheritance verification'
    result['templateInheritance'] = inheritance
    result['templateRebaseReportSHA256'] = owner_hash
    result['issues'].extend(inheritance['issues']); result['issueCount'] = len(result['issues'])
    (OUT/'Export_QA_TemplateRev4_Data.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf8')
    print(json.dumps({'revision': 4, 'issueCount': result['issueCount'], 'issues': result['issues'],
                      'inheritedMeshes': 94, 'inheritedExportMeshes': 93}, ensure_ascii=False))
    return result


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--export-dir', type=Path)
    parser.add_argument('--rebase-report', required=True, type=Path)
    parser.add_argument('--source-only', action='store_true')
    args = parser.parse_args()
    if not args.source_only and not args.export_dir:
        parser.error('--export-dir is required unless --source-only is selected')
    result = run_source_only(args.rebase_report) if args.source_only else run(args.export_dir, args.rebase_report)
    raise SystemExit(1 if result['issueCount'] else 0)
