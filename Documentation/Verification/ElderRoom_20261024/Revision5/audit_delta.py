"""Revision5 rigid-layout delta against frozen v4. No live calls or asset writes."""
from pathlib import Path
import hashlib
import importlib.util
import itertools
import json
import math
import numpy as np


def translation(x, y, z):
    m = np.eye(4)
    m[:3, 3] = [x, y, z]
    return m


def expected_deltas():
    plus = np.array([[0, -1, 0, 0], [1, 0, 0, 0],
                     [0, 0, 1, 0], [0, 0, 0, 1]], dtype=float)
    computer = translation(-6.065, 7.415, 0) @ plus.T @ translation(-2.1, .55, 0)
    white = translation(2.15, -.40, 0) @ plus @ translation(5.779469013, -6.632641792, 0)
    return computer, white


def audit(project, export, layout, materials, static, fbxs, api):
    read = lambda p: json.loads(Path(p).read_text(encoding='utf-8-sig'))
    sha = lambda p: hashlib.sha256(Path(p).read_bytes()).hexdigest()
    backup = project / 'ArtSource/SharedRoom/Elder/Revision_BeforeAdultCornerAlignment'
    old_export = backup / 'UnityExport'
    old = read(old_export / 'Room_Layout.json')
    old_by = {o['sourceName']: o for o in old['objects']}
    new_by = {o['sourceName']: o for o in layout['objects']}
    checks, issues = [], []

    def check(ok, label):
        checks.append({'check': label, 'passed': bool(ok)})
        if not ok:
            issues.append(label)

    def close(a, b, tolerance=1e-5):
        a, b = np.asarray(a, dtype=float), np.asarray(b, dtype=float)
        return a.shape == b.shape and a.size > 0 and np.isfinite(a).all() and np.max(np.abs(a-b)) < tolerance

    def point_dict(point, matrix):
        v = np.array([point[a] for a in 'xyz'] + [1.])
        return dict(zip('xyz', (matrix @ v)[:3]))

    def close_point(a, b):
        return close([a[k] for k in 'xyz'], [b[k] for k in 'xyz'])

    swap = np.array([[1, 0, 0, 0], [0, 0, 1, 0],
                     [0, 1, 0, 0], [0, 0, 0, 1]], dtype=float)
    handedness = np.diag([1, 1, -1, 1])
    comp, white = expected_deltas()
    comp_u, white_u = swap @ comp @ swap, swap @ white @ swap
    check(old['revision'] == 4 and layout['revision'] == 5, 'Exact revision4-to-revision5 comparison')
    freeze = read(backup / 'Verification/Delivery_Freeze.json')
    for name, wanted in freeze['files'].items():
        relative = name.replace('\\', '/').split('/UnityExport/', 1)[1]
        check(sha(old_export / relative) == wanted.lower(), 'Frozen revision4 checksum: ' + relative)
    check(len(fbxs) == 3 and len(list(p for p in export.rglob('*') if p.is_file())) == 8,
          'Exactly3 FBX and8 export files')
    for name in ('Furniture_Animations.json', 'BookAnnotations_Mesh.json',
                 'InheritedBat_WalkingSupport_Mesh.json'):
        check(sha(export / name) == sha(old_export / name), 'Byte-identical protected function data: ' + name)
    check(set(new_by) == set(old_by) and len(new_by) == len(layout['objects']),
          'No static objects added, removed or duplicated')

    # Only the explicitly dependent top-level fields may change. Their geometry
    # and functionality are independently checked below rather than ignored.
    allowed_top = {'objects', 'revision', 'revisionChanges', 'templateInheritance',
                   'supportSurfaces', 'relocations', 'computerCorner'}
    check(set(layout) == set(old), 'Top-level manifest field set unchanged')
    for key in sorted((set(layout) & set(old)) - allowed_top):
        check(layout[key] == old[key], 'Protected manifest field unchanged: ' + key)
    check(read(export / 'Materials.json') == read(old_export / 'Materials.json'),
          'Complete materials manifest unchanged')

    revision = read(Path(__file__).resolve().parent / 'Revision_Changes.json')
    check(layout['revisionChanges'] == revision, 'Manifest embeds exact revision5 change report')
    check(revision['revision'] == 5 and Path(revision['previousVersionFolder']).resolve() == backup.resolve(),
          'Change report identifies frozen revision4 backup')
    check(revision['previousRevisionChanges'] == old['revisionChanges'], 'Prior change history retained exactly')
    check(close(revision['computerCornerDeltaWorldBlender'], comp), 'Reported computer delta matches independent constants')
    check(close(revision['whiteDeskDeltaWorldBlender'], white), 'Reported white-desk delta matches independent constants')
    for key, value in [('computerRearLegFeetShiftWorldBlender',[.035,0,0]),
                       ('computerTowerShiftWorldBlender',[.015,0,0]),
                       ('whiteDeskLampAdditionalShiftWorldBlender',[.08,0,0])]:
        check(close(revision[key], value), 'Only exact approved local clearance shift: ' + key)
    for key in ('functionalRootRotationScaleUnchanged','projectionParametersUnchanged',
                'bookAndBatUnchanged','allExistingGeometryMaterialHashesUnchanged','mirrorRoomAlignmentUnchanged'):
        check(revision[key] is True, 'Recorded preservation requirement: ' + key)
    check(revision['newGameplay'] is False, 'No new gameplay declared')
    cc, old_cc = layout['computerCorner'], old['computerCorner']
    for key in ('root','deskDimensionsMetres','screen','newInteraction','source'):
        check(cc[key] == old_cc[key], 'Computer specification unchanged: ' + key)
    check(set(cc) == set(old_cc) | {'viewingPointUnity','adultCornerAlignment'},
          'Only known computer alignment metadata fields added')
    check(close_point(cc['deskPositionUnity'], point_dict(old_cc['deskPositionUnity'], comp_u)),
          'Computer center metadata follows exact rigid delta')
    check(close_point(cc['chairPositionUnity'], point_dict(old_cc['chairPositionUnity'], comp_u)),
          'Computer chair center metadata follows exact rigid delta')
    check(cc['wall'] == 'Same left/rear corner as Adult_WorkDesk_Top' and
          close_point(cc['viewingPointUnity'], {'x':-4,'y':.05,'z':6.5}),
          'Computer wall and viewing-point metadata matches approved corner')
    align = cc['adultCornerAlignment']
    adult_manifest = project / 'ArtSource/SharedRoom/Adult/UnityExport/Room_Layout.json'
    check(Path(align['sourceManifest']).resolve() == adult_manifest.resolve() and
          align['sourceSHA256'].lower() == sha(adult_manifest), 'Adult alignment reference identifies actual frozen manifest')
    check(align['sourceObject'] == 'Adult_WorkDesk_Top' and align['frontUnity'] == '+X' and
          align['deskSizePreserved'] is True and
          close_point(align['backOuterCornerUnity'], {'x':-6.465,'y':0,'z':8.54}),
          'Adult rear corner, inward direction and unchanged size declared exactly')
    check(close_point(align['rearLegAndFeetOffsetWorldUnity'], {'x':.035,'y':0,'z':0}) and
          close_point(align['towerOffsetWorldUnity'], {'x':.015,'y':0,'z':0}),
          'Computer clearance metadata matches exact local shifts')

    def belongs(name, root):
        p, r = old_by[name]['exportPath'], old_by[root]['exportPath']
        return p == r or p.startswith(r + '/')

    def delta_for(name):
        if belongs(name, 'Elder_ComputerCorner_Root'):
            if name in {'Elder_ComputerDesk_Leg_0_0', 'Elder_ComputerDesk_Leg_0_1',
                        'Elder_ComputerDesk_Foot_0_0', 'Elder_ComputerDesk_Foot_0_1'}:
                return translation(.035, 0, 0) @ comp, 'computerRearLegClearance'
            if belongs(name, 'Elder_ComputerDesk_Tower'):
                return translation(.015, 0, 0) @ comp, 'computerTowerClearance'
            return comp, 'computer'
        if belongs(name, 'Elder_DeskLamp'):
            return translation(.08, 0, 0) @ white, 'whiteDeskLampClearance'
        if any(belongs(name, root) for root in ('Desk_Main', 'Chair_Desk', 'Elder_DeskLamp')):
            return white, 'whiteDeskChairLamp'
        return np.eye(4), 'unchanged'

    # Reuse only the pure mesh-digest function, never the previous revision run.
    path = Path(__file__).resolve().parent.parent / 'Revision4/audit_delta.py'
    spec = importlib.util.spec_from_file_location('v4_geometry_digest', path)
    previous_api = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(previous_api)
    old_static = api.Fbx(old_export / old['staticModel'])
    rows, uv_errors, shear_rows = [], [], []
    sheared_lamp_names = {'Elder_Adult_ReadingLamp_Diffuser','Elder_Adult_ReadingLamp_LowerArm',
                         'Elder_Adult_ReadingLamp_Shade','Elder_Adult_ReadingLamp_UpperArm'}

    def source_quaternion(matrix):
        # Same column normalization / normalized-quaternion conversion as the
        # exporter matrix.decompose(), followed by Blender-to-Unity axis swap.
        # This handles existing inherited shear without pretending Q*S equals M.
        m = np.array(matrix, dtype=float)[:3,:3]
        scale = np.linalg.norm(m, axis=0)
        n = m / scale
        t = float(np.trace(n))
        if t > 0:
            s = math.sqrt(t+1)*2
            q = np.array([(n[2,1]-n[1,2])/s,(n[0,2]-n[2,0])/s,
                          (n[1,0]-n[0,1])/s,.25*s])
        else:
            i = int(np.argmax(np.diag(n))); j = (i+1)%3; k = (i+2)%3
            s = math.sqrt(1+n[i,i]-n[j,j]-n[k,k])*2
            q = np.zeros(4); q[i] = .25*s
            q[j] = (n[j,i]+n[i,j])/s; q[k] = (n[k,i]+n[i,k])/s
            q[3] = (n[k,j]-n[j,k])/s
        q /= np.linalg.norm(q)
        return np.array([-q[0],-q[2],-q[1],q[3]]), scale[[0,2,1]], n.T @ n
    manifest_pose_keys = {'boundsUnity', 'worldMatrixBlender', 'positionUnity',
                          'rotationUnity', 'scaleUnity', 'yawDegreesUnity'}
    for name in sorted(set(old_by) & set(new_by)):
        before, after = old_by[name], new_by[name]
        delta, policy = delta_for(name)
        delta_u = swap @ delta @ swap
        check(set(before) == set(after), 'Static record field set preserved: ' + name)
        if policy == 'unchanged':
            check(before == after, 'Unchanged full static record: ' + name)
        else:
            check({k:v for k,v in before.items() if k not in manifest_pose_keys} ==
                  {k:v for k,v in after.items() if k not in manifest_pose_keys},
                  'Moved object preserves hierarchy, collider and metadata: ' + name)
            check(close(after['worldMatrixBlender'], delta @ np.array(before['worldMatrixBlender'])),
                  'Exact authorized Blender matrix: ' + name)
            if name in sheared_lamp_names:
                old_q, old_s, old_gram = source_quaternion(before['worldMatrixBlender'])
                new_q, new_s, new_gram = source_quaternion(after['worldMatrixBlender'])
                actual_q = np.array([after['rotationUnity'][k] for k in 'xyzw'])
                q_error = min(float(np.max(np.abs(new_q-actual_q))),float(np.max(np.abs(new_q+actual_q))))
                check(np.max(np.abs(old_gram-np.eye(3))) > .01 and close(old_gram,new_gram),
                      'Existing lamp shear preserved by exact rigid transform: ' + name)
                # Frozen v4's old decomposed quaternion is protected by its
                # complete-file checksum; recompute current metadata from the
                # verified new full matrix, not from v4's lossy TRS surrogate.
                check(q_error < 1e-5 and
                      close(new_s,[after['scaleUnity'][k] for k in 'xyz']) and
                      close_point(after['positionUnity'],point_dict(before['positionUnity'],delta_u)),
                      'Exact exporter-decomposed Unity TRS metadata for existing sheared lamp: ' + name)
                shear_rows.append({'name':name,'existingShearMetric':float(np.max(np.abs(old_gram-np.eye(3)))),
                                   'newQuaternionMaximumError':q_error,'completeMatrixAndFbxStillStrict':True})
            else:
                check(close(api.unity_pose_matrix(after), delta_u @ api.unity_pose_matrix(before)),
                      'Exact authorized Unity TRS: ' + name)
            check(close([before['scaleUnity'][k] for k in 'xyz'],
                        [after['scaleUnity'][k] for k in 'xyz']),
                  'Rigid relocation preserves scale: ' + name)
        oi, ni = old_static.paths[before['exportPath']], static.paths[after['exportPath']]
        expected = handedness @ delta_u @ handedness @ old_static.matrix(oi)
        matrix_error = float(np.max(np.abs(static.matrix(ni) - expected)))
        check(matrix_error < 1e-5, 'Actual FBX world matrix follows authorized delta: ' + name)
        check(old_static.materials[oi] == static.materials[ni], 'Actual material assignments preserved: ' + name)
        old_geo, new_geo = old_static.geometry[oi], static.geometry[ni]
        check(len(old_geo) == len(new_geo), 'Geometry count preserved: ' + name)
        for a, b in zip(old_geo, new_geo):
            check(previous_api.geometry_digest(a) == previous_api.geometry_digest(b),
                  'Actual local vertices/topology/normals/layer metadata preserved: ' + name)
            au = [n for n in a.children if n.name == 'LayerElementUV']
            bu = [n for n in b.children if n.name == 'LayerElementUV']
            check(len(au) == len(bu), 'UV layer count preserved: ' + name)
            for left, right in zip(au, bu):
                resolved = []
                for layer in (left, right):
                    values = np.asarray(layer.child('UV').values[0]).reshape(-1, 2)
                    indices = layer.child('UVIndex')
                    resolved.append(values[np.asarray(indices.values[0], dtype=int)] if indices else values)
                ok = close(resolved[0], resolved[1], 1e-7)
                check(ok, 'Expanded per-corner UVs preserved: ' + name)
                uv_errors.append(float(np.max(np.abs(resolved[0]-resolved[1]))) if ok else None)
        rows.append({'name': name, 'policy': policy, 'actualFbxMatrixMaximumError': matrix_error})

    reported_changes = {r['name']: r for r in revision['changedObjects']}
    preview_moves = {'Elder_Preview_ProjectionBlock_Long', 'Elder_Preview_ProjectionBlock_Longer'}
    expected_changes = {r['name'] for r in rows if r['policy'] != 'unchanged'} | preview_moves
    check(set(reported_changes) == expected_changes and len(revision['changedObjects']) == len(expected_changes),
          'Exactly294 static plus2 preview transforms declared changed')
    for name, row in reported_changes.items():
        if name in preview_moves:
            before_m, after_m = np.array(row['beforeWorldMatrixBlender']), np.array(row['afterWorldMatrixBlender'])
            check(close(before_m[:3,:3], after_m[:3,:3]) and
                  close(after_m[:,3], white @ before_m[:,3]),
                  'Projection preview position moves but rotation/scale preserved: ' + name)
        elif name in old_by and name in new_by:
            check(close(row['beforeWorldMatrixBlender'], old_by[name]['worldMatrixBlender']) and
                  close(row['afterWorldMatrixBlender'], new_by[name]['worldMatrixBlender']),
                  'Source change report before/after agrees with both manifests: ' + name)

    # Four roots remain unique. Only the two Move roots and their standing/aim
    # points follow the desk's planar rigid transform. All Body/projection fields
    # and the two clue/cane entries stay byte-semantic identical.
    old_items = {i['rootPath']: i for i in old['relocations']}
    new_items = {i['rootPath']: i for i in layout['relocations']}
    check(set(old_items) == set(new_items) and len(new_items) == 4, 'Exactly the original four functional roots')
    move_paths = {'_Room3D/ElderSupplies/ProjectionBlock_Long', '_Room3D/ElderSupplies/ProjectionBlock_Longer'}
    mutable_points = {'positionUnity', 'standingRootUnity', 'standingEyeUnity', 'aimUnity'}
    for name in sorted(set(old_items) & set(new_items)):
        before, after = old_items[name], new_items[name]
        if name not in move_paths:
            check(before == after, 'Clue/cane full relocation and home policy unchanged: ' + name)
            continue
        check(set(before) == set(after), 'Move root record fields preserved: ' + name)
        check({k:v for k,v in before.items() if k not in mutable_points} ==
              {k:v for k,v in after.items() if k not in mutable_points},
              'Move Body/collider/material/projection/home policy preserved: ' + name)
        for key in mutable_points:
            check(close_point(after[key], point_dict(before[key], white_u)),
                  'Move follows exact desk position delta: ' + name + '/' + key)
        check(after['updateHomePosition'] is True and after['homePositionPolicy'] == 'same as position',
              'Both Move home positions must follow relocated roots: ' + name)
    old_support = {s['id']: s for s in old['supportSurfaces']}
    new_support = {s['id']: s for s in layout['supportSurfaces']}
    check(set(old_support) == set(new_support), 'Support surface identities preserved')
    for name in old_support:
        before, after = old_support[name], new_support[name]
        if name != 'template_desk':
            check(before == after, 'Other support surface unchanged: ' + name)
            continue
        check({k:v for k,v in before.items() if k not in ('xMin','xMax','zMin','zMax')} ==
              {k:v for k,v in after.items() if k not in ('xMin','xMax','zMin','zMax')},
              'White-desk support identity and height preserved')
        b = new_by['WritingDesk_Top']['boundsUnity']
        check(close([after[k] for k in ('xMin','xMax','zMin','zMax')],
                    [b['minimumUnity']['x'],b['maximumUnity']['x'],b['minimumUnity']['z'],b['maximumUnity']['z']]),
              'Desk support declaration matches relocated actual tabletop bounds')

    # Minimal corner geometry acceptance. The new desk uses the Adult rear
    # outer corner, rather than copying its unrelated root pivot.
    top = static.bounds([static.paths[new_by['Elder_ComputerDesk_Top']['exportPath']]])
    low, high = top['minimumUnity'], top['maximumUnity']
    check(close([low['x'], high['z']], [-6.465, 8.54]), 'Computer desk matches Adult corner anchor')
    check(close([high['x']-low['x'], high['z']-low['z'], high['y']], [.8,2.25,.78]),
          'Computer desk retains .8x2.25 footprint and .78 top')
    screen = new_by['Elder_ComputerDesk_Monitor_Display']['boundsUnity']['centerUnity']
    body = new_by['Elder_ComputerDesk_Monitor_Body']['boundsUnity']['centerUnity']
    check(screen['x'] > body['x'], 'Monitor front faces +X into room')
    body_size = [.8,.12,.45]
    for name in move_paths:
        p = new_items[name]['positionUnity'];support = new_support['template_desk']
        check(abs(p['y']-body_size[1]/2-support['topY']) < 1e-5 and
              p['x']-body_size[0]/2 >= support['xMin']-1e-5 and
              p['x']+body_size[0]/2 <= support['xMax']+1e-5 and
              p['z']-body_size[2]/2 >= support['zMin']-1e-5 and
              p['z']+body_size[2]/2 <= support['zMax']+1e-5,
              'Original unrotated Cube Body supported on relocated white desk: ' + name)
    return {'status':'PASS' if not issues else 'FAIL', 'revision':5, 'issueCount':len(issues),
            'issues':issues, 'checks':checks, 'baselineFolder':str(backup),
            'removedObjects':sorted(set(old_by)-set(new_by)), 'addedObjects':sorted(set(new_by)-set(old_by)),
            'authorizedComputerDeltaBlender':comp.tolist(), 'authorizedWhiteDeltaBlender':white.tolist(),
            'staticObjectDeltaChecks':rows, 'oldFbxUVLayersChecked':len(uv_errors),
            'inheritedShearedLampMetadata':shear_rows,
            'oldFbxUVMaximumError':max((v or 0 for v in uv_errors),default=0),
            'actualComputerTopBoundsUnity':top, 'unityVerified':False}
