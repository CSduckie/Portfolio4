"""2026-10-21: Modestly enlarge the child's bed while retaining its head position."""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
s=bpy.context.scene
assert s.name=='MOL_ChildhoodBedroom'
bed=s.objects['Bed_Main']
assert not bed.get('enlarged_2026_10_21'),'Bed already enlarged'
assert not bed.children
bpy.context.view_layer.update()
old=[bed.matrix_world@v.co for v in bed.data.vertices]
lo=Vector([min(v[i] for v in old) for i in range(3)])
hi=Vector([max(v[i] for v in old) for i in range(3)])
assert abs((hi.x-lo.x)-1.802)<.002 and abs((hi.y-lo.y)-2.248825)<.002
backup=P/'MirrorOfLife_ChildhoodRoom_PreLargerBed.blend'
if not backup.exists():bpy.ops.wm.save_as_mainfile(filepath=str(backup),copy=True)
center_x=(hi.x+lo.x)/2
width,length=2.10,2.45
newloc=Vector((-2.82,hi.y-length/2,lo.z))
if bed.data.users>1:bed.data=bed.data.copy()
bed.location=newloc;bed.rotation_euler=(0,0,0);bed.scale=(1,1,1)
bpy.context.view_layer.update()
inv=bed.matrix_world.inverted()
for vertex,p in zip(bed.data.vertices,old):
 q=Vector((-2.82+(p.x-center_x)*width/(hi.x-lo.x),hi.y+(p.y-hi.y)*length/(hi.y-lo.y),p.z))
 vertex.co=inv@q
bed.data.update()
bed['enlarged_2026_10_21']=True
bed['authored_dimensions_m']=[width,length,hi.z-lo.z]
bed['size_revision']='Width 2.10m, length 2.45m; height and rear headboard edge retained; moved +X .08m to clear window sill'
for o in s.objects:
 if o.name.startswith('Child_Rug_'):o.location.y-=.15
bpy.context.view_layer.update()
def worldverts(o):return [o.matrix_world@v.co for v in o.data.vertices]
def tree(o):return BVHTree.FromPolygons(worldverts(o),[tuple(p.vertices) for p in o.data.polygons])
bedtree=tree(bed)
others=[o for o in s.objects if o.type=='MESH' and o!=bed and not o.hide_render and not o.name.startswith('Presentation_')]
static=[o for o in others if o.name not in ['Child_Cabinet_Door_L','Child_Cabinet_Door_R']]
intersections=[o.name for o in static if bedtree.overlap(tree(o))]
assert not intersections,intersections
door_issues=[];saved_frame=s.frame_current
for frame in range(1,37):
 s.frame_set(frame);bpy.context.view_layer.update()
 for n in ['Child_Cabinet_Door_L','Child_Cabinet_Door_R']:
  if bedtree.overlap(tree(s.objects[n])):door_issues.append([frame,n])
s.frame_set(saved_frame);bpy.context.view_layer.update()
assert not door_issues,door_issues
points=worldverts(bed)
bounds=[[min(v[i] for v in points),max(v[i] for v in points)] for i in range(3)]
sha=hashlib.sha256((P.parent/'Templates/MirrorOfLife_RoomTemplate.blend').read_bytes()).hexdigest().upper()
assert sha=='85DA5328AB1326527AC31F2FAFAA152D70D6A53AD0EB3411BB8B98184E2F679B'
report=json.loads((P/'Model_Checks.json').read_text(encoding='utf-8'))
report['bed_revision']={'date':'2026-10-21','dimensions_m':[width,length,hi.z-lo.z],'world_bounds':bounds,'rug_shift_y_m':-.15,'static_mesh_intersections':intersections,'door_intersections_frames_1_to_36':door_issues,'template_sha256':sha}
(P/'Model_Checks.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
camera=s.objects['Camera_BedDetail'];camera.location=(.55,-.65,2.65)
camera.rotation_euler=(Vector((-2.72,2.13,.72))-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.lens=38
s.camera=camera;s.render.resolution_x=1400;s.render.resolution_y=1050
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':
  space=area.spaces.active;space.region_3d.view_perspective='CAMERA'
  space.region_3d.view_camera_zoom=0;space.region_3d.view_camera_offset=(0,0)
  space.use_local_camera=False
bpy.ops.wm.save_as_mainfile(filepath=str(P/'MirrorOfLife_ChildhoodRoom.blend'))
print(json.dumps(report['bed_revision']))
