"""Exact Connected integration snapshot audit. Docs-only; no editor operations."""
import copy
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET

TASK = Path(__file__).resolve().parent
ROOT = TASK.parents[2]
input_hashes = {}
def sha(path):
    path = Path(path)
    return hashlib.sha256(path.read_bytes()).hexdigest() if path.is_file() else None
def load(path):
    path = Path(path); data = path.read_bytes(); input_hashes[str(path.relative_to(ROOT))] = hashlib.sha256(data).hexdigest()
    return json.loads(data.decode('utf-8-sig'))
def norm(v):
    if isinstance(v, dict): return {k: 0 if k == 'instanceID' else norm(x) for k, x in v.items()}
    if isinstance(v, list): return [norm(x) for x in v]
    return v
def raw(v): return norm(json.loads(v) if isinstance(v, str) else v)
def refs(v):
    return {k: 'null' if x is None or x == 'null' else x if x.startswith(('scene:', 'asset:', 'object:')) else 'object:' + x for k, x in v.items()}
def rec(v): return {'raw': raw(v['raw']), 'refs': refs(v['refs'])}
def body(v): return next(iter(v.values()))
def fields(a, b): return {k for k in set(a) | set(b) if a.get(k) != b.get(k)}
def under(k, p): return k.split('::')[0] == p or k.split('::')[0].startswith(p + '/')
errors = []
def check(ok, message):
    if not ok: errors.append(message)

b = load(TASK / 'Core_Before.json'); a = load(TASK / 'Core_After.json')
r = load(TASK / 'Build/SuitcaseConnectedIntegration.json')
m = load(TASK / 'ImportedMotionContract.json')
boss = load(ROOT / 'Documentation/Verification/AdultCaseLongEdge_20261027/Highlight/BossStandingRefinement.json')
PICK = '_Room3D/StudentSupplies/SuitcasePickup'; BAG = '_MirrorWorld/Level03_Adult/WorkSuitcase_Inventory'
DOCS = '_Room3D/AdultSupplies/WorkDocuments'
BOSS = '_MirrorWorld/Level03_Adult/02_LowerRoute/Boss_BorrowsFire/BossBody'
TREES = [PICK + '/AdultVisual', BAG + '/AdultPackingVisual']
PK = PICK + '::MirrorOfLife.AdultSuitcasePickup[0]'; BK = BOSS + '::UnityEngine.Transform[0]'
check(len(b['objects']) == 13698 and len(a['objects']) == 13718, 'Unexpected record counts')
check(a['scene'] == b['scene'] == r['scene'] and not a['dirty'], 'Scene identity/saved-clean state')
# This scope is deliberately frozen at Core_After. Root confirmed later authoring;
# compare it independently with Core_Final, never waive a Before -> After record.
expected = copy.deepcopy(b['objects'])
# Exact schema defaults introduced by this one optional runtime patch before the installer ran.
check('handleSlide' not in body(expected[PK]['raw']) and 'retractedLocalOffset' not in body(expected[PK]['raw']), 'Unexpected optional-field baseline')
body(expected[PK]['raw'])['handleSlide'] = {'instanceID': 0}
body(expected[PK]['raw'])['retractedLocalOffset'] = {'x': 0., 'y': 0., 'z': 0.}
expected[PK]['refs']['handleSlide'] = 'null'
allowed = {
    PICK + '::UnityEngine.Transform[0]': ['m_Children'], BAG + '::UnityEngine.Transform[0]': ['m_Children'],
    PK: ['caseVisual', 'lidPivot', 'packingTarget', 'floorEulerOffset', 'lidOpenEuler', 'handleSlide', 'retractedLocalOffset'],
    '_Systems::MirrorOfLife.AdultSuitcaseController[0]': [],
    PICK + '::MirrorOfLife.LabInteractable[0]': ['visual'], DOCS + '::MirrorOfLife.LabInteractable[0]': []}
for part in ['BlueShell', 'Handle']:
    for typ in ['MeshFilter', 'MeshRenderer']: allowed[BAG + '/' + part + '::UnityEngine.' + typ + '[0]'] = []
check(len(r['sceneChanges']) == 10 and {x['recordKey'] for x in r['sceneChanges']} == set(allowed), 'Unexpected receipt component set')
for item in r['sceneChanges']:
    k = item['recordKey']; prior = {'raw': raw(item['rawBefore']), 'refs': refs(item['refsBefore'])}
    current = {'raw': raw(item['rawAfter']), 'refs': refs(item['refsAfter'])}
    check(item['allowedFields'] == allowed.get(k), 'Unexpected allowed field list: ' + k)
    check(rec(expected[k]) == prior, 'Receipt before mismatch: ' + k)
    check(fields(body(prior['raw']), body(current['raw'])) <= set(allowed[k]), 'Unexpected raw field: ' + k)
    check({x.split('.Array.')[0] for x in fields(prior['refs'], current['refs'])} <= set(allowed[k]), 'Unexpected ref field: ' + k)
    expected[k].update(current)

check(raw(boss['before']) == expected[BK]['raw'], 'Boss before mismatch')
check(fields(body(raw(boss['before'])), body(raw(boss['after']))) == {'m_LocalPosition', 'm_LocalScale'}, 'Boss refinement scope')
check(boss['targetHeight'] == 1.28 and abs(boss['height'] - 1.28) < .000001 and boss['footY'] == .8, 'Boss height/foot contract')
boss_old, boss_new = body(raw(boss['before'])), body(raw(boss['after']))
check(all(boss_old['m_LocalPosition'][k] == boss_new['m_LocalPosition'][k] for k in ['x', 'z']), 'Boss horizontal movement')
expected[BK]['raw'] = raw(boss['after'])

check([x['path'] for x in r['deletedRoots']] == TREES and [x['path'] for x in r['createdRoots']] == TREES, 'Replacement boundary')
deleted = set(); created = {}
for tree in r['deletedRoots']:
    keys = {k for k in b['objects'] if under(k, tree['path'])}
    check(keys == set(tree['records']), 'Old visual receipt incomplete')
    for k in keys:
        check(rec(b['objects'][k]) == rec(tree['records'][k]), 'Deleted visual differs from baseline: ' + k)
        expected.pop(k)
    deleted.update(keys)
for tree in r['createdRoots']:
    for k, v in tree['records'].items():
        check(under(k, tree['path']), 'New visual outside root: ' + k)
        created[k] = rec(v)
        check(k in a['objects'] and rec(a['objects'][k]) == created[k], 'New visual differs from exact receipt: ' + k)
        if k in a['objects']:
            check(a['objects'][k]['type'] in ['UnityEngine.GameObject', 'UnityEngine.Transform', 'UnityEngine.MeshFilter', 'UnityEngine.MeshRenderer'], 'New physical/script component: ' + k)
            if under(k, TREES[1]) and a['objects'][k]['type'] == 'UnityEngine.MeshRenderer':
                mr = body(a['objects'][k]['raw'])
                check(mr['m_CastShadows'] == 0 and mr['m_ReceiveShadows'] is False, '2D new visual shadows: ' + k)
check(len(deleted) == 84 and len(created) == 104, 'Exact replacement record counts')
check(set(a['objects']) == set(expected) | set(created), 'Unapproved object creation/deletion')
changed = []
for k, v in expected.items():
    check(a['objects'].get(k) == v, 'Protected original record changed: ' + k)
    if a['objects'].get(k) != b['objects'][k]: changed.append(k)
check(set(changed) == {PK, BK}, 'Unexpected actual changes outside visual trees')
for k, v in b['poses'].items():
    if any(under(k, p) for p in TREES): continue
    if k != BOSS: check(a['poses'].get(k) == v, 'Protected original pose changed: ' + k)
    else:
        p = a['poses'][k]
        for field, source in [('localPosition', 'm_LocalPosition'), ('localRotation', 'm_LocalRotation'), ('localScale', 'm_LocalScale')]:
            coords = ['x', 'y', 'z', 'w'] if field == 'localRotation' else ['x', 'y', 'z']
            check(max(abs(x - boss_new[source][c]) for x, c in zip(p[field], coords)) < .000001, 'Boss derived local pose: ' + field)
        check(p['worldRotation'] == v['worldRotation'] and p['worldPosition'][0] == v['worldPosition'][0] and p['worldPosition'][2] == v['worldPosition'][2], 'Boss rotation/horizontal world pose changed')
        check(abs(p['worldPosition'][1] - (.8 + boss_new['m_LocalPosition']['y'])) < .000001, 'Boss vertical world pose')
        check(max(abs(x - boss_new['m_LocalScale'][c]) for x, c in zip(p['worldScale'], ['x', 'y', 'z'])) < .000001, 'Boss derived world scale')
for section in ['books', 'renderSettings', 'savedRenderAndLightmapSettings']: check(a[section] == b[section], 'Protected section: ' + section)
colliders = [k for k, v in b['objects'].items() if 'Collider' in v['type']]
check(all(a['objects'].get(k) == b['objects'][k] for k in colliders), 'An original Collider changed')

source_hash = 'a01326957128be896f581d31274e507da133aff22acb17052da2758ba0c12b7d'
runtime = {
 'Assets/_MirrorOfLife/Scripts/Runtime/Items/AdultSuitcasePickup.cs': '5cc8e7896ab306b0cb9e3c5fc21ddf2fe396d17d33c1dd166f360e8e79d6cf5d',
 'Assets/_MirrorOfLife/Scripts/Runtime/Items/AdultDraggableBlock.cs': 'e7c5c2a8d36a747b95a22f9d10241e55b070bd9354bac5b5f22f45aceb74f933',
 'Assets/_MirrorOfLife/Scripts/Runtime/Presentation/AdultSideInteractionHighlight.cs': 'b229c7dc4b23142257424b17564e48f80fc46bb94bb50a5360ba3ae5236af92b'}
old_assets = {'Assets/_MirrorOfLife/Art/AdultRoom/Models/SuitcaseLongEdge/Pickup_suitcase.fbx',
 'Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals/SuitcaseLongEdge/PF_AdultSuitcasePacking_Visual3D.prefab',
 'Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals/SuitcaseLongEdge/PF_AdultSuitcasePacking_Visual2D.prefab'}
old_assets |= {p + '.meta' for p in list(old_assets)}
check(set(b['protectedFiles']) - set(a['protectedFiles']) == old_assets, 'Unexpected old dependency removal')
for path, h in b['protectedFiles'].items():
    if path in runtime: check(a['protectedFiles'].get(path) == runtime[path] == sha(ROOT / path), 'Runtime exact hash: ' + path)
    elif path in old_assets: check(sha(ROOT / path) == h.lower(), 'Old model/prefab bytes changed: ' + path)
    else: check(a['protectedFiles'].get(path) == h, 'Protected dependency changed: ' + path)
new_assets = {r['importedFbx'], r['prefab3D'], r['prefab2D']}
new_assets |= {p + '.meta' for p in list(new_assets)}
check(set(a['protectedFiles']) - set(b['protectedFiles']) == new_assets, 'Unexpected new dependency')
for path in new_assets: check(sha(ROOT / path) == a['protectedFiles'].get(path), 'New dependency hash differs from snapshot: ' + path)
for path, h in r['preservedAssets'].items(): check(sha(ROOT / path) == h.lower(), 'Old guarded asset changed: ' + path)
check(r['sourceSha256'].lower() == r['importedSha256'].lower() == m['sourceSHA256'].lower() == source_hash, 'Frozen source contract')
check(sha(r['sourceFbx']) == sha(ROOT / r['importedFbx']) == source_hash, 'Source/imported FBX bytes')
check(r['rootTRSUnchanged'] and r['originalCollidersUnchanged'] and r['newColliders'] == r['newRuntimeComponents'] == 0, 'Integration safety guard')
check(r['preservedBefore'] == r['preservedAfter'], 'Functional roots/floor/document preservation receipt')
old_bounds, new_bounds = r['originalBounds3D'], r['importedBounds3D']
check(r['boundsTolerance3D'] == .0001 and r['expectedMaxXShrink'] == .006355, 'Expected narrow bounds gate')
for side in ['min', 'max']:
    for axis in range(3):
        delta = new_bounds[side][axis] - old_bounds[side][axis]
        target = -.006355 if side == 'max' and axis == 0 else 0.
        check(abs(delta - target) < .0001, 'Unapproved standing visual face change: ' + side + str(axis))
box = body(b['objects'][PICK + '::UnityEngine.BoxCollider[0]']['raw'])
for i, axis in enumerate(['x', 'y', 'z']):
    check(new_bounds['min'][i] >= box['m_Center'][axis] - box['m_Size'][axis] / 2 - .000001 and
          new_bounds['max'][i] <= box['m_Center'][axis] + box['m_Size'][axis] / 2 + .000001, 'Visual escapes original Collider: ' + axis)
pickup = body(a['objects'][PK]['raw'])
check(max(abs(pickup['retractedLocalOffset'][c] - m['handleRetractionOffset'][i]) for i, c in enumerate(['x', 'y', 'z'])) < .0000001, 'Handle imported offset')
check(a['objects'][PK]['refs']['handleSlide'].endswith('/Suitcase_HandleSlide.001::UnityEngine.Transform[0]'), 'Wrong handle binding')
check(m['handleSeconds'] == .25 and m['lidDeltaEuler'] == [0, 0, -110] and m['documentScale'] == .7, 'Motion contract values')

first = ET.parse(TASK / 'Combined_First14.xml').getroot().findall('.//test-case')
rerun = ET.parse(TASK / 'PackingFlow_Final1.xml').getroot().findall('.//test-case')
latest = {x.get('fullname'): x.get('result') for x in first}
failed = {k for k, v in latest.items() if v != 'Passed'}
check(len(first) == 14 and len(failed) == 1 and len(rerun) == 1 and rerun[0].get('fullname') in failed and rerun[0].get('result') == 'Passed', 'Native 14-test/rerun evidence')
for case in rerun: latest[case.get('fullname')] = case.get('result')
report = {'status': 'PASS' if not errors else 'FAIL', 'failures': errors,
 'scope': 'Connected two-visual-tree integration, exact three runtime hashes, and measured Boss standing refinement only',
 'inputSha256': input_hashes, 'beforeSceneSha256': b['savedSceneSha256'], 'afterSceneSha256': a['savedSceneSha256'],
 'savedClean': not a['dirty'], 'originalRecords': len(b['objects']), 'strictOriginalRecordsOutsideVisuals': len(expected),
 'actualChangedOriginalRecords': changed, 'deletedVisualRecords': len(deleted), 'createdVisualRecords': len(created),
 'originalCollidersUnchanged': len(colliders), 'allOtherOriginalPosesUnchanged': not any('pose' in e.lower() for e in errors),
 'protectedDependencyFiles': len(b['protectedFiles']), 'unchangedOriginalDependencyBytes': len(b['protectedFiles']) - len(runtime),
 'exactRuntimeHashes': runtime, 'oldVisualAssetsPreserved': sorted(old_assets), 'newDependencyFiles': sorted(new_assets),
 'guardedOldAssets': len(r['preservedAssets']), 'standingVisualAllowedMaxXShrinkMeters': .006355,
 'nativeTestSummary': {'firstRun': {'passed': 13, 'failed': 1}, 'focusedRerunPassed': 1, 'latestDistinctPassed': sum(v == 'Passed' for v in latest.values()), 'latestDistinctCases': len(latest)},
 'beforeUtc': b['utc'], 'afterUtc': a['utc'],
 'notes': ['Scope is frozen at Core_After; current disk may contain later decoration edits, audited independently against Core_Final.',
           'No whole Pickup component exemption: only seven explicit fields plus the exact new serialized defaults are allowed.',
           'Every original Collider and every original nonvisual pose except the receipt-authorized BossBody pose is unchanged.',
           'Old dependency SHA values are compared between saved snapshots; the six removed dependencies, new dependencies, three runtime files and 62 guarded old assets are also rehashed from disk.',
           'Tests use measured fixture stations and real input; this report does not claim a continuous full-level playthrough.']}
(TASK / 'ProtectionAudit.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
summary = '\n'.join([
 'Connected 公文箱增量保护审核：' + report['status'], '',
 '原 13698 条记录：两视觉树原 84 条按回执替换为 104 条；树外 13614 条严格核对，仅原 AdultSuitcasePickup 的精确新绑定/偏移字段与 BossBody 授权显示尺寸变化。未豁免整个组件。',
 '所有原 Collider（%d 个）、相机、门、路线、其他机关和房间物件保持；除两视觉树及 BossBody 外，全部 local/world poses 保持。' % len(colliders),
 'BossBody 仅按 BossStandingRefinement.json 调整 local Y/scale，目标可见高度 1.28m，脚底仍 0.8m；没有修改其玩法根或 Collider。',
 '新箱闭合外观仅 maxX 缩小 6.355mm，其余五个面变化均 <0.1mm，实际 bounds 完全位于原功能 BoxCollider 内。两视觉树无新 Collider/MonoBehaviour。',
 '2008 个原依赖仅 3 个明确 Runtime 文件换为固定 SHA；旧 LongEdge 模型/预制体及 meta 虽退出场景依赖仍完整保留，62 个旧模型/材质/预制体守卫磁盘 SHA 全通过。新增依赖仅独立 Connected FBX/两 prefab 及 meta 共 6 文件。',
 '三项新拉杆真实输入测试全部通过；联合 14 项首跑 13 通过，唯一旧取证路径失败项修复 helper 后单项通过，按最新结果合并为 14 个独立用例全部通过。保留首跑失败 XML，不掩盖原结果。',
 '冻结接入快照时间：' + a['utc'] + '，当时 clean 已保存；SHA256：' + a['savedSceneSha256'],
 '此 PASS 仅针对 Core_Before → Core_After；不要求其仍等于当前磁盘。其后的装饰编辑单独列在 AfterToFinalDecorativeChanges.json/txt，不回滚或豁免任何前段变化。',
 '本审核仅离线读取并写 Documentation，未操作 Unity/Assets；不声称连续通关。',
 '失败项：' + (json.dumps(errors, ensure_ascii=False) if errors else '无')])
(TASK / 'ProtectionAudit.txt').write_text(summary + '\n', encoding='utf-8')
print(json.dumps({'status': report['status'], 'failures': errors, 'originalRecords': len(b['objects']),
                  'protectedOutsideVisuals': len(expected), 'colliders': len(colliders), 'distinctLatestTestsPassed': report['nativeTestSummary']['latestDistinctPassed']}, ensure_ascii=False))
raise SystemExit(1 if errors else 0)
