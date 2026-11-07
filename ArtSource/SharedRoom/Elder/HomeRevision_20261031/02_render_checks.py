import bpy,sys
from pathlib import Path
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031');(BASE/'Previews').mkdir(exist_ok=True)
s=bpy.context.scene;bpy.context.window.view_layer=s.view_layers['Complete_Room'];assert s.get('elder_room_revision')==8
s.render.engine='CYCLES';s.cycles.samples=24;s.cycles.use_denoising=True
s.render.resolution_x=1200;s.render.resolution_y=800;s.render.resolution_percentage=100
s.render.image_settings.file_format='PNG';s.render.threads_mode='FIXED';s.render.threads=8
views=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ('TV','Reading','ComputerDesk','Clues','Bed')
for view in views:
 if view=='TV':
  camera=s.objects['Elder_Preview_Desk'];camera.parent=None;camera.location=(-1.10,-4.5,1.96);camera.rotation_euler=(Vector((-4.32,-2.6,1.05))-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.lens=38
 else:camera=s.objects['Elder_Preview_'+view]
 s.camera=camera;s.render.filepath=str(BASE/'Previews'/('Elder_'+view+'.png'));bpy.ops.render.render(write_still=True);print('SAVED '+s.render.filepath,flush=True)
