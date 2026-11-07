import bpy,json,shutil
from pathlib import Path
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/LifeDetails_20261029');OUT=BASE/'UnityExport'
H={'__name__':'elder_life_export_helpers'}
p=BASE.parent.parent/'Adult/06_export_room.py';exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),H)
def run():
 s=bpy.context.scene;assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==7
 assert Path(bpy.data.filepath).resolve()==(BASE/'Level04_ElderRoom_Current.blend').resolve()
 (OUT/'Models').mkdir(parents=True,exist_ok=True)
 roots=[s.objects['Elder_LifeDetails_Root']];included={o for r in roots for o in [r,*r.children_recursive]}
 rows=[];cached={o:H['bounds']([o]) for o in included};scratch=H['Scratch'](s)
 try:
  asset=scratch.empty('AssetRoot');copies={}
  for o in sorted(included,key=lambda o:(H['H']['source_depth'](o),o.name)):
   p=o.parent if o.parent in included else None
   local=p.matrix_world.inverted()@o.matrix_world if p else o.matrix_world.copy()
   c=scratch.clone(o,copies.get(p,asset),local);copies[o]=c
   used={p.material_index for p in o.data.polygons} if o.type=='MESH' else set()
   rows.append({'sourceName':o.name,'exportPath':H['H']['relative_path'](c,asset),'type':o.type,'collider':'none','boundsUnity':cached[o],'materialSlots':[m.name for i,m in enumerate(o.data.materials) if m and i in used] if o.type=='MESH' else []})
  scratch.export(OUT/'Models/ElderRoom_LifeDetails.fbx',False)
 finally:scratch.close()
 mats={m for o in included if o.type=='MESH' for m in o.data.materials if m}
 layout={'schemaVersion':1,'revision':7,'sourceBlend':bpy.data.filepath,'targetScene':'Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity','additive':True,'existingObjectsChanged':[],'coordinateNote':'Unity=(Blender x,z,y). Additive model already canonical. Identity wrapper under _Room3D/_ElderRoom_Model.','staticModel':'Models/ElderRoom_LifeDetails.fbx','objects':rows}
 (OUT/'Room_Layout.json').write_text(json.dumps(layout,ensure_ascii=False,indent=2),encoding='utf-8')
 (OUT/'Materials.json').write_text(json.dumps({'materials':[H['material_record'](m) for m in sorted(mats,key=lambda m:m.name)]},indent=2),encoding='utf-8')
 print(json.dumps({'meshes':sum(o.type=='MESH' for o in included),'materials':len(mats),'export':str(OUT)}))
if __name__=='__main__':run()
