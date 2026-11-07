import bpy,json
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parent
plan=json.loads((ROOT/'UnityExport_ColorStorage/Reference_Clothes_Patch.json').read_text(encoding='utf-8'))
out={};dg=bpy.context.evaluated_depsgraph_get()
for row in plan['objects']:
 if row['type']!='MESH':continue
 o=bpy.context.scene.objects[row['sourceName']];e=o.evaluated_get(dg);me=e.to_mesh();me.calc_loop_triangles();groups={}
 for tri in me.loop_triangles:
  name=me.materials[me.polygons[tri.polygon_index].material_index].name
  pts=[e.matrix_world@me.vertices[i].co for i in tri.vertices]
  group=groups.setdefault(name,{'area':0.,'points':[],'triangles':0})
  group['area']+=(pts[1]-pts[0]).cross(pts[2]-pts[0]).length*.5
  group['points'].extend(pts);group['triangles']+=1
 for group in groups.values():
  ps=group.pop('points');group['minimumUnity']=[min(p[i] for p in ps) for i in (0,2,1)];group['maximumUnity']=[max(p[i] for p in ps) for i in (0,2,1)]
 out[row['exportPath']]=groups;e.to_mesh_clear()
(ROOT/'UnityExport_ColorStorage/Material_Geometry_Contract.json').write_text(json.dumps(out,indent=2),encoding='utf-8')
print('Material geometry contracts:',len(out))
