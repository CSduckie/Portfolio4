"""Cabinet doors clear the box lids before folding; close in the reverse order."""
import bpy,json
from pathlib import Path
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood');s=bpy.context.scene
LIB={};exec(compile((P/'26_animation_clip_library.py').read_text(encoding='utf-8'),'26_animation_clip_library.py','exec'),LIB)
V={};exec(compile((P/'25_animation_checks_helpers.py').read_text(encoding='utf-8'),'25_animation_checks_helpers.py','exec'),V)
manifest=json.loads((P/'Interaction_Animations.json').read_text(encoding='utf-8'));records=[r for members in manifest['groups'].values() for r in members]
for record in records:
 name=record['object'];timing=None
 if name.startswith('Child_Cabinet_Door_'):timing=(1,14)
 elif name in ['Child_BlockBox_Flap_Front','Child_BlockBox_Flap_Back']:timing=(15,27)
 elif name in ['Child_BlockBox_Flap_Left','Child_BlockBox_Flap_Right']:timing=(28,36)
 elif name.startswith('Child_BubbleBox_Flap_'):timing=(15,36)
 if timing is None:continue
 obj=s.objects[name];channel=record['channels'][0];channel['open_start'],channel['open_end']=timing
 for kind in ['Open','Close','Preview']:
  action=bpy.data.actions[record['actions'][kind]['name']]
  for curve in V['action_fcurves'](obj,action)[2]:
   curve.keyframe_points.clear()
   for frame,value in LIB['_key_points'](channel,kind):curve.keyframe_points.insert(frame,value)
   for key in curve.keyframe_points:
    allowed={item.identifier for item in key.bl_rna.properties['interpolation'].enum_items}
    handles={item.identifier for item in key.bl_rna.properties['handle_left_type'].enum_items}
    assert 'BEZIER' in allowed and 'AUTO_CLAMPED' in handles
    key.interpolation='BEZIER';key.handle_left_type='AUTO_CLAMPED';key.handle_right_type='AUTO_CLAMPED'
   curve.update()
 obj['animation_channels']=json.dumps(record['channels'],ensure_ascii=False)
for group in manifest['groups']:
 s.objects[group]['interaction_components_json']=json.dumps([r for r in records if r['group']==group],ensure_ascii=False)
LIB['write_animation_guide'](records,P,scene=s)
s.objects['Child_Box_Blocks']['interaction_requirement']='Open toy-cabinet doors before operating the box; close box before cabinet'
s.objects['Child_Box_04_Coral']['interaction_requirement']='Open toy-cabinet doors before operating the box; close box before cabinet'
s.frame_set(36);bpy.context.view_layer.update()
print('Sequenced cabinet doors first, outer lids second, inner flaps last; reverse sequence on closing')
