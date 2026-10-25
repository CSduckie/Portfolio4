"""Update presentation cameras after the mobility-furniture revision."""
import bpy
from mathutils import Vector

s=bpy.context.scene
assert s.name=='MOL_ElderBedroom' and s.get('elder_room_revision')==2
for suffix,pos,target,lens in [
 ('Reading',(1.2,4.1,1.95),(4.6,6.65,.85),30),
 ('Wheelchair',(-.8,4.5,1.8),(-3.5,2.6,.6),40),
 ('Desk',(-2.1,4.5,2.1),(-5.8,6.6,1.0),32),
]:
 name='Elder_Preview_'+suffix
 o=s.objects.get(name)
 if o is None:
  d=bpy.data.cameras.new(name);o=bpy.data.objects.new(name,d);s.collection.objects.link(o)
 o.location=pos;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
 o.data.lens=lens;o.data.clip_end=120;o['elder_export_exclude']=True
print('Revision2 preview cameras ready')
