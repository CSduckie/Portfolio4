import bpy, json
from pathlib import Path
OUT=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Revision20261022/Study')
def bounds(o):
    ps=[c.matrix_world@v.co for c in [o,*o.children_recursive] if c.type=='MESH' for v in c.data.vertices]
    if not ps:return None
    lo=[min(p[i] for p in ps) for i in range(3)]; hi=[max(p[i] for p in ps) for i in range(3)]
    return {'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}
bpy.context.view_layer.update()
records=[]
for o in bpy.context.scene.objects:
    n=o.name.lower()
    if (any(k in n for k in ['chair','backpack','floorbook','floor_book']) or o.name in ['Student_Study_Root','Student_Study_Desk_Main','Student_Study_LReturnAndBooks']):
        records.append({'name':o.name,'parent':o.parent.name if o.parent else None,'bounds':bounds(o)})
(OUT/'Source_Audit.json').write_text(json.dumps({'source':bpy.data.filepath,'objects':records},ensure_ascii=False,indent=2),encoding='utf-8')
print('SOURCE_AUDIT',json.dumps(records))
