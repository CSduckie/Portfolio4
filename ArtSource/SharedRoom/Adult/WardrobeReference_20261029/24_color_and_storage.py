"""Live MCP revision: clearer garment colors, one folded-clothes layer, storage below."""
import bpy,json,shutil
from pathlib import Path
from mathutils import Vector
ROOT=Path(r'E:\Portfolio4\ArtSource\SharedRoom\Adult\WardrobeReference_20261029')
scene=bpy.context.scene;root=scene.objects['ADULT_ReferenceClothes_Root']
source=ROOT/'Level03_AdultRoom_Current.blend';backup=ROOT/'QA/Before_ColorStorage.blend'
if not backup.exists():shutil.copy2(source,backup)
def color(name,h):
 rgb=[int(h[i:i+2],16)/255 for i in (0,2,4)]
 lin=[v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in rgb]
 m=bpy.data.materials.new('ADULT_RefClothes_Color_'+name);m.use_nodes=True
 bsdf=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 bsdf.inputs['Base Color'].default_value=(*lin,1);bsdf.inputs['Roughness'].default_value=.87
 m.diffuse_color=(*lin,1)
 return m
palette={n:color(n,h) for n,h in [('Navy','334D73'),('Mustard','D4A646'),('Blue','4084B7'),('Brick','BC553E'),('Cream','F0DEB9'),('Plum','7B6A9A')]}
for suffix,c in [('Trousers','Navy'),('LinenCoat','Mustard'),('SageJacket','Blue'),('CoralJacket','Brick'),('StripedShirt','Cream')]:
 o=scene.objects['ADULT_ReferenceClothes_Hanging_'+suffix]
 if suffix=='Trousers':
  for i,m in enumerate(o.data.materials):
   if m.name=='ADULT_RefClothes_CHILD_Trousers_BlueGrey':o.data.materials[i]=palette[c]
 else:o.data.materials[0]=palette[c]
def bounds(vs):return Vector(tuple(min(v[i] for v in vs) for i in range(3))),Vector(tuple(max(v[i] for v in vs) for i in range(3)))
def combined(name,vs,faces,materials,mi,pos):
 lo,hi=bounds(vs);pivot=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
 me=bpy.data.meshes.new(name+'_Mesh');me.from_pydata([p-pivot+Vector(pos) for p in vs],[],faces);me.update()
 for m in materials:me.materials.append(m)
 for p,i in zip(me.polygons,mi):p.material_index=i
 o=bpy.data.objects.new(name,me);scene.collection.objects.link(o);o.parent=root;o['source_geometry_reused']=True
 return o
# Each source stack contains 88-vertex Student folded-shirt meshes in sequence.
old_stacks=[o for o in scene.objects if o.name.startswith(('ADULT_ReferenceClothes_LowerStack_','ADULT_ReferenceClothes_ShelfStack_'))]
for i,c in enumerate(['Blue','Cream','Brick','Plum']):
 donor=old_stacks[i];assert len(donor.data.vertices)>=88
 vs=[donor.matrix_world@v.co for v in list(donor.data.vertices)[:88]]
 polys=[p for p in donor.data.polygons if all(v<88 for v in p.vertices)]
 o=combined('ADULT_ReferenceClothes_FoldedLayer_'+str(i+1),vs,[tuple(p.vertices) for p in polys],list(donor.data.materials),[p.material_index for p in polys],([1.18,1.68,2.18,2.68][i],-5.585,.8505))
 # The first material on the first source garment is its cotton body.
 o.data.materials[0]=palette[c]
for o in old_stacks:bpy.data.objects.remove(o,do_unlink=True)
# Reuse the room's existing labeled, lidded storage boxes without altering originals.
dg=bpy.context.evaluated_depsgraph_get()
for i,letter in enumerate(['A','B','A']):
 donors=[o for o in scene.objects if o.type=='MESH' and o.name.startswith('Adult_Archive_OpenBox_'+letter+'_')]
 assert len(donors)==5
 vs=[];faces=[];mats=[];mi=[]
 for obj in donors:
  ev=obj.evaluated_get(dg);me=ev.to_mesh();off=len(vs);vs.extend(ev.matrix_world@v.co for v in me.vertices)
  for p in me.polygons:
   m=me.materials[p.material_index]
   if m not in mats:mats.append(m)
   faces.append(tuple(off+j for j in p.vertices));mi.append(mats.index(m))
  ev.to_mesh_clear()
 combined('ADULT_ReferenceClothes_StorageBox_'+str(i+1),vs,faces,mats,mi,([1.25,1.94,2.61][i],-5.58,.293))
bpy.context.view_layer.update()
p=ROOT/'QA/Reference_Clothes.json';qa=json.loads(p.read_text(encoding='utf-8'))
qa.update(foldedGarments=4,storageBoxes=3,colorRevision='Navy, mustard, blue, brick, cream; folded plum accent',arrangement='Five hanging garments, one shelf layer of four folded shirts, three lower storage boxes')
qa['objects']=[{'name':o.name,'boundsBlender':[list(v) for v in bounds([o.matrix_world@v.co for v in o.data.vertices])],'vertices':len(o.data.vertices),'polygons':len(o.data.polygons)} for o in scene.objects if o.type=='MESH' and o.name.startswith('ADULT_ReferenceClothes_')]
p.write_text(json.dumps(qa,ensure_ascii=False,indent=2),encoding='utf-8')
print('Updated live Blender: 5 colored hanging garments, 4 folded shirts in one layer, 3 storage boxes')
