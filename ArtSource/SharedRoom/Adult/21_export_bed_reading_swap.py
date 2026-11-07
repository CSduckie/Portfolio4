"""Incremental revision 6 package, preserving all frozen revision 5 files."""
import bpy,json,shutil,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult');OUT=BASE/'BedReadingSwap_20261026'/'UnityExport';OLD=BASE/'DimensionAlignedExport'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def clarify_migration(layout):
 layout['coordinateMigration']['appliesOnlyFromRevision']=4
 layout['coordinateMigration']['alreadyAppliedInRevision']=5
 layout['coordinateMigration']['applyAgainToCanonicalScene']=False
 layout['integrationBaselinePolicy']='Inspect live scene first. Revision 4 requires the historical canonical migration plus the final revision 6 book positions. Revision 5 requires only the furniture update and both BookProjector worldZ -=9.38. Never rotate the canonical scene again.'
 for row in layout['relocations']:
  if 'worldYawDeltaDegreesUnity' in row:row['worldYawDeltaDegreesOnlyFromRevision4']=row.pop('worldYawDeltaDegreesUnity')
 mi=layout['mirrorIntegration']
 if 'rootRotationDeltaUnityDegrees' in mi:mi['rootRotationDeltaUnityDegreesOnlyFromRevision4']=mi.pop('rootRotationDeltaUnityDegrees')
 mi['rotationPolicy']='Revision 4 only: apply the historical canonical yaw(+90deg) and translation once. Revision 5/6: mirror is unchanged; preserve current pose, scale, geometry and all references.'
 return layout
def run():
 s=bpy.context.scene;assert s.name=='MOL_AdultOffice' and s.get('adult_room_version')==6
 assert not (OUT.parent/'Export_QA.json').exists(),'Package already verified; do not overwrite a delivery.'
 protected={p.relative_to(OLD).as_posix():sha(p) for p in OLD.rglob('*') if p.is_file()}
 shutil.copytree(OLD,OUT,dirs_exist_ok=True)
 ns={'__name__':'swap_export_helper'};exec(compile((BASE/'06_export_room.py').read_text(encoding='utf-8'),'helpers','exec'),ns)
 H=ns['H'];Scratch=ns['Scratch'];bounds=ns['bounds'];transform=ns['transform']
 hidden={o.name:(o.hide_get(),o.hide_viewport) for o in s.objects}
 for o in s.objects:o.hide_viewport=False;o.hide_set(False)
 bpy.context.view_layer.update()
 moving=[o for o in s.objects if o.get('adult_motion')];pickups=[o for o in s.objects if o.get('adult_pickup')]
 excluded={o for r in moving+pickups for o in [r,*r.children_recursive]}|{o for o in s.objects if o.get('adult_export_exclude')}
 included={o for o in s.objects if o.type in {'MESH','EMPTY'} and o not in excluded}
 root=s.objects['MOL_AdultRoom_Root'];included.add(root)
 cached={o:bounds([o]) for o in included};layout=json.loads((OLD/'Room_Layout.json').read_text(encoding='utf-8'))
 layout['revision']=6;layout['layoutRevision']=s['adult_layout_revision'];layout['objects']=[];layout['sourceBlend']=bpy.data.filepath
 scratch=Scratch(s)
 try:
  asset=scratch.empty('AssetRoot');copies={root:asset}
  for o in sorted(included-{root},key=lambda o:(H['source_depth'](o),o.name)):
   p=o.parent
   while p is not None and p not in copies:p=p.parent
   local=p.matrix_world.inverted()@o.matrix_world if p else o.matrix_world.copy()
   c=scratch.clone(o,copies.get(p,asset),local);copies[o]=c;c['source_object_name']=o.name
   layout['objects'].append({'sourceName':o.name,'exportName':c.name,'exportPath':H['relative_path'](c,asset),'type':o.type,'defaultVisible':True,'collider':ns['collision'](o),'boundsUnity':cached[o],**transform(o.matrix_world)})
  scratch.export(OUT/layout['staticModel'],False)
 finally:scratch.close()
 positions=json.loads(s['adult_functional_positions'])
 for row,key in zip(layout['relocations'],['book_climb','book_islands','mouse','work_documents','suitcase']):
  row['previousCanonicalPositionUnity']=row['positionUnity'];row['positionUnity']=positions[key]
  row['incrementalDeltaFromRevision5Unity']={'x':0,'y':0,'z':-9.38 if key.startswith('book_') else 0}
  row['rotationPolicy']='From revision 5 retain rotation/scale. From the old revision 4 first perform the existing template-coordinate migration exactly once; then apply this revision 6 position.'
 for surf in layout['supportSurfaces']:
  b=cached[s.objects[surf['sourceName']]];lo=b['minimumUnity'];hi=b['maximumUnity']
  surf.update({'topY':hi['y'],'xMin':lo['x'],'xMax':hi['x'],'zMin':lo['z'],'zMax':hi['z']})
 layout['notebookPatch']['manifest']='../../NotebookPatch/Notebook_Manifest.json'
 layout['currentRevisionChange']={'report':'../Changes.json','basePackage':'../../DimensionAlignedExport','changedFiles':['Models/AdultRoom_Static.fbx','Room_Layout.json'],'bedTranslationUnity':[0,0,9.38],'readingSetTranslationUnity':[0,0,-9.38],'slippersTranslationUnity':[0,0,6.04],'pictureLocalLeanDegrees':-12,'functionalNote':'Move both original BookProjector roots and their homePosition to relocation positions. Keep original Book/ProjectionShape local matrices, IDs, collider and notebook normalized mesh. 2D unchanged.'}
 clarify_migration(layout)
 (OUT/'Room_Layout.json').write_text(json.dumps(layout,ensure_ascii=False,indent=2),encoding='utf-8')
 assert all(sha(OLD/p)==h for p,h in protected.items())
 unchanged=[p for p,h in protected.items() if p not in ('Models/AdultRoom_Static.fbx','Room_Layout.json')]
 assert all(sha(OUT/p)==protected[p] for p in unchanged)
 for name,(hv,hvp) in hidden.items():s.objects[name].hide_viewport=hvp;s.objects[name].hide_set(hv)
 bpy.context.view_layer.update()
 report={'status':'PASS','staticNodes':len(layout['objects']),'staticMeshes':sum(x['type']=='MESH' for x in layout['objects']),'previousPackageUnchanged':protected,'copiedUnchangedFiles':unchanged,'newFiles':{str(p.relative_to(OUT)):sha(p) for p in OUT.rglob('*') if p.is_file()}}
 (OUT.parent/'Export_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
 print(json.dumps({'status':'PASS','folder':str(OUT),'staticNodes':len(layout['objects']),'unchangedFiles':len(unchanged)}))
