import bpy,json,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/Refinement_20261028/Working')
s=bpy.context.scene
s.frame_set(1);bpy.context.view_layer.update(); dg=bpy.context.evaluated_depsgraph_get()
def bounds(objs):
 pts=[]
 for o in objs:
  if o.type!='MESH':continue
  e=o.evaluated_get(dg);m=e.to_mesh();pts += [e.matrix_world@v.co for v in m.vertices];e.to_mesh_clear()
 return {'min':[min(p[i] for p in pts) for i in range(3)],'max':[max(p[i] for p in pts) for i in range(3)]} if pts else None
rows=[]
for o in s.objects:
 row={'name':o.name,'type':o.type,'parent':o.parent.name if o.parent else None,'matrix':[list(r) for r in o.matrix_world], 'materials':[m.name if m else None for m in o.data.materials] if o.type=='MESH' else [],'props':{k:str(o[k]) for k in o.keys()}}
 if o.type=='MESH':row['bounds']=bounds([o]);row['vertices']=len(o.data.vertices)
 rows.append(row)
keynames=['Room_Roof_Optional','Floor_OakPlanks','Mirror_Surface','Bed_Main','Desk_Main','Chair_Desk','Elder_ComputerCorner_Root','Elder_ComputerDesk_Top','Elder_RockingChair_Root','Elder_Wheelchair_Root','Elder_ClueCabinet','Elder_TeaTable_Root','Elder_Bookshelf']
key={n:bounds([s.objects[n],*s.objects[n].children_recursive]) for n in keynames if n in s.objects}
result={'filepath':bpy.data.filepath,'scene':s.name,'revision':s.get('elder_room_revision'),'count':len(s.objects),'roots':[o.name for o in s.objects if o.parent is None],'keybounds':key,'objects':rows}
(P/'Current_Source_Audit.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:v for k,v in result.items() if k!='objects'},ensure_ascii=False))
