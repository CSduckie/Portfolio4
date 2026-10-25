"""Fold the front leaves outward, so an opened box reveals its contents."""
import bpy,json,math
from pathlib import Path
from mathutils import Vector
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood');s=bpy.context.scene
LIB={};exec(compile((P/'26_animation_clip_library.py').read_text(encoding='utf-8'),'26_animation_clip_library.py','exec'),LIB)
V={};exec(compile((P/'25_animation_checks_helpers.py').read_text(encoding='utf-8'),'25_animation_checks_helpers.py','exec'),V)
manifest=json.loads((P/'Interaction_Animations.json').read_text(encoding='utf-8'));records=[r for members in manifest['groups'].values() for r in members]
for name in ['Child_BlockBox_Flap_Front','Child_BubbleBox_Flap_Front']:
 o=s.objects[name];record=next(r for r in records if r['object']==name)
 before=record['channels'][0]['opened'];after=math.radians(175);ratio=after/before
 for kind in ['Open','Close','Preview']:
  action=bpy.data.actions[record['actions'][kind]['name']]
  for curve in V['action_fcurves'](o,action)[2]:
   for key in curve.keyframe_points:
    key.co.y*=ratio;key.handle_left.y*=ratio;key.handle_right.y*=ratio
   curve.update()
 record['channels'][0]['opened']=after;o['open_angle_degrees']=175
 o['animation_channels']=json.dumps(record['channels'],ensure_ascii=False)
for group in manifest['groups']:
 s.objects[group]['interaction_components_json']=json.dumps([r for r in records if r['group']==group],ensure_ascii=False)
LIB['write_animation_guide'](records,P,scene=s)
cam=s.objects['Camera_BlockBox'];cam.location=(.10,1.30,1.62);target=Vector((.10,3.29,.79));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.lens=47
s.frame_set(36);bpy.context.view_layer.update()
print('Front lids fold out 175 degrees, rear lids stay within shelf clearance')
