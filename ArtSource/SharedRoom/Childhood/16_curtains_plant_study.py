"""Sill-length curtains, grass on game cabinet, books beside chair and on desk."""
import bpy,math,json
from pathlib import Path
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom');P=BASE/'Childhood'
H={};exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
s=bpy.context.scene;root=s.objects['MOL_SharedRoom_Root'];H.update(scene=s,root=root)
assert s.name=='MOL_ChildhoodBedroom' and 'Child_WindowCurtains_Root' not in s.objects
M=bpy.data.materials;cream=M['CHILD_Textile_Cream'];oak=M['MOL_HoneyOak'];teal=M['CHILD_Box_teal'];paper=M['CHILD_Art_Paper']
curtaincol=H['collection']('22_Childhood_Curtains');plantcol=H['collection']('23_Childhood_PottedGrass');bookcol=H['collection']('24_Childhood_DeskBooks')
def empty(n,loc,col,parent=root):
 o=bpy.data.objects.new(n,None);col.objects.link(o);o.parent=parent;o.location=loc;return o
def lin(h):
 vs=[int(h[i:i+2],16)/255 for i in (0,2,4)];return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in vs)
def mat(n,h):return H['material'](n,lin(h),.91)
leaf=mat('CHILD_PottedGrass_Leaf','7B965F');leaflight=mat('CHILD_PottedGrass_LeafLight','97AC77');potmat=mat('CHILD_PottedGrass_Pot','BD8467')
soil=M['MOL_Walnut']

# Reuse the open curtain asset, spreading the pair without stretching the folds sideways.
src=bpy.data.objects['SM_Bld_House_Window_Curtains_01'];pts=[src.matrix_world@v.co for v in src.data.vertices]
lo=Vector([min(p[i] for p in pts) for i in range(3)]);hi=Vector([max(p[i] for p in pts) for i in range(3)]);center=(lo+hi)/2
fabricids=set(v for f in list(src.data.polygons)[:204] for v in f.vertices)
vs=[]
for i,p in enumerate(pts):
 x=(p.x-center.x)*3.90/(hi.x-lo.x)
 if i in fabricids:
  x=(p.x-.69889)*.56/.36184-1.62 if p.x<center.x else (p.x-1.846325)*.56/.36183+1.62
 vs.append((x,(p.y-center.y)*.13/(hi.y-lo.y),(p.z-lo.z)*1.97/(hi.z-lo.z)))
curtains=empty('Child_WindowCurtains_Root',(-4.02,1.50,1.04),curtaincol);curtains.rotation_euler.z=math.pi/2
curtains['description']='Warm ivory curtains tied back on both sides, ending above the sill, preserving daylight and bed clearance'
curtains['source_asset']='Assets/Synty/PolygonTown/Models/Buildings/SM_Bld_House_Window_Curtains_01.fbx'
curtains['asset_owner']='Synty Studios / existing project assets'
o=H['mesh']('Child_WindowCurtains_DrapesAndRod',vs,[tuple(f.vertices) for f in src.data.polygons],cream,curtaincol);o.parent=curtains
for ma in [teal,oak]:o.data.materials.append(ma)
uv=src.data.uv_layers.active
for f in o.data.polygons:
 sf=src.data.polygons[f.index];u=sum(uv.data[k].uv.x for k in sf.loop_indices)/len(sf.loop_indices)
 f.material_index=0 if u>.25 else 1 if u>.13 else 2
# Small supports connect the curtain rod to the wall.
for sign in [-1,1]:
 r=H['rod']('Child_CurtainMount_%s'%sign,(sign*1.76,0,1.908),(sign*1.76,.210,1.908),.012,oak,curtaincol);r.parent=curtains
 p=H['cube']('Child_CurtainMountPlate_%s'%sign,(sign*1.76,.218,1.908),(.052,.018,.052),oak,curtaincol,.003);p.parent=curtains

# The project's narrow-leaf potted plant is a grass-like shape at a tabletop scale.
src=bpy.data.objects['SM_Prop_PotPlant_04'];pts=[src.matrix_world@v.co for v in src.data.vertices]
lo=Vector([min(p[i] for p in pts) for i in range(3)]);hi=Vector([max(p[i] for p in pts) for i in range(3)]);center=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z));ratio=.50/(hi.z-lo.z)
plant=empty('Child_PottedGrass_Root',(-3.83,-1.28,.995),plantcol)
o=H['mesh']('Child_PottedGrass',[tuple((p-center)*ratio) for p in pts],[tuple(f.vertices) for f in src.data.polygons],potmat,plantcol);o.parent=plant
for ma in [soil,leaf,leaflight]:o.data.materials.append(ma)
for f in o.data.polygons:f.material_index=1 if 12<=f.index<=17 else (3 if f.index%4==0 else 2) if f.index>=42 else 0
plant['source_asset']='Assets/Synty/PolygonTown/Models/Props/SM_Prop_PotPlant_04.fbx';plant['asset_owner']='Synty Studios / existing project assets';plant['support']='Child_GameCabinet_Body top at world z .995'

# Move the existing three books; the count remains deliberately small.
for name,loc,angle in [('Child_FloorBook_01',(2.02,1.92,.016),-18),('Child_FloorBook_02',(2.14,1.48,.016),24),('Child_FloorBook_03_Open',(2.78,1.53,.016),-26)]:
 o=s.objects[name];o.location=loc;o.rotation_euler.z=math.radians(angle);o['placement']='On floor beside writing-desk chair'

# Four additional closed books: three stacked at the back and one beside the homework.
src=s.objects['Child_FloorBook_01'];stack=empty('Child_DeskBookStack_Root',(2.58,3.24,.815),bookcol)
def book(name,parent,loc,angle,color,sx=1,sy=1,sz=1):
 o=src.copy();o.data=src.data.copy();bookcol.objects.link(o);o.name=name;o.parent=parent;o.location=loc;o.rotation_euler.z=math.radians(angle)
 for v in o.data.vertices:v.co.x*=sx;v.co.y*=sy;v.co.z*=sz
 o.data.materials[0]=color;o['placement']='Writing desk';o['decorative_only']=True;return o
z=0
for i,(angle,color,sx,sy,sz) in enumerate([(-2,M['CHILD_Block_Blue'],1.03,1.02,1.25),(3,M['CHILD_Textile_Mustard'],.96,.98,1.05),(-4,teal,1,1,1.15)],1):
 o=book('Child_Desk_ExtraBook_%02d'%i,stack,(0,0,z),angle,color,sx,sy,sz);z+=.022*sz+.001
 # Small cream spine marks make the closed volumes read clearly as school books.
 p=H['cube']('Child_Desk_ExtraBookLabel_%02d'%i,(-.080,-.116*sy,.011*sz),(.032,.0015,.010*sz),paper,bookcol);p.parent=o
single=book('Child_Desk_ExtraBook_04',root,(3.66,2.80,.815),-8,M['CHILD_Box_coral'],.93,.98,1.05)
p=H['cube']('Child_Desk_ExtraBook_CoverPanel',(0,0,.0234),(.18,.11,.0005),paper,bookcol,.001);p.parent=single
for k,w in enumerate([.11,.07]):
 p=H['cube']('Child_Desk_ExtraBook_CoverLine_%02d'%k,(0,.014-k*.025,.0238),(w,.006,.0004),M['CHILD_Box_ink'],bookcol);p.parent=single

# Clean up only this step's inspection imports and scratch preview scene.
pv=bpy.data.scenes.get('_CurtainPlant_Preview')
if pv:
 for ob in list(pv.objects):bpy.data.objects.remove(ob,do_unlink=True)
 bpy.data.scenes.remove(pv)
for ob in list(bpy.data.objects):
 if ob.get('refine_source_asset'):bpy.data.objects.remove(ob,do_unlink=True)
for name,loc,target,lens in [
 ('Camera_WindowCurtains',(-.30,-.65,2.45),(-4.05,1.50,1.78),33),
 ('Camera_StudyExpanded',(1.10,.03,2.27),(2.62,2.35,.55),32),
 ('Camera_FloorBooks',(1.48,.42,1.80),(2.48,2.00,.33),38),
 ('Camera_GameCabinet',(-1.65,-.90,1.60),(-3.82,-1.34,.88),43),
 ('Camera_LibraryStorage',(-.35,.16,2.15),(-3.86,-2.02,.98),35),
]:
 c=s.objects.get(name)
 if c is None:
  cd=bpy.data.cameras.new(name);c=bpy.data.objects.new(name,cd);bpy.data.collections['99_Cameras'].objects.link(c)
 c.location=loc;c.data.lens=lens;H['aim'](c,target)
bpy.context.view_layer.update()
s['childhood_study_refinement']='Three floor books beside desk chair; four additional desk books; sill-length ivory curtains; potted grass on game cabinet'
print(json.dumps({'curtains':curtains.name,'potted_grass':plant.name,'additional_desk_books':4,'floor_books_relocated':3,'objects':len(s.objects)}))
