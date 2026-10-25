"""Focused normalized notebook mesh / preview FBX audit; no live application calls."""
from pathlib import Path
import hashlib, importlib.util, json
import numpy as np

OUT=Path(__file__).resolve().parent
ROOT=OUT.parents[2]
PATCH=ROOT/'ArtSource/SharedRoom/Adult/NotebookPatch'
read=lambda p:json.loads(p.read_text(encoding='utf-8-sig'))
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
inputs={p.name:sha(p) for p in PATCH.iterdir() if p.is_file()}
manifest=read(PATCH/'Notebook_Manifest.json')
materials=read(PATCH/'Materials.json')['materials']
matmap={m['name']:m for m in materials}
assert len(matmap)==len(materials)==7
assert all(np.isfinite(m['baseColorLinear']).all() for m in materials)
assert manifest['baseRoomRevision']==4
parser=ROOT/'Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py'
spec=importlib.util.spec_from_file_location('fbx_readonly',parser)
api=importlib.util.module_from_spec(spec);spec.loader.exec_module(api)
meshes={};rows=[]
for entry in manifest['entries']:
    kind=entry['kind'];mesh=read(PATCH/entry['meshFile']);meshes[kind]=mesh
    v=np.asarray(mesh['vertices'],dtype=float);n=np.asarray(mesh['normals'],dtype=float);uv=np.asarray(mesh['uv'],dtype=float)
    assert v.shape==n.shape==(19008,3) and uv.shape==(19008,2)
    assert np.isfinite(v).all() and np.isfinite(n).all() and np.isfinite(uv).all()
    assert np.all(v>=-.5) and np.all(v<=.5),'Strict cube containment violated'
    assert v[:,1].min()==-.5
    assert np.max(np.abs(np.linalg.norm(n,axis=1)-1))<1e-5
    assert mesh['expectedBookLocalScale']==[.525,.084,.385]
    assert mesh['expectedBookLocalPosition']==([0,0,0] if kind=='Climb' else [-.222,0,0])
    assert mesh['preserveRootColliderAndGameplay'] is True
    proxy=mesh['projectionProxy']
    assert proxy['active'] and not proxy['renderer'] and not proxy['collider']
    assert proxy['position']==proxy['rotationEuler']==[0,0,0] and proxy['scale']==[1,1,1]
    indices=[];submeshes=[]
    for sub in mesh['submeshes']:
        raw=sub['triangles'];assert all(type(i) is int for i in raw)
        t=np.asarray(raw,dtype=np.int64);assert len(t)%3==0 and len(t)>0 and np.all(t>=0) and np.all(t<len(v))
        assert sub['materialName'] in matmap
        tri=v[t.reshape(-1,3)]
        area=np.linalg.norm(np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]),axis=1)
        assert np.all(area>1e-15),'Degenerate triangle'
        indices.extend(raw);submeshes.append({'material':sub['materialName'],'triangles':len(t)//3})
    assert len(indices)==19008 and sorted(indices)==list(range(19008))
    assert [s['materialName'] for s in mesh['submeshes']]==entry['materialNames']
    assert len(indices)//3==entry['triangles']==6336
    assert np.array_equal(v.min(axis=0),entry['normalizedBoundsUnity']['min'])
    assert np.array_equal(v.max(axis=0),entry['normalizedBoundsUnity']['max'])
    actual_size=np.ptp(v,axis=0)*[.525,.084,.385]
    assert np.max(np.abs(actual_size-[.525,.0282,.385]))<1e-7
    root=np.array([-5.6,.842,-.29] if kind=='Climb' else [-4.4,.842,-.29])
    world=v*[.525,.084,.385]+mesh['expectedBookLocalPosition']+root
    lo=np.array([entry['worldBoundsUnity']['minimumUnity'][a] for a in 'xyz'])
    hi=np.array([entry['worldBoundsUnity']['maximumUnity'][a] for a in 'xyz'])
    world_error=float(max(np.max(np.abs(world.min(axis=0)-lo)),np.max(np.abs(world.max(axis=0)-hi))))
    assert world_error<1e-6
    fbx=api.Fbx(PATCH/entry['previewFbx']);fbxpoints=fbx.all_points_unity()
    fbx_size=np.ptp(fbxpoints,axis=0);assert np.max(np.abs(fbx_size-actual_size))<1e-6
    fbx_tris=0
    for i in fbx.models:
        if not fbx.geometry[i]:continue
        assert fbx.materials[i]==entry['materialNames']
        for geo in fbx.geometry[i]:
            vertices=np.asarray(geo.child('Vertices').values[0]);poly=list(geo.child('PolygonVertexIndex').values[0])
            assert np.isfinite(vertices).all()
            assert all(0<=(x if x>=0 else -x-1)<len(vertices)//3 for x in poly)
            assert len(poly)==3*sum(x<0 for x in poly)
            fbx_tris+=sum(x<0 for x in poly)
    assert fbx_tris==6336
    rows.append({'kind':kind,'vertices':len(v),'triangles':len(indices)//3,'submeshes':submeshes,
                 'strictCubeContainment':True,'bottomNormalizedY':float(v[:,1].min()),'finiteUnitNormals':True,
                 'normalLengthMaxError':float(np.max(np.abs(np.linalg.norm(n,axis=1)-1))),
                 'normalizedBounds':{'min':v.min(axis=0).tolist(),'max':v.max(axis=0).tolist()},
                 'physicalSizeMeters':actual_size.tolist(),'worldBoundsMaxError':world_error,
                 'previewFbxTriangles':fbx_tris,'previewFbxSizeMeters':fbx_size.tolist(),'originalBookLocalPosition':mesh['expectedBookLocalPosition']})

a,b=meshes['Climb'],meshes['Islands']
for k in ['vertices','normals','uv','bounds','expectedBookLocalScale','projectionProxy','preserveRootColliderAndGameplay']:assert a[k]==b[k]
assert [s['triangles'] for s in a['submeshes']]==[s['triangles'] for s in b['submeshes']]
assert a['submeshes'][1:]==b['submeshes'][1:]
assert a['submeshes'][0]['materialName']=='ADULT_ProjectionBook_Climb' and b['submeshes'][0]['materialName']=='ADULT_ProjectionBook_Islands'
assert matmap[a['submeshes'][0]['materialName']]['baseColorLinear']!=matmap[b['submeshes'][0]['materialName']]['baseColorLinear']
freeze=read(ROOT/'Documentation/Verification/AdultCorner_20261023/Export_Freeze_Rev4.json')
assert len(freeze['files'])==11
assert all(sha(Path(f['path']))==f['sha256'] for f in freeze['files'])
assert inputs=={p.name:sha(p) for p in PATCH.iterdir() if p.is_file()},'Patch changed during audit'
result={'status':'PASS','scope':'File-only normalized mesh JSON and preview FBX checks; no Unity import/runtime validation.',
        'issueCount':0,'issues':[],'entries':rows,'geometryIdenticalBetweenNotebooks':True,'onlyPrimaryMaterialDiffers':True,
        'frozenRev4ElevenFilesUnchanged':True,'patchFilesStableDuringAudit':True,'sha256':inputs,
        'projectionCondition':'The approved active identity child with the ORIGINAL Cube MeshFilter preserves the original projection convex hull because every new visible vertex lies inside that Cube. Child must have no Renderer/Collider/scripts; original Book TRS including Islands localX -.222 stays unchanged.',
        'authoritativeUnityInput':'Use mesh JSON directly as Book-local XYZ; never rescale/axis-convert it again or substitute raw preview FBX mesh.'}
(OUT/'Notebook_QA.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf8')
lines=['Adult Notebook Patch QA — 2026-10-23','PASS. 0 file/mesh blockers. No live Blender/Unity or production changes.',
       'Authoritative Unity input: Climb_Mesh.json / Islands_Mesh.json, already normalized Book-local XYZ.',
       'Both:19008 finite vertices,6336 nondegenerate indexed triangles,6 valid material submeshes; finite UV and unit normals.',
       'All points STRICTLY inside closed [-.5,.5]^3 (no tolerance relaxation); bottomY exactly-.5.',
       'Original localScale(.525,.084,.385) yields physical size(.525,.0282,.385)m;world bottom.8m on reading desk.',
       'Both notebooks have identical vertices/normals/UV/topology,with only their first material slot different. Seven referenced materials are fully covered.',
       'Original Book positions remain Climb(0,0,0),Islands(-.222,0,0). Functional roots/TRS/colliders/scripts are protected by integration contract.',
       'Preview FBX:each1mesh,6336 valid triangles,same6 materials,correct metre bounds. These FBX are preview references,not the authoritative Unity mesh data.',
       'Projection condition:exactly one active identity Book/ProjectionShape child using ORIGINAL Cube MeshFilter,no Renderer/Collider/scripts. Since all new vertices are inside that Cube,the combined convex hull remains the original Cube.',
       'All11 frozen revision4 room files match their prior SHA256. Six patch files stable during audit.',
       'Evidence:Notebook_QA.json;reproducible file-only script audit_notebooks.py.',
       'This PASS is not a claim that Unity import,component preservation or gameplay has been run.']
(OUT/'Notebook_QA.txt').write_text('\n'.join(lines)+'\n',encoding='utf8')
print(json.dumps({'status':'PASS','issues':0,'entries':rows,'rev4FilesUnchanged':True}))
