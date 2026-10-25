"""Read frozen FBX inputs and current Unity YAML; write evidence only beside this file."""
from pathlib import Path
import sys, importlib.util, hashlib, json, array
sys.dont_write_bytecode = True
ROOT = Path('E:/Portfolio4')
OUT = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location('fbx_audit_readonly', ROOT/'Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py')
audit = importlib.util.module_from_spec(spec)
spec.loader.exec_module(audit)
OLD = ROOT/'Assets/_MirrorOfLife/Art/AdultRoom'
NEW = ROOT/'ArtSource/SharedRoom/Adult/UnityExport'
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def plain(v):
    if isinstance(v, (list,tuple,array.array)): return [plain(x) for x in v]
    if isinstance(v, bytes): return {'bytesSha256':hashlib.sha256(v).hexdigest()}
    return v
def tree(n, root=False):
    return [n.name, plain(n.values[2:] if root else n.values), [tree(c) for c in n.children]]
def channel_data(f):
    result = {}
    for sid, stack in f.objects.items():
        if stack.name != 'AnimationStack': continue
        layers = [c[1] for c in f.connections if c[0]=='OO' and c[2]==sid]
        nodes = [c[1] for c in f.connections if c[0]=='OO' and c[2] in layers and f.objects[c[1]].name=='AnimationCurveNode']
        curves = {}
        for nid in nodes:
            target = next(c for c in f.connections if c[0]=='OP' and c[1]==nid and c[2] in f.models)
            for c in f.connections:
                if c[0]=='OP' and c[2]==nid and f.objects[c[1]].name=='AnimationCurve':
                    curve=f.objects[c[1]]
                    key=f.path_of(target[2])+'|'+target[3]+'|'+c[3]
                    curves[key] = [tree(child) for child in curve.children]
        result[f.name(stack)]={'properties':plain(stack.props()),'curves':curves}
    return result
def difference(a,b,path=''):
    if type(a)!=type(b): return [path]
    if isinstance(a,dict):
        return [p for k in sorted(set(a)|set(b)) for p in ([path+'/'+k] if k not in a or k not in b else difference(a[k],b[k],path+'/'+k))]
    if isinstance(a,list):
        if len(a)!=len(b): return [path+'/length']
        return [p for i,(x,y) in enumerate(zip(a,b)) for p in difference(x,y,path+'/'+str(i))]
    return [] if a==b else [path]
freeze=ROOT/'Documentation/Verification/AdultCorner_20261023/Export_Freeze_Rev4.json'
frozen=json.loads(freeze.read_text('utf-8'))
assert frozen['revision']==4 and all(sha(Path(r['path']))==r['sha256'] for r in frozen['files'])
old=json.loads((OLD/'Furniture_Animations.json').read_text('utf-8'))
new=json.loads((NEW/'Furniture_Animations.json').read_text('utf-8'))
rows=[]
for p in new['parts']:
    op=next(x for x in old['parts'] if x['id']==p['id'])
    a,b=audit.Fbx(OLD/p['model']),audit.Fbx(NEW/p['model'])
    ac,bc=channel_data(a),channel_data(b)
    geometry=[]; props=[]; materials=[]
    assert set(a.paths)==set(b.paths)
    max_prop_delta=0.
    for path in sorted(a.paths):
        ai,bi=a.paths[path],b.paths[path]
        if [tree(g,True) for g in a.geometry[ai]] != [tree(g,True) for g in b.geometry[bi]]: geometry.append(path)
        if a.models[ai].props()!=b.models[bi].props():
            diffs=difference(plain(a.models[ai].props()),plain(b.models[bi].props()))
            props.append({'path':path,'differentProperties':diffs})
            for key in ['Lcl Translation','Lcl Rotation','Lcl Scaling']:
                av=a.models[ai].props().get(key,[0,0,0]);bv=b.models[bi].props().get(key,[0,0,0])
                max_prop_delta=max(max_prop_delta,max(abs(x-y) for x,y in zip(av,bv)))
        if a.materials[ai]!=b.materials[bi]: materials.append(path)
    takes=b.animations()
    open_take=next(t for t in takes if t['name']==p['openTake'])
    motion_a={name:{k:v for k,v in t['curves'].items() if k.startswith('AssetRoot/Motion|')} for name,t in ac.items()}
    motion_b={name:{k:v for k,v in t['curves'].items() if k.startswith('AssetRoot/Motion|')} for name,t in bc.items()}
    rows.append({'id':p['id'],'oldSha256':a.hash,'newSha256':b.hash,'manifestChangedFields':difference(op,p),
        'sameModelPaths':True,'modelCount':len(a.paths),'sameAllAnimationChannelsAndKeyData':ac==bc,
        'sameMotionAnimationChannelsAndKeyData':motion_a==motion_b,
        'sameFbxModelIDs':all(a.paths[path]==b.paths[path] for path in a.paths),
        'sameFbxGeometryIDs':all([g.values[0] for g in a.geometry[a.paths[path]]]==[g.values[0] for g in b.geometry[b.paths[path]]] for path in a.paths),
        'animationChannelDifferences':difference(ac,bc),'sourceTakeSummary':takes,
        'sourceOpenEndpointCheck':audit.motion_endpoint_check(b,p,open_take),
        'geometryPayloadChangedPaths':geometry,'materialAssignmentsChangedPaths':materials,
        'modelPropertyChanges':props,'maximumLocalTRSScalarDelta':max_prop_delta,
        'oldClosedPose':op['closedTransformUnity'],'newClosedPose':p['closedTransformUnity']})
result={'readOnly':True,'freezeSha256':sha(freeze),'sourceManifestSha256':sha(NEW/'Furniture_Animations.json'),
        'oldUnityManifestSha256':sha(OLD/'Furniture_Animations.json'),'parts':rows}
generated=list((OLD/'AnimatedFurniture').rglob('*.anim'))+list((OLD/'AnimatedFurniture').rglob('*.controller'))+list((ROOT/'Assets/_MirrorOfLife/Prefabs/Rooms/Adult/AnimatedFurniture').glob('*.prefab'))
assert len(generated)==25
baseline={'files':[{'path':str(p.relative_to(ROOT)).replace('\\','/'),'sha256':sha(p),'metaSha256':sha(Path(str(p)+'.meta'))} for p in sorted(generated)]}
(OUT/'GeneratedAssets_BeforePositionPatch.json').write_text(json.dumps(baseline,indent=2)+'\n',encoding='utf-8')
(OUT/'Furniture_Delta_Evidence.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps({'manifestSha256':result['sourceManifestSha256'],'parts':[{k:r[k] for k in ['id','sameAllAnimationChannelsAndKeyData','geometryPayloadChangedPaths','materialAssignmentsChangedPaths','maximumLocalTRSScalarDelta','sourceOpenEndpointCheck']} for r in rows]},ensure_ascii=False))
