"""Remove only the twenty disconnected door reeds from the full current source."""
import bpy, json, math, shutil, hashlib
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031')
OUT=BASE/'TVDoors_Simple_20261031'
NAME='ELDERHOME_TVConsole_Case'
TARGET='_Room3D/_ElderRoom_Model/Model/AssetRoot/Elder_HomeRevision_Root.001/ELDERHOME_TVConsole_Case.001'
H={'__name__':'door_patch_helpers'}
p=BASE.parent/'LifeDetails_20261029/01_model_life_details.py'
exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),H)
E={'__name__':'door_patch_export_helpers'}
p=BASE.parent.parent/'Adult/06_export_room.py'
exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),E)

def run():
 s=bpy.context.scene
 assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==8
 assert Path(bpy.data.filepath).resolve()==(BASE/'Level04_ElderRoom_Current.blend').resolve()
 assert not s.get('elder_tv_door_simple_patch'), 'Do not run twice'
 o=s.objects[NAME]; me=o.data
 assert not me.uv_layers and not me.has_custom_normals
 before={x.name:H['digest'](x) for x in s.objects};boundsBefore=E['bounds']([o]);matrix=o.matrix_world.copy()
 adj={v.index:set() for v in me.vertices}
 for edge in me.edges:
  a,b=edge.vertices;adj[a].add(b);adj[b].add(a)
 inv=(Matrix.Translation(Vector((-4.30,-2.6,.015)))@Matrix.Rotation(math.pi/2,4,'Z')).inverted()
 left=set(adj);removed=set();components=[]
 while left:
  seed=left.pop();seen={seed};stack=[seed]
  while stack:
   for k in adj[stack.pop()]:
    if k in left:left.remove(k);seen.add(k);stack.append(k)
  ps=[inv@(matrix@me.vertices[i].co) for i in seen]
  lo=Vector([min(v[j] for v in ps) for j in range(3)]);hi=Vector([max(v[j] for v in ps) for j in range(3)]);size=hi-lo;center=(hi+lo)/2
  if (size-Vector((.022,.012,.435))).length<.00001 and abs(center.y+.484)<.00001 and abs(center.z-.4725)<.00001:
   polys=[p for p in me.polygons if p.vertices[0] in seen]
   assert len(seen)==56 and len(polys)==108
   assert all(me.materials[p.material_index].name=='ELDERHOME_Wood' for p in polys)
   removed.update(seen);components.append({'centerConstruction':list(center),'size':list(size),'vertices':len(seen),'triangles':len(polys)})
 assert len(components)==20 and len(removed)==1120
 keep=[v for v in me.vertices if v.index not in removed];remap={v.index:i for i,v in enumerate(keep)}
 polys=[p for p in me.polygons if not any(i in removed for i in p.vertices)]
 assert len(keep)==896 and len(polys)==1728
 OUT.mkdir(parents=True,exist_ok=True);(OUT/'Backup').mkdir(exist_ok=True)
 backup=OUT/'Backup/Level04_ElderRoom_BeforeSimpleDoors.blend'
 assert not backup.exists(), 'Inspect previous patch before retry'
 shutil.copy2(bpy.data.filepath,backup)
 (OUT/'Before_ObjectHashes.json').write_text(json.dumps(before,indent=2),encoding='utf-8')
 new=bpy.data.meshes.new('ELDERHOME_TVConsole_Case_SimpleDoors')
 new.from_pydata([tuple(v.co) for v in keep],[],[tuple(remap[i] for i in p.vertices) for p in polys]);new.update()
 for m in me.materials:new.materials.append(m)
 for src,dst in zip(polys,new.polygons):dst.material_index=src.material_index;dst.use_smooth=src.use_smooth
 # All retained coordinates, faces, material assignments and smoothing are exact.
 assert all(tuple(new.vertices[i].co)==tuple(v.co) for i,v in enumerate(keep))
 assert all(tuple(new.polygons[i].vertices)==tuple(remap[k] for k in p.vertices) and new.polygons[i].material_index==p.material_index and new.polygons[i].use_smooth==p.use_smooth for i,p in enumerate(polys))
 o.data=new;bpy.context.view_layer.update()
 assert E['bounds']([o])==boundsBefore and o.matrix_world==matrix
 after={x.name:H['digest'](x) for x in s.objects}
 changed=[name for name in before if after.get(name)!=before[name]]
 assert set(after)==set(before) and changed==[NAME]
 s['elder_tv_door_simple_patch']='20261031: removed only 20 decorative vertical reeds; retained flat sage doors, handles and case.'
 bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Level04_ElderRoom_Current.blend'))
 # One-object FBX for asset review; importer uses exact world-space JSON below.
 scratch=E['Scratch'](s)
 try:
  root=scratch.empty('AssetRoot');clone=scratch.clone(o,root,o.matrix_world.copy())
  fbxPath=E['H']['relative_path'](clone,root)
  scratch.export(OUT/'TVConsole_SimpleDoors.fbx',False)
 finally:scratch.close()
 dg=bpy.context.evaluated_depsgraph_get();ev=o.evaluated_get(dg);em=ev.to_mesh();em.calc_loop_triangles()
 vertices=[];normals=[];sub=[{'material':m.name,'triangles':[]} for m in em.materials]
 normalMatrix=o.matrix_world.to_3x3().inverted().transposed()
 for tri in em.loop_triangles:
  indices=[]
  for vi,li in zip(tri.vertices,tri.loops):
   v=o.matrix_world@em.vertices[vi].co;n=(normalMatrix@em.corner_normals[li].vector).normalized()
   indices.append(len(vertices));vertices.append([v.x,v.z,v.y]);normals.append([n.x,n.z,n.y])
  sub[tri.material_index]['triangles'].extend([indices[0],indices[2],indices[1]])
 ev.to_mesh_clear()
 meshData={'schemaVersion':1,'sourceName':NAME,'targetPath':TARGET,'coordinateSpace':'Unity world; preserve existing MeshFilter transform and Renderer material slots','vertices':vertices,'normals':normals,'submeshes':sub,'boundsUnity':boundsBefore,'preserveCollider':True,'preserveRenderer':True,'preserveTransforms':True}
 (OUT/'TVConsole_Case_WorldMesh.json').write_text(json.dumps(meshData,separators=(',',':')),encoding='utf-8')
 manifest={'schemaVersion':1,'sourceBlend':str(BASE/'Level04_ElderRoom_Current.blend'),'sourceObject':NAME,'targetScene':'Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity','targetPath':TARGET,'fbx':'TVConsole_SimpleDoors.fbx','fbxExportPath':fbxPath,'worldMesh':'TVConsole_Case_WorldMesh.json','onlyAllowedSceneField':'target MeshFilter.m_Mesh','originalMaterialNames':[m.name for m in new.materials],'boundsUnity':boundsBefore,'removedComponents':20,'removedVertices':1120,'removedTriangles':2160,'remainingVertices':896,'remainingTriangles':1728,'unmodifiedOtherObjects':len(before)-1,'oldFullUnityExportIsFrozenBaseline':True,'doNotLoadOrSaveScene':True,'doNotChangeColliderOrLighting':True}
 (OUT/'Patch_Manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
 report={'passed':True,'changedObjects':changed,'unchangedObjects':len(before)-1,'objectCount':len(after),'outerBoundsExact':True,'retainedGeometryExact':True,'materialSlotsExact':True,'removedReeds':components,'sourceBackup':str(backup)}
 (OUT/'Blender_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
 print(json.dumps(manifest,ensure_ascii=False))

if __name__=='__main__':run()
