"""Idempotent module-only resize. Run in background Blender, never the live source.

The generator applies the same final 1.44 scale to its fresh .25/.28 m geometry.
This migration preserves the existing four non-weight visuals byte-for-byte at
the serialized geometry/material-state level, rather than rebuilding them.
"""
import bpy, hashlib, json
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Modules')
VERIFY=Path('E:/Portfolio4/Documentation/Verification/ChildToStudent_20261022/StudentPickups')
MODULE=BASE/'StudentPickups.blend'
BASELINE=VERIFY/'StudentPickups_BeforeWeightResize.blend'
PROTECTED=[Path('E:/Portfolio4/ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend'),
           Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend')]
WEIGHTS=['Visual_student_weight_'+str(i) for i in (1,2,3)]
OTHER=['Visual_'+n for n in ('game_console','lighter','baseball_bat','suitcase')]

def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def close(a,b):return all(abs(x-y)<1e-5 for x,y in zip(a,b))
def bounds(root):
    points=[o.matrix_local@v.co for o in root.children_recursive if o.type=='MESH' for v in o.data.vertices]
    return (Vector([min(p[i] for p in points) for i in range(3)]),
            Vector([max(p[i] for p in points) for i in range(3)]))
def visual_hash(root):
    records=[]
    for o in sorted([root,*root.children_recursive],key=lambda o:o.name):
        row={'name':o.name,'type':o.type,'matrix':[list(v) for v in o.matrix_local],
             'props':dict(o.items()),'parent':o.parent.name if o.parent else None,
             'hide':[o.hide_viewport,o.hide_render]}
        if o.type=='MESH':
            row.update(vertices=[list(v.co) for v in o.data.vertices],
                       edges=[list(e.vertices) for e in o.data.edges],
                       polys=[(list(p.vertices),p.material_index,p.use_smooth) for p in o.data.polygons],
                       uv=[(uv.name,[list(v.uv) for v in uv.data]) for uv in o.data.uv_layers],
                       materials=[m.name if m else None for m in o.data.materials])
        records.append(row)
    return hashlib.sha256(json.dumps(records,sort_keys=True).encode()).hexdigest()
def material_hash():
    rows=[]
    # Unused library materials may be purged by Blender on save; check all materials
    # actually assigned to these seven visuals, which are the portable asset content.
    used={m for name in WEIGHTS+OTHER for o in bpy.data.objects[name].children_recursive
          if o.type=='MESH' for m in o.data.materials if m}
    for m in sorted(used,key=lambda m:m.name):
        p=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None) if m.use_nodes else None
        rows.append({'name':m.name,'diffuse':list(m.diffuse_color),'metallic':m.metallic,'roughness':m.roughness,
                     'baseColor':list(p.inputs['Base Color'].default_value) if p else None,
                     'nodeRoughness':p.inputs['Roughness'].default_value if p else None,
                     'nodeMetallic':p.inputs['Metallic'].default_value if p else None})
    return hashlib.sha256(json.dumps(rows,sort_keys=True).encode()).hexdigest()

protected_before={str(p):digest(p) for p in PROTECTED}
baseline_other=None;baseline_materials=None
if BASELINE.exists():
    bpy.ops.wm.open_mainfile(filepath=str(BASELINE))
    baseline_other={name:visual_hash(bpy.data.objects[name]) for name in OTHER}
    baseline_materials=material_hash()
bpy.ops.wm.open_mainfile(filepath=str(MODULE))
other_before={name:visual_hash(bpy.data.objects[name]) for name in OTHER}
materials_before=material_hash()
assert baseline_other is None or baseline_other==other_before
assert baseline_materials is None or baseline_materials==materials_before
manifest=json.loads((BASE/'StudentPickups_Manifest.json').read_text(encoding='utf-8'))
manifest_rows={r['root']:r for r in manifest['modules']}
changes=[]
for name in WEIGHTS:
    root=bpy.data.objects[name]
    assert root.parent is None and all(abs(root.matrix_world[i][j]-(1 if i==j else 0))<1e-7 for i in range(4) for j in range(4))
    meshes=[o for o in root.children_recursive if o.type=='MESH']
    assert len(meshes)==1 and meshes[0].parent==root and not meshes[0].modifiers
    assert all(abs(meshes[0].matrix_local[i][j]-(1 if i==j else 0))<1e-7 for i in range(4) for j in range(4))
    lo,hi=bounds(root);before_size=list(hi-lo)
    assert close(lo,(-before_size[0]/2,-before_size[1]/2,0)),(name,lo,hi)
    if close(before_size,(.25,.25,.28)):
        meshes[0].data.transform(Matrix.Scale(1.44,4));meshes[0].data.update();action='baked_1.44'
    else:
        assert close(before_size,(.36,.36,.4032)),(name,before_size)
        action='already_target_size'
    root['final_baked_geometry_scale']=1.44
    lo,hi=bounds(root);size=hi-lo
    assert close(size,(.36,.36,.4032)) and abs(lo.z)<1e-7
    row=manifest_rows[name]
    row['boundsBlender']={'min':list(lo),'max':list(hi),'size':list(size)}
    row['sizeUnity']=[size.x,size.z,size.y]
    row['suggestedColliderCenterUnity']=[0,size.z/2,0]
    row['finalBakedGeometryScale']=1.44
    changes.append({'root':name,'action':action,'beforeSizeBlender':before_size,
                    'afterSizeUnity':row['sizeUnity'],'bottomZ':lo.z,'rootScale':list(root.scale)})
for name in OTHER:manifest_rows[name]['finalBakedGeometryScale']=1.0
manifest['weightFinalBakedScale']=1.44
other_after={name:visual_hash(bpy.data.objects[name]) for name in OTHER}
assert other_before==other_after and material_hash()==materials_before
bpy.context.view_layer.update()
if any(row['action']=='baked_1.44' for row in changes):
    bpy.ops.wm.save_as_mainfile(filepath=str(MODULE))
# Reopen the saved asset and check that persisted data preserves all four other items.
bpy.ops.wm.open_mainfile(filepath=str(MODULE))
assert other_before=={name:visual_hash(bpy.data.objects[name]) for name in OTHER}
assert material_hash()==materials_before
for name in WEIGHTS:
    lo,hi=bounds(bpy.data.objects[name]);assert close(hi-lo,(.36,.36,.4032)) and abs(lo.z)<1e-7
protected_after={str(p):digest(p) for p in PROTECTED}
assert protected_before==protected_after,'A protected source unexpectedly changed during the operation'
(BASE/'StudentPickups_Manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
(VERIFY/'Source_And_Dimensions.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
report={'module':str(MODULE),'changes':changes,'otherVisualHashesBefore':other_before,
        'otherVisualHashesAfter':other_after,'otherFourUnchanged':True,'allAssignedMaterialsUnchanged':True,
        'comparedWithOriginalBaseline':baseline_other is not None,'baseline':str(BASELINE),
        'protectedSourcesUnchanged':True,'protectedSourcesSHA256':protected_after,
        'savedAndReopened':True,'unityAssetsTouched':False,'liveBlenderTouched':False}
(VERIFY/'Weight_Resize_1p44.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False,indent=2))
