import bpy,json
from pathlib import Path
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031');OUT=BASE/'UnityExport'
H={'__name__':'elder_revision_export'}
p=BASE.parent.parent/'Adult/06_export_room.py';exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),H)
def run():
 s=bpy.context.scene;assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==8
 (OUT/'Models').mkdir(parents=True,exist_ok=True)
 s.frame_set(1);bpy.context.view_layer.update()
 functional=[s.objects[n] for n in ('Elder_Functional_BookAnnotations','Elder_Functional_InheritedBat')]
 excluded={o for root in functional for o in [root,*root.children_recursive]}|{o for o in s.objects if o.get('elder_export_exclude')}
 included={o for o in s.objects if o.type in ('EMPTY','MESH') and o not in excluded}
 root=s.objects['MOL_ElderRoom_Root'];rows=[];cached={o:H['bounds']([o]) for o in included};scratch=H['Scratch'](s)
 try:
  asset=scratch.empty('AssetRoot');copies={root:asset}
  for o in sorted(included-{root},key=lambda o:(H['H']['source_depth'](o),o.name)):
   parent=o.parent
   while parent is not None and parent not in copies:parent=parent.parent
   local=parent.matrix_world.inverted()@o.matrix_world if parent else o.matrix_world.copy()
   c=scratch.clone(o,copies.get(parent,asset),local);copies[o]=c
   used={p.material_index for p in o.data.polygons} if o.type=='MESH' else set()
   rows.append({'sourceName':o.name,'exportPath':H['H']['relative_path'](c,asset),'type':o.type,'collider':o.get('unity_collider','none') if o.type=='MESH' else 'none','boundsUnity':cached[o],'materialSlots':[m.name for i,m in enumerate(o.data.materials) if m and i in used] if o.type=='MESH' else []})
  scratch.export(OUT/'Models/ElderRoom_Static.fbx',False)
 finally:scratch.close()
 # Isolated replacement visual for the existing inherited item Body.
 cane=s.objects['ELDERHOME_WalkingCane'];dg=bpy.context.evaluated_depsgraph_get();ev=cane.evaluated_get(dg);me=ev.to_mesh();me.calc_loop_triangles()
 verts=[];subs={};normal=[]
 for tri in me.loop_triangles:
  mat=me.materials[tri.material_index].name;ix=[]
  for vi in tri.vertices:
   v=cane.matrix_world@me.vertices[vi].co;ix.append(len(verts));verts.append([float(v.x),float(v.z),float(v.y)])
  # Swapping Blender Y/Z reflects handedness; reverse winding for Unity.
  subs.setdefault(mat,[]).extend([ix[0],ix[2],ix[1]])
 ev.to_mesh_clear()
 caneData={'vertices':verts,'submeshes':[{'material':name,'triangles':v} for name,v in subs.items()],'coordinateSpace':'Unity world; transform using actual Body.worldToLocalMatrix','rootPath':'_Room3D/ElderSupplies/InheritedBat_WalkingSupport','preserveRootTRS':True,'preserveBodyTRS':True,'itemId':'baseball_bat','adaptOriginalRootCollider':True,'colliderPaddingMetres':.006,'boundsUnity':H['bounds']([cane])}
 (OUT/'Cane_WorldMesh.json').write_text(json.dumps(caneData,separators=(',',':')),encoding='utf-8')
 allMats={m for o in included|{cane} if o.type=='MESH' for m in o.data.materials if m}
 layout={'schemaVersion':1,'revision':8,'sourceBlend':bpy.data.filepath,'targetScene':'Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity','fullStaticRoom':True,'coordinateNote':'Canonical room, Unity=(Blender x,z,y), keep outer wrapper identity; do not apply historic D again.','staticModel':'Models/ElderRoom_Static.fbx','objects':rows,'caneVisual':'Cane_WorldMesh.json','protectedProjectionSupportTopY':.815,'mirrorWidth':6.72,'mirrorHeight':3.70,'roofDefaultVisible':True}
 (OUT/'Room_Layout.json').write_text(json.dumps(layout,ensure_ascii=False,indent=2),encoding='utf-8')
 (OUT/'Materials.json').write_text(json.dumps({'materials':[H['material_record'](m) for m in sorted(allMats,key=lambda m:m.name)]},indent=2),encoding='utf-8')
 print(json.dumps({'objects':len(rows),'meshes':sum(o['type']=='MESH' for o in rows),'materials':len(allMats),'colliders':{k:sum(o['collider']==k for o in rows) for k in ('mesh','box','none')},'caneTriangles':len(verts)//3}))
if __name__=='__main__':run()
