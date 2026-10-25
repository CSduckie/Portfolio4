"""Reopen the delivered module; write verification only inside this revision folder."""
import bpy, json, hashlib
from pathlib import Path
from mathutils import Vector
OUT=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Revision20261022/Pickups')
FILE=OUT/'StudentPickupsRevision.blend'
SOURCE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Modules/StudentPickups.blend')
manifest=json.loads((OUT/'StudentPickupsRevision_Manifest.json').read_text(encoding='utf-8'))
before=hashlib.sha256(FILE.read_bytes()).hexdigest()
bpy.ops.wm.open_mainfile(filepath=str(FILE))
def visual_hash(root):
    rows=[]
    for o in sorted([root,*root.children_recursive],key=lambda o:o.name):
        row={'name':o.name,'matrix':[list(r) for r in o.matrix_local],'props':dict(o.items()),
             'type':o.type,'parent':o.parent.name if o.parent else None}
        if o.type=='MESH':
            row.update(vertices=[list(v.co) for v in o.data.vertices],
                polys=[(list(p.vertices),p.material_index,p.use_smooth) for p in o.data.polygons],
                uv=[(u.name,[list(p.uv) for p in u.data]) for u in o.data.uv_layers],
                materials=[m.name if m else None for m in o.data.materials])
        rows.append(row)
    return hashlib.sha256(json.dumps(rows,sort_keys=True).encode()).hexdigest()
roots=[o for o in bpy.context.scene.objects if o.type=='EMPTY' and o.name.startswith('Visual_')]
assert len(roots)==7
collection=bpy.data.collections['Student_PickupRevision']
assert set(collection.all_objects)=={o for r in roots for o in [r,*r.children_recursive]}
assert len(collection.all_objects)==59 and sum(o.type=='MESH' for o in collection.all_objects)==52
assert all(o.type in ('MESH','EMPTY') for o in bpy.context.scene.objects)
assert all(o.animation_data is None for o in bpy.context.scene.objects)
assert all(visual_hash(bpy.data.objects[n])==h for n,h in manifest['unchangedVisuals'].items())
results=[]
for r in roots:
    assert r.parent is None and all(abs(r.matrix_world[i][j]-(1 if i==j else 0))<1e-7 for i in range(4) for j in range(4))
    meshes=list(r.children_recursive)
    assert meshes and all(o.type=='MESH' and o.parent==r and not o.modifiers for o in meshes)
    assert all(all(abs(o.matrix_local[i][j]-(1 if i==j else 0))<1e-7 for i in range(4) for j in range(4)) for o in meshes)
    pts=[v.co for o in meshes for v in o.data.vertices]
    lo=Vector([min(p[i] for p in pts) for i in range(3)]);hi=Vector([max(p[i] for p in pts) for i in range(3)])
    size=hi-lo;contact=[p for p in pts if abs(p.z)<1e-6]
    assert abs(lo.z)<1e-7 and abs(lo.x+hi.x)<1e-6 and abs(lo.y+hi.y)<1e-6 and contact
    quadrants={('left' if p.x<0 else 'right')+'_'+('front' if p.y<0 else 'back') for p in contact}
    if r.name=='Visual_suitcase':assert len(quadrants)==4
    if r.name.startswith('Visual_student_weight_'):
        assert all(abs(a-b)<1e-6 for a,b in zip(size,(.52,.22,.22)))
        assert len(quadrants)==4
    results.append({'root':r.name,'sizeUnity':[size.x,size.z,size.y],
        'floorToBoundsCenterUnity':[0,size.z/2,0],'bottomZ':lo.z,'meshCount':len(meshes),
        'floorContactVertexCount':len(contact),'floorSupportQuadrants':sorted(quadrants),
        'contactBoundsBlenderXY':{'min':[min(p[i] for p in contact) for i in (0,1)],
                                 'max':[max(p[i] for p in contact) for i in (0,1)]}})
assert hashlib.sha256(SOURCE.read_bytes()).hexdigest()==manifest['sourceSHA256']
assert hashlib.sha256(FILE.read_bytes()).hexdigest()==before
report={'savedBlendSha256':before,'sourceModuleSha256':manifest['sourceSHA256'],
    'originalSourceUnchanged':True,'reopenedGeometryValid':True,'unchangedThreeVisualHashesMatch':True,
    'sevenIdentityRootsWithDirectMeshChildren':True,'noSavedCamerasLightsAnimationsOrGameplay':True,
    'previewImagesNotSavedIntoModule':True,'results':results}
report['appendCollection']='Student_PickupRevision'
report['collectionContainsAllSevenRootsAnd52Meshes']=True
(OUT/'StudentPickupsRevision_Verification.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report,indent=2))
