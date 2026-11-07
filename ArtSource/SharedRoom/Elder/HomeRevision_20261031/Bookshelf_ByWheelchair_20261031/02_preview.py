import bpy
from mathutils import Vector
from pathlib import Path
s=bpy.context.scene;assert s.get('elder_bookshelf_by_wheelchair')
bpy.context.window.view_layer=s.view_layers['Complete_Room']
s.render.engine='CYCLES';s.cycles.samples=24;s.cycles.use_denoising=True
s.render.resolution_x=1200;s.render.resolution_y=800;s.render.resolution_percentage=100
s.render.image_settings.file_format='PNG';s.render.threads_mode='FIXED';s.render.threads=8
base=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031/Bookshelf_ByWheelchair_20261031')
c=s.objects['Elder_Preview_Wheelchair'];c.parent=None;s.camera=c
for name,pos,target,lens in [('Overview',(-2.8,1.7,2.25),(1.05,5.13,1.16),30),('Shelves',(-1.25,3.10,1.6),(.95,5.10,1.24),38)]:
 c.location=pos;c.rotation_euler=(Vector(target)-c.location).to_track_quat('-Z','Y').to_euler();c.data.lens=lens
 s.render.filepath=str(base/('Preview_'+name+'.png'));bpy.ops.render.render(write_still=True);print('SAVED '+s.render.filepath,flush=True)
