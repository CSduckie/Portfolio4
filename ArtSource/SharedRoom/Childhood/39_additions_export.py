"""Export childhood additions without rebuilding any existing furniture assets.

Run in Blender after scripts 36/37/38. run(study_report=None) exports four FBXs
and a material/placement manifest, then copies those files into ChildhoodAdditions.
Source meshes/actions/names are untouched; only unity_additive_export tags are set.
The independent additions are excluded by exporter 34 on later whole-room exports.
"""
import bpy
import json
import math
import shutil
from pathlib import Path
from mathutils import Matrix

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
OUT = BASE / 'UnityAdditions'
UNITY = Path('E:/Portfolio4/Assets/_MirrorOfLife/Art/ChildhoodAdditions')
H = {'__name__': 'additions_export_helpers'}
exec(compile((BASE/'34_export_full_room_unity.py').read_text(encoding='utf-8'),
             'additions_export_helpers', 'exec'), H)
Scratch = H['Scratch']


def trees(roots):
    return {o for r in roots for o in (r, *r.children_recursive)}


def depth(o):
    d = 0
    while o.parent is not None:
        d += 1
        o = o.parent
    return d


def vector_dict(v):
    return dict(zip('xyz', (float(v[i]) for i in range(3))))


def local_bounds(objects, inverse):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    points = []
    for o in objects:
        if o.type != 'MESH':
            continue
        evaluated = o.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        points.extend(inverse @ evaluated.matrix_world @ v.co for v in mesh.vertices)
        evaluated.to_mesh_clear()
    lo = [min(p[i] for p in points) for i in range(3)]
    hi = [max(p[i] for p in points) for i in range(3)]
    return {'minimumUnity': vector_dict([lo[i] for i in (0,2,1)]),
            'maximumUnity': vector_dict([hi[i] for i in (0,2,1)]),
            'centerUnity': vector_dict([(lo[i]+hi[i])/2 for i in (0,2,1)]),
            'sizeUnity': vector_dict([hi[i]-lo[i] for i in (0,2,1)])}


def material_record(m):
    r = H['material_record'](m)
    p = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m.node_tree else None
    emission = p.inputs.get('Emission Color') if p else None
    if emission is None and p:
        emission = p.inputs.get('Emission')
    strength = p.inputs.get('Emission Strength') if p else None
    r['emissionColorLinear'] = list(emission.default_value) if emission else [0,0,0,1]
    r['emissionStrength'] = float(strength.default_value) if strength else 0.0
    # The daylight pass tunes this fixture in Unity; retain that authored emission on reimport.
    if m.name == 'CHADD_TubeDiffuser':
        r['preserveUnityEmission'] = True
    return r


def collider_names(model_id, objects, roots):
    if model_id == 'ViolinCase':
        exact = {'Child_ViolinCase_BaseFloor','Child_ViolinCase_BaseShell',
                 'Child_ViolinCase_LidShell','Child_ViolinCase_LidRoof'}
        return sorted(o.name for o in objects if o.name in exact)
    if model_id == 'Decorations':
        return []
    if model_id == 'StudyDesk':
        desk = next(r for r in roots if r.name == 'Desk_Main')
        picked = {o.name for o in trees([desk]) if o.type == 'MESH'}
        # Extension naming is deliberately tolerant; books, papers and lettering are decoration.
        for o in objects:
            n = o.name.lower()
            if o.type == 'MESH' and (o.name.startswith('Child_LDesk_') or any(t in n for t in ('return_top','return_leg','extensiontop','extensionleg','returnpanel','desktop','deskleg','desk_return','deskextension'))):
                picked.add(o.name)
        backpack = next((r for r in roots if r.name == 'Child_SchoolBackpack_Root'), None)
        if backpack:
            picked.update(o.name for o in trees([backpack]) if o.type == 'MESH')
        return sorted(picked)
    return sorted(o.name for o in objects if o.type == 'MESH'
                  and not any(k in o.name.lower() for k in ('trophy','certificate','paperandprint','awardtext','medal','plaqueprint')))


def animate_lid(scratch, motion):
    assert max(abs(v) for v in motion.rotation_euler) < 1e-5, motion.name
    motion.rotation_mode = 'XYZ'
    anim = motion.animation_data_create()
    for kind in ('Open','Close'):
        anim.action = None
        motion.rotation_euler = (0,0,0)
        for frame in range(1,26):
            t = (frame-1)/24
            smooth = t*t*(3-2*t)
            motion.rotation_euler.x = math.radians(100)*(smooth if kind == 'Open' else 1-smooth)
            motion.keyframe_insert(data_path='rotation_euler', index=0, frame=frame)
        action = anim.action
        scratch.actions.append(action)
        action.name = '__Export_ViolinCase_' + kind
        for curve in H['HELPERS']['action_curves'](action):
            for key in curve.keyframe_points:
                key.interpolation = 'LINEAR'
        slot = anim.action_slot
        anim.action = None
        track = anim.nla_tracks.new()
        track.name = 'ViolinCase_' + kind
        strip = track.strips.new(track.name, 1 if kind == 'Open' else 49, action)
        strip.action_slot = slot
        strip.name = track.name
        strip.blend_type = 'REPLACE'
        strip.extrapolation = 'NOTHING'
    scratch.scene.frame_end = 73


def run(study_report=None):
    source = bpy.context.scene
    assert source.name == 'MOL_ChildhoodBedroom'
    H['HELPERS']['enum_check']()
    old_frame, old_subframe = source.frame_current, source.frame_subframe
    window = bpy.context.window
    old_layer = window.view_layer
    source_names = set(o.name for o in source.objects)
    source_actions = set(a.name for a in bpy.data.actions)
    source_meshes = set(m.name for m in bpy.data.meshes)
    if study_report is None:
        if (BASE/'LDesk_Study_Report.json').exists():
            study_report = json.loads((BASE/'LDesk_Study_Report.json').read_text(encoding='utf-8-sig'))
        else:
            study_report = {'oldRootsToReplaceInUnity':json.loads(source.objects['Child_StudyExpansion_Root']['replacement_source_roots'])}
    old_roots = study_report['oldRootsToReplaceInUnity']
    assert old_roots and len(set(old_roots)) == len(old_roots)
    group_specs = [
        ('AwardsDisplay',['Child_AwardsDisplay_Root'],False),
        ('ViolinCase',['Child_ViolinCase_Root'],False),
        ('StudyDesk',old_roots+['Child_StudyExpansion_Root'],True),
        ('Decorations',['Child_RoomDecor_Root'],False),
    ]
    for _, names, _ in group_specs:
        assert all(n in source.objects for n in names), names
    (OUT/'Models').mkdir(parents=True,exist_ok=True)
    (UNITY/'Models').mkdir(parents=True,exist_ok=True)
    models = []
    used_materials = set()
    scratch = None
    try:
        if 'Complete_Room' in source.view_layers:
            window.view_layer = source.view_layers['Complete_Room']
        source.frame_set(1)
        bpy.context.view_layer.update()
        replaced = list(old_roots)
        for model_id, root_names, world_space in group_specs:
            roots = [source.objects[n] for n in root_names]
            for root in roots:
                root['unity_additive_export'] = True
            objects = trees(roots)
            unsupported = [o.name+':'+o.type for o in objects if o.type not in {'MESH','EMPTY'}]
            assert not unsupported, unsupported
            group_world = Matrix.Identity(4) if world_space else roots[0].matrix_world.copy()
            inverse = group_world.inverted()
            placement = H['unity_transform'](group_world)
            expected = local_bounds(objects,inverse)
            colliders = collider_names(model_id,objects,roots)
            used_materials.update(m for o in objects if o.type == 'MESH' for m in o.data.materials if m)
            scratch = Scratch(source)
            asset_root = scratch.empty('AssetRoot')
            copies = {}
            for o in sorted(objects,key=lambda o:(depth(o),o.name)):
                parent = copies.get(o.parent,asset_root)
                local = o.matrix_local.copy() if o.parent in copies else inverse @ o.matrix_world
                clone = scratch.clone(o,parent,local)
                clone['source_object_name'] = o.name
                copies[o] = clone
            animated = model_id == 'ViolinCase'
            if animated:
                animate_lid(scratch,copies[source.objects['Child_ViolinCase_Lid']])
            file = OUT/'Models'/(model_id+'.fbx')
            scratch.export(file,animated)
            rec = {'id':model_id,'model':'Models/'+file.name,
                   'sourceRoot':root_names[0] if len(root_names)==1 else 'MOL_SharedRoom_Root',
                   'sourceRoots':root_names,'animated':animated,
                   'positionUnity':placement['positionUnity'],'rotationUnity':placement['rotationUnity'],
                   'scaleUnity':placement['scaleUnity'],
                   'sourceExportMappings':{o.name:c.name for o,c in copies.items()},
                   'sourceExportPaths':{o.name:H['relative_path'](c,asset_root) for o,c in copies.items()},
                   'colliderSourceNames':colliders,'expectedBounds':expected,
                   'meshCount':sum(o.type=='MESH' for o in objects),
                   'objectCount':len(objects),'exportedObjectCount':len(scratch.objects)}
            if animated:
                rec.update(openTake='ViolinCase_Open',closeTake='ViolinCase_Close',
                           lidSourceName='Child_ViolinCase_Lid',durationSeconds=1.0,fps=24,
                           openTakeFrames=[1,25],closeTakeFrames=[49,73],
                           lidClosedLocalPositionBlender=list(source.objects['Child_ViolinCase_Lid'].location),
                           lidOpenDegrees=100.0,lidRotationAxisBlender='X')
            models.append(rec)
            scratch.close()
            scratch = None
            shutil.copy2(file,UNITY/'Models'/file.name)
        manifest = {'schemaVersion':1,'sourceBlend':bpy.data.filepath,'sourceScene':source.name,
                    'unit':'meter','coordinateNote':'Unity=(Blender x,z,y). Preserve imported AssetRoot correction; apply placement to outer wrapper.',
                    'materials':[material_record(m) for m in sorted(used_materials,key=lambda m:m.name)],
                    'models':models,'replacedSourceNames':replaced,'replacedSourceRoots':old_roots,
                    'sceneRootName':'_ChildhoodAdditions',
                    'note':'Incremental additions only. Do not run legacy Prepare/Integration/Binder; original lighting/2D/animated furniture remain intact.'}
        text = json.dumps(manifest,ensure_ascii=False,indent=2)
        (OUT/'Additions_Manifest.json').write_text(text,encoding='utf-8')
        (UNITY/'Additions_Manifest.json').write_text(text,encoding='utf-8')
        assert set(o.name for o in source.objects)==source_names
        assert set(a.name for a in bpy.data.actions)==source_actions
        assert set(m.name for m in bpy.data.meshes)==source_meshes
        return {'manifest':str(UNITY/'Additions_Manifest.json'),
                'models':[{'id':m['id'],'objects':m['objectCount'],'meshes':m['meshCount'],'expectedBounds':m['expectedBounds']} for m in models],
                'materials':len(used_materials),'replacedObjects':len(replaced),
                'sourceGeometryUnchanged':True,'additiveTagsSet':True}
    finally:
        if scratch is not None:
            scratch.close()
        window.scene = source
        window.view_layer = old_layer
        source.frame_set(old_frame,subframe=old_subframe)
        bpy.context.view_layer.update()
