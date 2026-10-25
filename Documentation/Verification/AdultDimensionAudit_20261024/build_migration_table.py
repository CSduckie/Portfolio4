"""Read-only saved-scene migration proposal. Never writes Unity assets."""
from pathlib import Path
import copy, hashlib, json, math, re
import numpy as np
import audit_saved_scenes as a

ROOT=a.ROOT; OUT=Path(__file__).resolve().parent
SCENE=ROOT/'Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity'
inputs={}
def read(path):
 inputs[str(path.relative_to(ROOT)).replace('\\','/')]=hashlib.sha256(path.read_bytes()).hexdigest()
 return a.docs(path)
docs=read(SCENE)
T={i:d for i,d in docs.items() if d['type'] in (4,224)}
prefabs={}; resolved={}
def resolve(i):
 if i in resolved:return resolved[i]
 d=T[i]
 if not d['stripped']:
  g=docs.get(a.ref(d['text'],'m_GameObject'),{})
  r={'local':a.trs(d),'parent':a.ref(d['text'],'m_Father'),'go':a.ref(d['text'],'m_GameObject'),
     'name':a.field(g.get('text',''),'m_Name'),'active':a.field(g.get('text',''),'m_IsActive'),'line':d['line']}
 else:
  corr=a.field(d['text'],'m_CorrespondingSourceObject')
  src=int(re.search(r'fileID: (-?\d+)',corr)[1]); guid=re.search(r'guid: ([a-f0-9]+)',corr)[1]
  asset=a.guids[guid]
  if asset not in prefabs:prefabs[asset]=read(ROOT/asset)
  pd=prefabs[asset];sd=pd[src];sg=a.ref(sd['text'],'m_GameObject');gd=pd[sg]
  inst=a.ref(d['text'],'m_PrefabInstance');it=docs[inst]['text'];mods=a.modifications(it)
  r={'local':a.trs(sd),'parent':int(re.search(r'm_TransformParent: \{fileID: (-?\d+)',it)[1]),'go':None,
     'name':a.field(gd['text'],'m_Name'),'active':a.field(gd['text'],'m_IsActive'),'line':d['line'],
     'prefabInstanceID':str(inst),'sourceTransformID':str(src),'sourceGameObjectID':str(sg),'sourceAsset':asset,'sourceGUID':guid}
  for m in mods:
   if m['target']==src and m['property'].startswith('m_Local'):
    match=re.fullmatch(r'm_Local(Position|Rotation|Scale)\.([xyzw])',m['property'])
    if match:r['local'][match[1]][match[2]]=float(m['value'])
   if m['target']==sg and m['property']=='m_Name':r['name']=m['value']
 resolved[i]=r;return r
def path(i):
 if not i:return ''
 r=resolve(i);return (path(r['parent'])+'/' if r['parent'] else '')+(r['name'] or '?')
def qmul(q,p):
 x,y,z,w=q;X,Y,Z,W=p
 return np.array([w*X+x*W+y*Z-z*Y,w*Y-x*Z+y*W+z*X,w*Z+x*Y-y*X+z*W,w*W-x*X-y*Y-z*Z])
def world(i):
 if not i:return np.eye(4)
 r=resolve(i);return world(r['parent'])@a.matrix(r['local'])
def worldq(i):
 if not i:return np.array([0.,0.,0.,1.])
 r=resolve(i);return qmul(worldq(r['parent']),[r['local']['Rotation'][k] for k in 'xyzw'])
def arr(v):return [round(float(x),10) if abs(float(x))>1e-12 else 0. for x in v]
def obj(v,keys='xyz'):return dict(zip(keys,arr(v)))
def qp(q):
 q=np.array(q,dtype=float);q/=np.linalg.norm(q)
 if q[3]<-1e-12:q=-q
 return obj(q,'xyzw')
D=np.array([[0,0,1,-3.73675],[0,1,0,.015],[-1,0,0,-.45],[0,0,0,1]],float)
QD=np.array([0,math.sqrt(.5),0,math.sqrt(.5)])
def move(v):return obj((D@np.array([v[k] for k in 'xyz']+[1]))[:3])
roots={
 3160328343413584437:'Mirror group; actual functional surface inherits this root once.',
 488131843:'BookProjector_Climb functional root; preserve Book and ProjectionShape child local TRS.',
 73526478:'BookProjector_Islands functional root; preserve Book local X=-.222 and ProjectionShape.',
 1015985628:'Adult mouse functional root; preserve collider/Body local TRS.',
 1817930372:'Work documents functional root; preserve collider/Body local TRS.',
 1878240346:'Suitcase functional root; preserve collider/visual local TRS.',
 177123913562217803:'Saved player spawn; move before Play/Awake initializes cached poses.',
 4478488665504184053:'Enabled legacy floor BoxCollider support; top changes 0 -> .015; keep renderer disabled.',
 1054802949:'Existing room light group, if retained rather than regenerated; move once, preserve photometric parameters.',
 3364004969250127145:'Room-only virtual camera saved pose; do not move the shared Cinemachine rig.'}
keep={
 1120902183:'Retire this legacy slippers wrapper when importing DimensionAlignedExport: the new static model already includes restored slippers. Rigid migration is an alternative only if that new static geometry is deliberately omitted.',
 853456341:'Global Key_Directional affects rendering layer 1 / all culling layers. Keep unchanged to protect 2D lighting; room-specific lighting group migrates separately.',
 1071285649:'_Room3D stays identity; moving this plus re-exported geometry would double-transform the room.',
 171447674:'Adult model wrapper stays identity; re-exported geometry is already rebased.',
 365417112:'StaticRoom wrapper stays identity; use rebased imported FBX.',
 1920699182:'AnimatedFurniture wrapper stays identity when rebuilt from rebased motion manifest.',
 3996590171798446130:'MirrorProjection controller, not a physical plane. Preserve references/scalars.',
 2414928336674507619:'Transition virtual camera zero placeholder: pose copied from active camera at runtime.',
 3058706069760116890:'Transition output camera zero placeholder: initialized by CopyView/SetViewPose at runtime.',
 4478488665740845518:'Unreferenced legacy PlacementPreview; RoomInteractor.preview=0. Runtime preview uses live object pose.',
 256868659:'2D mirror-feed camera: unchanged world pose, lens and target texture.',
 1992235048:'2D playable side camera: unchanged.',
 7760591093990613961:'2D Cinemachine virtual camera: unchanged.'}
def inherited_root(i):
 while i:
  if i in roots:return i
  i=resolve(i)['parent']
 return None
selected=set(roots)|set(keep)
for i in T:
 try:
  if inherited_root(i):selected.add(i)
 except (KeyError,TypeError,AttributeError):pass
rows=[]
for i in sorted(selected,key=path):
 r=resolve(i);w=world(i);q=worldq(i);root=inherited_root(i);changed=root is not None and i not in keep
 nw=D@w if changed else w;nq=qmul(QD,q) if changed else q
 local=copy.deepcopy(r['local']);newlocal=copy.deepcopy(local)
 if changed and i==root:
  pm=world(r['parent']);newlocal['Position']=obj((np.linalg.inv(pm)@nw)[:3,3])
  pq=worldq(r['parent']);pqinv=np.array([-pq[0],-pq[1],-pq[2],pq[3]])/(np.dot(pq,pq))
  newlocal['Rotation']=qp(qmul(pqinv,nq))
 row={'path':path(i),'transformID':str(i),'gameObjectID':str(r['go']) if r['go'] else None,
      'line':r['line'],'parentTransformID':str(r['parent']),'activeSelf':r['active'],
      'action':'set_root_world_TRS' if changed and i==root else 'inherit_root_do_not_edit_local' if changed else 'keep',
      'appliedAtTransformID':str(root) if changed else None,'reason':roots.get(i,keep.get(i,'Inherited rigid transform; local TRS unchanged.')),
      'oldWorldPosition':obj(w[:3,3]),'newWorldPosition':obj(nw[:3,3]),'oldWorldQuaternion':qp(q),'newWorldQuaternion':qp(nq),
      'oldLocalTRS':local,'newLocalTRS':newlocal,'localScaleUnchanged':local['Scale']==newlocal['Scale']}
 for k in ('prefabInstanceID','sourceTransformID','sourceGameObjectID','sourceAsset','sourceGUID'):
  if k in r:row[k]=r[k]
 if i==1120902183:
  row['action']='retire_legacy_wrapper_when_importing_new_static'
  row['alternativeOnlyIfStaticSlippersOmitted']={'worldPosition':obj((D@w)[:3,3]),'worldQuaternion':qp(qmul(QD,q)),
    'warning':'Choose retirement OR alternative rigid migration, never both copies. Default integration choice is retirement.'}
 rows.append(row)

# Actual serialized world-valued LabInteractable fields, including prefab instance overrides.
fields=[]
for i,d in docs.items():
 if d['type']!=114 or 'MirrorOfLife.LabInteractable' not in d['text']:continue
 gid=a.ref(d['text'],'m_GameObject');tid=next((t for t in T if a.ref(T[t]['text'],'m_GameObject')==gid),None)
 if tid is None or inherited_root(tid) is None:continue
 for key in ('homePosition','placedPosition'):
  v=a.inline(a.field(d['text'],key))
  if not v:continue
  zero=all(x==0 for x in v.values());change=key=='homePosition' or not zero
  fields.append({'componentID':str(i),'path':path(tid),'field':key,'old':v,'new':move(v) if change else v,
    'action':'set_world_vector' if change else 'preserve_zero_default','line':d['line'],
    'note':'CarryableBlock caches homePosition in initialization; required for ReturnHome.' if key=='homePosition' else 'LabInteractable.placedPosition has no runtime reader; preserve zero defaults.'})

animInstance=1920699181
newMotionPath=ROOT/'ArtSource/SharedRoom/Adult/DimensionAlignedExport/Furniture_Animations.json'
inputs[str(newMotionPath.relative_to(ROOT)).replace('\\','/')]=hashlib.sha256(newMotionPath.read_bytes()).hexdigest()
newMotion=json.loads(newMotionPath.read_text(encoding='utf-8-sig'))
parts={p['id']:p for p in newMotion['parts']}
targetPart={234744169842489121:'Adult_WorkDesk_Drawer_Upper',8453668781994539146:'Adult_WorkDesk_Drawer_Lower',
            4268789097128444654:'Adult_Archive_Door_Left',9070838160273476370:'Adult_Archive_Door_Right'}
currentClosed={}
aggregate=read(ROOT/'Assets/_MirrorOfLife/Prefabs/Rooms/Adult/AnimatedFurniture/PF_Adult_AnimatedFurniture.prefab')
for partId in targetPart.values():
 currentPath=ROOT/('Assets/_MirrorOfLife/Prefabs/Rooms/Adult/AnimatedFurniture/PF_'+partId+'.prefab')
 current=read(currentPath)
 gid=next(i for i,d in current.items() if d['type']==1 and a.field(d['text'],'m_Name')=='PF_'+partId)
 tid=next(i for i,d in current.items() if d['type']==4 and a.ref(d['text'],'m_GameObject')==gid)
 local=a.trs(current[tid]);effective=copy.deepcopy(local)
 guid=re.search(r'^guid: ([a-f0-9]+)',Path(str(currentPath)+'.meta').read_text(),re.M)[1]
 applied=[]
 for d in aggregate.values():
  if d['type']!=1001:continue
  for m in a.modifications(d['text']):
   hit=re.fullmatch(r'm_Local(Position|Rotation|Scale)\.([xyzw])',m['property'])
   if m['target']==tid and m['guid']==guid and hit:effective[hit[1]][hit[2]]=float(m['value']);applied.append(m)
 currentClosed[partId]={'asset':str(currentPath.relative_to(ROOT)).replace('\\','/'),'sourceRootTransformID':str(tid),
   'sourceRootLocalTRS':local,'effectiveClosedTRSInCurrentAggregate':effective,'aggregateRootOverrides':applied,
   'authoritativeNewClosedTransformUnity':parts[partId]['closedTransformUnity'],
   'note':'Use new package closedTransformUnity directly; no second D. Saved metadata may predate current nested-prefab pose.'}
animmods=a.modifications(docs[animInstance]['text'])
grouped={}
for m in animmods:
 hit=re.fullmatch(r'(homePosition|placedPosition)\.([xyz])',m['property'])
 if hit:grouped.setdefault((m['target'],m['guid'],hit[1]),{})[hit[2]]=float(m['value'])
for (target,guid,key),v in grouped.items():
 asset=a.guids[guid]
 if asset not in prefabs:prefabs[asset]=read(ROOT/asset)
 pd=prefabs[asset];gd=pd.get(a.ref(pd[target]['text'],'m_GameObject'),{}) if target in pd else {}
 partId=targetPart[target];newClosed=parts[partId]['closedTransformUnity']['positionUnity']
 fields.append({'prefabInstanceID':str(animInstance),'sourceComponentID':str(target),'sourceGUID':guid,'sourceAsset':asset,
   'sourceGameObjectName':partId,'partId':partId,'field':key,'old':v,'new':newClosed,'action':'refresh_from_new_package_closedTransformUnity',
   'oldFieldIsAuthoritativePose':False,'doNotUseMechanicalDeltaOfStaleField':move(v),
   'currentEffectiveClosedPosition':currentClosed[partId]['effectiveClosedTRSInCurrentAggregate']['Position'],
   'note':'Old field is stale serialized metadata, NOT current closed pose. Refresh from DimensionAlignedExport/Furniture_Animations.json closedTransformUnity; rebuilding only prefab does not remove scene overrides.'})

surface=next(r for r in rows if r['transformID']=='6255497163212629404')
functional=[str(x) for x in (488131843,73526478,1015985628,1817930372,1878240346)]
contracts=[]
for cid in (488131844,73526479):
 d=docs[cid]
 contracts.append({'componentID':str(cid),'class':'BookProjectionSource','unchangedFields':{key:a.field(d['text'],key) for key in ('projectionScale','worldUnitsPerSourceUnit','previewOrthographicSize','placementMirrorDistance','storeInMirror','projectionShape')}})
cameraDocs=[{'componentID':str(i),'type':d['type'],'sha256':hashlib.sha256(d['text'].encode()).hexdigest()} for i,d in docs.items() if d['type']==20 or d['type']==114 and any(s in d['text'] for s in ('CinemachineCamera','CinemachineFollow','CinemachineRotateWithFollowTarget','CinemachineBrain'))]
world2d=[{'transformID':str(i),'path':path(i),'sha256':hashlib.sha256(T[i]['text'].encode()).hexdigest()} for i in T if not T[i]['stripped'] and path(i).startswith('_MirrorWorld')]
notes=[
 'This is a saved-file proposal only. Revalidate file SHA and live scene before any mutation; no assets were modified.',
 'Do not apply D to _Room3D, _AdultRoom_Model, StaticRoom or AnimatedFurniture wrappers when source FBX/motion roots are already rebased.',
 'Scale, all Body/Book/ProjectionShape local geometry, collider sizes, projection coefficients, camera lens/clip/orthographic/render settings and 2D world remain unchanged.',
 'Actual saved Explorer_Room z=1; CM_Room z=-2.25 is a stale independent saved virtual-camera pose. Migrate its saved pose or let SyncRoomView snap to the migrated target; do not change lens.',
 'Floor BoxCollider is broad 24 x .5 x 21. Pure rigid D gives center(-3.73675,-.235,-.45), yaw90, top .015. It still covers rebased room; do not revive its renderer.',
 'Mirror surface world size remains 6.72 x 3.70 with thickness .12. Level01/02 thickness is .02; thickness adjustment is a separate explicit geometry decision, not part of rigid migration.',
 'Furniture homePosition and placedPosition include stale pre-corner values (drawers old metadata Z=5.815 versus current nested-prefab closed Z=7.83). DO NOT apply D to these fields. Refresh both from the NEW DimensionAlignedExport/Furniture_Animations.json closedTransformUnity position.',
 'New DimensionAlignedExport static geometry already includes restored slippers. Retire legacy independent Slippers wrapper. Its D pose is documented only as an alternative if the new static slippers are omitted.',
 'LabInteractable.placedPosition zero defaults on five functions and mirror remain zero. Do not treat all Vector3 values as positions.',
 'All _MirrorWorld nodes and side/feed camera trees stay fixed, including AdultSpawn and CheckpointService.stageSpawns. A shared PF_CinemachineRig must never be moved as a group.'
]
derived=[
 {'name':'book placement plane','serializedTransform':None,'oldPointUnity':{'x':0,'y':2,'z':6.9},'newPointUnity':{'x':3.16325,'y':2.015,'z':-.45},'oldNormalUnity':[0,0,1],'newNormalUnity':[1,0,0],
  'basis':'RoomInteractor.cs:262; mirror.position - mirror.forward * placementMirrorDistance (1.5). Recomputed on BeginPlacement; do not serialize an extra anchor.'},
 {'name':'stored book / ejection basis','serializedTransform':None,'basis':'CarryableBlock.cs:104-148 stores mirrorSurface reference, computes surface inverse/forward when ejecting. Cached HomePosition/HomeRotation populated before play from migrated root/homePosition.'},
 {'name':'mirror return view','serializedTransform':None,'basis':'MirrorTransition.cs:105-123 and 176-194 uses actual mirror/lens and RoomMotor.GroundedEyePosition; GroundedEyePosition raycasts floor (RoomMotor.cs:35-79). Rigid D preserves the relative pose; no saved return point exists.'},
 {'name':'2D projection plane and checkpoint anchors','action':'keep','basis':'MirrorProjection.cs:424-466 maps mirror-local shape to sideCamera/worldCenter; CheckpointService.cs:15-17 and stageSpawns refer to side world. Do not rotate/translate those.'}
]
for p in ['Assets/_MirrorOfLife/Scripts/Runtime/Interaction/RoomInteractor.cs','Assets/_MirrorOfLife/Scripts/Runtime/Interaction/CarryableBlock.cs','Assets/_MirrorOfLife/Scripts/Runtime/Interaction/LabInteractable.cs','Assets/_MirrorOfLife/Scripts/Runtime/Presentation/MirrorTransition.cs','Assets/_MirrorOfLife/Scripts/Runtime/Presentation/CinemachineRig.cs','Assets/_MirrorOfLife/Scripts/Runtime/Player/RoomMotor.cs','Assets/_MirrorOfLife/Scripts/Runtime/Projection/MirrorProjection.cs','Assets/_MirrorOfLife/Scripts/Runtime/World/CheckpointService.cs']:
 inputs[p]=hashlib.sha256((ROOT/p).read_bytes()).hexdigest()
stable=all(hashlib.sha256((ROOT/p).read_bytes()).hexdigest()==sha for p,sha in inputs.items())
assert stable
assert all(r['localScaleUnchanged'] for r in rows)
assert surface['newWorldPosition']=={'x':4.66325,'y':2.015,'z':-.45}
assert len([r for r in rows if r['transformID'] in functional])==5
report={'status':'READ_ONLY_MIGRATION_PROPOSAL','scene':str(SCENE.relative_to(ROOT)).replace('\\','/'),'inputFilesStable':stable,'inputSHA256':inputs,
 'mappingUnity':'new=(oldZ-3.73675, oldY+.015, -oldX-.45); qNew=Yaw(+90deg)*qOld; scale unchanged',
 'deltaWorldMatrixUnity':D.tolist(),'deltaQuaternionUnity':qp(QD),'notes':notes,'transforms':rows,'serializedWorldFields':fields,
 'derivedRuntimeAnchors':derived,'furnitureCurrentVersusCanonicalClosed':currentClosed,'projectionContractsUnchanged':contracts,'cameraComponentGuards':cameraDocs,
 'mirrorWorldTransformGuards':world2d,'verification':{'mirrorWorldTransformCount':len(world2d),'functionalRoots':5,'transformRecords':len(rows),'scaleUnchanged':True}}
(OUT/'Migration_From_SavedScene.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
lines=['Level03 saved-scene migration proposal (Unity XYZ, metres)',report['mappingUnity'],'Read-only: no Unity/Blender live calls, no Assets edits.','Scene SHA256: '+inputs[report['scene']],'']
lines+=['Cautions:']+['- '+n for n in notes]+['','Apply these roots once; all child local TRS remain unchanged:']
for row in rows:
 if row['action']!='set_root_world_TRS':continue
 lines += [row['path']+' | Transform '+row['transformID'], '  P '+str(row['oldWorldPosition'])+' -> '+str(row['newWorldPosition']), '  Q '+str(row['oldWorldQuaternion'])+' -> '+str(row['newWorldQuaternion']), '  Scale '+str(row['oldLocalTRS']['Scale'])+' unchanged.']
lines+=['','Actual mirror surface inherits FloorMirror root:',str(surface['oldWorldPosition'])+' -> '+str(surface['newWorldPosition']),'Local surface P(0,2,0), Q identity, S(4.8,3.7,.12) unchanged; root S(1.4,1,1) unchanged.','','Serialized world-valued fields:']
for f in fields:
 lines.append((f.get('path') or f.get('sourceGameObjectName') or 'Prefab source')+' | '+f.get('componentID',f.get('sourceComponentID',''))+' | '+f['field']+' | '+str(f['old'])+' -> '+str(f['new'])+' | '+f['action'])
lines+=['','Runtime-derived / excluded anchors:']+[d['name']+': '+d['basis'] for d in derived]
lines+=['','Full JSON contains old/new local TRS, world quaternion, exact IDs, input hashes, unchanged camera component guards and '+str(len(world2d))+' unchanged _MirrorWorld transform guards.']
(OUT/'Migration_From_SavedScene.txt').write_text('\n'.join(lines)+'\n',encoding='utf8')
print(json.dumps({'records':len(rows),'rootWrites':len(roots),'worldFields':len(fields),'2DTransformsUnchanged':len(world2d),'inputFilesStable':stable,'sceneSHA':inputs[report['scene']]},indent=2))
