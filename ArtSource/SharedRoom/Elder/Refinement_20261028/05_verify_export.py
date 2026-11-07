"""Fresh Blender import of delivered FBX, independent from source scene state."""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/Refinement_20261028');OUT=BASE/'UnityExport'
layout=json.loads((OUT/'Room_Layout.json').read_text(encoding='utf-8'))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(OUT/'Models/ElderRoom_Static.fbx'),use_custom_props=True)
s=bpy.context.scene;bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
errors=[];maxerr=0;roots=[o for o in s.objects if o.parent is None]
if len(roots)!=1 or roots[0].name!='AssetRoot':errors.append(['rootNames',[o.name for o in roots]])
if len(s.objects)!=len(layout['objects'])+1:errors.append(['nodeCount',len(s.objects),len(layout['objects'])+1])
def path(o):return path(o.parent)+'/'+o.name if o.parent else o.name
for r in layout['objects']:
    o=s.objects.get(r['exportName'])
    if o is None:errors.append(['missing',r['sourceName'],r['exportName']]);continue
    if path(o)!=r['exportPath']:errors.append(['hierarchy',r['sourceName'],path(o),r['exportPath']])
    if o.type!=r['type']:errors.append(['type',o.name,o.type,r['type']])
    if o.type!='MESH':continue
    e=o.evaluated_get(dg);m=e.to_mesh();pts=[e.matrix_world@v.co for v in m.vertices];e.to_mesh_clear()
    lo=[min(p[i] for p in pts) for i in (0,2,1)];hi=[max(p[i] for p in pts) for i in (0,2,1)]
    err=max(abs(a-r['boundsUnity'][key][axis]) for key,vals in [('minimumUnity',lo),('maximumUnity',hi)] for axis,a in zip(('x','y','z'),vals));maxerr=max(maxerr,err)
    if err>.0001:errors.append(['bounds',r['sourceName'],err])
    if str(o.get('unity_collider','none'))!=r['collider']:errors.append(['colliderTag',r['sourceName']])
    if any(m is None for m in o.data.materials) or not o.data.materials:errors.append(['material',o.name])
check={'passed':not errors,'importedNodesIncludingAssetRoot':len(s.objects),'expectedSourceNodesExcludingAssetRoot':len(layout['objects']),
       'meshes':sum(o.type=='MESH' for o in s.objects),'maxWorldBoundsErrorMetres':maxerr,'sourceNameHierarchyAndColliderTagsChecked':True,
       'errors':errors,'fbxSHA256':hashlib.sha256((OUT/'Models/ElderRoom_Static.fbx').read_bytes()).hexdigest(),
       'scope':'Fresh Blender FBX import; Unity import/runtime still requires coordinator.'}
(BASE/'QA/FBX_Import_QA.json').write_text(json.dumps(check,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(check));assert check['passed']
