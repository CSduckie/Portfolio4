"""Childhood-specific independent props; execute in the saved Childhood blend."""
from pathlib import Path
import bpy, math, json
from mathutils import Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom')
H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0], 'room_helpers', 'exec'),H)
scene=bpy.context.scene
root=scene.objects['MOL_SharedRoom_Root']
assert 'Childhood' in bpy.data.filepath, 'Never modify the reusable template'
assert not any(o.name.startswith('Child_Block_') for o in scene.objects), 'Props already exist'
H.update(scene=scene,root=root)
cube,mesh,material=H['cube'],H['mesh'],H['material']
col=H['collection']('10_Childhood_GameplayProps')
display=H['collection']('11_Childhood_Decor')
M={
 'cyan':material('CHILD_Block_Cyan',(.25,.64,.73),.48),
 'yellow':material('CHILD_Block_Honey',(.93,.65,.22),.48),
 'mint':material('CHILD_Block_Mint',(.39,.68,.53),.48),
 'coral':material('CHILD_Block_Apricot',(.90,.43,.28),.48),
 'blue':material('CHILD_Block_Blue',(.29,.47,.72),.48),
 'wand':material('CHILD_Wand_Amber',(.96,.62,.19),.4),
 'hoop':material('CHILD_Wand_PaleCyan',(.46,.86,.91),.32),
}
size=.3375
surface=.815
z=surface+size/2
for i,(x,y,color) in enumerate([(2.08,3.18,'cyan'),(2.55,3.18,'yellow')],1):
 o=cube('Child_Block_Cube_%02d'%i,(x,y,z),(size,)*3,M[color],col)
 o['gameplay_role']='Carryable block / cube'
 o['source_prefab']='PF_BuildingBlock_Cube'
 o['size_m']=size
 o['age_stage']='Childhood'
 o['block_id']='cube_%d'%(i-1)
 o['puzzle_id']='level1_blocks'

# Same six-vertex wedge as Mesh_BuildingWedge, Unity (x,y,z) -> Blender (x,-z,y).
unity_verts=[(-.5,-.5,-.5),(.5,-.5,-.5),(.5,.5,-.5),(-.5,-.5,.5),(.5,-.5,.5),(.5,.5,.5)]
verts=[(x*size,-z0*size,y*size) for x,y,z0 in unity_verts]
faces=[(0,2,1),(3,4,5),(0,1,4),(0,4,3),(1,2,5),(1,5,4),(0,3,5),(0,5,2)]
for i,(x,color) in enumerate([(2.02,'mint'),(2.47,'coral'),(2.92,'blue')],1):
 o=mesh('Child_Block_Ramp_%02d'%i,verts,faces,M[color],col)
 o.location=(x,2.79,z)
 o['gameplay_role']='Carryable block / 45-degree ramp'
 o['source_prefab']='PF_BuildingBlock_Ramp'
 o['size_m']=size
 o['age_stage']='Childhood'
 o['block_id']='ramp_%d'%(i+3)
 o['puzzle_id']='level1_blocks'

wand=bpy.data.objects.new('Child_BubbleWand',None)
col.objects.link(wand)
wand.parent=root
wand.location=(3.53,3.07,1.095)
wand['gameplay_role']='Pickup / bubble wand'
wand['item_id']='bubble_wand'
wand['age_mask']=1
wand['source_prefab']='PF_BubbleWand'
wand['origin_note']='Handle center, matching the current prefab convention'

# Low-poly molded handle and circular hoop; local origin at the handle center.
handle=H['cylinder']('Child_Wand_Handle',(0,0,0),.027,.51,M['wand'],col,12)
handle.parent=wand
for n,z0 in enumerate([.075,.12,.165],1):
 band=H['cylinder']('Child_Wand_GripBand_%02d'%n,(0,0,z0-.255),.029,.014,M['hoop'],col,12)
 band.parent=wand
v=[];f=[]
for a in range(24):
 t=2*math.pi*a/24
 for b in range(6):
  p=2*math.pi*b/6
  rr=.135+.018*math.cos(p)
  v.append((rr*math.cos(t),.018*math.sin(p),.385+rr*math.sin(t)))
for a in range(24):
 for b in range(6):
  f.append((a*6+b,((a+1)%24)*6+b,((a+1)%24)*6+(b+1)%6,a*6+(b+1)%6))
hoop=mesh('Child_Wand_Hoop',v,f,M['hoop'],col)
hoop.parent=wand
holder=H['cylinder']('Child_Wand_DisplaySocket',(3.53,3.07,.827),.105,.024,bpy.data.materials['MOL_Desk_PaintedWhite'],display,16)
holder['decorative_only']=True
holder['note']='Separate display stand; not part of the collectible'
scene['childhood_prop_manifest']='2 cube blocks + 3 wedge blocks + 1 bubble wand'
scene['childhood_evidence']='Documentation/Level01_验收说明.txt; Level1TestScene; item prefabs'
bpy.context.view_layer.update()
for o in scene.objects:
 o.select_set(False)
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
print(json.dumps({'blocks':[{ 'name':o.name,'dimensions':list(o.dimensions),'location':list(o.location)} for o in col.objects if o.name.startswith('Child_Block_')],'wand':wand.name},ensure_ascii=False))
