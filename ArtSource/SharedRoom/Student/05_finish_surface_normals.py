"""Repair single-sided Unity surface defects found in the final render review.
No positions, bounds, materials or gameplay objects are changed.
"""
import bpy,bmesh,json
from pathlib import Path
def run():
    scene=bpy.context.scene
    assert scene.name=='MOL_StudentBedroom' and scene.get('student_revision_20261022')
    fixed=[]
    # The screen is an open, front-facing graphic: orient only its two triangles.
    obj=scene.objects['StudentV2_Screen_MountainBack']
    bm=bmesh.new();bm.from_mesh(obj.data)
    for face in bm.faces:
        if (obj.matrix_world.to_3x3().inverted().transposed()@face.normal).y>0:
            face.normal_flip()
    bm.to_mesh(obj.data);bm.free();obj.data.update();fixed.append(obj.name)
    # Earlier archive cabinet boxes were closed meshes with inward faces. Blender's
    # two-sided viewport masked the defect; Unity correctly culled their front faces.
    for obj in scene.objects:
        if obj.type!='MESH' or not obj.name.startswith(('Student_Archive_','Student_File')):continue
        bm=bmesh.new();bm.from_mesh(obj.data)
        if all(e.is_manifold for e in bm.edges):
            bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));fixed.append(obj.name)
        bm.to_mesh(obj.data);bm.free();obj.data.update()
    bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
    report={'surfaceNormalRepairOnly':True,'objects':fixed}
    Path('E:/Portfolio4/Documentation/Verification/StudentRoomRevision_20261022/SurfaceNormals_Repair.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(json.dumps(report))
if __name__=='__main__':run()
