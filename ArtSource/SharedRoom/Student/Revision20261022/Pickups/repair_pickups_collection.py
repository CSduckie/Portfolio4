"""Collection-membership-only repair, then actual libraries.load collection test."""
import bpy, json, hashlib
from pathlib import Path
OUT=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Revision20261022/Pickups')
FILE=OUT/'StudentPickupsRevision.blend'
SOURCE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Modules/StudentPickups.blend')
COLLECTION='Student_PickupRevision'
EXPECTED={'Visual_'+n for n in ('game_console','lighter','baseball_bat','suitcase','student_weight_1','student_weight_2','student_weight_3')}
source_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
bpy.ops.wm.open_mainfile(filepath=str(FILE))
roots=[bpy.data.objects[n] for n in sorted(EXPECTED)]
def signature():
    return {o.name:{'parent':o.parent.name if o.parent else None,'matrix':[list(r) for r in o.matrix_local],
        'vertices':[list(v.co) for v in o.data.vertices] if o.type=='MESH' else None,
        'polygons':[(list(p.vertices),p.material_index,p.use_smooth) for p in o.data.polygons] if o.type=='MESH' else None,
        'materials':[m.name if m else None for m in o.data.materials] if o.type=='MESH' else None}
        for root in roots for o in [root,*root.children_recursive]}
before=signature();collection=bpy.data.collections[COLLECTION];count_before=len(collection.all_objects)
wanted={o for r in roots for o in [r,*r.children_recursive]}
assert len(roots)==7 and all(o.type in {'EMPTY','MESH'} for o in wanted)
for obj in wanted:
    if obj.name not in collection.objects:collection.objects.link(obj)
assert set(collection.all_objects)==wanted
assert before==signature()
bpy.ops.wm.save_as_mainfile(filepath=str(FILE))
saved_hash=hashlib.sha256(FILE.read_bytes()).hexdigest()
manifest=json.loads((OUT/'StudentPickupsRevision_Manifest.json').read_text(encoding='utf-8'))
manifest.update(collection=COLLECTION,appendCollection=COLLECTION,collectionRootCount=7,
    collectionObjectCount=len(wanted),blendSHA256=saved_hash)
(OUT/'StudentPickupsRevision_Manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')

# Fresh background scene mimics the actual parent integration entry point.
bpy.ops.wm.read_factory_settings(use_empty=True)
with bpy.data.libraries.load(str(FILE),link=False) as (available,loaded):
    assert COLLECTION in available.collections
    loaded.collections=[COLLECTION]
appended=loaded.collections[0];assert appended is not None
bpy.context.scene.collection.children.link(appended)
loaded_roots=[o for o in appended.all_objects if o.name in EXPECTED]
assert {o.name for o in loaded_roots}==EXPECTED
assert len(appended.all_objects)==len(wanted)==59
assert sum(o.type=='MESH' for o in appended.all_objects)==52
assert all(o.type in {'EMPTY','MESH'} for o in appended.all_objects)
assert all(r.parent is None for r in loaded_roots)
assert all(o.parent==r for r in loaded_roots for o in r.children_recursive)
roots=loaded_roots
assert before==signature(),'Actual collection append changed visual content'
assert source_hash==hashlib.sha256(SOURCE.read_bytes()).hexdigest()
report={'collection':COLLECTION,'objectsBeforeRepair':count_before,'objectsAfterRepair':len(appended.all_objects),
    'rootCount':len(loaded_roots),'meshCount':52,'roots':sorted(EXPECTED),'geometryAndTransformsUnchanged':True,
    'actualLibrariesLoadCollectionPass':True,'factoryEmptySceneAppendTest':True,'camerasLightsPresent':False,
    'sourceModuleUnchanged':True,'sourceModuleSHA256':source_hash,'savedBlendSHA256':saved_hash}
(OUT/'CollectionAppend_Verification.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report,indent=2))
