import bpy,sys,json
from pathlib import Path
from mathutils import Vector,Matrix
P=Path(__file__).resolve().parent
def render(views):
 s=bpy.context.scene;(P/'Previews').mkdir(exist_ok=True)
 s.render.engine='CYCLES';s.cycles.samples=24;s.cycles.use_denoising=True
 s.render.resolution_x=1280;s.render.resolution_y=960;s.render.resolution_percentage=100
 basehidden={o:o.hide_render for o in s.objects}
 for v in views:
  for o,x in basehidden.items():o.hide_render=x
  for o in s.objects:
   if o.type=='MESH':o.hide_render=False
  s.frame_set(16 if v=='Wardrobe' else 1)
  cname={'Overview':'Preview_Overview','WorkDesk':'Preview_WorkDesk','Writing':'Preview_Reading','Wardrobe':'Preview_Archive','Interior':'Preview_Interior','Bedside':'Preview_Bed'}[v]
  c=s.objects[cname];s.camera=c
  def place(pos,target):
   c.matrix_world=Matrix.Translation(Vector(pos))@(Vector(target)-Vector(pos)).to_track_quat('-Z','Y').to_matrix().to_4x4()
  if v=='Overview':
   place((-10,-13.5,12.5),(0,0,.8));c.data.type='ORTHO';c.data.ortho_scale=16.6
   for o in s.objects:
    if o.name.startswith(('Wall_South','Dado_South','Dado_Cap_South','Skirting_South','Cornice_South','Door_','Wall_West','Dado_West','Dado_Cap_West','Skirting_West','Cornice_West')) or o.name=='Room_Roof_Optional':o.hide_render=True
   for n in ('Adult_OfficeClock_Root','Adult_OfficeEntry','Adult_Exterior'):
    r=s.objects.get(n)
    if r:
     for o in [r,*r.children_recursive]:o.hide_render=True
  if v=='Writing':
   place((-1.05,-1.95,2.4),(-3.73,-4.64,.97));c.data.lens=32
  if v=='Bedside':
   place((.65,1.65,2.7),(-2.45,4.75,1.05));c.data.lens=36
  s.render.filepath=str(P/'Previews'/f'Adult_{v}.png');bpy.context.view_layer.update();bpy.ops.render.render(write_still=True)
 s.frame_set(1)
 print('PREVIEWS_DONE',views)
if __name__=='__main__':render(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ['Overview','WorkDesk','Writing','Wardrobe','Bedside'])
