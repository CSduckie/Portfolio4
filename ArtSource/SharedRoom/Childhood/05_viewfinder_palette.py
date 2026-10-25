"""Reference-informed color and daylight pass, retaining the accepted room layout."""
from pathlib import Path
import bpy,math,shutil
from mathutils import Vector
OUT=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
s=bpy.context.scene
assert s.name=='MOL_ChildhoodBedroom'
backup=OUT/'MirrorOfLife_ChildhoodRoom_PreStyleBoxes.blend'
if not backup.exists():shutil.copy2(bpy.data.filepath,backup)
def linear(h):
 v=[int(h[i:i+2],16)/255 for i in (0,2,4)]
 return tuple(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in v)
def paint(name,color,rough=.8,spec=.28):
 m=bpy.data.materials[name];rgb=linear(color)
 m.diffuse_color=(*rgb,1)
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 p.inputs[0].default_value=(*rgb,1)
 p.inputs[2].default_value=rough
 p.inputs[14].default_value=spec
 m['style_palette_srgb']='#'+color

palette={
 'MOL_WarmPlaster':('E9E7DB',.91),
 'MOL_IvoryTrim':('F0EEE4',.74),
 'MOL_Desk_PaintedWhite':('EEEDE5',.64),
 'MOL_PowderBlue_Wall':('5B969F',.88),
 'MOL_Desk_Recess':('38494C',.88),
 'MOL_HoneyOak':('C4A57B',.65),
 'MOL_WarmOak':('AF916E',.70),
 'MOL_Walnut':('51483E',.77),
 'MOL_SagePaint':('8A9C83',.82),
 'MOL_Linen':('D3C4A8',.95),
 'CHILD_Cabinet_PowderBlue':('88B2B6',.76),
 'CHILD_Textile_SkyBlue':('709CA4',.96),
 'CHILD_Textile_Cream':('E3DDC8',.97),
 'CHILD_Textile_Mustard':('D3A34C',.96),
 'CHILD_Art_Paper':('E8E3CE',.95),
 'CHILD_Block_Cyan':('55A9B3',.72),
 'CHILD_Block_Honey':('E1B151',.72),
 'CHILD_Block_Mint':('8BAA86',.72),
 'CHILD_Block_Apricot':('CF785E',.72),
 'CHILD_Block_Blue':('647FA4',.72),
 'CHILD_Wand_Amber':('DCA74E',.59),
 'CHILD_Wand_PaleCyan':('7EBDBE',.60),
}
for name,(color,rough) in palette.items():paint(name,color,rough)
for i,color in enumerate(['C1AD90','C5B398','C8B79D','C2B095','CBB99E']):
 paint('MOL_FloorOak_%02d'%i,color,.70)

bg=next(n for n in s.world.node_tree.nodes if n.type=='BACKGROUND')
bg.inputs[0].default_value=(.56,.72,.86,1)
bg.inputs[1].default_value=.25
for name,energy,color in [
 ('Window_SoftLight',110,(1,.97,.91)),
 ('Ceiling_SoftFill',180,(.90,.95,1)),
 ('Front_Fill',100,(.75,.88,1)),
 ('Interior_Bounce_Front',20,(1,.98,.94)),
 ('Interior_Bounce_Rear',20,(1,.98,.94)),
]:
 o=s.objects[name];o.data.energy=energy;o.data.color=color
sun=s.objects['Warm_AfternoonSun']
sun.data.energy=2.35;sun.data.color=(1,.94,.82);sun.data.angle=math.radians(3)
sun.location=(-12,4,6)
sun.rotation_euler=(Vector((.5,-.8,0))-sun.location).to_track_quat('-Z','Y').to_euler()
# Preview glass transmits direct sunlight without depending on refractive caustics.
s.objects['Window_Glass_Closed'].visible_shadow=False
s.objects['Window_Glass_Closed']['lighting_note']='Preview glass does not block direct sun; window frame still casts its shadow'
s['visual_reference']='Official Viewfinder screenshots: warm neutral whites, teal color fields, restrained ochre/coral, directional daylight'
s['reference_url']='https://www.playstation.com/en-us/games/viewfinder/'
s['style_revision']='Daylight and graphic matte color pass; authored interpretation, not extracted game assets'
s.cycles.samples=64
print('Palette and directional daylight updated; previous style preserved in',backup)
