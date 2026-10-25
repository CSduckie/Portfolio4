"""Placement and animation checks for the wardrobe/awards/floor-book additions."""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood');s=bpy.context.scene

def geom(o):
 pts=[o.matrix_world@v.co for v in o.data.vertices]
 bounds=[(min(v[i] for v in pts),max(v[i] for v in pts)) for i in range(3)]
 return bounds,BVHTree.FromPolygons(pts,[tuple(f.vertices) for f in o.data.polygons])
def overlap(a,b):
 return all(min(a[i][1],b[i][1])-max(a[i][0],b[i][0])>1e-5 for i in range(3))
cab=s.objects['Child_Wardrobe_Root'];cabparts=[o for o in cab.children_recursive if o.type=='MESH']
awards=[o for o in s.objects if o.name.startswith('Child_Award_') and o.type=='MESH']
books=[o for o in s.objects if o.name.startswith('Child_FloorBook_') and o.type=='MESH']
new=cabparts+awards+books
old=[o for o in s.objects if o.type=='MESH' and o not in new and not o.hide_render and not o.name.startswith(('Floor','Presentation'))]
olddata={o.name:geom(o) for o in old}
moving=[]
for name in ['Child_Wardrobe_Door_L','Child_Wardrobe_Door_R','Child_Wardrobe_Drawer']:
 o=s.objects[name]
 moving.extend([p for p in [o]+list(o.children_recursive) if p.type=='MESH'])
collisions=set();internal=set()
for frame in range(1,37):
 s.frame_set(frame);bpy.context.view_layer.update()
 samples=new if frame in [1,36] else moving
 for o in samples:
  a,ta=geom(o)
  for n,(b,tb) in olddata.items():
   if overlap(a,b) and ta.overlap(tb):collisions.add((frame,o.name,n))
 # Moving leaves and drawer against carcass/mirror/desk; intended garment trim is excluded.
 for name in ['Child_Wardrobe_Door_L','Child_Wardrobe_Door_R','Child_Wardrobe_DrawerBox']:
  o=s.objects[name];a,ta=geom(o)
  for target in ['Child_Wardrobe_Case','Child_Wardrobe_UpperShelf','Child_Wardrobe_OakTop']:
   b,tb=geom(s.objects[target])
   if overlap(a,b) and ta.overlap(tb):internal.add((frame,name,target))
s.frame_set(36);bpy.context.view_layer.update()
for o in books:
 assert geom(o)[0][2][0]>=.015-1e-5,(o.name,'below floor')
for o in awards:
 bounds=geom(o)[0];assert bounds[1][0]>-3.75 and bounds[0][0]>.65 and bounds[0][1]<2.70,(o.name,'not in clear door-side wall space')
template=P.parent/'Templates/MirrorOfLife_RoomTemplate.blend'
digest=hashlib.sha256(template.read_bytes()).hexdigest().upper()
assert digest=='85DA5328AB1326527AC31F2FAFAA152D70D6A53AD0EB3411BB8B98184E2F679B'
result={'wardrobe_animated_frames_checked':[1,36],'external_intersections':sorted(collisions),'internal_moving_intersections':sorted(internal),'award_count':len(awards),'floor_book_count':len([o for o in books if o.parent==s.objects['MOL_SharedRoom_Root']]),'template_sha256':digest,'objects':len(s.objects)}
(P/'Wardrobe_Awards_Checks.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(result,ensure_ascii=False))
