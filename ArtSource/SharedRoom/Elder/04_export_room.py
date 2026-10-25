"""Static Level04 art and normalized visuals for the original functional Bodies."""
import bpy,json,math,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder');OUT=BASE/'UnityExport'
H={'__name__':'elder_export_helpers'}
exec(compile((BASE.parent/'Adult/06_export_room.py').read_text(encoding='utf-8'),'export_helpers','exec'),H)
Scratch=H['Scratch'];bounds=H['bounds'];xyz=H['xyz'];transform=H['transform'];material_record=H['material_record'];E=H['H']

def normalized_visual(root,body_scale,outfile):
 swap=Matrix(((1,0,0),(0,0,1),(0,1,0)))
 normalization=Matrix.Diagonal(Vector([1/x for x in body_scale]))@swap
 vertices=[];normals=[];uv=[];materials=[];tris=[];degenerate=0;dg=bpy.context.evaluated_depsgraph_get()
 for o in [root,*root.children_recursive]:
  if o.type!='MESH':continue
  e=o.evaluated_get(dg);m=e.to_mesh();m.calc_loop_triangles()
  local=root.matrix_world.inverted()@e.matrix_world
  normal=(normalization@local.to_3x3()).inverted().transposed()
  for t in m.loop_triangles:
   pts=[normalization@(local@m.vertices[i].co) for i in t.vertices]
   if (pts[1]-pts[0]).cross(pts[2]-pts[0]).length_squared<1e-16:
    degenerate+=1;continue
   p=m.polygons[t.polygon_index];mat=o.data.materials[p.material_index]
   if mat not in materials:materials.append(mat);tris.append([])
   slot=materials.index(mat)
   for idx in (t.vertices[0],t.vertices[2],t.vertices[1]):
    v=normalization@(local@m.vertices[idx].co);n=(normal@p.normal).normalized()
    assert all(-.50005<=v[i]<=.50005 for i in range(3)),(o.name,list(v))
    v=Vector([max(-.5,min(.5,float(x))) for x in v])
    tris[slot].append(len(vertices));vertices.append(list(v));normals.append(list(n));uv.append([v.x+.5,v.z+.5])
  e.to_mesh_clear()
 data={'schema':'NormalizedUnityBodyMesh1','space':'Original Body local Unity XYZ, already normalized. No FBX conversion and no additional scale.',
       'name':root.name,'vertices':vertices,'normals':normals,'uv':uv,
       'submeshes':[{'materialName':m.name,'triangles':t} for m,t in zip(materials,tris)],
       'bounds':{'min':[min(v[i] for v in vertices) for i in range(3)],'max':[max(v[i] for v in vertices) for i in range(3)]},
       'expectedBodyLocalScale':body_scale,'expectedBodyLocalPosition':[0,0,0],'expectedBodyRotationIdentity':True,
       'preserveOriginalBodyComponentsAndVisualReference':True,'projectionProxyRequired':False,'zeroAreaSourceTrianglesOmitted':degenerate}
 (OUT/outfile).write_text(json.dumps(data,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
 return {'normalizedMesh':outfile,'triangles':len(vertices)//3,'normalizedBounds':data['bounds'],'expectedBodyLocalScale':body_scale}

def run():
 s=bpy.context.scene;assert s.name=='MOL_ElderBedroom';s.frame_set(1)
 for o in s.objects:o.hide_set(False)
 bpy.context.view_layer.update();(OUT/'Models').mkdir(parents=True,exist_ok=True)
 E['HELPERS']['enum_check']()
 functional=[s.objects[n] for n in ['Elder_Functional_BookAnnotations','Elder_Functional_InheritedBat']]
 excluded={o for r in functional for o in [r,*r.children_recursive]}|{o for o in s.objects if o.get('elder_export_exclude')}
 included={o for o in s.objects if o.type in {'MESH','EMPTY'} and o not in excluded}
 root=s.objects['MOL_ElderRoom_Root'];cached={o:bounds([o]) for o in included}
 layout={'schemaVersion':1,'revision':int(s.get('elder_room_revision',1)),'targetScene':'Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity','sourceBlend':str(BASE/'MirrorOfLife_ElderRoom.blend'),
 'unit':'metre','staticModel':'Models/ElderRoom_Static.fbx','materialsManifest':'Materials.json',
 'coordinateNote':'Unity=(final Blender x,z,y). Source template transformed by T(-.45,3.73675,-.015)*Rz90. FBX -Z forward/Y up. Retain AssetRoot conversion; identity wrapper.',
 'templateInheritance':{'file':str(BASE.parent/'Templates/MirrorOfLife_RoomTemplate.blend'),'retainedMeshes':94,'exportedMeshes':93,'report':s.get('elder_inheritance_report','Documentation/Verification/ElderRoom_20261024/Template_Inheritance.json')},
 'roomInteriorBoundsUnity':{'xMin':-6.56625,'xMax':5.66625,'zMin':-1.172,'zMax':8.6455,'floorY':0,'ceilingY':4.70925},
 'roofDefaultVisible':True,'optionalRoofSourceName':'Room_Roof_Optional',
 'existingFloorPolicy':'Retain original Floor collider top Y=0 and disable only its old visual. Imported Floor_OakPlanks/Substrate/Fascia visual-only; avoid duplicate floor collider.',
 'mirrorIntegration':{'preserveRoot':'_Room3D/FloorMirror','rootPositionUnity':xyz((0,0,8.4)),'rootScaleUnity':xyz((1.4,1,1)),'surfaceCenterUnity':xyz((0,2,8.4)),'surfaceSize':[6.72,3.70],'frameOuterSize':[7.14,4.00],'excludePreviewSurface':'Mirror_Surface','preserveSurfaceAndAllReferences':True},
 'previewOnlySourceNames':sorted(o.name for o in excluded),'objects':[],'functionalVisuals':[],
 'supportSurfaces':[],
 'protectedPolicy':'Preserve four roots, Body GO/MeshFilter/MeshRenderer/Transform identities, all scripts, IDs, colliders, root rotations/scales and references. Two Move homePositions move with roots. Clue/Cane homePosition stays unchanged. No Runtime/2D/camera/inheritance changes.',
 'projectionPolicy':'Both original .8 x .12 x .45 Cube Bodies retain mesh/TRS. Material-only change; no new projection proxy. Long projection=5m, Longer=6.25m. Preserve projectionScale/units/puzzle IDs.',
 'relocations':[],
 'playerStartProposal':{'path':'_Room3D/Explorer_Room','positionUnity':xyz((3.85,.05,3.70)),'reason':'Original spawn at Z=-2.25 is outside template front wall. Keep camera and controller parameters; face into room without changing child camera offsets.'},
 'clearances':[{'id':'mirror','xMin':-3.7,'xMax':3.7,'zMin':4.3,'zMax':8.3,'solidFurniture':False},{'id':'central_approach','xMin':-.8,'xMax':.8,'zMin':2.5,'zMax':8.3,'solidFurniture':False},{'id':'door_approach','xMin':3.7,'xMax':5.30,'zMin':3.0,'zMax':4.5,'solidFurniture':False}],
 'newInteractions':[],'retirementAudit':'Documentation/Verification/ElderRoom_20261024/Runtime_Layout_Audit.txt',
 'unityAcceptanceRequired':['Spawn/standing capsule and continuous route','First-hit E rays at four original roots','Four clue pages and inherited-bat equip/stow','Both block 5m/6.25m projections and enter/return/eject','No 2D, camera, tuning, level/inheritance or other scene changes']}
 if layout['revision']>=2:
  layout['revisionChanges']=json.loads(s['elder_revision_changes'])
  layout['templateInheritance']['authorizedTransformException']='The original 17 WritingDesk meshes retain mesh/UV/modifier/material data, with one user-authorized 1.20x horizontal desk-group transform; height unchanged. Chair_Desk translated +X.24m. Exact matrices and original comparison are recorded in the revision2 inheritance report.'
  layout['staticMobilityFurniture']={'reclinerRoot':'Elder_Recliner_Root','wheelchairRoot':'Elder_Wheelchair_Root','newSittingPushingOrEInteraction':False,'collisionPolicy':'Follow all per-object mesh declarations including wheelchair footrests and push handles.'}
 if layout['revision']>=3:
  layout['templateInheritance']['authorizedTransformException']=layout['templateInheritance']['authorizedTransformException'].replace('revision2 inheritance report','inheritance report referenced above; these transforms are unchanged from revision2')
  layout['staticMobilityFurniture']={'rockingChairRoot':'Elder_RockingChair_Root','wheelchairRoot':'Elder_Wheelchair_Root','newSittingPushingOrEInteraction':False,'collisionPolicy':'Follow per-object mesh declarations, including both curved rocking rails and all wheelchair footrests/push handles. Static decor; no rocking or pushing animation.'}
 if layout['revision']>=4:
  layout['computerCorner']={'root':'Elder_ComputerCorner_Root','wall':'Wall_West_Solid','deskPositionUnity':xyz((2.1,0,-.55)),'deskDimensionsMetres':{'width':2.25,'depth':.80,'height':.78},'chairPositionUnity':xyz((2.1,0,.65)),'screen':'Decorative only; no mirror-feed binding','newInteraction':False,'source':'Reused Student computer desk, monitor/peripherals and office chair; independent meshes/material assignments.'}
 if layout['revision']>=5:
  layout['computerCorner'].update(json.loads(s['elder_computer_layout']))
  layout['templateInheritance']['authorizedTransformException']+=' Revision5 relocates this enlarged white desk and chair to the front wall to free the Adult computer corner; exact rigid transform is recorded in the inheritance report.'
 layout['retireRendererAndColliderPaths']=['_Room3D/'+n for n in ['Wall_Front','Wall_Back','Wall_Left','Wall_Right','Desk_LinkedObjects','Desk_State','AgeAccent']]+['_Room3D/ElderSupplies/ElderProjectionDesk']+['_Room3D/FloorMirror/'+n for n in ['MirrorFrame','BaseRail','Foot_Left','Foot_Right']]+['_Room3D/FloorGuide_'+str(i) for i in range(5)]+['_Room3D/Dressing_Elder/MemoryBlock_'+str(i) for i in range(5)]
 layout['retireRendererOnlyPaths']=['_Room3D/'+n for n in ['Floor','AgeTitle','DeskLabel','StateLabel']]+['_Room3D/FloorMirror/MirrorLabel','_Room3D/ElderSupplies/ProjectionInstructions','_Room3D/ElderSupplies/ElderSuppliesLabel']
 layout['retirementPolicy']='Keep objects/references when practical; disable listed Renderer/Collider components only after imported replacement collision is verified. LabPresentation can reactivate Dressing_Elder and rewrite AgeTitle: leaf renderer/component retirement is necessary. Never retire PlacementPreview, ElderSupplies, actual mirror surface, or the four functional roots.'
 specs=[('ProjectionBlock_Long',(-5.85,.86,6.10),(-4.30,.05,6.10),'template_desk',True),('ProjectionBlock_Longer',(-5.85,.86,7.65),(-4.30,.05,7.65),'template_desk',True),('BookAnnotations',(4.95,.85,1.70),(3.15,.05,1.70),'clue_cabinet',False),('InheritedBat_WalkingSupport',(4.95,.395,2.75),(3.8,.05,2.7),'floor',False)]
 sizes={'ProjectionBlock_Long':(.8,.12,.45),'ProjectionBlock_Longer':(.8,.12,.45),'BookAnnotations':(.8,.1,.6),'InheritedBat_WalkingSupport':(.17,.75,.17)}
 for name,pos,stand,support,home in specs:
  if layout['revision']>=5:
   updated=json.loads(s['elder_functional_layout']).get(name)
   if updated:
    p=updated['positionUnity'];st=updated['standingRootUnity'];pos=(p['x'],p['y'],p['z']);stand=(st['x'],st['y'],st['z'])
  layout['relocations'].append({'rootPath':'_Room3D/ElderSupplies/'+name,'positionUnity':xyz(pos),'updateHomePosition':home,'homePositionPolicy':'same as position' if home else 'preserve original','support':support,'standingRootUnity':xyz(stand),'standingEyeUnity':xyz((stand[0],stand[1]+1.65,stand[2])),'aimUnity':xyz(pos),'preserveBoxColliderSize':xyz(sizes[name]),'preserveBodyScale':xyz(sizes[name]),'materialOnly':name.startswith('ProjectionBlock'),'materialName':'ELDER_'+name if name.startswith('ProjectionBlock') else None})
 for sid,parts in [('template_desk',[s.objects['WritingDesk_Top']]),('clue_cabinet',[s.objects['Elder_ClueCabinet'],*s.objects['Elder_ClueCabinet'].children_recursive])]:
  b=bounds(parts);lo=b['minimumUnity'];hi=b['maximumUnity'];layout['supportSurfaces'].append({'id':sid,'sourceName':parts[0].name,'topY':hi['y'],'xMin':lo['x'],'xMax':hi['x'],'zMin':lo['z'],'zMax':hi['z']})
 scratch=Scratch(s)
 try:
  asset=scratch.empty('AssetRoot');copies={root:asset}
  for o in sorted(included-{root},key=lambda o:(E['source_depth'](o),o.name)):
   p=o.parent
   while p is not None and p not in copies:p=p.parent
   local=p.matrix_world.inverted()@o.matrix_world if p else o.matrix_world.copy()
   c=scratch.clone(o,copies.get(p,asset),local);copies[o]=c
   layout['objects'].append({'sourceName':o.name,'exportName':c.name,'exportPath':E['relative_path'](c,asset),'type':o.type,'collider':o.get('unity_collider','none'),'defaultVisible':True,'boundsUnity':cached[o],**transform(o.matrix_world)})
  scratch.export(OUT/layout['staticModel'],False)
 finally:scratch.close()
 for src,key,scale in [(functional[0],'BookAnnotations',(.8,.10,.6)),(functional[1],'InheritedBat_WalkingSupport',(.17,.75,.17))]:
  rec={'sourceObject':src.name,'rootPath':'_Room3D/ElderSupplies/'+key,'bodyPath':'_Room3D/ElderSupplies/'+key+'/Body','worldBoundsUnity':bounds([src,*src.children_recursive]),'localBoundsUnity':bounds([src,*src.children_recursive],src.matrix_world.inverted()),'model':'Models/'+key+'.fbx'}
  rec.update(normalized_visual(src,scale,key+'_Mesh.json'))
  scratch=Scratch(s)
  try:
   asset=scratch.empty('AssetRoot')
   for child in src.children:scratch.branch(child,asset)
   scratch.export(OUT/rec['model'],False)
  finally:scratch.close()
  rec['integration']='Authoritative JSON is normalized original Body-local mesh. Replace mesh/material arrays on existing Body components, preserve LabInteractable.visual renderer reference and Body TRS. FBX is metre-scale visual reference only, do not insert under scaled Body.'
  layout['functionalVisuals'].append(rec)
 mats={m for o in s.objects if o.type=='MESH' for m in o.data.materials if m}
 for filename,data in [('Room_Layout.json',layout),('Materials.json',{'materials':[material_record(m) for m in sorted(mats,key=lambda m:m.name)]}),('Furniture_Animations.json',{'parts':[],'pairs':[],'policy':'No new furniture interactions in this Level04 visual-room delivery. Existing four functional roots retained.'})]:
  (OUT/filename).write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
 s.objects['Room_Roof_Optional'].hide_set(True);s.objects['Room_Roof_Optional'].hide_render=False
 bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ElderRoom.blend'))
 print(json.dumps({'objects':len(layout['objects']),'meshes':sum(o['type']=='MESH' for o in layout['objects']),'materials':len(mats),'functionalVisuals':[(r['sourceObject'],r['triangles']) for r in layout['functionalVisuals']]}))

if __name__=='__main__':run()

