"""Larger enclosed block box, folding paper lids, aligned mirror and hidden roof."""
import bpy,bmesh,math,json
from pathlib import Path
from mathutils import Vector,Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom');P=BASE/'Childhood';H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
s=bpy.context.scene;root=s.objects['MOL_SharedRoom_Root'];H.update(scene=s,root=root)
assert s.name=='MOL_ChildhoodBedroom' and 'Child_BlockBox_Flap_Front' not in s.objects
s.frame_set(1)
col=H['collection']('27_Childhood_AnimatedBoxes')
M=bpy.data.materials;kraft=M['CHILD_Box_kraft'];inner=M['CHILD_Box_inner'];paper=M['CHILD_Box_label'];ink=M['CHILD_Box_ink'];coral=M['CHILD_Box_coral']
def empty(n,loc,parent):
 o=bpy.data.objects.new(n,None);col.objects.link(o);o.parent=parent;o.location=loc;return o
def cube(n,loc,size,ma,parent,bevel=0):
 o=H['cube'](n,loc,size,ma,col,bevel);o.parent=parent;return o

box=s.objects['Child_Box_Blocks'];old=s.objects['Child_Box_Blocks_Cardboard'];bpy.data.objects.remove(old,do_unlink=True)
w,d,h,t=1.33,.40,.25,.012
# A hollow paperboard shell: inner floor remains at .015, beneath the existing liner.
vs=[]
for x,y,z in [(w/2,d/2,0),(w/2,d/2,h),(w/2-t,d/2-t,h),(w/2-t,d/2-t,.015)]:
 vs.extend([(-x,-y,z),(x,-y,z),(x,y,z),(-x,y,z)])
fs=[(3,2,1,0)]
for k in range(3):
 for i in range(4):fs.append((k*4+i,k*4+(i+1)%4,(k+1)*4+(i+1)%4,(k+1)*4+i))
fs.append((12,13,14,15))
body=H['mesh']('Child_Box_Blocks_Cardboard',vs,fs,kraft,col);body.parent=box;body.data.materials.append(inner)
for f in body.data.polygons:f.material_index=1 if f.index>=9 else 0
bm=bmesh.new();bm.from_mesh(body.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(body.data);bm.free()
liner=s.objects['Child_Box_Blocks_BaseLiner']
for v in liner.data.vertices:v.co.x*=1.30/1.14;v.co.y*=.37/.30
liner.data.update()
box['authored_dimensions_m']=[w,d,h];box['inner_dimensions_m']=[w-2*t,d-2*t,h-.021]
box['kind']='Deep hollow cardboard box, four individually hinged fold-over flaps'
box['adjustment']='Larger interior and height enclose all five original 20 cm blocks without resizing them'
body['source_asset']='Reworked existing cardboard tray into a deeper hollow cardboard shell'
# Long outer flaps leave a narrow center seam; side dust flaps fold underneath them.
for name,y,sign in [('Front',-.20,1),('Back',.20,-1)]:
 hinge=empty('Child_BlockBox_Flap_'+name,(0,y,.259),box)
 hinge['motion_axis']='local X';hinge['open_angle_degrees']=85*sign
 leaf=cube('Child_BlockBox_FlapPanel_'+name,(0,sign*.100,.003),(1.33,.197,.006),kraft,hinge,.001)
 leaf.data.materials.append(inner)
 for f in leaf.data.polygons:
  if f.normal.z<-.5:f.material_index=1
 # Narrow scoring strip makes the fold line readable in the low-poly material style.
 cube('Child_BlockBox_FoldScore_'+name,(0,sign*.006,.0065),(1.30,.003,.0005),inner,hinge)
for name,x,sign in [('Left',-.665,1),('Right',.665,-1)]:
 hinge=empty('Child_BlockBox_Flap_'+name,(x,0,.250),box)
 hinge['motion_axis']='local Y';hinge['open_angle_degrees']=-80*sign
 cube('Child_BlockBox_FlapPanel_'+name,(sign*.060,0,.003),(.120,.374,.006),inner,hinge,.001)
cube('Child_BlockBox_FrontLabel',(0,-.201,.115),(.26,.0015,.09),paper,box)
for i,width in enumerate([.13,.19,.10]):cube('Child_BlockBox_LabelLine_%02d'%i,(-.018,-.202,.14-i*.022),(width,.0005,.004),ink,box)
for sign in [-1,1]:cube('Child_BlockBox_CornerTape_%s'%sign,(sign*.61,-.201,.125),(.026,.0012,.21),inner,box)

# The red box closes fully, with two short lids that clear the shelf above.
red=s.objects['Child_Box_04_Coral'];old=s.objects['Child_Box_04_Coral_Lid'];bpy.data.objects.remove(old,do_unlink=True)
front=s.objects['Child_Box_04_Coral_Front']
for v in front.data.vertices:v.co.z*=.128/.088
front.location.z=.076;front.data.update()
for name,y,sign in [('Front',-.17,1),('Back',.17,-1)]:
 hinge=empty('Child_BubbleBox_Flap_'+name,(0,y,.143),red)
 hinge['motion_axis']='local X';hinge['open_angle_degrees']=85*sign
 leaf=cube('Child_BubbleBox_FlapPanel_'+name,(0,sign*.085,.003),(.514,.168,.006),coral,hinge,.001)
 leaf.data.materials.append(inner)
 for f in leaf.data.polygons:
  if f.normal.z<-.5:f.material_index=1
red['kind']='Hollow red paperboard box with two short hinged lids';red['animation_note']='Short front/back leaves open inside the shelf clearance'

# Keep the mirror vertical and parallel to the east wall. Consolidate transforms around
# the frame center and nudge the mounting position 20 cm toward the middle of the wall.
mirror=s.objects['Mirror_WallMount'];bpy.context.view_layer.update()
oldworld={o.name:o.matrix_world.copy() for o in mirror.children if o.type=='MESH'}
mirror.location=(4.08,-.45,1.305);mirror.rotation_euler=(0,0,-math.pi/2);mirror.scale=(1,1,1)
bpy.context.view_layer.update();inv=mirror.matrix_world.inverted();translation=Matrix.Translation((0,.20,0))
for name,world in oldworld.items():
 o=s.objects[name];o.data=o.data.copy();transform=inv@translation@world
 for v in o.data.vertices:v.co=transform@v.co
 o.location=(0,0,0);o.rotation_euler=(0,0,0);o.scale=(1,1,1);o.matrix_parent_inverse=Matrix.Identity(4);o.data.update()
mirror['alignment']='Vertical, wall-parallel, central pivot; adjusted 0.20m along wall toward the center'

roofcol=H['collection']('29_Optional_Roof_Hidden')
roof=H['cube']('Room_Roof_Optional',(-.05,0,3.28),(9.04,7.94,.16),M['MOL_IvoryTrim'],roofcol)
roof['default_hidden']=True;roof['visibility_help']='Outliner: enable eye and render-camera icon to include the roof; hidden by default in viewport and renders'
roof['description']='Solid removable ceiling/roof slab, lower face at wall height 3.20m'
roof.hide_set(True);roof.hide_render=True
for name,loc,target,lens in [
 ('Camera_BlockBox',(.10,1.30,1.16),(.10,3.29,.78),52),
 ('Camera_MirrorStraight',(-2.0,-.45,1.305),(4.005,-.45,1.305),34),
]:
 cd=bpy.data.cameras.new(name);cam=bpy.data.objects.new(name,cd);bpy.data.collections['99_Cameras'].objects.link(cam);cam.location=loc;H['aim'](cam,target);cd.lens=lens
bpy.context.view_layer.update()
print(json.dumps({'block_box_outer_size':[w,d,h],'block_box_inner_size':list(box['inner_dimensions_m']),'mirror_position':list(mirror.location),'roof_hidden':roof.hide_get() and roof.hide_render,'objects':len(s.objects)}))
