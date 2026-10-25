"""Export the sample in a separate background Blender process; never save its source."""
import bpy
import hashlib
import json
from pathlib import Path
from mathutils import Matrix, Vector

OUT = Path(__file__).resolve().parent
SOURCE = OUT.parent / 'MOL_Child_Courtyard_Sample01.blend'
FBX = OUT / 'MOL_Child_Courtyard_Sample01.fbx'
OUT.mkdir(parents=True, exist_ok=True)
assert Path(bpy.data.filepath).resolve() == SOURCE.resolve(), 'Load the sample source before exporting.'
source_hash = hashlib.sha256(SOURCE.read_bytes()).hexdigest()
source_scene = bpy.data.scenes['MOL_Child_Courtyard_Sample01']
sources = sorted((o for o in source_scene.objects if o.type == 'MESH'), key=lambda o:o.name)
assert len(sources) == 88, 'Unexpected sample mesh count: '+str(len(sources))

props = bpy.ops.export_scene.fbx.get_rna_type().properties
for prop, value in [('apply_scale_options','FBX_SCALE_UNITS'),('mesh_smooth_type','OFF'),
                    ('axis_forward','-Z'),('axis_up','Y'),('path_mode','AUTO')]:
    assert value in {i.identifier for i in props[prop].enum_items}, (prop,value)

def xyz(values):
    return dict(zip(('x','y','z'),[float(v) for v in values]))

def unity_bounds(points):
    return {'min':xyz([min(p[i] for p in points) for i in (0,2,1)]),
            'max':xyz([max(p[i] for p in points) for i in (0,2,1)])}

def srgb(v):
    return 12.92*v if v <= .0031308 else 1.055*pow(v,1/2.4)-.055

palette=[]
for mat in sorted((m for m in bpy.data.materials if m.name.startswith('CH01_')),key=lambda m:m.name):
    color=list(mat.diffuse_color)
    palette.append({'name':mat.name,
                    'colorSrgb':dict(zip(('r','g','b','a'),[srgb(max(0.,v)) for v in color[:3]]+[color[3]])),
                    'colorLinear':dict(zip(('r','g','b','a'),color))})

scratch=bpy.data.scenes.new('__ChildSample_FBX_Export')
scratch.unit_settings.system=source_scene.unit_settings.system
scratch.unit_settings.scale_length=1.0
bpy.context.window.scene=scratch
records=[]
for src in sources:
    name='UX_'+src.name
    assert bpy.data.objects.get(name) is None, 'Export name already used: '+name
    mesh=src.data.copy()
    mesh.name=name+'_Mesh'
    mesh.transform(src.matrix_world)
    mesh.update()
    clone=bpy.data.objects.new(name,mesh)
    scratch.collection.objects.link(clone)
    clone.matrix_world=Matrix.Identity(4)
    clone['sourceName']=src.name
    clone['sourceCollection']='|'.join(c.name for c in src.users_collection)
    clone['role']=str(src.get('role','visual_only_no_collision'))
    clone.hide_render=False
    clone.hide_viewport=False
    clone.hide_set(False)
    clone.select_set(True)
    points=[src.matrix_world@v.co for v in src.data.vertices]
    records.append({'sourceName':src.name,'exportName':name,
                    'collection':src.users_collection[0].name if src.users_collection else '',
                    'collections':[c.name for c in src.users_collection],
                    'defaultVisible':not src.hide_render and not any(c.hide_render for c in src.users_collection),
                    'sourceUnityBounds':unity_bounds(points),
                    'materials':[m.name if m else '' for m in src.data.materials],
                    'vertices':len(mesh.vertices),'polygons':len(mesh.polygons),
                    'role':clone['role']})
bpy.context.view_layer.objects.active=scratch.objects[0]
bpy.context.view_layer.update()
result=bpy.ops.export_scene.fbx(
    filepath=str(FBX),check_existing=False,use_selection=True,
    global_scale=1.0,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
    use_space_transform=True,bake_space_transform=False,
    object_types={'MESH'},use_mesh_modifiers=True,mesh_smooth_type='OFF',
    use_triangles=True,use_custom_props=True,add_leaf_bones=False,
    bake_anim=False,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,
    path_mode='AUTO',embed_textures=False,axis_forward='-Z',axis_up='Y')
assert 'FINISHED' in result and FBX.exists()

manifest={'schemaVersion':1,'sourceBlend':str(SOURCE).replace('\\','/'),
          'sourceSha256':source_hash,'fbxFile':FBX.name,
          'unityPlacement':{'x':199.0,'y':0.0,'z':40.0},
          'coordinateMapping':'Unity local (x,y,z) = Blender (x,z,y); retain FBX axis conversion root.',
          'meshCount':len(records),'objects':records,'materialPalette':palette,
          'notes':['All mesh transforms baked into mesh vertices in export copies.',
                   'Both closed and activated alternatives exported; defaultVisible records source state.',
                   'No cameras, lights, colliders or animation exported.',
                   'Material slots are listed in source order; remap imported slots by material name.',
                   'Source blend was not saved or overwritten.']}
(OUT/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')

# Read the produced FBX back into Blender to catch missing nodes or a scale change.
for obj in list(scratch.objects):
    bpy.data.objects.remove(obj,do_unlink=True)
bpy.ops.import_scene.fbx(filepath=str(FBX),use_anim=False)
roundtrip=[]
for record in records:
    obj=bpy.data.objects.get(record['exportName'])
    assert obj is not None and obj.type=='MESH', 'Missing FBX node '+record['exportName']
    points=[obj.matrix_world@v.co for v in obj.data.vertices]
    bounds=unity_bounds(points)
    expected=record['sourceUnityBounds']
    error=max(abs(bounds[k][a]-expected[k][a]) for k in ('min','max') for a in ('x','y','z'))
    assert error<.0001, 'FBX round-trip bounds changed: '+record['exportName']+' '+str(error)
    roundtrip.append({'exportName':record['exportName'],'boundsErrorMetres':error})
assert hashlib.sha256(SOURCE.read_bytes()).hexdigest()==source_hash, 'Source blend changed.'
validation={'passed':True,'roundTripMeshes':len(roundtrip),
            'maxBoundsErrorMetres':max(x['boundsErrorMetres'] for x in roundtrip),
            'sourceUnchanged':True,'fbxBytes':FBX.stat().st_size,
            'fbxSha256':hashlib.sha256(FBX.read_bytes()).hexdigest(),'checks':roundtrip}
(OUT/'Export_Validation.json').write_text(json.dumps(validation,indent=2),encoding='utf-8')
print(json.dumps({k:v for k,v in validation.items() if k!='checks'}),flush=True)
print('EXPORT_COMPLETE '+str(FBX),flush=True)
