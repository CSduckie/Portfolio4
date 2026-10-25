"""Export the static childhood room around the separately animated furniture.

Run inside the existing MOL_ChildhoodBedroom Blender scene. This exports copies,
never renames source objects, never saves the source blend, and restores the
source scene, view layer and timeline on exit. Export-name mappings disambiguate
the temporary Blender suffixes without touching live names.
"""
import bpy
import json
import math
from pathlib import Path
from mathutils import Matrix

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
OUT = BASE / 'UnityFullRoom'
HELPERS = {'__name__':'independent_export_helpers'}
exec(compile((BASE/'32_export_independent_unity.py').read_text(encoding='utf-8'),
             'independent_export_helpers', 'exec'), HELPERS)
Scratch = HELPERS['Scratch']
GROUPS = HELPERS['GROUPS']
AXIS_SWAP = Matrix(((1,0,0),(0,0,1),(0,1,0)))


def xyz(vector):
    return dict(zip(('x','y','z'), [float(v) for v in vector]))


def unity_transform(matrix):
    location, rotation, scale = matrix.decompose()
    converted_rotation = (AXIS_SWAP @ rotation.to_matrix() @ AXIS_SWAP).to_quaternion()
    return {
        'positionUnity':xyz((location.x, location.z, location.y)),
        'rotationUnity':dict(zip(('x','y','z','w'),
                                (converted_rotation.x,converted_rotation.y,converted_rotation.z,converted_rotation.w))),
        'scaleUnity':xyz((scale.x,scale.z,scale.y)),
        'yawDegreesUnity':-math.degrees(rotation.to_euler().z),
        'worldMatrixBlender':[list(row) for row in matrix],
    }


def descendants(root):
    return {root, *root.children_recursive}


def source_depth(obj):
    depth = 0
    while obj.parent is not None:
        depth += 1
        obj = obj.parent
    return depth


def linear_to_srgb(value):
    return 12.92*value if value <= 0.0031308 else 1.055*pow(value,1/2.4)-0.055


def material_record(material):
    principled = next((node for node in material.node_tree.nodes if node.type == 'BSDF_PRINCIPLED'), None) if material.node_tree else None
    diffuse = list(material.diffuse_color)
    base_input = principled.inputs.get('Base Color') if principled else None
    linked = bool(base_input and base_input.is_linked)
    color = diffuse if linked or base_input is None else list(base_input.default_value)
    def scalar(name, fallback):
        socket = principled.inputs.get(name) if principled else None
        return float(socket.default_value) if socket is not None else fallback
    images = []
    if material.node_tree:
        for node in material.node_tree.nodes:
            if node.type != 'TEX_IMAGE' or node.image is None:
                continue
            image = node.image
            filepath = bpy.path.abspath(image.filepath) if image.filepath else ''
            images.append({'name':image.name,'filepath':filepath,
                           'packed':bool(image.packed_file),
                           'exists':bool(filepath and Path(filepath).exists())})
    return {
        'name':material.name,
        'baseColorLinear':color,
        'baseColorSrgb':[linear_to_srgb(max(0.0,value)) for value in color[:3]]+[color[3]],
        'diffuseColorLinear':diffuse,
        'baseColorUsesNodeNetwork':linked,
        'flatColorFallback':linked,
        'metallic':scalar('Metallic',float(material.metallic)),
        'roughness':scalar('Roughness',float(material.roughness)),
        'alpha':scalar('Alpha',color[3]),
        'transmission':scalar('Transmission Weight',0.0),
        'ior':scalar('IOR',1.5),
        'images':images,
        'notes':str(material.get('style','')),
    }


def bounds_record(objects, depsgraph):
    points = []
    for obj in objects:
        if obj.type != 'MESH':
            continue
        evaluated = obj.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        points.extend(evaluated.matrix_world @ vertex.co for vertex in mesh.vertices)
        evaluated.to_mesh_clear()
    if not points:
        return None
    minimum = [min(point[i] for point in points) for i in range(3)]
    maximum = [max(point[i] for point in points) for i in range(3)]
    return {
        'minimumUnity':xyz([minimum[i] for i in (0,2,1)]),
        'maximumUnity':xyz([maximum[i] for i in (0,2,1)]),
        'centerUnity':xyz([(minimum[i]+maximum[i])/2 for i in (0,2,1)]),
        'sizeUnity':xyz([maximum[i]-minimum[i] for i in (0,2,1)]),
    }


def relative_path(obj, root):
    parts = []
    while obj is not None:
        parts.append(obj.name)
        if obj == root:
            return '/'.join(reversed(parts))
        obj = obj.parent
    raise AssertionError('Export object is not inside AssetRoot')


def run():
    HELPERS['enum_check']()
    window = bpy.context.window
    scene = window.scene
    original_layer = window.view_layer
    original_frame, original_subframe = scene.frame_current, scene.frame_subframe
    assert scene.name == 'MOL_ChildhoodBedroom', scene.name
    source_filepath = bpy.data.filepath
    source_names = set(obj.name for obj in scene.objects)
    source_actions = set(action.name for action in bpy.data.actions)
    source_meshes = set(mesh.name for mesh in bpy.data.meshes)
    scratch = None
    try:
        if 'Complete_Room' in scene.view_layers:
            window.view_layer = scene.view_layers['Complete_Room']
        scene.frame_set(1)
        bpy.context.view_layer.update()
        independent = json.loads((BASE/'UnityIndependent/Independent_Animations.json').read_text(encoding='utf-8'))
        excluded = set()
        excluded_roots = []
        for group_id, root_name, extra_names in GROUPS:
            for name in [root_name]+extra_names:
                obj = scene.objects[name]
                excluded.update(descendants(obj))
                excluded_roots.append(name)
        # Independently exported additions must not be frozen or duplicated into
        # the static room (especially the animated violin-case lid).
        for obj in scene.objects:
            if bool(obj.get('unity_additive_export', False)):
                excluded.update(descendants(obj))
                excluded_roots.append(obj.name)
        unsupported = [obj.name+':'+obj.type for obj in scene.objects
                       if obj not in excluded and obj.type not in {'MESH','EMPTY','LIGHT','CAMERA'}]
        assert not unsupported, 'Renderable source types need explicit conversion: '+str(unsupported)
        included = {obj for obj in scene.objects if obj not in excluded and obj.type in {'MESH','EMPTY'}}
        shared_root = scene.objects['MOL_SharedRoom_Root']
        assert max(abs(shared_root.matrix_world[i][j]-(1.0 if i==j else 0.0))
                   for i in range(4) for j in range(4)) < 1e-6
        roof = scene.objects['Room_Roof_Optional']
        assert roof in included
        roof_default_visible = bool(roof.get('unity_default_visible', False))
        depsgraph = bpy.context.evaluated_depsgraph_get()
        materials = sorted({material for obj in scene.objects if obj.type == 'MESH'
                            for material in obj.data.materials if material}, key=lambda material:material.name)
        anchors = [{'sourceName':obj.name, **unity_transform(obj.matrix_world)}
                   for obj in included if obj.name.startswith('Anchor_')]
        groups = []
        attached_by = {attachment['groupId']:group['id'] for group in independent['groups']
                       for attachment in group.get('attachments',[])}
        for group in independent['groups']:
            root = scene.objects[group['sourceRoot']]
            groups.append({'id':group['id'],'sourceRoot':root.name,
                           'prefab':'UnityIndependent/Generated/Prefabs/'+group['id']+'.prefab',
                           'instantiateAsRoomRoot':group['id'] not in attached_by,
                           'parentGroupId':attached_by.get(group['id'],''),
                           'attachments':group.get('attachments',[]),
                           **unity_transform(root.matrix_world)})
        layout = {
            'schemaVersion':1,
            'sourceBlend':source_filepath,
            'sourceScene':scene.name,
            'unit':'meter',
            'staticModel':'Models/ChildhoodRoom_Static.fbx',
            'coordinateNote':'Unity world position = Blender (x,z,y). Quaternion uses conjugation by Y/Z swap. FBX AssetRoot retains its axis correction; apply placement to prefab wrapper, not AssetRoot.',
            'sourceObjectCount':len(source_names),
            'excludedIndependentRootNames':sorted(set(excluded_roots)),
            'excludedIndependentObjectCount':len(excluded),
            'objects':[], 'groups':groups, 'anchors':anchors,
            'materials':[material_record(material) for material in materials],
            'staticBoundsIncludingRoof':bounds_record(included,depsgraph),
            'staticBoundsDefaultVisible':bounds_record(included if roof_default_visible else included-descendants(roof),depsgraph),
            'optionalRoofSourceName':roof.name,
            'roofDefaultVisible':roof_default_visible,
            'bookcaseAnimated':False,
        }
        (OUT/'Models').mkdir(parents=True,exist_ok=True)
        scratch = Scratch(scene)
        export_root = scratch.empty('AssetRoot')
        assert export_root.name == 'AssetRoot'
        copies = {shared_root:export_root}
        for obj in sorted(included-{shared_root},key=lambda obj:(source_depth(obj),obj.name)):
            source_parent = obj.parent
            while source_parent is not None and source_parent not in copies:
                source_parent = source_parent.parent
            parent = copies.get(source_parent,export_root)
            local = source_parent.matrix_world.inverted() @ obj.matrix_world if source_parent else obj.matrix_world.copy()
            clone = scratch.clone(obj,parent,local)
            clone['source_object_name'] = obj.name
            clone['unity_default_visible'] = obj != roof or roof_default_visible
            copies[obj] = clone
            layout['objects'].append({
                'sourceName':obj.name,'exportName':clone.name,
                'exportPath':relative_path(clone,export_root),
                'sourceParent':obj.parent.name if obj.parent else '',
                'type':obj.type,
                'defaultVisible':obj != roof or roof_default_visible,
                'sourceCollections':[collection.name for collection in obj.users_collection],
                'materials':[material.name if material else '' for material in obj.data.materials] if obj.type=='MESH' else [],
                'dimensionsUnity':xyz((obj.dimensions.x,obj.dimensions.z,obj.dimensions.y)),
                **unity_transform(obj.matrix_world),
            })
        layout['staticExportObjectCount'] = len(scratch.objects)
        layout['staticMeshCount'] = sum(obj.type=='MESH' for obj in scratch.objects)
        layout['optionalRoofExportName'] = copies[roof].name
        scratch.export(OUT/'Models/ChildhoodRoom_Static.fbx',False)
        scratch.close()
        scratch = None
        assert set(obj.name for obj in scene.objects) == source_names
        assert set(action.name for action in bpy.data.actions) == source_actions
        assert set(mesh.name for mesh in bpy.data.meshes) == source_meshes
        assert bpy.data.filepath == source_filepath
        (OUT/'Room_Layout.json').write_text(json.dumps(layout,ensure_ascii=False,indent=2),encoding='utf-8')
        print(json.dumps({'staticObjects':layout['staticExportObjectCount'],
                          'staticMeshes':layout['staticMeshCount'],
                          'independentGroups':len(groups),
                          'roomRootPrefabCount':sum(group['instantiateAsRoomRoot'] for group in groups),
                          'materials':len(materials),'sourceObjectsUnchanged':len(source_names),
                          'output':str(OUT)},indent=2))
    finally:
        if scratch is not None:
            scratch.close()
        window.scene = scene
        window.view_layer = original_layer
        scene.frame_set(original_frame,subframe=original_subframe)


if __name__ == '__main__':
    run()
