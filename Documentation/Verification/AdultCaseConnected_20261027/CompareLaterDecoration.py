"""Independent later-decoration snapshot delta. Never changes the frozen installation verdict."""
import copy, hashlib, json
from pathlib import Path
P = Path(__file__).resolve().parent
def load(n): return json.loads((P / n).read_text(encoding='utf-8-sig'))
def sha(n): return hashlib.sha256((P / n).read_bytes()).hexdigest()
a, f = load('Core_After.json'), load('Core_Final.json')
art = '_MirrorWorld/_AdultOfficeSynty_Level03'
aa = {v['globalObjectId']: (k, v) for k, v in a['objects'].items()}
ff = {v['globalObjectId']: (k, v) for k, v in f['objects'].items()}
errors = []
def check(ok, message):
    if not ok: errors.append(message)
def canonical(record, snapshot):
    v = copy.deepcopy(record)
    for k, value in v['refs'].items():
        if value.startswith('scene:') and value[6:] in snapshot['objects']:
            v['refs'][k] = 'sceneGlobalId:' + snapshot['objects'][value[6:]]['globalObjectId']
    return v
check(len(aa) == len(a['objects']) and len(ff) == len(f['objects']), 'Nonunique globalObjectId')
removed = [(k, v) for g, (k, v) in aa.items() if g not in ff]
added = [(k, v) for g, (k, v) in ff.items() if g not in aa]
check(len(removed) == 76 and not added, 'Unexpected later creation/deletion count')
check(all(k.startswith(art + '/') and v['type'] in ['UnityEngine.GameObject', 'UnityEngine.Transform', 'UnityEngine.MeshFilter', 'UnityEngine.MeshRenderer'] for k, v in removed), 'Removal outside decorative components')
deleted_ids = {v['globalObjectId'] for k, v in removed}
changed = []; shifted = []; preserved_core = 0
raw_allowed = {
 art + '/02_Meeting/SM_Prop_Whiteboard_01::UnityEngine.Transform[0]': (2.86750864982605, 1.6399999856948853),
 art + '/13_OfficeRichness/02_Meeting/R009_SM_Prop_Poster_Stocks_01::UnityEngine.Transform[0]': (2.867508888244629, 1.6699999570846558)}
parent_allowed = {art + s + '::UnityEngine.Transform[0]' for s in ['/03_Workstations', '/11_OfficeDetails/03_Workstations', '/13_OfficeRichness/03_Workstations']}
def children(refs):
    keys = sorted((k for k in refs if k.startswith('m_Children.Array.data[')), key=lambda k: int(k.split('[')[1].split(']')[0]))
    return [refs[k] for k in keys]
for gid, (k, v) in aa.items():
    if gid not in ff: continue
    fk, fv = ff[gid]
    if k != fk: shifted.append({'beforePath': k, 'afterPath': fk, 'globalObjectId': gid})
    old, new = canonical(v, a), canonical(fv, f)
    sensitive = 'Collider' in v['type'] or v['type'] == 'UnityEngine.Camera' or 'MonoBehaviour' in v['raw']
    if sensitive:
        preserved_core += 1; check(k == fk and old == new, 'Original physics/camera/script changed: ' + k)
    if old == new: continue
    if k in raw_allowed:
        before_y, after_y = raw_allowed[k]; want = copy.deepcopy(old)
        check(want['raw']['Transform']['m_LocalPosition']['y'] == before_y, 'Wrong measured before Y: ' + k)
        want['raw']['Transform']['m_LocalPosition']['y'] = after_y
        check(want == new, 'Change beyond exact decorative Y: ' + k)
        changed.append({'recordKey': k, 'kind': 'Decorative local Y', 'before': before_y, 'after': after_y})
    elif k in parent_allowed:
        want = copy.deepcopy(old)
        remaining = [x for x in children(want['refs']) if x.removeprefix('sceneGlobalId:') not in deleted_ids]
        want['refs'] = {x: y for x, y in want['refs'].items() if not x.startswith('m_Children.Array.data[')}
        want['refs'].update({'m_Children.Array.data[%d]' % n: x for n, x in enumerate(remaining)})
        check(want == new, 'Parent changed beyond exact deleted-child removal: ' + k)
        changed.append({'recordKey': k, 'kind': 'Child list removes deleted decorative transforms', 'beforeChildren': len(children(old['refs'])), 'afterChildren': len(remaining)})
    else: check(False, 'Unclassified later stable-object change: ' + k)
check(len(changed) == 5 and len(shifted) == 12, 'Unexpected later-change/shift count')
changed_paths = {x['recordKey'].split('::')[0] for x in changed if x['kind'] == 'Decorative local Y'}
for gid, (k, v) in aa.items():
    if gid not in ff or v['type'] != 'UnityEngine.Transform': continue
    old_path, new_path = k.split('::')[0], ff[gid][0].split('::')[0]
    old, new = a['poses'][old_path], f['poses'][new_path]
    if old_path in changed_paths:
        check(all(old[x] == new[x] for x in ['localRotation', 'localScale', 'worldRotation', 'worldScale']), 'Decorative pose scale/rotation changed: ' + old_path)
        check(all(old[x][i] == new[x][i] for x in ['localPosition', 'worldPosition'] for i in [0, 2]), 'Decorative horizontal pose changed: ' + old_path)
    else: check(old == new, 'Later original pose changed: ' + old_path)
for name in ['protectedFiles', 'books', 'renderSettings', 'savedRenderAndLightmapSettings']:
    check(a[name] == f[name], 'Later protected section changed: ' + name)
check(not f['dirty'] and a['scene'] == f['scene'], 'Final snapshot is not clean/same scene')
report = {'status': 'PASS' if not errors else 'FAIL', 'failures': errors,
 'scope': 'Later decoration edits only, Core_After -> Core_Final; separate from frozen Connected install proof',
 'afterUtc': a['utc'], 'finalUtc': f['utc'], 'afterSceneSha256': a['savedSceneSha256'], 'finalSceneSha256': f['savedSceneSha256'],
 'inputSha256': {n: sha(n) for n in ['Core_After.json', 'Core_Final.json']},
 'removedDecorationRecords': len(removed), 'removedDecorationObjects': [k.split('::')[0] for k, v in removed if v['type'] == 'UnityEngine.GameObject'],
 'addedRecords': len(added), 'stableObjectChanges': changed, 'sameNameIndexPathShifts': shifted,
 'unchangedPhysicsCameraScriptRecords': preserved_core, 'allProtectedDependencyHashesUnchanged': a['protectedFiles'] == f['protectedFiles'],
 'notes': ['Same-name sibling index shifts are resolved using unchanged globalObjectId; scene references are compared by target identity, not waived.',
           'No current-disk chasing: findings refer to finalUtc only. These later decorative edits were not run through another full Play regression.']}
(P / 'AfterToFinalDecorativeChanges.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
lines = ['后续装饰编辑保护核对：' + report['status'],
 '范围：' + a['utc'] + ' → ' + f['utc'] + '。不覆盖或改变此前 Connected 接入 PASS。',
 '精确变化：白板 local Y 2.86750865 → 1.64；R009 股票海报 local Y 2.86750889 → 1.67。旋转、比例、X/Z 不变。',
 '删除 19 个纯装饰对象（76 记录）：工位一组桌/电脑/椅/纸张共 4 件，11_OfficeDetails 的 D064–D075 共 12 件，13_OfficeRichness 的 R021–R023 共 3 件。完整路径见 JSON。',
 '仅 3 个父节点 child list 同步删除；其余电脑/椅/纸张同名索引 [2]→[1] 是原对象路径重编号，已按 globalObjectId 确认身份与 pose/refs 保持。',
 '全部原 Collider、Camera、MonoBehaviour 配置和引用保持（%d 条）；所有其他原 poses、依赖 SHA、书几何、RenderSettings 保持。' % preserved_core,
 'Core_Final 快照 scene SHA256：' + f['savedSceneSha256'],
 '此结果不宣称最新磁盘布局已重新完整回归；不继续追随后续保存、不恢复这些装饰编辑。',
 '失败项：' + (json.dumps(errors, ensure_ascii=False) if errors else '无')]
(P / 'AfterToFinalDecorativeChanges.txt').write_text('\n'.join(lines) + '\n', encoding='utf-8')
print(json.dumps({'status': report['status'], 'removedObjects': len(report['removedDecorationObjects']), 'stableChanges': len(changed), 'protectedPhysicsCameraScripts': preserved_core, 'failures': errors}, ensure_ascii=False))
raise SystemExit(1 if errors else 0)
