import bpy, json, hashlib
from pathlib import Path
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[1]
scene=bpy.data.scenes.get('MOL_AdultOffice') or bpy.context.scene
bpy.context.window.scene=scene
dg=bpy.context.evaluated_depsgraph_get()
def bounds(o):
    if o.type!='MESH': return None
    e=o.evaluated_get(dg); m=e.to_mesh()
    pts=[e.matrix_world@v.co for v in m.vertices]; e.to_mesh_clear()
    return [[min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)]] if pts else None
rows=[]
for o in scene.objects:
    b=bounds(o)
    sports=any(s in o.name.lower() for s in ['racket','badminton','羽毛球','球拍','sports'])
    nearby=b and b[0][0]<-3.9 and b[1][0]>-4.91 and b[0][1]<2.3 and b[1][1]>0.8 and b[0][2]<1.2 and b[1][2]>.02
    if sports or nearby:
        rows.append({'name':o.name,'type':o.type,'sportsMatch':sports,'boundsBlender':b,'hideRender':o.hide_render,'parent':o.parent.name if o.parent else None,'slots':[m.name if m else None for m in o.data.materials] if o.type=='MESH' else []})
out={'source':bpy.data.filepath,'sourceSHA256':hashlib.sha256(Path(bpy.data.filepath).read_bytes()).hexdigest(),'scene':scene.name,'objectCount':len(scene.objects),'rows':rows}
(ROOT/'QA').mkdir(exist_ok=True)
(ROOT/'QA/Racket_Inventory.json').write_text(json.dumps(out,indent=2,ensure_ascii=False),encoding='utf-8')
print(json.dumps(out,ensure_ascii=True))
