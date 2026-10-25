"""Add six desk books and four books beside the chair, using existing book geometry.

Run once in the active childhood scene. Does not save or render the Blender file.
"""
import bpy, math, json
from pathlib import Path
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom')
P=BASE/'Childhood'
H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],
             'room_helpers','exec'),H)
s=bpy.context.scene
assert s.name=='MOL_ChildhoodBedroom',s.name
root=s.objects['MOL_SharedRoom_Root']
H.update(scene=s,root=root)
assert 'Child_Desk_NewBook_01' not in s.objects, 'New books already exist; do not duplicate.'
assert 'Child_Floor_NewBook_01' not in s.objects
col=H['collection']('28_Childhood_AdditionalBooks')
M=bpy.data.materials
source=s.objects['Child_FloorBook_01']
created=[]
supports={}
colors=[M['CHILD_Box_coral'],M['CHILD_Box_sage'],M['CHILD_Textile_Mustard'],
        M['CHILD_Block_Blue'],M['CHILD_Box_teal'],M['MOL_Linen']]

def vertices_world(o):
    return [o.matrix_world@v.co for v in o.data.vertices]

def bounds(o):
    ps=vertices_world(o)
    return [[min(p[i] for p in ps),max(p[i] for p in ps)] for i in range(3)]

def top_of(parent):
    bpy.context.view_layer.update()
    candidates=[o for o in [parent]+list(parent.children_recursive) if o.type=='MESH']
    return max(bounds(o)[2][1] for o in candidates)

def book(name,xy,z,angle,size,color,support):
    o=source.copy();o.data=source.data.copy();col.objects.link(o);o.name=name
    o.animation_data_clear();o.parent=root;o.matrix_parent_inverse=Matrix.Identity(4)
    o.location=(xy[0],xy[1],z);o.rotation_euler=(0,0,math.radians(angle));o.scale=(1,1,1)
    lo=Vector([min(v.co[i] for v in source.data.vertices) for i in range(3)])
    hi=Vector([max(v.co[i] for v in source.data.vertices) for i in range(3)])
    origin=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
    for v in o.data.vertices:
        v.co=Vector([(v.co[i]-origin[i])*size[i]/(hi[i]-lo[i]) for i in range(3)])
    o.data.materials[0]=color;o.data.update();o.hide_render=False;o.hide_set(False)
    o['decorative_only']=True
    o['placement']='Stacked on writing desk' if name.startswith('Child_Desk_') else 'Beside desk chair'
    o['support_object']=support.name if support else 'Floor_OakPlanks'
    o['asset_source']='Reused existing Child_FloorBook_01 / Synty SM_Prop_Book_01 mesh'
    o['authored_size_m']=list(size)
    supports[name]={'support':o['support_object'],'support_z':z-.0005}
    created.append(o)
    bpy.context.view_layer.update()
    return o

# Rear stack: three more books, while keeping the lamp and open reader unobstructed.
stack=s.objects['Child_DeskBookStack_Root']
previous=stack
for index,(dx,dy,angle,size,color) in enumerate([
    (.002,-.003,1,(.272,.222,.027),colors[0]),
    (-.002,.001,-2,(.263,.216,.024),colors[1]),
    (.001,-.002,2,(.268,.218,.030),colors[2]),
],1):
    previous=book('Child_Desk_NewBook_%02d'%index,(2.58+dx,3.24+dy),top_of(previous)+.0005,
                  angle,size,color,previous)

# Existing right-front book becomes a compact second stack, away from the ruler and cup.
previous=s.objects['Child_Desk_ExtraBook_04']
for index,(dx,dy,angle,size,color) in enumerate([
    (-.002,.002,-6,(.252,.214,.023),colors[3]),
    (.003,0,-10,(.247,.209,.028),colors[4]),
    (0,.002,-7,(.250,.211,.024),colors[5]),
],4):
    previous=book('Child_Desk_NewBook_%02d'%index,(3.66+dx,2.80+dy),top_of(previous)+.0005,
                  angle,size,color,previous)

# Four additions grouped beside the chair, leaving the central room circulation clear.
support=s.objects['Child_FloorBook_01']
book('Child_Floor_NewBook_01',(2.015,1.920),top_of(support)+.0005,-13,
     (.248,.205,.024),colors[4],support)
book('Child_Floor_NewBook_02',(1.780,1.600),.0155,-10,
     (.260,.215,.026),colors[3],None)
right=book('Child_Floor_NewBook_03',(3.220,1.850),.0155,12,
           (.280,.230,.025),colors[1],None)
book('Child_Floor_NewBook_04',(3.222,1.848),top_of(right)+.0005,7,
     (.257,.214,.022),colors[0],right)

# Focused geometry verification. Expected supports only touch, so they do not penetrate.
def geom(o):
    ps=vertices_world(o)
    return bounds(o),BVHTree.FromPolygons(ps,[tuple(f.vertices) for f in o.data.polygons])

def penetrating_bounds(a,b):
    return all(min(a[i][1],b[i][1])-max(a[i][0],b[i][0])>1e-5 for i in range(3))

bpy.context.view_layer.update()
new_names={o.name for o in created}
others=[o for o in s.objects if o.type=='MESH' and not o.hide_render and o.name not in new_names
        and not o.name.startswith('Presentation')]
other_geom={o.name:geom(o) for o in others}
new_geom={o.name:geom(o) for o in created}
intersections=[]
for o in created:
    a,ta=new_geom[o.name]
    for name,(b,tb) in other_geom.items():
        if penetrating_bounds(a,b) and ta.overlap(tb):intersections.append([o.name,name])
for i,o in enumerate(created):
    a,ta=new_geom[o.name]
    for other in created[i+1:]:
        b,tb=new_geom[other.name]
        if penetrating_bounds(a,b) and ta.overlap(tb):intersections.append([o.name,other.name])

placement_issues=[]
records=[]
for o in created:
    b=new_geom[o.name][0];support=supports[o.name]
    if abs(b[2][0]-support['support_z']-.0005)>.00001:
        placement_issues.append([o.name,'Unexpected support gap',b[2][0],support])
    if o.name.startswith('Child_Desk_'):
        if not (b[0][0]>=1.825 and b[0][1]<=3.875 and b[1][0]>=2.60 and b[1][1]<=3.40):
            placement_issues.append([o.name,'Desk footprint exceeded',b])
    elif not (b[0][0]>1.60 and b[0][1]<3.40 and b[1][0]>1.35 and b[1][1]<2.10):
        placement_issues.append([o.name,'Chair-side placement exceeded',b])
    records.append({'name':o.name,'bounds_world':b,'parent':o.parent.name,**support})

report={'passed':not intersections and not placement_issues,'additional_desk_books':6,
        'additional_floor_books':4,'floor_book_total':7,'intersections':intersections,
        'placement_issues':placement_issues,'books':records}
(P/'Additional_Books_Checks.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
s['childhood_additional_books']='Six more desk books in two stacks; four more floor books beside chair; seven floor books total'
print(json.dumps(report,ensure_ascii=False))
assert report['passed'], 'Book placement checks failed: '+json.dumps(report,ensure_ascii=False)
