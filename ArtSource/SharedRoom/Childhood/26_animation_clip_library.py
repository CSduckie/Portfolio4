"""Single-object Open/Close/Preview action library for Blender 5.x.

This file only defines functions. It does not alter or save the scene on import.
Use create_motion_clips(obj, group, name, path, axis, closed, opened).
Optional channels=[{path, axis, closed, opened, open_start, open_end}, ...]
supports multiple channels on that same object, never multiple object slots.
"""
import bpy
import json
from pathlib import Path


def _set_value(obj, path, axis, value):
    if axis is None:
        if not hasattr(obj, path):
            raise ValueError('Scalar channels require a direct Object RNA property: ' + path)
        setattr(obj, path, value)
    else:
        target = obj.path_resolve(path)
        target[axis] = value


def _curves_for_active_slot(obj):
    action = obj.animation_data.action
    slot = obj.animation_data.action_slot
    for layer in action.layers:
        for strip in layer.strips:
            for channelbag in strip.channelbags:
                if channelbag.slot == slot:
                    yield from channelbag.fcurves


def _smooth_active_keys(obj):
    for curve in _curves_for_active_slot(obj):
        for key in curve.keyframe_points:
            interpolation = {item.identifier for item in key.bl_rna.properties['interpolation'].enum_items}
            left_handles = {item.identifier for item in key.bl_rna.properties['handle_left_type'].enum_items}
            right_handles = {item.identifier for item in key.bl_rna.properties['handle_right_type'].enum_items}
            if 'BEZIER' not in interpolation or 'AUTO_CLAMPED' not in left_handles or 'AUTO_CLAMPED' not in right_handles:
                raise RuntimeError('This Blender build lacks the expected safe interpolation modes')
            key.interpolation = 'BEZIER'
            key.handle_left_type = 'AUTO_CLAMPED'
            key.handle_right_type = 'AUTO_CLAMPED'
        curve.update()


def _key_points(channel, kind):
    start, end = channel['open_start'], channel['open_end']
    closed, opened = channel['closed'], channel['opened']
    opening = {1.0: closed, float(start): closed, float(end): opened, 36.0: opened}
    if kind == 'Open':
        return sorted(opening.items())
    # Reverse both channel values and stagger timings, keeping the shared 1-36 range.
    closing = {37.0-frame: value for frame, value in opening.items()}
    if kind == 'Close':
        return sorted(closing.items())
    preview = dict(opening)
    preview.update({frame+59.0: value for frame, value in closing.items()})
    return sorted(preview.items())


def _new_action(obj, action_name, channels, kind, group_name):
    obj.animation_data.action = None
    for channel in channels:
        for frame, value in _key_points(channel, kind):
            _set_value(obj, channel['path'], channel['axis'], value)
            kwargs = {'data_path': channel['path'], 'frame': frame, 'group': group_name}
            if channel['axis'] is not None:
                kwargs['index'] = channel['axis']
            obj.keyframe_insert(**kwargs)
    action = obj.animation_data.action
    action.name = action_name
    action.use_fake_user = True
    action['interaction_group'] = group_name
    action['animated_object'] = obj.name
    action['clip_kind'] = kind
    action['clip_frame_start'] = 1
    action['clip_frame_end'] = 95 if kind == 'Preview' else 36
    _smooth_active_keys(obj)
    slot = obj.animation_data.action_slot
    if len(action.slots) != 1:
        raise AssertionError('Expected exactly one object slot: ' + action.name)
    return action, slot


def create_motion_clips(obj, group, name, path=None, axis=None, closed=None, opened=None,
                        *, channels=None, open_start=1, open_end=36):
    """Create independent clips and bind Preview; keep any original action alive.

    group is a root Object or its name. name is a unique action prefix, such as
    Child_BlockBox_FrontFlap. closed/opened are numeric channel values in Blender
    units (radians for rotation_euler). For staggered folding, use open_start/end.
    Every Open and Close clip spans frames 1-36, with holds outside its motion.
    The returned JSON-safe record can be passed to write_animation_guide().
    """
    if isinstance(obj, str):
        obj = bpy.data.objects[obj]
    group_obj = bpy.data.objects.get(group) if isinstance(group, str) else group
    group_name = group if isinstance(group, str) else group.name
    action_names = {kind: name+'_'+kind for kind in ('Open', 'Close', 'Preview')}
    duplicates = [n for n in action_names.values() if n in bpy.data.actions]
    if duplicates:
        raise AssertionError('Clips already exist; refusing to silently duplicate: ' + ', '.join(duplicates))
    if channels is None:
        if path is None or closed is None or opened is None:
            raise ValueError('Provide path/closed/opened, or an explicit channels list')
        channels = [{'path': path, 'axis': axis, 'closed': closed, 'opened': opened,
                     'open_start': open_start, 'open_end': open_end}]
    normalized = []
    for channel in channels:
        channel = dict(channel)
        channel.setdefault('axis', None)
        channel.setdefault('open_start', open_start)
        channel.setdefault('open_end', open_end)
        if not 1 <= channel['open_start'] < channel['open_end'] <= 36:
            raise ValueError('Motion times must satisfy 1 <= open_start < open_end <= 36')
        obj.path_resolve(channel['path'])
        for key in ('closed', 'opened'):
            channel[key] = float(channel[key])
        normalized.append(channel)
    scene = bpy.context.scene
    current_frame, current_subframe = scene.frame_current, scene.frame_subframe
    anim = obj.animation_data_create()
    previous = anim.action
    if previous is not None:
        previous.use_fake_user = True
    actions, slots = {}, {}
    for kind in ('Open', 'Close', 'Preview'):
        actions[kind], slots[kind] = _new_action(obj, action_names[kind], normalized, kind, group_name)
    anim.action = actions['Preview']
    anim.action_slot = slots['Preview']
    obj['interaction_group'] = group_name
    obj['open_action'] = actions['Open'].name
    obj['close_action'] = actions['Close'].name
    obj['preview_action'] = actions['Preview'].name
    obj['animation_open_frame'] = 36
    obj['animation_closed_frames'] = [1, 95]
    obj['animation_channels'] = json.dumps(normalized, ensure_ascii=False)
    record = {'object': obj.name, 'group': group_name, 'channels': normalized,
              'actions': {kind: {'name': actions[kind].name, 'slot': slots[kind].identifier,
                                 'frames': [1, 95 if kind == 'Preview' else 36]}
                          for kind in actions},
              'previous_action_preserved': previous.name if previous else None}
    if group_obj is not None:
        existing = json.loads(group_obj.get('interaction_components_json', '[]'))
        existing = [entry for entry in existing if entry.get('object') != obj.name]
        existing.append(record)
        group_obj['interaction_components_json'] = json.dumps(existing, ensure_ascii=False)
        group_obj['interaction_preview'] = 'Frame 1 closed; 36 open; 60 hold; 95 closed'
    scene.frame_set(current_frame, subframe=current_subframe)
    bpy.context.view_layer.update()
    return record


def write_animation_guide(records, output_directory, *, scene=None,
                          text_name='MOL_Interaction_Animation_Guide'):
    """Write a manifest and a human-readable guide into Blender and the source folder."""
    scene = scene or bpy.context.scene
    groups = {}
    for record in records:
        groups.setdefault(record['group'], []).append(record)
    manifest = {'scene': scene.name, 'fps': scene.render.fps / scene.render.fps_base,
                'preview_frames': {'closed': 1, 'open': 36, 'hold': 60, 'closed_again': 95},
                'clip_frames': [1, 36], 'bookcase_animation': False,
                'groups': groups, 'component_count': len(records)}
    lines = [
        '儿童房交互动画 / Blender',
        '',
        '时间线预览：第1帧全部关闭，第36帧全部打开，第60帧保持打开，第95帧重新关闭。',
        '每个活动组件保留独立 Open、Close 和 Preview 动作；Open/Close 均为1—36帧。',
        '折盖的关闭顺序与打开顺序相反。每个动作仅含一个对象槽，旋转以弧度记录。',
        '书柜保留开放式结构，不增加柜门或动画。',
        '',
    ]
    for group_name, members in groups.items():
        lines.append(group_name)
        for record in members:
            lines.append('  '+record['object'])
            for kind in ('Open', 'Close', 'Preview'):
                lines.append('    '+kind+': '+record['actions'][kind]['name'])
            for channel in record['channels']:
                lines.append('    '+channel['path']+'['+str(channel['axis'])+']: '
                             +str(channel['closed'])+' -> '+str(channel['opened'])
                             +'；打开运动 '+str(channel['open_start'])+'—'+str(channel['open_end'])+'帧')
        lines.append('')
    lines += [
        '后续导出说明：',
        '同一交互组的左右柜门或多个盒盖需共同导出与播放。当前交付为 Blender 动作，未绑定 Unity 交互。',
        '若导出 FBX：选择整个交互组，在场景时间范围内烘焙所有组件，并关闭 All Actions 和 NLA Strips。',
        '可将 Preview 1—95帧作为一个包含全组组件的 take，再在 Unity 按1—36和60—95帧划分开、关片段。',
        '不要使用 All Actions 自动遍历这些单对象动作来代替多组件整组烘焙；该导出器按对象/slot导出。',
    ]
    guide = '\n'.join(lines)+'\n'
    directory = Path(output_directory)
    directory.mkdir(parents=True, exist_ok=True)
    (directory/'Interaction_Animations.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding='utf-8')
    (directory/'Interaction_Animations_README.txt').write_text(guide, encoding='utf-8')
    text = bpy.data.texts.get(text_name) or bpy.data.texts.new(text_name)
    text.clear()
    text.write(guide)
    scene['interaction_animation_manifest'] = 'Interaction_Animations.json'
    scene['interaction_animation_guide'] = text.name
    return manifest
