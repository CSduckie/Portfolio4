"""Inspect an existing Synty asset in a separate, disposable Blender process.

Run with --background --factory-startup --python this_file.py.
Writes only review JSON/PNG, never modifies Assets or the live Blender session.
"""
import bpy
import json
from pathlib import Path
from mathutils import Vector

PROJECT = Path('E:/Portfolio4')
SOURCE = PROJECT / 'Assets/Synty/PolygonTown/Models/Props/SM_Prop_Globe_01.fbx'
ATLAS = PROJECT / 'Assets/Synty/PolygonTown/Textures/Alts/PolygonTown_01_A.png'
OUTPUT = PROJECT / 'Documentation/Verification/ChildhoodRefinement_20261022'
OUTPUT.mkdir(parents=True, exist_ok=True)

bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=str(SOURCE))
meshes = [obj for obj in bpy.context.scene.objects if obj.type == 'MESH']
points = [obj.matrix_world @ vertex.co for obj in meshes for vertex in obj.data.vertices]
minimum = Vector(tuple(min(p[i] for p in points) for i in range(3)))
maximum = Vector(tuple(max(p[i] for p in points) for i in range(3)))
center = (minimum + maximum) / 2
size = maximum - minimum

report = {
    'source': str(SOURCE),
    'prefab': 'Assets/Synty/PolygonTown/Prefabs/Props/SM_Prop_Globe_01.prefab',
    'unityMaterial': 'Assets/Synty/PolygonTown/Materials/Alts/PolygonTown_01_A.mat',
    'atlas': str(ATLAS),
    'blenderVersion': bpy.app.version_string,
    'blenderAxes': 'X width, Y depth, Z up; meters after FBX import',
    'worldMinBlender': list(minimum),
    'worldMaxBlender': list(maximum),
    'worldSizeBlender': list(size),
    'uniformScaleForHeight0_7m': 0.7 / size.z,
    'meshObjects': [],
    'provenance': {
        'package': 'POLYGON - Town Pack - Art by Synty',
        'productId': 121115,
        'packageVersion': '1.9.2',
        'fbxMetaLicenseType': 'Store',
        'localProjectNote': 'ArtSource/SharedRoom/README.txt records use under the existing user Synty license; no standalone redistribution.',
        'verificationLimit': 'No purchase receipt or complete EULA was located. This report records local provenance only.'
    },
    'writes': ['review JSON', 'review PNG'],
    'assetsModified': False,
    'liveEditorUsed': False,
}
for obj in meshes:
    obj.data.calc_loop_triangles()
    report['meshObjects'].append({
        'name': obj.name,
        'vertices': len(obj.data.vertices),
        'polygons': len(obj.data.polygons),
        'triangles': len(obj.data.loop_triangles),
        'uvLayers': [layer.name for layer in obj.data.uv_layers],
        'importedMaterials': [m.name if m else None for m in obj.data.materials],
        'matrixWorld': [list(row) for row in obj.matrix_world],
    })
(OUTPUT / 'Globe_SourceReview.json').write_text(json.dumps(report, indent=2), encoding='utf-8')

# Only this disposable process receives a temporary review material.
material = bpy.data.materials.new('Review_ExistingPolygonTownAtlas')
material.use_nodes = True
principled = material.node_tree.nodes.get('Principled BSDF')
principled.inputs['Roughness'].default_value = 0.8
principled.inputs['Metallic'].default_value = 0.0
texture = material.node_tree.nodes.new('ShaderNodeTexImage')
texture.image = bpy.data.images.load(str(ATLAS))
texture.interpolation = 'Closest'
material.node_tree.links.new(texture.outputs['Color'], principled.inputs['Base Color'])
for obj in meshes:
    obj.data.materials.clear()
    obj.data.materials.append(material)
    for polygon in obj.data.polygons:
        polygon.material_index = 0

bpy.ops.mesh.primitive_plane_add(size=200, location=(center.x, center.y, minimum.z - 0.002))
floor = bpy.context.object
floor.name = 'ReviewFloor'
floor_mat = bpy.data.materials.new('Review_NeutralFloor')
floor_mat.diffuse_color = (0.25, 0.27, 0.29, 1.0)
floor.data.materials.append(floor_mat)

scene = bpy.context.scene
scene.world.color = (0.32, 0.32, 0.32)
bpy.ops.object.light_add(type='AREA', location=center + Vector((1.0, -1.5, 2.2)))
key = bpy.context.object
key.data.energy = 150
key.data.shape = 'DISK'
key.data.size = 2.0
key.rotation_euler = (center - key.location).to_track_quat('-Z', 'Y').to_euler()
bpy.ops.object.light_add(type='AREA', location=center + Vector((-1.0, 0.5, 1.0)))
fill = bpy.context.object
fill.data.energy = 70
fill.data.size = 1.5
fill.rotation_euler = (center - fill.location).to_track_quat('-Z', 'Y').to_euler()

bpy.ops.object.camera_add(location=center + Vector((1.2, -1.8, 0.9)))
camera = bpy.context.object
camera.rotation_euler = (center - camera.location).to_track_quat('-Z', 'Y').to_euler()
camera.data.type = 'ORTHO'
camera.data.ortho_scale = size.z * 1.35
scene.camera = camera
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 32
scene.cycles.use_denoising = True
scene.render.resolution_x = 900
scene.render.resolution_y = 900
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.render.filepath = str(OUTPUT / 'Globe_SourceReview.png')
scene.view_settings.view_transform = 'AgX'
bpy.ops.render.render(write_still=True)
print('Globe source review complete: ' + str(OUTPUT))
