import bpy
from pathlib import Path
from mathutils import Vector
s=bpy.context.scene;assert s.get('elder_tv_door_simple_patch')
bpy.context.window.view_layer=s.view_layers['Complete_Room']
s.render.engine='CYCLES';s.cycles.samples=24;s.cycles.use_denoising=True
s.render.resolution_x=1200;s.render.resolution_y=800;s.render.resolution_percentage=100
s.render.image_settings.file_format='PNG';s.render.threads_mode='FIXED';s.render.threads=8
c=s.objects['Elder_Preview_Desk'];c.parent=None;c.location=(-1.10,-4.5,1.96)
c.rotation_euler=(Vector((-4.32,-2.6,1.05))-c.location).to_track_quat('-Z','Y').to_euler();c.data.lens=38;s.camera=c
s.render.filepath='E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031/TVDoors_Simple_20261031/Preview_SimpleDoors.png'
bpy.ops.render.render(write_still=True)
print('SAVED '+s.render.filepath,flush=True)
