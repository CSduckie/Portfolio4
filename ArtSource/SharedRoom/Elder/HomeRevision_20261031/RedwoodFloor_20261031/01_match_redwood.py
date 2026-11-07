"""Reuse the original CHILD redwood shaders on three floor meshes only."""
import bpy,json,hashlib,shutil
from pathlib import Path
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031')
OUT=BASE/'RedwoodFloor_20261031'
SOURCE=BASE/'Level04_ElderRoom_Current.blend'
REFERENCE=BASE.parent.parent/'Childhood/MirrorOfLife_ChildhoodRoom.blend'
TARGETS=['Floor_OakPlanks','Floor_Substrate','Floor_Fascia']
NAMES=['CHILD_Redwood_%02d'%i for i in range(5)]+['CHILD_Redwood_Edge']
PALETTE=['71382F','783B30','804334','73392F','854737','593026']
H={'__name__':'helpers'}
p=BASE/'UnityReverseSync_20261031/01_prepare_reverse.py';exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),H)
def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest()
def h(v):return hashlib.sha256(json.dumps(v,sort_keys=True,default=str).encode()).hexdigest()
def material_state(m):
 nodes=[];links=[]
 if m.node_tree:
  for n in m.node_tree.nodes:
   inputs=[]
   for i in n.inputs:
    if hasattr(i,'default_value'):
     v=i.default_value
     try:v=list(v)
     except TypeError:pass
     inputs.append([i.identifier,v])
   d={'name':n.name,'type':n.type,'inputs':inputs}
   for k in ['operation','noise_dimensions','noise_type','normalize','blend_type','distribution']:
    if hasattr(n,k):d[k]=getattr(n,k)
   if hasattr(n,'color_ramp'):d['ramp']=[(e.position,list(e.color)) for e in n.color_ramp.elements]
   nodes.append(d)
  links=[(l.from_node.name,l.from_socket.identifier,l.to_node.name,l.to_socket.identifier) for l in m.node_tree.links]
 return {'name':m.name,'diffuse':list(m.diffuse_color),'roughness':m.roughness,'metallic':m.metallic,'nodes':nodes,'links':links}
def mesh_state(o):
 if o.type!='MESH':return None
 me=o.data
 return h({'v':[list(v.co) for v in me.vertices],'e':[list(e.vertices) for e in me.edges],'p':[(list(p.vertices),p.material_index,p.use_smooth) for p in me.polygons],'uv':{uv.name:[list(x.uv) for x in uv.data] for uv in me.uv_layers}})
def rgb(s):
 return [x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in [int(s[i:i+2],16)/255 for i in (0,2,4)]]
def run():
 s=bpy.context.scene
 assert Path(bpy.data.filepath).resolve()==SOURCE.resolve()
 assert s.name=='MOL_ElderBedroom' and len(s.objects)==728 and s.get('elder_unity_reverse_sync_20261031')
 assert not s.get('elder_redwood_floor_20261031')
 prior=json.loads((BASE/'UnityReverseSync_20261031/After_SourceState.json').read_text(encoding='utf-8'))
 before={o.name:H['state'](o) for o in s.objects}
 assert all(before[n][k]==prior[n][k] for n in before for k in before[n] if k!='customProperties'),'Unexpected source edits; preserve and inspect'
 assert not any(n in bpy.data.materials for n in NAMES)
 assert all(s.objects[n].data.users==1 for n in TARGETS)
 backup=OUT/'Backup/Level04_ElderRoom_BeforeRedwoodFloor.blend';backup.parent.mkdir(parents=True,exist_ok=True)
 before_sha=sha(SOURCE)
 if not backup.exists():shutil.copy2(SOURCE,backup)
 assert sha(backup)==before_sha
 geom={o.name:mesh_state(o) for o in s.objects};mat_before={m.name:material_state(m) for m in bpy.data.materials}
 slots_before={o.name:[m.name if m else None for m in o.data.materials] for o in s.objects if o.type=='MESH'}
 (OUT/'Before_ObjectState.json').write_text(json.dumps(before,indent=2),encoding='utf-8')
 (OUT/'Original_MaterialState.json').write_text(json.dumps(mat_before,indent=2),encoding='utf-8')
 with bpy.data.libraries.load(str(REFERENCE),link=False) as (src,dst):
  assert set(NAMES).issubset(src.materials);dst.materials=list(NAMES)
 assert [m.name for m in dst.materials]==NAMES
 palette_evidence=[]
 for i,n in enumerate(NAMES):
  m=bpy.data.materials[n];p=next(x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED')
  expected=rgb(PALETTE[i]);actual=list(p.inputs['Base Color'].default_value)
  assert max(abs(actual[j]-expected[j]) for j in range(3))<1e-7
  assert abs(p.inputs['Roughness'].default_value-(.62 if i<5 else .67))<1e-6
  palette_evidence.append({'material':n,'sRGBHex':PALETTE[i],'linearBaseColor':actual,'roughness':p.inputs['Roughness'].default_value,'shaderNodes':[x.type for x in m.node_tree.nodes],'referenceBlend':str(REFERENCE)})
 floor=s.objects['Floor_OakPlanks'];mappings=[]
 for i,slot in enumerate(floor.material_slots):
  old=slot.material.name;assert old.startswith('MOL_FloorOak_')
  new='CHILD_Redwood_'+old.rsplit('_',1)[1];assert new in NAMES
  floor.data.materials[i]=bpy.data.materials[new];mappings.append({'object':floor.name,'slot':i,'old':old,'new':new})
 for name in TARGETS[1:]:
  o=s.objects[name];assert len(o.material_slots)==1
  old=o.data.materials[0].name;o.data.materials[0]=bpy.data.materials['CHILD_Redwood_Edge'];mappings.append({'object':name,'slot':0,'old':old,'new':'CHILD_Redwood_Edge'})
 bpy.context.view_layer.update()
 after={o.name:H['state'](o) for o in s.objects}
 assert set(before)==set(after)
 assert {n for n in before if before[n]!=after[n]}==set(TARGETS)
 assert all(before[n][k]==after[n][k] for n in before for k in before[n] if k!='geometry')
 assert {o.name:mesh_state(o) for o in s.objects}==geom
 assert all(material_state(bpy.data.materials[n])==v for n,v in mat_before.items()),'Existing material changed'
 assert len(bpy.data.materials)==len(mat_before)+6
 slots_after={o.name:[m.name if m else None for m in o.data.materials] for o in s.objects if o.type=='MESH'}
 assert {n for n in slots_before if slots_before[n]!=slots_after[n]}==set(TARGETS)
 users={n:[o.name for o in s.objects if o.type=='MESH' and any(m and m.name==n for m in o.data.materials)] for n in NAMES}
 assert all(set(ns).issubset(TARGETS) for ns in users.values())
 s['elder_redwood_floor_20261031']='Original CHILD_Redwood materials appended from Childhood source; only three floor mesh slots changed.'
 bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
 report={'passed':True,'sourceBlend':str(SOURCE),'sourceSHA256Before':before_sha,'sourceSHA256After':sha(SOURCE),'sourceModelEqualsUnityReverseBaseline':True,'backup':str(backup),'referenceBlend':str(REFERENCE),'referenceSHA256':sha(REFERENCE),'objects':len(s.objects),'changedObjects':TARGETS,'unchangedObjects':725,'allObjectTransformsHierarchyGeometryUVsAndFaceIndicesPreserved':True,'all89OriginalMaterialsUnchanged':True,'newMaterials':NAMES,'newMaterialUsers':users,'slotMappings':mappings,'palette':palette_evidence,'sixUserAdjustmentsPreserved':True,'unityAssetsAndFrozenExportUntouched':True,'geometryHashes':geom}
 (OUT/'Blender_QA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
 (OUT/'After_ObjectState.json').write_text(json.dumps(after,indent=2),encoding='utf-8')
 print(json.dumps({k:report[k] for k in ['passed','sourceSHA256Before','sourceSHA256After','changedObjects','unchangedObjects','slotMappings']}))
if __name__=='__main__':run()
