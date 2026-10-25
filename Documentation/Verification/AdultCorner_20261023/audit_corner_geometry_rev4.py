"""Revision4-only frozen FBX geometry supplement; no Unity/Blender imports or calls."""
from pathlib import Path
import importlib.util
import hashlib
import json
import numpy as np

OUT = Path(__file__).resolve().parent
PROJECT = OUT.parents[2]
EXPORT = PROJECT/'ArtSource/SharedRoom/Adult/UnityExport'
OLD = PROJECT/'ArtSource/SharedRoom/Adult/Revision_BeforeCorner/UnityExport'
read = lambda p: json.loads(p.read_text(encoding='utf-8-sig'))
sha = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()


def main():
    spec = importlib.util.spec_from_file_location('rev4_fbx_geometry', OUT/'audit_export_fbx_rev4.py')
    api = importlib.util.module_from_spec(spec); spec.loader.exec_module(api)
    layout, old_layout = read(EXPORT/'Room_Layout.json'), read(OLD/'Room_Layout.json')
    assert layout['revision'] == 4 and old_layout['revision'] == 3
    freeze = read(OUT/'Export_Freeze_Rev4.json')
    frozen = {str(Path(row['path']).relative_to(EXPORT)): row['sha256'] for row in freeze['files']}
    assert len(frozen) == 11 and all(sha(EXPORT/n) == h for n,h in frozen.items())
    animations = read(EXPORT/'Furniture_Animations.json')['parts']
    static = api.Fbx(EXPORT/layout['staticModel'])
    static_meshes = [(static.path_of(i), static.model_points_unity(i)) for i in static.models if static.geometry[i]]
    static_names = [v[0] for v in static_meshes]
    static_lo = np.array([p.min(axis=0) for _,p in static_meshes])
    static_hi = np.array([p.max(axis=0) for _,p in static_meshes])
    results = {'scope':'Frozen revision4 binary FBX; file-only, no Unity import or play validation.', 'freeze11Matches':True}
    issues = []

    # Independent true-mesh whole-sweep boxes are conservative: a zero-hit pure
    # translation sweep proves clearance for all positions, including own housing.
    drawer_checks = []
    for part in animations:
        if part['kind'] != 'translation': continue
        fbx = api.Fbx(EXPORT/part['model'])
        pose = api.unity_pose_matrix(part['closedTransformUnity'])
        travel = np.array([part['travelUnity'][a] for a in 'xyz'])
        assert np.max(np.abs(travel-[.4,0,0])) < 1e-5
        assert np.max(np.abs(pose[:3,3]-[-4.025, .305 if 'Lower' in part['id'] else .675, 7.83])) < 1e-5
        collisions = []
        for i in fbx.models:
            if not fbx.geometry[i]: continue
            points = api.transform_points(fbx.model_points_unity(i), pose)
            lo = points.min(axis=0)+np.minimum(travel,0)
            hi = points.max(axis=0)+np.maximum(travel,0)
            overlap = np.minimum(static_hi,hi)-np.maximum(static_lo,lo)
            for j in np.flatnonzero(np.all(overlap>1e-5,axis=1)):
                collisions.append({'movingMesh':fbx.path_of(i),'staticMesh':static_names[j], 'overlap':overlap[j].tolist()})
        drawer_checks.append({'id':part['id'], 'meshCount':sum(bool(v) for v in fbx.geometry.values()),
                              'staticMeshCount':len(static_meshes),'closed':pose[:3,3].tolist(),
                              'opened':(pose[:3,3]+travel).tolist(),'continuousSweepCollisions':collisions})
        if collisions: issues.append(part['id']+' full translation sweep contacts static geometry')
    results['drawerContinuousSweep'] = drawer_checks

    # Re-exported doors can have different FBX header/document metadata. Compare
    # all actual mesh points, topology, material slots, curves and world placement.
    old_parts = {p['id']:p for p in read(OLD/'Furniture_Animations.json')['parts']}
    door_checks = []
    for part in animations:
        if part['kind'] != 'rotation': continue
        prior = old_parts[part['id']]
        same = sha(EXPORT/part['model']) == sha(OLD/prior['model'])
        new_fbx, old_fbx = api.Fbx(EXPORT/part['model']), api.Fbx(OLD/prior['model'])
        same_paths = set(new_fbx.paths) == set(old_fbx.paths)
        max_geometry_error = 0.; same_geometry = same_paths
        if same_paths:
            for path, model in new_fbx.paths.items():
                old_model = old_fbx.paths[path]
                npnts, opnts = new_fbx.model_points_unity(model), old_fbx.model_points_unity(old_model)
                same_geometry &= npnts.shape == opnts.shape and new_fbx.materials[model] == old_fbx.materials[old_model]
                if len(npnts) and npnts.shape == opnts.shape:
                    max_geometry_error = max(max_geometry_error,float(np.max(np.abs(npnts-opnts))))
                    same_geometry &= list(new_fbx.geometry[model][0].child('PolygonVertexIndex').values[0]) == list(old_fbx.geometry[old_model][0].child('PolygonVertexIndex').values[0])
        same_geometry &= max_geometry_error < 1e-6
        same_curves = new_fbx.animations() == old_fbx.animations()
        fields = ['closedTransformUnity','openedTransformUnity','angleDegreesUnity','travelUnity','objects']
        same_pose = all(part[k] == prior[k] for k in fields)
        door_checks.append({'id':part['id'],'binaryUnchanged':same,'placementAndMotionUnchanged':same_pose,
                            'actualGeometryTopologyMaterialsUnchanged':bool(same_geometry),'maximumVertexError':max_geometry_error,
                            'actualAnimationChannelsUnchanged':same_curves})
        if not (same_geometry and same_curves and same_pose): issues.append(part['id']+' changed unexpectedly')
    results['archiveDoorsPreservedFromRev3'] = door_checks

    pickup = next(p for p in layout['pickups'] if p['itemId']=='suitcase')
    old_pickup = next(p for p in old_layout['pickups'] if p['itemId']=='suitcase')
    new_case, old_case = api.Fbx(EXPORT/pickup['model']), api.Fbx(OLD/old_pickup['model'])
    assert set(new_case.paths) == set(old_case.paths)
    max_error = 0.; vertices=0; topology_same=True; materials_same=True
    for name,i in new_case.paths.items():
        old_i=old_case.paths[name]
        if not new_case.geometry[i]: continue
        npnts,opnts=new_case.model_points_unity(i),old_case.model_points_unity(old_i)
        assert npnts.shape == opnts.shape
        error=float(np.max(np.abs(npnts-(opnts*1.2+[0,.09,0])))); max_error=max(max_error,error)
        vertices += len(npnts)
        topology_same &= list(new_case.geometry[i][0].child('PolygonVertexIndex').values[0]) == list(old_case.geometry[old_i][0].child('PolygonVertexIndex').values[0])
        materials_same &= new_case.materials[i] == old_case.materials[old_i]
    resize=pickup['visualResize']
    center=np.array([resize['suggestedBoxColliderCenterUnity'][a] for a in 'xyz'])
    size=np.array([resize['suggestedBoxColliderSizeUnity'][a] for a in 'xyz'])
    assert np.max(np.abs(center-[0,.04,0]))<1e-8 and np.max(np.abs(size-[.505,.98,.354]))<1e-8
    root_pos=np.array([pickup['positionUnity'][a] for a in 'xyz'])
    assert np.max(np.abs(root_pos-[-3.85,.45,7.03]))<1e-5
    assert pickup['rotationUnity']==old_pickup['rotationUnity'] and pickup['scaleUnity']==old_pickup['scaleUnity']==dict(x=1.,y=1.,z=1.)
    pts=new_case.all_points_unity();vlo,vhi=pts.min(axis=0),pts.max(axis=0)
    lo,hi=center-size/2,center+size/2
    lower_pad,upper_pad=vlo-lo,hi-vhi
    assert np.min(lower_pad)>-1e-5 and np.min(upper_pad)>-1e-5
    world_lo,world_hi=root_pos+lo,root_pos+hi
    overlap=np.minimum(static_hi,world_hi)-np.maximum(static_lo,world_lo)
    hits=[static_names[j] for j in np.flatnonzero(np.all(overlap>1e-5,axis=1))]
    case_ok=max_error<1e-4 and topology_same and materials_same and not hits
    if not case_ok:issues.append('Suitcase scale/topology/material/collider geometry mismatch')
    results['suitcaseUniformGroundScale']={'uniformFactor':1.2,'actualVerticesCompared':vertices,
        'maximumVertexErrorMeters':max_error,'topologyUnchanged':bool(topology_same),'materialSlotsUnchanged':bool(materials_same),
        'rootIdentityPreserved':True,'expectedLocalVertexTransform':'new = old * 1.2 + (0,.09,0)',
        'actualLocalBounds':api.make_bounds(vlo,vhi),'worldVisualBounds':api.make_bounds(vlo+root_pos,vhi+root_pos),
        'approvedSameComponentBoxCenter':center.tolist(),'approvedSameComponentBoxSize':size.tolist(),
        'worldBox':api.make_bounds(world_lo,world_hi),'lowerPadding':lower_pad.tolist(),'upperPadding':upper_pad.tolist(),
        'boxStaticMeshCollisions':hits,'policy':'Only original 3D BoxCollider center/size change. Preserve component identity, flags, root scale, inventory, and 2D physics.'}

    # Shortened apron must clear its adjacent cabinet shells after both desk shifts.
    by_name={o['sourceName']:o for o in layout['objects']}
    apron_obj=by_name['Adult_WorkDesk_FrontApron']
    apron=static.model_points_unity(static.paths[apron_obj['exportPath']]);alo,ahi=apron.min(axis=0),apron.max(axis=0)
    pedestal_hits=[]
    for n,o in by_name.items():
        if o['type']!='MESH' or 'Pedestal' not in n:continue
        p=static.model_points_unity(static.paths[o['exportPath']]);ov=np.minimum(ahi,p.max(axis=0))-np.maximum(alo,p.min(axis=0))
        if np.all(ov>1e-5):pedestal_hits.append({'name':n,'overlap':ov.tolist()})
    results['shortenedApron']={'bounds':api.make_bounds(alo,ahi),'pedestalContacts':pedestal_hits}
    if pedestal_hits:issues.append('Work desk apron intersects pedestal')
    assert all(sha(EXPORT/n)==h for n,h in frozen.items()),'Frozen export changed during geometry checks'
    results['inputFilesStableDuringAudit']=True;results['issueCount']=len(issues);results['issues']=issues
    (OUT/'Export_QA_Rev4_Geometry_Data.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf8')
    print(json.dumps({'issueCount':len(issues),'issues':issues,'drawers':drawer_checks,'caseMaxVertexError':max_error,'caseBoxStaticHits':hits,'apronContacts':pedestal_hits}))
    return results


if __name__=='__main__':
    raise SystemExit(1 if main()['issueCount'] else 0)
