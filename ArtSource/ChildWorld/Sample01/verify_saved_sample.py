"""Read-only verification of the saved sample, run in a fresh Blender process."""
import bpy, bmesh, json, math
from pathlib import Path
from mathutils import Vector

root=Path(__file__).resolve().parent
data=json.loads((root/'Unity_Geometry.json').read_text(encoding='utf-8'))
report={'file':bpy.data.filepath,'core_checks':[],'mesh_checks':[], 'issues':[]}
for src in data['objects']:
    ob=bpy.data.objects.get('CH01_'+src['name'])
    if ob is None:
        report['issues'].append('Missing '+src['name']);continue
    points=[ob.matrix_world@Vector(v) for v in ob.bound_box]
    actual=[[min(v[i] for v in points) for i in range(3)],
            [max(v[i] for v in points) for i in range(3)]]
    bounds=src['bounds']
    expected=[[bounds[k][0]-199,bounds[k][2]-40,bounds[k][1]] for k in ('min','max')]
    error=max(abs(actual[j][i]-expected[j][i]) for i in range(3) for j in range(2))
    bm=bmesh.new();bm.from_mesh(ob.data)
    manifold=all(e.is_manifold for e in bm.edges)
    volume=bm.calc_volume(signed=True)
    bm.free()
    ok=error<0.00005 and manifold and volume>0
    report['core_checks'].append({'name':src['name'],'bounds_error_m':error,
                                 'closed_manifold':manifold,'outward_normals':volume>0,'pass':ok})
    if not ok:report['issues'].append('Failed core '+src['name'])
for ob in bpy.context.scene.objects:
    if ob.type!='MESH':continue
    bm=bmesh.new();bm.from_mesh(ob.data)
    degenerate=sum(f.calc_area()<1e-12 for f in bm.faces)
    bad_coords=sum(not all(math.isfinite(v) for v in vert.co) for vert in bm.verts)
    planar_front=max(v.co.y for v in bm.verts)-min(v.co.y for v in bm.verts)<1e-8
    reversed_inlays=sum(f.normal.y>0 for f in bm.faces) if planar_front else 0
    report['mesh_checks'].append({'name':ob.name,'vertices':len(bm.verts),'faces':len(bm.faces),
                                  'degenerate_faces':degenerate,'invalid_vertices':bad_coords,
                                  'reversed_front_inlays':reversed_inlays})
    if degenerate or bad_coords or reversed_inlays:report['issues'].append('Invalid mesh '+ob.name)
    bm.free()
report['closed_state_default']=not bpy.data.collections['03_Gate_Closed'].hide_render
report['open_state_hidden']=bpy.data.collections['05_Open_State_Visual_Alternative'].hide_render
report['passed']=not report['issues'] and report['closed_state_default'] and report['open_state_hidden']
(root/'Saved_File_Validation.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps({'passed':report['passed'],'cores':len(report['core_checks']),
                  'meshes':len(report['mesh_checks']),
                  'max_bounds_error_m':max(c['bounds_error_m'] for c in report['core_checks']),
                  'issues':report['issues']}),flush=True)
if not report['passed']:raise RuntimeError('Saved sample failed verification')
