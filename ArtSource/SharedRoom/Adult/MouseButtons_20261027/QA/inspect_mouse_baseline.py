"""Offline mouse interface baseline. Never opens or modifies Blender/Unity."""
from pathlib import Path
import importlib.util
import json

OUT=Path(__file__).resolve().parent
ADULT=OUT.parents[1]
STYLE=ADULT/'ViewfinderStyle_20261027'
PACKAGE=STYLE/'UnityExport'
spec=importlib.util.spec_from_file_location('mouse_fbx_helpers',STYLE/'QA/DeskAudit_Rev7_Baseline.py')
B=importlib.util.module_from_spec(spec);spec.loader.exec_module(B)


def main():
    inputs=sorted(p for p in PACKAGE.rglob('*') if p.is_file())
    before={p.relative_to(B.ROOT).as_posix():B.sha(p) for p in inputs}
    layout=B.read(PACKAGE/'Room_Layout.json')
    pickup=next(r for r in layout['pickups'] if r['itemId']=='mouse')
    relocation=next(r for r in layout['relocations'] if r['rootPath']==pickup['rootPath'])
    path=PACKAGE/pickup['model'];f=B.parser.Fbx(path)
    record=B.fbx_record(path,layout)
    pose=B.parser.unity_pose_matrix(pickup)
    details=[]
    for p,i in sorted(f.paths.items()):
        if not f.geometry[i]:continue
        points=f.model_points_unity(i)
        world=B.parser.transform_points(points,pose)
        geometry=f.geometry[i][0]
        details.append({'path':p,'sourceMeshName':f.name(f.models[i]).removesuffix('.001'),
            'parentPath':p.rsplit('/',1)[0],
            'orderedMaterialSlots':f.materials[i],
            'localPropertiesFbx':f.models[i].props(),
            'boundsInPickupLocalUnity':f.bounds([i]),
            'boundsInRoomWorldUnity':B.parser.make_bounds(world.min(axis=0),world.max(axis=0)),
            'vertexCount':len(geometry.child('Vertices').values[0])//3,
            'triangleCount':sum(v<0 for v in geometry.child('PolygonVertexIndex').values[0])})
    points=f.all_points_unity();world=B.parser.transform_points(points,pose)
    overall=f.bounds()
    materialnames={n for d in details for n in d['orderedMaterialSlots']}
    materials=[r for r in B.read(PACKAGE/'Materials.json')['materials'] if r['name'] in materialnames]
    after={p.relative_to(B.ROOT).as_posix():B.sha(p) for p in inputs}
    result={'status':'PASS','auditType':'Read-only frozen rev8 actual binary FBX mouse baseline',
        'baselineRevision':8,'inputFilesStable':before==after,'inputSHA256':after,
        'modelPath':str(path),'modelSHA256':f.hash,
        'coordinateConvention':'Pickup-local Unity metres: full FBX AssetRoot transform evaluated, FBX world Z reflected for Unity. These model coordinates are local to the original functional pickup wrapper, not final room world. Apply manifest root position/quaternion/scale exactly once for room world. Preserve the existing AssetRoot axis conversion; never recenter, apply an extra x100, or repeat historical canonical migration.',
        'pickupManifestRecord':pickup,'relocationHistoricalRecord':relocation,
        'overallBoundsInPickupLocalUnity':overall,
        'overallBoundsInRoomWorldUnity':B.parser.make_bounds(world.min(axis=0),world.max(axis=0)),
        'maximumBoundsErrorVersusManifest':B.parser.bounds_error(overall,pickup['localBoundsUnity']),
        'fbxFullFingerprint':record,'meshDetails':details,
        'materialAuthority':'Use frozen rev8 Materials.json values by exact name. The preserved mouse FBX contains older embedded colors; do not let its old embedded palette overwrite rev8 Adult-only materials.',
        'currentRev8MouseMaterialRecords':materials,
        'sourceConstructionEvidence':{'script':'ArtSource/SharedRoom/Adult/04_props_reuse.py','line':73,
            'buttonSourceNames':['Adult_Mouse_Button_0','Adult_Mouse_Button_1'],
            'nominalOriginalBoxDimensionsBlender':[.073,.098,.017],
            'originalButtonTiltRadians':[-.19,0,0],'originalBevelWidth':.006},
        'editBoundary':{'geometryMayChange':['AssetRoot/Adult_Mouse_Button_0.001','AssetRoot/Adult_Mouse_Button_1.001'],
            'geometryMustRemain':['AssetRoot/Adult_Mouse_Base.001','AssetRoot/Adult_Mouse_PalmShell.001','AssetRoot/Adult_Mouse_Scroll.001'],
            'preserveAllNodePathsAndTrs':True,'preserveRootPivotAndOverallLocalBounds':True,
            'preserveAllMaterialSlotNamesAndIndices':True,'noColliderOrRuntimeChanges':True,
            'notes':'Button meshes do not set any overall AABB extreme. Shell sets horizontal extrema/minY, scroll sets maxY. Shrinking button vertices in place can preserve total bounds and every existing object transform.'},
        'notValidated':'No saved/live Unity scene inspected in this task. Preserve existing collider component identity and configuration; do not infer collider dimensions from visual FBX.'}
    assert before==after
    assert len(details)==5 and len(f.models)==6 and not f.animations()
    assert result['maximumBoundsErrorVersusManifest']<1e-5
    (OUT/'Mouse_Rev8_Baseline.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'status':'PASS','modelSHA256':f.hash,'nodes':len(f.models),'meshes':len(details),'materials':len(materialnames),'boundsError':result['maximumBoundsErrorVersusManifest'],'meshesSummary':[{'name':d['sourceMeshName'],'vertices':d['vertexCount'],'triangles':d['triangleCount'],'slots':d['orderedMaterialSlots']} for d in details]}))


if __name__=='__main__':main()
