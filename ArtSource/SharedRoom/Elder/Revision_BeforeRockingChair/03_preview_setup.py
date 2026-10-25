import bpy,math,json
from mathutils import Vector
from pathlib import Path
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder');(BASE/'Previews').mkdir(exist_ok=True)
s=bpy.context.scene;assert s.name=='MOL_ElderBedroom'

def camera(name,pos,target,lens):
 d=bpy.data.cameras.new(name);o=bpy.data.objects.new(name,d);s.collection.objects.link(o)
 o.location=pos;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();d.lens=lens;d.clip_end=120
 o['elder_export_exclude']=True;return o

def light(name,pos,target,energy,size,color):
 d=bpy.data.lights.new(name,'AREA');o=bpy.data.objects.new(name,d);s.collection.objects.link(o)
 o.location=pos;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
 d.energy=energy;d.size=size;d.color=color;o.visible_glossy=False;o.visible_transmission=False;o['elder_export_exclude']=True

def setup():
 light('Elder_Preview_Window',(0,-1.0,3.0),(-1,5,1),1000,4,(1,.94,.83))
 light('Elder_Preview_Ceiling',(0,3.4,4.45),(0,3.4,0),1250,6,(1,.97,.90))
 light('Elder_Preview_ReadingFill',(2.5,5.3,3.5),(4.7,6.5,1),160,2,(1,.94,.84))
 d=bpy.data.lights.new('Elder_Preview_Sun','SUN');o=bpy.data.objects.new(d.name,d);s.collection.objects.link(o)
 o.rotation_euler=Vector((.4,1,-.7)).to_track_quat('-Z','Y').to_euler();d.energy=1.25;d.color=(1,.95,.85);d.angle=.12;o['elder_export_exclude']=True
 camera('Elder_Preview_Interior',(2.5,-.25,2.05),(-.15,5.8,1.8),19)
 camera('Elder_Preview_Overview',(17,-11,17),(-.4,3.7,1.0),39)
 camera('Elder_Preview_Reading',(1.2,3.9,2.05),(4.7,6.2,1.05),34)
 camera('Elder_Preview_Clues',(1.95,3.1,1.80),(4.95,1.9,.86),38)
 camera('Elder_Preview_Desk',(-2.60,4.8,1.95),(-5.8,6.9,.98),32)
 camera('Elder_Preview_Bed',(-.30,3.6,2.0),(-4.65,1.05,.8),30)
 s.world.use_nodes=True;bg=next(n for n in s.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs['Color'].default_value=(.65,.72,.75,1);bg.inputs['Strength'].default_value=.27
 try:s.render.engine='CYCLES'
 except TypeError:pass
 if s.render.engine=='CYCLES':s.cycles.samples=32;s.cycles.use_denoising=True
 s.render.resolution_x=1440;s.render.resolution_y=960;s.render.resolution_percentage=100
 assert 'PNG' in {i.identifier for i in s.render.image_settings.bl_rna.properties['file_format'].enum_items}
 s.render.image_settings.file_format='PNG';s.view_settings.exposure=0
 restore()

def prepare(view):
 for o in s.objects:
  if o.type=='MESH':o.hide_render=False
 if view=='Overview':
  for o in s.objects:
   if o.name=='Room_Roof_Optional' or o.name.startswith(('Wall_South','Wall_West','Dado_South','Dado_West','Dado_Cap_South','Dado_Cap_West','Skirting_South','Skirting_West','Cornice_South','Cornice_West','Door_','Window_')):o.hide_render=True
  for name in ['Elder_WindowCurtains','Elder_DoorClock']:
   r=s.objects[name]
   for o in [r,*r.children_recursive]:o.hide_render=True
 s.camera=s.objects['Elder_Preview_'+view];s.render.filepath=str(BASE/'Previews'/('Elder_'+view+'.png'));s.frame_set(1)
 bpy.ops.render.render('INVOKE_DEFAULT',write_still=True)

def restore():
 for o in s.objects:
  if o.type=='MESH':o.hide_render=False
 s.objects['Room_Roof_Optional'].hide_set(True);s.camera=s.objects['Elder_Preview_Interior'];s.frame_set(1)
 for a in bpy.context.screen.areas:
  if a.type=='VIEW_3D':a.spaces.active.overlay.show_overlays=False;a.spaces.active.region_3d.view_perspective='CAMERA'
 bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ElderRoom.blend'))

if __name__=='__main__':setup()
