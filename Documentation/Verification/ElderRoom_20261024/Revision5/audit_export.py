"""Revision5-only Elder file-only export audit. Run only after owner declares exports stable."""
from pathlib import Path
import contextlib,hashlib,importlib.util,io,json
import numpy as np

OUT=Path(__file__).resolve().parent
PROJECT=OUT.parents[3]
EXPORT=PROJECT/'ArtSource/SharedRoom/Elder/UnityExport'
read=lambda p:json.loads(Path(p).read_text(encoding='utf-8-sig'))
sha=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()

def module(name,path):
    spec=importlib.util.spec_from_file_location(name,path)
    value=importlib.util.module_from_spec(spec);spec.loader.exec_module(value)
    return value

def run():
    api=module('fbx_readonly',PROJECT/'Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py')
    input_paths=sorted(p for p in EXPORT.rglob('*') if p.is_file())
    hashes={str(p.relative_to(EXPORT)).replace('\\','/'):sha(p) for p in input_paths}
    layout=read(EXPORT/'Room_Layout.json');materials=read(EXPORT/'Materials.json')['materials']
    assert layout['revision']==5, 'Refusing non-revision5 export'
    animation=read(EXPORT/'Furniture_Animations.json');mat_names={m['name'] for m in materials}
    issues=[];checks_performed=0
    def check(value,label):
        nonlocal checks_performed
        checks_performed+=1
        if not value:issues.append(label)
    check(layout['targetScene']=='Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity','Target is formal Level04')
    check(len(materials)==len(mat_names),'Material names unique')
    check(all(np.isfinite(m['baseColorLinear']).all() for m in materials),'Finite material base colors')
    check(animation['parts']==animation['pairs']==[],'No new furniture animation interactions')
    fbxs={str(p.relative_to(EXPORT)).replace('\\','/'):api.Fbx(p) for p in input_paths if p.suffix.lower()=='.fbx'}
    check(len(fbxs)==3,'Exactly three FBX files')
    file_rows=[]
    for path,fbx in fbxs.items():
        meshes=[];nonunit=[]
        for i,node in fbx.models.items():
            scale=node.props().get('Lcl Scaling',[1,1,1])
            check(np.isfinite(scale).all() and min(scale)>0,path+' finite positive scale '+fbx.path_of(i))
            if np.max(np.abs(np.array(scale)-1))>1e-5:nonunit.append({'path':fbx.path_of(i),'scale':scale})
            if not fbx.geometry[i]:continue
            check(len(fbx.geometry[i])==1,path+' single geometry per mesh '+fbx.path_of(i))
            geo=fbx.geometry[i][0];vertices=np.array(geo.child('Vertices').values[0]).reshape(-1,3)
            indices=list(geo.child('PolygonVertexIndex').values[0])
            check(np.isfinite(vertices).all(),path+' finite vertices '+fbx.path_of(i))
            check(all(0<=(x if x>=0 else -x-1)<len(vertices) for x in indices),path+' polygon indices '+fbx.path_of(i))
            check(all(n in mat_names for n in fbx.materials[i]),path+' material coverage '+fbx.path_of(i))
            layer=geo.child('LayerElementMaterial');assigned=list(layer.child('Materials').values[0]) if layer else []
            check(all(0<=v<len(fbx.materials[i]) for v in assigned),path+' material indices '+fbx.path_of(i))
            normals=geo.child('LayerElementNormal')
            if normals:check(np.isfinite(np.array(normals.child('Normals').values[0])).all(),path+' finite normals '+fbx.path_of(i))
            points=fbx.model_points_unity(i)
            meshes.append({'path':fbx.path_of(i),'vertices':len(vertices),'polygons':sum(v<0 for v in indices),
                           'materials':fbx.materials[i],'boundsUnity':api.make_bounds(points.min(axis=0),points.max(axis=0))})
        check(not fbx.animations(),path+' contains no unintended animation takes')
        file_rows.append({'file':path,'sha256':fbx.hash,'modelCount':len(fbx.models),'meshCount':len(meshes),
                          'nonunitScales':nonunit,'meshes':meshes})

    static=fbxs[layout['staticModel']];objects=layout['objects'];declared={o['exportPath'] for o in objects}
    actual=set(static.paths)-{'AssetRoot'}
    check(len(declared)==len(objects),'Unique static paths')
    check(declared==actual,'Static manifest paths exactly match actual FBX')
    check(sum(o['type']=='MESH' for o in objects)==sum(bool(static.geometry[i]) for i in static.models),'Static mesh count equals actual FBX')
    bounds_rows=[];bounds_max=0.
    for o in objects:
        if o['exportPath'] not in static.paths:continue
        i=static.paths[o['exportPath']]
        check((o['type']=='MESH')==bool(static.geometry[i]),'Object type '+o['sourceName'])
        if o['type']!='MESH':continue
        error=api.bounds_error(static.bounds([i]),o['boundsUnity']);bounds_max=max(bounds_max,error)
        check(error<1e-4,'Static bounds '+o['sourceName'])
        bounds_rows.append({'sourceName':o['sourceName'],'maximumError':error})
    forbidden=set(layout['previewOnlySourceNames'])|{p['sourceObject'] for p in layout['functionalVisuals']}
    check(not(set(o['sourceName'] for o in objects)&forbidden),'No preview/functional roots in static export')
    func_names={static_name for row in file_rows if row['file']!=layout['staticModel'] for mesh in row['meshes'] for static_name in [mesh['path'].split('/')[-1]]}
    check(not any(p.split('/')[-1] in func_names for p in actual),'No functional visual meshes duplicated in static')
    check(not any('ProjectionShape' in p or any(n.startswith('Preview_') for n in p.split('/')) for p in actual),'No proxy/preview meshes in static FBX')

    # Reuse the strict original source preservation checker, but not Adult export run().
    inh=module('elder_inheritance',OUT/'audit_template.py')
    with contextlib.redirect_stdout(io.StringIO()):inheritance=inh.run(OUT/'Template_Inheritance.json',EXPORT/'Room_Layout.json')
    issues.extend(inheritance['issues'])
    source=read(OUT/'Template_Inheritance.json');by_name={o['sourceName']:o for o in objects};inherited_rows=[]
    for row in source['objects']:
        if not row['exported']:continue
        obj=by_name[row['finalName']];b=row['after']['boundsBlender']
        wanted=api.make_bounds(np.array(b['min'])[[0,2,1]],np.array(b['max'])[[0,2,1]])
        error=api.bounds_error(static.bounds([static.paths[obj['exportPath']]]),wanted)
        check(error<1e-4,'Actual inherited FBX bounds '+row['sourceName'])
        inherited_rows.append({'sourceName':row['sourceName'],'actualFbxBoundsMaximumError':error})
    check(len(inherited_rows)==93,'Exactly93 actual inherited meshes exported')

    normalized_rows=[]
    for entry in layout['functionalVisuals']:
        mesh=read(EXPORT/entry['normalizedMesh']);v=np.array(mesh['vertices']);normals=np.array(mesh['normals']);uv=np.array(mesh['uv'])
        check(v.shape==normals.shape and v.shape[1]==3 and uv.shape==(len(v),2),'Functional vertex arrays '+entry['sourceObject'])
        check(np.isfinite(v).all() and np.isfinite(normals).all() and np.isfinite(uv).all(),'Functional finite data '+entry['sourceObject'])
        check(np.all(v>=-.5) and np.all(v<=.5),'Strict original Body cube containment '+entry['sourceObject'])
        check(mesh['projectionProxyRequired'] is False,'No functional projection proxy '+entry['sourceObject'])
        check(mesh['expectedBodyLocalPosition']==[0,0,0] and mesh['expectedBodyRotationIdentity'] is True,'Preserved Body position/rotation '+entry['sourceObject'])
        check(mesh['preserveOriginalBodyComponentsAndVisualReference'] is True,'Preserve original renderer reference '+entry['sourceObject'])
        check(mesh['expectedBodyLocalScale']==entry['expectedBodyLocalScale'],'Original Body scale '+entry['sourceObject'])
        triangles=0;degenerate=0
        for sub in mesh['submeshes']:
            indices=sub['triangles'];valid=len(indices)%3==0 and all(type(i) is int and 0<=i<len(v) for i in indices)
            check(valid,'Functional triangle indices '+entry['sourceObject'])
            check(sub['materialName'] in mat_names,'Functional materials '+entry['sourceObject'])
            if not valid:continue
            t=v[np.array(indices).reshape(-1,3)]
            areas=np.linalg.norm(np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0]),axis=1)
            degenerate+=int(np.sum(areas<=1e-15));triangles+=len(indices)//3
        check(not degenerate,'No degenerate normalized triangles '+entry['sourceObject'])
        check(triangles==entry['triangles'],'Declared functional triangle count '+entry['sourceObject'])
        local=v*np.array(entry['expectedBodyLocalScale']);actual_local=api.make_bounds(local.min(axis=0),local.max(axis=0))
        fbx=fbxs[entry['model']];fbx_error=api.bounds_error(fbx.bounds(),entry['localBoundsUnity'])
        normalized_error=api.bounds_error(actual_local,entry['localBoundsUnity'])
        check(fbx_error<1e-4 and normalized_error<1e-6,'Functional JSON/FBX metre bounds '+entry['sourceObject'])
        normalized_rows.append({'item':entry['sourceObject'],'vertices':len(v),'triangles':triangles,'degenerateTriangles':degenerate,
                                'normalizedBounds':{'min':v.min(axis=0).tolist(),'max':v.max(axis=0).tolist()},
                                'strictOriginalCubeContainment':bool(np.all(v>=-.5) and np.all(v<=.5)),
                                'bodyScale':entry['expectedBodyLocalScale'],'normalizedToMetreBoundsMaximumError':normalized_error,
                                'fbxMetreBoundsMaximumError':fbx_error,'projectionProxyRequired':mesh['projectionProxyRequired']})

    delta_api=module('revision5_delta',OUT/'audit_delta.py')
    delta=delta_api.audit(PROJECT,EXPORT,layout,materials,static,fbxs,api)
    issues.extend(delta['issues'])
    after={str(p.relative_to(EXPORT)).replace('\\','/'):sha(p) for p in sorted(EXPORT.rglob('*')) if p.is_file()}
    check(hashes==after,'Export files stable during complete file audit')
    functional_report=dict(delta, revision=5, scope='Revision5 protected function manifest, frozen revision4 authorized rigid-layout delta, and actual FBX computer-corner bounds audit; no Unity live verification.',
                           functionalMeshes=normalized_rows, inputFilesStable=hashes==after, inputSHA256=after,
                           colliderMeshes=sum(o['collider']=='mesh' for o in objects))
    (OUT/'Functional_Manifest_QA.json').write_text(json.dumps(functional_report,ensure_ascii=False,indent=2),encoding='utf8')
    result={'status':'PASS' if not issues else 'FAIL','scope':'Actual binary FBX,source inheritance and normalized mesh file audit. No live Blender/Unity or gameplay tests.',
            'revision':5,'revisionDelta':delta,'directChecksPerformed':checks_performed,
            'templateChecksPerformed':len(inheritance['checks']),'deltaChecksPerformed':len(delta['checks']),
            'issueCount':len(issues),'issues':issues,'inputFilesStable':hashes==after,'inputSHA256':after,
            'staticManifestObjects':len(objects),'staticMeshes':sum(o['type']=='MESH' for o in objects),'staticBoundsMaximumError':bounds_max,
            'materials':len(materials),'files':file_rows,'staticBounds':bounds_rows,'inheritedActualMeshes':inherited_rows,
            'templateInheritedMeshes':94,'templateExportedMeshes':len(inherited_rows),'inheritanceIssues':inheritance['issues'],
            'functionalMeshes':normalized_rows,'newAnimationParts':len(animation['parts']),'unityVerified':False}
    (OUT/'Export_QA.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf8')
    print(json.dumps({'status':result['status'],'issues':issues,'staticObjects':len(objects),'staticMeshes':result['staticMeshes'],'staticBoundsMaximumError':bounds_max,'functionalMeshes':normalized_rows}))
    return result

if __name__=='__main__':
    raise SystemExit(1 if run()['issueCount'] else 0)
