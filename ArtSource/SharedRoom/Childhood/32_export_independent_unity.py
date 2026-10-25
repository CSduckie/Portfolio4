"""Export isolated furniture and per-part animation FBXs without modifying room geometry."""
import bpy
import json
from pathlib import Path
from mathutils import Matrix

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
OUT = BASE / 'UnityIndependent'
SOURCE = json.loads((BASE / 'Interaction_Animations.json').read_text(encoding='utf-8-sig'))
GROUPS = [
    ('BedsideTable', 'Child_BedsideTable_Root', ['Child_BedsideAlarm_Root']),
    ('GameStorage', 'Child_GameCabinet_Root', ['Child_PottedGrass_Root']),
    ('Wardrobe', 'Child_Wardrobe_Root', []),
    ('BlockBox', 'Child_Box_Blocks', ['Child_Block_Cube_01', 'Child_Block_Cube_02', 'Child_Block_Ramp_01', 'Child_Block_Ramp_02', 'Child_Block_Ramp_03']),
    ('BubbleBox', 'Child_Box_04_Coral', ['Child_BubbleWand']),
    ('ToyCabinet', 'Child_Cabinet_Root', ['Child_Box_01_Kraft', 'Child_Box_02_Blue', 'Child_Box_03_Sage', 'Child_Box_05_Cream', 'Child_Box_06_Archive', 'Child_Box_07_Teal', 'Child_Box_08_Ochre']),
]


def enum_check():
    props = bpy.ops.export_scene.fbx.get_rna_type().properties
    for prop, value in [('apply_scale_options','FBX_SCALE_UNITS'), ('mesh_smooth_type','OFF'), ('axis_forward','-Z'), ('axis_up','Y'), ('path_mode','AUTO')]:
        assert value in {i.identifier for i in props[prop].enum_items}, (prop, value)
    assert 'XYZ' in {i.identifier for i in bpy.types.Object.bl_rna.properties['rotation_mode'].enum_items}
    assert 'LINEAR' in {i.identifier for i in bpy.types.Keyframe.bl_rna.properties['interpolation'].enum_items}
    assert 'REPLACE' in {i.identifier for i in bpy.types.NlaStrip.bl_rna.properties['blend_type'].enum_items}
    assert 'NOTHING' in {i.identifier for i in bpy.types.NlaStrip.bl_rna.properties['extrapolation'].enum_items}


class Scratch:
    def __init__(self, source_scene):
        self.original = source_scene
        self.original_view_layer = bpy.context.window.view_layer
        self.scene = bpy.data.scenes.new('__MOL_Independent_Export')
        self.scene.render.fps = 24
        self.scene.frame_start, self.scene.frame_end = 1, 85
        self.scene.unit_settings.scale_length = 1.0
        self.objects, self.actions = [], []
        bpy.context.window.scene = self.scene

    def empty(self, name, parent=None, local=None):
        obj = bpy.data.objects.new(name, None)
        self.scene.collection.objects.link(obj)
        self.objects.append(obj)
        obj.parent = parent
        obj.matrix_parent_inverse = Matrix.Identity(4)
        obj.matrix_basis = Matrix.Identity(4) if local is None else local
        return obj

    def clone(self, src, parent, local=None, name=None):
        obj = src.copy()
        obj.name = name or src.name
        self.scene.collection.objects.link(obj)
        self.objects.append(obj)
        obj.animation_data_clear()
        for constraint in list(obj.constraints):
            obj.constraints.remove(constraint)
        obj.parent = parent
        obj.matrix_parent_inverse = Matrix.Identity(4)
        obj.matrix_basis = src.matrix_local.copy() if local is None else local
        obj.hide_viewport = False
        obj.hide_render = False
        obj.hide_set(False)
        return obj

    def branch(self, src, parent, local=None, excluded=()):
        if src.name in excluded:
            return None
        obj = self.clone(src, parent, local)
        for child in src.children:
            self.branch(child, obj, excluded=excluded)
        return obj

    def export(self, filepath, animated):
        self.scene.frame_set(1)
        for obj in self.objects:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = self.objects[0]
        result = bpy.ops.export_scene.fbx(
            filepath=str(filepath), check_existing=False, use_selection=True,
            global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
            use_space_transform=True, bake_space_transform=False,
            object_types={'EMPTY','MESH'}, use_mesh_modifiers=True,
            mesh_smooth_type='OFF', use_triangles=True, use_custom_props=True,
            add_leaf_bones=False, bake_anim=animated,
            bake_anim_use_nla_strips=animated, bake_anim_use_all_actions=False,
            bake_anim_force_startend_keying=True, bake_anim_step=1.0,
            bake_anim_simplify_factor=0.0, path_mode='AUTO', embed_textures=False,
            axis_forward='-Z', axis_up='Y')
        assert 'FINISHED' in result and filepath.exists()

    def close(self):
        bpy.context.window.scene = self.original
        bpy.context.window.view_layer = self.original_view_layer
        for obj in self.objects:
            bpy.data.objects.remove(obj, do_unlink=True)
        for action in self.actions:
            bpy.data.actions.remove(action)
        bpy.data.scenes.remove(self.scene)


def action_curves(action):
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                yield from bag.fcurves


def export_component(scene, rec):
    src = bpy.data.objects[rec['object']]
    rest = src.matrix_local.copy()
    assert max(abs(s-1.0) for s in src.scale) < 1e-5, src.name
    assert max(abs(v) for v in src.rotation_euler) < 1e-5, src.name
    scratch = Scratch(scene)
    try:
        root = scratch.empty('AssetRoot')
        motion = scratch.clone(src, root, Matrix.Identity(4), 'Motion')
        motion.rotation_mode = 'XYZ'
        for child in src.children:
            scratch.branch(child, motion)
        anim = motion.animation_data_create()
        for kind in ('Open', 'Close'):
            anim.action = None
            motion.location = (0,0,0)
            motion.rotation_euler = (0,0,0)
            for channel in rec['channels']:
                delta = channel['opened'] - channel['closed']
                for frame in range(1,37):
                    t = (frame-1)/35.0
                    smooth = t*t*(3.0-2.0*t)
                    value = delta * (smooth if kind == 'Open' else 1.0-smooth)
                    getattr(motion, channel['path'])[channel['axis']] = value
                    motion.keyframe_insert(data_path=channel['path'], index=channel['axis'], frame=frame)
            action = anim.action
            scratch.actions.append(action)
            action.name = '__Unity_' + rec['object'] + '_' + kind
            for curve in action_curves(action):
                for key in curve.keyframe_points:
                    key.interpolation = 'LINEAR'
            slot = anim.action_slot
            anim.action = None
            track = anim.nla_tracks.new()
            track.name = rec['object'] + '_' + kind
            strip = track.strips.new(track.name, 1 if kind == 'Open' else 50, action)
            strip.action_slot = slot
            strip.name = track.name
            strip.blend_type = 'REPLACE'
            strip.extrapolation = 'NOTHING'
        filepath = OUT / 'Components' / (src.name+'.fbx')
        scratch.export(filepath, True)
        return {'id':src.name, 'model':'Components/'+filepath.name,
                'socket':src.name+'_Socket', 'motion':'Motion',
                'openTake':src.name+'_Open', 'closeTake':src.name+'_Close',
                'durationSeconds':35/24, 'closedLocalMatrixBlender':[list(row) for row in rest],
                'sourceChannels':rec['channels']}
    finally:
        scratch.close()


def source_bounds(group_id, name, extras, attachments):
    roots = [bpy.data.objects[name]] + [bpy.data.objects[n] for n in extras]
    lookup = {gid:(n,e) for gid,n,e in GROUPS}
    for attachment in attachments:
        attached_name, attached_extras = lookup[attachment['groupId']]
        roots += [bpy.data.objects[attached_name]] + [bpy.data.objects[n] for n in attached_extras]
    objects = set()
    for root in roots:
        objects.update([root]+list(root.children_recursive))
    inv = bpy.data.objects[name].matrix_world.inverted()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    points = []
    for obj in objects:
        if obj.type != 'MESH':
            continue
        evaluated = obj.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        points += [inv @ evaluated.matrix_world @ vertex.co for vertex in mesh.vertices]
        evaluated.to_mesh_clear()
    lower = [min(point[i] for point in points) for i in range(3)]
    upper = [max(point[i] for point in points) for i in range(3)]
    return {
        'expectedBoundsCenterUnity':{c:(lower[i]+upper[i])/2 for c,i in zip('xyz',[0,2,1])},
        'expectedBoundsSizeUnity':{c:upper[i]-lower[i] for c,i in zip('xyz',[0,2,1])}}


def export_group(scene, group_id, name, extras):
    src = bpy.data.objects[name]
    inv = src.matrix_world.inverted()
    records = SOURCE['groups'][name]
    moving = {rec['object'] for rec in records}
    scratch = Scratch(scene)
    attachments = []
    try:
        root = scratch.empty('AssetRoot')
        for child in src.children:
            scratch.branch(child, root, excluded=moving)
        for extra in extras:
            obj = bpy.data.objects[extra]
            scratch.branch(obj, root, inv @ obj.matrix_world)
        for rec in records:
            obj = bpy.data.objects[rec['object']]
            scratch.empty(obj.name+'_Socket', root, inv @ obj.matrix_world)
        if group_id == 'ToyCabinet':
            for attach_id, attach_name in [('BlockBox','Child_Box_Blocks'),('BubbleBox','Child_Box_04_Coral')]:
                scratch.empty(attach_id+'_Socket', root, inv @ bpy.data.objects[attach_name].matrix_world)
                attachments.append({'groupId':attach_id,'socket':attach_id+'_Socket'})
        filepath = OUT / 'Models' / (group_id+'.fbx')
        scratch.export(filepath, False)
    finally:
        scratch.close()
    return {'id':group_id, 'sourceRoot':name, 'model':'Models/'+filepath.name,
            'sourceWorldMatrixBlender':[list(row) for row in src.matrix_world],
            'attachments':attachments,
            'components':[export_component(scene, rec) for rec in records],
            **source_bounds(group_id,name,extras,attachments)}


def run():
    enum_check()
    scene = bpy.context.scene
    assert scene.name == 'MOL_ChildhoodBedroom'
    original_view_layer = bpy.context.window.view_layer
    original_frame, original_subframe = scene.frame_current, scene.frame_subframe
    original_count = len(scene.objects)
    original_actions = set(a.name for a in bpy.data.actions)
    for dirname in ('Models','Components'):
        (OUT/dirname).mkdir(parents=True,exist_ok=True)
    scene.frame_set(1)
    try:
        manifest = {'schemaVersion':1,'sourceBlend':bpy.data.filepath,'fps':24,
                    'unit':'meter','independentComponentCount':14,'groups':[]}
        for group_id, name, extras in GROUPS:
            manifest['groups'].append(export_group(scene, group_id, name, extras))
        (OUT/'Independent_Animations.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
        assert len(scene.objects) == original_count
        assert set(a.name for a in bpy.data.actions) == original_actions
        print(json.dumps({'exportedGroups':6,'exportedComponents':14,'takes':28,'sourceObjectsUnchanged':original_count,'output':str(OUT)},indent=2))
    finally:
        bpy.context.window.scene = scene
        bpy.context.window.view_layer = original_view_layer
        scene.frame_set(original_frame, subframe=original_subframe)


if __name__ == '__main__':
    run()
