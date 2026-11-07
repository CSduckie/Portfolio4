"""Save the complete current room and export the reference clothing through LIVE Blender MCP."""
import bpy,json,shutil
from pathlib import Path
ROOT=Path(r'E:\Portfolio4\ArtSource\SharedRoom\Adult\WardrobeReference_20261029')
SOURCE=ROOT/'Level03_AdultRoom_Current.blend'
V9=ROOT.parent/'OfficeRevision_20261028'
scene=bpy.context.scene
assert scene.name=='MOL_AdultOffice'
qa=json.loads((ROOT/'QA/Reference_Clothes.json').read_text(encoding='utf-8'))
assert len([o for o in scene.objects if o.name.startswith('ADULT_ReferenceClothes_') and o.type=='MESH'])==12
# Unload only the reference scenes appended for this operation.
reference_scenes=[s for s in bpy.data.scenes if s.get('wardrobe_reference_only') or (s.name=='Scene' and s!=scene)]
reference_objects=set(o for s in reference_scenes for o in s.objects)
for s in reference_scenes:bpy.data.scenes.remove(s)
for o in reference_objects:
 if not o.users_scene:bpy.data.objects.remove(o,do_unlink=True)
for o in scene.objects:
 if o.name.startswith(('Adult_Archive_Door_Left_','Adult_Archive_Door_Right_')):o.hide_set(False)
scene.frame_set(1);bpy.context.view_layer.update()
ns={'__name__':'geometry_checks','__file__':str(ROOT.parent/'WardrobeSportsCurtains_20261029/11_fill_wardrobe.py')}
exec(compile(Path(ns['__file__']).read_text(encoding='utf-8'),ns['__file__'],'exec'),ns)
clothes=[o for o in scene.objects if o.name.startswith('ADULT_ReferenceClothes_') and o.type=='MESH']
cloth_tree=ns['world_bvh'](clothes)
body=[o for o in scene.objects if o.type=='MESH' and o.name.startswith('Adult_Archive_') and not o.name.startswith(('Adult_Archive_Door_','Adult_Archive_Book','Adult_Archive_Folder'))]
contacts=cloth_tree.overlap(ns['world_bvh'](body))
assert not contacts,'Clothes intersect cabinet body'
door_rows=[]
for frame in [1,4,8,12,16,33,40,48]:
 scene.frame_set(frame);bpy.context.view_layer.update()
 doors=[o for o in scene.objects if o.type=='MESH' and o.name.startswith(('Adult_Archive_Door_Left_','Adult_Archive_Door_Right_'))]
 n=len(cloth_tree.overlap(ns['world_bvh'](doors)))
 door_rows.append({'frame':frame,'intersections':n})
 assert not n,'Clothes intersect moving door'
scene.frame_set(1);bpy.context.view_layer.update()
qa['cabinetBodyIntersections']=len(contacts);qa['animatedDoorChecks']=door_rows
(ROOT/'QA/Reference_Clothes.json').write_text(json.dumps(qa,ensure_ascii=False,indent=2),encoding='utf-8')
for n in ['Before.json','Living_Changes.json']:shutil.copy2(V9/'QA'/n,ROOT/'QA'/n)
shutil.copytree(ROOT.parent/'OfficeFollowup_20261028/Textures',ROOT/'Textures',dirs_exist_ok=True)
assert (ROOT/'QA/Before_ColorStorage.blend').exists(),'Required pre-adjustment backup'
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
code=(V9/'05_export_revision.py').read_text(encoding='utf-8').replace("'revision': 9","'revision': 13").replace('adult-office-living-20261028','adult-reference-wardrobe-20261029')
export={'__name__':'reference_export','__file__':str(V9/'05_export_revision.py')}
code=code.replace('QA/Export_QA.json','QA/ColorStorage_Export_QA.json')
exec(compile(code,'reference_export','exec'),export)
export.update(ROOT=ROOT,OUT=ROOT/'UnityExport_ColorStorage',SOURCE=SOURCE)
result=export['run']()
h=export['helpers']();H=h['H'];Scratch=h['Scratch'];scratch=Scratch(scene);rows=[];materials=set()
sources=[o for o in scene.objects if o.name.startswith('ADULT_ReferenceClothes_')]
try:
 asset=scratch.empty('AssetRoot');copies={}
 for obj in sorted(sources,key=lambda o:(H['source_depth'](o),o.name)):
  parent=obj.parent
  while parent is not None and parent not in copies:parent=parent.parent
  local=parent.matrix_world.inverted()@obj.matrix_world if parent else obj.matrix_world.copy()
  clone=scratch.clone(obj,copies.get(parent,asset),local);copies[obj]=clone
  row={'sourceName':obj.name,'exportPath':H['relative_path'](clone,asset),'type':obj.type,'boundsUnity':h['bounds']([obj])}
  if obj.type=='MESH':
   materials.update(m for m in clone.data.materials if m)
   row['materialSlots']=[m.name for m in clone.data.materials]
  rows.append(row)
 scratch.export(ROOT/'UnityExport_ColorStorage/Models/AdultRoom_ReferenceClothes.fbx',False)
finally:scratch.close()
patch={'revision':13,'sourceBlend':str(SOURCE),'targetScene':'Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity',
 'model':'Models/AdultRoom_ReferenceClothes.fbx','replaceClothingSourceNames':qa['removedClothingNames'],
 'objects':rows,'materials':[h['material_record'](m) for m in sorted(materials,key=lambda m:m.name)]}
(ROOT/'UnityExport_ColorStorage/Reference_Clothes_Patch.json').write_text(json.dumps(patch,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'status':'SAVED_EXPORTED_FROM_LIVE_BLENDER','source':str(SOURCE),'patchMeshes':12,'materialCount':len(materials),'doorChecks':door_rows,'fullStaticMeshes':result['staticMeshes']}))
