"""Preview only. Open pose is frame 16; authored default is frame 1."""
import bpy
from pathlib import Path
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
VIEWS={'Interior':('Preview_Interior',1),'Overview':('Preview_Overview',1),'WorkDesk':('Preview_WorkDesk',1),'ArchiveOpen':('Preview_Archive',16),'Reading':('Preview_Reading',1),'DrawersOpen':('Preview_WorkDesk',16),'Bed':('Preview_Bed',1)}
def prepare(view):
 s=bpy.context.scene
 for o in s.objects:
  if o.type=='MESH':o.hide_render=False
 roof_name=s.get('adult_roof_name','Adult_Ceiling');s.objects[roof_name].hide_set(False)
 if view=='Overview':
  names=['Adult_Wall_Front','Adult_Dado_Front','Adult_Skirting_Front','Adult_Cornice_Front','Adult_DadoCap_Front','Adult_Ceiling']
  if s.get('adult_room_version',2)>=3:
   names=[o.name for o in s.objects if o.name.startswith(('Wall_South','Dado_South','Dado_Cap_South','Skirting_South','Cornice_South','Door_'))]+[roof_name]
   clock=s.objects.get('Adult_OfficeClock_Root')
   if clock:names.extend(o.name for o in clock.children_recursive)
  for name in names:s.objects[name].hide_render=True
  for name in ['Adult_OfficeEntry','Adult_Exterior']:
   root=s.objects.get(name)
   if root is None:continue
   for o in [root,*root.children_recursive]:o.hide_render=True
 camera,frame=VIEWS[view];s.camera=s.objects[camera];s.frame_set(frame)
 s.render.resolution_x=1440;s.render.resolution_y=960;s.cycles.samples=32
 s.render.filepath=str(BASE/'Previews'/('Adult_'+view+'.png'))
 bpy.context.view_layer.update();bpy.ops.render.render('INVOKE_DEFAULT',write_still=True)
def restore():
 s=bpy.context.scene
 for o in s.objects:
  if o.type=='MESH':o.hide_render=False
 s.frame_set(1);s.camera=s.objects['Preview_Interior'];s.objects[s.get('adult_roof_name','Adult_Ceiling')].hide_set(True)
 for area in bpy.context.screen.areas:
  if area.type=='VIEW_3D':area.spaces.active.overlay.show_overlays=False;area.spaces.active.region_3d.view_perspective='CAMERA'
 bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_AdultOffice.blend'))
