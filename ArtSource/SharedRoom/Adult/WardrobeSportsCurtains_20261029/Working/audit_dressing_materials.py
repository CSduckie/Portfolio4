"""Independent offline full-source versus actual FBX reimport material semantics.
No Unity calls, source saves, or export modifications.
"""
import bpy,json,hashlib,math
from pathlib import Path
from mathutils import Vector
from mathutils.kdtree import KDTree

P=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/WardrobeSportsCurtains_20261029')
SOURCE=P/'MirrorOfLife_Adult_WardrobeSportsCurtains.blend'
FBX=P/'UnityExport/Models/AdultRoom_Dressing_20261029.fbx'
PLAN=json.loads((P/'UnityExport/Dressing_Patch.json').read_text(encoding='utf-8'))
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
before={str(p):sha(p) for p in (SOURCE,FBX,P/'UnityExport/Dressing_Patch.json')}

def collect(o):
    dg=bpy.context.evaluated_depsgraph_get();e=o.evaluated_get(dg);me=e.to_mesh();me.calc_loop_triangles()
    slots=[m.name if m else None for m in me.materials]
    mats={};points=[e.matrix_world@v.co for v in me.vertices]
    for tri in me.loop_triangles:
        mat=slots[tri.material_index]
        r=mats.setdefault(mat,{'triangles':[],'polygons':[],'area':0.0,'points':[],'triangleCount':0})
        verts=[points[i] for i in tri.vertices]
        area=(verts[1]-verts[0]).cross(verts[2]-verts[0]).length*.5
        r['area']+=area;r['triangles'].append(verts);r['points'].extend(verts);r['triangleCount']+=1
    for poly in me.polygons:mats[slots[poly.material_index]]['polygons'].append([points[i] for i in poly.vertices])
    for r in mats.values():
        r['boundsBlender']={'min':[min(v[i] for v in r['points']) for i in range(3)],'max':[max(v[i] for v in r['points']) for i in range(3)]}
        del r['points']
    e.to_mesh_clear()
    return {'name':o.name,'slots':slots,'used':mats,'unusedSlots':[n for n in slots if n not in mats]}

def shaders():
    result={}
    for m in bpy.data.materials:
        if not m.use_nodes:continue
        p=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
        if not p:continue
        result[m.name]={'baseColor':list(p.inputs['Base Color'].default_value),
                        'roughness':p.inputs['Roughness'].default_value,
                        'metallic':p.inputs['Metallic'].default_value}
    return result

bpy.ops.wm.open_mainfile(filepath=str(SOURCE));bpy.context.scene.frame_set(1);bpy.context.view_layer.update()
source={row['sourceName']:collect(bpy.context.scene.objects[row['sourceName']]) for row in PLAN['objects'] if row['type']=='MESH'}
source_shaders=shaders()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(FBX),use_anim=False)
bpy.context.view_layer.update()

def path(o):return (path(o.parent)+'/' if o.parent else '')+o.name
paths={path(o):o for o in bpy.context.scene.objects}
imported_shaders=shaders();rows=[];failures=[];worst_bound=0;worst_vertex=0;worst_area=0
for row in PLAN['objects']:
    if row['type']!='MESH':continue
    old=source[row['sourceName']];new=collect(paths[row['exportPath']])
    material_rows=[]
    same_names=set(old['used'])==set(new['used'])
    if not same_names:failures.append([row['sourceName'],'Used material names differ'])
    for name,a in old['used'].items():
        if name not in new['used']:continue
        b=new['used'][name]
        berr=max(abs(a['boundsBlender'][k][i]-b['boundsBlender'][k][i]) for k in ('min','max') for i in range(3))
        aerr=abs(a['area']-b['area']);worst_bound=max(worst_bound,berr);worst_area=max(worst_area,aerr)
        # FBX export triangulates the evaluated quads/ngons using its own diagonal
        # choices. Prove each imported triangle belongs to an original polygon
        # of THIS material by intersecting the source polygon memberships of its
        # three world vertices. This allows alternate quad diagonals, not colours.
        flat=[(v,pi) for pi,poly in enumerate(a['polygons']) for v in poly]
        tree=KDTree(len(flat))
        for i,(v,pi) in enumerate(flat):tree.insert(v,i)
        tree.balance();vmax=0;miss=0;covered=set()
        for tri in b['triangles']:
            candidates=None
            for vertex in tri:
                near=tree.find_range(vertex,2e-5)
                if not near:
                    vmax=max(vmax,tree.find(vertex)[2]);candidates=set();break
                vmax=max(vmax,min(q[2] for q in near))
                ids={flat[q[1]][1] for q in near}
                candidates=ids if candidates is None else candidates&ids
            if not candidates:miss+=1
            else:covered.update(candidates)
        missing_source_polygons=len(a['polygons'])-len(covered)
        worst_vertex=max(worst_vertex,vmax)
        passed=(a['triangleCount']==b['triangleCount'] and berr<2e-5 and miss==0 and missing_source_polygons==0)
        if not passed:failures.append([row['sourceName'],name,berr,aerr,miss])
        material_rows.append({'material':name,'sourceTriangleCount':a['triangleCount'],'importedTriangleCount':b['triangleCount'],
                              'sourceAreaSquareMetres':a['area'],'importedAreaSquareMetres':b['area'],
                              'areaRelativeError':aerr/max(a['area'],1e-12),
                              'areaError':aerr,'sourceBoundsBlender':a['boundsBlender'],'importedBoundsBlender':b['boundsBlender'],
                              'sourcePolygonCount':len(a['polygons']),'importedPolygonCount':len(b['polygons']),
                              'maximumBoundsErrorMetres':berr,'maximumPolygonVertexMatchErrorMetres':vmax,
                              'unmatchedImportedMaterialTriangles':miss,'uncoveredSourceMaterialPolygons':missing_source_polygons,'passed':passed})
    rows.append({'sourceName':row['sourceName'],'exportPath':row['exportPath'],
                 'sourceSlots':old['slots'],'importedSlots':new['slots'],
                 'sourceUnusedSlots':old['unusedSlots'],'importedUnusedSlots':new['unusedSlots'],
                 'usedMaterialNamesMatch':same_names,'materials':material_rows})

colors=[]
used=sorted({name for o in source.values() for name in o['used']})
for name in used:
    a=source_shaders[name];b=imported_shaders.get(name)
    err=max(abs(x-y) for x,y in zip(a['baseColor'],b['baseColor'])) if b else float('inf')
    colors.append({'name':name,'source':a,'imported':b,'maximumBaseColorError':err,'baseColorMatches':err<2e-5})
    if err>=2e-5:failures.append([name,'base color mismatch',err])
report={'status':'PASS' if not failures else 'FAIL','scope':'Actual FBX imported into a fresh offline Blender. Every imported material triangle matched to one source polygon of that same material via its three world vertices; every source material polygon covered. Areas reported separately because FBX triangulation can choose different diagonals. No Unity/source/export writes.',
        'meshCount':len(rows),'usedMaterialCount':len(used),'maximumBoundsErrorMetres':worst_bound,
        'maximumPolygonVertexMatchErrorMetres':worst_vertex,'maximumPerMaterialAreaError':worst_area,
        'sourceFilesUnchanged':before=={p:sha(Path(p)) for p in before},'sourceHashes':before,
        'failures':failures,'geometry':rows,'materialColors':colors,
        'integrationRule':'Match material semantics through the actual per-face material assignments. Do not impose Blender slot order or unused slots on Unity renderer arrays.'}
(P/'QA/Dressing_FBX_Material_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:report[k] for k in ('status','meshCount','usedMaterialCount','maximumBoundsErrorMetres','maximumPolygonVertexMatchErrorMetres','maximumPerMaterialAreaError','sourceFilesUnchanged','failures')},ensure_ascii=False))
assert report['status']=='PASS' and report['sourceFilesUnchanged']
