"""Add one decorative bedside phone. Parent owns live execution, saving and export.

Only StudentV9_Bedside_Phone is created. Existing objects, materials, actions,
scene properties, frame, camera and selection are left untouched.
"""
import bpy
import math
from pathlib import Path
from mathutils import Matrix

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
NAME = 'StudentV9_Bedside_Phone'
helpers = {'__name__': 'bedside_phone_mesh_helpers'}
exec(compile((BASE / '10_drawer_contents_monitor.py').read_text(encoding='utf-8'),
             'bedside_phone_mesh_helpers', 'exec'), helpers)
Builder = helpers['Builder']


def rounded_rect(width, length, radius, steps=4):
    """Counter-clockwise low-poly rounded rectangle in the phone's XY plane."""
    result = []
    for cx, cy, start in [
        (width / 2 - radius, length / 2 - radius, 0),
        (-width / 2 + radius, length / 2 - radius, math.pi / 2),
        (-width / 2 + radius, -length / 2 + radius, math.pi),
        (width / 2 - radius, -length / 2 + radius, 3 * math.pi / 2),
    ]:
        for step in range(steps + 1):
            angle = start + math.pi * .5 * step / steps
            result.append((cx + radius * math.cos(angle), cy + radius * math.sin(angle)))
    return result


def world_bounds(objects):
    points = [obj.matrix_world @ vertex.co for obj in objects if obj.type == 'MESH'
              for vertex in obj.data.vertices]
    assert points, 'No mesh vertices available for placement bounds.'
    return ([min(point[axis] for point in points) for axis in range(3)],
            [max(point[axis] for point in points) for axis in range(3)])


def run():
    scene = bpy.context.scene
    assert scene.name == 'MOL_StudentBedroom', 'Use the saved student source scene.'
    assert NAME not in bpy.data.objects, 'Phone already exists; do not create a duplicate.'
    table = scene.objects['Child_BedsideTable_Body']
    parent = scene.objects['Child_BedsideTable_Root']
    alarm = scene.objects['Child_BedsideAlarm_Root']
    material_names = ('StudentV2_Ink', 'StudentV2_Rubber', 'StudentV2_Screen', 'StudentV2_SteelHighlight')
    for name in material_names:
        assert name in bpy.data.materials, 'Missing existing material: ' + name

    bpy.context.view_layer.update()
    table_min, table_max = world_bounds([table])
    alarm_min, alarm_max = world_bounds(alarm.children_recursive)
    old_objects = set(bpy.data.objects)
    old_materials = set(bpy.data.materials)
    old_actions = set(bpy.data.actions)
    original_matrices = {obj: obj.matrix_world.copy() for obj in scene.objects}

    b = Builder()
    case, rubber, glass, metal = material_names
    # 78 x 158 mm rounded handset; a narrow metal seam separates case and glass bezel.
    b.prism(rounded_rect(.078, .158, .009), 0, .0086, case, .0012)
    b.prism(rounded_rect(.077, .157, .0085), .0065, .0081, metal, .0003)
    b.prism(rounded_rect(.075, .155, .008), .0080, .0091, rubber, .00025)
    # Dark glass with a restrained reflection: existing material, no extra light or texture.
    b.prism(rounded_rect(.065, .126, .005), .00910, .00970, glass, .0001)
    b.prism([(-.027, -.048), (-.0248, -.048), (.0255, .049), (.0233, .049)],
            .00976, .00990, metal)
    b.prism([(-.027, -.039), (-.0261, -.039), (.020, .050), (.0191, .050)],
            .00977, .00991, glass)
    # Earpiece and small front camera make the prop recognizable at close range.
    speaker = [(x, y + .069) for x, y in rounded_rect(.018, .0025, .0011, 3)]
    b.prism(speaker, .00916, .00966, case)
    b.disc((-.018, .069, .00955), .0028, .0008, metal, 12)
    b.disc((-.018, .069, .01000), .0019, .0003, glass, 12)
    b.disc((-.0186, .0695, .01020), .00055, .0002, metal, 8)
    # A subtle bottom gesture line; no logos or text requiring imported fonts.
    b.prism([(x, y - .069) for x, y in rounded_rect(.016, .0013, .00055, 3)],
            .00914, .00950, metal)
    # Side buttons and a charging-port recess are part of the same mesh.
    b.box((.0392, .022, .0048), (.0015, .021, .003), metal)
    for y in (.028, .007):
        b.box((-.0392, y, .0048), (.0015, .014, .003), metal)
    b.box((0, -.07915, .0043), (.009, .0008, .0026), rubber)

    obj = None
    try:
        obj = b.make(NAME, parent, (0, 0, 0))
        # Builder is shared with drawer accessories; this prop must remain static bedside decor.
        if 'student_drawer_content' in obj:
            del obj['student_drawer_content']
        obj['student_bedside_phone'] = True
        obj['unity_collider'] = 'none'
        obj['decorative_only'] = True
        obj['support_object'] = table.name
        obj['design_size_m'] = [.078, .158, .0103]
        obj['placement_note'] = 'Flat on bedside table front-right, clear of the existing alarm clock.'

        # Current world position is approximately Blender (-1.405, 5.255, .730060).
        # Derive placement from the actual table so its existing 1.232 parent scale is not duplicated.
        position = (table_max[0] - .13828, table_min[1] + .11815, table_max[2] + .0005)
        obj.matrix_world = Matrix.Translation(position) @ Matrix.Rotation(math.radians(-14), 4, 'Z')
        bpy.context.view_layer.update()
        phone_min, phone_max = world_bounds([obj])
        assert phone_min[0] > table_min[0] + .02 and phone_max[0] < table_max[0] - .02, (phone_min, phone_max)
        assert phone_min[1] > table_min[1] + .02 and phone_max[1] < table_max[1] - .02, (phone_min, phone_max)
        assert abs(phone_min[2] - table_max[2] - .0005) < .00001
        # Require a visible lateral gap, even though the low handset also sits below the clock body.
        alarm_gaps = [max(alarm_min[i] - phone_max[i], phone_min[i] - alarm_max[i]) for i in (0, 1)]
        assert max(alarm_gaps) >= .01, ('Phone too close to clock', alarm_gaps)
        assert set(bpy.data.objects) == old_objects | {obj}
        assert set(bpy.data.materials) == old_materials
        assert set(bpy.data.actions) == old_actions
        assert all(all(abs(obj_old.matrix_world[row][col] - before[row][col]) < 1e-9
                       for row in range(4) for col in range(4))
                   for obj_old, before in original_matrices.items())
        return {'success': True, 'newObject': NAME, 'parent': parent.name,
                'worldPositionBlender': list(obj.matrix_world.translation),
                'worldMinBlender': phone_min, 'worldMaxBlender': phone_max,
                'tableMinBlender': table_min, 'tableMaxBlender': table_max,
                'alarmMinBlender': alarm_min, 'alarmMaxBlender': alarm_max,
                'alarmHorizontalGaps': alarm_gaps, 'bottomGap': .0005,
                'materials': [material.name for material in obj.data.materials],
                'vertices': len(obj.data.vertices), 'polygons': len(obj.data.polygons),
                'collider': 'none', 'saved': False, 'exported': False,
                'existingObjectsAndMaterialsUnchanged': True}
    except Exception:
        # Roll back only this invocation's new data; never touch existing scene objects.
        if obj is not None:
            mesh = obj.data
            bpy.data.objects.remove(obj, do_unlink=True)
            if mesh.users == 0:
                bpy.data.meshes.remove(mesh)
        raise


if __name__ == '__main__':
    print(run())
