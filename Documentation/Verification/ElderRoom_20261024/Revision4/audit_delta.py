"""Revision4 additions-only audit against frozen v3; never modifies source/export."""
from pathlib import Path
import array
import hashlib
import json
import numpy as np


def geometry_digest(node):
    """Hash local mesh data excluding IDs and deduplicated UV storage arrays.

    UV coordinates are compared separately after resolving their index tables.
    Blender can reorder those tables when re-exporting unchanged source meshes.
    """
    digest = hashlib.sha256()
    def visit(item):
        if item.name in ('UV', 'UVIndex'):
            return
        digest.update(item.name.encode('utf8'))
        for value in item.values:
            if isinstance(value, array.array):
                digest.update(value.typecode.encode('ascii'))
                digest.update(value.tobytes())
            elif isinstance(value, bytes):
                digest.update(value)
            else:
                digest.update(repr(value).encode('utf8'))
            digest.update(b'\x00')
        for child in item.children:
            visit(child)
    for child in node.children:
        visit(child)
    return digest.hexdigest()


def audit(project, export, layout, materials, static, fbxs, api):
    read = lambda p: json.loads(Path(p).read_text(encoding='utf-8-sig'))
    sha = lambda p: hashlib.sha256(Path(p).read_bytes()).hexdigest()
    backup = project/'ArtSource/SharedRoom/Elder/Revision_BeforeComputerDesk'
    old_export = backup/'UnityExport'
    old = read(old_export/'Room_Layout.json')
    old_by = {o['sourceName']: o for o in old['objects']}
    new_by = {o['sourceName']: o for o in layout['objects']}
    checks, issues = [], []

    def check(ok, label):
        checks.append({'check': label, 'passed': bool(ok)})
        if not ok:
            issues.append(label)

    def close(a, b):
        a, b = np.asarray(a, dtype=float), np.asarray(b, dtype=float)
        return a.shape == b.shape and np.isfinite(a).all() and np.max(np.abs(a-b)) < 1e-5

    check(old['revision'] == 3, 'Frozen baseline is revision3')
    check(layout['revision'] == 4, 'Current export is revision4')
    freeze = read(backup/'Verification/Delivery_Freeze.json')
    for name,wanted in freeze['files'].items():
        relative = name.replace('\\','/').split('/UnityExport/',1)[1]
        check(sha(old_export/relative) == wanted.lower(), 'Frozen revision3 checksum: '+relative)
    check(len(fbxs) == 3, 'Three model FBX files')
    check(len([p for p in export.rglob('*') if p.is_file()]) == 8, 'Eight delivered export files')
    for name in ['Furniture_Animations.json','BookAnnotations_Mesh.json','InheritedBat_WalkingSupport_Mesh.json']:
        check(sha(export/name) == sha(old_export/name), 'Byte-identical protected functional data: '+name)

    protected_keys = ['schemaVersion','targetScene','unit','staticModel','coordinateNote',
                      'roomInteriorBoundsUnity','roofDefaultVisible','optionalRoofSourceName',
                      'existingFloorPolicy','mirrorIntegration','functionalVisuals','supportSurfaces',
                      'protectedPolicy','projectionPolicy','relocations','playerStartProposal',
                      'clearances','newInteractions','retireRendererAndColliderPaths',
                      'retireRendererOnlyPaths','retirementPolicy','staticMobilityFurniture']
    for key in protected_keys:
        check(layout[key] == old[key], 'Protected manifest field unchanged: '+key)
    check(len(layout['relocations']) == 4, 'Four functional roots retained')
    check(len(new_by) == len(layout['objects']), 'Unique source object names')
    removed = sorted(set(old_by)-set(new_by))
    added = sorted(set(new_by)-set(old_by))
    check(not removed, 'No revision3 objects removed')
    check(bool(added), 'Computer corner adds objects')
    root_name = 'Elder_ComputerCorner_Root'
    check(root_name in added, 'New computer-corner root present')
    root_path = new_by.get(root_name,{}).get('exportPath')
    for name in added:
        path = new_by[name]['exportPath']
        check(root_path is not None and (path == root_path or path.startswith(root_path+'/')),
              'New object belongs only to computer corner: '+name)
        check(name.startswith('Elder_'), 'New source name is Elder scoped: '+name)

    # Compare model records and binary mesh-data digests; no expensive world-vertex resampling.
    old_static = api.Fbx(old_export/old['staticModel'])
    unchanged_meshes = 0
    uv_rows = []
    for name in sorted(set(old_by)&set(new_by)):
        before,after = old_by[name],new_by[name]
        check(before == after, 'Unchanged revision3 static manifest record: '+name)
        oi = old_static.paths[before['exportPath']]
        ni = static.paths[after['exportPath']]
        check(close(old_static.matrix(oi),static.matrix(ni)), 'Unchanged actual FBX world transform: '+name)
        check(old_static.materials[oi] == static.materials[ni], 'Unchanged actual FBX material assignment: '+name)
        old_geo,new_geo = old_static.geometry[oi],static.geometry[ni]
        check(len(old_geo) == len(new_geo), 'Unchanged geometry count: '+name)
        for a,b in zip(old_geo,new_geo):
            check(geometry_digest(a) == geometry_digest(b), 'Unchanged actual FBX vertices/topology/normals/layer metadata: '+name)
            old_uv = [child for child in a.children if child.name == 'LayerElementUV']
            new_uv = [child for child in b.children if child.name == 'LayerElementUV']
            check(len(old_uv) == len(new_uv), 'Unchanged actual FBX UV layer count: '+name)
            for layer_index,(before_uv,after_uv) in enumerate(zip(old_uv,new_uv)):
                coordinates = []
                valid = True
                for layer in (before_uv,after_uv):
                    values = np.asarray(layer.child('UV').values[0]).reshape(-1,2)
                    index_node = layer.child('UVIndex')
                    if index_node:
                        indices = np.asarray(index_node.values[0],dtype=int)
                        valid = valid and bool(np.all(indices >= 0) and np.all(indices < len(values)))
                        coordinates.append(values[indices] if valid else np.empty((0,2)))
                    else:
                        coordinates.append(values)
                before_values,after_values = coordinates
                valid = valid and before_values.shape == after_values.shape and len(before_values) > 0
                error = float(np.max(np.abs(before_values-after_values))) if valid else None
                check(valid and np.isfinite(error) and error <= 1e-7,
                      'Equivalent actual FBX expanded per-corner UV coordinates: '+name+' layer'+str(layer_index))
                uv_rows.append({'sourceName':name,'layer':layer_index,'maximumCoordinateError':error})
            unchanged_meshes += 1

    old_mats = {m['name']:m for m in read(old_export/'Materials.json')['materials']}
    new_mats = {m['name']:m for m in materials}
    check(set(old_mats) <= set(new_mats), 'No existing material records removed')
    for name in sorted(set(old_mats)&set(new_mats)):
        check(old_mats[name] == new_mats[name], 'Existing material record unchanged: '+name)

    new_meshes = [new_by[n] for n in added if new_by[n]['type'] == 'MESH']
    check(bool(new_meshes), 'Computer corner has visible mesh geometry')
    computer_bounds = None
    wall_gap = None
    standing_gaps = []
    if new_meshes:
        ids = [static.paths[o['exportPath']] for o in new_meshes]
        computer_bounds = static.bounds(ids)
        lo = np.array([computer_bounds['minimumUnity'][k] for k in 'xyz'])
        hi = np.array([computer_bounds['maximumUnity'][k] for k in 'xyz'])
        wall_gap = float(lo[2]-layout['roomInteriorBoundsUnity']['zMin'])
        check(lo[1] >= -.001 and lo[1] <= .03, 'Computer corner grounded without floor penetration')
        check(wall_gap > .02, 'Computer corner clears front wall')
        check(lo[0] >= .8 and hi[0] <= 3.5 and hi[2] <= 1.2,
              'Computer corner stays inside approved front-right furniture envelope')
        for zone in layout['clearances']:
            overlap = lo[0] < zone['xMax'] and hi[0] > zone['xMin'] and lo[2] < zone['zMax'] and hi[2] > zone['zMin']
            check(not overlap, 'Computer corner outside reserved zone '+zone['id'])
        for item in layout['relocations']:
            p = item['standingRootUnity']
            dx = max(lo[0]-p['x'],0,p['x']-hi[0])
            dz = max(lo[2]-p['z'],0,p['z']-hi[2])
            gap = float(np.hypot(dx,dz)-.3)
            check(gap > .05, 'Computer corner clears standing capsule '+item['rootPath'])
            standing_gaps.append({'rootPath':item['rootPath'],'conservativeAggregateCapsuleGap':gap})

    return {'status':'PASS' if not issues else 'FAIL','revision':4,'issueCount':len(issues),'issues':issues,
            'checks':checks,'baselineFolder':str(backup),'removedObjects':removed,'addedObjects':added,
            'unchangedOldStaticObjects':len(set(old_by)&set(new_by)),
            'unchangedOldFbxGeometryDigestsChecked':unchanged_meshes,
            'oldFbxUVComparison':'Expand UVIndex to per-corner coordinates; allow at most1e-7 float error. UV mapping metadata remains exact.',
            'oldFbxUVMaximumError':max((r['maximumCoordinateError'] or 0 for r in uv_rows),default=0),
            'oldFbxUVLayersChecked':len(uv_rows),
            'newMaterials':sorted(set(new_mats)-set(old_mats)),
            'actualComputerCornerBoundsUnity':computer_bounds,'frontWallGapMetres':wall_gap,
            'standingCapsuleGaps':standing_gaps,'fullOldGeometryWorldVertexComparison':False,
            'unityVerified':False}
