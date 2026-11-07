"""Offline exact frame-only audit. No Unity calls or Assets writes."""
import copy, hashlib, json, pathlib, re, sys
ROOT=pathlib.Path(__file__).resolve().parents[3]
TASK=ROOT/'Documentation/Verification/AdultCaseLongEdge_20261027'
BASE=ROOT/'Documentation/Verification/AdultOfficeHingedDoors_20261027/Core_Saved.json'
def load(p):return json.loads(pathlib.Path(p).read_text(encoding='utf-8-sig'))
def sha(p):return hashlib.sha256(pathlib.Path(p).read_bytes()).hexdigest()
b=load(BASE);a=load(TASK/'AfterFrames_Core.json');r=load(TASK/'FrontFrameRemoval.json')
errors=[]
def check(ok,msg):
    if not ok:errors.append(msg)
check(len(b['objects'])==len(a['objects'])==13315 and set(b['objects'])==set(a['objects']),'Original object set changed')
check(not a['dirty'] and a['scene']==b['scene']==r['scene'],'Scene identity/clean state')
check(sha(TASK/'Before/Level03.unity.backup')==b['savedSceneSha256'].lower(),'Original scene backup differs from previous accepted snapshot')
check(sha(ROOT/a['scene'])==a['savedSceneSha256'].lower(),'Saved scene differs from frame snapshot')
expected_paths={'_MirrorWorld/_AdultOfficeDoorFrames_Level03/Door_'+i+'_Architecture/OfficeFrameLeft_Door_'+i for i in 'ABCDE'}
check(len(r['frames'])==5 and {v['path'] for v in r['frames']}==expected_paths,'Unexpected renderer list')
expected=copy.deepcopy(b['objects']);targets=[]
for row in r['frames']:
    key=row['path']+'::UnityEngine.MeshRenderer[0]'
    before=json.loads(row['before']);after=json.loads(row['after'])
    check(before==b['objects'][key]['raw'],'Frame receipt before mismatch: '+key)
    changed=copy.deepcopy(before);changed['MeshRenderer']['m_Enabled']=False
    check(after==changed and before['MeshRenderer']['m_Enabled'] is True,'Only enabled true->false allowed: '+key)
    expected[key]['raw']=after
    source=b['objects'][key]['refs']['m_CorrespondingSourceObject']
    guid,fid=source.rsplit('#',1)[1].split(':')
    targets.append({'recordKey':key,'fileID':fid,'guid':guid})
for key,value in expected.items():check(a['objects'].get(key)==value,'Unexpected original record change: '+key)
for part in ['poses','books','renderSettings','savedRenderAndLightmapSettings','protectedFiles']:
    check(a[part]==b[part],'Unexpected snapshot section change: '+part)

# Unity represents these renderer changes as five prefab overrides. Removing exactly
# those five four-line byte blocks must reconstruct each original file byte-for-byte.
file_proofs=[]
for before,current in [(TASK/'Before/Level03.unity.backup',ROOT/a['scene']),
                       (TASK/'Before/Architecture.prefab.backup',ROOT/r['prefab'])]:
    old=before.read_bytes();new=current.read_bytes();cleaned=new
    newline=b'\r\n' if b'\r\n' in new else b'\n'
    for target in targets:
        lines=['    - target: {fileID: '+target['fileID']+', guid: '+target['guid']+', type: 3}',
               '      propertyPath: m_Enabled','      value: 0','      objectReference: {fileID: 0}']
        block=newline.join(s.encode('ascii') for s in lines)+newline
        check(cleaned.count(block)==1,'Expected one exact override in '+str(current)+': '+target['fileID'])
        cleaned=cleaned.replace(block,b'')
    check(cleaned==old,'Other bytes changed in '+str(current))
    file_proofs.append({'path':str(current.relative_to(ROOT)).replace('\\','/'),'beforeSHA256':sha(before),'afterSHA256':sha(current),'exactEnabledOverrideCount':5,'removingOnlyThoseOverridesReconstructsOriginalBytes':cleaned==old})
file_changes=[]
for path,h in b['protectedFiles'].items():
    f=ROOT/path
    current=sha(f) if f.is_file() else None
    if current!=h.lower():file_changes.append(path)
    check(current==h.lower(),'Protected file changed: '+path)
report={'passed':not errors,'errors':errors,'scope':'Frame-only stage, before long-edge case import.',
        'baseline':{'path':str(BASE),'sha256':sha(BASE),'sceneSHA256':b['savedSceneSha256'],'records':len(b['objects'])},
        'afterFrames':{'snapshotSHA256':sha(TASK/'AfterFrames_Core.json'),'sceneSHA256':a['savedSceneSha256'],'dirty':a['dirty']},
        'changedSceneRendererCount':5,'changedPrefabRendererCount':5,'targets':targets,'fileProofs':file_proofs,
        'allOtherOriginalRecordsIdentical':not any(e.startswith('Unexpected original record') for e in errors),
        'allOriginalPosesExactlyUnchanged':a['poses']==b['poses'],'protectedFilesCompared':len(b['protectedFiles']),'protectedFileChanges':file_changes,
        'notes':['No camera-derived tolerance was needed; all original poses are exactly equal.',
                 'Scene and composition visual prefab each contain only the same five m_Enabled=0 overrides; original meshes/colliders/hinge components remain unchanged.']}
(TASK/'FrontFrames_ProtectionAudit.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps({'passed':not errors,'errors':errors,'report':str(TASK/'FrontFrames_ProtectionAudit.json')},ensure_ascii=False))
sys.exit(0 if report['passed'] else 1)
