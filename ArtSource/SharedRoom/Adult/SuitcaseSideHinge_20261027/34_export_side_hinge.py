"""Export only the independent side-hinged suitcase pickup and its lid takes.

Run by the Blender owner after Rig_Config.json and the source rig are complete.
No scene-wide export, Unity access, old-package replacement or root recentering.
"""
import bpy
import hashlib
import json
import math
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
ROOT=BASE/'SuitcaseSideHinge_20261027'
OUT=ROOT/'UnityExport'
SOURCE=ROOT/'MirrorOfLife_Adult_SideHinge.blend'
REFERENCE=BASE/'ViewfinderStyle_20261027/UnityExport'
ROOT_NAME='Adult_Pickup_suitcase'
PACKING_NAME='Suitcase_PackingPose'
VISUAL_NAME='AdultReuse_Visual_suitcase'
ASSEMBLY_NAME='Suitcase_Assembly'
LID_NAME='Suitcase_LidPivot'
TARGET_NAME='ContentsTarget'
TAKES={'Open':'Adult_Suitcase_Open','Close':'Adult_Suitcase_Close'}
FPS=24
ACTION_FIRST=1
ACTION_LAST=19
CLOSE_STRIP_START=33


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def matrix_rows(matrix):
    return [[float(v) for v in row] for row in matrix]


def matrix_error(a,b):
    return max(abs(a[i][j]-b[i][j]) for i in range(4) for j in range(4))


def finite_matrix(rows,name):
    assert len(rows)==4 and all(len(row)==4 for row in rows),name
    assert all(math.isfinite(float(v)) for row in rows for v in row),name
    matrix=Matrix(rows)
    assert max(abs(matrix[3][i]-(1 if i==3 else 0)) for i in range(4))<1e-6,name
    assert abs(matrix.determinant())>1e-9,name
    return matrix


def descendants(root):
    return [root,*root.children_recursive]


def local_pose_record(matrix,transform):
    # Retains scale; never silently removes the inherited suitcase scale.
    return transform(matrix)


def animation_identity(obj):
    a=obj.animation_data
    if a is None:return None
    return {'action':a.action.name if a.action else None,
        'tracks':[(t.name,t.mute,[(s.name,s.action.name if s.action else None,
            float(s.frame_start),float(s.frame_end),s.blend_type,s.extrapolation)
            for s in t.strips]) for t in a.nla_tracks]}


def hinge_contract(config):
    """Use final source configuration, never infer a Unity axis from Blender."""
    axis=str(config['hingeAxisRaw']).upper()
    assert axis in {'X','Y','Z'},'hingeAxisRaw must name one Blender local axis'
    pivot=config['hingeRaw']
    assert len(pivot)==3 and all(math.isfinite(float(v)) for v in pivot),'Invalid hingeRaw'
    radians_value=config.get('openRadians')
    degrees_value=config.get('openDegreesBlender',config.get('openDegrees'))
    assert radians_value is not None or degrees_value is not None,'Final opening angle is required'
    angle=float(radians_value) if radians_value is not None else math.radians(float(degrees_value))
    assert math.isfinite(angle) and 0<abs(angle)<2*math.pi,'Invalid opening angle'
    if degrees_value is not None:
        assert abs(angle-math.radians(float(degrees_value)))<1e-7,'Conflicting opening angle units'
    assert abs(float(config.get('closedRadians',0)))<1e-7,'Closed local hinge rotation must remain zero'
    assert abs(float(config.get('documentWorldScale',.70))-.70)<1e-7,'Document world scale contract changed'
    if 'sourceBlend' in config:
        assert Path(config['sourceBlend']).resolve()==SOURCE.resolve(),'Rig_Config points at another source'
    return axis,'XYZ'.index(axis),angle,tuple(float(v) for v in pivot)


def owned_action_name(name):
    for take in TAKES.values():
        for candidate in (take,'__Source_'+take,'__Export_'+take):
            if name==candidate or (name.startswith(candidate+'.') and name[len(candidate)+1:].isdigit()):
                return True
    return False


def clear_copied_lid_animation(obj,action_curves):
    """Detach only this independent source lid's known old suitcase takes."""
    anim=obj.animation_data
    if anim is None:return []
    assert not anim.drivers,'Never discard lid drivers during action replacement'
    actions={anim.action} if anim.action else set()
    for track in anim.nla_tracks:
        assert owned_action_name(track.name),'Unrecognized lid NLA track; do not remove it'
        for strip in track.strips:
            assert strip.type=='CLIP' and owned_action_name(strip.name),'Unrecognized lid strip'
            if strip.action:actions.add(strip.action)
    for action in actions:
        assert owned_action_name(action.name),'Unrecognized lid action; do not remove it'
        curves=list(action_curves(action))
        assert curves and all(c.data_path=='rotation_euler' and c.array_index in range(3) for c in curves), \
            'Known lid actions must contain rotation curves only'
    removed=[a.name for a in sorted(actions,key=lambda a:a.name)]
    obj.animation_data_clear()
    # Shared actions are deliberately retained; no other animation owner is edited.
    for action in actions:
        if action.users==0:bpy.data.actions.remove(action)
    return removed


def add_lid_takes(obj,action_curves,created_actions,axis_index,open_angle,source=False):
    """Animate the configured local axis only; wrapper/assembly/target are fixed."""
    existing=obj.animation_data
    assert existing is None or (existing.action is None and not existing.nla_tracks and not existing.drivers), \
        'LidPivot already has animation; preserve it and resolve ownership before export.'
    assert not obj.constraints,'LidPivot constraints would change the hinge contract'
    assert max(abs(v) for v in obj.rotation_euler)<1e-6,'Closed lid must have local rotation zero'
    assert max(abs(v-1) for v in obj.scale)<1e-6,'Hinge local scale must be one'
    obj.rotation_mode='XYZ'
    anim=obj.animation_data_create()
    for kind in ['Open','Close']:
        anim.action=None
        obj.rotation_euler=(0,0,0)
        for frame in range(ACTION_FIRST,ACTION_LAST+1):
            t=(frame-ACTION_FIRST)/(ACTION_LAST-ACTION_FIRST)
            eased=t*t*(3-2*t)
            obj.rotation_euler[axis_index]=open_angle*(eased if kind=='Open' else 1-eased)
            obj.keyframe_insert(data_path='rotation_euler',index=axis_index,frame=frame)
        action=anim.action
        assert action is not None
        action.name=('__Source_' if source else '__Export_')+TAKES[kind]
        created_actions.append(action)
        for curve in action_curves(action):
            assert curve.data_path=='rotation_euler' and curve.array_index==axis_index
            for key in curve.keyframe_points:key.interpolation='LINEAR'
        slot=anim.action_slot
        anim.action=None
        track=anim.nla_tracks.new();track.name=TAKES[kind]
        strip=track.strips.new(TAKES[kind],1 if kind=='Open' else CLOSE_STRIP_START,action)
        strip.action_slot=slot;strip.name=TAKES[kind]
        strip.blend_type='REPLACE';strip.extrapolation='NOTHING'
        strip.action_frame_start=ACTION_FIRST;strip.action_frame_end=ACTION_LAST
        strip.frame_start=1 if kind=='Open' else CLOSE_STRIP_START
        strip.frame_end=strip.frame_start+(ACTION_LAST-ACTION_FIRST)
    obj.rotation_euler=(0,0,0)
    return [a.name for a in created_actions]


def run(install_source_animation=True,save_source=True,replace_copied_lid_animation=True):
    s=bpy.context.scene
    assert not bpy.app.is_job_running('RENDER'),'Wait for current render to finish'
    assert Path(bpy.data.filepath).resolve()==SOURCE.resolve(),'Open the independent side-hinge source first'
    assert s.name=='MOL_AdultOffice'
    assert s.frame_current==1,'Source must be standing and closed at frame 1 before export'
    assert abs(s.render.fps/s.render.fps_base-FPS)<1e-6,'Source must already use 24 fps; do not retime unrelated animation'
    config_path=ROOT/'Rig_Config.json'
    config=read(config_path)
    hinge_axis,hinge_index,open_angle,expected_hinge=hinge_contract(config)
    assert 'flatPoseMatrixBlender' in config,'Rig_Config requires packing-pose matrix relative to pickup root'
    flat_pose=finite_matrix(config['flatPoseMatrixBlender'],'flatPoseMatrixBlender')
    assert max(abs(v-1) for v in flat_pose.to_scale())<1e-5,'PackingPose must rotate/translate without scaling'
    for filename in ['Models/Pickup_suitcase.fbx','Suitcase_Packing.json','Materials.json']:
        assert not (OUT/filename).exists(),'Independent output already exists: '+filename

    source=s.objects[ROOT_NAME]
    packing=s.objects[PACKING_NAME]
    visual=s.objects[VISUAL_NAME]
    assembly=s.objects[ASSEMBLY_NAME]
    lid=s.objects[LID_NAME]
    target=s.objects[TARGET_NAME]
    group=descendants(source)
    assert packing.parent==source and visual.parent==packing and assembly.parent==visual
    assert lid.parent==assembly and target.parent==assembly
    assert matrix_error(packing.matrix_local,Matrix.Identity(4))<1e-6,'Standing PackingPose must be identity'
    assert all(o.type in {'MESH','EMPTY'} for o in group),'Only mesh/empty nodes belong to pickup export'
    assert len(group)==12 and sum(o.type=='MESH' for o in group)==6,'Side-hinge package must retain 12 nodes and 6 meshes'
    assert len([o for o in s.objects if o.get('adult_pickup')=='suitcase'])==1
    assert not any(o.type=='MESH' and o.name.startswith('AdultReuse_Student_InternationalLuggage_CompleteMesh') for o in group),'Old merged mesh would duplicate new assembly'
    assert max(abs(lid.location[i]-v) for i,v in enumerate(expected_hinge))<2e-5,'Lid pivot differs from final Rig_Config hingeRaw'
    assert max(abs(target.location[i]-v) for i,v in enumerate((-.01707317,.092,.48736427)))<2e-5,'Unexpected raw contents center'
    assert max(abs(v) for v in lid.rotation_euler)<1e-6

    h={'__name__':'suitcase_export_helpers'}
    exec(compile((BASE/'06_export_room.py').read_text(encoding='utf-8'),'adult_export_helpers','exec'),h)
    H=h['H'];Scratch=h['Scratch'];transform=H['unity_transform'];bounds=h['bounds']
    action_curves=H['HELPERS']['action_curves']
    H['HELPERS']['enum_check']()
    reference=read(REFERENCE/'Room_Layout.json')
    original=next(r for r in reference['pickups'] if r['itemId']=='suitcase')
    documents=next(r for r in reference['pickups'] if r['itemId']=='work_documents')
    material_reference={r['name']:r for r in read(REFERENCE/'Materials.json')['materials']}
    frozen={p:sha(p) for p in REFERENCE.rglob('*') if p.is_file()}
    for frozen_root in [BASE/'MouseButtons_20261027/UnityExport',BASE/'MouseReference_20261027/UnityExport',BASE/'SuitcasePacking_20261027']:
        frozen.update({p:sha(p) for p in frozen_root.rglob('*') if p.is_file()})
    other_animations={o.name:animation_identity(o) for o in s.objects if o!=lid}
    original_world={o.name:o.matrix_world.copy() for o in s.objects}
    original_parent={o.name:o.parent.name if o.parent else None for o in s.objects}
    hidden={o.name:(o.hide_get(),o.hide_viewport) for o in group}
    s.frame_set(1)
    for o in group:o.hide_viewport=False;o.hide_set(False)
    bpy.context.view_layer.update()
    root_inverse=source.matrix_world.inverted()
    closed_source_bounds=bounds(group,root_inverse)
    for k in ['minimumUnity','maximumUnity']:
        assert max(abs(closed_source_bounds[k][a]-original['localBoundsUnity'][k][a]) for a in 'xyz')<2e-5,'Standing closed outer bounds changed'
    source_interface=transform(source.matrix_world)
    assert max(abs(source_interface['positionUnity'][a]-original['positionUnity'][a]) for a in 'xyz')<2e-5
    assert max(abs(source_interface['scaleUnity'][a]-original['scaleUnity'][a]) for a in 'xyz')<1e-6
    assert matrix_error(source.matrix_world,Matrix(original['worldMatrixBlender']))<2e-5,'Original pickup root rotation/pose changed'
    target_root_matrix=root_inverse@target.matrix_world
    assert max(abs(v-1) for v in target_root_matrix.to_scale())<1e-5, \
        'ContentsTarget must compensate inherited assembly scale: unit total scale relative to pickup root'
    # Validate the requested target axes in raw assembly space, independent of scale.
    expected_axes=(Vector((0,0,1)),Vector((-1,0,0)),Vector((0,-1,0)))
    for i,expected in enumerate(expected_axes):
        actual=target.matrix_local.to_3x3().col[i].normalized()
        assert (actual-expected).length<2e-5,'ContentsTarget raw local orientation mismatch'
    closed_lid_local=lid.matrix_local.copy()
    opened_lid_local=closed_lid_local@Matrix.Rotation(open_angle,4,hinge_axis)
    material_set={m for o in group if o.type=='MESH' for m in o.data.materials if m}
    assert all(m.name in material_reference for m in material_set),'New material outside existing rev8 palette'
    materials=[h['material_record'](m) for m in sorted(material_set,key=lambda m:m.name)]
    assert all(r==material_reference[r['name']] for r in materials),'Suitcase patch must retain rev8 material values'
    source_records={o.name:{'parent':o.parent.name if o.parent else None,
        'localTransformUnity':transform(o.matrix_local),
        'rootLocalTransformUnity':transform(root_inverse@o.matrix_world)} for o in group}

    OUT.mkdir(parents=True,exist_ok=True);(OUT/'Models').mkdir(exist_ok=True)
    (ROOT/'QA').mkdir(exist_ok=True)
    scratch=None
    source_actions=[]
    removed_source_actions=[]
    try:
        # Only the hinge receives source animation; all other source actions stay intact.
        if install_source_animation:
            if replace_copied_lid_animation:
                removed_source_actions=clear_copied_lid_animation(lid,action_curves)
            add_lid_takes(lid,action_curves,source_actions,hinge_index,open_angle,source=True)
            s.frame_set(1);bpy.context.view_layer.update()
        scratch=Scratch(s)
        asset=scratch.empty('AssetRoot')
        copies={source:asset};records=[]
        def copy_branch(src,parent):
            c=scratch.clone(src,parent,src.matrix_local.copy())
            copies[src]=c
            c['source_object_name']=src.name
            record={'sourceName':src.name,'exportPath':H['relative_path'](c,asset),
                'parentSourceName':src.parent.name if src.parent else None,
                'type':src.type,'collider':'none',**source_records[src.name]}
            if c.type=='MESH':
                record['materialSlots']=[m.name if m else None for m in c.data.materials]
                record['usedSlotIndices']=sorted(set(p.material_index for p in c.data.polygons))
            records.append(record)
            for child in sorted(src.children,key=lambda o:o.name):copy_branch(child,c)
            return c
        for child in sorted(source.children,key=lambda o:o.name):copy_branch(child,asset)
        cloned_packing=copies[packing];cloned_lid=copies[lid];cloned_target=copies[target]
        export_paths={o.name:H['relative_path'](c,asset) for o,c in copies.items()}
        add_lid_takes(cloned_lid,action_curves,scratch.actions,hinge_index,open_angle,source=False)
        scratch.scene.frame_end=CLOSE_STRIP_START+ACTION_LAST-ACTION_FIRST
        scratch.scene.render.fps=FPS
        scratch.scene.frame_set(1);bpy.context.view_layer.update()
        clone_group=descendants(asset)
        standing_closed=bounds(clone_group,asset.matrix_world.inverted())
        # Evaluate packing/open shapes only on scratch copies; source stays standing closed.
        cloned_packing.matrix_basis=flat_pose
        scratch.scene.frame_set(1);bpy.context.view_layer.update()
        flat_closed=bounds(clone_group,asset.matrix_world.inverted())
        flat_target=asset.matrix_world.inverted()@cloned_target.matrix_world
        scratch.scene.frame_set(ACTION_LAST);bpy.context.view_layer.update()
        assert matrix_error(cloned_lid.matrix_local,opened_lid_local)<2e-5,'Evaluated open take differs from configured hinge axis/angle'
        flat_open=bounds(clone_group,asset.matrix_world.inverted())
        expected_support=float(config.get('flatSupportRootLocalBlenderZ',config.get('supportPlaneRootLocalBlenderZ',-.45)))
        assert abs(flat_closed['minimumUnity']['y']-expected_support)<2e-5,'Flat pose does not retain root-local support plane'
        assert abs(flat_open['minimumUnity']['y']-expected_support)<2e-5,'Opening lid crosses below the support plane'
        assert max(abs(v-1) for v in flat_target.to_scale())<1e-5
        cloned_packing.matrix_basis=Matrix.Identity(4)
        scratch.scene.frame_set(1);bpy.context.view_layer.update()
        assert matrix_error(cloned_lid.matrix_local,closed_lid_local)<1e-6
        scratch.export(OUT/'Models/Pickup_suitcase.fbx',True)
    finally:
        if scratch is not None:scratch.close()
        s.frame_set(1)
        for name,(hide,hide_viewport) in hidden.items():
            s.objects[name].hide_viewport=hide_viewport;s.objects[name].hide_set(hide)
        bpy.context.view_layer.update()

    assert all(animation_identity(s.objects[name])==signature for name,signature in other_animations.items()),'Unrelated source animation changed'
    assert set(original_world)=={o.name for o in s.objects},'Scratch nodes leaked into source'
    assert all(matrix_error(s.objects[name].matrix_world,m)<2e-5 for name,m in original_world.items()),'Source world pose changed'
    assert all((s.objects[name].parent.name if s.objects[name].parent else None)==parent for name,parent in original_parent.items()),'Source hierarchy changed'
    assert all(sha(p)==digest for p,digest in frozen.items()),'Frozen package modified'
    assert matrix_error(packing.matrix_local,Matrix.Identity(4))<1e-6
    assert matrix_error(lid.matrix_local,closed_lid_local)<1e-6

    # Target X points along raw case +Z (long axis). Documents' original long axis is Unity X.
    assert documents['localBoundsUnity']['sizeUnity']['x']>documents['localBoundsUnity']['sizeUnity']['z']
    target_closed=transform(target_root_matrix)
    target_flat=transform(flat_target)
    flat_record=transform(flat_pose)
    manifest={
        'schemaVersion':1,'patch':'suitcase-side-hinge-20261027','variant':'SideHinge','baseRoomRevision':8,
        'replacesPatch':'suitcase-packing-20261027',
        'sourceBlend':str(SOURCE),'sourceScene':s.name,'model':'Models/Pickup_suitcase.fbx',
        'sourceRoot':'AssetRoot','materialsManifest':'Materials.json','unit':'meter',
        'coordinateConvention':'Unity=(Blender x,z,y). Retain FBX AssetRoot axis conversion and all original nested wrapper/assembly transforms. Manifest motion values are local to their explicitly named parent. Do not recenter, remove wrapper rotation/scale, or repeat historical canonical migration.',
        'pickupInterface':original,'unchangedFunctionalRoot':True,
        'defaultState':'standing_closed','defaultFrame':1,
        'standingClosedBoundsPickupLocalUnity':standing_closed,
        'sourceStandingClosedBoundsPickupLocalUnity':closed_source_bounds,
        'objects':records,'sourceNameToExportPath':export_paths,
        'packingPose':{'sourceName':PACKING_NAME,'exportPath':export_paths[PACKING_NAME],
            'parentPath':'AssetRoot','standingLocalTransformUnity':transform(Matrix.Identity(4)),
            'flatLocalTransformUnity':flat_record,'flatPoseMatrixBlender':matrix_rows(flat_pose),
            'sourceConfig':str(config_path),'motionIsSeparateFromLidAnimation':True,
            'supportPlanePickupLocalUnityY':expected_support,
            'rootGroundOffsetMetres':-expected_support,
            'rootGroundPlacementRule':'Visual-only reference: root worldY=floorY+.45 and apply full flat transform to PackingPose. Actual coordinator runtime instead applies equivalent flat rotation to the whole pickup root and recomputes grounding from Bounds; in that strategy keep PackingPose identity and do not also apply this child transform.',
            'flatClosedBoundsPickupLocalUnity':flat_closed,'flatOpenBoundsPickupLocalUnity':flat_open},
        'lidAnimation':{'sourceName':LID_NAME,'exportPath':export_paths[LID_NAME],
            'parentPath':export_paths[ASSEMBLY_NAME],
            'openTake':TAKES['Open'],'closeTake':TAKES['Close'],'frameRate':FPS,
            'openFrames':[0,18],'closeFrames':[0,18],'durationSeconds':.75,
            'sourceNlaOpenFrames':[1,19],'sourceNlaCloseFrames':[33,51],
            'kind':'rotation','motionAxisBlender':hinge_axis,'motionAmountBlender':open_angle,
            'motionDegreesBlender':math.degrees(open_angle),
            'closedLocalTransformUnity':local_pose_record(closed_lid_local,transform),
            'openedLocalTransformUnity':local_pose_record(opened_lid_local,transform),
            'rawHingePositionBlender':[float(v) for v in closed_lid_local.translation],
            'policy':f'Only LidPivot local Blender {hinge_axis} rotates from 0 to {math.degrees(open_angle):.9g} degrees; body and PackingPose remain fixed during these clips. Assembly retains original scale and orientation.',
            'runtimeRotationPolicy':'Read closedLocalTransformUnity and openedLocalTransformUnity local quaternion fields or play the new FBX takes. Blender raw axis is descriptive only: do not convert it to an assumed Unity Euler axis, reuse the old Unity +X110 motion, or apply any whole-case rotation to simulate the hinge.',
            'sourceActionsInstalled':bool(install_source_animation),
            'sourceActionNames':[a.name for a in source_actions],
            'removedCopiedSourceActionNames':removed_source_actions},
        'contentsTarget':{'sourceName':TARGET_NAME,'exportPath':export_paths[TARGET_NAME],
            'parentPath':export_paths[ASSEMBLY_NAME],
            'localTransformUnity':transform(target.matrix_local),
            'standingPickupLocalTransformUnity':target_closed,
            'flatPickupLocalTransformUnity':target_flat,
            'unitScaleRelativeToPickupRoot':True,'inheritanceCompensationIsAuthored':True,
            'rawAssemblyLocalCenterBlender':[float(v) for v in target.location],
            'rawAssemblyAxisDirectionsBlender':{'localX':[0,0,1],'localY':[-1,0,0],'localZ':[0,-1,0]},
            'documentAlignment':{'documentOriginalLongAxisUnity':'X','targetLongAxisUnity':'X',
                'recommendedDocumentWorldScale':.70,
                'recommendedDocumentWorldScaleVector':{'x':.70,'y':.70,'z':.70},
                'targetWorldRotationPolicy':'Use ContentsTarget world rotation for document visual: its local X aligns the existing document long edge to the cavity long direction.',
                'parentingPolicy':'Animate visual only toward ContentsTarget. Preserve gameplay root/Collider/homePosition. Target already compensates suitcase inherited scale; do not multiply the document by Assembly scale. Keep flying-document final world scale at .70.'}},
        'materialsPolicy':'Reference existing rev8 Adult-scoped materials by exact name and per-renderer ordered slots. Do not overwrite shared materials in other levels.',
        'integrationPolicy':'Replace only independent suitcase visual and use its internal PackingPose, LidPivot and ContentsTarget. Refresh both lid endpoint local quaternions from this SideHinge manifest or use its new FBX takes; old hardcoded Unity +X110 opening is obsolete. Keep functional root identity, scripts, Collider and Rigidbody; preserve initial standing root TRS. Runtime may rotate/move the whole root for flat placement with Bounds grounding, while PackingPose stays identity. Do not combine root and child flat rotations. Two lid clips are independent of whole-case packing pose. Do not reimport the static room.',
        'twoDimensionalReuse':{'closedAppearanceAvailable':True,'defaultState':'standing_closed',
            'sizeAndLogicOwner':'Unity coordinator','policy':'Reuse closed mesh appearance with clips stopped at closed; 2D size, placement and behavior are deliberately unspecified here.'},
        'sha256':sha(OUT/'Models/Pickup_suitcase.fbx')}
    (OUT/'Suitcase_Packing.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    (OUT/'Materials.json').write_text(json.dumps({'referenceOnly':True,'scope':'Existing rev8 Adult-only palette','materials':materials},ensure_ascii=False,indent=2),encoding='utf-8')
    if save_source:bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
    report={'status':'PASS','scope':'Independent SideHinge suitcase pickup only','sourceObjectCount':len(s.objects),
        'exportNodeCountIncludingAssetRoot':len(records)+1,
        'exportMeshCount':sum(r['type']=='MESH' for r in records),'materialCount':len(materials),
        'sourceStandingClosed':True,'otherSourceAnimationsPreserved':True,
        'hingeAxisBlender':hinge_axis,'openDegreesBlender':math.degrees(open_angle),
        'hingeRawBlender':list(expected_hinge),'removedCopiedLidActions':removed_source_actions,
        'frozenFilesUnchanged':len(frozen),'rigConfigSHA256':sha(config_path),
        'allExportPaths':export_paths,'packageSHA256':{p.relative_to(OUT).as_posix():sha(p) for p in OUT.rglob('*') if p.is_file()}}
    (ROOT/'QA/Suitcase_Export_Source_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'status':'PASS','model':str(OUT/'Models/Pickup_suitcase.fbx'),
        'manifest':str(OUT/'Suitcase_Packing.json'),'nodes':len(records)+1,
        'openTake':TAKES['Open'],'closeTake':TAKES['Close'],'sha256':manifest['sha256']}))
    return manifest


if __name__=='__main__':run()

