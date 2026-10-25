"""Enlarge the existing suitcase and distinguish the computer chair upholstery."""
import bpy
from mathutils import Matrix

def bounds(objects):
    points = [obj.matrix_world @ v.co for obj in objects if obj.type == 'MESH' for v in obj.data.vertices]
    return {'min': [min(p[i] for p in points) for i in range(3)],
            'max': [max(p[i] for p in points) for i in range(3)]}

def run():
    scene = bpy.context.scene
    scene.frame_set(1)
    bpy.context.view_layer.update()
    suitcase = scene.objects['Visual_suitcase']
    assert not suitcase.get('student_enlarged_20261023')
    old_matrix = suitcase.matrix_world.copy()
    before = bounds(suitcase.children_recursive)
    # Keep the unique pickup root at its existing bottom-centre placement and scale 1.
    # Scale its direct visual children, so future standalone FBX imports include the size.
    scaling = Matrix.Diagonal((1.2, 1.2, 1.2, 1.0))
    for child in suitcase.children:
        child.matrix_basis = scaling @ child.matrix_basis
    suitcase['student_enlarged_20261023'] = 1.2
    suitcase['body_wheels_carry_handle_height_m'] = float(suitcase['body_wheels_carry_handle_height_m']) * 1.2
    suitcase['extended_handle_height_m'] = 1.38
    mapping = {
        'StudentV2_SeatTeal': 'STUDENT_Revision_RubberCharcoal',
        'StudentV2_SeatSeam': 'STUDENT_Revision_RubberEdge',
        'StudentV2_MeshDark': 'STUDENT_Revision_RubberCharcoal',
    }
    chair = scene.objects['StudentV5_ComputerChair_Root']
    changed = []
    for obj in chair.children_recursive:
        if obj.type != 'MESH' or not any(m and m.name in mapping for m in obj.data.materials):
            continue
        # The two chairs originally shared meshes. Isolate only the changed computer parts.
        obj.data = obj.data.copy()
        swaps = []
        for index, mat in enumerate(obj.data.materials):
            if mat and mat.name in mapping:
                target = mapping[mat.name]
                swaps.append({'slot': index, 'old': mat.name, 'new': target})
                obj.data.materials[index] = bpy.data.materials[target]
        changed.append({'sourceName': obj.name, 'materialSlots': swaps})
    assert len(changed) == 24
    bpy.context.view_layer.update()
    assert max(abs(suitcase.matrix_world[r][c] - old_matrix[r][c]) for r in range(4) for c in range(4)) < 1e-7
    after = bounds(suitcase.children_recursive)
    return {'suitcaseRoot': suitcase.name, 'rootTransformUnchanged': True,
            'visualScaleFactor': 1.2, 'beforeBoundsBlender': before,
            'afterBoundsBlender': after, 'pickupId': 'suitcase',
            'pickupModel': 'Models/Pickup_suitcase.fbx',
            'unityRootScaleMustRemainOne': True, 'chairChangedMeshes': changed,
            'materialsEdited': False, 'studyChairPreserved': True}

if __name__ == '__main__':
    print(run())
