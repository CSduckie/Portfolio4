"""Rebuild only the dedicated adult Blender scene. Never opens or saves Unity."""
import bpy,sys,math,json,importlib
from pathlib import Path
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
if str(BASE) not in sys.path:sys.path.insert(0,str(BASE))
import adult_common as C
importlib.reload(C)
def module(filename):
 ns={'__name__':'adult_'+filename.replace('.py','')};exec(compile((BASE/filename).read_text(encoding='utf-8'),filename,'exec'),ns);return ns
def animate(root):
 axis=root['motion_axis'];axis='XYZ'.index(axis.upper()) if isinstance(axis,str) else int(axis)
 path='rotation_euler' if root['motion_kind']=='rotation' else 'location'
 closed=getattr(root,path)[axis];amount=float(root['motion_amount']);anim=root.animation_data_create()
 for kind in ['Open','Close']:
  anim.action=None
  for f in range(1,17):
   t=(f-1)/15;s=t*t*(3-2*t);getattr(root,path)[axis]=closed+amount*(s if kind=='Open' else 1-s)
   root.keyframe_insert(data_path=path,index=axis,frame=f)
  action=anim.action;action.name=root.name+'_'+kind;slot=anim.action_slot;anim.action=None
  tr=anim.nla_tracks.new();tr.name=action.name;strip=tr.strips.new(action.name,1 if kind=='Open' else 33,action);strip.action_slot=slot
  assert 'NOTHING' in {i.identifier for i in strip.bl_rna.properties['extrapolation'].enum_items};strip.extrapolation='NOTHING'
 getattr(root,path)[axis]=closed
def light(name,pos,target,energy,size,color):
 d=bpy.data.lights.new(name,'AREA');o=bpy.data.objects.new(name,d);bpy.context.scene.collection.objects.link(o)
 o.location=pos;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();d.energy=energy;d.shape='DISK';d.size=size;d.color=color
 o['adult_export_exclude']=True;return o
def camera(name,pos,target,lens):
 d=bpy.data.cameras.new(name);o=bpy.data.objects.new(name,d);bpy.context.scene.collection.objects.link(o)
 o.location=pos;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();d.lens=lens;d.clip_end=150;o['adult_export_exclude']=True;return o
def run():
 s=bpy.context.scene
 assert not bpy.data.filepath or Path(bpy.data.filepath).parent==BASE, 'Only blank startup or Adult source can be rebuilt.'
 if not bpy.data.filepath:assert {o.name for o in s.objects}=={'Cube','Camera','Light'},'Unexpected unsaved user scene'
 for o in list(s.objects):bpy.data.objects.remove(o,do_unlink=True)
 s.name='MOL_AdultOffice';s['adult_room_version']=2;s['unity_live_edit_authority']='Project coordination chat only'
 for key in ['adult_wall_layout','adult_functional_positions']:
  if key in s:del s[key]
 s.unit_settings.system='METRIC';s.unit_settings.scale_length=1;s.render.fps=24;s.frame_start=1;s.frame_end=48
 root=C.empty('MOL_AdultRoom_Root')
 for file in ['01_architecture.py','02_desks.py','03_archive.py','04_props_reuse.py']:module(file)['build'](root)
 bpy.context.view_layer.update()
 for o in list(s.objects):
  if o.get('adult_motion'):animate(o)
 s.frame_set(1);bpy.context.view_layer.update()
 # Authored previews have local lights only, none are applied to Unity automatically.
 light('Preview_WindowFill',(-7.9,4.8,3.3),(2,3.2,.3),2100,5.2,(1,.91,.74))
 light('Preview_CeilingFill',(0,2.4,4.35),(0,2.4,0),1900,7,(1,.96,.85))
 light('Preview_FrontFill',(0,-3.8,3.8),(0,5,1.3),1000,5,(.79,.88,1))
 for i,(x,y) in enumerate([(-5.1,2.3),(5.8,2.4),(0,5.3)]):light('Preview_PendantLight_'+str(i),(x,y,3.79),(x,y,0),190,1.8,(1,.93,.80))
 module('08_wall_layout.py')['apply']()
 ld=bpy.data.lights.new('Preview_AfternoonSun','SUN');lo=bpy.data.objects.new(ld.name,ld);s.collection.objects.link(lo);lo.rotation_euler=Vector((1,-.42,-.55)).to_track_quat('-Z','Y').to_euler();ld.energy=1.2;ld.angle=.12;ld.color=(1,.91,.74);lo['adult_export_exclude']=True
 if not s.world:s.world=bpy.data.worlds.new('Adult_Preview_World')
 s.world.use_nodes=True;bg=next(n for n in s.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs['Color'].default_value=(.56,.65,.66,1);bg.inputs['Strength'].default_value=.32
 s.camera=camera('Preview_Interior',(0,-3.9,2.2),(0,5.2,1.9),19)
 camera('Preview_Overview',(9,-13,17),(0,2.3,1),36)
 camera('Preview_WorkDesk',(3.35,5.7,2.35),(7.20,2.65,.95),29)
 camera('Preview_Archive',(2.45,5.8,2.0),(6.25,9,1.35),32)
 camera('Preview_Reading',(-3.65,6.7,2.0),(-7.25,3.5,1.1),32)
 try:s.render.engine='CYCLES'
 except TypeError:pass
 if s.render.engine=='CYCLES':s.cycles.samples=32;s.cycles.use_denoising=True
 s.render.resolution_x=1440;s.render.resolution_y=960;s.render.resolution_percentage=100
 assert 'PNG' in {i.identifier for i in s.render.image_settings.bl_rna.properties['file_format'].enum_items};s.render.image_settings.file_format='PNG'
 s.view_settings.exposure=.35
 for area in bpy.context.screen.areas:
  if area.type=='VIEW_3D':
   area.spaces.active.region_3d.view_perspective='CAMERA'
   area.spaces.active.shading.color_type='MATERIAL'
 s.view_layers[0].name='Complete_Room'
 bpy.data.orphans_purge(do_local_ids=True,do_linked_ids=False,do_recursive=True)
 bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_AdultOffice.blend'))
 print(json.dumps({'scene':s.name,'objects':len(s.objects),'mesh':sum(o.type=='MESH' for o in s.objects),'motions':[o.name for o in s.objects if o.get('adult_motion')],'pickups':[o.name for o in s.objects if o.get('adult_pickup')]}))
if __name__=='__main__':run()
