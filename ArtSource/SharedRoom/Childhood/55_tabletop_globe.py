"""Adapt the project's existing POLYGON Town globe as a tabletop decoration."""
import bpy,json,math
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
OUT=BASE/'UnityGlobe'
REPORT=Path('E:/Portfolio4/Documentation/Verification/ChildhoodFurnitureGlobe_20261021')
NAME='Child_Globe_Root'

def bounds(root):
    p=[o.matrix_world@v.co for o in [root,*root.children_recursive] if o.type=='MESH' for v in o.data.vertices]
    lo=Vector([min(q[i] for q in p) for i in range(3)]);hi=Vector([max(q[i] for q in p) for i in range(3)])
    return {'min':list(lo),'max':list(hi),'size':list(hi-lo)}

def run():
    s=bpy.context.scene
    assert NAME not in s.objects
    obj=s.objects['SM_Prop_Globe_01']
    assert obj.type=='MESH' and len(obj.data.vertices)>0
    # Normalize evaluated world axes after the importer's axis conversion.
    bpy.context.view_layer.update()
    original_matrix=obj.matrix_world.copy()
    pts=[original_matrix@v.co for v in obj.data.vertices]
    lo=Vector([min(v[i] for v in pts) for i in range(3)]);hi=Vector([max(v[i] for v in pts) for i in range(3)])
    assert hi.z-lo.z>hi.x-lo.x and hi.z-lo.z>hi.y-lo.y
    factor=.45/(hi.z-lo.z)
    origin=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
    for v in obj.data.vertices:v.co=(original_matrix@v.co-origin)*factor
    obj.matrix_world=Matrix.Identity(4)
    obj.name='Child_Globe_AtlasMesh';obj.data.name='Child_Globe_AtlasMesh_Data'
    col=bpy.data.collections.new('36_Childhood_Globe');s.collection.children.link(col)
    for old in list(obj.users_collection):old.objects.unlink(obj)
    col.objects.link(obj)
    root=bpy.data.objects.new(NAME,None);col.objects.link(root)
    root.parent=s.objects['MOL_SharedRoom_Root'];obj.parent=root
    top=bounds(s.objects['Child_GameCabinet_Root'])['max'][2]
    root.location=(-4.44,-2.86,top+.001)
    root.rotation_euler.z=math.radians(-90)
    root['unity_additive_export']=True
    root['source_asset']='Assets/Synty/PolygonTown/Models/Props/SM_Prop_Globe_01.fbx'
    root['source_license']='Existing project POLYGON Town Pack, Synty; user project license.'
    material=bpy.data.materials.new('CHADD_Globe_Atlas')
    material.use_nodes=True
    nodes=material.node_tree.nodes
    bsdf=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value=.78
    tex=nodes.new('ShaderNodeTexImage')
    tex.image=bpy.data.images.load('E:/Portfolio4/Assets/Synty/PolygonTown/Textures/Alts/PolygonTown_01_A.png',check_existing=True)
    material.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color'])
    obj.data.materials.clear();obj.data.materials.append(material)
    for face in obj.data.polygons:face.material_index=0
    bpy.context.view_layer.update()
    b=bounds(root);plant=bounds(s.objects['Child_PottedGrass_Root']);cab=bounds(s.objects['Child_GameCabinet_Root'])
    assert abs(b['size'][2]-.45)<1e-5
    assert b['min'][1]-plant['max'][1]>.08
    for i in (0,1):assert cab['min'][i]+.03<b['min'][i] and b['max'][i]<cab['max'][i]-.03
    obj.data.calc_loop_triangles()
    rec=dict(success=True,sourceRoot=NAME,worldBoundsBlender=b,plantGap=b['min'][1]-plant['max'][1],cabinetBoundsBlender=cab,meshCount=1,objectCount=2,triangleCount=len(obj.data.loop_triangles),sourceAsset=root['source_asset'],sourceLicense=root['source_license'],atlas='Assets/Synty/PolygonTown/Textures/Alts/PolygonTown_01_A.png',animated=False)
    REPORT.mkdir(parents=True,exist_ok=True)
    (REPORT/'Globe_Source.json').write_text(json.dumps(rec,indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
    return rec

def export():
    h={'__name__':'globe_export_helpers'}
    exec(compile((BASE/'39_additions_export.py').read_text(encoding='utf-8'),'globe_export_helpers','exec'),h)
    h['H']['HELPERS']['enum_check']()
    scene=bpy.context.scene;root=scene.objects[NAME]
    world=root.matrix_world.copy();inverse=world.inverted();objects=h['trees']([root])
    layer=bpy.context.window.view_layer;scratch=None
    names=set(o.name for o in scene.objects);actions=set(a.name for a in bpy.data.actions)
    (OUT/'Models').mkdir(parents=True,exist_ok=True)
    try:
        expected=h['local_bounds'](objects,inverse)
        scratch=h['Scratch'](scene);frame=scratch.empty('AssetRoot');copies={}
        for obj in sorted(objects,key=lambda o:(h['depth'](o),o.name)):
            parent=copies.get(obj.parent,frame)
            copies[obj]=scratch.clone(obj,parent,obj.matrix_local.copy() if obj.parent in copies else inverse@obj.matrix_world)
        scratch.export(OUT/'Models/Globe.fbx',False)
        rec=dict(id='Globe',sourceRoot=NAME,model='Models/Globe.fbx',animated=False,**h['H']['unity_transform'](world),expectedBounds=expected,meshCount=1,materials=[h['material_record'](scene.objects['Child_Globe_AtlasMesh'].data.materials[0])])
        (OUT/'Globe_Manifest.json').write_text(json.dumps(rec,indent=2),encoding='utf-8')
    finally:
        if scratch:scratch.close()
        bpy.context.window.scene=scene;bpy.context.window.view_layer=layer;bpy.context.view_layer.update()
    assert names==set(o.name for o in scene.objects) and actions==set(a.name for a in bpy.data.actions)
    return rec
