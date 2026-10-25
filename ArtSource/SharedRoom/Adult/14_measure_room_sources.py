"""Read-only source measurement in a separate background Blender process."""
import bpy,json,hashlib,math
from pathlib import Path
from mathutils import Matrix,Vector,kdtree
ROOT=Path('E:/Portfolio4');BASE=ROOT/'ArtSource/SharedRoom'
OUT=ROOT/'Documentation/Verification/AdultDimensionAudit_20261024';OUT.mkdir(parents=True,exist_ok=True)
SOURCES={
 'Template':BASE/'Templates/MirrorOfLife_RoomTemplate.blend',
 'Level01_Childhood':BASE/'Childhood/MirrorOfLife_ChildhoodRoom.blend',
 'Level02_Student':BASE/'Student/MirrorOfLife_StudentRoom.blend',
 'Level03_Adult':BASE/'Adult/MirrorOfLife_AdultOffice.blend',
}
M=Matrix.Translation((-.45,3.73675,-.015))@Matrix.Rotation(math.pi/2,4,'Z')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def bound(points):
 if not points:return None
 lo=[min(v[i] for v in points) for i in range(3)];hi=[max(v[i] for v in points) for i in range(3)]
 return {'minimumBlender':lo,'maximumBlender':hi,'sizeBlender':[b-a for a,b in zip(lo,hi)]}
def architectural(name):
 return name.startswith(('Wall_','Dado_','Skirting_','Cornice_','Floor_','Window_','Door_','Mirror_')) or name=='Room_Roof_Optional'
start_hash={label:sha(p) for label,p in SOURCES.items()};records={};point_sets={}
live_original_scene=bpy.context.scene
live_read=bool(globals().get('LIVE_READ',False))
for label,path in SOURCES.items():
 if live_read:
  old_objects=set(bpy.data.objects);old_scenes=set(bpy.data.scenes)
  with bpy.data.libraries.load(str(path),link=False) as (src,dst):dst.scenes=list(src.scenes)
  s=max([sc for sc in dst.scenes if sc],key=lambda sc:len(sc.objects))
 else:
  bpy.ops.wm.open_mainfile(filepath=str(path),load_ui=False)
  s=max(bpy.data.scenes,key=lambda sc:len(sc.objects))
 if bpy.context.window:
  bpy.context.window.scene=s;bpy.context.window.view_layer=s.view_layers[0]
 original_visibility={o.name:(o.hide_render,o.hide_get(),o.hide_viewport) for o in s.objects}
 def expose(layer):
  layer.exclude=False;layer.hide_viewport=False;layer.collection.hide_viewport=False
  for child in layer.children:expose(child)
 expose(bpy.context.view_layer.layer_collection)
 for o in s.objects:o.hide_viewport=False;o.hide_set(False)
 s.frame_set(1);bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
 objects=[];points_by_name={}
 for o in s.objects:
  canonical=str(o.get('template_source_object',o.name))
  if o.type!='MESH' or not architectural(canonical):continue
  e=o.evaluated_get(dg);mesh=e.to_mesh();points=[e.matrix_world@v.co for v in mesh.vertices];e.to_mesh_clear()
  points_by_name[canonical]=points
  objects.append({'name':o.name,'canonicalName':canonical,'parent':o.parent.name if o.parent else None,
    'worldMatrixBlender':[list(r) for r in o.matrix_world],'bounds':bound(points),'evaluatedVertices':len(points),
    'meshVertices':len(o.data.vertices),'meshPolygons':len(o.data.polygons),
    'rawGeometrySHA256':hashlib.sha256(json.dumps({'vertices':[list(v.co) for v in o.data.vertices],'faces':[list(p.vertices) for p in o.data.polygons]},separators=(',',':')).encode()).hexdigest(),
    'hideRender':original_visibility[o.name][0],'hideViewport':original_visibility[o.name][1]})
 record={'path':str(path),'sourceSHA256':start_hash[label],'scene':s.name,'objectCount':len(s.objects),
  'unitScaleLength':s.unit_settings.scale_length,'architecture':objects,
  'sceneDimensionMetadata':{k:str(v) for k,v in s.items() if 'dimension' in k or 'mirror' in k or 'template' in k},
  'retainedFeatures':{n:(n in s.objects) for n in ['Adult_Slippers_Root','Preview_ProjectionBook_Climb','Preview_ProjectionBook_Islands','Adult_WorkDesk_Root']}}
 for group,prefix in [('walls','Wall_'),('floor','Floor_'),('door','Door_'),('window','Window_'),('mirror','Mirror_')]:
  record[group+'Bounds']=bound([p for name,ps in points_by_name.items() if name.startswith(prefix) for p in ps])
 if 'Room_Roof_Optional' in points_by_name:record['roofBounds']=bound(points_by_name['Room_Roof_Optional'])
 records[label]=record;point_sets[label]=points_by_name
 print(label,len(objects),'architecture objects',flush=True)
 if live_read:
  bpy.context.window.scene=live_original_scene
  for obj in list(set(bpy.data.objects)-old_objects):bpy.data.objects.remove(obj,do_unlink=True)
  for scene in list(set(bpy.data.scenes)-old_scenes):bpy.data.scenes.remove(scene)
def max_distance(a,b):
 if not a or not b:return None
 tree=kdtree.KDTree(len(b))
 for i,p in enumerate(b):tree.insert(p,i)
 tree.balance();return max(tree.find(p)[2] for p in a)
comparisons={}
for label in SOURCES:
 if label=='Template':continue
 target=point_sets[label];items=[]
 for name,pts in point_sets['Template'].items():
  if name not in target:
   items.append({'name':name,'missing':True});continue
  expected=[M@p for p in pts] if label=='Level03_Adult' else pts
  actual=target[name]
  error=max(max_distance(expected,actual),max_distance(actual,expected))
  items.append({'name':name,'symmetricVertexDistanceMetres':error,'sameVertexCount':len(expected)==len(actual),'expectedBounds':bound(expected),'actualBounds':bound(actual)})
 comparisons[label]={'comparisonTransformBlender':[list(r) for r in M] if label=='Level03_Adult' else 'identity','objects':items,'maximumVertexDistanceMetres':max((i.get('symmetricVertexDistanceMetres',0) for i in items),default=0),'missing':[i['name'] for i in items if i.get('missing')]}
finish_hash={label:sha(p) for label,p in SOURCES.items()}
report={'scope':'Fresh evaluated Blender mesh vertices from four current saved sources; background read only, no source saving or Unity operation. Blender XYZ = horizontal X, depth Y, vertical Z.',
 'sourceFilesUnchanged':start_hash==finish_hash,'inputsSHA256':start_hash,'sources':records,'templateComparisons':comparisons,
 'adultFromTemplateBlender':[list(r) for r in M],
 'adultFromTemplateUnity':'(-oldZ - .45, oldY - .015, oldX + 3.73675)'}
assert start_hash==finish_hash
(OUT/'Source_Dimensions.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'sourcesUnchanged':True,'comparisons':{k:{'maxDistance':v['maximumVertexDistanceMetres'],'missing':v['missing']} for k,v in comparisons.items()}}),flush=True)
