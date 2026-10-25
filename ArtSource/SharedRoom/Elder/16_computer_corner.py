"""Append independent copies of the Student computer set into the Elder room.

build(C, roomroot) only creates this new subtree and removes its temporary
library scenes/data. It never saves, exports, edits source files/materials,
or deletes existing Elder objects. Blender coordinates are (x, depth, height).
"""
import math
import re
from pathlib import Path

import bpy
from mathutils import Matrix

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom')
MODULE = BASE / 'Student/Revision20261022/ComputerCorner/ComputerDesk.blend'
STUDENT = BASE / 'Student/MirrorOfLife_StudentRoom.blend'


def build(C, roomroot):
    elder = bpy.context.scene
    window = bpy.context.window
    assert window is not None, 'Scene activation requires a Blender window'
    assert elder.name == 'MOL_ElderBedroom'
    assert roomroot.name in elder.objects
    assert max(abs(roomroot.matrix_world[r][c] - (1 if r == c else 0))
               for r in range(4) for c in range(4)) < 1e-6, 'Room root must be identity'
    assert not any(o.name.startswith('Elder_ComputerCorner_Root')
                   for o in elder.objects), 'Computer corner already exists'
    assert MODULE.is_file() and STUDENT.is_file()
    original_objects = set(bpy.data.objects)
    original_scene_objects = set(elder.objects)
    original_world = {o: o.matrix_world.copy() for o in elder.objects}
    made, records = [], []

    def canonical(name):
        return re.sub(r'(?:\.\d{3})+$', '', name)

    def group(name, parent):
        obj = C.empty(name, (0, 0, 0), parent)
        obj['unity_collider'] = 'none'
        made.append(obj)
        return obj

    total = group('Elder_ComputerCorner_Root', roomroot)
    groups = {key: group('Elder_ComputerDesk_' + key, total)
              for key in ('Frame', 'Equipment', 'Tower', 'Chair')}
    turn = Matrix.Rotation(math.pi / 2, 4, 'Z')
    transforms = {
        'Frame': Matrix.Translation((2.1, -.55, 0)) @ turn
                 @ Matrix.Diagonal((.80 / .72, 2.25 / 1.8, .78 / .88, 1))
                 @ Matrix.Translation((4.4, .85, -.015)),
        'Equipment': Matrix.Translation((2.1, -.55, .78)) @ turn
                     @ Matrix.Translation((4.4, .85, -.895)),
        'Tower': Matrix.Translation((2.1, -.55, 0)) @ turn
                 @ Matrix.Translation((4.4, .85, -.015)),
        'Chair': Matrix.Translation((2.1, .65, 0)) @ turn
                 @ Matrix.Translation((3.622567, 1.03, -.015)),
    }

    def material_key(source_name, material, kind):
        name = canonical(material.name) if material else ''
        if source_name == 'StudentV2_Monitor_Display':
            return 'Screen'
        if kind == 'Frame':
            if source_name.endswith('_Top'):
                return 'OakLight'
            if '_Grain_' in source_name or source_name.endswith('_FrontEdge'):
                return 'Oak'
            if '_Foot_' in source_name:
                return 'Graphite'
            return 'Ceiling'
        if kind == 'Chair':
            if name in ('STUDENT_Revision_RubberCharcoal', 'StudentV2_SeatTeal'):
                return 'SageLight'
            if name in ('STUDENT_Revision_RubberEdge', 'StudentV2_SeatSeam'):
                return 'Sage'
            if name == 'StudentV2_MeshDark':
                return 'Graphite'
        mapping = {
            'StudentV2_Walnut': 'OakLight', 'StudentV2_WalnutEdge': 'Oak',
            'StudentV2_OakGrain': 'Oak', 'StudentV2_Cream': 'Ceiling',
            'StudentV2_Steel': 'Graphite', 'StudentV2_SteelHighlight': 'Metal',
            'StudentV2_Rubber': 'Dark', 'StudentV2_Ink': 'Ink',
            'StudentV2_Paper': 'Paper', 'StudentV2_Teal': 'Sage',
            'StudentV2_ScreenLight': 'Screen', 'StudentV2_Screen': 'Screen',
            'StudentV2_WhiteMark': 'Paper',
        }
        assert name in mapping, 'Unmapped original material: ' + source_name + ' / ' + name
        return mapping[name]

    def output_name(source_name):
        for prefix, replacement in (
                ('StudentV3_ComputerDesk_', ''),
                ('StudentV5_ComputerChair_', 'Chair_'),
                ('StudentV2_', '')):
            if source_name.startswith(prefix):
                return 'Elder_ComputerDesk_' + replacement + source_name[len(prefix):]
        raise AssertionError('Unexpected source object ' + source_name)

    def clone(old, world, source_file, kind):
        source_name = canonical(old.name)
        assert old.type == 'MESH'
        assert not old.rigid_body, 'Unexpected source rigid body ' + source_name
        new_name = output_name(source_name)
        assert new_name not in bpy.data.objects, 'Duplicate destination ' + new_name
        # Copy the original mesh/material slots, never evaluated material IDs.
        original_materials = list(old.data.materials)
        targets = [C.mat(material_key(source_name, mat, kind)) for mat in original_materials]
        assert targets, 'Mesh without material: ' + source_name
        obj = old.copy()
        obj.name = new_name
        obj.data = old.data.copy()
        obj.data.name = new_name + '_Mesh'
        obj.animation_data_clear()
        if hasattr(obj.data, 'animation_data_clear'):
            obj.data.animation_data_clear()
        for constraint in list(obj.constraints):
            obj.constraints.remove(constraint)
        for key in list(obj.keys()):
            del obj[key]
        for key in list(obj.data.keys()):
            del obj.data[key]
        obj.data.materials.clear()
        for material in targets:
            obj.data.materials.append(material)
        for slot, material in zip(obj.material_slots, targets):
            slot.link = 'DATA'
            slot.material = material
        elder.collection.objects.link(obj)
        obj.parent = groups[kind]
        obj.matrix_parent_inverse = Matrix.Identity(4)
        obj.delta_location = (0, 0, 0)
        obj.delta_rotation_euler = (0, 0, 0)
        obj.delta_rotation_quaternion = (1, 0, 0, 0)
        obj.delta_scale = (1, 1, 1)
        obj.matrix_world = transforms[kind] @ world[old]
        # The source front trim shares its front plane with the tabletop.
        # A tiny outward offset avoids z-fighting after the scaled reuse.
        if source_name == 'StudentV3_ComputerDesk_FrontEdge':
            obj.location.y += .0015
            obj['elder_trim_clearance_mm'] = 1.5
        obj.hide_render = False
        obj.hide_viewport = False
        obj.hide_set(False)
        obj['unity_collider'] = 'mesh' if old.get('unity_collider') == 'mesh' else 'none'
        obj['elder_reuse_source_object'] = source_name
        obj['elder_reuse_source_blend'] = str(source_file)
        made.append(obj)
        records.append({'name': obj.name, 'sourceObject': source_name,
                        'sourceBlend': str(source_file), 'group': kind,
                        'collider': obj['unity_collider']})

    def with_library(source_file, scene_name, consumer):
        # Track only newly loaded datablocks. Pre-existing Elder objects and
        # even its unused datablocks are never included in cleanup candidates.
        types = ('objects', 'scenes', 'collections', 'meshes', 'curves',
                 'cameras', 'lights', 'materials', 'actions')
        before = {kind: set(getattr(bpy.data, kind)) for kind in types}
        imported = {}
        try:
            with bpy.data.libraries.load(str(source_file), link=False) as (src, dst):
                assert scene_name in src.scenes, 'Missing library scene: ' + scene_name
                dst.scenes = [scene_name]
            imported = {kind: set(getattr(bpy.data, kind)) - before[kind] for kind in types}
            source = dst.scenes[0]
            assert source is not None
            window.scene = source
            source.frame_set(1)
            bpy.context.view_layer.update()
            world = {obj: obj.matrix_world.copy() for obj in source.objects}
            window.scene = elder
            bpy.context.view_layer.update()
            consumer(source, world, source_file)
        finally:
            window.scene = elder
            # No source object is reused directly: every retained mesh is an
            # independent copy, linked only to the new Elder subtree.
            for obj in imported.get('objects', ()):
                assert obj not in original_objects and obj not in made
                bpy.data.objects.remove(obj, do_unlink=True)
            for scene in imported.get('scenes', ()):
                assert scene != elder
                bpy.data.scenes.remove(scene)
            for collection in imported.get('collections', ()):
                bpy.data.collections.remove(collection, do_unlink=True)
            # Scoped orphan cleanup, never a global materials purge.
            for kind in ('meshes', 'curves', 'cameras', 'lights', 'materials', 'actions'):
                for block in imported.get(kind, ()):
                    if block.users == 0:
                        getattr(bpy.data, kind).remove(block)
            bpy.context.view_layer.update()

    def branch(source, name):
        matches = [obj for obj in source.objects if canonical(obj.name) == name]
        assert len(matches) == 1, 'Expected one source root: ' + name
        return [obj for obj in matches[0].children_recursive if obj.type == 'MESH']

    def module_consumer(source, world, source_file):
        for suffix, kind, expected_count in (
                ('Frame_Root', 'Frame', 20), ('Keyboard_Root', 'Equipment', 111),
                ('Mouse_Root', 'Equipment', 7), ('Tower_Root', 'Tower', 45)):
            meshes = branch(source, 'StudentV3_ComputerDesk_' + suffix)
            assert len(meshes) == expected_count, 'Module branch changed: ' + suffix
            for obj in sorted(meshes, key=lambda obj: obj.name):
                clone(obj, world, source_file, kind)

    def student_consumer(source, world, source_file):
        meshes = [obj for obj in branch(source, 'StudentV2_Gaming')
                  if canonical(obj.name).startswith(('StudentV2_Monitor_', 'StudentV2_Speaker_'))
                  or canonical(obj.name) == 'StudentV2_Gaming_DeskMat']
        assert len(meshes) == 10, 'Monitor/speakers/mat selection changed'
        for obj in sorted(meshes, key=lambda obj: obj.name):
            clone(obj, world, source_file, 'Equipment')
        meshes = branch(source, 'StudentV5_ComputerChair_Root')
        assert len(meshes) == 70, 'Chair branch changed'
        for obj in sorted(meshes, key=lambda obj: obj.name):
            clone(obj, world, source_file, 'Chair')

    with_library(MODULE, 'Student_ComputerCorner_20261022', module_consumer)
    with_library(STUDENT, 'MOL_StudentBedroom', student_consumer)
    bpy.context.view_layer.update()
    assert set(elder.objects) == original_scene_objects | set(made)
    assert set(bpy.data.objects) == original_objects | set(made)
    assert all(max(abs(obj.matrix_world[r][c] - matrix[r][c])
                   for r in range(4) for c in range(4)) < 1e-6
               for obj, matrix in original_world.items()), 'Existing Elder transform changed'
    assert len(records) == 263 and len(made) == 268
    bounds = {}
    for key, group_obj in groups.items():
        lo, hi = C.world_bounds(group_obj.children_recursive)
        bounds[key] = {'min': lo, 'max': hi}
    return {'root': total, 'roots': [total], 'groups': groups, 'objects': made,
            'objectCount': len(made), 'meshCount': len(records),
            'boundsBlender': bounds, 'sourceRefs': records,
            'sourceFiles': [str(MODULE), str(STUDENT)],
            'tableTopHeight': .78, 'tableSize': [2.25, .80],
            'newGameplay': False, 'sourceFilesWritten': False,
            'existingElderObjectsUnchanged': True}
