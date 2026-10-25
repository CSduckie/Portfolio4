"""Add bedside furniture, adapt the existing Synty table, and make space in storage."""
import bpy, math, json
from pathlib import Path
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom')
H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
s=bpy.context.scene
assert s.name=='MOL_ChildhoodBedroom'
root=s.objects['MOL_SharedRoom_Root'];H.update(scene=s,root=root)
assert 'Child_BedsideTable_Root' not in s.objects
col=H['collection']('25_Childhood_Bedside')
M=bpy.data.materials
white=M['MOL_Desk_PaintedWhite'];oak=M['MOL_HoneyOak'];teal=M['CHILD_Backpack_Teal'];brass=M['MOL_BrushedBrass']
def empty(n,loc,parent=root):
 o=bpy.data.objects.new(n,None);col.objects.link(o);o.parent=parent;o.location=loc;o['decorative_only']=True;return o
def rod(n,a,b,r,ma,parent):
 o=H['rod'](n,a,b,r,ma,col);o.parent=parent;return o
def cyl(n,p,r,d,ma,parent,vertices=16):
 o=H['cylinder'](n,p,r,d,ma,col,vertices);o.parent=parent;return o

# Bake width into cabinet geometry and hinges, so open doors keep rigid proportions.
s.frame_set(1)
cab=s.objects['Child_Cabinet_Root'];oldx=cab.location.x;newx=.10;factor=.84
for o in cab.children:
 o.location.x*=factor
 if o.type=='MESH':
  o.data=o.data.copy()
  for v in o.data.vertices:v.co.x*=factor
  o.data.update()
cab.location.x=newx;cab['width_reduction_factor']=factor;cab['outer_width_m']=1.86*factor
cab['bedside_clearance_note']='Narrower body; baked mesh dimensions retain rigid animated doors'
coral=s.objects['Child_Box_04_Coral'];coral_old=coral.location.x
for o in s.objects:
 if o.type=='EMPTY' and o.name.startswith('Child_Box_'):
  o.location.x=newx+(o.location.x-oldx)*(1 if o.name=='Child_Box_Blocks' else factor)
for o in s.objects:
 if o.name.startswith('Child_Block_'):o.location.x+=newx-oldx
s.objects['Child_BubbleWand'].location.x+=coral.location.x-coral_old
tray=s.objects['Child_Box_Blocks_Cardboard'];tray.data=tray.data.copy()
for v in tray.data.vertices:
 if abs(v.co.x)>.64:v.co.x=math.copysign(.64+(abs(v.co.x)-.64)*.27,v.co.x)
tray.data.update()
s.objects['Child_Box_Blocks']['adjustment']='Only projecting cardboard flap tips tucked inward; interior and blocks retain their dimensions'

# Preserve body and drawer alignment from the original asset, with shared scale factors.
night=empty('Child_BedsideTable_Root',(-1.41,3.10,.015))
night['dimensions_m']=[.54,.45,.58];night['source_asset']='Assets/Synty/PolygonTown/Models/Props/SM_Prop_BedsideTable_01.fbx'
night['placement']='Between the bed and narrowed toy cabinet'
source=s.objects['SM_Prop_BedsideTable_01']
pts=[source.matrix_world@v.co for v in source.data.vertices]
lo=Vector([min(v[i] for v in pts) for i in range(3)]);hi=Vector([max(v[i] for v in pts) for i in range(3)])
scale=Vector((.54/(hi.x-lo.x),.45/(hi.y-lo.y),.58/(hi.z-lo.z)))
for srcname,name in [('SM_Prop_BedsideTable_01','Child_BedsideTable_Body'),('SM_Prop_BedsideTable_Drawer_01','Child_BedsideTable_Drawer')]:
 src=s.objects[srcname];pts=[src.matrix_world@v.co for v in src.data.vertices]
 verts=[(p.x*scale.x,p.y*scale.y,(p.z-lo.z)*scale.z) for p in pts]
 o=H['mesh'](name,verts,[tuple(f.vertices) for f in src.data.polygons],white,col);o.parent=night;o.data.materials.append(oak)
 for f in o.data.polygons:
  f.material_index=1 if (name.endswith('Body') and f.center.z>.542) or (name.endswith('Drawer') and f.index in [41,50,51,52,53]) else 0
 o['source_asset']='Assets/Synty/PolygonTown/Models/Props/'+srcname+'.fbx';o['asset_owner']='Synty Studios / existing project asset'

# Reuse the existing round dial and housing, then add twin bells and feet.
alarm=empty('Child_BedsideAlarm_Root',(-1.41,3.08,.595))
alarm['display_time']='10:10, decorative static hands';alarm['design']='Teal twin-bell alarm clock, cream dial and brass feet'
for src in s.objects['Child_DoorClock_Root'].children:
 if src.type!='MESH':continue
 verts=[]
 for v in src.data.vertices:
  p=src.matrix_local@v.co;verts.append((p.x*.43,p.y*.90,p.z*.43+.027))
 o=H['mesh'](src.name.replace('Child_DoorClock','Child_BedsideAlarm'),verts,[tuple(f.vertices) for f in src.data.polygons],None,col);o.parent=alarm
 for i,ma in enumerate(src.data.materials):o.data.materials.append(teal if src.name.endswith('Body') and i==0 else ma)
 for f in o.data.polygons:f.material_index=src.data.polygons[f.index].material_index
 o['source_asset']='Adapted existing Child_DoorClock round clock mesh'
# Feet sit flat on the tabletop; angled posts meet the lower housing.
for sign in [-1,1]:
 cyl('Child_BedsideAlarm_Foot_%s'%sign,(sign*.060,0,.0025),.014,.005,brass,alarm,12)
 rod('Child_BedsideAlarm_Leg_%s'%sign,(sign*.060,0,.005),(sign*.044,0,.043),.007,brass,alarm)
 rod('Child_BedsideAlarm_BellStem_%s'%sign,(sign*.047,0,.191),(sign*.065,0,.225),.005,brass,alarm)
 # Closed faceted dome, flaring at its lower rim.
 rings=[(.035,.217),(.035,.222),(.030,.236),(.018,.247),(.004,.251)]
 vs=[(sign*.066+r*math.cos(i*math.tau/16),r*math.sin(i*math.tau/16),z) for r,z in rings for i in range(16)]
 fs=[tuple(range(15,-1,-1))]
 for j in range(len(rings)-1):
  for i in range(16):fs.append((j*16+i,j*16+(i+1)%16,(j+1)*16+(i+1)%16,(j+1)*16+i))
 fs.append(tuple(range(64,80)))
 o=H['mesh']('Child_BedsideAlarm_Bell_%s'%sign,vs,fs,teal,col);o.parent=alarm
rod('Child_BedsideAlarm_HammerStem',(0,0,.205),(0,0,.245),.0035,brass,alarm)
o=cyl('Child_BedsideAlarm_Hammer',(0,0,.244),.008,.035,brass,alarm,12);o.rotation_euler.y=math.pi/2
# Discreet wind-up wheel at the rear of the case.
o=cyl('Child_BedsideAlarm_RearWinder',(0,.028,.115),.015,.016,brass,alarm,12);o.rotation_euler.x=math.pi/2
for o in list(bpy.data.objects):
 if o.get('bedside_inspection_asset'):bpy.data.objects.remove(o,do_unlink=True)
s.frame_set(36);bpy.context.view_layer.update()
name='Camera_Bedside';cd=bpy.data.cameras.new(name);cam=bpy.data.objects.new(name,cd);bpy.data.collections['99_Cameras'].objects.link(cam)
cam.location=(.05,-.75,2.38);H['aim'](cam,(-1.50,2.70,.90));cd.lens=43
cam=s.objects['Camera_ChildCabinet'];H['aim'](cam,(.10,3.18,1))
print(json.dumps({'nightstand':list(night.location),'nightstand_size':[.54,.45,.58],'cabinet_width':1.86*factor,'cabinet_x':newx,'alarm_height':.251,'objects':len(s.objects)}))
