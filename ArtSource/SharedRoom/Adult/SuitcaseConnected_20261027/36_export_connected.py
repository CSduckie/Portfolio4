"""Export the independent connected suitcase, lid and telescopic handle takes.

Run by the Blender owner after Rig_Config.json and the source rig are complete.
No scene-wide export, Unity access, old-package replacement or root recentering.
"""
import bpy
import hashlib
import json
import math
from pathlib import Path
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
ROOT=BASE/'SuitcaseConnected_20261027'
OUT=ROOT/'UnityExport'
REFERENCE=BASE/'ViewfinderStyle_20261027/UnityExport'
ROOT_NAME='Adult_Pickup_suitcase'
PACKING_NAME='Suitcase_PackingPose'
VISUAL_NAME='AdultReuse_Visual_suitcase'
ASSEMBLY_NAME='Suitcase_Assembly'
LID_NAME='Suitcase_LidPivot'
TARGET_NAME='ContentsTarget'
HANDLE_NAME='Suitcase_HandleSlide'
HANDLE_MESH='Suitcase_TelescopicHandle'
LID_HINGE='Suitcase_LidHinge'
TAKES={'Open':'Adult_Suitcase_Open','Close':'Adult_Suitcase_Close',
    'HandleRetract':'Adult_Suitcase_Handle_Retract','HandleExtend':'Adult_Suitcase_Handle_Extend'}
FPS=24
ACTION_FIRST=1
ACTION_LAST=19
CLOSE_STRIP_START=33
SCRATCH_HANDLE_STARTS={'HandleRetract':65,'HandleExtend':97}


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


def hinge_contract(config,source_path):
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
        assert Path(config['sourceBlend']).resolve()==source_path.resolve(),'Rig_Config points at another source'
    return axis,'XYZ'.index(axis),angle,tuple(float(v) for v in pivot)


def handle_contract(config):
    """Read current top-level rig fields; do not embed a discarded raw travel."""
    assert config['handleSlide']==HANDLE_NAME and config['handleMesh']==HANDLE_MESH
    assert config['lidHinge']==LID_HINGE
    axis=str(config['handleAxisRaw']).upper()
    assert axis in {'X','Y','Z'},'Invalid handleAxisRaw'
    index='XYZ'.index(axis)
    positions=[]
    for key in ['handleExtendedLocalRaw','handleRetractedLocalRaw']:
        values=config[key]
        assert len(values)==3 and all(math.isfinite(float(v)) for v in values),key
        positions.append(tuple(float(v) for v in values))
    extended,retracted=positions
    delta=tuple(retracted[i]-extended[i] for i in range(3))
    assert abs(delta[index])>1e-6 and all(abs(delta[i])<1e-7 for i in range(3) if i!=index),'Handle must translate on its configured axis only'
    assert max(abs(v) for v in extended)<1e-7,'Default HandleSlide must be identity'
    assert abs(float(config['handleRetractDistanceRaw'])-abs(delta[index]))<1e-7,'Handle distance disagrees with endpoints'
    seconds=float(config['handleDurationSeconds'])
    assert math.isfinite(seconds) and seconds>0
    frames=round(seconds*FPS)
    assert abs(seconds*FPS-frames)<1e-7 and config['handleFrames']==[0,frames]
    assert frames==6 and abs(seconds-.25)<1e-7,'This revision requires six intervals at 24 fps'
    return {'axis':axis,'index':index,'extended':extended,'retracted':retracted,
        'delta':delta,'frames':frames,'seconds':seconds}


def closed_geometry_preservation(scene,config):
    """Validate retained source vertices against frozen FBX points, without loading blends."""
    parser_path=Path('E:/Portfolio4/Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py')
    parser={'__name__':'connected_readonly_fbx','__file__':str(parser_path)}
    exec(compile(parser_path.read_text(encoding='utf-8'),str(parser_path),'exec'),parser)
    old_folder=BASE/'SuitcaseSideHinge_20261027'
    old_manifest=read(old_folder/'UnityExport/Suitcase_Packing.json')
    old_fbx=parser['Fbx'](old_folder/'UnityExport/Models/Pickup_suitcase.fbx')
    original_fbx=parser['Fbx'](REFERENCE/'Models/Pickup_suitcase.fbx')
    original_models=[mid for mid in original_fbx.models if original_fbx.geometry[mid]]
    assert len(original_models)==1
    original_points=original_fbx.model_points_unity(original_models[0])
    root_inverse=scene.objects[ROOT_NAME].matrix_world.inverted()
    def source_point(obj,index):
        point=root_inverse@obj.matrix_world@obj.data.vertices[index].co
        return Vector((point.x,point.z,point.y))
    retained_lid_errors={}
    for name in ['Suitcase_Lid','Suitcase_LidInterior']:
        points=old_fbx.model_points_unity(old_fbx.paths[old_manifest['sourceNameToExportPath'][name]])
        tree=KDTree(len(points))
        for index,point in enumerate(points):tree.insert(tuple(float(v) for v in point),index)
        tree.balance()
        obj=scene.objects[name]
        error=max((tree.find(source_point(obj,i))[2] for i in range(len(obj.data.vertices))),default=0.)
        assert error<2e-5,name+': compensated closed geometry moved away from its frozen world position'
        retained_lid_errors[name]={'remainingVertices':len(obj.data.vertices),'maximumWorldErrorMetres':float(error)}
    provenance=read(ROOT/'QA/Exterior_Provenance.json')
    old_provenance=read(old_folder/'QA/Exterior_Provenance.json')
    original_vertex_error=0.;mapped_count=0;retained_faces=[]
    for name,record in provenance.items():
        obj=scene.objects[name]
        for original_index,current_index in record.get('sourceVertexMap',{}).items():
            expected=Vector(tuple(float(v) for v in original_points[int(original_index)]))
            error=(source_point(obj,int(current_index))-expected).length
            original_vertex_error=max(original_vertex_error,error);mapped_count+=1
        retained_faces.extend(int(face) for face in record.get('sourceFacesRetained',[]) if face is not None)
    assert mapped_count and original_vertex_error<2e-5,'A retained original exterior vertex moved in the closed source'
    previous_faces={int(face) for record in old_provenance.values() for face in record.get('sourceFacesRetained',[]) if face is not None}
    authorized_removed=set()
    for field in ['removedOriginalHingeHardwareFaces','removedOriginalBuckleFaces','replacedOriginalZipperFaces']:
        authorized_removed.update(int(face) for face in config.get(field,[]))
    expected_faces=previous_faces-authorized_removed
    assert len(retained_faces)==len(set(retained_faces)) and set(retained_faces)==expected_faces, \
        'Retained original faces disagree with configuration/provenance removal records'
    return {'lidClosedWorldPreservation':retained_lid_errors,
        'mappedOriginalVertices':mapped_count,'originalClosedVertexMaximumWorldErrorMetres':float(original_vertex_error),
        'retainedOriginalFaceCount':len(retained_faces),'authorizedRemovedPreviouslyRetainedFaces':len(previous_faces & authorized_removed),
        'faceCountPolicy':'Derived from frozen previous provenance minus configured replaced/removed faces; no fixed triangle total.'}


def source_isolation(scene,config):
    """Check source changes against the owner's pre-build source snapshot."""
    before=read(ROOT/'QA/Source_Before.json')
    helpers={'__name__':'connected_snapshot_helpers'}
    path=BASE/'ViewfinderStyle_20261027/25_style_adult.py'
    exec(compile(path.read_text(encoding='utf-8'),str(path),'exec'),helpers)
    after=helpers['snapshot'](scene)
    added={HANDLE_NAME,HANDLE_MESH,LID_HINGE}
    assert set(after)-set(before)==added and not set(before)-set(after),'Unexpected source node addition/removal'
    mesh_whitelist={'Suitcase_Body','Suitcase_Hinge','Suitcase_Lid','Suitcase_LidInterior','Suitcase_ZipperRim'}
    matrix_whitelist={LID_NAME,'Suitcase_Lid','Suitcase_LidInterior'}
    old_pivot=Matrix(before[LID_NAME]['world']);new_pivot=Matrix(after[LID_NAME]['world'])
    pivot_delta=Matrix.Translation(new_pivot.translation-old_pivot.translation)
    assert matrix_error(new_pivot,pivot_delta@old_pivot)<2e-5,'LidPivot may only translate, not rotate or scale'
    changes=[];matrix_changes=[]
    for name,old in before.items():
        current=after[name]
        assert current['type']==old['type'] and current['parent']==old['parent'],name+': hierarchy/type changed'
        expected_world=pivot_delta@Matrix(old['world']) if name in matrix_whitelist else Matrix(old['world'])
        assert matrix_error(current['world'],expected_world)<2e-5,name+': default world pose changed beyond compensated pivot translation'
        if matrix_error(current['world'],old['world'])>=2e-5:matrix_changes.append(name)
        for key,value in old.items():
            if key=='world' or (key=='meshHash' and name in mesh_whitelist):continue
            if key=='slots' and name=='Suitcase_Hinge':
                assert current[key]==['ADULT_Reuse_STUDENT_Revision_WarmMetal.001',
                    'ADULT_Reuse_STUDENT_Revision_DarkSteel.001'],name+': unexpected fixed-hinge material order'
                continue
            assert current.get(key)==value,name+': protected '+key+' changed'
        if old.get('meshHash')!=current.get('meshHash'):changes.append(name)
    assert set(changes)<=mesh_whitelist and set(matrix_changes)<=matrix_whitelist
    geometry_preservation=closed_geometry_preservation(scene,config)
    return {'baselineSnapshot':str(ROOT/'QA/Source_Before.json'),'sourceObjects':len(after),
        'existingNodesChecked':len(before),'meshChanges':changes,'compensatedMatrixChanges':matrix_changes,'addedNodes':sorted(added),
        'closedGeometryPreservation':geometry_preservation,
        'authorizedHingeSlots':after['Suitcase_Hinge']['slots'],
        'protectedGeometryAndHierarchyPreserved':True,'worldMatrixToleranceMetres':2e-5}


def owned_action_name(name):
    for take in TAKES.values():
        for candidate in (take,'__Source_'+take,'__Export_'+take):
            if name==candidate or (name.startswith(candidate+'.') and name[len(candidate)+1:].isdigit()):
                return True
    return False


def clear_owned_motion_animation(obj,action_curves):
    """Detach only known takes on one of the two authorized motion nodes."""
    assert obj.name in {LID_NAME,HANDLE_NAME}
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
        allowed_path='rotation_euler' if obj.name==LID_NAME else 'location'
        assert curves and all(c.data_path==allowed_path and c.array_index in range(3) for c in curves), \
            'Motion actions contain an unexpected channel'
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
        start=(8 if kind=='Open' else 34) if source else (1 if kind=='Open' else CLOSE_STRIP_START)
        strip=track.strips.new(TAKES[kind],start,action)
        strip.action_slot=slot;strip.name=TAKES[kind]
        strip.blend_type='REPLACE';strip.extrapolation='HOLD_FORWARD' if source else 'NOTHING'
        strip.action_frame_start=ACTION_FIRST;strip.action_frame_end=ACTION_LAST
        strip.frame_start=start
        strip.frame_end=strip.frame_start+(ACTION_LAST-ACTION_FIRST)
    obj.rotation_euler=(0,0,0)
    return [a.name for a in created_actions]


def add_handle_takes(obj,action_curves,created_actions,contract,source=False):
    existing=obj.animation_data
    assert existing is None or (existing.action is None and not existing.nla_tracks and not existing.drivers)
    assert not obj.constraints and max(abs(v) for v in obj.rotation_euler)<1e-6
    assert max(abs(v-1) for v in obj.scale)<1e-6
    anim=obj.animation_data_create()
    extended=Vector(contract['extended']);retracted=Vector(contract['retracted'])
    for kind in ['HandleRetract','HandleExtend']:
        anim.action=None;obj.location=extended
        for frame in range(1,contract['frames']+2):
            t=(frame-1)/contract['frames'];eased=t*t*(3-2*t)
            obj.location=extended.lerp(retracted,eased if kind=='HandleRetract' else 1-eased)
            obj.keyframe_insert(data_path='location',index=contract['index'],frame=frame)
        action=anim.action
        assert action is not None
        action.name=('__Source_' if source else '__Export_')+TAKES[kind]
        created_actions.append(action)
        for curve in action_curves(action):
            assert curve.data_path=='location' and curve.array_index==contract['index']
            for key in curve.keyframe_points:key.interpolation='LINEAR'
        slot=anim.action_slot;anim.action=None
        start=(1 if kind=='HandleRetract' else 53) if source else SCRATCH_HANDLE_STARTS[kind]
        track=anim.nla_tracks.new();track.name=TAKES[kind]
        strip=track.strips.new(TAKES[kind],start,action)
        strip.action_slot=slot;strip.blend_type='REPLACE'
        strip.extrapolation='HOLD_FORWARD' if source else 'NOTHING'
        strip.action_frame_start=1;strip.action_frame_end=1+contract['frames']
        strip.frame_start=start;strip.frame_end=start+contract['frames']
    obj.location=extended


def combine_bounds(records):
    low={axis:min(row['minimumUnity'][axis] for row in records) for axis in 'xyz'}
    high={axis:max(row['maximumUnity'][axis] for row in records) for axis in 'xyz'}
    return {'minimumUnity':low,'maximumUnity':high,
        'centerUnity':{axis:(low[axis]+high[axis])/2 for axis in 'xyz'},
        'sizeUnity':{axis:high[axis]-low[axis] for axis in 'xyz'}}


def run(install_source_animation=True,save_source=True,replace_copied_lid_animation=True):
    s=bpy.context.scene
    assert not bpy.app.is_job_running('RENDER'),'Wait for current render to finish'
    config_path=ROOT/'Rig_Config.json'
    config=read(config_path)
    SOURCE=Path(config['sourceBlend']).resolve()
    assert SOURCE.parent==ROOT.resolve() and SOURCE.suffix.lower()=='.blend','Source must belong to the independent Connected directory'
    assert Path(bpy.data.filepath).resolve()==SOURCE,'Open the independent connected source first'
    assert s.name=='MOL_AdultOffice'
    assert s.frame_current==1,'Source must be standing and closed at frame 1 before export'
    assert abs(s.render.fps/s.render.fps_base-FPS)<1e-6,'Source must already use 24 fps; do not retime unrelated animation'
    hinge_axis,hinge_index,open_angle,expected_hinge=hinge_contract(config,SOURCE)
    handle_spec=handle_contract(config)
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
    handle=s.objects[HANDLE_NAME]
    handle_mesh=s.objects[HANDLE_MESH]
    lid_hinge=s.objects[LID_HINGE]
    group=descendants(source)
    assert packing.parent==source and visual.parent==packing and assembly.parent==visual
    assert lid.parent==assembly and target.parent==assembly
    assert handle.parent==assembly and handle_mesh.parent==handle and lid_hinge.parent==lid
    assert handle.type=='EMPTY' and handle_mesh.type==lid_hinge.type=='MESH'
    assert matrix_error(handle.matrix_local,Matrix.Identity(4))<1e-6,'Default extended HandleSlide must be identity'
    assert matrix_error(packing.matrix_local,Matrix.Identity(4))<1e-6,'Standing PackingPose must be identity'
    assert all(o.type in {'MESH','EMPTY'} for o in group),'Only mesh/empty nodes belong to pickup export'
    assert len(group)==15 and sum(o.type=='MESH' for o in group)==8,'Connected package requires 15 nodes and 8 meshes'
    assert len([o for o in s.objects if o.get('adult_pickup')=='suitcase'])==1
    assert not any(o.type=='MESH' and o.name.startswith('AdultReuse_Student_InternationalLuggage_CompleteMesh') for o in group),'Old merged mesh would duplicate new assembly'
    assert max(abs(lid.location[i]-v) for i,v in enumerate(expected_hinge))<2e-5,'Lid pivot differs from final Rig_Config hingeRaw'
    assert max(abs(target.location[i]-v) for i,v in enumerate((-.01707317,.092,.48736427)))<2e-5,'Unexpected raw contents center'
    assert max(abs(v) for v in lid.rotation_euler)<1e-6
    isolation=source_isolation(s,config)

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
    for frozen_root in [BASE/'MouseButtons_20261027/UnityExport',BASE/'MouseReference_20261027/UnityExport',BASE/'SuitcasePacking_20261027',BASE/'SuitcaseSideHinge_20261027']:
        frozen.update({p:sha(p) for p in frozen_root.rglob('*') if p.is_file()})
    prior_frozen=read(ROOT/'QA/Previous_Package_FrozenInputs.json')
    assert all(Path(p).is_file() and sha(Path(p))==digest for p,digest in prior_frozen.items()),'Old package differs from pre-build hashes'
    other_animations={o.name:animation_identity(o) for o in s.objects if o not in {lid,handle}}
    original_world={o.name:o.matrix_world.copy() for o in s.objects}
    original_parent={o.name:o.parent.name if o.parent else None for o in s.objects}
    hidden={o.name:(o.hide_get(),o.hide_viewport) for o in group}
    s.frame_set(1)
    for o in group:o.hide_viewport=False;o.hide_set(False)
    bpy.context.view_layer.update()
    root_inverse=source.matrix_world.inverted()
    closed_source_bounds=bounds(group,root_inverse)
    bounds_tolerance=float(config.get('closedBoundsOutwardToleranceMetres',.0005))
    assert 0<=bounds_tolerance<=.0005,'Closed envelope may not expand more than 0.5 mm'
    closed_bounds_error=0.
    closed_bounds_outward=0.;closed_bounds_inward=0.
    for k in ['minimumUnity','maximumUnity']:
        closed_bounds_error=max(closed_bounds_error,max(abs(closed_source_bounds[k][a]-original['localBoundsUnity'][k][a]) for a in 'xyz'))
    for axis in 'xyz':
        low_delta=closed_source_bounds['minimumUnity'][axis]-original['localBoundsUnity']['minimumUnity'][axis]
        high_delta=closed_source_bounds['maximumUnity'][axis]-original['localBoundsUnity']['maximumUnity'][axis]
        closed_bounds_outward=max(closed_bounds_outward,-low_delta,high_delta)
        closed_bounds_inward=max(closed_bounds_inward,low_delta,-high_delta)
    assert closed_bounds_outward<=bounds_tolerance,'Default closed/extended outer bounds expand more than 0.5 mm'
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
    extended_handle_local=handle.matrix_local.copy()
    retracted_handle_local=extended_handle_local.copy()
    retracted_handle_local.translation=Vector(handle_spec['retracted'])
    assembly_root=root_inverse@assembly.matrix_world
    handle_extended_root=assembly_root@extended_handle_local
    handle_retracted_root=assembly_root@retracted_handle_local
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
        # Only the lid and slide receive source animation; all other actions stay intact.
        if install_source_animation:
            if replace_copied_lid_animation:
                removed_source_actions=clear_owned_motion_animation(lid,action_curves)
                removed_source_actions+=clear_owned_motion_animation(handle,action_curves)
            add_lid_takes(lid,action_curves,source_actions,hinge_index,open_angle,source=True)
            add_handle_takes(handle,action_curves,source_actions,handle_spec,source=True)
            # Check the authored source sequence, including both hold intervals.
            source_sequence_checks=[]
            for frame,lid_fraction,handle_fraction in [(1,0,0),(7,0,1),(8,0,1),(26,1,1),(34,1,1),(52,0,1),(53,0,1),(59,0,0)]:
                s.frame_set(frame);bpy.context.view_layer.update()
                expected_lid=closed_lid_local@Matrix.Rotation(open_angle*lid_fraction,4,hinge_axis)
                expected_handle=extended_handle_local.copy()
                expected_handle.translation=Vector(handle_spec['extended']).lerp(Vector(handle_spec['retracted']),handle_fraction)
                assert matrix_error(lid.matrix_local,expected_lid)<2e-5,f'Source lid sequence failed at frame {frame}'
                assert matrix_error(handle.matrix_local,expected_handle)<2e-5,f'Source handle sequence failed at frame {frame}'
                assert matrix_error(root_inverse@target.matrix_world,target_root_matrix)<2e-5,'ContentsTarget moved during sequence'
                assert matrix_error(source.matrix_world,original_world[source.name])<2e-5,'Source pickup root moved'
                source_sequence_checks.append({'frame':frame,'lidFraction':lid_fraction,'handleRetractedFraction':handle_fraction})
            s.frame_set(1);bpy.context.view_layer.update()
        else:source_sequence_checks=[]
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
        cloned_packing=copies[packing];cloned_lid=copies[lid];cloned_target=copies[target];cloned_handle=copies[handle]
        export_paths={o.name:H['relative_path'](c,asset) for o,c in copies.items()}
        add_lid_takes(cloned_lid,action_curves,scratch.actions,hinge_index,open_angle,source=False)
        add_handle_takes(cloned_handle,action_curves,scratch.actions,handle_spec,source=False)
        scratch.scene.frame_end=SCRATCH_HANDLE_STARTS['HandleExtend']+handle_spec['frames']
        scratch.scene.render.fps=FPS
        scratch.scene.frame_set(1);bpy.context.view_layer.update()
        clone_group=descendants(asset)
        standing_closed=bounds(clone_group,asset.matrix_world.inverted())
        # Evaluate explicit coupled states on scratch. Source remains closed/extended.
        # NLA's independent take windows are not a reliable way to sample two parts together.
        for moving in [cloned_lid,cloned_handle]:moving.animation_data.use_nla=False
        def sampled_pose(lid_fraction,handle_fraction):
            cloned_lid.matrix_basis=closed_lid_local@Matrix.Rotation(open_angle*lid_fraction,4,hinge_axis)
            hm=extended_handle_local.copy()
            hm.translation=Vector(handle_spec['extended']).lerp(Vector(handle_spec['retracted']),handle_fraction)
            cloned_handle.matrix_basis=hm
            bpy.context.view_layer.update()
            return bounds(clone_group,asset.matrix_world.inverted())
        standing_retracted=sampled_pose(0,1)
        cloned_packing.matrix_basis=flat_pose
        flat_closed=sampled_pose(0,0)
        flat_closed_retracted=sampled_pose(0,1)
        flat_target=asset.matrix_world.inverted()@cloned_target.matrix_world
        flat_open=sampled_pose(1,1)
        assert matrix_error(cloned_lid.matrix_local,opened_lid_local)<2e-5
        sweep_samples=[]
        for step in range(handle_spec['frames']+1):
            t=step/handle_spec['frames'];eased=t*t*(3-2*t)
            sweep_samples.append({'phase':'retract','frame':step,'bounds':sampled_pose(0,eased)})
        for step in range(ACTION_LAST-ACTION_FIRST+1):
            t=step/(ACTION_LAST-ACTION_FIRST);eased=t*t*(3-2*t)
            sweep_samples.append({'phase':'open','frame':step,'bounds':sampled_pose(eased,1)})
        sampled_sweep_bounds=combine_bounds([r['bounds'] for r in sweep_samples])
        expected_support=float(config.get('flatSupportRootLocalBlenderZ',config.get('supportPlaneRootLocalBlenderZ',-.45)))
        assert abs(flat_closed['minimumUnity']['y']-expected_support)<2e-5,'Flat pose does not retain root-local support plane'
        assert all(abs(row['bounds']['minimumUnity']['y']-expected_support)<2e-5 for row in sweep_samples),'Handle/lid sequence crosses below support or loses body support'
        assert max(abs(v-1) for v in flat_target.to_scale())<1e-5
        cloned_packing.matrix_basis=Matrix.Identity(4)
        sampled_pose(0,0)
        for moving in [cloned_lid,cloned_handle]:moving.animation_data.use_nla=True
        scratch.scene.frame_set(1);bpy.context.view_layer.update()
        assert matrix_error(cloned_lid.matrix_local,closed_lid_local)<1e-6
        assert matrix_error(cloned_handle.matrix_local,extended_handle_local)<1e-6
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
    assert matrix_error(handle.matrix_local,extended_handle_local)<1e-6

    # Target X points along raw case +Z (long axis). Documents' original long axis is Unity X.
    assert documents['localBoundsUnity']['sizeUnity']['x']>documents['localBoundsUnity']['sizeUnity']['z']
    target_closed=transform(target_root_matrix)
    target_flat=transform(flat_target)
    flat_record=transform(flat_pose)
    manifest={
        'schemaVersion':2,'patch':'suitcase-connected-handle-20261027','variant':'ConnectedHandle','baseRoomRevision':8,
        'replacesPatch':'suitcase-side-hinge-20261027',
        'sourceBlend':str(SOURCE),'sourceScene':s.name,'model':'Models/Pickup_suitcase.fbx',
        'sourceRoot':'AssetRoot','materialsManifest':'Materials.json','unit':'meter',
        'coordinateConvention':'Unity semantic coordinates=(Blender x,z,y), with H rotation conjugation. LocalTransformUnity fields use that semantic basis; actual imported nested FBX nodes may retain a different local basis beneath AssetRoot. Retain all wrapper/assembly transforms, measure the real imported local basis and convert endpoints before runtime use. Raw Blender matrices are included. Do not recenter or repeat historical canonical migration.',
        'pickupInterface':original,'unchangedFunctionalRoot':True,
        'defaultState':'standing_closed_handle_extended','defaultFrame':1,
        'standingClosedBoundsPickupLocalUnity':standing_closed,
        'sourceStandingClosedBoundsPickupLocalUnity':closed_source_bounds,
        'standingClosedHandleRetractedBoundsPickupLocalUnity':standing_retracted,
        'closedBoundsMaximumDeltaMetres':closed_bounds_error,
        'closedBoundsMaximumOutwardExpansionMetres':closed_bounds_outward,
        'closedBoundsMaximumInwardChangeMetres':closed_bounds_inward,
        'closedBoundsOutwardToleranceMetres':bounds_tolerance,
        'closedBoundsPolicy':'Shrinking after obsolete hinge-side hardware/zipper removal is allowed. Each side may expand by at most 0.5 mm relative to the original root-local envelope.',
        'objects':records,'sourceNameToExportPath':export_paths,
        'packingPose':{'sourceName':PACKING_NAME,'exportPath':export_paths[PACKING_NAME],
            'parentPath':'AssetRoot','standingLocalTransformUnity':transform(Matrix.Identity(4)),
            'flatLocalTransformUnity':flat_record,'flatPoseMatrixBlender':matrix_rows(flat_pose),
            'sourceConfig':str(config_path),'motionIsSeparateFromLidAnimation':True,
            'supportPlanePickupLocalUnityY':expected_support,
            'rootGroundOffsetMetres':-expected_support,
            'rootGroundPlacementRule':'Visual-only reference: root worldY=floorY+.45 and apply full flat transform to PackingPose. Actual coordinator runtime instead applies equivalent flat rotation to the whole pickup root and recomputes grounding from Bounds; in that strategy keep PackingPose identity and do not also apply this child transform.',
            'flatClosedBoundsPickupLocalUnity':flat_closed,
            'flatClosedHandleRetractedBoundsPickupLocalUnity':flat_closed_retracted,
            'flatOpenBoundsPickupLocalUnity':flat_open,
            'flatOpenHandleState':'retracted',
            'sampledSequenceBoundsPickupLocalUnity':sampled_sweep_bounds,
            'sampledSequenceBoundsNote':'Union of seven handle samples and nineteen lid samples; source geometry QA owns continuous/intermediate clearance and intentional seam contact claims.'},
        'lidAnimation':{'sourceName':LID_NAME,'exportPath':export_paths[LID_NAME],
            'parentPath':export_paths[ASSEMBLY_NAME],
            'openTake':TAKES['Open'],'closeTake':TAKES['Close'],'frameRate':FPS,
            'openFrames':[0,18],'closeFrames':[0,18],'durationSeconds':.75,
            'sourceNlaOpenFrames':[8,26],'sourceNlaCloseFrames':[34,52],
            'kind':'rotation','motionAxisBlender':hinge_axis,'motionAmountBlender':open_angle,
            'motionDegreesBlender':math.degrees(open_angle),
            'closedLocalTransformUnity':local_pose_record(closed_lid_local,transform),
            'openedLocalTransformUnity':local_pose_record(opened_lid_local,transform),
            'rawHingePositionBlender':[float(v) for v in closed_lid_local.translation],
            'policy':f'Only LidPivot local Blender {hinge_axis} rotates from 0 to {math.degrees(open_angle):.9g} degrees; body and PackingPose remain fixed during these clips. Assembly retains original scale and orientation.',
            'runtimeRotationPolicy':'Convert source endpoint poses into the actual imported LidPivot parent basis, then use closedQuaternion * slerpedDelta or equivalent endpoint interpolation. Do not assign semantic H localQuaternion directly to an uncalibrated FBX child. Retract the handle before opening; keep it retracted until fully closed. No whole-case rotation may simulate lid opening.',
            'sourceActionsInstalled':bool(install_source_animation),
            'sourceActionNames':[a.name for a in source_actions if 'Handle' not in a.name],
            'removedCopiedSourceActionNames':removed_source_actions},
        'handleAnimation':{'sourceName':HANDLE_NAME,'meshSourceName':HANDLE_MESH,
            'exportPath':export_paths[HANDLE_NAME],'parentPath':export_paths[ASSEMBLY_NAME],
            'meshExportPath':export_paths[HANDLE_MESH],
            'kind':'translation','motionAxisBlender':handle_spec['axis'],
            'extendedLocalPositionBlender':list(handle_spec['extended']),
            'retractedLocalPositionBlender':list(handle_spec['retracted']),
            'deltaLocalBlender':list(handle_spec['delta']),
            'retractTake':TAKES['HandleRetract'],'extendTake':TAKES['HandleExtend'],
            'frameRate':FPS,'retractFrames':[0,handle_spec['frames']],
            'extendFrames':[0,handle_spec['frames']],'durationSeconds':handle_spec['seconds'],
            'sourceNlaRetractFrames':[1,7],'sourceNlaExtendFrames':[53,59],
            'extendedLocalTransformUnity':transform(extended_handle_local),
            'retractedLocalTransformUnity':transform(retracted_handle_local),
            'extendedPickupLocalTransformUnity':transform(handle_extended_root),
            'retractedPickupLocalTransformUnity':transform(handle_retracted_root),
            'extendedLocalMatrixBlender':matrix_rows(extended_handle_local),
            'retractedLocalMatrixBlender':matrix_rows(retracted_handle_local),
            'travelMetresRelativeToPickupRoot':float((handle_retracted_root.translation-handle_extended_root.translation).length),
            'requiresImportedBasisCalibration':True,
            'sourceActionNames':[a.name for a in source_actions if 'Handle' in a.name],
            'policy':'Translate only HandleSlide. Housing, Body, ContentsTarget and LidPivot must not follow the slide. Default state is fully extended. Read config endpoints; raw distance includes inherited assembly scale and is not a world metre value. Preserve local rotation and scale throughout.'},
        'sequences':{'runtimeOpen':[{'take':TAKES['HandleRetract'],'seconds':handle_spec['seconds']},
            {'take':TAKES['Open'],'seconds':.75}],
            'runtimeClose':[{'take':TAKES['Close'],'seconds':.75},
                {'take':TAKES['HandleExtend'],'seconds':handle_spec['seconds']}],
            'sourceTimeline':{'retract':[1,7],'open':[8,26],'close':[34,52],'extend':[53,59],
                'holdPolicy':'HOLD_FORWARD retains the retracted handle during lid open/close and the open lid before closing. One-frame source phase gaps are preview timing; independent runtime steps may be consecutive.'},
            'animationDriver':'Runtime sequential Transform interpolation. Do not mix a concurrent Animator or raw full-hierarchy FBX clips.',
            'rawFbxHasBakedConstantCurves':True,
            'clipPolicy':'Four independent takes, not two multi-part takes. Each take includes baked constant TRS curves for other nodes. For direct AnimationClip use, keep only LidPivot rotation in lid clips and HandleSlide position in handle clips before sequencing. Current runtime should use calibrated endpoints.',
            'cancelPolicy':'Restore both parts to the appropriate phase state; returning home uses closed lid and extended handle. Cancelling document packing while placed open keeps the handle retracted.'},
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
                'targetWorldRotationPolicy':'Calibrate imported empty orientation to this semantic pickup-local target: document X follows cavity length and document Y is the cavity normal. Preserve the already-corrected Unity target basis from the previous integration. Using the uncalibrated FBX empty rotation can turn the XZ paper plane upright.',
                'parentingPolicy':'Animate visual only toward ContentsTarget. Preserve gameplay root/Collider/homePosition. Target already compensates suitcase inherited scale; do not multiply the document by Assembly scale. Keep flying-document final world scale at .70.'}},
        'materialsPolicy':'Reference existing rev8 Adult-scoped materials by exact name and per-renderer ordered slots. Do not overwrite shared materials in other levels.',
        'integrationPolicy':'Replace only independent suitcase visuals; bind the new HandleSlide as well as LidPivot and calibrated ContentsTarget. Preserve functional roots, scripts and collision identities. Sequence handle retract before lid open and lid close before handle extend using actual imported local endpoints. Recompute opening clearance for the combined motions. Whole-root flat placement and Bounds grounding remain separate, with PackingPose identity; do not double-apply flat rotations. Do not reimport the static room.',
        'twoDimensionalReuse':{'closedAppearanceAvailable':True,'defaultState':'closed',
            'sizeAndLogicOwner':'Unity coordinator','policy':'Keep lid closed; choose extended/retracted handle deliberately and refit visual to the retained 2D collider without changing puzzle logic. The FBX default is extended, while the collected runtime case may intentionally remain retracted.'},
        'sha256':sha(OUT/'Models/Pickup_suitcase.fbx')}
    (OUT/'Suitcase_Packing.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    (OUT/'Materials.json').write_text(json.dumps({'referenceOnly':True,'scope':'Existing rev8 Adult-only palette','materials':materials},ensure_ascii=False,indent=2),encoding='utf-8')
    if save_source:bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
    report={'status':'PASS','scope':'Independent connected suitcase and handle only','sourceObjectCount':len(s.objects),
        'exportNodeCountIncludingAssetRoot':len(records)+1,
        'exportMeshCount':sum(r['type']=='MESH' for r in records),'materialCount':len(materials),
        'sourceStandingClosedHandleExtended':True,'otherSourceAnimationsPreserved':True,
        'sourceIsolation':isolation,'sourceSequenceEndpointChecks':source_sequence_checks,
        'handleAxisBlender':handle_spec['axis'],'handleDeltaLocalBlender':list(handle_spec['delta']),
        'handleDurationSeconds':handle_spec['seconds'],'independentTakeNames':list(TAKES.values()),
        'closedBoundsMaximumDeltaMetres':closed_bounds_error,
        'closedBoundsMaximumOutwardExpansionMetres':closed_bounds_outward,
        'closedBoundsMaximumInwardChangeMetres':closed_bounds_inward,
        'closedBoundsOutwardToleranceMetres':bounds_tolerance,
        'hingeAxisBlender':hinge_axis,'openDegreesBlender':math.degrees(open_angle),
        'hingeRawBlender':list(expected_hinge),'removedCopiedMotionActions':removed_source_actions,
        'frozenFilesUnchanged':len(frozen),'rigConfigSHA256':sha(config_path),
        'allExportPaths':export_paths,'packageSHA256':{p.relative_to(OUT).as_posix():sha(p) for p in OUT.rglob('*') if p.is_file()}}
    (ROOT/'QA/Suitcase_Export_Source_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    (ROOT/'QA/Export_Sequence_Bounds.json').write_text(json.dumps({'samples':sweep_samples,
        'union':sampled_sweep_bounds,'scope':'Sampled bounds and support only; no claim of all-mesh zero contact.'},indent=2),encoding='utf-8')
    print(json.dumps({'status':'PASS','model':str(OUT/'Models/Pickup_suitcase.fbx'),
        'manifest':str(OUT/'Suitcase_Packing.json'),'nodes':len(records)+1,
        'openTake':TAKES['Open'],'closeTake':TAKES['Close'],'sha256':manifest['sha256']}))
    return manifest


if __name__=='__main__':run()

