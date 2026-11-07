import bpy,json,sys
from pathlib import Path
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/LifeDetails_20261029');(BASE/'Previews').mkdir(exist_ok=True)
s=bpy.context.scene;assert s.get('elder_room_revision')==7
bpy.context.window.view_layer=s.view_layers['Complete_Room']
s.render.engine='CYCLES';s.cycles.samples=20;s.cycles.use_denoising=True
s.render.resolution_x=1100;s.render.resolution_y=740;s.render.resolution_percentage=100
s.render.image_settings.file_format='PNG';s.render.threads_mode='FIXED';s.render.threads=8
views=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ('Reading','ComputerDesk','Bed')
for view in views:
 s.camera=s.objects['Elder_Preview_'+view];s.render.filepath=str(BASE/'Previews'/('Elder_'+view+'.png'))
 bpy.ops.render.render(write_still=True);print('SAVED '+s.render.filepath,flush=True)
