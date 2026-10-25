"""Read-only revision3 delta checks against the frozen revision2 delivery."""
from pathlib import Path
import hashlib
import json
import numpy as np


def audit(project, export, layout, materials, static, fbxs, api):
    read = lambda p: json.loads(Path(p).read_text(encoding='utf-8-sig'))
    sha = lambda p: hashlib.sha256(Path(p).read_bytes()).hexdigest()
    backup = project / 'ArtSource/SharedRoom/Elder/Revision_BeforeRockingChair'
    old_export = backup / 'UnityExport'
    old = read(old_export / 'Room_Layout.json')
    old_by = {o['sourceName']: o for o in old['objects']}
    new_by = {o['sourceName']: o for o in layout['objects']}
    issues, checks = [], []

    def check(ok, label):
        checks.append({'check': label, 'passed': bool(ok)})
        if not ok:
            issues.append(label)

    def close(a, b):
        a, b = np.asarray(a, dtype=float), np.asarray(b, dtype=float)
        return a.shape == b.shape and np.isfinite(a).all() and np.max(np.abs(a-b)) < 1e-5

    freeze = read(backup / 'Verification/Delivery_Freeze.json')
    for name, wanted in freeze['files'].items():
        relative = name.replace('\\', '/').split('/UnityExport/', 1)[1]
        check(sha(old_export / relative) == wanted.lower(), 'Frozen revision2 checksum: ' + relative)
    check(len(list(export.rglob('*.fbx'))) == 3, 'Three model FBX files')
    check(len([p for p in export.rglob('*') if p.is_file()]) == 8, 'Eight delivered export files')
    for name in ['Furniture_Animations.json', 'BookAnnotations_Mesh.json', 'InheritedBat_WalkingSupport_Mesh.json']:
        check(sha(export / name) == sha(old_export / name), 'Byte-identical protected functional data: ' + name)

    protected_keys = ['schemaVersion', 'targetScene', 'unit', 'staticModel', 'coordinateNote',
                      'roomInteriorBoundsUnity', 'roofDefaultVisible', 'optionalRoofSourceName',
                      'existingFloorPolicy', 'mirrorIntegration', 'functionalVisuals', 'supportSurfaces',
                      'protectedPolicy', 'projectionPolicy', 'relocations', 'playerStartProposal',
                      'clearances', 'newInteractions', 'retireRendererAndColliderPaths',
                      'retireRendererOnlyPaths', 'retirementPolicy']
    for key in protected_keys:
        check(layout[key] == old[key], 'Protected manifest field unchanged: ' + key)
    check(len(layout['relocations']) == 4, 'Four functional roots retained')
    check(len(new_by) == len(layout['objects']), 'Unique source object names')
    removed = sorted(set(old_by)-set(new_by))
    added = sorted(set(new_by)-set(old_by))
    check(bool(removed) and all(n.startswith('Elder_Recliner_') for n in removed), 'Only recliner branch removed')
    check(bool(added) and all(n.startswith('Elder_RockingChair_') for n in added), 'Only rocking chair branch added')
    check(not any(n.startswith('Elder_Recliner_') for n in new_by), 'No residual recliner geometry')
    check('Elder_RockingChair_Root' in added, 'New rocking chair root present')

    delta = np.array([[0, 1, 0, -8.63], [-1, 0, 0, -.1], [0, 0, 1, 0], [0, 0, 0, 1]])
    moved = []
    for name in sorted(set(old_by) & set(new_by)):
        before, after = old_by[name], new_by[name]
        if name.startswith('Elder_Wheelchair_'):
            moved.append(name)
            check(close(after['worldMatrixBlender'], delta @ np.array(before['worldMatrixBlender'])),
                  'Approved wheelchair rigid transform: ' + name)
            for key in ['type', 'collider', 'defaultVisible']:
                check(after[key] == before[key], 'Wheelchair preserved ' + key + ': ' + name)
            check(close([after['scaleUnity'][axis] for axis in 'xyz'],
                        [before['scaleUnity'][axis] for axis in 'xyz']),
                  'Wheelchair preserved scaleUnity within float tolerance: ' + name)
        else:
            check(after == before, 'Unchanged static manifest record: ' + name)
    check(bool(moved), 'Original wheelchair branch retained')
    old_static = api.Fbx(old_export / old['staticModel'])
    flip = np.diag([1, 1, -1, 1])
    expected_unity_delta = np.array([[0, 0, 1, -8.63], [0, 1, 0, 0], [-1, 0, 0, -.1], [0, 0, 0, 1]])
    old_root = old_static.paths[old_by['Elder_Wheelchair_Root']['exportPath']]
    new_root = static.paths[new_by['Elder_Wheelchair_Root']['exportPath']]
    actual_delta = flip @ static.matrix(new_root) @ np.linalg.inv(old_static.matrix(old_root)) @ flip
    check(close(actual_delta, expected_unity_delta), 'Actual FBX wheelchair root has approved position and 90-degree Unity yaw delta')

    old_mats = {m['name']: m for m in read(old_export / 'Materials.json')['materials']}
    new_mats = {m['name']: m for m in materials}
    for name in sorted(set(old_mats) & set(new_mats)):
        check(old_mats[name] == new_mats[name], 'Retained material record unchanged: ' + name)
    used = {name for f in fbxs.values() for names in f.materials.values() for name in names}
    used.update(p['materialName'] for p in layout['relocations'] if 'materialName' in p)
    removed_materials = sorted(set(old_mats)-set(new_mats))
    check(not (set(removed_materials) & used), 'Removed material records are unused by current visuals and functional blocks')

    def branch_bounds(prefix):
        ids = [static.paths[o['exportPath']] for n,o in new_by.items()
               if n.startswith(prefix) and o['type'] == 'MESH']
        b = static.bounds(ids)
        lo = np.array([b['minimumUnity'][k] for k in 'xyz'])
        hi = np.array([b['maximumUnity'][k] for k in 'xyz'])
        return b,lo,hi

    wheel_bounds,wlo,whi = branch_bounds('Elder_Wheelchair_')
    rocker_bounds,rlo,rhi = branch_bounds('Elder_RockingChair_')
    wall_gap = wlo[0]-layout['roomInteriorBoundsUnity']['xMin']
    check(.10 < wall_gap < .14, 'Wheelchair wall gap is between10 and14cm')
    check(abs(wlo[1]) < 1e-5 and abs(rlo[1]) < 1e-5, 'Both mobility furnishings grounded')
    for label,lo,hi in [('wheelchair',wlo,whi),('rockingChair',rlo,rhi)]:
        for zone in layout['clearances']:
            overlap = lo[0] < zone['xMax'] and hi[0] > zone['xMin'] and lo[2] < zone['zMax'] and hi[2] > zone['zMin']
            check(not overlap, label + ' outside reserved zone ' + zone['id'])
        for item in layout['relocations']:
            p = item['standingRootUnity']
            dx = max(lo[0]-p['x'], 0, p['x']-hi[0])
            dz = max(lo[2]-p['z'], 0, p['z']-hi[2])
            check(np.hypot(dx,dz) > .3, label + ' clears standing capsule ' + item['rootPath'])
    return {'status': 'PASS' if not issues else 'FAIL', 'issueCount': len(issues), 'issues': issues,
            'checks': checks, 'baselineFolder': str(backup), 'removedObjects': removed, 'addedObjects': added,
            'wheelchairObjects': len(moved), 'wheelchairWallGapMetres': float(wall_gap),
            'actualWheelchairBoundsUnity': wheel_bounds, 'actualRockingChairBoundsUnity': rocker_bounds,
            'removedUnusedMaterials': removed_materials, 'fullOldGeometryVertexComparison': False,
            'unityVerified': False}
