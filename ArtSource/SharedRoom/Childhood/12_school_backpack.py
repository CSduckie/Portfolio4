"""Large low-poly school backpack beside the desk; original modeled geometry."""
import bpy,math,json,hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom');P=BASE/'Childhood'
H={};exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
s=bpy.context.scene;root=s.objects['MOL_SharedRoom_Root'];H.update(scene=s,root=root)
assert s.name=='MOL_ChildhoodBedroom' and 'Child_SchoolBackpack_Root' not in s.objects
backup=P/'MirrorOfLife_ChildhoodRoom_PreBackpack.blend'
if not backup.exists():bpy.ops.wm.save_as_mainfile(filepath=str(backup),copy=True)
col=H['collection']('18_Childhood_SchoolBackpack')
def linear(h):
 vs=[int(h[i:i+2],16)/255 for i in (0,2,4)]
 return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in vs)
def fabric(name,h):return H['material'](name,linear(h),.93)
ochre=fabric('CHILD_Backpack_Ochre','CFA557');teal=fabric('CHILD_Backpack_Teal','558A90')
dark=fabric('CHILD_Backpack_Base','9B7845');strap=fabric('CHILD_Backpack_Straps','42676C')
trim=fabric('CHILD_Backpack_Canvas','E0D1B0');ink=bpy.data.materials['CHILD_Box_ink'];brass=bpy.data.materials['MOL_BrushedBrass']
bag=bpy.data.objects.new('Child_SchoolBackpack_Root',None);col.objects.link(bag);bag.parent=root
bag.location=(1.50,2.95,.015);bag.rotation_euler.z=math.radians(-10)
bag['decorative_only']=True;bag['description']='Large school backpack beside the desk, with front and side pockets, carry handle and two shoulder straps'
bag['asset_source']='Original low-poly geometry authored for this room'
def mesh(n,vs,fs,mat):
 o=H['mesh'](n,vs,fs,mat,col);o.parent=bag;o['decorative_only']=True;return o
def cube(n,loc,size,mat,bevel=0):
 o=H['cube'](n,loc,size,mat,col,bevel);o.parent=bag;o['decorative_only']=True;return o
def rod(n,a,b,r,mat):
 o=H['rod'](n,a,b,r,mat,col);o.parent=bag;o['decorative_only']=True;return o
def loft(n,profile,rings,mat):
 # profile is a counterclockwise XZ outline; rings run from back (+Y) to front (-Y).
 N=len(profile);vs=[]
 for sx,sz,y,zoff in rings:vs.extend((x*sx,y,z*sz+zoff) for x,z in profile)
 fs=[tuple(range(N-1,-1,-1))]
 for k in range(len(rings)-1):
  for i in range(N):fs.append((k*N+i,k*N+(i+1)%N,(k+1)*N+(i+1)%N,(k+1)*N+i))
 fs.append(tuple(range((len(rings)-1)*N,len(rings)*N)))
 return mesh(n,vs,fs,mat)
outline=[(-.155,0),(.155,0),(.208,.035),(.221,.13),(.214,.42),(.191,.493),(.140,.546),(.060,.566),(-.060,.566),(-.140,.546),(-.191,.493),(-.214,.42),(-.221,.13),(-.208,.035)]
body=loft('Child_Backpack_MainBody',outline,[(.89,.94,.120,.012),(1,1,.085,0),(1,1,-.055,0),(.94,.97,-.120,.008)],ochre)
cube('Child_Backpack_ReinforcedBase',(0,-.008,.026),(.365,.249,.052),dark,.018)
front=[(-.119,0),(.119,0),(.153,.026),(.158,.165),(.139,.207),(.103,.225),(-.103,.225),(-.139,.207),(-.158,.165),(-.153,.026)]
loft('Child_Backpack_FrontPocket',front,[(.91,.94,-.108,.080),(1,1,-.158,.075),(.92,.94,-.196,.082)],teal)
# Main zip follows the curved upper silhouette; sparse geometry keeps its readable shape.
zippts=[(x*.925,-.123,z*.95+.012) for x,z in outline[3:13]]
for i,(a,b) in enumerate(zip(zippts,zippts[1:])):rod('Child_Backpack_MainZip_%02d'%i,a,b,.0023,trim)
cube('Child_Backpack_MainZipPull',(.174,-.132,.461),(.011,.008,.029),brass,.002)
rod('Child_Backpack_FrontZip',(-.122,-.198,.273),(.122,-.198,.273),.0021,trim)
cube('Child_Backpack_FrontZipPull',(.107,-.204,.259),(.010,.007,.027),brass,.002)
# Quiet canvas name patch rather than a game UI label.
cube('Child_Backpack_NamePatch',(0,-.198,.194),(.073,.003,.032),trim,.003)
cube('Child_Backpack_PatchLine',(0,-.200,.196),(.039,.001,.0025),ink)
cube('Child_Backpack_PatchLineSmall',(-.007,-.200,.188),(.025,.001,.0017),ink)
for side in [-1,1]:
 cube('Child_Backpack_SidePocket_%s'%side,(side*.221,-.002,.178),(.053,.174,.205),dark,.016)
 cube('Child_Backpack_SidePocketRim_%s'%side,(side*.226,-.002,.278),(.054,.158,.011),teal,.004)
# Strap ribbons bend away from the rear, giving the backpack a real carrying silhouette.
def shoulder(name,x):
 path=[Vector((x,.108,.487)),Vector((x,.160,.444)),Vector((x,.188,.333)),Vector((x,.182,.178)),Vector((x,.128,.063))]
 vs=[];width=.041;thick=.009
 for i,p in enumerate(path):
  tangent=(path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized()
  normal=Vector((0,-tangent.z,tangent.y)).normalized()*thick/2
  for xx,sign in [(-width/2,-1),(width/2,-1),(width/2,1),(-width/2,1)]:vs.append(tuple(p+Vector((xx,0,0))+normal*sign))
 fs=[(3,2,1,0)]
 for i in range(len(path)-1):
  for j in range(4):fs.append((i*4+j,i*4+(j+1)%4,(i+1)*4+(j+1)%4,(i+1)*4+j))
 fs.append(tuple(range((len(path)-1)*4,len(path)*4)))
 return mesh(name,vs,fs,strap)
for side in [-1,1]:
 shoulder('Child_Backpack_ShoulderStrap_%s'%side,side*.112)
 cube('Child_Backpack_StrapAnchor_%s'%side,(side*.112,.122,.077),(.048,.012,.046),teal,.003)
# Open top handle, made as a chunky fabric arch rather than a solid protrusion.
vs=[];segments=8
for i in range(segments+1):
 a=i*math.pi/segments
 for r,y in [(.078,-.004),(.064,-.004),(.064,.014),(.078,.014)]:vs.append((r*math.cos(a),y,.563+r*math.sin(a)))
fs=[]
for i in range(segments):
 for j in range(4):fs.append((i*4+j,i*4+(j+1)%4,(i+1)*4+(j+1)%4,(i+1)*4+j))
fs.extend([(3,2,1,0),tuple(range(segments*4,segments*4+4))])
mesh('Child_Backpack_TopHandle',vs,fs,strap)

# Check actual final geometry rather than assuming clearance from the planned dimensions.
bpy.context.view_layer.update()
def verts(o):return [o.matrix_world@v.co for v in o.data.vertices]
def tree(o):return BVHTree.FromPolygons(verts(o),[tuple(f.vertices) for f in o.data.polygons])
parts=[o for o in bag.children_recursive if o.type=='MESH'];partset=set(parts)
allpoints=[p for o in parts for p in verts(o)]
bounds=[[min(p[i] for p in allpoints),max(p[i] for p in allpoints)] for i in range(3)]
assert abs(bounds[2][0]-.015)<.0001
assert bounds[0][1]<1.825 and bounds[1][1]<3.5
static=[o for o in s.objects if o.type=='MESH' and o not in partset and not o.hide_render and o.name not in ['Floor_OakPlanks','Floor_Substrate','Floor_Fascia','Child_Cabinet_Door_L','Child_Cabinet_Door_R'] and not o.name.startswith('Presentation_')]
trees={o.name:tree(o) for o in static};issues=[]
for o in parts:
 t=tree(o)
 for name,other in trees.items():
  if t.overlap(other):issues.append([o.name,name])
assert not issues,issues
saved_frame=s.frame_current;doors=[];bagtrees={o.name:tree(o) for o in parts}
for f in range(1,37):
 s.frame_set(f);bpy.context.view_layer.update()
 for n in ['Child_Cabinet_Door_L','Child_Cabinet_Door_R']:
  dt=tree(s.objects[n])
  for name,t in bagtrees.items():
   if dt.overlap(t):doors.append([f,n,name])
s.frame_set(saved_frame);bpy.context.view_layer.update();assert not doors,doors
sha=hashlib.sha256((P.parent/'Templates/MirrorOfLife_RoomTemplate.blend').read_bytes()).hexdigest().upper()
assert sha=='85DA5328AB1326527AC31F2FAFAA152D70D6A53AD0EB3411BB8B98184E2F679B'
bag['height_m']=bounds[2][1]-bounds[2][0]
bag['location_description']='On floor beside left end of writing desk, front facing the room'
cd=bpy.data.cameras.new('Camera_Backpack');cam=bpy.data.objects.new('Camera_Backpack',cd);bpy.data.collections['99_Cameras'].objects.link(cam)
cam.location=(1.65,1.12,1.13);H['aim'](cam,(1.82,2.97,.44));cd.lens=42
s.camera=cam;s.render.resolution_x=1400;s.render.resolution_y=1100
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':
  sp=area.spaces.active;sp.use_local_camera=False;sp.region_3d.view_perspective='CAMERA';sp.region_3d.view_camera_zoom=0;sp.region_3d.view_camera_offset=(0,0)
report=json.loads((P/'Model_Checks.json').read_text(encoding='utf-8'));report['objects']=len(s.objects)
report['backpack']={'world_bounds':bounds,'height_m':bag['height_m'],'static_intersections':issues,'toy_cabinet_door_intersections_frames_1_to_36':doors,'template_sha256':sha}
(P/'Model_Checks.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
s['childhood_backpack']='Large ochre and teal school backpack on floor at left end of desk'
bpy.ops.wm.save_as_mainfile(filepath=str(P/'MirrorOfLife_ChildhoodRoom.blend'))
print(json.dumps(report['backpack']))
