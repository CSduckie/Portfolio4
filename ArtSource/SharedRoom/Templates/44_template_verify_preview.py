"""Reopen latest template validation and temporary previews; never saves the blend."""
import bpy
import json
import hashlib
from pathlib import Path
from mathutils import Vector

path = Path('E:/Portfolio4/ArtSource/SharedRoom/Templates/MirrorOfLife_RoomTemplate.blend')
assert Path(bpy.data.filepath).resolve() == path.resolve()
hash_before = hashlib.sha256(path.read_bytes()).hexdigest()
scene = bpy.context.scene
bpy.context.view_layer.update()
helpers = {'__name__': 'template_verify_helpers'}
source = path.parent/'49_template_phase2.py'
exec(compile(source.read_text(encoding='utf-8'), str(source), 'exec'), helpers)
bounds = helpers['bounds']
reopened = helpers['audit']()
phase2 = json.loads(bpy.data.texts['MOL_TemplatePhase2_49_Report'].as_string())
furniture56 = bpy.data.texts.get('MOL_TemplateFurniture56_Report')
bed58 = bpy.data.texts.get('MOL_TemplateBedLength58_Report')
bed59 = bpy.data.texts.get('MOL_TemplateBedLength59_Report')
furniture_after = None
bed_after = None
if bed59:
    newest = {'__name__': 'template_bed59_verify_helpers'}
    newest_source = path.parent/'59_template_bed_length.py'
    exec(compile(newest_source.read_text(encoding='utf-8'), str(newest_source), 'exec'), newest)
    bed_after = newest['verify'](json.loads(bed59.as_string()))
    helpers['verify'](reopened)
elif bed58:
    newest = {'__name__': 'template_bed58_verify_helpers'}
    newest_source = path.parent/'58_template_bed_length.py'
    exec(compile(newest_source.read_text(encoding='utf-8'), str(newest_source), 'exec'), newest)
    bed_after = newest['verify'](json.loads(bed58.as_string()))
    helpers['verify'](reopened)
elif furniture56:
    newer = {'__name__': 'template_furniture56_verify_helpers'}
    newer_source = path.parent/'56_template_furniture_sync.py'
    exec(compile(newer_source.read_text(encoding='utf-8'), str(newer_source), 'exec'), newer)
    furniture_after = newer['verify'](json.loads(furniture56.as_string()))
    helpers['verify'](reopened)
else:
    helpers['verify'](reopened, phase2['before'])
assert helpers['mesh_hash']() == phase2['meshMaterialUVSHA256']
mirror = bounds([scene.objects['Mirror_Surface']])
floor_top = bounds([scene.objects['Floor_OakPlanks']])['max'][2]
assert abs(mirror['size'][1]-6.72) < .00001
assert abs(mirror['size'][2]-3.70) < .00001
assert abs(floor_top-.015) < .00001
assert max(abs(mirror['center'][i]-[4.66325, -.45, floor_top+2.00][i]) for i in range(3)) < .00001
frame = bounds([scene.objects[n] for n in ['Mirror_Oak_Side', 'Mirror_Oak_Side.001', 'Mirror_Oak_Rail', 'Mirror_Oak_Rail.001']])
assert abs(frame['size'][1]-7.14) < .00001 and abs(frame['size'][2]-4.00) < .00001
assert abs(frame['min'][2]-floor_top) < .00001
assert abs(frame['max'][2]-(floor_top+4.00)) < .00001
assert abs(mirror['min'][2]-(floor_top+.15)) < .00001
assert abs(mirror['max'][2]-(floor_top+3.85)) < .00001
roof = scene.objects['Room_Roof_Optional']
assert roof.hide_get() and not roof.hide_render and roof['unity_default_visible']
assert abs(bounds([roof])['min'][2]-4.72425) < .00001
assert len(scene.objects) == 109
assert abs(bounds([scene.objects['Wall_East']])['min'][0]-4.90875) < .00001
assert abs(bounds([scene.objects['Wall_North']])['min'][1]-6.11625) < .00001

roof.hide_render = True
# Temporary south-wall cutaway exposes the entire new mirror and simple base furniture.
for obj in scene.objects:
    if obj.name.startswith(('Wall_South', 'Dado_South', 'Dado_Cap_South', 'Skirting_South',
                            'Cornice_South', 'Door_')):
        obj.hide_render = True
camera = scene.objects['Camera_Overview']
camera.location = (-10.29, -14.7, 11.97)
camera.rotation_euler = (Vector((.2, .25, 1.4))-camera.location).to_track_quat('-Z', 'Y').to_euler()
camera.data.type = 'ORTHO'
camera.data.ortho_scale = 18.375
scene.camera = camera
try:
    scene.render.engine = 'BLENDER_WORKBENCH'
except TypeError as exc:
    raise RuntimeError('Workbench unavailable: '+str(exc))
shade = scene.display.shading
for prop, value in [('light', 'STUDIO'), ('color_type', 'MATERIAL'), ('background_type', 'WORLD')]:
    assert value in {item.identifier for item in shade.bl_rna.properties[prop].enum_items}
    setattr(shade, prop, value)
shade.show_shadows = True
shade.show_cavity = True
scene.world.color = (.82, .85, .87)
scene.render.resolution_x = 1200
scene.render.resolution_y = 900
scene.render.resolution_percentage = 100
assert 'PNG' in {item.identifier for item in scene.render.image_settings.bl_rna.properties['file_format'].enum_items}
scene.render.image_settings.file_format = 'PNG'
output = Path('E:/Portfolio4/Documentation/Verification/'+
              ('ChildhoodBedLength370_20261021' if bed59 else
               'ChildhoodBedLength_20261021' if bed58 else
               'ChildhoodFurnitureGlobe_20261021' if furniture56 else 'ChildhoodPhase2_20261021'))
prefix = 'Template_BedLength' if bed59 or bed58 else 'Template_Furniture' if furniture56 else 'Template_Phase2'
output.mkdir(parents=True, exist_ok=True)
scene.render.filepath = str(output/(prefix+'_Cutaway.png'))
bpy.ops.render.render(write_still=True)
cutaway = scene.render.filepath
camera.location = (0, 0, 20)
camera.rotation_euler = (0, 0, 0)
camera.data.ortho_scale = 18.375
scene.render.filepath = str(output/(prefix+'_Top.png'))
bpy.ops.render.render(write_still=True)
assert hashlib.sha256(path.read_bytes()).hexdigest() == hash_before
result = {'success': True, 'reopened': reopened, 'meshMaterialUVUnchanged': True,
          'bedLengthAfterReopen': bed_after,
          'furniture56AfterReopen': furniture_after,
          'savedSHA256Unchanged': hash_before, 'previews': [cutaway, scene.render.filepath]}
(output/(prefix+'_Reopen.json')).write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
print('TEMPLATE_REOPEN_VERIFIED '+json.dumps(result))
