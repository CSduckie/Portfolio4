"""Read-only Level04 YAML comparison; writes this audit's receipt only, never Assets."""
from pathlib import Path
import hashlib
import json
import re

ROOT = Path('E:/Portfolio4')
OUT = ROOT / 'Documentation/Verification/ElderHomeRevision_20261031'
BEFORE = OUT / 'Backup/Level04_BeforeHomeRevision.unity.txt'
AFTER = ROOT / 'Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity'
RECEIPT = OUT / 'SavedScene_Independent_QA.json'


def ref(value):
    m = re.search(r'fileID:\s*(-?\d+)', value or '')
    return int(m.group(1)) if m else 0


def parse(path):
    text = path.read_bytes().decode('utf-8-sig')
    blocks = {}
    for m in re.finditer(r'^--- !u!(\d+) &(-?\d+)([^\r\n]*)\r?\n(.*?)(?=^--- !u!|\Z)', text, re.M | re.S):
        body = m.group(4)
        fields = {x.group(1): x.group(2).rstrip() for x in re.finditer(
            r'^  ([A-Za-z_][A-Za-z_0-9]*):(.*?)(?=^  [A-Za-z_][A-Za-z_0-9]*:|\Z)', body, re.M | re.S)}
        blocks[int(m.group(2))] = {'class': int(m.group(1)), 'flags': m.group(3),
                                  'raw': m.group(0), 'body': body, 'fields': fields}
    gos = {i: d['fields']['m_Name'].strip() for i, d in blocks.items() if d['class'] == 1}
    transforms = {i: (ref(d['fields'].get('m_GameObject')), ref(d['fields'].get('m_Father')))
                  for i, d in blocks.items() if d['class'] in (4, 224) and 'm_GameObject' in d['fields']}

    def object_path(i):
        go, parent = transforms[i]
        return (object_path(parent) + '/' if parent in transforms else '') + gos.get(go, '<?>')

    paths = {go: object_path(i) for i, (go, _) in transforms.items()}
    for i, d in blocks.items():
        go = i if d['class'] == 1 else ref(d['fields'].get('m_GameObject'))
        d['path'] = paths.get(go, '<scene settings / prefab link>')
    return blocks


def vector(value):
    return {a: float(v) for a, v in re.findall(r'([xyzw]):\s*([-+.eE0-9]+)', value)}


def prefab_records(value):
    pattern = r'^    - target: ([^\r\n]+)\r?\n      propertyPath: ([^\r\n]+)\r?\n      value: ([^\r\n]*)\r?\n      objectReference: ([^\r\n]+)(?:\r?\n|$)'
    records = []
    for m in re.finditer(pattern, value + '\n', re.M):
        records.append({'target': m.group(1), 'propertyPath': m.group(2), 'value': m.group(3),
                        'objectReference': m.group(4), 'raw': m.group(0).rstrip()})
    return records


def stripped_allowed_prefab_records(value):
    for row in prefab_records(value):
        if (ref(row['target']) == 1871617461028737274
                and '03d6edf203d7e4a4895553b588de7600' in row['target']
                and row['propertyPath'] in ('m_Name', 'm_IsActive')):
            value = value.replace(row['raw'], '')
    return '\n'.join(line for line in value.splitlines() if line.strip())


a, b = parse(BEFORE), parse(AFTER)
missing = sorted(set(a) - set(b))
added = sorted(set(b) - set(a))
allowed = {64956647: {'m_Materials'}, 64956648: {'m_Mesh'},
           572444254: {'m_Center', 'm_Size'}, 1071285649: {'m_Children'}}
reviewed, unexpected, automatic_fields, formatting_only = [], [], [], []
raw_changed = []
for i, old in a.items():
    if i not in b:
        continue
    new = b[i]
    if (old['class'], old['flags']) != (new['class'], new['flags']):
        unexpected.append({'id': i, 'reason': 'class or stripped header changed'})
    if old['raw'] == new['raw']:
        continue
    raw_changed.append(i)
    changes = 0
    for field in sorted(set(old['fields']) | set(new['fields'])):
        prior, current = old['fields'].get(field), new['fields'].get(field)
        if prior == current:
            continue
        changes += 1
        row = {'id': i, 'class': old['class'], 'path': old['path'], 'field': field,
               'before': prior, 'after': current}
        if field in allowed.get(i, set()):
            reviewed.append(row)
        elif (i == 1045841294 and old['class'] == 1001 and field == 'm_Modification'
              and stripped_allowed_prefab_records(prior) == stripped_allowed_prefab_records(current)):
            row['scope'] = 'Only the exact previous model root m_Name/m_IsActive prefab overrides.'
            reviewed.append(row)
        else:
            # No newly serialized defaults are assumed harmless. Any addition is reviewed explicitly.
            unexpected.append(row)
            if prior is None:
                automatic_fields.append(row)
    if changes == 0:
        formatting_only.append(i)

two_d = [i for i, d in a.items() if d['path'] == '_MirrorWorld' or d['path'].startswith('_MirrorWorld/')]
two_d_changed = [i for i in two_d if i not in b or a[i]['raw'] != b[i]['raw']]
mirror_paths = {'_Room3D/FloorMirror', '_Room3D/FloorMirror/Enter the mirror'}
mirror = [i for i, d in a.items() if d['path'] in mirror_paths]
mirror_changed = [i for i in mirror if i not in b or a[i]['raw'] != b[i]['raw']]
function_paths = ['_Room3D/ElderSupplies/' + name for name in
                  ['ProjectionBlock_Long', 'ProjectionBlock_Longer', 'BookAnnotations', 'InheritedBat_WalkingSupport']]
function_transforms = [i for i, d in a.items() if d['class'] == 4
                       and d['path'] in function_paths + [x + '/Body' for x in function_paths]]
protected_scripts = [i for i, d in a.items() if d['class'] == 114]
old_children = [int(i) for i in re.findall(r'fileID:\s*(-?\d+)', a[1071285649]['fields']['m_Children'])]
new_children = [int(i) for i in re.findall(r'fileID:\s*(-?\d+)', b[1071285649]['fields']['m_Children'])]
old_model_mods = prefab_records(b[1045841294]['fields']['m_Modification'])
old_model = {r['propertyPath']: r['value'] for r in old_model_mods
             if ref(r['target']) == 1871617461028737274
             and '03d6edf203d7e4a4895553b588de7600' in r['target']}

mirror_transform = next(d for d in b.values() if d['class'] == 4 and d['path'] == '_Room3D/FloorMirror')
surface_transform = next(d for d in b.values() if d['class'] == 4 and d['path'] == '_Room3D/FloorMirror/Enter the mirror')
room_transform = b[1071285649]
ms = vector(mirror_transform['fields']['m_LocalScale'])
ss = vector(surface_transform['fields']['m_LocalScale'])
rs = vector(room_transform['fields']['m_LocalScale'])
mirror_size = {'width': ms['x'] * ss['x'] * rs['x'], 'height': ms['y'] * ss['y'] * rs['y']}
surface_blocks = [d for d in b.values() if d['path'] == '_Room3D/FloorMirror/Enter the mirror']
mirror_refs = [{'class': d['class'], 'mesh': d['fields'].get('m_Mesh'),
                'materials': d['fields'].get('m_Materials'), 'visual': d['fields'].get('visual')}
               for d in surface_blocks if d['class'] in (23, 33, 114)]

checks = {
    'all901OriginalYAMLBlocksRemain': len(a) == 901 and not missing,
    'noOriginalClassOrHeaderChanged': all(i in b and (d['class'], d['flags']) == (b[i]['class'], b[i]['flags']) for i, d in a.items()),
    'onlyExplicitlyAllowedOldFieldsChanged': not unexpected,
    'noUnexplainedFormattingOnlyChanges': not formatting_only,
    'allOriginalGameObjectBlocksIdentical': all(i in b and d['raw'] == b[i]['raw'] for i, d in a.items() if d['class'] == 1),
    'allOriginalMonoBehaviourBlocksIdentical': all(i in b and a[i]['raw'] == b[i]['raw'] for i in protected_scripts),
    'all481Original2DBlocksByteIdentical': len(two_d) == 481 and not two_d_changed,
    'mirrorRootAndSurfaceBlocksByteIdentical': bool(mirror) and not mirror_changed,
    'mirrorWidth6_72Height3_70': abs(mirror_size['width'] - 6.72) < 1e-6 and abs(mirror_size['height'] - 3.7) < 1e-6,
    'allFourFunctionalRootAndBodyTransformsIdentical': len(function_transforms) == 8 and all(a[i]['raw'] == b[i]['raw'] for i in function_transforms),
    'oldModelOnlyRenamedAndDisabled': old_model.get('m_Name') == '_ElderRoom_Model_ArchiveRev7' and old_model.get('m_IsActive') == '0',
    'roomChildrenOnlyAppendNewModel': new_children == old_children + [558508068],
    'onlyTwoExpectedNewPrefabBlocks': added == [558508067, 558508068] and b[558508067]['class'] == 1001 and b[558508068]['class'] == 4,
    'newPrefabUnderOriginalRoomRoot': 'm_TransformParent: {fileID: 1071285649}' in b[558508067]['body'],
    'newStrippedTransformReferencesNewInstance': ref(b[558508068]['fields'].get('m_PrefabInstance')) == 558508067,
    'oldCaneColliderIdentityAndOtherFieldsRemain': all(b[572444254]['fields'].get(k) == v for k, v in a[572444254]['fields'].items() if k not in ('m_Center', 'm_Size')),
    'noUnreviewedSerializedDefaultsAdded': not automatic_fields,
}
report = {
    'status': 'PASS' if all(checks.values()) else 'FAIL', 'checks': checks,
    'scope': 'Read-only comparison of saved scene YAML. Only this receipt is written. No live Unity/Blender access; no Assets changes. This does not test runtime gameplay or compare external prefab contents.',
    'beforeFile': str(BEFORE), 'afterFile': str(AFTER),
    'beforeSHA256': hashlib.sha256(BEFORE.read_bytes()).hexdigest(),
    'afterSHA256': hashlib.sha256(AFTER.read_bytes()).hexdigest(),
    'originalBlockCount': len(a), 'currentBlockCount': len(b),
    'missingOldIDs': missing, 'addedIDs': added, 'changedOldIDs': raw_changed,
    'allowedChanges': reviewed, 'unexpectedChanges': unexpected,
    'newSerializationFields': automatic_fields, 'formattingOnlyChanges': formatting_only,
    'twoDBlockCount': len(two_d), 'twoDChangedIDs': two_d_changed,
    'mirrorBlockCount': len(mirror), 'mirrorChangedIDs': mirror_changed,
    'mirrorSizeMetres': mirror_size, 'mirrorSurfaceReferences': mirror_refs,
    'originalScriptCount': len(protected_scripts), 'functionalTransformIDs': function_transforms,
    'oldModelPrefabRootOverrides': old_model,
    'caneCollider': {k: b[572444254]['fields'][k].strip() for k in ('m_Center', 'm_Size')},
}
RECEIPT.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps({k: report[k] for k in ['status', 'checks', 'originalBlockCount', 'currentBlockCount', 'changedOldIDs', 'twoDBlockCount', 'mirrorSizeMetres', 'unexpectedChanges']}, ensure_ascii=False))
print('Receipt:', RECEIPT)
raise SystemExit(0 if report['status'] == 'PASS' else 1)
