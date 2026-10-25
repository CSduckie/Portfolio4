"""Canonical-coordinate previews, separate from the earlier frozen room images."""
import bpy
from pathlib import Path
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult');FOLDER=BASE/'Previews/DimensionAligned';FOLDER.mkdir(exist_ok=True)
VIEWS={'Interior':('Preview_Interior',1),'Overview':('Preview_Overview',1),'WorkDesk':('Preview_WorkDesk',1),'ArchiveOpen':('Preview_Archive',16),'Reading':('Preview_Reading',1),'DrawersOpen':('Preview_WorkDesk',16),'Bed':('Preview_Bed',1)}
def prepare(view):
 s=bpy.context.scene;assert s.get('adult_room_version')==5
 for o in s.objects:
  if o.type=='MESH':o.hide_render=False
 if view=='Overview':
  for o in s.objects:
   if o.name=='Room_Roof_Optional' or o.name.startswith(('Wall_South','Wall_West','Dado_South','Dado_West','Dado_Cap_South','Dado_Cap_West','Skirting_South','Skirting_West','Cornice_South','Cornice_West','Door_','Window_')):o.hide_render=True
  clock=s.objects['Adult_OfficeClock_Root']
  for o in clock.children_recursive:o.hide_render=True
 camera,frame=VIEWS[view];s.camera=s.objects[camera];s.frame_set(frame)
 s.render.filepath=str(FOLDER/('Adult_'+view+'.png'))
 bpy.context.view_layer.update();bpy.ops.render.render('INVOKE_DEFAULT',write_still=True)
def restore():
 s=bpy.context.scene
 for o in s.objects:
  if o.type=='MESH':o.hide_render=False
 s.frame_set(1);s.camera=s.objects['Preview_Interior'];s.objects['Room_Roof_Optional'].hide_set(True)
 bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_AdultOffice.blend'))
