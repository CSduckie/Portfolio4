"""Paper notebook visual patch. Keep the frozen revision4 room exports intact.

Author in metres, then supply explicit normalized Unity Book-local mesh JSON.
Unity retains its original cube as a renderless projection-shape child.
"""
import bpy, json, sys, hashlib
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
OUT=BASE/'NotebookPatch'
VERIFY=Path('E:/Portfolio4/Documentation/Verification/AdultNotebooks_20261023')
if str(BASE) not in sys.path:sys.path.insert(0,str(BASE))
import adult_common as C

def bake_parts(parts, name):
    bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
    verts=[];faces=[];indices=[];materials=[]
    for o in parts:
        e=o.evaluated_get(dg);m=e.to_mesh();start=len(verts)
        verts.extend(tuple(e.matrix_world@v.co) for v in m.vertices)
        for p in m.polygons:
            faces.append(tuple(start+i for i in p.vertices))
            # Evaluated mesh material references may be depsgraph-owned copies.
            # Link the persistent source ID before freeing evaluated geometry.
            mat=o.data.materials[p.material_index]
            if mat not in materials:materials.append(mat)
            indices.append(materials.index(mat))
        e.to_mesh_clear()
    mesh=bpy.data.meshes.new(name+'_Mesh');mesh.from_pydata(verts,[],faces);mesh.update()
    for mat in materials:mesh.materials.append(mat)
    for p,i in zip(mesh.polygons,indices):p.material_index=i;p.use_smooth=False
    return mesh

def make_notebook(kind):
    existing=set(bpy.context.scene.objects)
    prefix='NotebookBuild_'+kind
    cover=bpy.data.materials['ADULT_ProjectionBook_'+kind]
    # Base is the original visual bottom (-.042), not the original centre.
    for name,z in [('Bottom',-.0405),('Top',-.0165)]:
        C.box(prefix+'_Cover_'+name,(0,0,z),(.525,.385,.003),cover,bevel=.001)
    C.box(prefix+'_Pages',(.004,0,-.0285),(.507,.369,.021),'Paper',bevel=.0007)
    C.box(prefix+'_Spine',(-.2565,0,-.0285),(.012,.385,.027),'Walnut',bevel=.0008)
    C.box(prefix+'_BindingFold',(-.244,0,-.0147),(.002,.376,.0005),'Walnut',bevel=.0001)
    for i in range(7):
        z=-.036+i*.0025
        C.box(prefix+'_FrontPageRule_'+str(i),(.004,-.1846,z),(.498,.0005,.00045),'PaperEdge',bevel=0)
        C.box(prefix+'_SidePageRule_'+str(i),(.2576,0,z),(.0005,.365,.00045),'PaperEdge',bevel=0)
    # Small cream title panel and restrained print; all details stay in the
    # old cube envelope so the separate old projection shape remains exact.
    C.box(prefix+'_TitlePanel',(.028,.045,-.0146),(.214,.104,.0006),'Paper',bevel=.0002)
    C.text(prefix+'_Title','笔记本',(.028,.056,-.0142),.030,'Ink',rot=(0,0,0))
    C.text(prefix+'_Subtitle','NOTEBOOK',(.028,.021,-.0142),.0105,'Ink',rot=(0,0,0))
    for i in range(2):
        C.box(prefix+'_NameRule_'+str(i),(.016,-.038-i*.018,-.0145),(.164,.001,.0005),'Walnut',bevel=0)
    C.box(prefix+'_ElasticTop',(.187,0,-.0145),(.013,.382,.001),'Navy',bevel=.0002)
    C.box(prefix+'_ElasticFront',(.187,-.1905,-.0285),(.013,.002,.027),'Navy',bevel=.0002)
    C.box(prefix+'_ElasticBack',(.187,.1905,-.0285),(.013,.002,.027),'Navy',bevel=.0002)
    parts=[o for o in bpy.context.scene.objects if o not in existing]
    assert all(o.type=='MESH' for o in parts)
    mesh=bake_parts(parts,'Adult_Notebook_'+kind)
    for o in parts:bpy.data.objects.remove(o,do_unlink=True)
    old=bpy.context.scene.objects['Preview_ProjectionBook_'+kind]
    old.data=mesh
    old['unity_material_only']=False;old['notebook_visual_patch']='paper-notebooks-v1'
    return old

def write_unity_mesh(o,kind):
    # Unity Book localScale=(.525,.084,.385). Parent already carries the
    # Islands -.222 offset. Swap Blender Y/Z, normalize, then reverse winding.
    to_unity=Matrix(((1/.525,0,0),(0,0,1/.084),(0,1/.385,0)))
    normal_xform=to_unity.inverted().transposed()
    mesh=o.data;mesh.calc_loop_triangles()
    vertices=[];normals=[];uv=[];submeshes=[[] for m in mesh.materials]
    for tri in mesh.loop_triangles:
        poly=mesh.polygons[tri.polygon_index]
        for index in (tri.vertices[0],tri.vertices[2],tri.vertices[1]):
            co=to_unity@mesh.vertices[index].co
            assert all(-.50001<=v<=.50001 for v in co),tuple(co)
            co=Vector(tuple(max(-.5,min(.5,float(v))) for v in co))
            n=(normal_xform@poly.normal).normalized()
            submeshes[poly.material_index].append(len(vertices))
            vertices.append(list(co));normals.append(list(n));uv.append([co.x+.5,co.z+.5])
    lo=[min(v[i] for v in vertices) for i in range(3)];hi=[max(v[i] for v in vertices) for i in range(3)]
    assert all(v>=-.50001 for v in lo) and all(v<=.50001 for v in hi),(lo,hi)
    assert abs(lo[1]+.5)<1e-5
    data={'schema':'NormalizedUnityNotebookMesh1','name':'Adult_Notebook_'+kind,
      'space':'original Book local Unity XYZ; do not apply FBX conversion or additional scaling',
      'vertices':vertices,'normals':normals,'uv':uv,
      'submeshes':[{'materialName':mesh.materials[i].name,'triangles':indices} for i,indices in enumerate(submeshes)],
      'bounds':{'min':lo,'max':hi},'expectedBookLocalScale':[.525,.084,.385],
      'expectedBookLocalPosition':[0,0,0] if kind=='Climb' else [-.222,0,0],
      'projectionProxy':{'name':'ProjectionShape','mesh':'original Book Cube mesh resource',
         'parent':'original Book','position':[0,0,0],'rotationEuler':[0,0,0],'scale':[1,1,1],
         'active':True,'renderer':False,'collider':False},
      'preserveRootColliderAndGameplay':True}
    path=OUT/(kind+'_Mesh.json');path.write_text(json.dumps(data,ensure_ascii=False,separators=(',',':')),encoding='utf8')
    return {'kind':kind,'meshFile':path.name,'materialNames':[m.name for m in mesh.materials],
      'vertices':len(vertices),'triangles':len(vertices)//3,'normalizedBoundsUnity':data['bounds'],
      'rootPath':'_Room3D/BookProjector_'+kind,'bookPath':'_Room3D/BookProjector_'+kind+'/Book'}

def main():
    s=bpy.context.scene
    assert s.name=='MOL_AdultOffice' and s.get('adult_room_version')==4
    assert not s.get('adult_notebook_patch'),'Patch already authored'
    s.frame_set(1);bpy.context.view_layer.update();OUT.mkdir(exist_ok=True);VERIFY.mkdir(exist_ok=True)
    items=[]
    for kind in ['Climb','Islands']:
        print('Authoring notebook',kind,flush=True)
        items.append(make_notebook(kind))
        bpy.context.view_layer.update()
    bpy.context.view_layer.update()
    export={'__name__':'notebook_export_helpers'}
    exec(compile((BASE/'06_export_room.py').read_text(encoding='utf8'),'export_helpers','exec'),export)
    Scratch=export['Scratch'];entries=[]
    for o,kind in zip(items,['Climb','Islands']):
        entry=write_unity_mesh(o,kind)
        scratch=Scratch(s)
        try:
            asset=scratch.empty('AssetRoot');scratch.clone(o,asset,Matrix.Identity(4),'Notebook')
            scratch.export(OUT/('Notebook_'+kind+'.fbx'),False)
        finally:scratch.close()
        entry['previewFbx']='Notebook_'+kind+'.fbx'
        entry['worldBoundsUnity']=export['bounds']([o])
        entries.append(entry)
    materials={m for o in items for m in o.data.materials}
    (OUT/'Materials.json').write_text(json.dumps({'materials':[export['material_record'](m) for m in sorted(materials,key=lambda x:x.name)]},ensure_ascii=False,indent=2),encoding='utf8')
    manifest={'patchVersion':1,'baseRoomRevision':4,'patchId':'paper-notebooks-v1','targetScene':'Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity',
      'authoritativeMeshFormat':'Climb_Mesh.json and Islands_Mesh.json are already normalized Unity Book-local XYZ. FBX files are metre-scale authoring/preview references only.',
      'entries':entries,'tableLamp':'preserved','sourceBlend':str(BASE/'MirrorOfLife_AdultOffice.blend'),
      'frozenRoomExportPolicy':'Do not replace revision4 room exports; apply only original two Book visual mesh/material exceptions and add renderless original-cube projection proxies.',
      'integration':'Keep original Book objects, MeshFilter/MeshRenderer identities, Book local TRS, functional roots/homePosition, colliders and scripts. Build readable Mesh assets from JSON. Preserve old Cube resource in exactly one active Book/ProjectionShape MeshFilter-only child per notebook. No Renderer/Collider/scripts on proxy. No Runtime or 2D edits.'}
    (OUT/'Notebook_Manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf8')
    s['adult_notebook_patch']='paper-notebooks-v1';s['adult_notebook_manifest']=str(OUT/'Notebook_Manifest.json')
    s.objects['Room_Roof_Optional'].hide_set(True);s.camera=s.objects['Preview_Reading']
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_AdultOffice.blend'))
    print(json.dumps({'patch':manifest['patchId'],'entries':entries,'materials':len(materials)},ensure_ascii=False))

if __name__=='__main__':main()
