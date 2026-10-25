"""Read-only audit of DimensionAlignedExport; never writes an export or prior evidence.

Run only when the owner announces that the new export package is ready.
"""
from pathlib import Path
import hashlib
import importlib.util
import json
import math
import numpy as np

OUT = Path(__file__).resolve().parent
ROOT = OUT.parents[3]
ADULT = ROOT / 'ArtSource/SharedRoom/Adult'
OLD = ADULT / 'UnityExport'
NEW = ADULT / 'DimensionAlignedExport'
spec = importlib.util.spec_from_file_location('fbx_parser_readonly', ROOT / 'Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py')
P = importlib.util.module_from_spec(spec)
spec.loader.exec_module(P)
D = np.array([[0.,0.,1.,-3.73675],[0.,1.,0.,.015],[-1.,0.,0.,-.45],[0.,0.,0.,1.]])
H = np.diag([1.,1.,-1.,1.])
TOL = 2e-5
RECOVERED_SLIPPERS = {'Adult_Slippers_Root','Adult_Slipper_L','Adult_Slipper_L_Mesh','Adult_Slipper_R','Adult_Slipper_R_Mesh'}
RECOVERED_NOTEBOOKS = {'Preview_ProjectionBook_Climb','Preview_ProjectionBook_Islands'}

def read(p): return json.loads(p.read_text(encoding='utf-8-sig'))
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def arr(v): return np.asarray([v[a] for a in 'xyz'],dtype=float)
def moved(p): return np.asarray(p) @ D[:3,:3].T + D[:3,3]
def maxerr(a,b): return float(np.max(np.abs(np.asarray(a)-np.asarray(b))))
def mesh(f,i):
    g=f.geometry[i][0]
    return np.asarray(g.child('Vertices').values[0]).reshape(-1,3), np.asarray(g.child('PolygonVertexIndex').values[0])
def all_curves(f):
    """Every exported key, including non-varying channels; no endpoint-only shortcut."""
    result=[]
    for sid,stack in f.objects.items():
        if stack.name!='AnimationStack': continue
        layers=[c[1] for c in f.connections if c[0]=='OO' and c[2]==sid]
        nodes=[c[1] for c in f.connections if c[0]=='OO' and c[2] in layers and f.objects[c[1]].name=='AnimationCurveNode']
        curves=[]
        for nid in nodes:
            target=next(c for c in f.connections if c[0]=='OP' and c[1]==nid and c[2] in f.models)
            for c in f.connections:
                if c[0]!='OP' or c[2]!=nid or f.objects[c[1]].name!='AnimationCurve': continue
                curve=f.objects[c[1]]
                curves.append({'path':f.path_of(target[2]),'property':target[3],'axis':c[3],
                               'time':list(curve.child('KeyTime').values[0]),'values':list(curve.child('KeyValueFloat').values[0])})
        result.append({'name':f.name(stack),'properties':stack.props(),'curves':sorted(curves,key=lambda r:(r['path'],r['property'],r['axis']))})
    return sorted(result,key=lambda r:r['name'])

def compare_curves(old,new):
    """Strict animation identity; permit only submicrometre constant child translation noise.

    The initial exact audit isolated FBX exporter float32 recalc: actual Motion
    channels are identical; some nonanimated children differ by <=5.07e-7m.
    Key times, channel identity, main Motion values, rotation and scale remain exact.
    """
    differences=[]; structural=[]
    if len(old)!=len(new): structural.append('take count')
    for ot,nt in zip(old,new):
        if ot['name']!=nt['name'] or ot['properties']!=nt['properties']: structural.append('take name or range '+ot['name'])
        if len(ot['curves'])!=len(nt['curves']): structural.append('curve count '+ot['name'])
        for oc,nc in zip(ot['curves'],nt['curves']):
            identity=['path','property','axis','time']
            if any(oc[k]!=nc[k] for k in identity) or len(oc['values'])!=len(nc['values']):
                structural.append('curve identity/time/count '+ot['name']+':'+oc['path']); continue
            if oc['values']==nc['values']: continue
            error=maxerr(oc['values'],nc['values']); oldrange=max(oc['values'])-min(oc['values']); newrange=max(nc['values'])-min(nc['values'])
            permitted=oc['path'].startswith('AssetRoot/Motion/') and oc['property']=='Lcl Translation' and oldrange<1e-6 and newrange<1e-6 and error<1e-6
            differences.append({'take':ot['name'],'path':oc['path'],'property':oc['property'],'axis':oc['axis'],
                'maximumDifferenceMetres':error,'oldChannelRange':oldrange,'newChannelRange':newrange,
                'constantChildTranslationFloatRoundingOnly':permitted})
    return {'passed':not structural and all(d['constantChildTranslationFloatRoundingOnly'] for d in differences),
            'structuralDifferences':structural,'constantChildTranslationDifferences':differences,
            'mainMotionAndAllOtherChannelsExactlyEqual':not structural and all(d['constantChildTranslationFloatRoundingOnly'] for d in differences),
            'maximumConstantTranslationDifference':max((d['maximumDifferenceMetres'] for d in differences),default=0)}

def sample_world_points(f, take, frame, wrapper):
    overrides={}
    for c in take['curves']:
        ident=f.paths[c['path']]; prop=c['property']; axis='XYZ'.index(c['axis'][-1]); key=(ident,prop)
        if key not in overrides:
            overrides[key]=list(f.models[ident].props().get(prop,[1.,1.,1.] if prop=='Lcl Scaling' else [0.,0.,0.]))
        overrides[key][axis]=c['values'][frame]
    points=[]
    for path,ident in sorted(f.paths.items()):
        if not f.geometry[ident]: continue
        v,_=mesh(f,ident); matrix=H@f.matrix(ident,overrides)
        points.append(P.transform_points(P.transform_points(v,matrix),wrapper))
    return np.concatenate(points)

def motion_world_samples(oldf,newf,old_wrapper,new_wrapper):
    rows=[]
    for ot,nt in zip(all_curves(oldf),all_curves(newf)):
        count=len(ot['curves'][0]['values'])
        for index in range(count):
            a=moved(sample_world_points(oldf,ot,index,old_wrapper)); b=sample_world_points(newf,nt,index,new_wrapper)
            rows.append({'take':ot['name'],'sampleIndex':index,'tick':ot['curves'][0]['time'][index],
                         'maximumMappedWorldVertexError':maxerr(a,b) if a.shape==b.shape else math.inf})
    return rows

def run():
    assert NEW.exists(), 'Owner has not supplied DimensionAlignedExport yet'
    newpaths=sorted([NEW/'Room_Layout.json',NEW/'Furniture_Animations.json',NEW/'Materials.json',*(NEW/'Models').glob('*.fbx')])
    assert len(list((NEW/'Models').glob('*.fbx')))==8,'Expected one static, four motion and three pickup FBXs'
    hashes={str(p.relative_to(NEW)).replace('\\','/'):sha(p) for p in newpaths}
    old=read(OLD/'Room_Layout.json'); new=read(NEW/'Room_Layout.json')
    oa=read(OLD/'Furniture_Animations.json'); na=read(NEW/'Furniture_Animations.json')
    om=read(OLD/'Materials.json'); nm=read(NEW/'Materials.json')
    oldfiles={p.name:P.Fbx(p) for p in (OLD/'Models').glob('*.fbx')}
    files={p.name:P.Fbx(p) for p in (NEW/'Models').glob('*.fbx')}
    issues=[]; checks=[]
    def check(label,good,detail=None):
        row={'check':label,'passed':bool(good)}
        if detail is not None: row['detail']=detail
        checks.append(row)
        if not good: issues.append(row)
    check('World mapping is rigid rotation and translation',maxerr(D[:3,:3].T@D[:3,:3],np.eye(3))<1e-12 and abs(np.linalg.det(D[:3,:3])-1)<1e-12)
    oms={m['name']:m for m in om['materials']}; nms={m['name']:m for m in nm['materials']}
    for name,m in oms.items(): check('Original material unchanged: '+name,name in nms and m==nms[name])
    oldstatic=oldfiles[Path(old['staticModel']).name]; static=files[Path(new['staticModel']).name]
    os={o['sourceName']:o for o in old['objects']}; ns={o['sourceName']:o for o in new['objects']}
    declared={o['exportPath'] for o in new['objects']}
    check('All static FBX model paths declared exactly',declared==set(static.paths)-{'AssetRoot'}, {'missing':sorted(declared-set(static.paths)),'unlisted':sorted(set(static.paths)-declared-{'AssetRoot'})})
    removed=sorted(set(os)-set(ns)); added=sorted(set(ns)-set(os))
    allowed_added=lambda n:n=='Adult_CanonicalCoordinateRoot' or n in RECOVERED_SLIPPERS
    check('No original static source object removed',not removed,removed)
    check('Exactly canonical root and five recovered slipper nodes included',set(added)==RECOVERED_SLIPPERS|{'Adult_CanonicalCoordinateRoot'},added)
    check('942 static source nodes and 912 static meshes',len(ns)==942 and sum(o['type']=='MESH' for o in ns.values())==912)
    check('Recovered notebook previews remain outside static export',not (RECOVERED_NOTEBOOKS&set(ns)))
    recovery=read(OUT.parent/'PreviousSaved_Recovery_Comparison.json')
    check('Recovery differences limited to two preview notebooks and five slipper nodes',set(recovery['additional'])==RECOVERED_SLIPPERS and {d['name'] for d in recovery['differences']}==RECOVERED_NOTEBOOKS and all(d['matrixError']==0 for d in recovery['differences']))
    rows=[]
    for name,o in os.items():
        if name not in ns: continue
        n=ns[name]; oi=oldstatic.paths[o['exportPath']]; ni=static.paths[n['exportPath']]
        record={'sourceName':name,'oldExportPath':o['exportPath'],'newExportPath':n['exportPath']}
        check('Static semantic type/collider preserved: '+name,o['type']==n['type'] and o.get('collider')==n.get('collider'))
        # Geometry carries the strongest guarantee, including inherited non-unit transforms.
        if o['type']=='MESH':
            av,at=mesh(oldstatic,oi); bv,bt=mesh(static,ni)
            rawsame=av.shape==bv.shape and maxerr(av,bv)<1e-6
            check('Raw mesh vertices preserved: '+name,rawsame)
            check('Mesh topology preserved: '+name,at.shape==bt.shape and np.array_equal(at,bt))
            check('Mesh material slots preserved: '+name,oldstatic.materials[oi]==static.materials[ni])
            a=moved(oldstatic.model_points_unity(oi)); b=static.model_points_unity(ni)
            worlderror=maxerr(a,b) if a.shape==b.shape else math.inf
            record['mappedActualVertexMaximumError']=worlderror
            check('Actual vertices follow rigid mapping: '+name,worlderror<TOL,worlderror)
            be=P.bounds_error(static.bounds([ni]),n['boundsUnity'])
            record['actualManifestBoundsMaximumError']=be
            check('Actual static mesh bounds match manifest: '+name,be<TOL,be)
        rows.append(record)
    # New additions must still be finite, covered by materials and have valid topology.
    file_summaries=[]
    for name,f in files.items():
        meshcount=0
        for ident in f.models:
            if not f.geometry[ident]: continue
            meshcount+=1; vertices,polys=mesh(f,ident)
            decoded=np.where(polys<0,-polys-1,polys)
            check('Finite, valid mesh '+name+':'+f.path_of(ident),bool(np.isfinite(vertices).all() and len(vertices)>0 and len(decoded)>0 and decoded.min()>=0 and decoded.max()<len(vertices)))
            check('Material coverage '+name+':'+f.path_of(ident),bool(f.materials[ident]) and all(m in nms for m in f.materials[ident]))
        file_summaries.append({'file':name,'models':len(f.models),'meshes':meshcount,'sha256':f.hash})
    # Independent canonical-world comparison against current Child and Student binaries.
    architecture=[]
    names=[o['sourceName'] for o in read(ROOT/'Documentation/Verification/AdultCorner_20261023/Template_Rebase_Report.json')['objects']][:65]
    for label,rel,model in [('Childhood','Childhood/UnityFullRoom','ChildhoodRoom_Static.fbx'),('Student','Student/UnityExport','StudentRoom_Static.fbx')]:
        folder=ROOT/'ArtSource/SharedRoom'/rel; ref=read(folder/'Room_Layout.json'); rf=P.Fbx(folder/'Models'/model); rmap={o['sourceName']:o for o in ref['objects']}
        for name in names:
            if name not in rmap or name not in ns or name=='Door_Handle': continue
            ni=static.paths[ns[name]['exportPath']]; ri=rf.paths[rmap[name]['exportPath']]
            ba=static.bounds([ni]); bb=rf.bounds([ri]); e=P.bounds_error(ba,bb)
            architecture.append({'reference':label,'sourceName':name,'worldBoundsMaximumError':e})
            check('Canonical architecture bounds '+label+':'+name,e<TOL,e)
    motion=[]
    op={p['id']:p for p in oa['parts']}; nparts={p['id']:p for p in na['parts']}
    check('Four motion component identities unchanged',set(op)==set(nparts) and len(op)==4)
    for key,p in op.items():
        if key not in nparts: continue
        n=nparts[key]; oldf=oldfiles[Path(p['model']).name]; f=files[Path(n['model']).name]
        curve_comparison=compare_curves(all_curves(oldf),all_curves(f)); curves_equal=curve_comparison['passed']
        check('Local animation samples preserved; constant child translation within 1e-6m only: '+key,curves_equal,curve_comparison)
        expected=D@P.unity_pose_matrix(p['closedTransformUnity']); actual=P.unity_pose_matrix(n['closedTransformUnity'])
        ce=maxerr(expected,actual)
        check('Motion closed wrapper follows D: '+key,ce<TOL,ce)
        oe=maxerr(D@P.unity_pose_matrix(p['openedTransformUnity']),P.unity_pose_matrix(n['openedTransformUnity']))
        check('Motion open wrapper follows D: '+key,oe<TOL,oe)
        for k in ['kind','motionAxisBlender','motionAmountBlender','durationSeconds','openFrames','closeFrames','interactionAgeMask','pairId','pairSide','travelLocalUnity']:
            check('Motion setting unchanged '+key+':'+k,p.get(k)==n.get(k))
        for path,oi in oldf.paths.items():
            check('Motion local model retained '+key+':'+path,path in f.paths)
            if path not in f.paths or not oldf.geometry[oi]: continue
            ni=f.paths[path]; av,at=mesh(oldf,oi); bv,bt=mesh(f,ni)
            check('Motion mesh and local placement unchanged '+key+':'+path,av.shape==bv.shape and maxerr(av,bv)<1e-6 and np.array_equal(at,bt) and maxerr(oldf.matrix(oi),f.matrix(ni))<TOL and oldf.materials[oi]==f.materials[ni])
        open_take=next(t for t in f.animations() if t['name']==n['openTake'])
        end=P.motion_endpoint_check(f,n,open_take)
        check('Actual exported motion reaches world opened pose: '+key,end['worldOpenedMatrixMaximumError']<TOL and end['worldTravelMaximumError']<TOL and end['openFirstFrameMatchesClosedModelMatrix'],end)
        world=P.transform_points(f.all_points_unity(),actual)
        be=P.bounds_error(P.make_bounds(world.min(axis=0),world.max(axis=0)),n['closedBoundsUnity'])
        check('Actual closed motion bounds match manifest: '+key,be<TOL,be)
        samples=motion_world_samples(oldf,f,P.unity_pose_matrix(p['closedTransformUnity']),actual)
        check('Both actual FBX takes all 16 samples follow world D: '+key,len(samples)==32 and all(r['maximumMappedWorldVertexError']<TOL for r in samples),samples)
        motion.append({'id':key,'localAnimationPreservedWithinDocumentedFloatRounding':curves_equal,'localCurveComparison':curve_comparison,'closedWrapperError':ce,'openedWrapperError':oe,'actualEndpoint':end,'actualWorldVertexSamples':samples})
    # Three physical pickups remain local-geometry copies; move/rotate only their external root.
    op={p['itemId']:p for p in old['pickups']}; nparts={p['itemId']:p for p in new['pickups']}
    check('Three pickup identities unchanged',set(op)==set(nparts) and len(op)==3)
    for key,p in op.items():
        if key not in nparts: continue
        n=nparts[key]; af=oldfiles[Path(p['model']).name]; bf=files[Path(n['model']).name]
        check('Pickup world wrapper follows D: '+key,maxerr(D@P.unity_pose_matrix(p),P.unity_pose_matrix(n))<TOL)
        check('Pickup local bounds unchanged: '+key,P.bounds_error(af.bounds(),bf.bounds())<TOL)
        check('Pickup actual local bounds match manifest: '+key,P.bounds_error(bf.bounds(),n['localBoundsUnity'])<TOL)
        check('Pickup local model hierarchy preserved: '+key,set(af.paths)==set(bf.paths))
        for path,oi in af.paths.items():
            if path not in bf.paths or not af.geometry[oi]: continue
            ni=bf.paths[path]; av,at=mesh(af,oi); bv,bt=mesh(bf,ni)
            check('Pickup raw/local geometry preserved '+key+':'+path,av.shape==bv.shape and maxerr(av,bv)<1e-6 and np.array_equal(at,bt) and maxerr(af.matrix(oi),bf.matrix(ni))<TOL and af.materials[oi]==bf.materials[ni])
    # Root references and homePosition requirement are invariant; target world poses move.
    oroot={p['rootPath']:p for p in old['relocations']}; nroot={p['rootPath']:p for p in new['relocations']}
    check('Five functional root identities unchanged',set(oroot)==set(nroot) and len(oroot)==5)
    for name,p in oroot.items():
        if name not in nroot: continue
        n=nroot[name]
        check('Functional root position follows D: '+name,maxerr(moved(arr(p['positionUnity'])),arr(n['positionUnity']))<TOL)
        check('Functional homePosition update required: '+name,n.get('updateHomePosition') is True)
        if 'preserveChildLocalX' in p: check('Islands Book child offset preserved',n.get('preserveChildLocalX')==p['preserveChildLocalX']==-.222)
    mi=new['mirrorIntegration']
    check('Mirror surface canonical centre',maxerr(arr(mi['surfaceCenterUnity']),[4.66325,2.015,-.45])<TOL)
    check('Mirror aperture unchanged',mi['width']==6.72 and mi['height']==3.7)
    after={str(p.relative_to(NEW)).replace('\\','/'):sha(p) for p in newpaths}
    check('Input files stable during audit',hashes==after)
    result={'scope':'Independent binary FBX and manifest audit, no live Blender/Unity','inputSHA256':hashes,'inputFilesStable':hashes==after,
      'oldToNewUnityMatrix':D.tolist(),'toleranceMetres':TOL,'checks':checks,'checkCount':len(checks),'issueCount':len(issues),'issues':issues,
      'newStaticAddedSourceNames':added,'removedStaticSourceNames':removed,'staticGeometryComparisons':rows,
      'approvedSourceRecovery':{'comparisonReport':'PreviousSaved_Recovery_Comparison.json','restoredPreviewNotebooks':sorted(RECOVERED_NOTEBOOKS),'restoredSlipperNodes':sorted(RECOVERED_SLIPPERS),'note':'Restoration of already approved content from PreviousSaved backup, not new furniture design; immutable NotebookPatch independently protected.'},
      'canonicalArchitectureComparisons':architecture,'motions':motion,'files':file_summaries,
      'limitations':['No current Unity import, scene or runtime was exercised.','Frozen old exports and NotebookPatch are independently checked by audit_protected_patches.py.','Animated tracks are compared at every exported local sample; world motion endpoints are independently reconstructed.']}
    (OUT/'Aligned_Export_QA.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    lines=['DIMENSION ALIGNED EXPORT — FILE QA',f"Result: {'PASS' if not issues else 'FAIL'}; checks={len(checks)}; issues={len(issues)}",'Mapping Unity: (oldZ-3.73675, oldY+.015, -oldX-.45).',
      'Direct binary static vertices, model hierarchy, local motion samples, open/close world poses and pickup local geometry were inspected.',
      'Canonical architecture is independently compared to current Childhood and Student binary exports.',f'Inputs stable: {hashes==after}',
      'No Blender/Unity application operation or source/Assets modification occurred.','Issues:']+[json.dumps(r,ensure_ascii=False) for r in issues]
    (OUT/'Aligned_Export_QA.txt').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    print(json.dumps({'checkCount':len(checks),'issueCount':len(issues),'issues':issues,'inputFilesStable':hashes==after},ensure_ascii=False))
    return result

if __name__=='__main__':
    result=run()
    raise SystemExit(1 if result['issueCount'] else 0)
