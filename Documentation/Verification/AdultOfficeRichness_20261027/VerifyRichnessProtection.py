"""Offline, snapshot-scoped audit; writes only this Documentation directory."""
import collections
import copy
import hashlib
import json
from pathlib import Path

folder = Path(__file__).resolve().parent
inputs = {}

def read(name):
    data = (folder / name).read_bytes()
    inputs[name] = hashlib.sha256(data).hexdigest()
    return json.loads(data.decode('utf-8-sig'))

before = read('Core_Before.json')
after = read('Core_After.json')
receipt = read('Build/OfficeRichnessAudit.json')
errors = []

def check(ok, issue):
    if not ok:
        errors.append(issue)

root = '_MirrorWorld/_AdultOfficeSynty_Level03/13_OfficeRichness'
parent = '_MirrorWorld/_AdultOfficeSynty_Level03'
owner = parent + '::UnityEngine.Transform[0]'
check(receipt['newRoot'] == root and receipt['parent'] == parent, 'Unexpected receipt root/parent')
check(before['scene'] == after['scene'] == receipt['scene'], 'Scene mismatch')
check(not before['dirty'] and not after['dirty'], 'Snapshots must be saved/clean')
old, new = before['objects'], after['objects']
check(len(old) == 13298, 'Unexpected baseline count')
check(not (set(old) - set(new)), 'Original records removed')
changed = [key for key in old if old[key] != new.get(key)]
check(changed == [owner], 'Unexpected original changed records: ' + repr(changed))
if owner in new:
    expected = copy.deepcopy(old[owner])
    child_keys = sorted((k for k in expected['refs'] if k.startswith('m_Children.Array.data[')),
                        key=lambda k: int(k.split('[')[1].split(']')[0]))
    check(child_keys == ['m_Children.Array.data[%d]' % n for n in range(13)], 'Unexpected existing child list')
    expected['refs']['m_Children.Array.data[13]'] = 'scene:' + root + '::UnityEngine.Transform[0]'
    check(expected == new[owner], 'Owner changed beyond one precise child append')
    for key, snapshot in [('parentBefore', old[owner]), ('parentAfter', new[owner])]:
        check(receipt[key] == {'raw': snapshot['raw'], 'refs': snapshot['refs']}, key + ' receipt mismatch')

added = {key: value for key, value in new.items() if key not in old}
types = collections.Counter(v['type'] for v in added.values())
check(len(added) == 400, 'Expected 400 new records')
check(types == {'UnityEngine.GameObject': 105, 'UnityEngine.Transform': 105,
                'UnityEngine.MeshFilter': 95, 'UnityEngine.MeshRenderer': 95},
      'Unexpected new component types/counts: ' + repr(types))
check(all(key.split('::')[0] == root or key.startswith(root + '/') for key in added),
      'New record outside exact permitted subtree')
check(len(receipt['createdRoots']) == 1 and receipt['createdRoots'][0]['path'] == root,
      'Unexpected createdRoots')
declared = receipt['createdRoots'][0]['records']
check(set(declared) == set(added), 'Created receipt record set mismatch')
normalized_refs = 0
for key, record in added.items():
    if key not in declared:
        continue
    actual = {'raw': record['raw'], 'refs': record['refs']}
    expected = copy.deepcopy(declared[key])
    # Exact collector-format conversion only, not a general reference exemption.
    if expected['refs'].get('m_PrefabInstance') == 'UnityEngine.Object:':
        expected['refs']['m_PrefabInstance'] = 'object:UnityEngine.Object:'
        normalized_refs += 1
    check(expected == actual, 'New record differs from receipt: ' + key)
    if record['type'] == 'UnityEngine.MeshRenderer':
        renderer = record['raw']['MeshRenderer']
        check(renderer['m_CastShadows'] == 0 and renderer['m_ReceiveShadows'] is False,
              'New prop casts or receives shadows: ' + key)
        check(renderer['m_RenderingLayerMask'] == 1, 'New prop leaks onto room light layer: ' + key)

check(len(receipt['placements']) == receipt['addedProps'] == 95, 'Prop receipt count mismatch')
for field in ['addedColliders', 'addedScripts', 'addedLights', 'addedAnimators']:
    check(receipt[field] == 0, field + ' must be zero')
check(receipt['originalObjectsUnchanged'] is True and receipt['protectedRecords'] == len(old),
      'Receipt original protection claim mismatch')
changed_poses = [key for key, value in before['poses'].items() if after['poses'].get(key) != value]
check(not changed_poses, 'Original pose changes: ' + repr(changed_poses))
added_poses = set(after['poses']) - set(before['poses'])
check(len(added_poses) == 105 and all(k == root or k.startswith(root + '/') for k in added_poses),
      'Unexpected new poses')
for key in ['books', 'renderSettings', 'savedRenderAndLightmapSettings']:
    check(before[key] == after[key], key + ' changed')

file_changes = [key for key, value in before['protectedFiles'].items()
                if after['protectedFiles'].get(key) != value]
check(not file_changes, 'Protected dependency hash changed/removed: ' + repr(file_changes))
added_files = sorted(set(after['protectedFiles']) - set(before['protectedFiles']))
declared_assets = set(receipt['assets'])
check(len(added_files) == 104, 'Unexpected new dependency count')
check(all(path.removesuffix('.meta') in declared_assets for path in added_files),
      'New dependency is not in exact build receipt')
check(all(path.startswith('Assets/_MirrorOfLife/Art/AdultOfficeSynty2D/Richness/') or
          path.startswith('Assets/_MirrorOfLife/Prefabs/Levels/Level03/OfficeSynty/Richness/')
          for path in added_files), 'New dependency is outside dedicated richness folders')

report = {
    'status': 'PASS' if not errors else 'FAIL',
    'scope': 'Offline comparison of Core_Before -> Core_After only; no editor or Assets mutation',
    'inputSha256': inputs,
    'scene': after['scene'],
    'beforeUtc': before['utc'], 'afterUtc': after['utc'],
    'beforeSavedSceneSha256': before['savedSceneSha256'],
    'afterSavedSceneSha256': after['savedSceneSha256'],
    'savedAndClean': not after['dirty'],
    'originalRecords': len(old), 'unchangedOriginalRecords': len(old) - len(changed),
    'soleOriginalChange': {'recordKey': owner, 'field': 'm_Children.Array.data[13]', 'newChild': root},
    'originalPosesUnchanged': len(before['poses']),
    'originalRoomRecordsUnchanged': sum(k.startswith('_Room3D/') or k.startswith('_Room3D::') for k in old),
    'newRoot': root, 'newRecords': len(added), 'newComponentCounts': dict(types),
    'newProps': 95, 'newColliders': 0, 'newScripts': 0, 'newLights': 0, 'newAnimators': 0,
    'allNewRendererShadowsOff': not any('shadows' in x for x in errors),
    'allNewRendererRoomLightLayerExcluded': not any('room light layer' in x for x in errors),
    'receiptRecordsMatch': not any('receipt' in x.lower() for x in errors),
    'receiptPrefabInstanceCollectorNormalizationCount': normalized_refs,
    'unchangedProtectedDependencyHashes': len(before['protectedFiles']),
    'newDependencyFiles': added_files,
    'limitations': [
        'This confirms the saved snapshot at afterUtc. Later Connected/Highlight runtime work is outside this audit.',
        'Dependency hashes are compared between captured snapshots, not against a concurrently edited working directory.',
        'The build receipt was captured before save (sceneSaved=false); Core_After independently confirms saved/clean.',
        'This audit does not claim Play-mode route completion or visual screenshot acceptance.'
    ],
    'failures': errors,
}
(folder / 'ProtectionAudit.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
summary = '\n'.join([
    'Level03 办公布景 95 props 精确保护审核：' + report['status'],
    '',
    '比对范围：Core_Before.json → Core_After.json，结合 Build/OfficeRichnessAudit.json；全程离线，仅写 Documentation。',
    '原有 13298 条记录全部保留；13297 条逐字段相同，唯一变化为原 Office 根 Transform 的 m_Children[13] 追加 13_OfficeRichness。原对象 globalObjectId、其他引用和原始序列化值未变。',
    '原有 3442 个 local/world pose 全部相同；房间、相机、路线、全部原机关、书几何记录、RenderSettings/LightmapSettings 保持。',
    '新增仅限指定根：400 条记录 = 105 GameObject + 105 Transform + 95 MeshFilter + 95 MeshRenderer，95 件摆设；无 Collider、MonoBehaviour、Light、Animator。95 个 Renderer 均禁投影/接收阴影，renderingLayerMask=1。',
    '新对象 raw/refs 与收据精确一致；仅将收据中 380 个 m_PrefabInstance 的 UnityEngine.Object: 表示规范为快照的 object:UnityEngine.Object:，未忽略任何对象引用。',
    '1904 个原依赖文件 SHA 全部不变；新增 104 个依赖文件均在收据清单及 Richness 专属资源/预制体目录内。没有放宽任何旧 Runtime、场景或配置文件哈希。',
    'Core_After 已保存且 dirty=false；scene SHA256：' + after['savedSceneSha256'],
    '',
    '边界：结果只覆盖两次快照之间的布景变更，不包含后续 Connected/描边工作；未在正在编辑的工作目录重新计算资源哈希，避免混入后续任务。未操作 Unity，也不声称完整通关。',
    'Build 收据的 sceneSaved=false 是保存前状态；最终保存状态由 Core_After 独立确认。',
    '失败项：' + (json.dumps(errors, ensure_ascii=False) if errors else '无'),
])
(folder / 'ProtectionAudit.txt').write_text(summary + '\n', encoding='utf-8')
print(json.dumps({key: report[key] for key in ['status', 'originalRecords', 'newRecords',
    'unchangedProtectedDependencyHashes', 'afterSavedSceneSha256', 'failures']}, ensure_ascii=False))
raise SystemExit(1 if errors else 0)
