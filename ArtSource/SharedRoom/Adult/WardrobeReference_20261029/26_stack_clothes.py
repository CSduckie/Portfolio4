"""Live Blender MCP: add three folded shirts above each existing middle-shelf shirt."""
import bpy,json,math,shutil
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(r'E:\Portfolio4\ArtSource\SharedRoom\Adult\WardrobeReference_20261029')
SOURCE=ROOT/'Level03_AdultRoom_Current.blend';OUT=ROOT/'UnityExport_Stacks'
assert Path(bpy.data.filepath).resolve()==SOURCE.resolve()
scene=bpy.context.scene
assert scene.name=='MOL_AdultOffice'
assert not any(o.name.startswith('ADULT_WardrobeStacks_') for o in scene.objects)
backup=ROOT/'QA/Before_Stacks.blend'
assert not backup.exists(),'Preserve existing stack checkpoint'
shutil.copy2(SOURCE,backup)
scene.frame_set(1);bpy.context.view_layer.update()
V9=ROOT.parent/'OfficeRevision_20261028'
ns={'__name__':'stack_export','__file__':str(V9/'05_export_revision.py')}
code=Path(ns['__file__']).read_text(encoding='utf-8').replace("'revision': 9","'revision': 14").replace('adult-office-living-20261028','adult-middle-shelf-stacks-20261029').replace('QA/Export_QA.json','QA/Stacks_Export_QA.json')
exec(compile(code,ns['__file__'],'exec'),ns)
ns.update(ROOT=ROOT,OUT=OUT,SOURCE=SOURCE)
before=ns['snapshot'](scene)
base=[scene.objects['ADULT_ReferenceClothes_FoldedLayer_'+str(i)] for i in range(1,5)]
def bounds(vs):return Vector(tuple(min(p[i] for p in vs) for i in range(3))),Vector(tuple(max(p[i] for p in vs) for i in range(3)))
root=bpy.data.objects.new('ADULT_WardrobeStacks_Root',None);scene.collection.objects.link(root)
root['purpose']='Additional middle-shelf folded shirts; four original base shirts and all lower boxes unchanged'
new=[];heights=[];dg=bpy.context.evaluated_depsgraph_get()
for column,bottom in enumerate(base):
 lo,hi=bounds([bottom.matrix_world@v.co for v in bottom.data.vertices]);center=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,0));top=hi.z
 for level in range(1,4):
  donor=base[(column+level)%4];ev=donor.evaluated_get(dg);mesh=bpy.data.meshes.new_from_object(ev,depsgraph=dg)
  points=[ev.matrix_world@v.co for v in mesh.vertices];a,b=bounds(points);pivot=Vector(((a.x+b.x)/2,(a.y+b.y)/2,a.z))
  offset=Vector((center.x+[-.004,.006,-.002][level-1],center.y+[.003,-.004,.002][level-1],top+.001))
  rotate=Matrix.Rotation(math.radians([-2,2,-1][level-1]),4,'Z')
  for vert,p in zip(mesh.vertices,points):vert.co=offset+rotate@(p-pivot)
  mesh.update();obj=bpy.data.objects.new('ADULT_WardrobeStacks_%02d_%02d'%(column+1,level+1),mesh);scene.collection.objects.link(obj);obj.parent=root
  obj['reused_source_object']=donor.name;new.append(obj)
  _,maximum=bounds([v.co for v in mesh.vertices]);top=maximum.z
 heights.append(float(top-lo.z))
bpy.context.view_layer.update()
after=ns['snapshot'](scene)
assert all(after.get(n)==v for n,v in before.items()),'Existing geometry changed'
qa_ns={'__name__':'stack_geometry','__file__':str(ROOT.parent/'WardrobeSportsCurtains_20261029/11_fill_wardrobe.py')}
exec(compile(Path(qa_ns['__file__']).read_text(encoding='utf-8'),qa_ns['__file__'],'exec'),qa_ns)
tree=qa_ns['world_bvh'](new)
body=[o for o in scene.objects if o.type=='MESH' and (o.name.startswith('Adult_Archive_') and not o.name.startswith('Adult_Archive_Door_') or o.name.startswith('ADULT_ReferenceClothes_Hanging_'))]
assert not tree.overlap(qa_ns['world_bvh'](body)),'New stacks overlap cabinet or hanging garments'
frames=[]
for frame in [1,4,8,12,16,33,40,48]:
 scene.frame_set(frame);bpy.context.view_layer.update()
 doors=[o for o in scene.objects if o.type=='MESH' and o.name.startswith(('Adult_Archive_Door_Left_','Adult_Archive_Door_Right_'))]
 n=len(tree.overlap(qa_ns['world_bvh'](doors)));assert n==0,'Door intersection';frames.append({'frame':frame,'intersections':n})
scene.frame_set(1);bpy.context.view_layer.update();scene['adult_room_version']=14
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
report=ns['run']()
h=ns['helpers']();H=h['H'];scratch=h['Scratch'](scene);rows=[];mats=set()
try:
 asset=scratch.empty('AssetRoot');copies={}
 for obj in [root]+new:
  parent=obj.parent if obj.parent in copies else None
  local=parent.matrix_world.inverted()@obj.matrix_world if parent else obj.matrix_world.copy()
  clone=scratch.clone(obj,copies.get(parent,asset),local);copies[obj]=clone
  row={'sourceName':obj.name,'exportPath':H['relative_path'](clone,asset),'type':obj.type,'boundsUnity':h['bounds']([obj])}
  if obj.type=='MESH':row['materialSlots']=[m.name for m in clone.data.materials];mats.update(m for m in clone.data.materials if m)
  rows.append(row)
 scratch.export(OUT/'Models/AdultRoom_WardrobeStacks.fbx',False)
finally:scratch.close()
patch={'revision':14,'additive':True,'existingObjectsChanged':[],'sourceBlend':str(SOURCE),'model':'Models/AdultRoom_WardrobeStacks.fbx','objects':rows,'materials':[h['material_record'](m) for m in sorted(mats,key=lambda m:m.name)]}
(OUT/'Stacks_Patch.json').write_text(json.dumps(patch,ensure_ascii=False,indent=2),encoding='utf-8')
qa={'passed':True,'originalObjectsUnchanged':len(before),'lowerBoxesUnchanged':True,'stacks':4,'shirtsPerStack':4,'totalFoldedShirts':16,'addedMeshes':12,'stackHeightsMetres':heights,'doorSamples':frames}
(ROOT/'QA/Stacks_Geometry_QA.json').write_text(json.dumps(qa,indent=2),encoding='utf-8')
print(json.dumps(qa))
