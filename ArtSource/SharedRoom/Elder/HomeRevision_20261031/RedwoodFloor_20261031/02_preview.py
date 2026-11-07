"""Render saved redwood source in a separate process without saving camera edits."""
import bpy
from pathlib import Path
from mathutils import Vector
s=bpy.context.scene;assert s.get('elder_redwood_floor_20261031')
bpy.context.window.view_layer=s.view_layers['Complete_Room']
s.cycles.samples=24;s.cycles.use_denoising=True
s.render.resolution_x=1200;s.render.resolution_y=800;s.render.resolution_percentage=100
assert 'PNG' in [i.identifier for i in s.render.image_settings.bl_rna.properties['file_format'].enum_items]
assert 'FIXED' in [i.identifier for i in s.render.bl_rna.properties['threads_mode'].enum_items]
s.render.image_settings.file_format='PNG';s.render.threads_mode='FIXED';s.render.threads=8
c=s.objects['Elder_Preview_Wheelchair'];c.parent=None;s.camera=c
c.location=(-2.7,1.15,2.65);c.rotation_euler=(Vector((1.25,5.25,.95))-c.location).to_track_quat('-Z','Y').to_euler();c.data.lens=28
s.render.filepath='E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031/RedwoodFloor_20261031/Preview_RedwoodFloor.png'
bpy.ops.render.render(write_still=True)
