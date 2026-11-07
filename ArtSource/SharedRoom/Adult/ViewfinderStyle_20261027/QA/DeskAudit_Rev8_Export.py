"""Independent, file-only comparison of rev8 against frozen rev7.

Writes only this QA directory. Never invokes Blender, Unity or an importer.
"""
from pathlib import Path
import importlib.util
import json
import math
import numpy as np

OUT=Path(__file__).resolve().parent
spec=importlib.util.spec_from_file_location('desk_baseline_helpers',OUT/'DeskAudit_Rev7_Baseline.py')
B=importlib.util.module_from_spec(spec);spec.loader.exec_module(B)
ROOT=OUT.parent
NEW=ROOT/'UnityExport'
OLD=B.BASE


def maximum_error(a,b):
    if isinstance(a,dict):
        if set(a)!=set(b):return float('inf')
        return max((maximum_error(a[k],b[k]) for k in a),default=0)
    if isinstance(a,(list,tuple)):
        if len(a)!=len(b):return float('inf')
        return max((maximum_error(x,y) for x,y in zip(a,b)),default=0)
    if isinstance(a,(int,float)) and not isinstance(a,bool):return abs(a-b)
    return 0 if a==b else float('inf')


def uv_serialization_difference(og,ng):
    """Compare expanded UV corners, never direct-table order.

    Blender's unchanged bevel UV evaluation can differ by one float32 ULP.
    Other layers, shape and material indices are independently exact.
    """
    nonuv=lambda g:[c for c in g.children if c.name.startswith(('LayerElementNormal','LayerElementSmoothing','LayerElementTangent','LayerElementBinormal'))]
    if B.node_hash(nonuv(og))!=B.node_hash(nonuv(ng)):return None
    oldlayers=[c for c in og.children if c.name=='LayerElementUV']
    newlayers=[c for c in ng.children if c.name=='LayerElementUV']
    if len(oldlayers)!=len(newlayers):return None
    rows=[]
    for a,b in zip(oldlayers,newlayers):
        for k in ['Name','MappingInformationType','ReferenceInformationType']:
            if a.child(k).values!=b.child(k).values:return None
        if a.child('MappingInformationType').values[0]!='ByPolygonVertex':return None
        av=np.asarray(a.child('UV').values[0]).reshape((-1,2));bv=np.asarray(b.child('UV').values[0]).reshape((-1,2))
        ai=np.asarray(a.child('UVIndex').values[0],dtype=int) if a.child('UVIndex') else np.arange(len(av))
        bi=np.asarray(b.child('UVIndex').values[0],dtype=int) if b.child('UVIndex') else np.arange(len(bv))
        if len(ai)!=len(bi):return None
        error=float(np.max(np.abs(av[ai]-bv[bi])))
        if not math.isfinite(error) or error>1e-7:return None
        rows.append({'layerIndex':a.values[0],'polygonCorners':len(ai),'maximumExpandedUvError':error,'directTableIndicesReordered':not np.array_equal(ai,bi)})
    return rows


def main():
    paths=sorted(p for p in NEW.rglob('*') if p.is_file())
    extra=[ROOT/p for p in ['Changes.json','Renderer_MaterialSlots.json','Geometry_Changes.json','QA/Export_Source_QA.json','QA/FrozenSource.json']]
    before={p.relative_to(B.ROOT).as_posix():B.sha(p) for p in paths+extra}
    baseline=B.read(OUT/'DeskAudit_Rev7_Baseline.json')
    layout=B.read(NEW/'Room_Layout.json');oldlayout=B.read(OLD/'Room_Layout.json')
    changes=B.read(ROOT/'Changes.json');slots=B.read(ROOT/'Renderer_MaterialSlots.json')
    source=B.read(ROOT/'QA/Export_Source_QA.json')
    materials=B.read(NEW/'Materials.json')['materials']
    animation=B.read(NEW/'Furniture_Animations.json')
    issues=[];checks=[]
    def check(name,ok,details=None):
        checks.append({'check':name,'passed':bool(ok),**({'details':details} if details is not None else {})})
        if not ok:issues.append(name)
    oldmap={r['sourceName']:r for r in oldlayout['objects']}
    newmap={r['sourceName']:r for r in layout['objects']}
    bevel=set(changes['beveledObjects']);newnames=set(changes['newObjects'])
    check('Expected 133 distinct bevel exceptions',len(bevel)==133)
    check('Exactly one added source object, no removed sources',set(newmap)-set(oldmap)==newnames=={'Adult_VF_WorkDeskPad'} and set(oldmap)<=set(newmap))
    check('Static manifest 943 nodes / 913 meshes',len(newmap)==len(layout['objects'])==943 and sum(r['type']=='MESH' for r in layout['objects'])==913)
    oldtrserrors={}
    for name,a in oldmap.items():
        b=newmap[name]
        for k in ['exportName','exportPath','type','collider','defaultVisible']:
            if a[k]!=b[k]:oldtrserrors[name+':'+k]='different'
        for k in ['positionUnity','rotationUnity','scaleUnity','worldMatrixBlender']:
            err=maximum_error(a[k],b[k])
            if err>1e-6:oldtrserrors[name+':'+k]=err
    check('All 942 original manifest paths, TRS, colliders, visibility preserved',not oldtrserrors,oldtrserrors)
    protected_differences={k:maximum_error(v,layout[k]) for k,v in baseline['protectedManifestFields'].items() if maximum_error(v,layout[k])>1e-6}
    check('Five functional roots, support/mirror/template dimensions and migration contracts unchanged',not protected_differences,protected_differences)
    check('Template material/bevel exception stated explicitly',layout['templateInheritance']['preserveMeshUvModifiersMaterials'] is False and bool(layout['templateInheritance'].get('revision8Exception')))
    check('Source reports zero old world transform drift and all 984 raw meshes/UV retained',source['originalNonPreviewWorldMatrixMaxError']==0 and source['sourceRawMeshesAndUVUnchanged']==984)
    check('Four parts / eight named animation takes preserved',animation==baseline['animationManifest'] and len(animation['parts'])==4)
    frozen=[r for r in baseline['inputSHA256'] if '/BedOrientation_20261026/UnityExport/' in r]
    frozenstable=all(B.sha(B.ROOT/r)==baseline['inputSHA256'][r] for r in frozen)
    check('Frozen rev7 package remains byte identical',frozenstable)
    preserved=[p for p in paths if p.relative_to(NEW).as_posix() not in {'Room_Layout.json','Materials.json','Models/AdultRoom_Static.fbx'}]
    unchanged={p.relative_to(NEW).as_posix():B.sha(p)==B.sha(OLD/p.relative_to(NEW)) for p in preserved}
    check('Seven independent FBX plus Furniture_Animations JSON byte identical',len(unchanged)==8 and all(unchanged.values()),unchanged)
    notebookstable=all(B.sha(B.ROOT/r)==h for r,h in baseline['inputSHA256'].items() if '/NotebookPatch/' in r)
    check('NotebookPatch normalized meshes/materials/proxy contract unchanged on disk',notebookstable)
    fs=B.read(ROOT/'QA/FrozenSource.json')
    check('Original adult rev7 blend untouched',B.sha(Path(fs['path']))==fs['sha256'])

    newrecord=B.fbx_record(NEW/layout['staticModel'],layout)
    oldrecord=baseline['fbx']['Models/AdultRoom_Static.fbx']
    f=B.parser.Fbx(NEW/layout['staticModel']);oldf=B.parser.Fbx(OLD/layout['staticModel'])
    oldfbx={r['path']:r for r in oldrecord['models']};newfbx={r['path']:r for r in newrecord['models']}
    check('Actual static FBX 944 nodes including AssetRoot / 913 meshes',newrecord['modelCount']==944 and newrecord['meshCount']==913)
    check('Actual FBX has exactly manifest paths plus AssetRoot',set(newfbx)=={'AssetRoot'}|{r['exportPath'] for r in layout['objects']})
    check('Actual static FBX contains no animation',not newrecord['animationSummary'])
    transform_errors=[];geometry_unexpected=[];changed_geometry=[];slot_errors=[];unchanged_geometry_count=0;uv_only_differences=[]
    for path,a in oldfbx.items():
        if path not in newfbx:continue
        b=newfbx[path];name=a['sourceName']
        if maximum_error(a['worldMatrixFbx'],b['worldMatrixFbx'])>1e-5:transform_errors.append(path)
        if a['localProperties']!=b['localProperties']:
            # All serialized local props, including rotations/scales, remain exact.
            transform_errors.append(path+':localProperties')
        if name=='Bed_Main':
            if b['orderedMaterialSlots']!=changes['bedFabricSlots']:slot_errors.append(path)
        elif a['orderedMaterialSlots']!=b['orderedMaterialSlots']:slot_errors.append(path)
        if a['geometry']!=b['geometry']:
            # Do not add objects to the geometry exception list for reordered
            # UV direct tables and <=1e-7 UV evaluation roundoff.
            if name not in bevel|{'Bed_Main'} and len(a['geometry'])==len(b['geometry'])==1:
                ag=a['geometry'][0];bg=b['geometry'][0]
                equal_other=all(ag[k]==bg[k] for k in ag if k!='normalUvSmoothingSHA256')
                semantic=uv_serialization_difference(oldf.geometry[oldf.paths[path]][0],f.geometry[f.paths[path]][0]) if equal_other else None
                if semantic is not None:
                    uv_only_differences.append({'sourceName':name,'verticesTopologyMaterialAndNormalsExact':True,'uvLayers':semantic})
                    continue
            changed_geometry.append(name)
            if name not in bevel|{'Bed_Main'}:geometry_unexpected.append(path)
            if name in bevel:
                if any(len(b['orderedMaterialSlots'])!=1 or layer['usedSlotIndices']!=[0] for g in b['geometry'] for layer in g['materialAssignments']):slot_errors.append(path+':bevel material assignments')
        elif a['geometry']:unchanged_geometry_count+=1
    check('Actual original FBX hierarchy/local properties/world matrices unchanged',not transform_errors,transform_errors)
    check('Actual evaluated geometry changes confined to 133 bevels and bed partition',not geometry_unexpected and set(changed_geometry)<=bevel|{'Bed_Main'},geometry_unexpected)
    check('Unchanged meshes with UV serialization variation match expanded corner UV within 1e-7',all(layer['maximumExpandedUvError']<=1e-7 for row in uv_only_differences for layer in row['uvLayers']),{'meshCount':len(uv_only_differences),'maximumUvError':max((layer['maximumExpandedUvError'] for row in uv_only_differences for layer in row['uvLayers']),default=0),'noGeometryWhitelistExpansion':True})
    check('All 133 listed bevel objects have evaluated geometry changes',bevel<=set(changed_geometry),sorted(bevel-set(changed_geometry)))
    check('Per-renderer material slots preserved except specified bed mapping',not slot_errors,slot_errors)
    slotmap={r['exportPath']:r for r in slots['renderers']}
    slotmanifest_errors=[]
    for path,r in newfbx.items():
        if not r['geometry']:continue
        if path not in slotmap or slotmap[path]['materialSlots']!=r['orderedMaterialSlots']:slotmanifest_errors.append(path)
        used=set(i for g in r['geometry'] for layer in g['materialAssignments'] for i in layer['usedSlotIndices'])
        if path in slotmap and used!=set(slotmap[path]['usedSlotIndices']):slotmanifest_errors.append(path+':used')
        if not all(0<=i<len(r['orderedMaterialSlots']) for i in used):slotmanifest_errors.append(path+':invalid index')
    check('Renderer_MaterialSlots matches all 913 actual FBX slot arrays and face indices',len(slotmap)==913 and not slotmanifest_errors,slotmanifest_errors)

    bounderrors=[];bounddeltas=[]
    for r in layout['objects']:
        if r['type']!='MESH':continue
        pts=f.model_points_unity(f.paths[r['exportPath']]);actual=B.parser.make_bounds(pts.min(axis=0),pts.max(axis=0))
        err=B.parser.bounds_error(actual,r['boundsUnity'])
        if err>1e-4:bounderrors.append({'sourceName':r['sourceName'],'manifestError':err})
        if r['sourceName'] in oldmap:
            drift=B.parser.bounds_error(actual,oldmap[r['sourceName']]['boundsUnity'])
            if drift>1e-4:bounddeltas.append({'sourceName':r['sourceName'],'maximumBoundsDeltaMetres':drift})
    check('All 913 actual mesh world bounds match new manifest within 0.1 mm',not bounderrors,bounderrors)
    check('All original mesh bounds retained within 0.1 mm',not bounddeltas,bounddeltas)

    bedpath=oldmap['Bed_Main']['exportPath'];a=oldfbx[bedpath];b=newfbx[bedpath]
    check('Bed shape, normals and UV unchanged',len(a['geometry'])==len(b['geometry'])==1 and all(a['geometry'][0][k]==b['geometry'][0][k] for k in ['shapeSHA256','normalUvSmoothingSHA256','vertexCount','polygonCount']))
    og=oldf.geometry[oldf.paths[bedpath]][0];ng=f.geometry[f.paths[bedpath]][0]
    oi=list(og.child('LayerElementMaterial').child('Materials').values[0]);ni=list(ng.child('LayerElementMaterial').child('Materials').values[0])
    polygons=[];p=[]
    for i in og.child('PolygonVertexIndex').values[0]:
        p.append(-i-1 if i<0 else i)
        if i<0:polygons.append(p);p=[]
    adj=[set() for _ in range(len(og.child('Vertices').values[0])//3)]
    for p in polygons:
        for x,y in zip(p,p[1:]+p[:1]):adj[x].add(y);adj[y].add(x)
    seen=set();islands=[]
    for seed in range(len(adj)):
        if seed in seen:continue
        todo=[seed];seen.add(seed);component=set()
        while todo:
            v=todo.pop();component.add(v)
            for n in adj[v]:
                if n not in seen:seen.add(n);todo.append(n)
        if len(component)==112:islands.append(component)
    changed=[i for i in range(len(oi)) if oi[i]!=ni[i]]
    expected=[i for i,p in enumerate(polygons) if len(islands)==1 and p[0] in islands[0] and oi[i]==0]
    beddetails={'rawSourceFacesDeclared':changes['duvetBindingFaces'],'trianglesChangedInActualFbx':len(changed),
        'unique112VertexDuvetIsland':len(islands)==1,'changedTriangleIndices':changed,'newOrderedSlots':b['orderedMaterialSlots']}
    check('Bed only reassigns original duvet slot0 faces to new slot4',len(oi)==len(ni)==len(polygons) and len(islands)==1 and changed==expected and all(oi[i]==0 and ni[i]==4 for i in changed),beddetails)

    oldm={r['name']:r for r in baseline['globalMaterials']};newm={r['name']:r for r in materials};decl={r['name']:r for r in changes['palette']}
    added=set(newm)-set(oldm)
    check('67 materials: 62 previous names retained plus five declared VF names',len(materials)==len(newm)==67 and set(oldm)<=set(newm) and added=={'ADULT_VF_QuiltLinen','ADULT_VF_QuiltSage','ADULT_VF_PillowLinen','ADULT_VF_QuiltBinding','ADULT_VF_DeskPad'})
    changedmaterials={n for n in oldm if oldm[n]!=newm[n]}
    check('Only 34 declared existing materials changed',len(changedmaterials)==34 and changedmaterials==set(decl)-added,sorted(changedmaterials))
    paletteerrors=[]
    for n,entry in decl.items():
        m=newm[n];rgb=[int(entry['hexSRGB'][i:i+2],16)/255 for i in (0,2,4)]+[1]
        if maximum_error(m['baseColorSrgb'],rgb)>1e-6 or abs(m['roughness']-entry['roughness'])>1e-6 or abs(m['metallic']-entry['metallic'])>1e-6:paletteerrors.append(n)
    check('Exported colors, roughness and metallic match all 39 declared palette entries',not paletteerrors,paletteerrors)
    allfbxnames=set(newrecord['materialNames'])
    for name,r in baseline['fbx'].items():
        if name!='Models/AdultRoom_Static.fbx':allfbxnames.update(r['materialNames'])
    check('All static/copied animation/pickup slots resolve to new Materials palette',allfbxnames<=set(newm),sorted(allfbxnames-set(newm)))
    check('Mirror preview, window transmission, lamp/screen emission records unchanged',all(oldm[n]==newm[n] for n in ['MOL_Mirror_Preview','MOL_Window_Glass','ADULT_Lamp','ADULT_Screen']))
    pad=newmap['Adult_VF_WorkDeskPad'];pb=pad['boundsUnity'];desk=newmap['Adult_WorkDesk_Top']['boundsUnity']
    pad_ok=pad['collider']=='none' and abs(pb['minimumUnity']['y']-desk['maximumUnity']['y'])<1e-5 and all(pb['minimumUnity'][axis]>=desk['minimumUnity'][axis] and pb['maximumUnity'][axis]<=desk['maximumUnity'][axis] for axis in 'xz')
    check('New visual-only desk pad supported on desktop, no collider',pad_ok,{'padBounds':pb,'desktopTopY':desk['maximumUnity']['y']})
    after={p.relative_to(B.ROOT).as_posix():B.sha(p) for p in paths+extra}
    check('Inputs stable during independent audit',before==after)
    result={'status':'PASS' if not issues else 'FAIL','auditType':'File-only independent FBX and contract comparison; no live Blender/Unity',
        'revision':8,'baselineRevision':7,'inputFilesStable':before==after,'inputSHA256':after,
        'checks':checks,'issues':issues,'counts':{'manifestNodes':len(newmap),'staticMeshes':newrecord['meshCount'],'actualFbxModelsWithAssetRoot':newrecord['modelCount'],'materials':len(materials),'originalMeshesByteExactIncludingAssignments':unchanged_geometry_count,'additionalMeshesGeometricallyExactWithUvRoundoff':len(uv_only_differences),'bevelObjects':len(bevel),'parts':4,'clips':8},
        'uvSerializationDifferences':uv_only_differences,
        'bedMaterialPartition':beddetails,'changedGeometrySourceNames':changed_geometry,'unchangedFileHashes':{n:B.sha(NEW/n) for n in unchanged},
        'limitations':['Source raw mesh/UV preservation comes from owner source report plus independent exported-geometry checks; blend was not opened.','Visual style, live Unity shader/outline/light behavior remain for coordinator verification.']}
    (OUT/'DeskAudit_Rev8_Export_QA.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'status':result['status'],'passed':sum(c['passed'] for c in checks),'checks':len(checks),'issues':issues,'counts':result['counts'],'bed':beddetails},ensure_ascii=False))
    return not issues


if __name__=='__main__':raise SystemExit(0 if main() else 1)
