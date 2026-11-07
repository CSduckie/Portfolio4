"""Live Blender MCP: a staggered rear clothes row with its own hanging rail."""
import bpy,json,shutil
from pathlib import Path
from mathutils import Vector
ROOT=Path(r'E:\Portfolio4\ArtSource\SharedRoom\Adult\WardrobeReference_20261029')
SOURCE=ROOT/'Level03_AdultRoom_Current.blend'
scene=bpy.context.scene
assert Path(bpy.data.filepath).resolve()==SOURCE.resolve() and scene.name=='MOL_AdultOffice'
assert not any(o.name.startswith('ADULT_RearHanging_') for o in scene.objects)
backup=ROOT/'QA/Before_RearHanging.blend';assert not backup.exists();shutil.copy2(SOURCE,backup)
scene.frame_set(1);bpy.context.view_layer.update()
ns={'__name__':'rear_reference','__file__':str(ROOT.parent/'OfficeRevision_20261028/05_export_revision.py')}
exec(compile(Path(ns['__file__']).read_text(encoding='utf-8'),ns['__file__'],'exec'),ns)
before=ns['snapshot'](scene)
root=bpy.data.objects.new('ADULT_RearHanging_Root',None);scene.collection.objects.link(root)
root['purpose']='Four thin garments in a staggered second row, with separate rear hanging rail'
new=[];dg=bpy.context.evaluated_depsgraph_get()
def bounds(vs):return Vector(tuple(min(p[i] for p in vs) for i in range(3))),Vector(tuple(max(p[i] for p in vs) for i in range(3)))
def clone(name,source,delta,body_color=None):
 ev=source.evaluated_get(dg);me=ev.to_mesh();me.calc_loop_triangles()
 verts=[ev.matrix_world@v.co+Vector(delta) for v in me.vertices];faces=[];indices=[]
 # Explicit triangles preserve the original faceted surface through FBX import.
 for tri in me.loop_triangles:
  pts=[verts[i] for i in tri.vertices]
  if (pts[1]-pts[0]).cross(pts[2]-pts[0]).length<=1e-12:continue
  faces.append(tuple(tri.vertices));indices.append(me.polygons[tri.polygon_index].material_index)
 materials=list(me.materials);ev.to_mesh_clear()
 mesh=bpy.data.meshes.new(name+'_Mesh');mesh.from_pydata(verts,[],faces);mesh.update()
 for m in materials:mesh.materials.append(m)
 for poly,index in zip(mesh.polygons,indices):poly.material_index=index
 if body_color:
  old='ADULT_RefClothes_Color_Navy' if 'Trousers' in source.name else 'ADULT_RefClothes_Color_Cream'
  for i,m in enumerate(mesh.materials):
   if m.name==old:mesh.materials[i]=bpy.data.materials[body_color]
 obj=bpy.data.objects.new(name,mesh);scene.collection.objects.link(obj);obj.parent=root;obj['reference_object']=source.name;new.append(obj)
 return obj
specs=[('Trousers',1.335,'ADULT_RefClothes_Sage.001'),('StripedShirt',1.725,'ADULT_RefClothes_Color_Plum'),
       ('Trousers',2.115,'ADULT_RefClothes_Color_Cream'),('StripedShirt',2.505,'ADULT_RefClothes_Color_Blue')]
for i,(kind,x,color) in enumerate(specs):
 source=scene.objects['ADULT_ReferenceClothes_Hanging_'+kind]
 lo,hi=bounds([source.matrix_world@v.co for v in source.data.vertices])
 delta=(x-(lo.x+hi.x)/2,-5.850-(lo.y+hi.y)/2,2.390-hi.z)
 clone('ADULT_RearHanging_Garment_%02d'%(i+1),source,delta,color)
for name,suffix in [('Adult_Wardrobe_HangingRail','Rail'),('Adult_Wardrobe_RailMount','MountRight'),('Adult_Wardrobe_RailMount.001','MountLeft')]:
 clone('ADULT_RearHanging_'+suffix,scene.objects[name],(0,-.176,.04))
bpy.context.view_layer.update()
after=ns['snapshot'](scene)
assert all(after.get(n)==v for n,v in before.items()),'Original room object changed'
q={'__name__':'rear_check','__file__':str(ROOT.parent/'WardrobeSportsCurtains_20261029/11_fill_wardrobe.py')}
exec(compile(Path(q['__file__']).read_text(encoding='utf-8'),q['__file__'],'exec'),q)
garments=[o for o in new if 'Garment_' in o.name];tree=q['world_bvh'](garments)
obstacles=[o for o in scene.objects if o.type=='MESH' and (o.name.startswith('Adult_Archive_') and not o.name.startswith('Adult_Archive_Door_') or o.name.startswith(('ADULT_ReferenceClothes_','ADULT_WardrobeStacks_')) or o.name=='Adult_Wardrobe_TopShelf')]
assert not tree.overlap(q['world_bvh'](obstacles)),'Rear clothes intersect existing content'
frames=[]
for frame in [1,4,8,12,16,33,40,48]:
 scene.frame_set(frame);bpy.context.view_layer.update()
 doors=[o for o in scene.objects if o.type=='MESH' and o.name.startswith(('Adult_Archive_Door_Left_','Adult_Archive_Door_Right_'))]
 n=len(tree.overlap(q['world_bvh'](doors)));assert not n,'Door collision';frames.append({'frame':frame,'intersections':n})
scene.frame_set(1);bpy.context.view_layer.update()
qa={'passed':True,'originalObjectsUnchanged':len(before),'addedGarments':4,'totalHangingGarments':9,'addedMeshes':len(new),'rearClothingCenterY':-5.85,'hangerTopZ':2.39,'frontRowAndStacksAndBoxesUnchanged':True,'doorSamples':frames,
 'objects':[{'name':o.name,'boundsBlender':[list(x) for x in bounds([o.matrix_world@v.co for v in o.data.vertices])]} for o in new]}
(ROOT/'QA/RearHanging_Geometry_QA.json').write_text(json.dumps(qa,indent=2),encoding='utf-8')
print(json.dumps(qa))
