"""Enlarge the animated cabinet, preserving pickup sizes and hinge animation."""
from pathlib import Path
import bpy, shutil, json
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom')
OUT=BASE/'Childhood'
s=bpy.context.scene
assert Path(bpy.data.filepath).name=='MirrorOfLife_ChildhoodRoom.blend'
cab=s.objects['Child_Cabinet_Root']
assert not cab.get('tall_revision_applied',False),'Tall revision already applied'
backup=OUT/'MirrorOfLife_ChildhoodRoom_LowCabinet.blend'
if not backup.exists():shutil.copy2(bpy.data.filepath,backup)
H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
H.update(scene=s,root=s.objects['MOL_SharedRoom_Root'])
col=bpy.data.collections['12_Childhood_OpenableCabinet']
s.frame_set(1)
bpy.context.view_layer.update()
factors=Vector((1.2,1.16,1.96/1.02))
def resize(p):return Vector((p.x*factors.x,p.y*factors.y,p.z*factors.z))
cab.location.y=3.34
body=s.objects['Child_Cabinet_Body']
body.data=body.data.copy()
for v in body.data.vertices:v.co=resize(v.co)
# Keep the first shelf low enough for the child; thickness stays 35mm.
for v in list(body.data.vertices)[:8]:v.co.z=.575 if v.co.z>.99 else .540
body.data.update()

top=s.objects['Child_Cabinet_OakTop']
top.data=top.data.copy()
for v in top.data.vertices:
 v.co.x*=1.86/1.56
 v.co.y*=.64/.56
top.location=(0,-.016,1.975)
top.data.update()

for side in ['L','R']:
 door=s.objects['Child_Cabinet_Door_'+side]
 oldloc=door.location.copy()
 oldpts=[oldloc+v.co for v in door.data.vertices]
 oldhandlecenter=sum(v.z for v in oldpts[8:16])/8
 newloc=resize(oldloc);newloc.z=1.0
 newpts=[resize(v) for v in oldpts]
 # Preserve the existing handle length and move its center to 90cm.
 for i in range(8,16):newpts[i].z=.90+(oldpts[i].z-oldhandlecenter)
 door.data=door.data.copy()
 for vert,p in zip(door.data.vertices,newpts):vert.co=p-newloc
 door.location=newloc
 door.data.update()
 door['handle_center_height_m']=.90

wood=bpy.data.materials['MOL_HoneyOak']
for n,height in enumerate([1.10,1.55],2):
 shelf=H['cube']('Child_Cabinet_UpperShelf_%02d'%n,(0,-.01,height-.0175),(1.638,.420,.035),wood,col,.003)
 shelf.parent=cab
 shelf['shelf_top_local_z']=height

bottom_top=body.data.vertices[24].co.z
spots={
 'Child_Block_Cube_01':(-.30,-.075,.575),
 'Child_Block_Cube_02':(.30,-.075,.575),
 'Child_Block_Ramp_01':(-.48,-.075,bottom_top),
 'Child_Block_Ramp_02':(0,-.075,bottom_top),
 'Child_Block_Ramp_03':(.48,-.075,bottom_top),
}
for name,(x,y,z) in spots.items():
 o=s.objects[name]
 assert all(abs(d-.20)<1e-5 for d in o.dimensions)
 o.location=cab.location+Vector((x,y,z+.10))

cab['tall_revision_applied']=True
cab['customization']='Tall 2m toy cabinet, two additional shelves, low handles, independent animated doors'
cab['nominal_size_m']='width 1.86, height 2.00, depth about 0.69 including doors and handles'
cab['storage_shelf_tops_local_m']=[float(bottom_top),.575,1.10,1.55]
cam=s.objects['Camera_ChildCabinet']
cam.location=(-.1,-.50,1.60);cam.data.lens=38
H['aim'](cam,(-.1,3.18,1.0))
s.frame_set(36)
s.camera=cam
s.render.resolution_x=1280;s.render.resolution_y=1100
s.render.filepath=str(OUT/'Childhood_Cabinet_Open.png')
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
print(json.dumps({'cabinet_size_m':cab['nominal_size_m'],'root_location':list(cab.location),'shelves_local_z':list(cab['storage_shelf_tops_local_m']),'unchanged_block_size_m':.20,'backup':str(backup)},ensure_ascii=False))
