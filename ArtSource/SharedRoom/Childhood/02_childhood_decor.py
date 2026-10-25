"""Simple textile and graphic accents derived from blocks and bubbles."""
from pathlib import Path
import bpy, math
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom')
H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0], 'room_helpers', 'exec'),H)
s=bpy.context.scene
assert 'Childhood' in bpy.data.filepath
root=s.objects['MOL_SharedRoom_Root']
H.update(scene=s,root=root)
cube,mesh,mat=H['cube'],H['mesh'],H['material']
col=bpy.data.collections['11_Childhood_Decor']
assert 'Child_Rug_Base' not in s.objects
blue=mat('CHILD_Textile_SkyBlue',(.34,.60,.74),.93)
cream=mat('CHILD_Textile_Cream',(.88,.82,.66),.94)
gold=mat('CHILD_Textile_Mustard',(.85,.62,.25),.94)
paper=mat('CHILD_Art_Paper',(.90,.86,.74),.9)
cyan=bpy.data.materials['CHILD_Block_Cyan']
apricot=bpy.data.materials['CHILD_Block_Apricot']
mint=bpy.data.materials['CHILD_Block_Mint']

bed=s.objects['Bed_Main']
bed.data=bed.data.copy()
bed.data.materials.append(blue)
idx=len(bed.data.materials)-1
for p in bed.data.polygons:
 if p.material_index==1 and (bed.matrix_world@p.center).z>.5:
  p.material_index=idx
bed['childhood_customization']='Sky-blue duvet; source bed and pillows retained'

def poly(name,pts,z,material):
 o=mesh(name,[(x,y,z) for x,y in pts],[tuple(range(len(pts)))],material,col)
 o['decorative_only']=True
 return o

def rounded_rect(cx,cy,w,h,r):
 return [(cx-w/2+r,cy-h/2),(cx+w/2-r,cy-h/2),(cx+w/2,cy-h/2+r),(cx+w/2,cy+h/2-r),(cx+w/2-r,cy+h/2),(cx-w/2+r,cy+h/2),(cx-w/2,cy+h/2-r),(cx-w/2,cy-h/2+r)]

outline=rounded_rect(-2.65,.25,1.95,1.38,.12)
verts=[(x,y,z) for z in [.015,.035] for x,y in outline]
faces=[tuple(range(7,-1,-1)),tuple(range(8,16))]+[(i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8)]
o=mesh('Child_Rug_Base',verts,faces,cream,col);o['decorative_only']=True
poly('Child_Rug_BlueField',rounded_rect(-2.65,.25,1.79,1.22,.10),.0356,blue)
poly('Child_Rug_SquarePrint',[(-3.28,-.06),(-2.95,-.06),(-2.95,.27),(-3.28,.27)],.0362,gold)
poly('Child_Rug_RampPrint',[(-2.91,-.06),(-2.5,-.06),(-2.5,.35)],.0362,cream)

def flat_ring(name,cx,cy,outer,inner,z,material):
 v=[(cx+r*math.cos(2*math.pi*i/32),cy+r*math.sin(2*math.pi*i/32),z) for r in [outer,inner] for i in range(32)]
 f=[(i,(i+1)%32,(i+1)%32+32,i+32) for i in range(32)]
 o=mesh(name,v,f,material,col);o['decorative_only']=True
 return o
flat_ring('Child_Rug_BubblePrint',-2.14,.42,.21,.187,.0362,cream)
flat_ring('Child_Rug_SmallBubblePrint',-2.43,.68,.075,.061,.0362,gold)

# Small framed block-and-bubble print, hung on the rear wall over the bed.
frame=cube('Child_Art_Frame',(-2.85,3.707,2.10),(1.40,.055,.96),bpy.data.materials['MOL_HoneyOak'],col,.009)
panel=cube('Child_Art_Paper',(-2.85,3.671,2.10),(1.28,.018,.84),paper,col)
def art_poly(name,pts,material):
 o=mesh(name,[(x,3.660,z) for x,z in pts],[tuple(range(len(pts)))],material,col)
 o['decorative_only']=True
 return o
art_poly('Child_Art_CubeA',[(-3.35,1.82),(-3.10,1.82),(-3.10,2.07),(-3.35,2.07)],cyan)
art_poly('Child_Art_CubeB',[(-3.04,1.82),(-2.79,1.82),(-2.79,2.07),(-3.04,2.07)],gold)
art_poly('Child_Art_Ramp',[(-2.73,1.82),(-2.37,1.82),(-2.37,2.18)],apricot)
art_poly('Child_Art_Sun',[(-3.23+.10*math.cos(2*math.pi*i/24),2.31+.10*math.sin(2*math.pi*i/24)) for i in range(24)],gold)
for name,cx,cz,r in [('Large',-2.80,2.31,.09),('Small',-2.53,2.38,.055)]:
 v=[(cx+rr*math.cos(2*math.pi*i/24),3.659,cz+rr*math.sin(2*math.pi*i/24)) for rr in [r,r-.012] for i in range(24)]
 f=[(i,(i+1)%24,(i+1)%24+24,i+24) for i in range(24)]
 mesh('Child_Art_Bubble_'+name,v,f,cyan,col)
for o in col.objects:o['decorative_only']=True

camdata=bpy.data.cameras.new('Camera_ChildProps')
cam=bpy.data.objects.new('Camera_ChildProps',camdata)
bpy.data.collections['99_Cameras'].objects.link(cam)
cam.location=(1.20,.90,2.28)
camdata.lens=48
H['aim'](cam,(2.70,3.02,1.10))
s.camera=s.objects['Camera_Overview']
s.render.resolution_x=1400;s.render.resolution_y=1200
s.render.resolution_percentage=100
s.cycles.samples=48
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':
  space=area.spaces.active
  space.region_3d.view_perspective='CAMERA'
  space.shading.type='MATERIAL'
  space.shading.use_scene_lights=True
  space.shading.use_scene_world=True
  space.overlay.show_overlays=False
for o in s.objects:o.select_set(False)
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
print('Childhood textiles and framed graphic ready; object count',len(s.objects))
