import bpy,json
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
OUT=BASE/'UnityExport'
HELP={'__name__':'student_export_helpers'}
exec(compile(Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood/34_export_full_room_unity.py').read_text(encoding='utf-8'),'helpers','exec'),HELP)
Scratch=HELP['Scratch'];xyz=HELP['xyz'];transform=HELP['unity_transform']

def record(material):
    result=HELP['material_record'](material)
    bsdf=next((n for n in material.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None) if material.use_nodes and material.node_tree else None
    if bsdf:
        color=bsdf.inputs.get('Emission Color');strength=bsdf.inputs.get('Emission Strength')
        result['emissionColorLinear']=list(color.default_value) if color else [0,0,0,1]
        result['emissionStrength']=float(strength.default_value) if strength else 0
    return result

def bounds(objects,inv=None):
    inv=inv or Matrix.Identity(4);dg=bpy.context.evaluated_depsgraph_get();ps=[]
    for o in objects:
        if o.type!='MESH':continue
        ev=o.evaluated_get(dg);m=ev.to_mesh();ps.extend(inv@ev.matrix_world@v.co for v in m.vertices);ev.to_mesh_clear()
    if not ps:return None
    lo=[min(p[i] for p in ps) for i in (0,2,1)];hi=[max(p[i] for p in ps) for i in (0,2,1)]
    return {'minimumUnity':xyz(lo),'maximumUnity':xyz(hi),'centerUnity':xyz([(lo[i]+hi[i])/2 for i in range(3)]),'sizeUnity':xyz([hi[i]-lo[i] for i in range(3)])}

def collision(o):
    if o.type!='MESH':return 'none'
    if 'unity_collider' in o:
        value=o['unity_collider']
        assert value in {'mesh','none'}, 'Invalid collider declaration: '+o.name
        return value
    n=o.name
    if n in ['Floor_Substrate','Floor_OakPlanks','Room_Roof_Optional','Bed_Main','Chair_Desk','Door_Leaf'] or n.startswith('Wall_'):return 'mesh'
    if n.startswith(('Child_BedsideTable_','Child_GameCabinet_','Child_Bookshelf_','Child_Wardrobe_')):
        if any(k in n for k in ['Body','Door','Drawer','Frame','Shelf','Side','Back','Top','Bottom','Base']):return 'mesh'
    if n.startswith('Student_Study_WritingDesk_') and not any(k in n for k in ['Handle','Recess']):return 'mesh'
    if n.startswith('Student_Study_LDesk_'):return 'mesh'
    if n.startswith('Student_Archive_') and n!='Student_Archive_Root':return 'mesh'
    return 'none'

def export_visible(model_filter=None):
    s=bpy.context.scene;assert s.get('student_room_modules')
    HELP['HELPERS']['enum_check']();bpy.context.window.view_layer=s.view_layers['Complete_Room'];s.frame_set(1)
    (OUT/'Models').mkdir(parents=True,exist_ok=True)
    roots=[o for o in s.objects if o.get('unity_independent_pickup')]
    assert len(roots)==7
    drawer_roots=[o for o in s.objects if o.get('student_independent_drawer')]
    excluded={o for r in roots+drawer_roots for o in [r,*r.children_recursive]}
    included={o for o in s.objects if o.type in {'MESH','EMPTY'} and o not in excluded and not o.get('student_export_exclude') and not o.name.startswith('Presentation_')}
    source=s.objects['MOL_SharedRoom_Root'];included.add(source)
    cached={o:bounds([o]) for o in included}
    materials={m for o in s.objects if o.type=='MESH' for m in o.data.materials if m}
    layout={'schemaVersion':1,'sourceBlend':bpy.data.filepath,'sourceScene':s.name,'unit':'meter','staticModel':'Models/StudentRoom_Static.fbx',
      'coordinateNote':'Unity=(Blender x,z,y). Keep FBX AssetRoot axis transform; wrappers identity.',
      'mirrorPreviewSourceName':'Mirror_Surface','optionalRoofSourceName':'Room_Roof_Optional','roofDefaultVisible':True,'objects':[],'pickups':[]}
    scratch=Scratch(s)
    try:
        root=scratch.empty('AssetRoot');copies={source:root}
        for obj in sorted(included-{source},key=lambda o:(HELP['source_depth'](o),o.name)):
            parent=obj.parent
            while parent is not None and parent not in copies:parent=parent.parent
            local=parent.matrix_world.inverted()@obj.matrix_world if parent else obj.matrix_world.copy()
            clone=scratch.clone(obj,copies.get(parent,root),local);copies[obj]=clone
            clone['source_object_name']=obj.name
            layout['objects'].append({'sourceName':obj.name,'exportName':clone.name,'exportPath':HELP['relative_path'](clone,root),'type':obj.type,'defaultVisible':True,'collider':collision(obj),'boundsUnity':cached[obj],**transform(obj.matrix_world)})
        scratch.export(OUT/'Models/StudentRoom_Static.fbx',False)
    finally:scratch.close()
    for src in sorted(roots,key=lambda o:o.name):
        item=src['student_pickup_id'];geometry=bounds([src,*src.children_recursive],src.matrix_world.inverted())
        item_record={'itemId':item,'model':'Models/Pickup_'+item+'.fbx','sourceRoot':src.name,'localBoundsUnity':geometry,**transform(src.matrix_world)}
        if model_filter is not None and item_record['model'] not in model_filter:
            layout['pickups'].append(item_record)
            continue
        scratch=Scratch(s)
        try:
            root=scratch.empty('AssetRoot')
            for child in src.children:scratch.branch(child,root)
            scratch.export(OUT/item_record['model'],False)
        finally:scratch.close()
        layout['pickups'].append(item_record)
    drawer_manifest={'schemaVersion':1,'sourceBlend':bpy.data.filepath,'drawers':[]}
    supply_manifest={'schemaVersion':1,'drawers':[]}
    previous_drawers={r['id']:r for r in json.loads((OUT/'Drawer_Animations.json').read_text(encoding='utf-8'))['drawers']} if model_filter is not None else {}
    for src in sorted(drawer_roots,key=lambda o:o.name):
        item=src['drawer_id'];travel=float(src['drawer_travel_m']);frames=int(src['drawer_duration_frames'])+1
        take_prefix=src.get('drawer_take_prefix',item)
        if model_filter is not None and 'Models/'+item+'.fbx' not in model_filter:
            drawer_manifest['drawers'].append(previous_drawers[item]);continue
        pickup_descendants={o for r in roots for o in [r,*r.children_recursive]}
        placement=transform(src.matrix_world);closed_bounds=bounds([o for o in [src,*src.children_recursive] if o not in pickup_descendants])
        source_anchor=next((o for o in src.children if o.get('student_pickup_anchor')),None)
        anchor_placement=transform(source_anchor.matrix_world) if source_anchor else None
        scratch=Scratch(s)
        try:
            root=scratch.empty('AssetRoot');motion=scratch.clone(src,root,Matrix.Identity(4),'Motion')
            objects=[]
            for child in src.children:
                if child in pickup_descendants:continue
                if child.get('student_pickup_anchor'):
                    clone=scratch.clone(child,motion,child.matrix_local.copy(),child['unity_anchor_name'])
                else:
                    clone=scratch.branch(child,motion,excluded={o.name for o in pickup_descendants})
                objects.append({'sourceName':child.name,'exportName':clone.name,'exportPath':HELP['relative_path'](clone,root),'collider':collision(child)})
            anim=motion.animation_data_create()
            for kind in ('Open','Close'):
                anim.action=None;motion.location=(0,0,0)
                for frame in range(1,frames+1):
                    t=(frame-1)/(frames-1);smooth=t*t*(3-2*t)
                    motion.location.x=travel*(smooth if kind=='Open' else 1-smooth)
                    motion.keyframe_insert(data_path='location',index=0,frame=frame)
                action=anim.action;action.name='__Export_'+item+'_'+kind;scratch.actions.append(action)
                for fcurve in HELP['HELPERS']['action_curves'](action):
                    for key in fcurve.keyframe_points:key.interpolation='LINEAR'
                slot=anim.action_slot;anim.action=None
                track=anim.nla_tracks.new();track.name=take_prefix+'_'+kind
                strip=track.strips.new(track.name,1 if kind=='Open' else 33,action);strip.action_slot=slot
                strip.name=track.name;strip.blend_type='REPLACE';strip.extrapolation='NOTHING'
            scratch.scene.frame_end=32+frames
            model='Models/'+item+'.fbx';scratch.export(OUT/model,True)
            entry={'id':item,'model':model,'sourceRoot':src.name,'motionPath':HELP['relative_path'](motion,root),'openTake':take_prefix+'_Open','closeTake':take_prefix+'_Close','durationSeconds':(frames-1)/24,'travelUnity':{'x':travel,'y':0,'z':0},'closedBoundsUnity':closed_bounds,'objects':objects,**placement}
            if source_anchor:
                local_anchor=transform(source_anchor.matrix_local)
                entry['pickupAnchor']={'exportPath':'AssetRoot/Motion/'+source_anchor['unity_anchor_name'],'closedPositionUnity':anchor_placement['positionUnity'],'closedRotationUnity':anchor_placement['rotationUnity'],'localPositionUnity':local_anchor['positionUnity'],'localRotationUnity':local_anchor['rotationUnity']}
                entry['removedStaticExportPaths']=json.loads(src.get('drawer_removed_static_export_paths','[]'))
                supply_manifest['drawers'].append(entry)
            else:
                drawer_manifest['drawers'].append(entry)
        finally:scratch.close()
    (OUT/'Drawer_Animations.json').write_text(json.dumps(drawer_manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    if supply_manifest['drawers']:
        (OUT/'SupplyCabinet_Drawer.json').write_text(json.dumps(supply_manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    (OUT/'Room_Layout.json').write_text(json.dumps(layout,ensure_ascii=False,indent=2),encoding='utf-8')
    (OUT/'Materials.json').write_text(json.dumps({'materials':[record(m) for m in sorted(materials,key=lambda x:x.name)]},ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'staticObjects':len(included),'staticMeshes':sum(o.type=='MESH' for o in included),'colliderMeshes':sum(collision(o)=='mesh' for o in included),'pickups':len(roots),'independentDrawers':len(drawer_roots),'materials':len(materials),'out':str(OUT)}))

def run(model_filter=None):
    # Hidden Blender inspection objects still ship in the game (especially the roof).
    # They must participate in the depsgraph before evaluating matrices and bounds.
    scene=bpy.context.scene;old_layer=bpy.context.window.view_layer
    old_frame=scene.frame_current;old_subframe=scene.frame_subframe
    bpy.context.window.view_layer=scene.view_layers['Complete_Room']
    visibility={o:(o.hide_viewport,o.hide_get()) for o in scene.objects}
    layer_visibility=[]
    def expose(layer):
        layer_visibility.append((layer,layer.exclude,layer.hide_viewport))
        layer.exclude=False;layer.hide_viewport=False
        for child in layer.children:expose(child)
    expose(bpy.context.view_layer.layer_collection)
    try:
        for o in scene.objects:o.hide_viewport=False;o.hide_set(False)
        bpy.context.view_layer.update()
        export_visible(model_filter)
    finally:
        for o,(hidden,local) in visibility.items():o.hide_viewport=hidden;o.hide_set(local)
        for layer,excluded,hidden in reversed(layer_visibility):layer.exclude=excluded;layer.hide_viewport=hidden
        bpy.context.window.view_layer=old_layer
        scene.frame_set(old_frame,subframe=old_subframe)
        bpy.context.view_layer.update()

if __name__=='__main__':run()
