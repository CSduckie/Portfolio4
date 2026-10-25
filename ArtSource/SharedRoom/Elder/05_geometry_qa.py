"""Model-only checks. Does not assert Unity physics or runtime acceptance."""
import bpy,json,math,collections
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder');OUT=Path('E:/Portfolio4/Documentation/Verification/ElderRoom_20261024')
H={'__name__':'helpers'};exec(compile((BASE.parent/'Adult/06_export_room.py').read_text(encoding='utf-8'),'helpers','exec'),H)
s=bpy.context.scene;bpy.context.view_layer.update();layout=json.loads((BASE/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
revision=int(s.get('elder_room_revision',1))
if revision>=2:OUT=OUT/('Revision'+str(revision));OUT.mkdir(exist_ok=True)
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
if revision==2:targets.extend([('WheelchairViewingPoint',-2.3,2.9),('ReclinerViewingPoint',3.3,6.6)])
if revision>=3:targets.extend([('WheelchairViewingPoint',-4.5,3.4),('RockingChairViewingPoint',3.3,7.0)])
if revision>=5:
 pcview=layout['computerCorner']['viewingPointUnity']
 check(abs(pcview['x']+4)<1e-5 and abs(pcview['y']-.05)<1e-5 and abs(pcview['z']-6.5)<1e-5,'Computer corner declares approved viewing point',pcview)
 targets.append(('ComputerDeskViewingPoint',pcview['x'],pcview['z']))
elif revision>=4:targets.append(('ComputerDeskViewingPoint',2.1,1.55))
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
if int(s.get('elder_room_revision',1))>=2:
 old=json.loads((BASE/'Revision_BeforeReclinerWheelchair/UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
 before=next(x for x in old['objects'] if x['sourceName']=='WritingDesk_Top')['boundsUnity']
 after=H['bounds']([s.objects['WritingDesk_Top']])
 before_sizes=sorted(before['sizeUnity'][k] for k in ('x','z'));after_sizes=sorted(after['sizeUnity'][k] for k in ('x','z'))
 check(all(abs(a/b-1.2)<1e-4 for a,b in zip(after_sizes,before_sizes)),'Desk tabletop both horizontal dimensions increased exactly 20% independent of rigid yaw',{'before':before,'after':after})
 check(abs(after['maximumUnity']['y']-.80)<1e-5,'Desk top remains at .80m')
 cb=H['bounds']([s.objects['Chair_Desk']]);chair_axis='z' if revision>=5 else 'x';gap=cb['minimumUnity'][chair_axis]-after['maximumUnity'][chair_axis]
 check(gap>.10,'Desk chair has at least 10cm from enlarged table edge',gap)
 if revision>=5:
  previous=json.loads((BASE/'Revision_BeforeAdultCornerAlignment/UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
  previous_roots={r['rootPath']:r for r in previous['relocations']};current_roots={r['rootPath']:r for r in layout['relocations']}
  check(len(current_roots)==len(layout['relocations'])==4 and set(current_roots)==set(previous_roots),'Exactly four original functional roots retained')
  previous_top=next(r for r in previous['objects'] if r['sourceName']=='WritingDesk_Top')['boundsUnity']
  old_cx=(previous_top['minimumUnity']['x']+previous_top['maximumUnity']['x'])/2
  old_cz=(previous_top['minimumUnity']['z']+previous_top['maximumUnity']['z'])/2
  def white_position(p):return {'x':2.15-(p['z']-old_cz),'y':p['y'],'z':-.4+(p['x']-old_cx)}
  def close_position(a,b):return all(abs(a[k]-b[k])<1e-5 for k in ('x','y','z'))
  moved_keys={'positionUnity','standingRootUnity','standingEyeUnity','aimUnity'}
  changes=layout['revisionChanges'];changed={r['name']:r for r in changes['changedObjects']}
  for path,r in current_roots.items():
   if path not in previous_roots:continue
   original=previous_roots[path];name=path.split('/')[-1]
   if name in ('ProjectionBlock_Long','ProjectionBlock_Longer'):
    check(set(r)==set(original) and all(r[k]==original[k] for k in original if k not in moved_keys),path+' retains every non-position functional contract and home-update policy')
    for key in moved_keys:check(close_position(r[key],white_position(original[key])),path+' '+key+' follows approved white-table rigid relocation')
    preview_name='Elder_Preview_'+name;record=changed.get(preview_name)
    unchanged_basis=record is not None and all(abs(record['afterWorldMatrixBlender'][i][j]-record['beforeWorldMatrixBlender'][i][j])<1e-6 for i in range(3) for j in range(3))
    check(unchanged_basis,path+' preview changes position only and preserves original rotation/scale')
    if record:
     check(all(abs(s.objects[preview_name].matrix_world[i][j]-record['beforeWorldMatrixBlender'][i][j])<1e-6 for i in range(3) for j in range(3)),path+' actual preview rotation/scale matches frozen original basis')
    p=r['positionUnity'];size=r['preserveBoxColliderSize']
    footprint={k:[p[k]-size[k]/2,p[k]+size[k]/2] for k in ('x','z')}
    supported=all(footprint[k][0]>=after['minimumUnity'][k]-1e-5 and footprint[k][1]<=after['maximumUnity'][k]+1e-5 for k in ('x','z'))
    check(supported,path+' complete unchanged Cube footprint lies on white tabletop',{'footprint':footprint,'tabletop':after})
   else:check(r==original,path+' complete position/standing/home/Body contract unchanged')
  check(changes.get('functionalRootRotationScaleUnchanged') is True and changes.get('projectionParametersUnchanged') is True,'Revision5 explicitly preserves functional root rotation/scale and scalar projection parameters')
 else:
  check(all(r['positionUnity']==o['positionUnity'] and r['updateHomePosition']==o['updateHomePosition'] for r,o in zip(layout['relocations'],old['relocations'])),'All four functional positions and home policies unchanged from revision1')
 def branch(name):
  r=s.objects[name];return [o for o in [r,*r.children_recursive] if o.type=='MESH']
 wheel=branch('Elder_Wheelchair_Root');wb=H['bounds'](wheel);wc=H['bounds']([o for o in wheel if o.get('unity_collider')=='mesh'])
 check(all(wc['minimumUnity'][k]<=wb['minimumUnity'][k]+1e-5 and wc['maximumUnity'][k]>=wb['maximumUnity'][k]-1e-5 for k in ('x','y','z')),'Wheelchair collider aggregate covers complete visible envelope including footrests/push handles',{'visible':wb,'colliders':wc})
 check(wb['minimumUnity']['y']>=-.002 and wb['minimumUnity']['y']<=.01,'Wheelchair wheels touch finished floor',wb['minimumUnity']['y'])
 bed=H['bounds']([s.objects['Bed_Main']]);bedgap=wb['minimumUnity']['z']-bed['maximumUnity']['z']
 check(bedgap>=.25,'Wheelchair stays at least 25cm clear of bed',bedgap)
 chair_root='Elder_RockingChair_Root' if revision>=3 else 'Elder_Recliner_Root'
 rb=H['bounds'](branch(chair_root))
 check(rb['minimumUnity']['x']>=3.7 and rb['maximumUnity']['x']<=5.0 and rb['maximumUnity']['z']<8.6455,chair_root+' fits outside mirror corridor and inside wall',rb)
 if revision==2:check(rb['sizeUnity']['z']>2.2,'Recliner visibly extends beyond 2.2m for sloped back and leg support',rb['sizeUnity']['z'])
 else:
  check('Elder_Recliner_Root' not in s.objects,'Recliner removed and replaced by rocking chair')
  check(rb['sizeUnity']['z']<1.85,'Rocking chair has compact footprint without recliner legrest',rb['sizeUnity']['z'])
  gap=wb['minimumUnity']['x']-layout['roomInteriorBoundsUnity']['xMin']
  check(.08<gap<.20,'Wheelchair parked against left wall with 8-20cm rear clearance',gap)
  front=s.objects['Elder_Wheelchair_Root'].matrix_world.to_3x3()@Vector((0,1,0))
  check(front.x>.999 and abs(front.y)<.001,'Wheelchair front faces into room (+X)',list(front))
  rails=[o for o in branch(chair_root) if o.get('rocking_rail')]
  check(len(rails)==2,'Rocking chair has two curved wooden rocking rails')
  for rail in rails:
   rbb=H['bounds']([rail]);check(abs(rbb['minimumUnity']['y'])<.002 and rail.get('unity_collider')=='mesh',rail.name+' rests on floor and is collidable',rbb)
 def overlap(a,b):
  return all(min(a['maximumUnity'][k],b['maximumUnity'][k])-max(a['minimumUnity'][k],b['minimumUnity'][k])>.004 for k in ('x','y','z'))
 for other in ['Elder_Bookshelf','Elder_TeaTable_Root','Elder_FloorLamp_Root']:
  bad=[]
  for a in branch(chair_root):
   ab=H['bounds']([a])
   for b in branch(other):
    if overlap(ab,H['bounds']([b])):bad.append([a.name,b.name])
  check(not bad,chair_root+' avoids solid intersection with '+other,bad)
if revision>=4:
 newroot=s.objects['Elder_ComputerCorner_Root'];newnames={o.name for o in [newroot,*newroot.children_recursive]}
 table=[o for o in newroot.children_recursive if o.type=='MESH' and o.get('elder_reuse_source_object','').split('.')[0]=='StudentV3_ComputerDesk_Top']
 check(len(table)==1,'Computer desk has exactly one reused tabletop')
 if table:
  tb=H['bounds'](table)
  check(abs(tb['maximumUnity']['y']-.78)<.0001,'Computer desk tabletop is 78cm high',tb)
  if revision>=5:
   check(abs(tb['sizeUnity']['x']-.80)<.002 and abs(tb['sizeUnity']['z']-2.25)<.002,'Rotated computer desk preserves .80m X by 2.25m Z tabletop',tb['sizeUnity'])
   adult=json.loads((BASE.parent/'Adult/UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
   adult_top=next(r for r in adult['objects'] if r['sourceName']=='Adult_WorkDesk_Top')['boundsUnity']
   corner={'x':adult_top['minimumUnity']['x'],'y':0,'z':adult_top['maximumUnity']['z']}
   check(abs(tb['minimumUnity']['x']-corner['x'])<1e-4 and abs(tb['maximumUnity']['z']-corner['z'])<1e-4,'Computer tabletop rear outer corner exactly aligns with formal Adult tabletop',{'adultCornerUnity':corner,'elderTabletop':tb})
   declared_corner=layout['computerCorner']['adultCornerAlignment']['backOuterCornerUnity']
   check(close_position(declared_corner,corner),'Manifest Adult corner agrees with source room')
   front=newroot.matrix_world.to_3x3()@Vector((0,1,0));front.normalize()
   check(front.x>.999 and abs(front.y)<.001 and abs(front.z)<.001,'Computer desk front faces into room (+X)',list(front))
  else:
   check(abs(tb['sizeUnity']['x']-2.25)<.002 and abs(tb['sizeUnity']['z']-.80)<.002,'Computer desk tabletop is 2.25m wide and .80m deep',tb['sizeUnity'])
   check(tb['minimumUnity']['z']>-1.0 and tb['minimumUnity']['z']<- .90,'Computer desk clears front-wall skirting',tb['minimumUnity']['z'])
 chair=s.objects['Elder_ComputerDesk_Chair'];chb=H['bounds']([chair,*chair.children_recursive])
 check(abs(chb['minimumUnity']['y'])<.002,'Computer chair wheels rest on floor',chb)
 if revision>=5:
  interior=layout['roomInteriorBoundsUnity'];mirror_zone=next(z for z in layout['clearances'] if z['id']=='mirror')
  check(chb['maximumUnity']['x']<mirror_zone['xMin'] and chb['minimumUnity']['x']>interior['xMin'] and chb['minimumUnity']['z']>interior['zMin'] and chb['maximumUnity']['z']<interior['zMax'],'Computer chair remains left of mirror corridor and inside room',chb)
 else:check(chb['maximumUnity']['z']<1.12,'Computer chair stays outside main route',chb['maximumUnity']['z'])
 baseline=json.loads((BASE/'Revision_BeforeComputerDesk/UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
 oldnames={r['sourceName'] for r in baseline['objects']}
 newrows=[r for r in layout['objects'] if r['type']=='MESH' and r['sourceName'] in newnames]
 oldrows=[r for r in layout['objects'] if r['type']=='MESH' and r['collider']=='mesh' and r['sourceName'] in oldnames]
 bad=[[a['sourceName'],b['sourceName']] for a in newrows for b in oldrows if overlap(a['boundsUnity'],b['boundsUnity'])]
 check(not bad,'New computer furniture avoids all pre-existing solid imported meshes',bad)
 check(not any('MirrorFeed' in o.name for o in newroot.children_recursive),'Computer has no duplicated mirror-feed surface or binding')
 if revision>=5:
  skirting=[o for o in s.objects if o.type=='MESH' and o.name.startswith('Skirting_')]
  moved_visuals=branch('Elder_ComputerCorner_Root')+branch('Desk_Main')+[s.objects['Chair_Desk']]+branch('Elder_DeskLamp')
  def visual_intersection(a,b,tolerance=.0005):
   return all(min(a['maximumUnity'][k],b['maximumUnity'][k])-max(a['minimumUnity'][k],b['minimumUnity'][k])>tolerance for k in ('x','y','z'))
  trim_bounds=[(o.name,H['bounds']([o])) for o in skirting];bad=[]
  for o in moved_visuals:
   ob=H['bounds']([o])
   for name,b in trim_bounds:
    if visual_intersection(ob,b):bad.append([o.name,name])
  check(bool(skirting) and not bad,'Moved computer/white desk/chairs/lamp avoid all visible skirting, including noncollidable trim',bad)
  lamp_bounds=[(o.name,H['bounds']([o])) for o in branch('Elder_DeskLamp')]
  for r in layout['relocations']:
   if r['support']!='template_desk':continue
   p=r['positionUnity'];size=r['preserveBoxColliderSize']
   cube={'minimumUnity':{k:p[k]-size[k]/2 for k in ('x','y','z')},'maximumUnity':{k:p[k]+size[k]/2 for k in ('x','y','z')}}
   bad=[name for name,b in lamp_bounds if visual_intersection(cube,b,.0001)]
   lamp_gap=min(math.hypot(max(cube['minimumUnity']['x']-b['maximumUnity']['x'],b['minimumUnity']['x']-cube['maximumUnity']['x'],0),max(cube['minimumUnity']['z']-b['maximumUnity']['z'],b['minimumUnity']['z']-cube['maximumUnity']['z'],0)) for name,b in lamp_bounds)
   check(not bad and lamp_gap>.05,r['rootPath']+' unchanged Cube avoids lamp and has over5cm horizontal gap',{'intersections':bad,'horizontalGapMetres':lamp_gap})
report={'revision':int(s.get('elder_room_revision',1)),'scope':'Fresh Blender evaluated geometry, declared imported collider meshes, conservative AABB capsule walk graph and ray-vs-original-box. Unity execution is still required.','passed':not issues,'issues':issues,'checks':checks,'walkGridReachableCells':len(seen),'standingHeightObstacleCount':len(obstacles),'declaredMeshColliderCount':sum(r['type']=='MESH' and r['collider']=='mesh' for r in layout['objects']),'unityTested':False}
(OUT/'Geometry_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'passed':not issues,'issues':issues,'checks':len(checks),'walkCells':len(seen)}))
