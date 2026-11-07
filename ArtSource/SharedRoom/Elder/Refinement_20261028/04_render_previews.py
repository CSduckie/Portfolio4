"""Render current canonical model; never save preview-only visibility changes."""
import bpy, json, math, sys
from pathlib import Path
from mathutils import Matrix, Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/Refinement_20261028')
D=Matrix(((0,1,0,-3.73675),(-1,0,0,-.45),(0,0,1,.015),(0,0,0,1)))
s=bpy.context.scene
assert s.get('elder_room_revision')==6
bpy.context.window.view_layer=s.view_layers['Complete_Room']
views=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ['Overview','Reading','Wheelchair','Desk','ComputerDesk']
for o in s.objects:o.hide_set(False)
s.render.engine='CYCLES';s.cycles.samples=32;s.cycles.use_denoising=True
s.render.resolution_x=1440;s.render.resolution_y=960;s.render.resolution_percentage=100
s.render.image_settings.file_format='PNG';s.view_settings.exposure=-.1
s.render.threads_mode='FIXED';s.render.threads=8
for view in views:
    for o in s.objects:
        if o.type=='MESH':o.hide_render=False
    if view=='Overview':
        for o in s.objects:
            if o.name=='Room_Roof_Optional' or o.name.startswith(('Wall_South','Wall_West','Dado_South','Dado_West','Dado_Cap_South','Dado_Cap_West','Skirting_South','Skirting_West','Cornice_South','Cornice_West','Door_','Window_')):o.hide_render=True
        for name in ['Elder_WindowCurtains','Elder_DoorClock']:
            r=s.objects[name]
            for o in [r,*r.children_recursive]:o.hide_render=True
    s.camera=s.objects['Elder_Preview_'+view]
    s.render.filepath=str(BASE/'Previews'/('Elder_'+view+'.png'))
    s.frame_set(1);bpy.context.view_layer.update()
    bpy.ops.render.render(write_still=True)
    print('PREVIEW_SAVED',s.render.filepath,flush=True)
print(json.dumps({'views':views,'sourceFileUnmodified':True}))
