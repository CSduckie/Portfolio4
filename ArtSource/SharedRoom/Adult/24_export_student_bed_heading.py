"""Only static geometry/layout change; revision 6 behavior remains authoritative."""
import bpy,json,shutil,hashlib
from pathlib import Path
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult');OLD=BASE/'BedReadingSwap_20261026'/'UnityExport';OUT=BASE/'BedOrientation_20261026'/'UnityExport'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run():
 s=bpy.context.scene;assert s.name=='MOL_AdultOffice' and s.get('adult_room_version')==7
 assert not OUT.exists(),'Existing delivery must not be overwritten.'
 protected={p.relative_to(OLD).as_posix():sha(p) for p in OLD.rglob('*') if p.is_file()};shutil.copytree(OLD,OUT)
 ns={'__name__':'export_helpers'};exec(compile((BASE/'06_export_room.py').read_text(encoding='utf-8'),'helpers','exec'),ns)
 H=ns['H'];Scratch=ns['Scratch'];bounds=ns['bounds'];transform=ns['transform']
 hidden={o.name:(o.hide_get(),o.hide_viewport) for o in s.objects}
 for o in s.objects:o.hide_viewport=False;o.hide_set(False)
 bpy.context.view_layer.update()
 branches=[o for o in s.objects if o.get('adult_motion') or o.get('adult_pickup')]
 excluded={o for r in branches for o in [r,*r.children_recursive]}|{o for o in s.objects if o.get('adult_export_exclude')}
 included={o for o in s.objects if o.type in {'MESH','EMPTY'} and o not in excluded};root=s.objects['MOL_AdultRoom_Root'];included.add(root)
 cached={o:bounds([o]) for o in included};layout=json.loads((OLD/'Room_Layout.json').read_text(encoding='utf-8'))
 layout['revision']=7;layout['layoutRevision']=s['adult_layout_revision'];layout['objects']=[]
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
 layout['previousRevisionChange']=layout.pop('currentRevisionChange')
 layout['previousRevisionChange']['report']='../../BedReadingSwap_20261026/Changes.json'
 layout['currentRevisionChange']={'baseRevision':6,'report':'../Changes.json','changedFiles':['Models/AdultRoom_Static.fbx','Room_Layout.json'],'sourceObjects':['Bed_Main','Adult_Slippers_Root'],'bedOrientation':'Matches Student Room: headboard north (+Unity Z), foot toward room (-Z), world yaw 0. Same source dimensions 2.53 x 3.70 m.','functionalPolicy':'All revision 6 functional root positions, rotations, scale, homePosition targets and references remain unchanged.'}
 (OUT/'Room_Layout.json').write_text(json.dumps(layout,ensure_ascii=False,indent=2),encoding='utf-8')
 unchanged=[p for p in protected if p not in ['Models/AdultRoom_Static.fbx','Room_Layout.json']]
 assert all(sha(OLD/p)==h for p,h in protected.items())
 assert all(sha(OUT/p)==protected[p] for p in unchanged)
 for name,(hv,hvp) in hidden.items():s.objects[name].hide_viewport=hvp;s.objects[name].hide_set(hv)
 report={'status':'PASS','staticNodes':len(layout['objects']),'staticMeshes':sum(r['type']=='MESH' for r in layout['objects']),'frozenRevision6':protected,'unchangedFiles':unchanged,'newFiles':{p.relative_to(OUT).as_posix():sha(p) for p in OUT.rglob('*') if p.is_file()}}
 (OUT.parent/'Export_QA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
 print(json.dumps({'status':'PASS','package':str(OUT),'unchangedFiles':len(unchanged),'staticNodes':len(layout['objects'])}))
