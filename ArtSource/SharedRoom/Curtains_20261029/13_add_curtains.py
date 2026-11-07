"""Incrementally add the existing shared-room curtain design to a missing room.

Read-only donor cache; no source saving/export/live-editor calls. Existing curtains
cause a safe SKIP. All added objects/materials are scoped ROOM_Curtains_20261029_.
The exact five evaluated donor meshes are preserved, including pleats, rod, ties
and wall brackets. The window centre remains open to warm daylight.
"""
import bpy,json
from pathlib import Path
from mathutils import Matrix,Vector

OUT=Path('E:/Portfolio4/ArtSource/SharedRoom/Curtains_20261029')
PREFIX='ROOM_Curtains_20261029_'

def _bounds(scene,o):
    dg=bpy.context.evaluated_depsgraph_get();e=o.evaluated_get(dg);me=e.to_mesh()
    ps=[e.matrix_world@v.co for v in me.vertices];e.to_mesh_clear()
    return {'min':[min(p[i] for p in ps) for i in range(3)],'max':[max(p[i] for p in ps) for i in range(3)]}

def _mat_parameters(m):
    if not m.use_nodes or not m.node_tree:return None
    p=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
    if p is None or any(n.type=='TEX_IMAGE' for n in m.node_tree.nodes):return None
    out={}
    for k in ('Base Color','Metallic','Roughness','Alpha','IOR','Transmission Weight','Emission Color','Emission Strength'):
        if k in p.inputs:
            v=p.inputs[k].default_value;out[k]=list(v) if hasattr(v,'__len__') else float(v)
    return out

def _same(a,b):
    if isinstance(a,dict):return set(a)==set(b) and all(_same(a[k],b[k]) for k in a)
    if isinstance(a,list):return len(a)==len(b) and all(_same(x,y) for x,y in zip(a,b))
    return abs(float(a)-float(b))<1e-6

def _material(spec):
    # Same names can have per-age recolours. Reuse only matching shader values.
    for n in (spec['name'],PREFIX+spec['name']):
        m=bpy.data.materials.get(n)
        if m and _mat_parameters(m) is not None and _same(_mat_parameters(m),spec['principled']) and m.use_backface_culling==spec['useBackfaceCulling']:
            return m,False
    if bpy.data.materials.get(PREFIX+spec['name']):raise RuntimeError('Scoped material already exists with different parameters')
    m=bpy.data.materials.new(PREFIX+spec['name']);m.use_nodes=True;m.diffuse_color=spec['diffuseColor'];m.use_backface_culling=spec['useBackfaceCulling']
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    for k,v in spec['principled'].items():p.inputs[k].default_value=v
    m['curtain_donor_material']=spec['name']
    return m,True

def apply(scene):
    existing=[o for o in scene.objects if o.type=='MESH' and 'curtain' in o.name.lower()]
    if existing:
        return {'status':'SKIP_EXISTING','scene':scene.name,'existingCurtainMeshes':[o.name for o in existing],
                'reason':'Existing room curtains preserved; no geometry/material/state overwritten.'}
    if scene.name not in ('MOL_AdultOffice','MOL_VillaBedroom'):
        raise RuntimeError('Unexpected missing-curtain source scene: '+scene.name)
    cache=json.loads((OUT/'Curtain_Donor_Cache.json').read_text(encoding='utf-8'))
    win=scene.objects['Window_Glass_Closed'];window=_bounds(scene,win);old=cache['windowBoundsBlender']
    sizes=lambda b:Vector(b['max'])-Vector(b['min'])
    centres=lambda b:(Vector(b['min'])+Vector(b['max']))*.5
    delta=centres(window)-centres(old)
    if (sizes(window)-sizes(old)).length>1e-4 or delta.length>.002:
        raise RuntimeError('Window is not the measured canonical shared-room window; inspect before placing curtains')
    if any(o.name.startswith(PREFIX) for o in scene.objects):raise RuntimeError('Partial curtain additions present')
    parent=scene.objects.get('MOL_AdultRoom_Root') or scene.objects.get('MOL_SharedRoom_Root')
    if parent is None:raise RuntimeError('Canonical room parent missing')
    materials={};newmats=[]
    for name,spec in cache['materials'].items():
        materials[name],made=_material(spec)
        if made:newmats.append(materials[name].name)
    root=bpy.data.objects.new(PREFIX+'Root',None);scene.collection.objects.link(root);root.parent=parent
    # Explicit parent-inverse local assignment: no reliance on an unlinked donor.
    root.matrix_local=parent.matrix_world.inverted()
    root['unity_collider']='none';root['curtain_revision']='20261029-donor-five-piece'
    root['purpose']='Open warm ivory side drapes, teal tie accents, honey-oak rod and wall brackets'
    bpy.context.view_layer.update()
    rows=[]
    for obj in cache['objects']:
        suffix=obj['sourceName'].removeprefix('Child_')
        name=PREFIX+suffix
        me=bpy.data.meshes.new(name+'_Mesh');me.from_pydata(obj['vertices'],[],obj['faces']);me.update()
        for n in obj['materialSlots']:me.materials.append(materials[n])
        for poly,idx,smooth in zip(me.polygons,obj['materialIndices'],obj['smooth']):poly.material_index=idx;poly.use_smooth=smooth
        for n,values in obj['uvLayers'].items():
            uv=me.uv_layers.new(name=n)
            for target,value in zip(uv.data,values):target.uv=value
        o=bpy.data.objects.new(name,me);scene.collection.objects.link(o);o.parent=root
        world=Matrix.Translation(delta)@Matrix(obj['worldMatrixBlender'])
        o.matrix_local=root.matrix_world.inverted()@world
        o.hide_render=False;o.hide_viewport=False;o.hide_set(False)
        o['unity_collider']='none';o['adult_decorative_only']=True
        o['curtain_donor_source']=obj['sourceName'];o['curtain_revision']='20261029'
        rows.append(o)
    bpy.context.view_layer.update()
    report={'status':'APPLIED','scene':scene.name,'addedRoot':root.name,'addedMeshCount':len(rows),
            'addedObjects':[root.name]+[o.name for o in rows],'newMaterials':newmats,
            'materialMap':{k:v.name for k,v in materials.items()},'windowDeltaBlender':list(delta),
            'objects':[{'name':o.name,'boundsBlender':_bounds(scene,o),'visible':o.visible_get(),
                        'hideRender':o.hide_render,'materials':[m.name for m in o.data.materials]} for o in rows],
            'sourceSaved':False,'exported':False,'colliders':'none'}
    root['addition_report']=json.dumps(report)
    return report
