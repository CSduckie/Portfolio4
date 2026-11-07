"""Save/export the live rear hanging row; retain all previous room objects."""
import bpy,json
from pathlib import Path
ROOT=Path(r'E:\Portfolio4\ArtSource\SharedRoom\Adult\WardrobeReference_20261029')
SOURCE=ROOT/'Level03_AdultRoom_Current.blend';OUT=ROOT/'UnityExport_RearHanging'
scene=bpy.context.scene;scene.frame_set(1);scene['adult_room_version']=15;bpy.context.view_layer.update()
assert Path(bpy.data.filepath).resolve()==SOURCE.resolve()
sources=[o for o in scene.objects if o.name.startswith('ADULT_RearHanging_')]
assert len(sources)==8 and sum(o.type=='MESH' for o in sources)==7
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
p=ROOT.parent/'OfficeRevision_20261028/05_export_revision.py'
code=p.read_text(encoding='utf-8').replace("'revision': 9","'revision': 15").replace('adult-office-living-20261028','adult-rear-hanging-row-20261029').replace('QA/Export_QA.json','QA/RearHanging_Export_QA.json')
ns={'__name__':'rear_hanging_export','__file__':str(p)};exec(compile(code,str(p),'exec'),ns);ns.update(ROOT=ROOT,OUT=OUT,SOURCE=SOURCE)
report=ns['run']();h=ns['helpers']();H=h['H'];scratch=h['Scratch'](scene);rows=[];mats=set()
try:
 asset=scratch.empty('AssetRoot');copies={}
 for obj in sorted(sources,key=lambda o:(H['source_depth'](o),o.name)):
  parent=obj.parent if obj.parent in copies else None
  local=parent.matrix_world.inverted()@obj.matrix_world if parent else obj.matrix_world.copy()
  clone=scratch.clone(obj,copies.get(parent,asset),local);copies[obj]=clone
  row={'sourceName':obj.name,'exportPath':H['relative_path'](clone,asset),'type':obj.type,'boundsUnity':h['bounds']([obj])}
  if obj.type=='MESH':row['materialSlots']=[m.name for m in clone.data.materials];mats.update(m for m in clone.data.materials if m)
  rows.append(row)
 scratch.export(OUT/'Models/AdultRoom_RearHanging.fbx',False)
finally:scratch.close()
patch={'revision':15,'additive':True,'existingObjectsChanged':[],'sourceBlend':str(SOURCE),'model':'Models/AdultRoom_RearHanging.fbx','objects':rows,'materials':[h['material_record'](m) for m in sorted(mats,key=lambda m:m.name)]}
(OUT/'RearHanging_Patch.json').write_text(json.dumps(patch,ensure_ascii=False,indent=2),encoding='utf-8')
p2=ROOT/'25_material_contract.py';code2=p2.read_text(encoding='utf-8').replace('UnityExport_ColorStorage/','UnityExport_RearHanging/').replace('Reference_Clothes_Patch.json','RearHanging_Patch.json')
exec(compile(code2,'rear_material_contract','exec'),{'__name__':'__main__','__file__':str(p2)})
print(json.dumps({'savedVersion':15,'source':str(SOURCE),'newMeshes':7,'materialCount':len(mats)}))
