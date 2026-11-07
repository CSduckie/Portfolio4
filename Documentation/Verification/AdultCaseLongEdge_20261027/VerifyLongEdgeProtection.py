"""Exact offline audit of the frozen long-edge suitcase subtask; no Unity/Assets writes."""
import copy,hashlib,json,math,pathlib,re,sys,xml.etree.ElementTree as ET
ROOT=pathlib.Path(__file__).resolve().parents[3]
TASK=ROOT/'Documentation/Verification/AdultCaseLongEdge_20261027'
def load(p):return json.loads(pathlib.Path(p).read_text(encoding='utf-8-sig'))
def sha(p):
    p=pathlib.Path(p);return hashlib.sha256(p.read_bytes()).hexdigest() if p.is_file() else None
def norm(v):
    if isinstance(v,dict):return {k:0 if k=='instanceID' else norm(x) for k,x in v.items()}
    if isinstance(v,list):return [norm(x) for x in v]
    return v
def raw(v):return norm(json.loads(v) if isinstance(v,str) else v)
def refs(v):return {k:'null' if x is None or x=='null' else x if x.startswith(('scene:','asset:','object:')) else 'object:'+x for k,x in v.items()}
def rec(v):return {'raw':raw(v['raw']),'refs':refs(v['refs'])}
def body(v):return next(iter(v.values()))
def under(k,p):return k.split('::')[0]==p or k.split('::')[0].startswith(p+'/')
def fields(a,b):return {k for k in set(a)|set(b) if a.get(k)!=b.get(k)}
b=load(TASK/'AfterFrames_Core.json');a=load(TASK/'Core_Saved.json')
r=load(TASK/'Build/SuitcaseLongEdgeIntegration.json');c=load(TASK/'TargetBasisCorrection.json');m=load(TASK/'ImportedMotionContract.json')
prior=load(ROOT/'Documentation/Verification/AdultOfficeHingedDoors_20261027/Core_Saved.json')
errors=[]
def check(ok,msg):
    if not ok:errors.append(msg)
PICK='_Room3D/StudentSupplies/SuitcasePickup';BAG='_MirrorWorld/Level03_Adult/WorkSuitcase_Inventory'
DOCS='_Room3D/AdultSupplies/WorkDocuments';ROOTS=[PICK+'/AdultVisual',BAG+'/AdultPackingVisual']
check(len(b['objects'])==len(a['objects'])==13315 and b['savedSceneSha256'].lower()=='64b2ac137e0f2a2ae76329f5cb807a2355d4fe2afddbb88ce052f2d36f4380b3','Wrong frame-stage baseline')
check(not a['dirty'] and a['scene']==b['scene']==r['scene'],'Scene identity/clean state')
check(sha(ROOT/a['scene'])==a['savedSceneSha256'].lower(),'Saved scene changed since snapshot')
expected=copy.deepcopy(b['objects'])
allowed={PICK+'::UnityEngine.Transform[0]':['m_Children'],BAG+'::UnityEngine.Transform[0]':['m_Children'],
 PICK+'::MirrorOfLife.AdultSuitcasePickup[0]':['caseVisual','lidPivot','packingTarget','floorEulerOffset','lidOpenEuler'],
 '_Systems::MirrorOfLife.AdultSuitcaseController[0]':[],PICK+'::MirrorOfLife.LabInteractable[0]':['visual'],DOCS+'::MirrorOfLife.LabInteractable[0]':[]}
for part in ['BlueShell','Handle']:
 for typ in ['MeshFilter','MeshRenderer']:allowed[BAG+'/'+part+'::UnityEngine.'+typ+'[0]']=[]
check(len(r['sceneChanges'])==10 and {x['recordKey'] for x in r['sceneChanges']}==set(allowed),'Unexpected receipt changes')
for x in r['sceneChanges']:
 k=x['recordKey'];old={'raw':raw(x['rawBefore']),'refs':refs(x['refsBefore'])};new={'raw':raw(x['rawAfter']),'refs':refs(x['refsAfter'])}
 check(x['allowedFields']==allowed[k],'Unexpected allowed fields: '+k)
 check(rec(expected[k])==old,'Receipt before mismatch: '+k)
 check(fields(body(old['raw']),body(new['raw']))<=set(allowed[k]),'Unauthorized raw field: '+k)
 check({v.split('.Array.')[0] for v in fields(old['refs'],new['refs'])}<=set(allowed[k]),'Unauthorized reference: '+k)
 expected[k].update(new)
pickup=body(expected[PICK+'::MirrorOfLife.AdultSuitcasePickup[0]']['raw'])
check(pickup['lidOpenEuler']=={'x':0.,'y':0.,'z':-110.},'Lid must use measured imported local Z=-110')
check(pickup['cancelSearchRadius']==1.5 and pickup['enablePackingWorkflow'] is True,'Existing packing/safe cancellation changed')

check([x['path'] for x in r['deletedRoots']]==ROOTS and [x['path'] for x in r['createdRoots']]==ROOTS,'Visual replacement boundary')
deleted=set();created={};target_keys=[]
for tree in r['deletedRoots']:
 keys={k for k in b['objects'] if under(k,tree['path'])};check(keys==set(tree['records']),'Deleted tree completeness')
 for k in keys:
  check(rec(b['objects'][k])==rec(tree['records'][k]),'Old visual receipt mismatch: '+k);expected.pop(k)
 deleted.update(keys)
before=raw(c['before']);after=raw(c['after'])
check(c['deltaEuler']==[-90,0,0] and fields(body(before),body(after))=={'m_LocalRotation'},'Target correction must only rotate local X=-90')
q=body(before)['m_LocalRotation'];s=math.sqrt(.5)
product={'x':s*(q['x']-q['w']),'y':s*(q['y']-q['z']),'z':s*(q['z']+q['y']),'w':s*(q['w']+q['x'])}
check(max(abs(product[k]-body(after)['m_LocalRotation'][k]) for k in product)<.000001,'Target correction is not Q imported * Qx(-90)')
for tree in r['createdRoots']:
 for k,v in tree['records'].items():
  value=rec(v);check(under(k,tree['path']),'New tree escaped root')
  if '/ContentsTarget.001::UnityEngine.Transform[0]' in k:
   check(value['raw']==before,'Target original imported pose mismatch');value['raw']=after;target_keys.append(k)
  created[k]=value
  actual=a['objects'].get(k)
  check(actual is not None and rec(actual)==value,'New visual/target correction mismatch: '+k)
  if actual:check(actual['type'] in ['UnityEngine.GameObject','UnityEngine.Transform','UnityEngine.MeshFilter','UnityEngine.MeshRenderer'],'Unexpected new component: '+k)
check(len(deleted)==len(created)==84 and len(target_keys)==2,'Expected exact 40+44 visual records and 2 targets')
check(set(a['objects'])==set(expected)|set(created),'Unexpected object creation/deletion')
changed=[]
for k,v in expected.items():
 check(a['objects'].get(k)==v,'Protected original record differs: '+k)
 if a['objects'].get(k)!=b['objects'][k]:changed.append(k)
for k,v in b['poses'].items():
 if not any(under(k,p) for p in ROOTS):check(a['poses'].get(k)==v,'Protected original pose changed: '+k)
for section in ['books','renderSettings','savedRenderAndLightmapSettings']:check(a[section]==b[section],'Protected section differs: '+section)
# Cumulative comparison includes exactly the previous five frame hides, not new effects.
frames=load(TASK/'FrontFrameRemoval.json')
for x in frames['frames']:
 k=x['path']+'::UnityEngine.MeshRenderer[0]';want=copy.deepcopy(prior['objects'][k]);body(want['raw'])['m_Enabled']=False
 check(a['objects'][k]==want,'Front frame changed beyond enabled=false: '+k)
frameproof=load(TASK/'FrontFrames_ProtectionAudit.json')
check(frameproof['passed'] and not frameproof['errors'],'Frame phase proof missing')
prefabproof=next(x for x in frameproof['fileProofs'] if x['path']==frames['prefab'])
check(sha(ROOT/frames['prefab'])==prefabproof['afterSHA256'],'Frame composition prefab changed after five-field audit')

# Corrected target rotations must also be saved in both independent prefabs.
check({x['prefab'] for x in c['prefabs']}=={r['prefab3D'],r['prefab2D']},'Correction prefab set')
for x in c['prefabs']:
 check(raw(x['before'])==before and raw(x['after'])==after,'Prefab target correction receipt')
 key=next(k for k in target_keys if a['objects'][k]['refs']['m_CorrespondingSourceObject'].startswith('asset:'+x['prefab']+'#'))
 fid=a['objects'][key]['refs']['m_CorrespondingSourceObject'].rsplit(':',1)[1]
 text=(ROOT/x['prefab']).read_text(encoding='utf-8-sig')
 block=re.search(r'^--- !u!4 &'+re.escape(fid)+r'\r?\n(.*?)(?=^---|\Z)',text,re.M|re.S)
 check(block is not None,'Target Transform missing in prefab '+x['prefab'])
 if block:
  for name in ['m_LocalRotation','m_LocalPosition','m_LocalScale']:
   match=re.search(r'^  '+name+r': \{([^}]+)\}',block.group(1),re.M)
   vals={part.split(':')[0].strip():float(part.split(':')[1]) for part in match.group(1).split(',')} if match else {}
   check(set(vals)==set(body(after)[name]) and all(abs(vals[k]-body(after)[name][k])<.000001 for k in vals),'Prefab target '+name+' mismatch: '+x['prefab'])

file_changes=[]
for path,h in b['protectedFiles'].items():
 current=sha(ROOT/path)
 if current!=h.lower():file_changes.append(path)
 check(current==h.lower(),'Original protected file changed: '+path)
for path,h in r['preservedAssets'].items():check(sha(ROOT/path)==h.lower(),'Guarded old material/model/prefab changed: '+path)
sourcehash='dc80f32b7d915e22d1242b194538408d38fe53e098217cfe29edf32c6f8c0c94'
check(r['sourceSha256'].lower()==r['importedSha256'].lower()==m['sourceSHA256'].lower()==sourcehash,'Frozen FBX hash contract')
check(sha(r['sourceFbx'])==sha(ROOT/r['importedFbx'])==sourcehash,'Source/imported model bytes')
check(m['lidDeltaEuler']==[0,0,-110] and m['targetBasisCorrectionEuler']==[-90,0,0] and m['documentScale']==.7,'Imported motion contract')
assets={r['importedFbx'],r['prefab3D'],r['prefab2D']};assets|={x+'.meta' for x in list(assets)}
check(set(a['protectedFiles'])-set(b['protectedFiles'])==assets,'Unexpected new scene asset dependencies')
for path in assets:check(sha(ROOT/path)==a['protectedFiles'].get(path),'New dependency changed after final snapshot: '+path)
check(r['rootTRSUnchanged'] and r['originalCollidersUnchanged'] and r['newColliders']==r['newRuntimeComponents']==0,'Integration functional geometry guard')
for axis in ['min','max']:check(max(abs(x-y) for x,y in zip(r['originalBounds3D'][axis],r['importedBounds3D'][axis]))<=.003,'Closed 3D geometry bounds')
test=ET.parse(TASK/'LongEdge_Packing8_PlayTests.xml').getroot();cases=test.findall('.//test-case')
test_summary={'cases':len(cases),'passed':sum(x.get('result')=='Passed' for x in cases),'failed':sum(x.get('result')=='Failed' for x in cases)}
check(test_summary=={'cases':8,'passed':8,'failed':0},'Expected 8/8 native packing results')
report={'passed':not errors,'errors':errors,'scope':'Frozen long-edge suitcase + prior five frame hides only; excludes subsequent highlight/connected-case tasks.',
 'baseline':{'path':'AfterFrames_Core.json','sha256':sha(TASK/'AfterFrames_Core.json'),'sceneSHA256':b['savedSceneSha256'],'records':len(b['objects'])},
 'final':{'path':'Core_Saved.json','sha256':sha(TASK/'Core_Saved.json'),'sceneSHA256':a['savedSceneSha256'],'dirty':a['dirty'],'records':len(a['objects'])},
 'strictOriginalRecordsOutsideTwoVisualTrees':len(expected),'changedOutsideVisualTrees':changed,'replacedVisualRecords':len(created),'exactTargetRotationCorrections':target_keys,
 'allOriginalNonvisualPosesUnchanged':not any(e.startswith('Protected original pose') for e in errors),'protectedFiles':len(b['protectedFiles']),'originalFileChanges':file_changes,
 'guardedOldAssets':len(r['preservedAssets']),'newDependencyFiles':len(assets),'newModelSHA256':sourcehash,'productionRuntimeChanged':False if not file_changes else 'See exact file changes',
 'nativePackingTests':test_summary,'receiptHashes':{'integration':sha(TASK/'Build/SuitcaseLongEdgeIntegration.json'),'targetBasis':sha(TASK/'TargetBasisCorrection.json'),'motionContract':sha(TASK/'ImportedMotionContract.json')},
 'notes':['No entire Pickup/script exemption. The only changed original field outside visual trees is the measured lidOpenEuler, while references still point to the exact same functional paths.',
 'Target local position/scale are exact; only two rotations are Q imported * Qx(-90). Prefab numeric text is checked at 1e-6 serialization precision; scene snapshots are exact.',
 'This audit does not claim full route traversal. The native XML proves the eight listed packing tests only.']}
(TASK/'ProtectionAudit.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps({'passed':not errors,'errors':errors,'report':str(TASK/'ProtectionAudit.json')},ensure_ascii=False))
sys.exit(0 if report['passed'] else 1)
