"""Read-only offline final audit; writes only Documentation/ProtectionAudit.json.
Run from repository root after MCP saved the scene and captured Core_Saved.json.
"""
import argparse, copy, hashlib, json, pathlib, re, struct, sys
ROOT = pathlib.Path(__file__).resolve().parents[4]
TASK = ROOT / 'Documentation/Verification/AdultOfficeHingedDoors_20261027'
ARCH = '_MirrorWorld/_AdultOfficeDoorFrames_Level03'
OWNER = '_MirrorWorld/_AdultOfficeSynty_Level03'
NEWART = OWNER + '/12_OfficeLifeDetails'
DOORCS = 'Assets/_MirrorOfLife/Scripts/Runtime/World/LockedDoor.cs'
HINGECS = 'Assets/_MirrorOfLife/Scripts/Runtime/World/LockedDoorHinge.cs'
DOORSHA = '078a83b1421264237f659125dcf6fe8d165945e9797708ce5b79c731249340a1'
HINGESHA = 'e0d9395abac0b0b0344bbe8cf8216544465e2281f4c6d0600d22b1f0dd61e1ff'
def load(p): return json.loads(pathlib.Path(p).read_text(encoding='utf-8-sig'))
def sha(p):
    p = pathlib.Path(p)
    return hashlib.sha256(p.read_bytes()).hexdigest() if p.is_file() else None
def norm(o):
    if isinstance(o, dict): return {k: 0 if k == 'instanceID' else norm(v) for k,v in o.items()}
    if isinstance(o, list): return [norm(v) for v in o]
    return o
def raw(v): return norm(json.loads(v) if isinstance(v,str) else v)
def body(v): return next(iter(v.values()))
def refs(v): return {k:'null' if x is None or x=='null' else x if x.startswith(('scene:','asset:','object:')) else 'object:'+x for k,x in v.items()}
def rec(v): return {'raw':raw(v['raw']), 'refs':refs(v['refs'])}
def under(k,p): return k.split('::')[0]==p or k.split('::')[0].startswith(p+'/')
def f32(v): return struct.unpack('f',struct.pack('f',v))[0]
def assetref(path, fid):
    match=re.search(r'^guid: ([0-9a-f]+)$',(ROOT/(path+'.meta')).read_text(encoding='utf-8-sig'),re.M)
    if not match: raise ValueError('Missing GUID: '+path)
    return 'asset:'+path+'#'+match.group(1)+':'+str(fid)
def fields(a,b): return {k for k in set(a)|set(b) if a.get(k)!=b.get(k)}

parser=argparse.ArgumentParser()
parser.add_argument('--after',default=str(TASK/'Core_Saved.json'))
parser.add_argument('--output',default=str(TASK/'ProtectionAudit.json'))
args=parser.parse_args()
b=load(TASK/'Before/Core_Baseline.json');a=load(args.after)
d=load(TASK/'Build/HingedDoorInstall.json');art=load(TASK/'Build/OfficeLifeDetailsAudit.json')
errors=[]
def check(ok,msg):
    if not ok: errors.append(msg)
check(len(b['objects'])==12968,'Wrong baseline count')
check(b['savedSceneSha256'].lower()=='bad537319330cb5391f0d21fe71a384d5bf0a2abad6e833631edac1bb75ee099','Wrong accepted packing baseline')
check(a['scene']==b['scene']==d['scene']==art['scene'] and not a['dirty'],'Wrong scene or unsaved snapshot')
check(sha(ROOT/a['scene'])==a['savedSceneSha256'].lower(),'Scene changed since saved capture')
expected=copy.deepcopy(b['objects']);added=set();hinge_keys=[];new_pivots=[]
door_records=[k for k,v in b['objects'].items() if v['type']=='MirrorOfLife.LockedDoor']
check(len(d['doors'])==5 and {x['path']+'::MirrorOfLife.LockedDoor[0]' for x in d['doors']}==set(door_records),'Door identity list')
new_assets={d['leafMesh'],d['visualPrefab'],d['architecturePrefab'],HINGECS}

def apply_raw(key,old,new,allow):
    old=raw(old);new=raw(new)
    check(expected[key]['raw']==old,'Receipt before mismatch: '+key)
    check(fields(body(old),body(new))<=set(allow),'Unexpected raw receipt delta: '+key)
    expected[key]['raw']=new

for row in d['doors']:
    p=row['path'];name=p.rsplit('/',1)[-1];group=ARCH+'/'+name+'_Architecture'
    pivot=group+'/PF_OfficeHingedDoor_Visual';leaf=pivot+'/OfficeDoorLeaf'
    check(row['groupPath']==group and row['pivotPath']==pivot and row['leafPath']==leaf,'Unexpected hierarchy: '+name)
    key=p+'::MirrorOfLife.LockedDoor[0]';hk=p+'::MirrorOfLife.LockedDoorHinge[0]'
    body(expected[key]['raw'])['hingeMotion']={'instanceID':0};expected[key]['refs']['hingeMotion']='null'
    apply_raw(key,row['beforeDoor'],row['afterDoor'],['hingeMotion','closedVisuals'])
    expected[key]['refs']['hingeMotion']='scene:'+hk
    expected[key]['refs']['closedVisuals.Array.data[0]']='scene:'+leaf+'::UnityEngine.MeshRenderer[0]'
    check(body(expected[key]['raw'])['closedVisuals']==[{'instanceID':0}], 'Exactly one leaf renderer: '+name)
    go=p+'::GameObject';apply_raw(go,row['beforeGameObject'],row['afterGameObject'],[])
    check('m_Component.Array.data[5].component' not in expected[go]['refs'],'Original component count: '+name)
    expected[go]['refs']['m_Component.Array.data[5].component']='scene:'+hk
    gk=group+'::UnityEngine.Transform[0]';apply_raw(gk,row['beforeGroup'],row['afterGroup'],[])
    check('m_Children.Array.data[4]' not in expected[gk]['refs'],'Original frame child count: '+name)
    expected[gk]['refs']['m_Children.Array.data[4]']='scene:'+pivot+'::UnityEngine.Transform[0]'
    mf=p+'::UnityEngine.MeshFilter[0]';apply_raw(mf,row['beforeFilter'],row['afterFilter'],['m_Mesh'])
    check(body(expected[mf]['raw'])['m_Mesh']=={'instanceID':0},'Old leaf mesh must be null: '+name)
    expected[mf]['refs']['m_Mesh']='null'
    mr=p+'::UnityEngine.MeshRenderer[0]';apply_raw(mr,row['beforeRenderer'],row['afterRenderer'],['m_Enabled'])
    check(body(expected[mr]['raw'])['m_Enabled'] is False,'Old renderer disabled: '+name)
    check(b['objects'][p+'::UnityEngine.BoxCollider[0]']['raw']==raw(row['beforeBox']),'Original gate Box receipt: '+name)
    check(len(row['frames'])==3,'Frame count: '+name)
    for frame,kind in zip(row['frames'],['Left','Right','Top']):
        fp=group+'/OfficeFrame'+kind+'_'+name
        mesh='Assets/_MirrorOfLife/Art/AdultOfficeSynty2D/HingedDoors/Meshes/OfficeHingedFrame_'+kind+'_'+name+'.asset'
        check(frame['path']==fp and frame['newMesh']==mesh,'Frame path/source: '+name+kind)
        fk=fp+'::UnityEngine.MeshFilter[0]';apply_raw(fk,frame['beforeFrame'],frame['afterFrame'],['m_Mesh'])
        expected[fk]['refs']['m_Mesh']=assetref(mesh,4300000);new_assets.add(mesh)
    h=a['objects'].get(hk);check(h is not None,'Missing opt-in hinge: '+name)
    if h:
        check(h['type']=='MirrorOfLife.LockedDoorHinge' and h['raw']==raw(row['hinge']),'Hinge configuration differs from receipt: '+name)
        hb=body(h['raw']);check(hb.get('m_Enabled') is True and hb.get('openDegrees')==-90 and hb.get('openDuration')==f32(.55) and hb.get('closeDuration')==f32(.55) and hb.get('safetyPadding')==f32(.02),'Hinge exact tuning: '+name)
        er={'m_CorrespondingSourceObject':'null','m_PrefabInstance':'null','m_PrefabAsset':'null','m_GameObject':'scene:'+go,'m_Script':assetref(HINGECS,11500000),'door':'scene:'+key,'pivot':'scene:'+pivot+'::UnityEngine.Transform[0]','leaf':'scene:'+leaf+'::UnityEngine.MeshFilter[0]'}
        check(h['refs']==er,'Hinge exact references: '+name)
    visualkeys={pivot+'::GameObject',pivot+'::UnityEngine.Transform[0]',leaf+'::GameObject',leaf+'::UnityEngine.Transform[0]',leaf+'::UnityEngine.MeshFilter[0]',leaf+'::UnityEngine.MeshRenderer[0]'}
    check({k for k in a['objects'] if under(k,pivot)}==visualkeys,'Unexpected visual components: '+name)
    for vk in visualkeys:check(vk in a['objects'],'Missing leaf visual: '+vk)
    if leaf+'::UnityEngine.MeshFilter[0]' in a['objects']:
        check(a['objects'][leaf+'::UnityEngine.MeshFilter[0]']['refs']['m_Mesh']==assetref(d['leafMesh'],4300000),'Leaf mesh reference: '+name)
        rr=a['objects'][leaf+'::UnityEngine.MeshRenderer[0]'];rb=body(rr['raw'])
        check(rb['m_Enabled'] and rb['m_CastShadows']==0 and not rb['m_ReceiveShadows'],'Leaf rendering policy: '+name)
        check([v for k,v in rr['refs'].items() if k.startswith('m_Materials.Array')]==[v for k,v in b['objects'][mr]['refs'].items() if k.startswith('m_Materials.Array')],'Leaf material unchanged: '+name)
    pos=a['poses'].get(pivot,{})
    check(pos and max(abs(x-y) for x,y in zip(pos['worldPosition'],[row['x'],row['floor'],40.425]))<.0001,'New pivot authored position: '+name)
    check(pos and pos['localScale']==[1.,1.,1.] and max(abs(v-1.) for v in pos['worldScale'])<.000001 and abs(abs(pos['worldRotation'][1])-.70710678)<.00001 and abs(abs(pos['worldRotation'][3])-.70710678)<.00001 and abs(pos['worldRotation'][0])+abs(pos['worldRotation'][2])<.00001,'Upright closed unit-scale pivot: '+name)
    added.update(visualkeys);added.add(hk);hinge_keys.append(hk);new_pivots.append(pivot)

# Background addition has a full actual raw/reference receipt, no original-visual exceptions.
check(art['newRoot']==NEWART and art['parent']==OWNER,'Background root boundary')
check(art['originalObjectsUnchanged'] and art['preservedOfficeDetails']==211 and art['protectedRecords']==len(b['objects'])+35,'Builder original/detail assertions')
check(all(art[x]==0 for x in ['addedColliders','addedScripts','addedLights','addedAnimators']),'New background must be pure visual')
pk=OWNER+'::UnityEngine.Transform[0]';before=rec(art['parentBefore']);after=rec(art['parentAfter'])
check(rec(expected[pk])==before,'Background parent before differs from baseline')
check(before['raw']==after['raw'],'Background parent local transform changed')
refdiff=fields(before['refs'],after['refs'])
check(len(refdiff)==1 and all(x.startswith('m_Children.Array.data[') and x not in before['refs'] and after['refs'][x]=='scene:'+NEWART+'::UnityEngine.Transform[0]' for x in refdiff),'Only append one background root')
expected[pk].update(after)
check(len(art['createdRoots'])==1 and art['createdRoots'][0]['path']==NEWART,'Background created-root receipt')
ar=art['createdRoots'][0]['records']
check({k for k in a['objects'] if under(k,NEWART)}==set(ar),'Background subtree exact record set')
for k,v in ar.items():
    check(under(k,NEWART),'Background receipt escaped root')
    actual=a['objects'].get(k)
    check(actual is not None and rec(actual)==rec(v),'Background record differs from receipt: '+k)
    if actual:check(actual['type'] in ['UnityEngine.GameObject','UnityEngine.Transform','UnityEngine.MeshFilter','UnityEngine.MeshRenderer'],'Nonvisual background component: '+k)
added.update(ar);new_assets.update(art['assets'])

check(set(a['objects'])==set(expected)|added,'Unexpected added/deleted scene records')
changed=[]
for k,v in expected.items():
    check(a['objects'].get(k)==v,'Protected original record changed: '+k)
    if b['objects'][k]!=a['objects'].get(k):changed.append(k)
for k,v in b['poses'].items():check(a['poses'].get(k)==v,'Original pose changed: '+k)
for k in ['books','renderSettings','savedRenderAndLightmapSettings']:check(a[k]==b[k],'Protected section changed: '+k)
filechanges=[]
for path,h in b['protectedFiles'].items():
    actual=sha(ROOT/path);wanted=DOORSHA if path==DOORCS else h.lower()
    check(actual==wanted,'Original asset/source changed: '+path)
    if actual!=h.lower():filechanges.append(path)
check(sha(ROOT/HINGECS)==HINGESHA and sha(ROOT/DOORCS)==DOORSHA,'Exact approved Runtime hashes')
new_assets|={p+'.meta' for p in list(new_assets)}
# This existing screen texture becomes a dependency of the new SM_Prop_Clock_02 display.
# It is not a new/rewritten Synty asset, nor a general source-directory exception.
source_screen='Assets/Synty/PolygonOffice/Textures/Sceen_02.png'
source_screen_hashes={source_screen:'b395a16ddb1ca135e34b54094df51a6b75817d07e1474bcdec7c0936375f92b9',source_screen+'.meta':'ac2c5b5fc2cf88aa6621817249f49c7930841652d1e08f2cd9689b91b8f89e37'}
clone='Assets/_MirrorOfLife/Art/AdultOfficeSynty2D/LifeDetails/Materials/M_Life_Screen_02_c17521e9.mat'
screen_guid='57e1ec6591f5f894595fd06d1a4f618c'
check(clone in art['assets'] and screen_guid in (ROOT/clone).read_text(encoding='utf-8-sig') and screen_guid in (ROOT/'Assets/Synty/PolygonOffice/Materials/Misc/Screen_02.mat').read_text(encoding='utf-8-sig'),'Exact source-screen material provenance')
for path,h in source_screen_hashes.items():check(sha(ROOT/path)==h,'Exact newly referenced source texture: '+path)
new_assets.update(source_screen_hashes)
newdeps=set(a['protectedFiles'])-set(b['protectedFiles'])
check(newdeps<=new_assets,'Unexpected new scene dependency: '+str(sorted(newdeps-new_assets)))
for path in newdeps:check(sha(ROOT/path)==a['protectedFiles'][path],'New dependency changed after capture: '+path)
for path in new_assets:check((ROOT/path).is_file(),'Missing declared new asset: '+path)
report={'passed':not errors,'errors':errors,'scope':'Offline exact original scene/component/file protection; Play animation and collision results are separate.',
 'baseline':{'sha256':sha(TASK/'Before/Core_Baseline.json'),'sceneSha256':b['savedSceneSha256'],'records':len(b['objects']),'protectedFiles':len(b['protectedFiles'])},
 'final':{'path':str(pathlib.Path(args.after).resolve()),'sha256':sha(args.after),'sceneSha256':a['savedSceneSha256'],'records':len(a['objects']),'dirty':a['dirty']},
 'receiptHashes':{'doors':sha(TASK/'Build/HingedDoorInstall.json'),'background':sha(TASK/'Build/OfficeLifeDetailsAudit.json')},
 'strictOriginalRecords':len(expected),'approvedChangedOriginalRecords':changed,'newDoorRecords':35,'newBackgroundRecords':len(ar),'newBackgroundProps':art['addedProps'],
 'exactApprovedOriginalFileChanges':filechanges,'newDependencyFiles':len(newdeps),'allOriginalPosesUnchanged':all(a['poses'].get(k)==v for k,v in b['poses'].items()),
 'frozenRoomRecords':sum(under(k,'_Room3D') for k in expected),'frozenMousePackingBooksRoute':'Compared as original records without tolerance or subtree exemptions.',
 'runtimeHashes':{DOORCS:DOORSHA,HINGECS:HINGESHA},'newlyReferencedOriginalSourceAssets':source_screen_hashes,
 'newPivotScalePolicy':'localScale exactly 1; derived world scale tolerance 1e-6 only for five new rotated pivots; all original poses exact.'}
pathlib.Path(args.output).write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps({'passed':not errors,'errorCount':len(errors),'errors':errors[:20],'report':args.output},ensure_ascii=False))
sys.exit(0 if report['passed'] else 1)
