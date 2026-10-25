"""Geometry checks for the study, reading corner and updated wand storage."""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
s=bpy.context.scene;P=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
bpy.context.view_layer.update()
def verts(o):return [o.matrix_world@v.co for v in o.data.vertices]
def bounds(objects):
 p=[v for o in objects if o.type=='MESH' for v in verts(o)]
 return [[min(v[i] for v in p),max(v[i] for v in p)] for i in range(3)]
def tree(o):return BVHTree.FromPolygons(verts(o),[list(p.vertices) for p in o.data.polygons])
wand=s.objects['Child_BubbleWand'];red=s.objects['Child_Box_04_Coral'];library=s.objects['Child_Bookshelf_Root']
wp=[red.matrix_world.inverted()@v for o in wand.children_recursive if o.type=='MESH' for v in verts(o)]
wb=[[min(v[i] for v in wp),max(v[i] for v in wp)] for i in range(3)]
assert wb[0][0]>-.24 and wb[0][1]<.24 and wb[1][0]>-.16 and wb[1][1]<.16
assert wb[2][0]>.0139 and wb[2][1]<.1,wb
study=s.objects['Child_Study_Root'];desk_bounds=bounds(study.children_recursive)
assert desk_bounds[0][0]>=1.825 and desk_bounds[0][1]<=3.875
assert desk_bounds[1][0]>=2.6 and desk_bounds[1][1]<=3.4
assert desk_bounds[2][0]>=.8149
lib_bounds=bounds(library.children_recursive)
assert lib_bounds[0][0]>-4.11 and lib_bounds[1][0]>-3.60 and abs(lib_bounds[2][0]-.015)<.0001
assert lib_bounds[0][1]<-3.70 and lib_bounds[1][1]<-2
door_names=['Child_Cabinet_Door_L','Child_Cabinet_Door_R']
static=[o for o in s.objects if o.type=='MESH' and (o.name.startswith(('Child_Box_','Child_Block_','Child_Wand_')) or (o.name.startswith('Child_Cabinet_') and o.name not in door_names))]
trees={o.name:tree(o) for o in static};issues=[]
for frame in range(1,37):
 s.frame_set(frame);bpy.context.view_layer.update()
 ds={n:tree(s.objects[n]) for n in door_names}
 for n,d in ds.items():
  for name,t in trees.items():
   if d.overlap(t):issues.append([frame,n,name])
 if ds[door_names[0]].overlap(ds[door_names[1]]):issues.append([frame,'doors_intersect'])
s.frame_set(36);bpy.context.view_layer.update()
assert not issues,issues
template=P.parent/'Templates/MirrorOfLife_RoomTemplate.blend'
sha=hashlib.sha256(template.read_bytes()).hexdigest().upper()
assert sha=='85DA5328AB1326527AC31F2FAFAA152D70D6A53AD0EB3411BB8B98184E2F679B'
report=json.loads((P/'Model_Checks.json').read_text(encoding='utf-8-sig'))
report.update(objects=len(s.objects),door_collision_issues=issues,door_collision_sampled_frames=36,
 wand_length_m=.3172,wand_red_box_local_bounds=wb,wand_inside_red_box=True,
 desk_props_world_bounds=desk_bounds,desk_props_inside_tabletop=True,
 bookshelf_world_bounds=lib_bounds,bookshelf_clear_of_entry_window_and_mirror=True,
 template_sha256=sha,source_inspection_objects_remaining=[o.name for o in s.objects if o.get('inspection_asset')])
(P/'Model_Checks.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:report[k] for k in ['objects','wand_red_box_local_bounds','desk_props_inside_tabletop','bookshelf_world_bounds','door_collision_issues','source_inspection_objects_remaining','template_sha256']}))
