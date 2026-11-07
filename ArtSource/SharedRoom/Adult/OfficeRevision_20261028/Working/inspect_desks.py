import bpy,json
from mathutils import Vector
from pathlib import Path
s=bpy.context.scene;s.frame_set(1);bpy.context.view_layer.update()
def bounds(o):
 ps=[x.matrix_world@Vector(c) for x in [o,*o.children_recursive] if x.type=='MESH' for c in x.bound_box]
 return {'min':[min(v[i] for v in ps) for i in range(3)],'max':[max(v[i] for v in ps) for i in range(3)]} if ps else None
names=['MOL_AdultRoom_Root','Adult_CanonicalCoordinateRoot','Adult_WorkDesk_Root','Adult_WorkDesk_Top','Adult_WorkDesk_ReturnTop','Adult_Workstation_Root','Adult_OfficeChair','Desk_Main','Chair_Desk','WritingDesk_Top','Preview_ProjectionBook_Climb','Preview_ProjectionBook_Islands','Adult_Pickup_mouse','Adult_Pickup_work_documents']
rows=[]
for o in s.objects:
 if o.name in names or o.name.startswith(('WritingDesk_','Adult_Monitor_','Adult_Screen_','Adult_Keyboard_','Adult_ReadingLamp_','Adult_WorkDesk_Leg','Adult_WorkDesk_Foot','Adult_WorkDesk_Drawer','Adult_WorkPedestal_')):
  rows.append({'name':o.name,'parent':o.parent.name if o.parent else None,'type':o.type,'loc':list(o.location),'rot':list(o.rotation_euler),'scale':list(o.scale),'world':[list(r) for r in o.matrix_world],'bounds':bounds(o),'props':{k:str(v) for k,v in o.items()},'materials':[m.name if m else None for m in o.data.materials] if o.type=='MESH' else []})
p=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/OfficeRevision_20261028/Working/Desks_Before.json');p.write_text(json.dumps({'objects':rows,'source':bpy.data.filepath,'allNames':[o.name for o in s.objects]},ensure_ascii=False,indent=2),encoding='utf-8')
print('INSPECTION',p,len(rows))
