"""Model-only checks. Does not assert Unity physics or runtime acceptance."""
import bpy,json,math,collections
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder');OUT=Path('E:/Portfolio4/Documentation/Verification/ElderRoom_20261024')
H={'__name__':'helpers'};exec(compile((BASE.parent/'Adult/06_export_room.py').read_text(encoding='utf-8'),'helpers','exec'),H)
s=bpy.context.scene;bpy.context.view_layer.update();layout=json.loads((BASE/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
issues=[];checks=[]
def check(ok,label,data=None):
 checks.append({'check':label,'passed':bool(ok),'data':data})
 if not ok:issues.append(label)

obstacles=[];verts=[];faces=[];face_names=[];dg=bpy.context.evaluated_depsgraph_get()
for r in layout['objects']:
 if r['type']!='MESH' or r['collider']!='mesh':continue
 o=s.objects[r['sourceName']];e=o.evaluated_get(dg);me=e.to_mesh();offset=len(verts)
 for v in me.vertices:
  p=e.matrix_world@v.co;verts.append((p.x,p.z,p.y))
 for p in me.polygons:faces.append([offset+i for i in p.vertices]);face_names.append(o.name)
 e.to_mesh_clear()
 b=r['boundsUnity'];lo=b['minimumUnity'];hi=b['maximumUnity']
 if hi['y']>.08 and lo['y']<1.80:obstacles.append((o.name,lo['x'],hi['x'],lo['z'],hi['z']))
tree=BVHTree.FromPolygons(verts,faces,all_triangles=False)

def v3(d):return Vector((d['x'],d['y'],d['z']))
def ray_box(eye,direction,center,size):
 lower=center-size/2;upper=center+size/2;near=0;far=100
 for axis in range(3):
  if abs(direction[axis])<1e-10:
   if eye[axis]<lower[axis] or eye[axis]>upper[axis]:return None
  else:
   a=(lower[axis]-eye[axis])/direction[axis];b=(upper[axis]-eye[axis])/direction[axis]
   near=max(near,min(a,b));far=min(far,max(a,b))
 return near if near<=far else None

for r in layout['relocations']:
 eye=v3(r['standingEyeUnity']);target=v3(r['positionUnity']);direction=(target-eye).normalized()
 hit=tree.ray_cast(eye,direction,3.5);distance=ray_box(eye,direction,target,v3(r['preserveBoxColliderSize']))
 ok=distance is not None and distance<3.5 and (hit[0] is None or distance<hit[3]-.0001)
 check(ok,r['rootPath']+' first ray reaches original collider before imported furniture',{'targetDistance':distance,'furnitureDistance':hit[3] if hit[0] is not None else None,'furniture':face_names[hit[2]] if hit[0] is not None else None})
 if r['support']=='template_desk':check(abs(target.y-.06-.8)<1e-5,r['rootPath']+' bottom on desk .8')

def clear(x,z,radius=.30):
 if not(-6.56625+radius<x<5.66625-radius and -1.172+radius<z<8.6455-radius):return False
 for name,a,b,c,d in obstacles:
  dx=max(a-x,0,x-b);dz=max(c-z,0,z-d)
  if dx*dx+dz*dz<radius*radius:return False
 return True

start=(3.85,3.7)
check(clear(*start),'Spawn standing capsule conservative horizontal clearance')
targets=[(r['rootPath'],r['standingRootUnity']['x'],r['standingRootUnity']['z']) for r in layout['relocations']]+[('MirrorReturn',0,4.60),('MirrorNear',0,7.7)]
for name,x,z in targets:check(clear(x,z),name+' standing capsule conservative clearance')
# 10cm grid with .30m capsule radius and rectangular broadphase furniture bounds.
step=.10
def index(p):return (round(p[0]/step),round(p[1]/step))
seed=index(start);queue=collections.deque([seed]);seen={seed};valid_cache={}
def valid(i):
 if i not in valid_cache:valid_cache[i]=clear(i[0]*step,i[1]*step)
 return valid_cache[i]
while queue:
 a,b=queue.popleft()
 for n in [(a+1,b),(a-1,b),(a,b+1),(a,b-1)]:
  if n not in seen and valid(n):seen.add(n);queue.append(n)
for name,x,z in targets:check(index((x,z)) in seen,name+' connected to spawn in conservative 10cm walk grid')
for zone in layout['clearances']:
 bad=[name for name,a,b,c,d in obstacles if min(b,zone['xMax'])>max(a,zone['xMin'])+.001 and min(d,zone['zMax'])>max(c,zone['zMin'])+.001]
 check(not bad,'Reserved area clear: '+zone['id'],bad)
for src,key,scale in [('Elder_Functional_BookAnnotations','BookAnnotations',(.8,.1,.6)),('Elder_Functional_InheritedBat','InheritedBat_WalkingSupport',(.17,.75,.17))]:
 o=s.objects[src];b=H['bounds']([o,*o.children_recursive],o.matrix_world.inverted());lo=b['minimumUnity'];hi=b['maximumUnity']
 check(all(lo[k]>=-scale[i]/2-1e-5 and hi[k]<=scale[i]/2+1e-5 for i,k in enumerate(('x','y','z'))),key+' visual contained in original collider',b)
book=s.objects['Elder_Functional_BookAnnotations'];b=H['bounds']([book,*book.children_recursive]);check(abs(b['minimumUnity']['y']-.8)<1e-5,'Open clue book sits exactly on cabinet top')
check('Mirror_Surface' not in [r['sourceName'] for r in layout['objects']],'No duplicate functional mirror in static export')
check(s.objects['Room_Roof_Optional'].hide_render is False,'Roof renders by default')
report={'scope':'Blender evaluated geometry, declared imported collider meshes, conservative AABB capsule walk graph and ray-vs-original-box. Unity execution is still required.','passed':not issues,'issues':issues,'checks':checks,'walkGridReachableCells':len(seen),'colliderMeshes':len(obstacles),'unityTested':False}
(OUT/'Geometry_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'passed':not issues,'issues':issues,'checks':len(checks),'walkCells':len(seen)}))
