import bpy, json, hashlib, importlib.util, math
from pathlib import Path
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[1]
SOURCE=Path(bpy.data.filepath)
sha=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()
source_sha=sha(SOURCE)
scene=bpy.data.scenes['MOL_AdultOffice']
bpy.context.window.scene=scene
def fingerprint(o):
    d={'name':o.name,'parent':o.parent.name if o.parent else None,'matrix':[list(r) for r in o.matrix_world],
       'hideRender':o.hide_render,'hideViewport':o.hide_viewport,'custom':dict(o.items()),
       'animation':o.animation_data.action.name if o.animation_data and o.animation_data.action else None}
    if o.type=='MESH':
        d['mesh']=hashlib.sha256(str(([tuple(v.co) for v in o.data.vertices],
                    [(tuple(p.vertices),p.material_index) for p in o.data.polygons],
                    [m.name if m else None for m in o.data.materials])).encode()).hexdigest()
    return json.dumps(d,sort_keys=True,default=str)
before={o.name:fingerprint(o) for o in scene.objects}
spec=importlib.util.spec_from_file_location('racket',ROOT/'12_racket_bag.py')
mod=importlib.util.module_from_spec(spec);spec.loader.exec_module(mod)
result=mod.apply(scene)
changed=[name for name,data in before.items() if fingerprint(bpy.data.objects[name])!=data]
assert not changed, changed
assert sha(SOURCE)==source_sha
result.update(passed=True,source=str(SOURCE),sourceSHA256=source_sha,
              protectedOriginalObjects=len(before),changedOriginalObjects=changed,
              oldSourceUnchanged=True)
(ROOT/'QA/Racket_Bag_QA.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print(json.dumps(result))

# Independent working renders only; no source save or source lighting edits.
scene.render.engine='CYCLES'; scene.cycles.samples=24
scene.cycles.use_denoising=True
scene.render.resolution_x=1100; scene.render.resolution_y=1000
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.render.film_transparent=False
camera_data=bpy.data.cameras.new('Racket_QA_Camera')
camera=bpy.data.objects.new('Racket_QA_Camera',camera_data)
scene.collection.objects.link(camera);scene.camera=camera
camera_data.type='ORTHO'
def view(position,target,scale,path):
    camera.location=position;camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
    camera_data.ortho_scale=scale
    scene.render.filepath=str(ROOT/path)
    bpy.ops.render.render(write_still=True)
view((.10,3.60,1.10),(-.70,5.86,.43),1.23,'QA/Racket_Bag_Close.png')
view((1.0,1.0,2.55),(-2.25,4.55,.60),5.75,'QA/Racket_Bag_Context.png')
assert sha(SOURCE)==source_sha
