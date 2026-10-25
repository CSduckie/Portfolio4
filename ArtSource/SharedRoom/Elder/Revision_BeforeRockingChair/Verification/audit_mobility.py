"""Revision2 actual FBX furniture/unchanged geometry audit; no live calls."""
from pathlib import Path
import hashlib,importlib.util,json
import numpy as np

OUT=Path(__file__).resolve().parent
PROJECT=OUT.parents[3]
BASE=PROJECT/'ArtSource/SharedRoom/Elder'
NEW=BASE/'UnityExport'
OLD=BASE/'Revision_BeforeReclinerWheelchair/UnityExport'
read=lambda p:json.loads(p.read_text(encoding='utf-8-sig'))
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()

def run():
    path=PROJECT/'Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py'
    s=importlib.util.spec_from_file_location('fbx_readonly',path);api=importlib.util.module_from_spec(s);s.loader.exec_module(api)
    nl,ol=read(NEW/'Room_Layout.json'),read(OLD/'Room_Layout.json')
    assert nl['revision']==2 and ol['revision']==1
    nf,of=api.Fbx(NEW/nl['staticModel']),api.Fbx(OLD/ol['staticModel'])
    nb={o['sourceName']:o for o in nl['objects']};ob={o['sourceName']:o for o in ol['objects']}
    issues=[]
    def check(x,label):
        if not x:issues.append(label)
    removed=set(ob)-set(nb);added=set(nb)-set(ob)
    check(removed==set(nl['revisionChanges']['removedChairObjects']),'Only declared old armchair subtree removed')
    check(len(added)==107 and all(n.startswith(('Elder_Recliner_','Elder_Wheelchair_')) for n in added),'Exactly107 new mobility objects, no other additions')
    top=ob['WritingDesk_Top']['boundsUnity'];anchor=np.array([top['minimumUnity']['x'],0,top['maximumUnity']['z']])
    rows=[];maximum_error=0.
    for name in sorted(set(ob)&set(nb)):
        old,new=ob[name],nb[name]
        if new['type']!='MESH':continue
        oi,ni=of.paths[old['exportPath']],nf.paths[new['exportPath']]
        op,npnt=of.model_points_unity(oi),nf.model_points_unity(ni)
        check(op.shape==npnt.shape,'Unchanged vertex count '+name)
        if op.shape!=npnt.shape:continue
        expected=op.copy();policy='unchanged'
        if name.startswith('WritingDesk_'):
            expected=(op-anchor)*[1.2,1,1.2]+anchor;policy='authorized 1.2x horizontal desk transform'
        elif name=='Chair_Desk':
            expected=op+[.24,0,0];policy='authorized chair +X.24'
        elif name.startswith('Elder_FloorLamp_'):
            expected=op+[.15,0,0];policy='authorized lamp +X.15'
        elif name.startswith(('Elder_TeaTable_','Elder_TeaCup_','Elder_TeaPot_')):
            expected=op+[0,0,-.7];policy='declared tea-table subtree -depth.7, source09'
        elif name in ('Elder_ReadingRug_Border','Elder_ReadingRug_Inner'):
            expected=(op-[4.25,0,6.7])*[1,1,1.18]+[4.35,0,7.0];policy='source09 exact rug fit around recliner'
        err=float(np.max(np.abs(npnt-expected)));maximum_error=max(maximum_error,err)
        check(err<1e-5,'Existing actual mesh follows only expected transform '+name)
        og,ng=of.geometry[oi][0],nf.geometry[ni][0]
        topology=list(og.child('PolygonVertexIndex').values[0])==list(ng.child('PolygonVertexIndex').values[0])
        materials=of.materials[oi]==nf.materials[ni]
        check(topology,'Existing polygon topology unchanged '+name)
        check(materials,'Existing material slots unchanged '+name)
        check(old['collider']==new['collider'],'Existing collider declaration unchanged '+name)
        rows.append({'name':name,'policy':policy,'maximumVertexError':err,'topologyUnchanged':topology,'materialSlotsUnchanged':materials})

    mobility=[]
    for prefix in ['Elder_Recliner_','Elder_Wheelchair_']:
        meshes=[o for n,o in nb.items() if n.startswith(prefix) and o['type']=='MESH']
        points={o['sourceName']:nf.model_points_unity(nf.paths[o['exportPath']]) for o in meshes}
        allp=np.concatenate(list(points.values()));coll=np.concatenate([points[o['sourceName']] for o in meshes if o['collider']=='mesh'])
        lo,hi=allp.min(0),allp.max(0);cl,ch=coll.min(0),coll.max(0)
        detail={'root':prefix+'Root','meshes':len(meshes),'colliderMeshes':sum(o['collider']=='mesh' for o in meshes),
                'actualBoundsUnity':api.make_bounds(lo,hi),'colliderBoundsUnity':api.make_bounds(cl,ch)}
        if prefix=='Elder_Wheelchair_':
            check(len(meshes)==69,'69 actual wheelchair meshes')
            check(np.max(np.abs(lo-cl))<1e-6 and np.max(np.abs(hi-ch))<1e-6,'Wheelchair collider union covers all six visible bounds extrema')
            required=[o for o in meshes if any(p in o['sourceName'] for p in ['Footrest','PushHandle','FrontCaster'])]
            check(len(required)==22 and all(o['collider']=='mesh' for o in required),'All22 footrest/pushhandle/caster pieces are mesh colliders')
            detail['outerColliderParts']=[o['sourceName'] for o in required]
            check(lo[0]>=-4 and hi[0]<=-3 and lo[2]>=2.15 and hi[2]<=3.5 and abs(lo[1])<1e-5 and hi[1]<1.11,'Wheelchair intended footprint,height and ground contact')
            tire_sizes=[]
            for name,p in points.items():
                if 'RearWheel_Tire' in name:
                    size=np.ptp(p,axis=0);check(np.max(np.abs(size-[.055,.62,.62]))<1e-5,'Actual rear wheel X axis and radius.31 '+name)
                    tire_sizes.append({'mesh':name,'actualSizeUnity':size.tolist()})
            detail['rearWheels']=tire_sizes
        else:
            check(len(meshes)==36,'36 actual recliner meshes')
            check(lo[0]>=3.75-1e-5 and hi[0]<=4.95+1e-5 and lo[2]>=5.79 and hi[2]<=8.45 and abs(lo[1])<1e-5 and hi[1]<1.06,'Recliner intended footprint,height and ground contact')
            back=nf.paths[nb['Elder_Recliner_ReclinedBack']['exportPath']]
            up=(np.diag([1,1,-1,1])@nf.matrix(back))[:3,2];up/=np.linalg.norm(up)
            lean=float(np.degrees(np.arctan2(up[2],up[1])))
            check(abs(lean-30)<1e-4,'Actual backrest leans30 degrees toward rear +depth')
            detail['actualBackrestLeanDegrees']=lean
            detail['backWallClearance']=8.6455-hi[2]
            # The configured minimum X of the bookcase is5.04, and the moved
            # lamp's full mesh bounds are independently evaluated below.
            detail['bookcaseHorizontalGapAtMinimumX5Point04']=5.04-hi[0]
            lamp_points=np.concatenate([nf.model_points_unity(nf.paths[o['exportPath']]) for n,o in nb.items() if n.startswith('Elder_FloorLamp_') and o['type']=='MESH'])
            lamp_base=nf.model_points_unity(nf.paths[nb['Elder_FloorLamp_Base']['exportPath']])
            detail['floorLampBaseHorizontalGap']=float(lamp_base[:,0].min()-hi[0])
            check(detail['floorLampBaseHorizontalGap']>.09,'Recliner clears moved floor-lamp base inX')
            check(detail['backWallClearance']>.19,'Recliner/blanket clear back wall')
        mobility.append(detail)
    check(nf.hash==sha(NEW/nl['staticModel']) and of.hash==sha(OLD/ol['staticModel']),'Static FBX inputs stable')
    result={'scope':'Actual revision2 binary FBX versus frozen revision1, plus declared mesh collider coverage. No live Unity behavior tested.',
            'revision':2,'issueCount':len(issues),'issues':issues,'newStaticSHA256':nf.hash,'oldStaticSHA256':of.hash,
            'removedObjects':sorted(removed),'addedObjects':sorted(added),'existingMeshChecks':rows,
            'existingMeshMaximumVertexError':maximum_error,'mobilityFurniture':mobility}
    (OUT/'Mobility_QA.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf8')
    print(json.dumps({'issues':issues,'existingMeshes':len(rows),'existingMeshMaximumError':maximum_error,'mobility':mobility}))
    return result

if __name__=='__main__':
    raise SystemExit(1 if run()['issueCount'] else 0)
