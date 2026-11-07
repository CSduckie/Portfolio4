"""Offline donor extraction only; write JSON, never save the source blend."""
import bpy,json,hashlib
from pathlib import Path

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom')
OUT=BASE/'Curtains_20261029'
SOURCE=BASE/'Childhood/MirrorOfLife_ChildhoodRoom.blend'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
old=sha(SOURCE)
bpy.ops.wm.open_mainfile(filepath=str(SOURCE))
s=bpy.context.scene;s.frame_set(1);bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
objs=[o for o in s.objects if 'curtain' in o.name.lower() and o.type=='MESH']
assert len(objs)==5

def bounds(obj):
    e=obj.evaluated_get(dg);me=e.to_mesh();ps=[e.matrix_world@v.co for v in me.vertices];e.to_mesh_clear()
    return {'min':[min(p[i] for p in ps) for i in range(3)],'max':[max(p[i] for p in ps) for i in range(3)]}

def material(m):
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    keys=('Base Color','Metallic','Roughness','Alpha','IOR','Transmission Weight','Emission Color','Emission Strength')
    values={}
    for k in keys:
        if k not in p.inputs:continue
        v=p.inputs[k].default_value
        values[k]=list(v) if hasattr(v,'__len__') else float(v)
    assert not any(n.type=='TEX_IMAGE' for n in m.node_tree.nodes),'Donor unexpectedly textured'
    return {'name':m.name,'diffuseColor':list(m.diffuse_color),'principled':values,'useBackfaceCulling':m.use_backface_culling}

rows=[];mats={}
for o in sorted(objs,key=lambda o:o.name):
    e=o.evaluated_get(dg);me=e.to_mesh()
    names=[m.name for m in me.materials]
    for m in me.materials:mats[m.name]=material(m)
    rows.append({'sourceName':o.name,'worldMatrixBlender':[list(r) for r in e.matrix_world],
                 'vertices':[list(v.co) for v in me.vertices],
                 'faces':[list(p.vertices) for p in me.polygons],
                 'materialIndices':[p.material_index for p in me.polygons],
                 'smooth':[p.use_smooth for p in me.polygons],
                 'uvLayers':{uv.name:[list(x.uv) for x in uv.data] for uv in me.uv_layers},
                 'materialSlots':names,'boundsBlender':bounds(o)})
    e.to_mesh_clear()
report={'schemaVersion':1,'donorSource':str(SOURCE),'donorSourceSHA256':old,
        'coordinateNote':'Measured evaluated-local mesh plus actual canonical Blender world matrix. Unity world=(x,z,y).',
        'windowSourceName':'Window_Glass_Closed','windowBoundsBlender':bounds(s.objects['Window_Glass_Closed']),
        'objects':rows,'materials':mats,'donorUnchanged':old==sha(SOURCE)}
(OUT/'Curtain_Donor_Cache.json').write_text(json.dumps(report,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
assert report['donorUnchanged']
print('DONOR_CACHE',len(rows),'objects',len(mats),'materials')
