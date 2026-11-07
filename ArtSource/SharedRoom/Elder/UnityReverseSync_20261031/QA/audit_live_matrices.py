"""Independent file-only reverse-sync audit. No bpy, Unity calls or Assets writes."""
from pathlib import Path
import hashlib
import importlib.util
import json
import math
import numpy as np

ROOT = Path('E:/Portfolio4')
BASE = ROOT / 'ArtSource/SharedRoom/Elder/HomeRevision_20261031'
OUT = Path(__file__).resolve().parent
SNAPSHOT = ROOT / 'Documentation/Verification/ElderUnityToBlender_20261031/Unity_LiveSnapshot.json'
MANIFEST = BASE / 'Bookshelf_ByWheelchair_20261031/Move_Manifest.json'
snap = json.loads(SNAPSHOT.read_text(encoding='utf-8-sig'))
move = json.loads(MANIFEST.read_text(encoding='utf-8-sig'))
objects = snap['objects']
by_path = {r['path']: r for r in objects}
by_source = {r['sourceName']: r for r in objects if r.get('sourceName')}
C = np.array(move['deltaMatrixUnity'], dtype=float)
F = np.array([[1,0,0,0],[0,0,1,0],[0,1,0,0],[0,0,0,1]], dtype=float)
shelf_path = by_source['Elder_Bookshelf']['path']
standalone = {'ELDERLIFE_Storage_FamilyAlbums', 'ELDERLIFE_Storage_KeepsakeBox'}
decor = {r['sourceName']: np.array(r['worldTranslationAfterCommonMove']) for r in move['decorationAdjustments']}
names = ['Elder_Bookshelf', 'ELDERLIFE_Storage_FamilyAlbums', 'ELDERLIFE_Storage_KeepsakeBox', 'Elder_Wheelchair_Root']

def trans(v):
    m = np.eye(4); m[:3,3] = v; return m

def old_world(row):
    original = row.get('prefabWorldMatrix')
    W = np.array(original if original is not None else row['worldMatrix'], dtype=float)
    if row['path'] == shelf_path or row['path'].startswith(shelf_path+'/') or row.get('sourceName') in standalone:
        W = C @ W
    if row.get('sourceName') in decor:
        W = trans(decor[row['sourceName']]) @ W
    return W

def overlay_points(row, p):
    if row['path'] == shelf_path or row['path'].startswith(shelf_path+'/') or row.get('sourceName') in standalone:
        p = p @ C[:3,:3].T + C[:3,3]
    if row.get('sourceName') in decor:
        p = p + decor[row['sourceName']]
    return p

def bounds(p):
    return {'minimumUnity': p.min(0).tolist(), 'maximumUnity': p.max(0).tolist()}

spec = importlib.util.spec_from_file_location('fbx_readonly', ROOT/'Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py')
parser = importlib.util.module_from_spec(spec); spec.loader.exec_module(parser)
fbx = parser.Fbx(BASE/'UnityExport/Models/ElderRoom_Static.fbx')
checks = {}
checks['snapshotComplete'] = snap['mappedCount'] == 687 and not snap['missing'] and not snap['renamedOrReparented']
rows = []
for name in names:
    row = by_source[name]
    old = old_world(row); new = np.array(row['worldMatrix'], dtype=float)
    D = new @ np.linalg.inv(old)
    singular = np.linalg.svd(D[:3,:3], compute_uv=False)
    is_rigid = np.max(np.abs(singular-1)) < 1e-5 and abs(np.linalg.det(D[:3,:3])-1) < 1e-5
    children = [r for r in objects if (r['path'] == row['path'] or r['path'].startswith(row['path']+'/')) and 'boundsMin' in r]
    points = []; mesh_evidence = []; worst = 0
    for child in children:
        path = child['path'].split('/Model/', 1)[1]
        old_points = overlay_points(child, fbx.model_points_unity(fbx.paths[path]))
        predicted = old_points @ D[:3,:3].T + D[:3,3]
        error = max(float(np.linalg.norm(predicted.min(0)-child['boundsMin'])), float(np.linalg.norm(predicted.max(0)-child['boundsMax'])))
        worst = max(worst, error); points.append(predicted)
        mesh_evidence.append({'sourceName':child['sourceName'], 'boundsErrorMetres':error})
    all_points = np.concatenate(points)
    observed = {'minimumUnity':np.min([r['boundsMin'] for r in children],axis=0).tolist(), 'maximumUnity':np.max([r['boundsMax'] for r in children],axis=0).tolist()}
    rows.append({'sourceName':name, 'targetPath':row['path'], 'oldWorldConstruction':'Move_Manifest.deltaMatrixUnity * snapshot.prefabWorldMatrix' if name!='Elder_Wheelchair_Root' else 'snapshot.prefabWorldMatrix', 'oldWorldMatrixUnity':old.tolist(), 'newWorldMatrixUnity':new.tolist(), 'deltaMatrixUnity':D.tolist(), 'deltaMatrixBlender':(F@D@F).tolist(), 'oldOriginUnity':old[:3,3].tolist(), 'newOriginUnity':new[:3,3].tolist(), 'deltaYawDegreesUnity':math.degrees(math.atan2(D[0,2],D[0,0])), 'rigidWithinFloatTolerance':bool(is_rigid), 'determinant':float(np.linalg.det(D[:3,:3])), 'singularValues':singular.tolist(), 'maximumScaleDeviation':float(np.max(np.abs(singular-1))), 'meshCount':len(children), 'predictedBoundsUnity':bounds(all_points), 'snapshotBoundsUnity':observed, 'maximumMeshBoundsErrorMetres':worst, 'meshEvidence':mesh_evidence})
    checks[name+'_rigidAndBounds'] = bool(is_rigid and worst < .0001)

# Compare local transforms after reconstructing already-applied source overlays.
# Inherited world changes of descendant meshes are not counted as new edits.
local_changes = []
for row in by_source.values():
    parent = by_path[row['parent']]
    old_local = np.linalg.inv(old_world(parent)) @ old_world(row)
    new_local = np.linalg.inv(np.array(parent['worldMatrix'])) @ np.array(row['worldMatrix'])
    error = float(np.max(np.abs(old_local-new_local)))
    if error > 2e-5:
        local_changes.append({'sourceName':row['sourceName'], 'targetPath':row['path'], 'maximumLocalMatrixDifference':error})
checks['exactlyFourStaticLocalEdits'] = set(r['sourceName'] for r in local_changes) == set(names)

functional = []
for suggestion in move['projectionSuggestions']:
    row = by_path[suggestion['unityFunctionalRoot']]; body = by_path[row['path']+'/Body']
    old = np.array([[0,0,1,0],[0,1,0,0],[-1,0,0,0],[0,0,0,1]],float)
    old[:3,3] = suggestion['centerUnity']
    new = np.array(row['worldMatrix']); D = new @ np.linalg.inv(old)
    functional.append({'sourcePreviewObject':suggestion['sourcePreviewObject'], 'unityFunctionalRoot':row['path'], 'oldRootWorldMatrixUnity':old.tolist(), 'newRootWorldMatrixUnity':new.tolist(), 'deltaMatrixUnity':D.tolist(), 'deltaMatrixBlender':(F@D@F).tolist(), 'snapshotBoundsUnity':{'minimumUnity':body['boundsMin'],'maximumUnity':body['boundsMax']}, 'bodyLocalScale':body['localScale'], 'currentWorldSizeUnity':(np.array(body['boundsMax'])-body['boundsMin']).tolist(), 'homePositionUnchanged':row['homePosition'], 'currentPosition':row['worldPosition'], 'homePositionDelta':(np.array(row['worldPosition'])-row['homePosition']).tolist(), 'unityEditsApplied':False})
    checks[suggestion['sourcePreviewObject']+'_rootAndBody'] = bool(np.max(np.abs(new[:3,:3]-np.eye(3)))<1e-6 and np.max(np.abs(np.array(body['localScale'])-[.8,.12,.45]))<1e-6)

report = {'passed':all(checks.values()), 'checks':checks, 'sourceSnapshotSHA256':hashlib.sha256(SNAPSHOT.read_bytes()).hexdigest(), 'sourceMoveManifestSHA256':hashlib.sha256(MANIFEST.read_bytes()).hexdigest(), 'frozenFBXSHA256':fbx.hash, 'coordinateReflectionF':F.tolist(), 'formula':'D_B = F * (W_U_new * inverse(W_U_old)) * F; M_B_new = D_B * cachedCurrentSourceWorld', 'oldMatrixPrecisionNote':'Old matrices are the prefab baseline plus the already-applied manifest overlay, not the historical prefab alone. They reconstruct the source-aligned old pose. Unity setters/JSON float rounding in the prior receipt introduce only several micrometres; no exact post-overlay full matrices were stored in that receipt.', 'staticRoots':rows, 'independentStaticLocalChanges':local_changes, 'functionalPreviewMappings':functional, 'lightsPolicy':'Unity lighting and gameplay metadata are recorded only; not applied or created by this audit.', 'liveAccess':False, 'assetsOrSourceChanged':False}
(OUT/'Reverse_Matrix_QA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps({'passed':report['passed'],'checks':checks,'staticRoots':[{'name':r['sourceName'],'deltaYawDegreesUnity':r['deltaYawDegreesUnity'],'maxBoundsError':r['maximumMeshBoundsErrorMetres'],'maximumScaleDeviation':r['maximumScaleDeviation']} for r in rows],'localChanges':local_changes,'report':str(OUT/'Reverse_Matrix_QA.json')},indent=2))
raise SystemExit(0 if report['passed'] else 1)
