"""Independent binary-FBX audit. No live Blender/Unity; writes QA only."""
from pathlib import Path
import importlib.util,json,math,hashlib,collections,sys
sys.dont_write_bytecode=True
import numpy as np
ROOT=Path(__file__).resolve().parents[1]
PREVIOUS=ROOT.parent/'SuitcaseSideHinge_20261027'
ORIGINAL_QA=ROOT.parent/'SuitcasePacking_20261027/QA'
BASE=ROOT.parent/'ViewfinderStyle_20261027/UnityExport'
spec=importlib.util.spec_from_file_location('raw_fbx',Path('E:/Portfolio4/Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py'))
B=importlib.util.module_from_spec(spec);spec.loader.exec_module(B)
H=np.diag([1,1,-1,1])
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def polygons(g):
    out=[];p=[]
    for v in g.child('PolygonVertexIndex').values[0]:
        p.append(v if v>=0 else -v-1)
        if v<0:out.append(p);p=[]
    return out
def geometry(f,mid):
    assert len(f.geometry[mid])==1
    g=f.geometry[mid][0]
    ps=polygons(g);layer=g.child('LayerElementMaterial');mi=list(layer.child('Materials').values[0])
    mapping=layer.child('MappingInformationType').values[0]
    if mapping=='AllSame':
        assert len(mi)==1
        mi=mi*len(ps)
    else:assert mapping=='ByPolygon' and len(mi)==len(ps)
    return np.asarray(g.child('Vertices').values[0]).reshape(-1,3),ps,mi
def transformed(points,m):return points@m[:3,:3].T+m[:3,3]
def bounds(points):return B.make_bounds(points.min(0),points.max(0))
def maximum(a,b):
    if isinstance(a,dict):return max((maximum(a[k],b[k]) for k in a),default=0) if a.keys()==b.keys() else float('inf')
    if isinstance(a,list):return max((maximum(x,y) for x,y in zip(a,b)),default=0) if len(a)==len(b) else float('inf')
    if isinstance(a,(int,float)):return abs(a-b)
    return 0 if a==b else float('inf')
def rotation(axis,degrees):
    r=math.radians(degrees);c=math.cos(r);s=math.sin(r)
    if axis=='X': return np.array([[1,0,0,0],[0,c,-s,0],[0,s,c,0],[0,0,0,1]],float)
    if axis=='Y': return np.array([[c,0,s,0],[0,1,0,0],[-s,0,c,0],[0,0,0,1]],float)
    if axis=='Z': return np.array([[c,-s,0,0],[s,c,0,0],[0,0,1,0],[0,0,0,1]],float)
    raise ValueError('Unknown raw hinge axis: '+str(axis))
def ray_first(points,faces,origin,direction):
    tri=points[np.asarray(faces)];e1=tri[:,1]-tri[:,0];e2=tri[:,2]-tri[:,0]
    d=np.asarray(direction);o=np.asarray(origin);p=np.cross(np.broadcast_to(d,e2.shape),e2);det=(e1*p).sum(1)
    good=np.abs(det)>1e-12;inv=np.zeros_like(det);inv[good]=1/det[good]
    tvec=o-tri[:,0];u=(tvec*p).sum(1)*inv;q=np.cross(tvec,e1);v=(q*d).sum(1)*inv;t=(e2*q).sum(1)*inv
    good &= (u>=-1e-8)&(v>=-1e-8)&(u+v<=1+1e-8)&(t>1e-7)
    ids=np.flatnonzero(good)
    if not len(ids):return None
    i=ids[np.argmin(t[ids])];n=np.cross(e1[i],e2[i]);n/=np.linalg.norm(n)
    return {'distance':float(t[i]),'point':(o+t[i]*d).tolist(),'normal':n.tolist(),'face':int(i)}

def main():
    out=ROOT/'UnityExport';manifest=read(out/'Suitcase_Packing.json');cfg=read(ROOT/'Rig_Config.json');prov=read(ROOT/'QA/Exterior_Provenance.json');islands=read(ORIGINAL_QA/'Suitcase_Islands.json')
    axis=cfg['hingeAxisRaw'];open_degrees=float(cfg['openDegreesBlender']);support_y=float(cfg['flatSupportRootLocalBlenderZ'])
    watched=[p for p in out.rglob('*') if p.is_file()]+[ROOT/'Rig_Config.json',ROOT/'QA/Exterior_Provenance.json']
    start={str(p):sha(p) for p in watched}
    f=B.Fbx(out/manifest['model']);old=B.Fbx(BASE/'Models/Pickup_suitcase.fbx')
    checks=[];issues=[]
    def check(name,ok,detail=None):
        checks.append({'check':name,'passed':bool(ok),**({'detail':detail} if detail is not None else {})})
        if not ok:issues.append(name)
    frozen=read(ROOT/'QA/FrozenInputs.json') if (ROOT/'QA/FrozenInputs.json').exists() else read(ORIGINAL_QA/'FrozenInputs.json')
    previous_frozen=read(ROOT/'QA/Previous_Package_FrozenInputs.json')
    previous_actual={str(p):sha(p) for p in PREVIOUS.rglob('*') if p.is_file()}
    check('Entire previous side-hinge package stays byte-identical',previous_actual==previous_frozen,{'files':len(previous_frozen)})
    original_package_frozen=read(PREVIOUS/'QA/Previous_Package_FrozenInputs.json')
    original_package_root=ORIGINAL_QA.parent
    original_package_actual={str(p):sha(p) for p in original_package_root.rglob('*') if p.is_file()}
    check('Original short-edge package also stays byte-identical',original_package_actual==original_package_frozen,{'files':len(original_package_frozen)})
    check('Long-edge hinge uses raw Z with config-consistent opening radians',axis=='Z' and 1<abs(open_degrees)<180 and abs(math.degrees(cfg['openRadians'])-open_degrees)<1e-5)
    check('Frozen rev8 and mouse sources/packages remain byte-identical',all(sha(Path(p))==v for p,v in frozen.items()),{'files':len(frozen)})
    check('Manifest SHA matches actual model',manifest['sha256']==f.hash)
    paths=manifest['sourceNameToExportPath'];name_id={n:f.paths[p] for n,p in paths.items()}
    check('Exactly 15 FBX nodes, eight meshes, no old merged duplicate',len(f.models)==15 and sum(bool(g) for g in f.geometry.values())==8 and not any('InternationalLuggage_CompleteMesh' in p for p in f.paths))
    check('Manifest sourceName/path set matches actual FBX',set(f.paths)==set(paths.values()))
    interface=next(r for r in read(BASE/'Room_Layout.json')['pickups'] if r['itemId']=='suitcase')
    check('Original pickup interface unchanged',manifest['pickupInterface']==interface and manifest['unchangedFunctionalRoot'])
    check('All visual nodes declare no new collider',all(r['collider']=='none' for r in manifest['objects']))
    actualbounds=f.bounds();original_bounds=interface['localBoundsUnity']
    expansion=max([original_bounds['minimumUnity'][a]-actualbounds['minimumUnity'][a] for a in 'xyz']+[actualbounds['maximumUnity'][a]-original_bounds['maximumUnity'][a] for a in 'xyz']+[0])
    check('Closed bounds may shrink but do not expand the original by more than 0.5 mm',expansion<=.0005,{'actual':actualbounds,'maxExpansionMetres':expansion,'originalDeltaMetres':B.bounds_error(actualbounds,original_bounds)})
    check('Closed FBX bounds match manifest',B.bounds_error(actualbounds,manifest['standingClosedBoundsPickupLocalUnity'])<2e-5)
    palette={r['name']:r for r in read(out/'Materials.json')['materials']};oldpalette={r['name']:r for r in read(BASE/'Materials.json')['materials']}
    names={m for row in f.materials.values() for m in row}
    check('All 13 materials resolve to unchanged rev8 palette',len(names)==13 and names==palette.keys() and all(palette[n]==oldpalette[n] for n in names))
    slot_errors=[]
    for r in manifest['objects']:
        if r['type']!='MESH':continue
        mid=name_id[r['sourceName']];v,p,mi=geometry(f,mid)
        if f.materials[mid]!=r['materialSlots'] or sorted(set(mi))!=r['usedSlotIndices']:slot_errors.append(r['sourceName'])
    check('Every renderer ordered material name/index map matches FBX',not slot_errors,slot_errors)
    oldmid=next(i for i in old.models if old.geometry[i]);ov,op,omi=geometry(old,oldmid);oldworld=old.model_points_unity(oldmid)
    retained=[];vertex_error=0;badfaces=[]
    for name,r in prov.items():
        mid=name_id[name];nv,np_,nmi=geometry(f,mid);world=f.model_points_unity(mid)
        mapping={int(k):int(v) for k,v in r['sourceVertexMap'].items()}
        if mapping:vertex_error=max(vertex_error,max(float(np.max(np.abs(world[b]-oldworld[a]))) for a,b in mapping.items()))
        counter=collections.Counter((tuple(sorted(p)),f.materials[mid][mi]) for p,mi in zip(np_,nmi))
        for face in r['sourceFacesRetained']:
            if face is None:continue
            retained.append(face);key=(tuple(sorted(mapping[i] for i in op[face])),old.materials[oldmid][omi[face]])
            if counter[key]<=0:badfaces.append((name,face))
            else:counter[key]-=1
    cap=set(cfg['removedInteriorCaps']);belts={i for island in islands['islands'] if island['island'] in (53,54) for i in island['faceIndices']}
    hardware=set(cfg['removedOriginalHingeHardwareFaces']);zipper_replaced=set(cfg['replacedOriginalZipperFaces'])
    known_hardware={face for island in islands['islands'] if 17<=island['island']<=32 for face in island['faceIndices']}
    original_zipper=set(next(island['faceIndices'] for island in islands['islands'] if island['island']==1))
    check('Explicit removals are exactly hinge-side teeth/rail islands 17..32 and clipped original zipper only',hardware==known_hardware and len(hardware)==688 and zipper_replaced<=original_zipper-cap,{'removedHardwareTriangles':len(hardware),'replacedOriginalZipperTriangles':len(zipper_replaced)})
    expected=set(range(len(op)))-cap-belts-hardware-zipper_replaced
    check('Every remaining uncut original triangle is preserved with its original material',len(retained)==len(set(retained))==len(expected) and set(retained)==expected and not badfaces,{'retained':len(retained),'expected':len(expected),'missingOrWrongMaterial':badfaces})
    check('Every preserved exterior vertex retains closed position within 20 micrometres',vertex_error<2e-5,{'maxWorldErrorMetres':vertex_error})
    check('Original cavity cap and split-belt exception sets remain unchanged',len(cap)==8 and len(belts)==88 and len(op)==5280)
    # Exact FBX hierarchy matrices, with local overrides independent of source operators.
    defaults={i:np.linalg.inv(f.matrix(f.parent[i]))@f.matrix(i) if i in f.parent else f.matrix(i) for i in f.models}
    def matrix(mid,overrides):
        m=overrides.get(mid,defaults[mid])
        return matrix(f.parent[mid],overrides)@m if mid in f.parent else m
    meshids=[i for i in f.models if f.geometry[i]]
    def points(mid,overrides={}):return transformed(geometry(f,mid)[0],H@matrix(mid,overrides))
    def allpoints(overrides={}):return np.concatenate([points(i,overrides) for i in meshids])
    pid=name_id[cfg['packingPose']];lidid=name_id[cfg['lidPivot']];aid=name_id[cfg['assembly']];tid=name_id[cfg['contentsTarget']]
    hinge_actual=defaults[lidid][:3,3]
    check('Long-edge hinge bind position matches final config and manifest',np.max(np.abs(hinge_actual-np.array(cfg['hingeRaw'])))<2e-6 and np.max(np.abs(hinge_actual-np.array(manifest['lidAnimation']['rawHingePositionBlender'])))<2e-6,{'actualRaw':hinge_actual.tolist(),'configRaw':cfg['hingeRaw']})
    animations=f.animations();astacks={r['name']:r for r in animations}
    lid_takes={manifest['lidAnimation']['openTake'],manifest['lidAnimation']['closeTake']}
    handle=manifest['handleAnimation'];handle_takes={handle['retractTake'],handle['extendTake']};expected_takes=lid_takes|handle_takes
    check('Exactly four independent clips with declared 24fps lid and handle ranges',set(astacks)==expected_takes and all(abs(a['durationSeconds']-(.75 if a['name'] in lid_takes else cfg['handleDurationSeconds']))<1e-6 and a['firstFrameZeroBased']==0 and abs(a['lastFrameZeroBased']-(18 if a['name'] in lid_takes else cfg['handleFrames'][-1]))<1e-6 and a['allCurvesHaveDeclaredRange'] for a in animations),animations)
    animation_errors=[]
    for kind in ['Open','Close']:
        a=astacks[manifest['lidAnimation'][kind.lower()+'Take']];curves=a['varyingCurves']
        if len(curves)!=1:animation_errors.append(kind+':varying curve count');continue
        c=curves[0];first,last=(0,open_degrees) if kind=='Open' else (open_degrees,0)
        if c['modelPath']!=paths[cfg['lidPivot']] or c['property']!='Lcl Rotation' or c['axis']!='d|'+axis or abs(c['first']-first)>1e-4 or abs(c['last']-last)>1e-4:animation_errors.append(kind+':hinge channel')
    check('Only LidPivot rotates on configured raw axis to configured angle and reverse',not animation_errors,animation_errors)
    hid=name_id[cfg['handleSlide']];handle_axis=cfg['handleAxisRaw'];handle_axis_i='XYZ'.index(handle_axis)
    extended=np.array(cfg['handleExtendedLocalRaw'],float);retracted=np.array(cfg['handleRetractedLocalRaw'],float)
    retracted_matrix=defaults[hid].copy();retracted_matrix[:3,3]=retracted
    handle_errors=[]
    for kind,start_,end_ in [('retract',extended,retracted),('extend',retracted,extended)]:
        curves=astacks[handle[kind+'Take']]['varyingCurves']
        if len(curves)!=1:handle_errors.append(kind+': varying curve count');continue
        c=curves[0]
        if c['modelPath']!=paths[cfg['handleSlide']] or c['property']!='Lcl Translation' or c['axis']!='d|'+handle_axis or abs(c['first']-start_[handle_axis_i])>1e-5 or abs(c['last']-end_[handle_axis_i])>1e-5:handle_errors.append(kind+': handle channel')
    check('Handle clips vary only HandleSlide raw translation between config endpoints',not handle_errors,handle_errors)
    check('Default handle endpoint and independent sibling hierarchy match config',np.max(np.abs(defaults[hid][:3,3]-extended))<2e-5 and f.parent[hid]==aid and f.parent[name_id[cfg['handleMesh']]]==hid and f.parent[name_id[cfg['lidHinge']]]==lidid)
    travel=float(np.linalg.norm((H@matrix(hid,{hid:retracted_matrix}))[:3,3]-(H@f.matrix(hid))[:3,3]))
    check('Actual inherited-scale handle travel matches manifest',abs(travel-handle['travelMetresRelativeToPickupRoot'])<2e-5,{'actualTravelMeters':travel,'rawTravel':float(np.linalg.norm(retracted-extended))})
    combined={hid:retracted_matrix,lidid:defaults[lidid]@rotation(axis,open_degrees)}
    check('Combined open/retracted pose does not move Body or ContentsTarget',np.max(np.abs(matrix(tid,combined)-f.matrix(tid)))<2e-5 and np.max(np.abs(matrix(name_id['Suitcase_Body'],combined)-f.matrix(name_id['Suitcase_Body'])))<2e-5)
    flat=np.array(cfg['flatPoseMatrixBlender'],float);flatclosed=allpoints({pid:flat});flatopen=allpoints({pid:flat,**combined})
    check('Actual flat closed/open bounds match manifest',B.bounds_error(bounds(flatclosed),manifest['packingPose']['flatClosedBoundsPickupLocalUnity'])<2e-5 and B.bounds_error(bounds(flatopen),manifest['packingPose']['flatOpenBoundsPickupLocalUnity'])<2e-5)
    support=[]
    for angle in np.linspace(0,open_degrees,111):
        ps=allpoints({pid:flat,hid:retracted_matrix,lidid:defaults[lidid]@rotation(axis,float(angle))});support.append({'degrees':float(angle),'minimumY':float(ps[:,1].min())})
    check('Flat lid sweep remains above configured ground support plane at 111 angles',all(abs(r['minimumY']-support_y)<2e-5 for r in support),support)
    # Verify cavity directly against actual triangle intersections in raw Assembly coordinates.
    A=H@f.matrix(aid);Ainv=np.linalg.inv(A)
    def part_raw(names):
        vv=[];pp=[];offset=0
        for name in names:
            mid=name_id[name];v,p,mi=geometry(f,mid);raw=transformed(points(mid),Ainv);vv.extend(raw);pp.extend([[i+offset for i in x] for x in p]);offset+=len(v)
        return np.array(vv),pp
    cavity=[]
    for label,names,dy,y in [('body',['Suitcase_Body','Suitcase_ZipperRim','Suitcase_BodyInterior','Suitcase_Hinge'],1,.130),('lid',['Suitcase_Lid','Suitcase_LidInterior','Suitcase_LidHinge'],-1,-.117)]:
        v,p=part_raw(names)
        for dx,dz in [(0,0),(-.08,0),(.08,0),(0,-.16),(0,.16)]:
            hit=ray_first(v,p,[-.01707317+dx,.00631362,.48736427+dz],[0,dy,0]);cavity.append({'part':label,'probeOffset':[dx,dz],'expectedFloorRawY':y,'hit':hit})
    check('True empty cavity: ten opening rays reach recessed lining, not hidden solid caps',all(r['hit'] and abs(r['hit']['point'][1]-r['expectedFloorRawY'])<2e-6 and r['hit']['normal'][1]*(1 if r['part']=='body' else -1)<-.99 for r in cavity),cavity)
    target=H@f.matrix(tid);tscale=np.linalg.norm(target[:3,:3],axis=0)
    check('ContentsTarget total scale is unit with original parent scaling compensated',np.max(np.abs(tscale-1))<2e-5,{'actualScale':tscale.tolist()})
    # Documents in their original exported pickup basis are transformed to raw Blender by inverse S.
    docs=B.Fbx(BASE/'Models/Pickup_work_documents.fbx');S=H@docs.matrix(docs.paths['AssetRoot']);docB=transformed(docs.all_points_unity(),np.linalg.inv(S))
    document_scale=float(cfg['documentWorldScale']);placedU=transformed(docB*document_scale,target);placedRaw=transformed(placedU,Ainv)
    inner=cfg['innerOpeningRaw'];lo=placedRaw.min(0);hi=placedRaw.max(0)
    clear={'leftRaw':lo[0]-(inner['xMin']+.006),'rightRaw':inner['xMax']-.006-hi[0],'nearRaw':lo[2]-(inner['zMin']+.006),'farRaw':inner['zMax']-.006-hi[2],'bottomRaw':inner['floorY']-hi[1],'topRaw':lo[1]-.01847318}
    check('Actual work-document mesh at 0.70 fits body interior and stays above lining',abs(document_scale-.70)<1e-8 and min(clear.values())>0,{'documentRawMin':lo.tolist(),'documentRawMax':hi.tolist(),'clearanceRaw':clear,'actualWorldScale':document_scale})
    check('Inputs stayed frozen during audit',start=={str(p):sha(p) for p in watched} and previous_actual=={str(p):sha(p) for p in PREVIOUS.rglob('*') if p.is_file()} and original_package_actual=={str(p):sha(p) for p in original_package_root.rglob('*') if p.is_file()})
    report={'status':'PASS' if not issues else 'FAIL','checks':checks,'issues':issues,'files':start,'animationSummary':animations,'retainedOriginalExteriorTriangles':len(retained),'maximumExteriorVertexErrorMetres':vertex_error,'reportScope':'Independent file-only FBX audit; not a Unity playtest or arbitrary mesh-mesh collision proof'}
    (ROOT/'QA/Suitcase_Independent_QA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(json.dumps({'status':report['status'],'checks':len(checks),'issues':issues,'retainedExteriorTriangles':len(retained),'exteriorVertexError':vertex_error}))

if __name__=='__main__':main()
