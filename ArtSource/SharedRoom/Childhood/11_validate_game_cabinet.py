import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood');s=bpy.context.scene
bpy.context.view_layer.update()
def vertices(o):return [o.matrix_world@v.co for v in o.data.vertices]
def bounds(obs):
 p=[v for o in obs if o.type=='MESH' for v in vertices(o)]
 return [[min(v[i] for v in p),max(v[i] for v in p)] for i in range(3)]
def tree(o):return BVHTree.FromPolygons(vertices(o),[tuple(f.vertices) for f in o.data.polygons])
cab=s.objects['Child_GameCabinet_Root'];clk=s.objects['Child_DoorClock_Root']
newmeshes=[o for o in list(cab.children_recursive)+list(clk.children_recursive) if o.type=='MESH']
newset=set(newmeshes)
others=[o for o in s.objects if o.type=='MESH' and o not in newset and not o.hide_render and o.name not in ['Floor_OakPlanks','Floor_Substrate','Floor_Fascia'] and not o.name.startswith('Presentation_')]
static={o.name:tree(o) for o in others};issues=[]
for o in newmeshes:
 t=tree(o)
 for n,other in static.items():
  if t.overlap(other):issues.append([o.name,n])
assert not issues,issues
bb=bounds(cab.children_recursive);cb=bounds(clk.children_recursive)
assert abs(bb[2][0]-.015)<.0001
assert bb[0][0]>-4.11 and bb[1][0]>-2.025 and bb[1][1]<-.59
assert cb[2][0]>2.37 and cb[2][1]<3.1 and abs(cb[0][0]+cb[0][1])<.0001
game_issues=[]
for name in ['Child_PS_Console','Child_PS_Controller','Child_GBA_Handheld']:
 for o in s.objects[name].children_recursive:
  if o.type!='MESH':continue
  for target in ['Child_GameCabinet_Body','Child_GameCabinet_MidShelf']:
   if tree(o).overlap(tree(s.objects[target])):
    # The shelf and props intentionally share a contact plane. Only penetration is an error.
    if target=='Child_GameCabinet_MidShelf' and min(p.z for p in vertices(o))>=.555-1e-5:continue
    game_issues.append([o.name,target])
assert not game_issues,game_issues
gba=s.objects['Child_GBA_Handheld'];inv=cab.matrix_world.inverted()
gp=[inv@v for o in gba.children_recursive if o.type=='MESH' for v in vertices(o)]
assert abs(min(v.z for v in gp)-.552)<.0001
template=P.parent/'Templates/MirrorOfLife_RoomTemplate.blend'
sha=hashlib.sha256(template.read_bytes()).hexdigest().upper()
assert sha=='85DA5328AB1326527AC31F2FAFAA152D70D6A53AD0EB3411BB8B98184E2F679B'
data=json.loads((P/'Model_Checks.json').read_text(encoding='utf-8'))
data['objects']=len(s.objects)
data['game_corner']={'cabinet_bounds':bb,'cabinet_height_m':.98,'cabinet_external_intersections':issues,'game_props_shelf_intersections':game_issues,'gba_supported_at_local_z':.552,'clock_bounds':cb,'clock_above_door':True,'template_sha256':sha}
(P/'Model_Checks.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(data['game_corner']))
