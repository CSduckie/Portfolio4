"""Offline, read-only scene/assets verification. Writes only the requested Docs report.
Run from E:/Portfolio4 with Python; Unity must already have saved Core_Saved.json.
The receipt is evidence, not a broad allowance: its paths/fields/defaults are checked here.
"""
import argparse, copy, hashlib, json, pathlib, struct, sys

ROOT = pathlib.Path(__file__).resolve().parents[4]
TASK = ROOT / 'Documentation/Verification/AdultBriefcaseWorkflow_20261027'
PICK = '_Room3D/StudentSupplies/SuitcasePickup'
BAG = '_MirrorWorld/Level03_Adult/WorkSuitcase_Inventory'
DOCS = '_Room3D/AdultSupplies/WorkDocuments'
VIS3 = PICK + '/AdultVisual'
VIS2 = BAG + '/AdultPackingVisual'
PICKKEY = PICK + '::MirrorOfLife.AdultSuitcasePickup[0]'
OWNERKEY = '_Systems::MirrorOfLife.AdultSuitcaseController[0]'
MOUSE = '_Room3D/AdultSupplies/MousePickup/AdultVisual/Model/AssetRoot/'
MOUSEFBX = 'Assets/_MirrorOfLife/Art/AdultRoom/Models/Pickup_mouse.fbx'
MOUSESHA = '1ca2d7a3c42c7714c6c1f43c58cb4f45e6fdbc36a52c819875f40e6c1c80c5c9'
SUITCASESHA = '14bb1c29d46ca51b4814a17264dbf3ac670be7b87aec8abe0c2a879e7cc68671'
RUNTIME_HASHES = {
 'Assets/_MirrorOfLife/Scripts/Runtime/Items/AdultSuitcasePickup.cs': '6476184e72974b93472d833288e9f7dad16a3592111a6a2e719c81021a20feed',
 'Assets/_MirrorOfLife/Scripts/Runtime/Items/AdultSuitcaseController.cs': '3e92c0c5b3c1fbd729677fbdef44210f8eea54ccc8d28d0f5ffc0b34c0971a6c',
 'Assets/_MirrorOfLife/Scripts/Runtime/Interaction/RoomInteractor.cs': '54372f3cae1984943930e23c574c5123d5a611e51b60ba8462e33396be36d416',
 'Assets/_MirrorOfLife/Scripts/Runtime/Presentation/InventoryHud.cs': 'e0dd156a9114bcc1c750c2d499bda8361c7b37e64c907b2304cb95601843fa59'}

def load(p): return json.loads(pathlib.Path(p).read_text(encoding='utf-8-sig'))
def sha(p):
    p = pathlib.Path(p)
    return hashlib.sha256(p.read_bytes()).hexdigest() if p.is_file() else None
def normal(o):
    if isinstance(o, dict): return {k: 0 if k == 'instanceID' else normal(v) for k, v in o.items()}
    if isinstance(o, list): return [normal(v) for v in o]
    return o
def refs(o):
    return {k: 'null' if v is None or v == 'null' else v if v.startswith(('asset:', 'scene:', 'object:')) else 'object:' + v for k, v in o.items()}
def record(o): return {'raw': normal(o['raw']), 'refs': refs(o['refs'])}
def body(o): return next(iter(o.values()))
def f32(v): return struct.unpack('f', struct.pack('f', v))[0]
def vec(x, y, z): return dict(zip(('x', 'y', 'z'), map(f32, (x, y, z))))
def under(key, path): return key.split('::')[0] == path or key.split('::')[0].startswith(path + '/')
def diff_fields(a, b): return [k for k in sorted(set(a) | set(b)) if a.get(k) != b.get(k)]
def ref_field(k): return k.split('.Array.')[0]
def asset_path(ref): return ref.removeprefix('asset:').split('#')[0]

parser = argparse.ArgumentParser()
parser.add_argument('--after', default=str(TASK / 'Core_Saved.json'))
parser.add_argument('--output', default=str(TASK / 'ProtectionAudit.json'))
args = parser.parse_args()
b = load(TASK / 'Before/Core_Baseline.json')
a = load(args.after)
r = load(TASK / 'Build/SuitcasePackingIntegration.json')
errors = []
def check(ok, message):
    if not ok: errors.append(message)

check(len(b['objects']) == 12896, 'Unexpected baseline record count')
check(b['savedSceneSha256'].lower() == '15c84a3cc9516085759ead04f4140e8617897de01055138eacbaad7672b3b8b7', 'Wrong baseline scene')
check(a['scene'] == b['scene'] == r['scene'] and not a['dirty'], 'Scene identity/clean state')
check(sha(ROOT / a['scene']) == a['savedSceneSha256'].lower(), 'Saved scene no longer matches snapshot')

# Preserve all existing component identity and old fields. Add only exact new defaults.
expected = copy.deepcopy(b['objects'])
defaults = {
 'enablePackingWorkflow': False, 'packedPuzzleId': 'adult_suitcase_packed',
 'heldLocalPosition': vec(.28, -.35, .72), 'heldLocalEuler': vec(0, 180, 0),
 'floorEulerOffset': vec(0, 0, 0), 'lidOpenEuler': vec(-105, 0, 0),
 'documentFlightStartEuler': vec(-65, 0, 0), 'openSeconds': f32(.55),
 'packSeconds': f32(.8), 'closeSeconds': f32(.45), 'placeDistance': 1.,
 'floorClearance': f32(.015), 'documentFlightArc': f32(.22),
 'packedDocumentScale': .5, 'placementMask': {'serializedVersion': '2', 'm_Bits': 4294967291}}
for name in ['placementFloor', 'caseVisual', 'lidPivot', 'packingTarget', 'documentsVisual']:
    defaults[name] = {'instanceID': 0}
    expected[PICKKEY]['refs'][name] = 'null'
body(expected[PICKKEY]['raw']).update(defaults)
body(expected[OWNERKEY]['raw'])['roomPickup'] = {'instanceID': 0}
expected[OWNERKEY]['refs']['roomPickup'] = 'null'
allowed = {
 PICK + '::UnityEngine.Transform[0]': ['m_Children'],
 BAG + '::UnityEngine.Transform[0]': ['m_Children'],
 PICKKEY: ['enablePackingWorkflow', 'caseVisual', 'lidPivot', 'packingTarget', 'documentsVisual', 'placementFloor', 'floorEulerOffset', 'lidOpenEuler', 'packedDocumentScale'],
 OWNERKEY: ['roomPickup'], PICK + '::MirrorOfLife.LabInteractable[0]': ['visual'],
 DOCS + '::MirrorOfLife.LabInteractable[0]': ['requiredItemId']}
for part in ['BlueShell', 'Handle']:
    allowed[BAG + '/' + part + '::UnityEngine.MeshFilter[0]'] = ['m_Mesh']
    allowed[BAG + '/' + part + '::UnityEngine.MeshRenderer[0]'] = ['m_Materials']
check(len(r['sceneChanges']) == len(allowed) and {x['recordKey'] for x in r['sceneChanges']} == set(allowed), 'Receipt change paths')
for change in r['sceneChanges']:
    key = change['recordKey']
    if key not in allowed: continue
    old = {'raw': normal(change['rawBefore']), 'refs': refs(change['refsBefore'])}
    new = {'raw': normal(change['rawAfter']), 'refs': refs(change['refsAfter'])}
    check(change['allowedFields'] == allowed[key], 'Receipt fields: ' + key)
    check(old == record(expected[key]), 'Receipt before differs from baseline/defaults: ' + key)
    check(set(diff_fields(body(old['raw']), body(new['raw']))) <= set(allowed[key]), 'Unexpected raw delta: ' + key)
    check({ref_field(k) for k in diff_fields(old['refs'], new['refs'])} <= set(allowed[key]), 'Unexpected reference delta: ' + key)
    expected[key].update(new)
body(expected[PICKKEY]['raw'])['cancelSearchRadius'] = 1.5
check(body(expected[PICKKEY]['raw'])['enablePackingWorkflow'] is True, 'Workflow not enabled')
check(body(expected[PICKKEY]['raw'])['packedDocumentScale'] == f32(.7), 'Document visual scale')
check(expected[OWNERKEY]['refs']['roomPickup'] == 'scene:' + PICKKEY, 'Original pickup owner binding')
check(body(expected[DOCS + '::MirrorOfLife.LabInteractable[0]']['raw'])['requiredItemId'] == '', 'Documents should be accessible before packing')
check(expected[PICKKEY]['refs']['placementFloor'] == 'scene:_Room3D/Floor::UnityEngine.BoxCollider[0]', 'Floor reference')

# One old pure-visual subtree replaced; one inventory pure-visual subtree added.
check([x['path'] for x in r['deletedRoots']] == [VIS3], 'Deleted subtree boundary')
check([x['path'] for x in r['createdRoots']] == [VIS3, VIS2], 'Created subtree boundary')
removed = set()
for tree in r['deletedRoots']:
    keys = {k for k in b['objects'] if under(k, tree['path'])}
    check(keys == set(tree['records']), 'Deleted subtree records do not match baseline')
    for key in keys:
        check(record(b['objects'][key]) == record(tree['records'][key]), 'Deleted tree before mismatch: ' + key)
        expected.pop(key)
    removed.update(keys)
created = {}
for tree in r['createdRoots']:
    check(all(under(k, tree['path']) for k in tree['records']), 'Created tree escaped its root')
    created.update({k: record(v) for k, v in tree['records'].items()})
for key, value in created.items():
    check(key in a['objects'], 'Missing new visual record: ' + key)
    if key in a['objects']:
        check(a['objects'][key]['type'] in ['UnityEngine.GameObject', 'UnityEngine.Transform', 'UnityEngine.MeshFilter', 'UnityEngine.MeshRenderer'], 'Non-visual component added: ' + key)
        check(record(a['objects'][key]) == value, 'New visual no longer matches receipt: ' + key)
check(len(created) == 84 and len(removed) == 12, 'Unexpected visual tree size')

# Mouse V2 changes geometry inside the same frozen FBX. Only PalmShell adds one slot.
palm = MOUSE + 'Adult_Mouse_PalmShell.001::UnityEngine.MeshRenderer[0]'
graphite = b['objects'][MOUSE + 'Adult_Mouse_Scroll.001::UnityEngine.MeshRenderer[0]']['refs']['m_Materials.Array.data[0]']
body(expected[palm]['raw'])['m_Materials'].append(copy.deepcopy(body(b['objects'][MOUSE + 'Adult_Mouse_Scroll.001::UnityEngine.MeshRenderer[0]']['raw'])['m_Materials'][0]))
expected[palm]['refs']['m_Materials.Array.data[1]'] = graphite
check(set(a['objects']) == set(expected) | set(created), 'Unexpected added/deleted scene records')
changed = []
for key, value in expected.items():
    check(a['objects'].get(key) == value, 'Protected record differs: ' + key)
    if b['objects'].get(key) != a['objects'].get(key): changed.append(key)
for key, pose in b['poses'].items():
    if not under(key, VIS3): check(a['poses'].get(key) == pose, 'Protected pose differs: ' + key)
for section in ['books', 'renderSettings', 'savedRenderAndLightmapSettings']:
    check(a[section] == b[section], 'Protected section differs: ' + section)

# Check original files directly, even when no longer referenced by the final scene.
file_exceptions = dict(RUNTIME_HASHES, **{MOUSEFBX: MOUSESHA})
file_changes = []
for path, original_hash in b['protectedFiles'].items():
    actual_hash = sha(ROOT / path)
    required_hash = file_exceptions.get(path, original_hash).lower()
    check(actual_hash == required_hash, 'Protected file hash: ' + path)
    if actual_hash != original_hash.lower(): file_changes.append(path)
for path, required_hash in file_exceptions.items():
    check(sha(ROOT / path) == required_hash, 'Exact source hash: ' + path)
check(sha(ROOT / 'ArtSource/SharedRoom/Adult/MouseReference_20261027/UnityExport/Models/Pickup_mouse.fbx') == MOUSESHA, 'Mouse delivered source hash')
check(r['sourceSha256'].lower() == r['importedSha256'].lower() == SUITCASESHA, 'Suitcase source receipt hash')
check(sha(r['sourceFbx']) == sha(ROOT / r['importedFbx']) == SUITCASESHA, 'Suitcase imported/source bytes')
contract = 'ArtSource/SharedRoom/Adult/SuitcasePacking_20261027/UnityExport/Suitcase_Packing.json'
check(sha(ROOT / contract) == sha(ROOT / 'Assets/_MirrorOfLife/Art/AdultRoom/SuitcasePacking/Suitcase_Packing.json'), 'Packing contract differs from delivery')
new_assets = {r['importedFbx'], r['prefab3D'], r['prefab2D']}
new_assets.update(asset_path(x['destination']) for x in r['materialClones2D'])
new_assets |= {p + '.meta' for p in list(new_assets)}
check(set(a['protectedFiles']) - set(b['protectedFiles']) == new_assets, 'Unexpected new scene asset dependencies')
for path in new_assets:
    check(sha(ROOT / path) == a['protectedFiles'].get(path), 'New asset changed after snapshot: ' + path)
check(r['rootTRSUnchanged'] and r['originalCollidersUnchanged'] and r['newColliders'] == r['newRuntimeComponents'] == 0, 'Receipt functional geometry protection failed')
for field in ['min', 'max']:
    check(max(abs(x-y) for x,y in zip(r['originalBounds3D'][field], r['importedBounds3D'][field])) <= .003, '3D closed model bounds')
check(not (ROOT / 'Assets/_MirrorOfLife/Scripts/Editor/AdultPackingVisualQA.cs').exists(), 'Temporary QA script still installed')

report = {
 'passed': not errors, 'errors': errors, 'scope': 'Offline scene/component/asset protection; not a replacement for Play input verification.',
 'baseline': {'path': 'Before/Core_Baseline.json', 'sha256': sha(TASK / 'Before/Core_Baseline.json'), 'records': len(b['objects']), 'sceneSha256': b['savedSceneSha256']},
 'final': {'path': str(pathlib.Path(args.after).resolve()), 'sha256': sha(args.after), 'records': len(a['objects']), 'sceneSha256': a['savedSceneSha256'], 'dirty': a['dirty']},
 'receiptSha256': sha(TASK / 'Build/SuitcasePackingIntegration.json'),
 'originalRecordsStrictlyComparedOutsideVisualReplacement': len(expected), 'originalVisualRecordsReplaced': len(removed),
 'newVisualRecordsComparedToReceipt': len(created), 'approvedChangedOriginalRecords': changed,
 'allRemainingOriginalRecordsUnchanged': not any(e.startswith('Protected record') for e in errors),
 'protectedOriginalFiles': len(b['protectedFiles']), 'exactApprovedFileChanges': file_changes,
 'newDependencyFiles': len(new_assets), 'cancelSearchRadius': body(a['objects'][PICKKEY]['raw']).get('cancelSearchRadius'),
 'protectedBooksProjectionAndSettings': all(a[x] == b[x] for x in ['books','renderSettings','savedRenderAndLightmapSettings']),
 'notes': ['All original gameplay/colliders/TRS/IDs except the two exact parent child lists are compared without numerical tolerance.',
           'Only the replaced 3D visual subtree may change existing IDs; new trees match actual integration receipt raw fields and references.',
           'Mouse geometry evidence is the exact source/imported FBX SHA; this offline snapshot does not resample vertices.',
           'The 19 authored terrain edits and known MouseStair issue are preserved; no terrain/slot correction is allowed here.',
           'Tests are reported separately; their evolving fixture source is not used as an allowance for scene differences.']}
pathlib.Path(args.output).write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps({'passed': report['passed'], 'errors': errors, 'report': args.output, 'originalRecords': len(b['objects']), 'newVisualRecords': len(created)}, ensure_ascii=False))
sys.exit(0 if report['passed'] else 1)
