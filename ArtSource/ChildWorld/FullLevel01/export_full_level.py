"""Export full childhood artwork using the validated sample FBX convention."""
import bpy, json, hashlib
from pathlib import Path
from mathutils import Matrix

ROOT=Path(__file__).resolve().parent
SOURCE=ROOT/'MOL_Child_Courtyard_Full01.blend'
OUT=ROOT/'UnityExport';OUT.mkdir(exist_ok=True)
FBX=OUT/'MOL_Child_Courtyard_Full01.fbx'
assert Path(bpy.data.filepath).resolve()==SOURCE.resolve()
source_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
source_scene=bpy.data.scenes['MOL_Child_Courtyard_Full01']
sources=sorted((o for o in source_scene.objects if o.type=='MESH' and o.get('export_enabled',True)),key=lambda o:o.name)
props=bpy.ops.export_scene.fbx.get_rna_type().properties
for key,value in [('apply_scale_options','FBX_SCALE_UNITS'),('mesh_smooth_type','OFF'),('axis_forward','-Z'),('axis_up','Y'),('path_mode','AUTO')]:assert value in {i.identifier for i in props[key].enum_items}
def xyz(v):return dict(zip(('x','y','z'),[float(x) for x in v]))
def unity_bounds(points):
    return {'min':xyz([min(p[i] for p in points) for i in (0,2,1)]),'max':xyz([max(p[i] for p in points) for i in (0,2,1)])}
def srgb(v):return 12.92*v if v<=.0031308 else 1.055*pow(v,1/2.4)-.055
palette=[]
used_materials={m for o in sources for m in o.data.materials if m}
for mat in sorted(used_materials,key=lambda x:x.name):
    col=list(mat.diffuse_color)
    palette.append({'name':mat.name,'colorSrgb':dict(zip(('r','g','b','a'),[srgb(max(0.,v)) for v in col[:3]]+[col[3]])),
                    'colorLinear':dict(zip(('r','g','b','a'),col))})
scratch=bpy.data.scenes.new('__Full01_FBX_Export');scratch.unit_settings.system=source_scene.unit_settings.system;scratch.unit_settings.scale_length=1.0
bpy.context.window.scene=scratch
records=[]
for src in sources:
    name='UX_'+src.name;assert bpy.data.objects.get(name) is None
    mesh=src.data.copy();mesh.name=name+'_Mesh';mesh.transform(src.matrix_world);mesh.update()
    clone=bpy.data.objects.new(name,mesh);scratch.collection.objects.link(clone);clone.matrix_world=Matrix.Identity(4)
    clone.hide_render=False;clone.hide_viewport=False;clone.hide_set(False);clone.select_set(True)
    points=[src.matrix_world@v.co for v in src.data.vertices]
    record={'sourceName':src.name,'exportName':name,'collection':src.users_collection[0].name if src.users_collection else '',
            'collections':[c.name for c in src.users_collection],
            'defaultVisible':not src.hide_render and not any(c.hide_render for c in src.users_collection),
            'sourceUnityBounds':unity_bounds(points),'materials':[m.name if m else '' for m in src.data.materials],
            'vertices':len(mesh.vertices),'polygons':len(mesh.polygons),'role':str(src.get('role','visual_only_no_collision'))}
    for key in ('targetPath','attachmentPath','doorGroup','switchMark','checkpointGroup'):
        record[key]=str(src.get(key,''));clone[key]=record[key]
    clone['sourceName']=src.name;clone['role']=record['role'];records.append(record)
bpy.context.view_layer.objects.active=scratch.objects[0];bpy.context.view_layer.update()
result=bpy.ops.export_scene.fbx(filepath=str(FBX),check_existing=False,use_selection=True,global_scale=1.0,
    apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_space_transform=True,bake_space_transform=False,
    object_types={'MESH'},use_mesh_modifiers=True,mesh_smooth_type='OFF',use_triangles=True,use_custom_props=True,
    add_leaf_bones=False,bake_anim=False,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,
    path_mode='AUTO',embed_textures=False,axis_forward='-Z',axis_up='Y')
assert 'FINISHED' in result and FBX.exists()
target_records=[r for r in records if r['targetPath']]
assert len(target_records)==43,len(target_records)
assert len({r['targetPath'] for r in target_records})==43
manifest={'schemaVersion':1,'sourceBlend':str(SOURCE).replace('\\','/'),'sourceSha256':source_hash,'fbxFile':FBX.name,
          'unityPlacement':{'x':199.,'y':0.,'z':40.},'unityRootRotationEuler':{'x':0.,'y':180.,'z':0.},
          'coordinateMapping':'Unity local (x,y,z) = Blender (x,z,y); apply validated Unity FBX root Y180 correction.',
          'pathBase':'_MirrorWorld/Level01_Child','meshCount':len(records),'targetCount':43,'objects':records,'materialPalette':palette,
          'notes':['All targetPath/attachmentPath/doorGroup/checkpointGroup values are relative to Level01_Child.',
                   '42 exact targets plus one goal_visual constrained inside the original SchoolNPC bounds.',
                   'Switch mark off/on nodes follow LevelSwitch.IsOn. The core changes color via existing _BaseColor.',
                   'Only checkpoint lamp centres have checkpointGroup; do not tint the surrounding rim.',
                   'Do not create colliders from decorative meshes or change original transforms.',
                   'Source sample and current visible Blender/Unity were untouched.']}
(OUT/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
for ob in list(scratch.objects):bpy.data.objects.remove(ob,do_unlink=True)
bpy.ops.import_scene.fbx(filepath=str(FBX),use_anim=False)
checks=[]
for record in records:
    ob=bpy.data.objects.get(record['exportName']);assert ob is not None and ob.type=='MESH',record['exportName']
    b=unity_bounds([ob.matrix_world@v.co for v in ob.data.vertices]);e=record['sourceUnityBounds']
    error=max(abs(b[k][axis]-e[k][axis]) for k in ('min','max') for axis in ('x','y','z'))
    assert error<.00015,(record['exportName'],error)
    checks.append({'exportName':record['exportName'],'boundsErrorMetres':error})
assert source_hash==hashlib.sha256(SOURCE.read_bytes()).hexdigest()
validation={'passed':True,'meshCount':len(records),'targetCount':43,'materialCount':len(palette),
            'maxBoundsErrorMetres':max(c['boundsErrorMetres'] for c in checks),'sourceUnchanged':True,
            'fbxBytes':FBX.stat().st_size,'fbxSha256':hashlib.sha256(FBX.read_bytes()).hexdigest(),'checks':checks}
(OUT/'Export_Validation.json').write_text(json.dumps(validation,indent=2),encoding='utf-8')
print(json.dumps({k:v for k,v in validation.items() if k!='checks'}),flush=True)
print('FULL_EXPORT_COMPLETE '+str(FBX),flush=True)
