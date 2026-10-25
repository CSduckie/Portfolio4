import bpy
from mathutils import Vector
s=bpy.context.scene
assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==4
name='Elder_Preview_ComputerDesk';o=s.objects.get(name)
if o is None:
 d=bpy.data.cameras.new(name);o=bpy.data.objects.new(name,d);s.collection.objects.link(o)
o.location=(-.30,2.8,1.9);target=Vector((2.1,-.4,.82))
o.rotation_euler=(target-o.location).to_track_quat('-Z','Y').to_euler();o.data.lens=38;o.data.clip_end=120;o['elder_export_exclude']=True
print('Revision4 computer-desk preview camera ready')
