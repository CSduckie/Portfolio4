"""Restore original .25 x .28 x .25 m weights from the verified module backup.

File/background-only. Checks the other four visuals before restoring the byte-exact
original blend; never touches the main Student source, Unity Assets, or live tools.
"""
import bpy, hashlib, json, shutil
from pathlib import Path
from mathutils import Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Modules')
VERIFY=Path('E:/Portfolio4/Documentation/Verification/ChildToStudent_20261022/StudentPickups')
MODULE=BASE/'StudentPickups.blend'
BACKUP=VERIFY/'StudentPickups_BeforeWeightResize.blend'
PROTECTED=[Path('E:/Portfolio4/ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend'),
           Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend')]
OTHER=['Visual_'+n for n in ('game_console','lighter','baseball_bat','suitcase')]
WEIGHTS=['Visual_student_weight_'+str(i) for i in (1,2,3)]

def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def visual_hash(root):
    data=[]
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
        data.append(row)
    return hashlib.sha256(json.dumps(data,sort_keys=True).encode()).hexdigest()
def materials_hash():
    used={m for name in OTHER+WEIGHTS for o in bpy.data.objects[name].children_recursive
          if o.type=='MESH' for m in o.data.materials if m}
    rows=[]
    for m in sorted(used,key=lambda m:m.name):
        p=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None) if m.use_nodes else None
        rows.append({'name':m.name,'diffuse':list(m.diffuse_color),'metallic':m.metallic,'roughness':m.roughness,
                     'baseColor':list(p.inputs['Base Color'].default_value) if p else None,
                     'nodeRoughness':p.inputs['Roughness'].default_value if p else None,
                     'nodeMetallic':p.inputs['Metallic'].default_value if p else None})
    return hashlib.sha256(json.dumps(rows,sort_keys=True).encode()).hexdigest()
def bounds(root):
    pts=[o.matrix_local@v.co for o in root.children_recursive if o.type=='MESH' for v in o.data.vertices]
    return (Vector([min(p[i] for p in pts) for i in range(3)]),
            Vector([max(p[i] for p in pts) for i in range(3)]))

protected_before={str(p):digest(p) for p in PROTECTED}
bpy.ops.wm.open_mainfile(filepath=str(MODULE))
other_before={name:visual_hash(bpy.data.objects[name]) for name in OTHER}
materials_before=materials_hash()
bpy.ops.wm.open_mainfile(filepath=str(BACKUP))
assert other_before=={name:visual_hash(bpy.data.objects[name]) for name in OTHER},'Non-weight visuals differ from original backup'
assert materials_before==materials_hash(),'Assigned materials differ from original backup'
original_weight_hashes={name:visual_hash(bpy.data.objects[name]) for name in WEIGHTS}
for name in WEIGHTS:
    lo,hi=bounds(bpy.data.objects[name]);assert all(abs(a-b)<1e-6 for a,b in zip(hi-lo,(.25,.25,.28)))
# Restore the exact original file, without save-time float rounding or orphan removal.
shutil.copy2(BACKUP,MODULE)
assert digest(MODULE)==digest(BACKUP)
bpy.ops.wm.open_mainfile(filepath=str(MODULE))
assert other_before=={name:visual_hash(bpy.data.objects[name]) for name in OTHER}
assert materials_before==materials_hash()
assert original_weight_hashes=={name:visual_hash(bpy.data.objects[name]) for name in WEIGHTS}
manifest=json.loads((BASE/'StudentPickups_Manifest.json').read_text(encoding='utf-8'))
manifest.pop('weightFinalBakedScale',None)
changed=[]
for row in manifest['modules']:
    row.pop('finalBakedGeometryScale',None)
    if row['root'] not in WEIGHTS:continue
    root=bpy.data.objects[row['root']];lo,hi=bounds(root);size=hi-lo
    assert abs(lo.z)<1e-7 and list(root.scale)==[1,1,1] and root.location.length<1e-7
    row['boundsBlender']={'min':list(lo),'max':list(hi),'size':list(size)}
    row['sizeUnity']=[size.x,size.z,size.y]
    row['suggestedColliderCenterUnity']=[0,size.z/2,0]
    changed.append({'root':root.name,'sizeUnity':row['sizeUnity'],
                    'colliderCenterUnity':row['suggestedColliderCenterUnity'],'bottomZ':lo.z,'rootScale':list(root.scale)})
for path in [BASE/'StudentPickups_Manifest.json',VERIFY/'Source_And_Dimensions.json']:
    path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
protected_after={str(p):digest(p) for p in PROTECTED}
assert protected_before==protected_after
report={'choice':'Restore original weight visual geometry; use Level02 existing pushLowBlocksBeforeStep',
        'reason':'The enlarged 0.36 m resting dimension exceeds the existing low-block fallback threshold of 0.30 m, '
                 'so enlarging did not fix stepping over. Preserve original .25/.28/.25 geometry and shared motor thresholds.',
        'module':str(MODULE),'restoredFrom':str(BACKUP),'byteExactBackupSHA256':digest(MODULE),
        'weights':changed,'otherFourUnchanged':True,'allAssignedMaterialsUnchanged':True,
        'weightGeometryExactlyMatchesOriginal':True,'otherVisualHashes':other_before,
        'protectedSourcesUnchanged':True,'protectedSourcesSHA256':protected_after,
        'liveBlenderTouched':False,'unityAssetsTouched':False,'sharedGameplayScriptsTouched':False}
(VERIFY/'Weight_Restore_Original.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False,indent=2))
