"""Mirror of Life shared room. Run individual stages through Blender MCP.
Original Synty assets remain in their existing project locations.
"""
import bpy, math, random, json, os
from mathutils import Vector

OUT = 'E:/Portfolio4/ArtSource/SharedRoom'
PROPS = 'E:/Portfolio4/Assets/Synty/PolygonTown/Models/Props/'
os.makedirs(OUT, exist_ok=True)

def enum_set(owner, prop, value):
    allowed = [i.identifier for i in owner.bl_rna.properties[prop].enum_items]
    if value not in allowed:
        raise ValueError((prop, value, allowed))
    setattr(owner, prop, value)

def collection(name):
    c = bpy.data.collections.new(name)
    scene.collection.children.link(c)
    return c

def move_to(obj, col):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    col.objects.link(obj)
    return obj

def material(name, rgb, rough=.6, metal=0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.diffuse_color = (*rgb,1)
    p = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    p.inputs[0].default_value = (*rgb,1)
    p.inputs[1].default_value = metal
    p.inputs[2].default_value = rough
    return m

def cube(name, loc, size, mat, col, bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o=bpy.context.object; o.name=name; o.dimensions=size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    move_to(o,col)
    if mat: o.data.materials.append(mat)
    if bevel:
        mod=o.modifiers.new('Low-poly edge bevel','BEVEL'); mod.width=bevel; mod.segments=1
    o.parent=root
    return o

def mesh(name, verts, faces, mat, col):
    m=bpy.data.meshes.new(name+'_Mesh');m.from_pydata(verts,[],faces);m.update()
    o=bpy.data.objects.new(name,m);col.objects.link(o);o.parent=root
    if mat:o.data.materials.append(mat)
    return o

def cylinder(name, loc, radius, depth, mat, col, vertices=12):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=loc)
    o=bpy.context.object;o.name=name;move_to(o,col);o.parent=root
    if mat:o.data.materials.append(mat)
    return o

def rod(name, a, b, radius, mat, col):
    a=Vector(a);b=Vector(b);o=cylinder(name,(a+b)/2,radius,(b-a).length,mat,col,8)
    o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler()
    return o

def asset(filename,name,loc,dimension=None,axis=2,rotation=0,col=None):
    before=set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=PROPS+filename+'.fbx',use_image_search=False)
    imported=set(bpy.data.objects)-before
    parts=[o for o in imported if o.type=='MESH']
    for o in bpy.context.selected_objects:o.select_set(False)
    for o in parts:o.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    if len(parts)>1:bpy.ops.object.join()
    o=bpy.context.object
    o.parent=None
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    lo=Vector([min(v.co[i] for v in o.data.vertices) for i in range(3)])
    hi=Vector([max(v.co[i] for v in o.data.vertices) for i in range(3)])
    center=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
    for v in o.data.vertices:v.co-=center
    ratio=dimension/(hi[axis]-lo[axis]) if dimension else 1.0
    for v in o.data.vertices:v.co*=ratio
    o.data.materials.clear();o.data.materials.append(atlas)
    for p in o.data.polygons:p.material_index=0
    o.location=loc;o.rotation_euler.z=math.radians(rotation);o.name=name
    move_to(o,col or decor);o.parent=root
    o['source_asset']=PROPS+filename+'.fbx';o['asset_owner']='Synty Studios / existing PolygonTown project package'
    for leftover in imported:
        try:
            if leftover!=o and leftover.name in bpy.data.objects and leftover.type!='MESH':bpy.data.objects.remove(leftover,do_unlink=True)
        except ReferenceError:pass
    bpy.context.view_layer.update()
    print(name,tuple(round(x,3) for x in o.dimensions))
    return o

def aim(o,target):o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()

def setup():
    global scene,root,arch,close,mirror,sleep,work,storage,decor,lights,cameras,M,atlas
    scene=bpy.data.scenes.new('MOL_SharedRoom')
    bpy.context.window.scene=scene
    root=bpy.data.objects.new('MOL_SharedRoom_Root',None);scene.collection.objects.link(root)
    root['room_footprint']='28 x 26 Unity-scale units';root['mirror_front']='Blender -Y';root['layout_version']='Approved common room, 2026-10-20'
    root['interaction_clearance']='x [-5,5], y [-6,0], except mirror base'
    arch=collection('01_Architecture');close=collection('02_Closure_Front_Right_Ceiling')
    mirror=collection('03_CentralMirror');sleep=collection('04_SleepArea');work=collection('05_WorkAndProps')
    storage=collection('06_StorageReading');decor=collection('07_Decor');lights=collection('90_Lighting');cameras=collection('99_Cameras')
    enum_set(scene.unit_settings,'system','METRIC');scene.unit_settings.scale_length=1
    M={
        'plaster':material('MOL_WarmPlaster',(.79,.74,.63)),
        'ivory':material('MOL_IvoryTrim',(.9,.84,.69)),
        'sage':material('MOL_SagePaint',(.29,.40,.33)),
        'wood':material('MOL_WarmOak',(.34,.19,.09)),
        'woodlight':material('MOL_HoneyOak',(.53,.34,.17)),
        'dark':material('MOL_Walnut',(.10,.065,.037)),
        'clay':material('MOL_ClayAccent',(.56,.23,.13)),
        'linen':material('MOL_Linen',(.72,.65,.47)),
        'brass':material('MOL_BrushedBrass',(.57,.36,.13),.3,.65),
        'mirror':material('MOL_Mirror_Preview',(.81,.88,.86),.012,.97),
        'blue':material('MOL_SkyBlue',(.39,.60,.66)),
        'green':material('MOL_LeafGreen',(.18,.30,.13)),
    }
    atlas=material('MOL_Synty_ExistingAtlas',(.65,.62,.5),.72)
    n=atlas.node_tree.nodes.new('ShaderNodeTexImage')
    n.image=bpy.data.images.load('E:/Portfolio4/Assets/Synty/PolygonTown/Textures/Alts/PolygonTown_01_A.png',check_existing=True)
    p=next(n for n in atlas.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    atlas.node_tree.links.new(n.outputs[0],p.inputs[0])
    scene.world=bpy.data.worlds.new('MOL_WarmSky');scene.world.use_nodes=True
    bg=next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND')
    bg.inputs[0].default_value=(.68,.76,.85,1);bg.inputs[1].default_value=.45
    scene.render.resolution_x=1400;scene.render.resolution_y=1050;scene.render.resolution_percentage=100
    enum_set(scene.render.image_settings,'file_format','PNG')
    scene.render.film_transparent=False
    scene.eevee.taa_render_samples=64;scene.eevee.use_raytracing=True
    print('Created separate scene; original scene retained.')

setup()
asset('SM_Prop_Bed_Double_01','Bed_Main',(-8,7,.08),2.65,0,0,sleep)
asset('SM_Prop_Desk_01','Desk_Main',(7,-3,.08),1.0,2,0,work)
asset('SM_Prop_Chair_01','Chair_Reading',(8,7,.08),1.15,2,0,storage)
asset('SM_Prop_Bookshelf_01','Bookshelf_01',(8.8,12.2,.03),2.6,2,0,storage)
asset('SM_Prop_Couch_04','Reading_Armchair',(8.7,7.1,.03),1.35,2,-20,storage)
asset('SM_Prop_Cabinet_01','Cabinet_01',(-7,-3,.03),1.0,2,0,work)
asset('SM_Prop_PotPlant_02','Plant_Large',(-12,10.8,.03),2.2,2,0,decor)
