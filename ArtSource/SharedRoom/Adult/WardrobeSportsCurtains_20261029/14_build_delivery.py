"""Add the requested dressing to a NEW complete Adult source and export a safe additive patch."""
import bpy,json,hashlib,shutil
from pathlib import Path
from mathutils import Matrix

ROOT=Path(__file__).resolve().parent
PREVIOUS=ROOT.parent/'OfficeFollowup_20261028'
V9=ROOT.parent/'OfficeRevision_20261028'
SOURCE=ROOT/'MirrorOfLife_Adult_WardrobeSportsCurtains.blend'
CURTAINS=ROOT.parent.parent/'Curtains_20261029'

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def module(p):
 ns={'__name__':'dressing_module','__file__':str(p)}
 exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),ns)
 return ns
def write(p,d):
 p.parent.mkdir(parents=True,exist_ok=True)
 p.write_text(json.dumps(d,ensure_ascii=False,indent=2),encoding='utf-8')

assert Path(bpy.data.filepath).resolve()==(PREVIOUS/'MirrorOfLife_Adult_OfficeFollowup.blend').resolve()
assert not SOURCE.exists(),'Do not overwrite a completed source'
frozen={str(p):sha(p) for p in [PREVIOUS/'MirrorOfLife_Adult_OfficeFollowup.blend',*list((PREVIOUS/'UnityExport').rglob('*'))] if p.is_file()}
ns=module(V9/'05_export_revision.py')
scene=bpy.context.scene;scene.frame_set(1);bpy.context.view_layer.update()
before=ns['snapshot'](scene)
for script in [ROOT/'11_fill_wardrobe.py',ROOT/'12_racket_bag.py',CURTAINS/'13_add_curtains.py']:
 module(script)['apply'](scene)
bpy.context.view_layer.update()
after=ns['snapshot'](scene)
changed=[n for n in before if before[n]!=after.get(n)]
assert not changed,'Additive dressing altered an original object: '+str(changed)
added=sorted(set(after)-set(before))
assert added and all(n.startswith(('ADULT_WardrobeFill_','ADULT_BadmintonBag_','ROOM_Curtains_20261029_')) for n in added)
(ROOT/'QA').mkdir(exist_ok=True)
for n in ['Before.json','Living_Changes.json']:shutil.copy2(V9/'QA'/n,ROOT/'QA'/n)
shutil.copytree(PREVIOUS/'Textures',ROOT/'Textures',dirs_exist_ok=True)
scene['adult_room_version']=11
scene['adult_dressing_20261029']='Full wardrobe, racket bag beside bed, matching room curtains'
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
code=(V9/'05_export_revision.py').read_text(encoding='utf-8').replace("'revision': 9","'revision': 11").replace('adult-office-living-20261028','adult-wardrobe-sports-curtains-20261029')
export={'__name__':'dressing_export','__file__':str(V9/'05_export_revision.py')}
exec(compile(code,'dressing_export','exec'),export)
export.update(ROOT=ROOT,OUT=ROOT/'UnityExport',SOURCE=SOURCE)
report=export['run']()

# Additive model: retained meshes and interaction bindings never need replacement.
helpers=export['helpers']();H=helpers['H'];Scratch=helpers['Scratch']
sources=[scene.objects[n] for n in added]
rows=[];materials=set()
scratch=Scratch(scene)
try:
 asset=scratch.empty('AssetRoot');copies={}
 for obj in sorted(sources,key=lambda o:(H['source_depth'](o),o.name)):
  parent=obj.parent
  while parent is not None and parent not in copies:parent=parent.parent
  local=parent.matrix_world.inverted()@obj.matrix_world if parent else obj.matrix_world.copy()
  clone=scratch.clone(obj,copies.get(parent,asset),local);copies[obj]=clone
  row={'sourceName':obj.name,'exportPath':H['relative_path'](clone,asset),'type':obj.type,'collider':'none','defaultVisible':True,'boundsUnity':helpers['bounds']([obj])}
  if obj.type=='MESH':
   row['materialSlots']=[m.name for m in clone.data.materials]
   materials.update(m for m in clone.data.materials if m)
  rows.append(row)
 scratch.export(ROOT/'UnityExport/Models/AdultRoom_Dressing_20261029.fbx',False)
finally:scratch.close()
write(ROOT/'UnityExport/Dressing_Patch.json',{'revision':11,'targetScene':'Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity','additive':True,'model':'Models/AdultRoom_Dressing_20261029.fbx','sourceBlend':str(SOURCE),'objects':rows,'materials':[helpers['material_record'](m) for m in sorted(materials,key=lambda m:m.name)],'existingObjectsChanged':[],'policy':'Identity outer wrapper. Add only this scoped static prefab. Keep every existing scene object, collider, material and gameplay binding unchanged.'})
assert all(sha(Path(p))==h for p,h in frozen.items()),'Frozen v10 source/package changed'
write(ROOT/'QA/Additive_Source_QA.json',{'passed':True,'originalObjectsUnchanged':len(before),'addedObjects':added,'newMeshes':sum(o.type=='MESH' for o in sources),'frozenV10Files':frozen})
print(json.dumps({'status':'PASS','source':str(SOURCE),'addedObjects':len(added),'patchMeshes':sum(o.type=='MESH' for o in sources),'staticMeshes':report['staticMeshes']}))
