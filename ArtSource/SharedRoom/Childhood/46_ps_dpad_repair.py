"""Repair the erroneously charcoal left D-pad shell face, preserving controls."""
import bpy
import json

REPORT = 'MOL_PSRepair46_Report'


def run():
    body = bpy.data.objects['Child_PS_ControllerBody']
    assert body.type == 'MESH' and len(body.data.vertices) == 121
    assert body.data.materials[0].name == 'CHILD_GameConsole_LightGrey'
    assert body.data.materials[1].name == 'CHILD_GameConsole_Charcoal'
    face = body.data.polygons[16]
    assert set(face.vertices) == {14, 23, 15}
    assert face.normal.z > .99 and face.center.x < -.06
    old = face.material_index
    face.material_index = 0
    body.data.update()
    dpad = [bpy.data.objects[n] for n in ('Child_PS_DPad_V', 'Child_PS_DPad_H')]
    assert all(obj.parent.name == 'Child_PS_Controller' for obj in dpad)
    assert all(obj.data.materials[0].name == 'CHILD_GameConsole_Charcoal' for obj in dpad)
    report = {'success': True, 'object': body.name, 'correctedFace': 16,
              'cause': 'A top shell triangle beside the D-pad was assigned charcoal instead of light grey.',
              'materialBefore': old, 'materialAfter': face.material_index,
              'retainedDpadParts': [o.name for o in dpad],
              'geometryAndControlsUnchanged': True,
              'remainingCharcoalFaceIndices': [p.index for p in body.data.polygons if p.material_index == 1]}
    text = bpy.data.texts.get(REPORT)
    if text:
        return json.loads(text.as_string())
    text = bpy.data.texts.new(REPORT)
    text.write(json.dumps(report, ensure_ascii=False, indent=2))
    return report
