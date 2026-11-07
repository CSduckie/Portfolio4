"""Background render of saved source only; never save camera changes to blend."""
import bpy
from mathutils import Vector
from pathlib import Path
s=bpy.context.scene;assert s.get('elder_unity_reverse_sync_20261031')
bpy.context.window.view_layer=s.view_layers['Complete_Room']
s.cycles.samples=24;s.cycles.use_denoising=True
s.render.resolution_x=1200;s.render.resolution_y=800;s.render.resolution_percentage=100
formats=[i.identifier for i in s.render.image_settings.bl_rna.properties['file_format'].enum_items];assert 'PNG' in formats
modes=[i.identifier for i in s.render.bl_rna.properties['threads_mode'].enum_items];assert 'FIXED' in modes
s.render.image_settings.file_format='PNG';s.render.threads_mode='FIXED';s.render.threads=8
base=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031/UnityReverseSync_20261031')
c=s.objects['Elder_Preview_Wheelchair'];c.parent=None;s.camera=c
for name,pos,target,lens in [('Bookshelf',(-2.2,1.45,2.35),(1.5,5.50,1.25),32),('Wheelchair',(-1.5,-1.2,2.1),(-4.1,.60,.75),36)]:
 c.location=pos;c.rotation_euler=(Vector(target)-c.location).to_track_quat('-Z','Y').to_euler();c.data.lens=lens
 s.render.filepath=str(base/('Preview_'+name+'.png'));bpy.ops.render.render(write_still=True);print('SAVED '+s.render.filepath,flush=True)
