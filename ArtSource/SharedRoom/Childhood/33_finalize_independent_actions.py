"""Give every source Open/Close action its own full motion; retain staged Preview."""
import bpy
import json
from pathlib import Path

base = Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
manifest_path = base/'Interaction_Animations.json'
manifest = json.loads(manifest_path.read_text(encoding='utf-8-sig'))
assert Path(bpy.data.filepath).resolve() == (base/'MirrorOfLife_ChildhoodRoom.blend').resolve()

for records in manifest['groups'].values():
    for record in records:
        for kind in ('Open','Close'):
            action = bpy.data.actions[record['actions'][kind]['name']]
            assert len(action.slots) == 1
            curves = [curve for layer in action.layers for strip in layer.strips
                      for bag in strip.channelbags for curve in bag.fcurves]
            for channel in record['channels']:
                curve = next(c for c in curves if c.data_path == channel['path'] and c.array_index == channel['axis'])
                curve.keyframe_points.clear()
                first, last = channel['closed'], channel['opened']
                if kind == 'Close':
                    first, last = last, first
                for frame, value in [(1,first),(36,last)]:
                    key = curve.keyframe_points.insert(frame,value)
                    assert 'BEZIER' in {e.identifier for e in key.bl_rna.properties['interpolation'].enum_items}
                    assert 'AUTO_CLAMPED' in {e.identifier for e in key.bl_rna.properties['handle_left_type'].enum_items}
                    key.interpolation = 'BEZIER'
                    key.handle_left_type = key.handle_right_type = 'AUTO_CLAMPED'
                curve.update()
                assert abs(curve.evaluate(1)-first) < 1e-5
                assert abs(curve.evaluate(36)-last) < 1e-5
            action['independent_clip'] = True
            action['note'] = 'Full independent motion, frames 1-36. Preview action retains room staging.'
            record['actions'][kind]['independent'] = True
        obj = bpy.data.objects[record['object']]
        obj['unity_component_fbx'] = 'UnityIndependent/Components/'+obj.name+'.fbx'
        obj['unity_animator_parameter'] = 'IsOpen'

manifest['independent_unity_package'] = 'UnityIndependent'
manifest['standalone_motion_frames'] = [1,36]
manifest['timing_note'] = 'channels open_start/open_end describe Preview staging only; standalone Open/Close each move over full 1-36.'
manifest_path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
guide = '''INDEPENDENT UNITY ANIMATIONS

14 moving parts have individual Open and Close actions (28 motion clips).
Each source action owns exactly one object slot. Standalone actions move immediately,
over frames 1-36 at 24 fps. Preview actions only demonstrate the staged room interaction.

Use the UnityIndependent package for Unity. Each component FBX has only its own two takes.
Generated/Prefabs contains assembled furniture and boxes; each moving part has its own
Animator/Controller and bool IsOpen. Root placement is separate from the animated Motion.
Use IsOpen=true to open and false to close. Bookcase has no animation.

For box use inside the toy cabinet: open cabinet doors first. Block box opens front/back
flaps before side flaps; close in reverse order. No such sequence is baked into the
standalone clips, so gameplay can control each part independently.

See UnityIndependent/README.txt for import and naming details.
'''
text = bpy.data.texts.get('MOL_Interaction_Animation_Guide') or bpy.data.texts.new('MOL_Interaction_Animation_Guide')
text.clear()
text.write(guide)
(base/'Interaction_Animations_README.txt').write_text(guide,encoding='utf-8')
bpy.context.scene['unity_independent_package'] = str(base/'UnityIndependent')
bpy.context.scene.frame_set(1)
bpy.data.objects['Room_Roof_Optional'].hide_set(True)
bpy.data.objects['Room_Roof_Optional'].hide_render = True
bpy.ops.wm.save_as_mainfile(filepath=str(base/'MirrorOfLife_ChildhoodRoom.blend'))
print(json.dumps({'independentSourceActions':28,'saved':bpy.data.filepath,'sourceObjects':len(bpy.context.scene.objects),'sourceActions':len(bpy.data.actions)}))
