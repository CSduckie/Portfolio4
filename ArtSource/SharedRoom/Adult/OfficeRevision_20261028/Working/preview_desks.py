import bpy,json
from mathutils import Vector,Matrix
from pathlib import Path
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/OfficeRevision_20261028/Working')
s=bpy.context.scene;s.frame_set(1)
s.render.engine='CYCLES';s.cycles.samples=16;s.cycles.use_denoising=True
s.render.resolution_x=1100;s.render.resolution_y=800;s.render.resolution_percentage=100
s.render.image_settings.file_format='PNG'
for name,eye,target in [('WorkDesk',(0.60,2.70,2.22),(3.0,5.10,.95)),('FileDesk',(-1.38,-2.78,2.10),(-3.70,-4.92,.82))]:
 c=s.objects['Preview_WorkDesk'];c.matrix_world=Matrix.Translation(eye)@(Vector(target)-Vector(eye)).to_track_quat('-Z','Y').to_matrix().to_4x4();c.data.lens=31;s.camera=c
 s.render.filepath=str(P/(name+'_QA.png'));bpy.ops.render.render(write_still=True)
print('DESK_PREVIEW_DONE')
