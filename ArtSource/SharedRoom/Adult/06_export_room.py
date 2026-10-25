"""Independent adult exports. Uses established project FBX axis convention."""
import bpy,json,math,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult');OUT=BASE/'UnityExport'
H={'__name__':'adult_export_helpers'}
exec(compile(Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood/34_export_full_room_unity.py').read_text(encoding='utf-8'),'helpers','exec'),H)
Scratch=H['Scratch'];transform=H['unity_transform'];xyz=H['xyz']
def bounds(objects,inv=None):
 inv=inv or Matrix.Identity(4);ps=[];dg=bpy.context.evaluated_depsgraph_get()
 for o in objects:
  if o.type!='MESH':continue
  e=o.evaluated_get(dg);m=e.to_mesh();ps.extend(inv@e.matrix_world@v.co for v in m.vertices);e.to_mesh_clear()
 if not ps:return None
 lo=[min(p[i] for p in ps) for i in (0,2,1)];hi=[max(p[i] for p in ps) for i in (0,2,1)]
 return {'minimumUnity':xyz(lo),'maximumUnity':xyz(hi),'centerUnity':xyz([(lo[i]+hi[i])/2 for i in range(3)]),'sizeUnity':xyz([hi[i]-lo[i] for i in range(3)])}
def material_record(m):
 d=H['material_record'](m);p=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None) if m.node_tree else None
 d['emissionColorLinear']=list(p.inputs['Emission Color'].default_value) if p else [0,0,0,1];d['emissionStrength']=float(p.inputs['Emission Strength'].default_value) if p else 0
 return d
def collision(o):return str(o.get('unity_collider','none')) if o.type=='MESH' else 'none'
def branch_record(scratch,src,parent,records):
 clone=scratch.clone(src,parent)
 records.append({'sourceName':src.name,'exportPath':H['relative_path'](clone,scratch.objects[0]),'type':src.type,'collider':collision(src)})
 for child in src.children:branch_record(scratch,child,clone,records)
 return clone
def run():
 s=bpy.context.scene;assert s.name=='MOL_AdultOffice';s.frame_set(1)
 revision=int(s.get('adult_room_version',2));roof_name=s.get('adult_roof_name','Adult_Ceiling')
 if revision>=5 and OUT.resolve()==(BASE/'UnityExport').resolve():
  raise RuntimeError('Revision5 exports must use 16_export_dimension_aligned.py; original UnityExport is frozen.')
 H['HELPERS']['enum_check']();OUT.mkdir(parents=True,exist_ok=True);(OUT/'Models').mkdir(exist_ok=True)
 for o in s.objects:o.hide_set(False)
 bpy.context.view_layer.update()
 moving=[o for o in s.objects if o.get('adult_motion')];pickups=[o for o in s.objects if o.get('adult_pickup')]
 excluded={o for r in moving+pickups for o in [r,*r.children_recursive]}|{o for o in s.objects if o.get('adult_export_exclude')}
 included={o for o in s.objects if o.type in {'MESH','EMPTY'} and o not in excluded}
 root=s.objects['MOL_AdultRoom_Root'];included.add(root)
 cached={o:bounds([o]) for o in included}
 layout={'schemaVersion':1,'revision':revision,'layoutRevision':s.get('adult_layout_revision','desks-against-side-walls'),'targetScene':'Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity','sourceBlend':bpy.data.filepath,'sourceScene':s.name,'unit':'meter',
 'coordinateNote':'Unity=(Blender x,z,y). FBX forward=-Z up=Y; retain FBX AssetRoot axis conversion. Use identity wrapper; do not manually swap vertices again.',
 'staticModel':'Models/AdultRoom_Static.fbx','materialsManifest':'Materials.json','animationManifest':'Furniture_Animations.json','bookPolicy':'material-only-preserve-original-mesh',
 'roofDefaultVisible':True,'optionalRoofSourceName':roof_name,'excludedExportPaths':[],
 'previewOnlySourceNames':sorted(o.name for o in s.objects if o.get('adult_export_exclude') and o.type in {'EMPTY','MESH'}),
 'objects':[],'pickups':[],'bookMaterials':{'_Room3D/BookProjector_Climb/Book':'ADULT_ProjectionBook_Climb','_Room3D/BookProjector_Islands/Book':'ADULT_ProjectionBook_Islands'},
 'dimensionsUnity':{'interiorWidth':16.8,'interiorDepth':14.15,'wallHeight':4.6,'floorVisualY':0,'mirrorWidth':6.72,'mirrorHeight':3.70},
 'existingFloorPolicy':'Keep original Floor BoxCollider top Y=0; disable only its visual renderer. New substrate is visual-only and top -0.02 under plank top 0.',
 'supportSurfaces':[{'id':'work_desk','topY':.96,'xMin':4.1,'xMax':7.85,'zMin':1.2,'zMax':2.85},{'id':'reading_desk','topY':.96,'xMin':-6.9,'xMax':-3.4,'zMin':1.2,'zMax':2.75}],
 'relocations':[
 {'rootPath':'_Room3D/BookProjector_Climb','oldPositionUnity':xyz((-5.4,1.46,1.8)),'positionUnity':xyz((-5.4,1.002,1.8)),'updateHomePosition':True,'support':'reading_desk'},
 {'rootPath':'_Room3D/BookProjector_Islands','oldPositionUnity':xyz((-3.9,1.46,1.8)),'positionUnity':xyz((-3.9,1.002,1.8)),'updateHomePosition':True,'support':'reading_desk','preserveChildLocalX':-.222},
 {'rootPath':'_Room3D/AdultSupplies/MousePickup','oldPositionUnity':xyz((4.9,1.5,1.9)),'positionUnity':xyz((4.9,1.04,1.9)),'updateHomePosition':True,'support':'work_desk'},
 {'rootPath':'_Room3D/AdultSupplies/WorkDocuments','oldPositionUnity':xyz((7,1.47,1.9)),'positionUnity':xyz((7,1.00,1.9)),'updateHomePosition':True,'support':'work_desk'},
 {'rootPath':'_Room3D/StudentSupplies/SuitcasePickup','oldPositionUnity':xyz((7,.45,.9)),'positionUnity':xyz((7,.45,.9)),'updateHomePosition':False,'support':'floor'}]}
 positions=json.loads(s['adult_functional_positions'])
 previous={}
 if revision>=3:
  previous_dir=s.get('adult_previous_revision_folder','Revision_BeforeTemplate')
  previous={r['rootPath']:r['positionUnity'] for r in json.loads((BASE/previous_dir/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))['relocations']}
 for rec,key in zip(layout['relocations'],['book_climb','book_islands','mouse','work_documents','suitcase']):
  rec['previousVersionPositionUnity']=previous.get(rec['rootPath'],rec['positionUnity']);rec['positionUnity']=positions[key];rec['updateHomePosition']=True
  rec['rotationPolicy']='preserve-original-root-rotation-and-scale'
 layout['supportSurfaces']=[]
 for sid,name in [('work_desk','Adult_WorkDesk_Top'),('work_return','Adult_WorkDesk_ReturnTop'),('reading_desk',s.get('adult_reading_top','Adult_ReadingDesk_Top'))]:
  b=cached[s.objects[name]];lo=b['minimumUnity'];hi=b['maximumUnity']
  layout['supportSurfaces'].append({'id':sid,'sourceName':name,'topY':hi['y'],'xMin':lo['x'],'xMax':hi['x'],'zMin':lo['z'],'zMax':hi['z']})
 if revision>=3:
  layout['dimensionsUnity']=json.loads(s['adult_dimensions'])
  layout['templateInheritance']={'sourceBlend':s['adult_template_source'],'report':s.get('adult_inheritance_report','Documentation/Verification/AdultTemplate_20261023/Template_Rebase_Report.json'),'retainedRoomMeshes':94,'exportedRoomMeshes':93,'mirrorSurfacePreviewOnly':True,'preserveMeshUvModifiersMaterials':True}
  layout['roomInteriorBoundsUnity']={'xMin':-6.56625,'xMax':5.66625,'zMin':-1.172,'zMax':8.6455,'floorY':0,'ceilingY':4.70925}
  layout['existingFloorPolicy']='Retain original Floor collider top Y=0, hide original Renderer. Template Floor_OakPlanks visual top Y=0; Floor_Substrate and Floor_Fascia visual only. Disable original greybox wall/desk colliders after verifying replacement.'
  layout['mirrorIntegration']={'preserveRoot':'_Room3D/FloorMirror','rootPositionUnity':xyz((0,0,8.4)),'rootScaleUnity':xyz((1.4,1,1)),'surfaceCenterUnity':xyz((0,2,8.4)),'width':6.72,'height':3.70,'preserveFunctionalSurfaceAndReferences':True,'disableOldVisualAndColliderNames':['MirrorFrame','Foot_Left','Foot_Right','BaseRail'],'replacementFrameSourceRoot':'Mirror_WallMount'}
  layout['playerStartProposal']={'root':'Explorer_Room','oldPositionUnity':xyz((0,.05,-2.25)),'positionUnity':xyz((0,.05,1)),'cameraPolicy':'Move with parent only; preserve camera parameters and references','reason':'Original start is outside unscaled template footprint; Unity coordinator validates floor and capsule clearance.'}
  layout['protectedRootPolicy']='Five original roots/IDs/scripts/collider dimensions/rotations/scales are preserved. Set target position and homePosition in Edit Mode before Play. Islands Book local X=-.222 remains unchanged.'
 if revision>=4:
  layout['cornerAdjustmentReport']='Documentation/Verification/AdultCorner_20261023/Corner_Adjustment_Report.json'
  layout['protectedRootPolicy']='Preserve five original roots, IDs, scripts, rotations and scales. Only positions/homePosition follow relocation records. Both book geometry and colliders stay untouched; Islands child local X=-.222. Suitcase visual is 1.2x, ground centered; retain original collider component and use its explicitly suggested new center/size.'
 scratch=Scratch(s)
 try:
  asset=scratch.empty('AssetRoot');copies={root:asset}
  for o in sorted(included-{root},key=lambda o:(H['source_depth'](o),o.name)):
   p=o.parent
   while p is not None and p not in copies:p=p.parent
   local=p.matrix_world.inverted()@o.matrix_world if p else o.matrix_world.copy()
   c=scratch.clone(o,copies.get(p,asset),local);copies[o]=c;c['source_object_name']=o.name
   layout['objects'].append({'sourceName':o.name,'exportName':c.name,'exportPath':H['relative_path'](c,asset),'type':o.type,'defaultVisible':True,'collider':collision(o),'boundsUnity':cached[o],**transform(o.matrix_world)})
  scratch.export(OUT/layout['staticModel'],False)
 finally:scratch.close()
 for src in sorted(pickups,key=lambda o:o.name):
  rec={'itemId':src['adult_pickup'],'rootPath':src['unity_original_root'],'sourceObject':src.name,'sourceRoot':'AssetRoot','model':'Models/Pickup_'+src['adult_pickup']+'.fbx','localBoundsUnity':bounds([src,*src.children_recursive],src.matrix_world.inverted()),**transform(src.matrix_world)}
  if revision>=4 and src['adult_pickup']=='suitcase':
   rec['visualResize']={'uniformFactor':1.2,'pivot':'floor beneath unchanged functional root','functionalRootScaleUnchanged':True,'oldBoxColliderCenterUnity':xyz((0,0,0)),'oldBoxColliderSizeUnity':xyz((1.2,.8,.7)),'suggestedBoxColliderCenterUnity':xyz((0,.04,0)),'suggestedBoxColliderSizeUnity':xyz((.505,.98,.354)),'colliderPolicy':'Preserve original collider identity and flags; fit resized visual with approximately 1cm side padding and 2cm top padding. Collider bottom remains world Y=0. Do not scale functional root. The old oversized collider reaches the newly moved office chair.'}
  scratch=Scratch(s)
  try:
   asset=scratch.empty('AssetRoot')
   for child in src.children:scratch.branch(child,asset)
   scratch.export(OUT/rec['model'],False)
  finally:scratch.close()
  layout['pickups'].append(rec)
 animation={'schemaVersion':1,'initialState':'closed','frameRate':24,'interactionAgeMask':4,'parts':[],'pairs':[{'pairId':'Adult_ArchivePair','members':['Adult_Archive_Door_Left','Adult_Archive_Door_Right'],'interaction':'one E press toggles both doors'}]}
 for src in sorted(moving,key=lambda o:o.name):
  axis=src['motion_axis'];axis='XYZ'.index(axis.upper()) if isinstance(axis,str) else int(axis)
  rotation=src['motion_kind']=='rotation';path='rotation_euler' if rotation else 'location';amount=float(src['motion_amount']);closed=src.matrix_world.copy()
  delta=Matrix.Rotation(amount,4,'XYZ'[axis]) if rotation else Matrix.Translation(Vector([amount if i==axis else 0 for i in range(3)]))
  opened=closed@delta
  rec={'id':src.name,'sourceObject':src.name,'model':'Models/'+src.name+'.fbx','sourceRoot':'AssetRoot','motionPath':'AssetRoot/Motion','openTake':src.name+'_Open','closeTake':src.name+'_Close','openFrames':[0,15],'closeFrames':[0,15],'exportedClipFramesZeroBased':[0,15],'sourceNlaOpenFrames':[1,16],'sourceNlaCloseFrames':[33,48],
   'durationSeconds':.625,'pairId':str(src.get('pair_id','')),'pairSide':str(src.get('pair_side','')),'interactionAgeMask':4,'initialState':'closed',
   'kind':'rotation' if rotation else 'translation','motionAxisBlender':'XYZ'[axis],'motionAmountBlender':amount,'closedTransformUnity':transform(closed),'openedTransformUnity':transform(opened),
   'rotationAxisUnity':xyz((0,1,0)) if rotation else None,'angleDegreesUnity':-math.degrees(amount) if rotation else 0,
   'travelUnity':xyz(((opened.translation-closed.translation)[i] if not rotation else 0 for i in (0,2,1))),
   'travelLocalUnity':xyz((amount if axis==0 and not rotation else 0,amount if axis==2 and not rotation else 0,amount if axis==1 and not rotation else 0)),
   'closedBoundsUnity':bounds([src,*src.children_recursive]),'labelZh':src.get('motion_label_zh','档案柜左门' if src.get('pair_side')=='left' else '档案柜右门'),'objects':[]}
  scratch=Scratch(s)
  try:
   asset=scratch.empty('AssetRoot');m=scratch.clone(src,asset,Matrix.Identity(4),'Motion')
   for child in src.children:branch_record(scratch,child,m,rec['objects'])
   anim=m.animation_data_create()
   for kind in ['Open','Close']:
    anim.action=None;m.location=(0,0,0);m.rotation_euler=(0,0,0)
    for frame in range(1,17):
     t=(frame-1)/15;smooth=t*t*(3-2*t);getattr(m,path)[axis]=amount*(smooth if kind=='Open' else 1-smooth);m.keyframe_insert(data_path=path,index=axis,frame=frame)
    action=anim.action;scratch.actions.append(action);action.name='__Export_'+src.name+'_'+kind
    for fc in H['HELPERS']['action_curves'](action):
     for key in fc.keyframe_points:key.interpolation='LINEAR'
    slot=anim.action_slot;anim.action=None;track=anim.nla_tracks.new();track.name=src.name+'_'+kind
    strip=track.strips.new(track.name,1 if kind=='Open' else 33,action);strip.action_slot=slot;strip.name=track.name;strip.blend_type='REPLACE';strip.extrapolation='NOTHING'
   scratch.scene.frame_end=48;scratch.export(OUT/rec['model'],True)
  finally:scratch.close()
  animation['parts'].append(rec)
 materials={m for o in s.objects if o.type=='MESH' for m in o.data.materials if m}
 for fname,data in [('Room_Layout.json',layout),('Furniture_Animations.json',animation),('Materials.json',{'materials':[material_record(m) for m in sorted(materials,key=lambda m:m.name)]})]:
  (OUT/fname).write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
 s.frame_set(1);bpy.context.view_layer.update()
 # Export complete geometry, then hide only the ceiling in Blender for inspection.
 s.objects[roof_name].hide_set(True)
 bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_AdultOffice.blend'))
 print(json.dumps({'staticObjects':len(layout['objects']),'staticMeshes':sum(o['type']=='MESH' for o in layout['objects']),'materials':len(materials),'movingParts':len(animation['parts']),'pickups':len(pickups),'folder':str(OUT)}))
if __name__=='__main__':run()
