import bpy
from mathutils import Vector
s=bpy.context.scene;assert s.get('elder_room_revision')==5
for suffix,pos,target,lens in [
 ('ComputerDesk',(-2.9,5.65,1.9),(-5.85,7.35,.85),34),
 ('Desk',(4.05,2.6,1.9),(2.15,-.4,.95),32),
]:
 o=s.objects['Elder_Preview_'+suffix];o.location=pos
 o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();o.data.lens=lens
print('Revision5 preview cameras ready')
