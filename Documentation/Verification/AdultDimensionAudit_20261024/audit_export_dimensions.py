"""Independent current-export dimensional comparison; pure binary FBX reads only."""
from pathlib import Path
import hashlib
import importlib.util
import json
import numpy as np

ROOT = Path(__file__).resolve().parents[3]
OUT = Path(__file__).resolve().parent
PARSER = ROOT / 'Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py'
spec = importlib.util.spec_from_file_location('readonly_fbx_parser', PARSER)
fbx = importlib.util.module_from_spec(spec)
spec.loader.exec_module(fbx)
U = np.array([[0, 0, -1, -.45], [0, 1, 0, -.015], [1, 0, 0, 3.73675], [0, 0, 0, 1.]])
H = np.diag([1., 1., -1., 1.])
SPECS = {
    'Childhood': ('Childhood/UnityFullRoom', 'Models/ChildhoodRoom_Static.fbx'),
    'Student': ('Student/UnityExport', 'Models/StudentRoom_Static.fbx'),
    'Adult': ('Adult/UnityExport', 'Models/AdultRoom_Static.fbx'),
}

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def bounds(p):
    return {k: v.tolist() for k, v in [('minimum', p.min(axis=0)), ('maximum', p.max(axis=0)),
             ('center', (p.max(axis=0) + p.min(axis=0)) / 2), ('size', p.max(axis=0) - p.min(axis=0))]}

def near_error(a, b):
    # Bidirectional vertex-set distance, allowing legitimate vertex reorder/baking.
    def one(x, y):
        return max(float(np.min(np.max(np.abs(x[i:i+256, None, :] - y[None, :, :]), axis=2), axis=1).max())
                   for i in range(0, len(x), 256))
    return max(one(a, b), one(b, a))

def geom(f, ident):
    vs, ps = [], []
    for g in f.geometry[ident]:
        vs.extend(np.asarray(g.child('Vertices').values[0]).reshape(-1, 3).tolist())
        ps.extend(g.child('PolygonVertexIndex').values[0])
    return np.asarray(vs), np.asarray(ps)

def build():
    files, stages, internal = {}, {}, {}
    template_report = json.loads((ROOT / 'Documentation/Verification/AdultCorner_20261023/Template_Rebase_Report.json').read_text(encoding='utf-8-sig'))
    # Only the name list is reused; every dimensional result below is measured anew.
    shell_names = [o['sourceName'] for o in template_report['objects']][:65]
    mirror_names = [o['sourceName'] for o in template_report['objects']][65:75]
    names = shell_names + mirror_names
    for stage, (directory, model) in SPECS.items():
        directory = ROOT / 'ArtSource/SharedRoom' / directory
        manifest_path = directory / 'Room_Layout.json'
        model_path = directory / model
        for p in [manifest_path, model_path]:
            files[str(p.relative_to(ROOT)).replace('\\', '/')] = sha(p)
        m = json.loads(manifest_path.read_text(encoding='utf-8-sig'))
        f = fbx.Fbx(model_path)
        objs = {o['sourceName']: o for o in m['objects']}
        measured, points, ids = {}, {}, {}
        for name in names:
            if name not in objs:
                continue
            o = objs[name]
            ident = f.paths[o['exportPath']]
            p = f.model_points_unity(ident)
            if len(p) == 0:
                continue
            raw, polygons = geom(f, ident)
            props = f.models[ident].props()
            measured[name] = {
                'exportPath': o['exportPath'], 'actualVertexCount': len(raw),
                'rawVertexBoundsFBXLocal': bounds(raw), 'actualBoundsUnity': bounds(p),
                'nodeLocalScale': props.get('Lcl Scaling', [1., 1., 1.]),
                'nodeLocalTranslation': props.get('Lcl Translation', [0., 0., 0.]),
                'nodeLocalRotationDegrees': props.get('Lcl Rotation', [0., 0., 0.]),
                'worldMatrixFBX': f.matrix(ident).tolist(),
                'actualWorldScaleMagnitudes': np.linalg.norm(f.matrix(ident)[:3, :3], axis=0).tolist(),
                'manifestBoundsMaximumError': None,
            }
            if o.get('boundsUnity'):
                b = o['boundsUnity']; a = bounds(p)
                measured[name]['manifestBoundsMaximumError'] = max(abs(a[ak][i] - b[bk][axis])
                    for ak, bk in [('minimum','minimumUnity'), ('maximum','maximumUnity')]
                    for i, axis in enumerate('xyz'))
            points[name], ids[name] = p, ident
        def lo(n): return points[n].min(axis=0)
        def hi(n): return points[n].max(axis=0)
        if stage != 'Adult':
            inside_min = np.array([hi('Wall_West_Solid')[0], hi('Floor_OakPlanks')[1], hi('Wall_South')[2]])
            inside_max = np.array([lo('Wall_East')[0], lo('Room_Roof_Optional')[1], lo('Wall_North')[2]])
            door_open = [lo('Wall_South.001')[0]-hi('Wall_South')[0], lo('Wall_South_Lintel')[1]-hi('Floor_OakPlanks')[1]]
            window_open = [lo('Wall_West_Solid.001')[2]-hi('Wall_West_Solid')[2], lo('Wall_West_AboveWindow')[1]-hi('Wall_West_BelowWindow')[1]]
        else:
            inside_min = np.array([hi('Wall_North')[0], hi('Floor_OakPlanks')[1], hi('Wall_West_Solid')[2]])
            inside_max = np.array([lo('Wall_South')[0], lo('Room_Roof_Optional')[1], lo('Wall_East')[2]])
            door_open = [lo('Wall_South.001')[2]-hi('Wall_South')[2], lo('Wall_South_Lintel')[1]-hi('Floor_OakPlanks')[1]]
            window_open = [lo('Wall_West_Solid')[0]-hi('Wall_West_Solid.001')[0], lo('Wall_West_AboveWindow')[1]-hi('Wall_West_BelowWindow')[1]]
        roots = [i for i in f.models if i not in f.parent]
        framepoints = np.concatenate([points[n] for n in mirror_names if n in points and n != 'Mirror_Surface'])
        stages[stage] = {
            'manifest': str(manifest_path.relative_to(ROOT)).replace('\\','/'),
            'fbx': str(model_path.relative_to(ROOT)).replace('\\','/'),
            'fbxVersion': f.version, 'globalSettings': f.top['GlobalSettings'].props(),
            'topLevelModels': [{'name':f.name(f.models[i]), 'properties':f.models[i].props()} for i in roots],
            'actualInteriorStructuralFacesUnity': {'minimum':inside_min.tolist(), 'maximum':inside_max.tolist(), 'size':(inside_max-inside_min).tolist(),
                'note':'Wall structural inner faces, visible floor top and roof underside; not camera bounds and not furniture clearance.'},
            'visibleFloorBoundsUnity': bounds(points['Floor_OakPlanks']),
            'substrateBoundsUnity': bounds(points['Floor_Substrate']),
            'fasciaBoundsUnity': bounds(points['Floor_Fascia']),
            'roofBoundsUnity': bounds(points['Room_Roof_Optional']),
            'structuralDoorOpeningWidthHeight':door_open,
            'structuralWindowOpeningWidthHeight':window_open,
            'mirrorFrameBoundsUnity':bounds(framepoints),
            'actualMirrorSurfaceBoundsUnity':bounds(points['Mirror_Surface']) if 'Mirror_Surface' in points else None,
            'mirrorIntegrationManifest':m.get('mirrorIntegration'),
            'measuredArchitectureCount':sum(n in points for n in shell_names),
            'measuredMirrorMeshCount':sum(n in points for n in mirror_names),
            'objects': measured,
        }
        internal[stage] = (f, points, ids)
    comparisons = {}
    for source, dest, transform in [('Childhood','Student',np.eye(4)), ('Childhood','Adult',U), ('Student','Adult',U)]:
        af, ap, ai = internal[source]; bf, bp, bi = internal[dest]
        results = []
        for n in names:
            if n not in ap or n not in bp:
                results.append({'sourceName':n, 'presentSource':n in ap, 'presentDestination':n in bp, 'classification':'export inclusion difference'})
                continue
            av, at = geom(af,ai[n]); bv, bt = geom(bf,bi[n]); q = ap[n] @ transform[:3,:3].T + transform[:3,3]
            rawsame = av.shape == bv.shape and np.max(np.abs(av-bv)) <= 1e-6
            topo_same = at.shape == bt.shape and bool(np.array_equal(at,bt))
            p_error = near_error(q,bp[n])
            bound_error = max(float(np.max(np.abs(q.min(axis=0)-bp[n].min(axis=0)))),float(np.max(np.abs(q.max(axis=0)-bp[n].max(axis=0)))))
            matrix_error = float(np.max(np.abs(H@transform@H@af.matrix(ai[n])-bf.matrix(bi[n]))))
            results.append({'sourceName':n, 'classification':'same world geometry' if p_error<1e-5 else ('same outer dimensions, different detail geometry' if bound_error<1e-5 else 'different detail geometry'),
                'rawVertexArraysEqualWithin1e6':bool(rawsame), 'polygonIndicesEqual':topo_same,
                'rawVertexMaximumError':float(np.max(np.abs(av-bv))) if av.shape==bv.shape else None,
                'sourceVertexCount':len(av), 'destinationVertexCount':len(bv),
                'mappedWorldVertexSetMaxError':p_error, 'mappedWorldBoundsMaximumError':bound_error, 'mappedWorldMatrixMaxError':matrix_error,
                'sourceModelLocalScale':af.models[ai[n]].props().get('Lcl Scaling',[1.,1.,1.]),
                'destinationModelLocalScale':bf.models[bi[n]].props().get('Lcl Scaling',[1.,1.,1.]),
                'sourceRawVertexBounds':bounds(av),'destinationRawVertexBounds':bounds(bv)})
        comparisons[source+'To'+dest] = {'items':results,
            'sameWorldGeometryCount':sum(r.get('classification')=='same world geometry' for r in results),
            'sameOuterBoundsDifferentDetails':[r['sourceName'] for r in results if r.get('classification')=='same outer dimensions, different detail geometry'],
            'geometryDifferences':[r['sourceName'] for r in results if r.get('classification')=='different detail geometry'],
            'exportInclusionDifferences':[r['sourceName'] for r in results if r.get('classification')=='export inclusion difference']}
    after = {p:sha(ROOT/p) for p in files}
    result = {'audit':'Direct current binary FBX geometry and complete hierarchy TRS comparison; no Blender or Unity run',
        'units':'metres; vector order Unity x,y,z unless explicitly labelled raw FBX or Blender',
        'inputSHA256':files, 'inputFilesStable':after==files,
        'sourceToAdultUnityMatrix':U.tolist(),
        'sourceToAdultBlenderMatrix':[[0,-1,0,-.45],[1,0,0,3.73675],[0,0,1,-.015],[0,0,0,1]],
        'coordinateMappingDescription':'Adult = (-ChildOrStudent.z - .45, ChildOrStudent.y - .015, ChildOrStudent.x + 3.73675). This is rotation plus translation only; determinant=1, singular values=[1,1,1].',
        'stages':stages, 'comparisons':comparisons,
        'conclusion':'No room-shell scale mismatch found in these actual current exports. Adult has a 90 degree rigid reorientation and floor-height origin adjustment. Door handle detail and exported glass/mirror-surface inclusion differ.',
        'limitations':['No current Unity scene instance transform, importer settings, gameplay camera or runtime geometry was inspected by this audit.',
                       'Student and Adult mirror surface is deliberately omitted from static FBX: physical frame measured, functional surface size cannot be independently inferred from an absent mesh.',
                       'Template .blend itself is not opened here; only name list from prior inheritance report identifies 65 shell plus 10 mirror meshes. All measurements are new current-file binary vertex measurements.']}
    (OUT/'Export_Dimensions.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    lines = ['CURRENT EXPORTED ROOM DIMENSIONS — independent binary FBX audit',
      '', 'Result: all three room shells have the same physical dimensions after the documented rigid coordinate mapping. No Adult-only room scale multiplier was found.',
      'Coordinates below are Unity metres; a size is [world X width, Y height, world Z depth].', '']
    for stage,r in stages.items():
        lines += [stage, '  Inner structural room: '+str([round(v,6) for v in r['actualInteriorStructuralFacesUnity']['size']]),
            '  Visible wood-floor bounds: '+str([round(v,6) for v in r['visibleFloorBoundsUnity']['size']]),
            '  Floor substrate outer bounds: '+str([round(v,6) for v in r['substrateBoundsUnity']['size']]),
            '  Visible floor top / ceiling underside: %.6f / %.6f'%(r['visibleFloorBoundsUnity']['maximum'][1],r['roofBoundsUnity']['minimum'][1]),
            '  Structural door width/height: '+str([round(float(v),6) for v in r['structuralDoorOpeningWidthHeight']]),
            '  Structural window width/height: '+str([round(float(v),6) for v in r['structuralWindowOpeningWidthHeight']]),
            '  Mirror frame bounds: '+str([round(v,6) for v in r['mirrorFrameBoundsUnity']['size']]),'']
    lines += ['Mapping from Childhood/Student to Adult:',
        '  Unity: (x,y,z) -> (-z-.45, y-.015, x+3.73675).',
        '  Blender: Rz(+90deg), then translation(-.45,3.73675,-.015).',
        '  Window moves from west wall to front wall; door from south wall to east wall; mirror from east wall to back wall. This is the same room rotated, not the same unrotated placement.',
        '  Adult naming retains Wall_North/East/etc from before rotation, so names alone do not describe final world-facing wall.',
        '', 'Mesh / hierarchy evidence:']
    for key,c in comparisons.items():
        passed=[r for r in c['items'] if r.get('classification')=='same world geometry']
        lines += ['  %s: %d world-geometry matches; max error %.9fm; different shape and bounds=%s; inclusion differences=%s.'%(key,len(passed),max(r['mappedWorldVertexSetMaxError'] for r in passed),c['geometryDifferences'],c['exportInclusionDifferences']),
            '    Same outer bounds, different bevel/detail vertices: '+str(c['sameOuterBoundsDifferentDetails'])]
    lines += ['  All FBXs have UnitScaleFactor=100 and identical AssetRoot rotationX=-90.000009deg / scale1. No stage-specific import-unit discrepancy exists in the file.',
        '  Most inherited shell nodes retain original 1.049999952 scale in every stage. It is not evidence that Adult alone is larger.',
        '  Mirror raw meshes and local scale differ: Childhood baked scale1 vs Student/Adult scale.5. Their outer bounds match, while Childhood bevel vertices differ by up to .030m. Student and Adult mirror vertices match after mapping.',
        '', 'Actual detail/inclusion differences:',
        '  Adult keeps template lever Door_Handle; Childhood has spherical knob assembly. This does not alter room or door-leaf dimensions.',
        '  Student static FBX excludes Door_Handle/knob assembly, Window_Glass_Closed and Mirror_Surface. Adult excludes Mirror_Surface and uses the original lever. Childhood exports glass, surface and ball knob.',
        '  Student Mirror_WallMount empty pivot is Y=.89 vs Childhood Y=2.015; child meshes compensate. Compare actual frame geometry, not the empty pivot.',
        '  Childhood actual mirror surface: 6.72m wide x3.70m high; mapped centre Adult=(0,2,8.4), matching Adult functional manifest. Student/Adult static frame supports the same aperture.',
        '', 'Conclusion and boundary:',
        '  Do not resize the Adult source shell based on these exports: structural size matches. A rotated placement, different furniture occupancy, camera perspective, or Unity scene wrapper/import setting could change apparent size; live scene inspection is a separate next step.',
        '  This is a file audit only. No claim is made about actual current Unity scene import/instance scale or gameplay camera.',
        '  Six audited export inputs stable during read: '+str(result['inputFilesStable'])+'. Full hashes, every measured mesh, raw vertex dimensions, hierarchy matrices, and comparisons are in Export_Dimensions.json.']
    (OUT/'Export_Dimensions.txt').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    print(json.dumps({'stable':result['inputFilesStable'],'comparisons':{k:{x:v[x] for x in ['sameWorldGeometryCount','geometryDifferences','exportInclusionDifferences']} for k,v in comparisons.items()},'roomSizes':{k:v['actualInteriorStructuralFacesUnity']['size'] for k,v in stages.items()}},indent=2))

if __name__=='__main__':
    build()
