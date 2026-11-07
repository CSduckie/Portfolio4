"""Executed in the LIVE Blender MCP session; reuse real Student clothing meshes."""
import bpy, json, math, hashlib
from pathlib import Path
from mathutils import Vector, Matrix

ROOT=Path(r'E:\Portfolio4\ArtSource\SharedRoom\Adult\WardrobeReference_20261029')
ROOT.mkdir(parents=True,exist_ok=True)
(ROOT/'QA').mkdir(exist_ok=True)
scene=bpy.data.scenes['MOL_AdultOffice']
assert bpy.context.scene==scene
assert not any(o.name.startswith('ADULT_ReferenceClothes_') for o in scene.objects)
donor=next(s for s in bpy.data.scenes if s.get('wardrobe_reference_only'))
source=Path(r'E:\Portfolio4\ArtSource\SharedRoom\Student\MirrorOfLife_StudentRoom.blend')
ns={'__name__':'reference_helper','__file__':str(ROOT.parent/'OfficeRevision_20261028/05_export_revision.py')}
exec(compile(Path(ns['__file__']).read_text(encoding='utf-8'),ns['__file__'],'exec'),ns)
before=ns['snapshot'](scene)
clothing_prefixes=('Adult_Wardrobe_Button_','Adult_Wardrobe_Folded_','Adult_Wardrobe_FoldEdge_',
 'Adult_Wardrobe_Garment_','Adult_Wardrobe_Hanger_','Adult_Wardrobe_Seam_','ADULT_WardrobeFill_')
removed=[o.name for o in scene.objects if o.name.startswith(clothing_prefixes)]
for name in removed:bpy.data.objects.remove(bpy.data.objects[name],do_unlink=True)
root=bpy.data.objects.new('ADULT_ReferenceClothes_Root',None)
scene.collection.objects.link(root)
root['reference_source']=str(source)
root['reference_sha256']=hashlib.sha256(source.read_bytes()).hexdigest()
root['description']='Existing student-room garment geometry, fitted to adult wardrobe through Blender MCP'
matmap={}
records=[]
def matcopy(m):
 if m not in matmap:
  n=m.copy();n.name='ADULT_RefClothes_'+m.name.replace('STUDENT_','').replace('StudentV2_','')
  matmap[m]=n
 return matmap[m]
def gather(objects):
 verts=[];faces=[];slots=[];indices=[]
 with bpy.context.temp_override(scene=donor,view_layer=donor.view_layers[0]):
  bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
  for obj in objects:
   if obj.type!='MESH':continue
   ev=obj.evaluated_get(dg);me=ev.to_mesh();offset=len(verts)
   verts.extend(ev.matrix_world@v.co for v in me.vertices)
   for p in me.polygons:
    m=matcopy(me.materials[p.material_index])
    if m not in slots:slots.append(m)
    faces.append(tuple(offset+i for i in p.vertices));indices.append(slots.index(m))
   ev.to_mesh_clear()
 return verts,faces,slots,indices
def bound(verts):
 return Vector(tuple(min(v[i] for v in verts) for i in range(3))),Vector(tuple(max(v[i] for v in verts) for i in range(3)))
def mesh(name,parts):
 vs=[];fs=[];mats=[];mis=[];provenance=[]
 for objects,pos,scale,anchor,yaw in parts:
  v,f,m,mi=gather(objects);lo,hi=bound(v)
  pivot=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,hi.z if anchor=='top' else lo.z))
  rotation=Matrix.Rotation(math.radians(yaw),4,'Z');offset=len(vs)
  vs.extend(Vector(pos)+rotation@((p-pivot)*scale) for p in v)
  for material in m:
   if material not in mats:mats.append(material)
  fs.extend(tuple(offset+i for i in face) for face in f)
  mis.extend(mats.index(m[i]) for i in mi)
  provenance.append({'sourceObjects':[o.name for o in objects if o.type=='MESH'],'scale':scale,'yaw':yaw})
 me=bpy.data.meshes.new(name+'_Mesh');me.from_pydata(vs,[],fs);me.update()
 for m in mats:me.materials.append(m)
 for p,mi in zip(me.polygons,mis):p.material_index=mi
 obj=bpy.data.objects.new(name,me);scene.collection.objects.link(obj);obj.parent=root
 obj['source_geometry_reused']=True
 lo,hi=bound(vs)
 records.append({'name':name,'sources':provenance,'boundsBlender':[list(lo),list(hi)],'vertices':len(vs),'polygons':len(fs)})
 return hi.z-lo.z
def group(name):
 obj=donor.objects.get(name)
 assert obj,name
 return [obj]+list(obj.children_recursive)
# Retain the old room's sleeve, collar, pocket, hem, hook and trouser silhouettes.
hang=[('Trousers','Child_Wardrobe_Garment_01',2.70),
 ('LinenCoat','StudentV9_Wardrobe_Beige_LongCoat',2.31),
 ('SageJacket','StudentV9_Wardrobe_Sage_HoodedJacket',1.92),
 ('CoralJacket','StudentV9_Wardrobe_Coral_Windbreaker',1.53),
 ('StripedShirt','Child_Wardrobe_Garment_02',1.14)]
for label,name,x in hang:
 mesh('ADULT_ReferenceClothes_Hanging_'+label,[(group(name),(x,-5.674,2.350),1.0,'top',0)])
fold_names=['StudentV9_Wardrobe_LowerCenter_01','StudentV9_Wardrobe_LowerCenter_03',
 'StudentV9_Wardrobe_LowerCenter_04','StudentV9_Wardrobe_LowerLeft_04',
 'StudentV9_Wardrobe_LowerLeft_03','StudentV9_Wardrobe_LowerLeft_02']
for row,xs,z,count in [('Lower',[1.18,1.68,2.18,2.68],.293,7),('Shelf',[1.23,1.94,2.65],.8505,5)]:
 for col,x in enumerate(xs):
  parts=[];base=z
  for j in range(count):
   name=fold_names[(col*2+j)%len(fold_names)];objects=group(name)
   verts,_,_,_=gather(objects);lo,hi=bound(verts);scale=1.05
   yaw=[-2,1,0,3,-1,1,0][j]
   parts.append((objects,(x+[-.005,.007,0][j%3],-5.585+(.006 if j%2 else 0),base),scale,'bottom',yaw))
   base+=(hi.z-lo.z)*scale+.0015
  mesh('ADULT_ReferenceClothes_'+row+'Stack_'+str(col+1),parts)
bpy.context.view_layer.update()
after=ns['snapshot'](scene)
unexpected=[n for n,v in before.items() if n not in removed and after.get(n)!=v]
assert not unexpected,unexpected
scene['adult_room_version']=12
scene['adult_clothing_reference']='Student room original meshes and materials; live Blender MCP revision'
report={'passed':True,'referenceSource':str(source),'sourceSha256':root['reference_sha256'],
 'removedClothingNames':removed,'originalNonClothingUnchanged':len(before)-len(removed),
 'hangingGarments':5,'foldedGarments':43,'objects':records}
(ROOT/'QA/Reference_Clothes.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'status':'MODELED_IN_LIVE_BLENDER','hanging':5,'folded':43,'meshes':len(records),'replacedOldClothingObjects':len(removed),'otherObjectsUnchanged':report['originalNonClothingUnchanged']}))
