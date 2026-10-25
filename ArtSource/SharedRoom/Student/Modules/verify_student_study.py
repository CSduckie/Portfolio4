"""Reopen module verification and temporary previews; never saves the blend."""
import bpy, json, hashlib
from pathlib import Path
from mathutils import Vector, Matrix

BASE = Path('E:/Portfolio4')
MODULE = BASE/'ArtSource/SharedRoom/Student/Modules/StudentStudy.blend'
OUT = BASE/'Documentation/Verification/ChildToStudent_20261022/StudentStudy'
assert Path(bpy.data.filepath).resolve() == MODULE.resolve()
module_hash = hashlib.sha256(MODULE.read_bytes()).hexdigest()
scene = bpy.context.scene
root = scene.objects['Student_Study_Root']
report = json.loads(bpy.data.texts['STUDENT_Study_Module_Manifest'].as_string())
bpy.context.view_layer.update()
assert len(scene.objects) == report['objectCount']
assert list(root.matrix_world) == list(Matrix.Identity(4))
assert len(root.children_recursive) == len(scene.objects)-1
assert all(o.type in ('MESH','EMPTY') and o.name.startswith('Student_Study_') for o in scene.objects)
assert all(not o.animation_data for o in scene.objects)
assert all(m and m.name.startswith('STUDENT_Study_') for o in scene.objects if o.type=='MESH' for m in o.data.materials)
assert hashlib.sha256(Path(report['sourceFile']).read_bytes()).hexdigest() == report['sourceSHA256']
assert hashlib.sha256((BASE/'ArtSource/SharedRoom/Templates/MirrorOfLife_RoomTemplate.blend').read_bytes()).hexdigest() == report['templateSHA256']
assert len(bpy.data.actions) == 0
assert len(bpy.data.images) == 0
assert not report['supportErrors']
for rec in report['supportChecks']:
    obj=scene.objects[rec['moduleName']]
    pts=[obj.matrix_world@v.co for v in obj.data.vertices]
    assert abs(min(p.z for p in pts)-rec['supportZ']) < .00001

camera_data=bpy.data.cameras.new('StudentStudy_PreviewCamera')
camera=bpy.data.objects.new('StudentStudy_PreviewCamera',camera_data)
scene.collection.objects.link(camera)
scene.camera=camera
camera.data.type='ORTHO'
camera.location=(.5,1.3,3.5)
camera.rotation_euler=(Vector((3.12,4.85,1.26))-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.ortho_scale=4.95
scene.render.engine='BLENDER_WORKBENCH'
scene.display.shading.light='STUDIO'
scene.display.shading.color_type='MATERIAL'
scene.display.shading.background_type='WORLD'
scene.display.shading.show_shadows=True
scene.display.shading.show_cavity=True
scene.display.shading.cavity_type='BOTH'
scene.world.color=(.62,.65,.64)
scene.render.resolution_x=1500
scene.render.resolution_y=1200
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.render.filepath=str(OUT/'StudentStudy_Overview.png')
bpy.ops.render.render(write_still=True)
previews=[scene.render.filepath]
camera.location=(3.15,4.75,8)
camera.rotation_euler=(0,0,0)
camera.data.ortho_scale=3.75
scene.render.filepath=str(OUT/'StudentStudy_Top.png')
bpy.ops.render.render(write_still=True)
previews.append(scene.render.filepath)
assert hashlib.sha256(MODULE.read_bytes()).hexdigest()==module_hash
result={'success':True,'objectCount':report['objectCount'],'moduleSHA256':module_hash,
        'sourceAndTemplateUnchanged':True,'moduleFileUnchangedDuringPreview':True,
        'onlyOneRoot':True,'onlyMeshAndEmptyObjects':True,'noActionsOrImages':True,
        'allMaterialsAssigned':True,'allWorkbookSupportChecksPassed':True,'previews':previews}
(OUT/'StudentStudy_Reopen.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print('STUDENT_STUDY_VERIFIED '+json.dumps(result))
