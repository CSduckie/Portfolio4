import bpy
from mathutils import Vector
s=bpy.context.scene
assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==3
for suffix,pos,target,lens in [
 ('Reading',(1.1,4.9,1.75),(4.55,6.95,.72),34),
 ('Wheelchair',(-2.8,4.8,1.65),(-5.7,3.4,.60),42),
]:
 o=s.objects['Elder_Preview_'+suffix]
 o.location=pos;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();o.data.lens=lens
print('Revision3 preview cameras ready')
