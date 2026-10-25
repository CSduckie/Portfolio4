"""Adapt the project's Synty cabinet, rig both doors, and store smaller blocks."""
from pathlib import Path
import bpy, math, shutil, json
from mathutils import Vector, Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom')
OUT=BASE/'Childhood'
s=bpy.context.scene
assert Path(bpy.data.filepath).name=='MirrorOfLife_ChildhoodRoom.blend'
assert 'Child_Cabinet_Root' not in s.objects, 'Cabinet already exists'
backup=OUT/'MirrorOfLife_ChildhoodRoom_PreCabinet.blend'
if not backup.exists():shutil.copy2(bpy.data.filepath,backup)
H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
root=s.objects['MOL_SharedRoom_Root']
H.update(scene=s,root=root)
cube,mesh,material=H['cube'],H['mesh'],H['material']
source_path='E:/Portfolio4/Assets/Synty/PolygonTown/Models/Props/SM_Prop_Cabinet_01.fbx'
if 'SM_Prop_Cabinet_01' not in bpy.data.objects:
 bpy.ops.import_scene.fbx(filepath=source_path,use_image_search=False)
bpy.context.view_layer.update()
source_names=['SM_Prop_Cabinet_01','SM_Prop_Cabinet_01_Door_01','SM_Prop_Cabinet_01_Door_02']
sources={name:bpy.data.objects[name] for name in source_names}
data={name:{'verts':[o.matrix_world@v.co for v in o.data.vertices],'faces':[tuple(p.vertices) for p in o.data.polygons]} for name,o in sources.items()}
bodyv=data[source_names[0]]['verts']
lo=Vector([min(v[i] for v in bodyv) for i in range(3)])
hi=Vector([max(v[i] for v in bodyv) for i in range(3)])
factors=Vector((1.50/(hi.x-lo.x),.50/(hi.y-lo.y),1.02/(hi.z-lo.z)))
def scaled(v):return Vector((v.x*factors.x,v.y*factors.y,(v.z-lo.z)*factors.z))
col=H['collection']('12_Childhood_OpenableCabinet')
cab=bpy.data.objects.new('Child_Cabinet_Root',None);col.objects.link(cab);cab.parent=root
cab.location=(-.10,3.40,.015)
cab['source_asset']=source_path
cab['asset_owner']='Synty Studios / existing PolygonTown project package'
cab['customization']='Low cabinet proportions, relocated shelf, palette, hinged doors and animation'
cab['closed_frame']=1;cab['open_frame']=36;cab['close_again_frame']=95
cab['door_axis']='Blender local Z / Unity local Y after standard axis conversion'
white=bpy.data.materials['MOL_Desk_PaintedWhite']
wood=bpy.data.materials['MOL_HoneyOak']
brass=bpy.data.materials['MOL_BrushedBrass']
blue=material('CHILD_Cabinet_PowderBlue',(.33,.56,.72),.65)
inside=bpy.data.materials['MOL_IvoryTrim']

# Existing hollow body retains its interior and source topology.
v=[scaled(p) for p in bodyv]
for i,p in enumerate(bodyv):
 if .430<abs(p.x)<.4592:v[i].x=math.copysign(.75,p.x)
for i in range(8):v[i].z=.530 if bodyv[i].z>.70 else .502
body=mesh('Child_Cabinet_Body',v,data[source_names[0]]['faces'],white,col)
body.parent=cab
body.data.materials.append(wood);body.data.materials.append(inside)
for p in body.data.polygons:
 p.material_index=1 if p.index in [0,1,2,19] else (2 if p.index==13 else 0)
bevel=body.modifiers.new('Subtle furniture edges','BEVEL');bevel.width=.004;bevel.segments=1
top=cube('Child_Cabinet_OakTop',(0,-.014,1.035),(1.56,.56,.05),wood,col,.008)
top.parent=cab

# Mesh origins are on the outer vertical hinge edges; handles move with each leaf.
doors=[]
for side,name,sign in [('L',source_names[1],-1),('R',source_names[2],1)]:
 pts=[scaled(p) for p in data[name]['verts']]
 outer=min(p.x for p in pts) if side=='L' else max(p.x for p in pts)
 hinge=Vector((outer,-.241*factors.y-.030,.55))
 for p in pts:
  p.x=outer+(p.x-outer)*(1-.006/abs(outer))
  p.y-=.030
 local=[p-hinge for p in pts]
 door=mesh('Child_Cabinet_Door_'+side,local,data[name]['faces'],blue,col)
 door.parent=cab;door.location=hinge
 door.data.materials.append(brass)
 for p in door.data.polygons:
  if p.index in [4,10,11,12,13]:p.material_index=1
 bevel=door.modifiers.new('Soft door edges','BEVEL');bevel.width=.003;bevel.segments=1
 door['closed_angle_degrees']=0
 door['open_angle_degrees']=sign*105
 door['hinge_axis']='local Z'
 door['unity_note']='Keep this pivot; animate local Y after FBX axis conversion'
 for frame,angle in [(1,0),(36,sign*105),(60,sign*105),(95,0)]:
  door.rotation_euler.z=math.radians(angle)
  door.keyframe_insert(data_path='rotation_euler',index=2,frame=frame,group='Cabinet Door')
 door.animation_data.action.name='Child_Cabinet_OpenClose_'+side
 doors.append(door)

# Bake reduced dimensions into the independent pickup meshes, keeping scale 1.
bottom_top=(.20154-lo.z)*factors.z
positions={
 'Child_Block_Cube_01':(-.25,-.07,.530),
 'Child_Block_Cube_02':(.25,-.07,.530),
 'Child_Block_Ramp_01':(-.42,-.07,bottom_top),
 'Child_Block_Ramp_02':(0,-.07,bottom_top),
 'Child_Block_Ramp_03':(.42,-.07,bottom_top),
}
for name,(x,y,z0) in positions.items():
 o=s.objects[name]
 ratio=.20/o.dimensions.x
 o.data=o.data.copy()
 for vert in o.data.vertices:vert.co*=ratio
 o.location=cab.location+Vector((x,y,z0+.10))
 o['previous_size_m']=.3375;o['size_m']=.20
 o['storage_location']='Child_Cabinet; independent from cabinet and door hierarchy'
 o['projection_note']='At old 80/27 projection scale, .20m becomes about .593 grid units; recalibrate on Unity integration'

# Remove only the three temporary asset imports.
for o in reversed(list(sources.values())):
 data_mesh=o.data
 bpy.data.objects.remove(o,do_unlink=True)
 if data_mesh.users==0:bpy.data.meshes.remove(data_mesh)

camdata=bpy.data.cameras.new('Camera_ChildCabinet')
cam=bpy.data.objects.new('Camera_ChildCabinet',camdata)
bpy.data.collections['99_Cameras'].objects.link(cam)
cam.location=(-.10,.72,1.28);camdata.lens=34
H['aim'](cam,(-.10,3.25,.55))
s.frame_start=1;s.frame_end=95
for label,frame in [('CABINET_CLOSED',1),('CABINET_OPEN',36),('CABINET_CLOSE_START',60),('CABINET_CLOSED_AGAIN',95)]:
 s.timeline_markers.new(label,frame=frame)
s.frame_set(36)
s.camera=s.objects['Camera_Overview']
s['childhood_prop_manifest']='2 cube blocks + 3 wedge blocks, all .20m in an openable cabinet; 1 bubble wand remains on desk'
s['cabinet_preview']='Frame 1 closed; frame 36 open; frame 60-95 closes again'
for o in s.objects:o.select_set(False)
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
print(json.dumps({'cabinet':cab.name,'doors':[o.name for o in doors],'block_size_m':.20,'stored_block_count':len(positions),'shelf_heights_world':[float(cab.location.z+bottom_top),float(cab.location.z+.53)],'frame':s.frame_current,'backup':str(backup)},ensure_ascii=False))
