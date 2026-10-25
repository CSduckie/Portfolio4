"""Child courtyard sample, constructed in an isolated Blender process.
Unity (x,y,z) -> Blender (x-199,z-40,y). All gameplay cores retain measured bounds.
"""
import bpy, bmesh, math, json, os
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parent
PREVIEW = ROOT / 'Preview'
PREVIEW.mkdir(exist_ok=True)
DATA = json.loads((ROOT / 'Unity_Geometry.json').read_text(encoding='utf-8'))
# This script runs only in the separate factory-startup background process.
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
scene = bpy.context.scene
scene.name = 'MOL_Child_Courtyard_Sample01'
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1
scene.render.engine = 'BLENDER_EEVEE'
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.resolution_percentage = 100
scene.render.film_transparent = False
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.view_settings.exposure = 0
scene.view_settings.gamma = 1
scene.eevee.taa_render_samples = 48
scene.eevee.use_shadows = False
scene.eevee.use_raytracing = False
scene.eevee.use_fast_gi = False

def lin(v):
    return v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4
def color(h):
    return tuple(lin(int(h[i:i+2], 16)/255) for i in (0,2,4)) + (1,)
def mat(name, h):
    m = bpy.data.materials.new('CH01_' + name)
    m.diffuse_color = color(h)
    m.use_nodes = True
    n = m.node_tree.nodes
    n.clear()
    out = n.new('ShaderNodeOutputMaterial')
    em = n.new('ShaderNodeEmission')
    em.inputs['Color'].default_value = color(h)
    em.inputs['Strength'].default_value = 1
    m.node_tree.links.new(em.outputs[0],out.inputs['Surface'])
    return m
M = {k:mat(k,h) for k,h in {
    'Plaster':'F0E9D8','PlasterTop':'FFF7E6','StoneSide':'D3CDBE',
    'StoneBack':'C3BFAF','StoneBase':'C3BFB3','Inset':'E1DAC8',
    'Teal':'4F8583','TealDark':'3B686B','TealLight':'6B9993',
    'Gold':'E7B75A','GoldDark':'C89B4C','Coral':'DF6D59','CoralDark':'BA5147',
    'CoralLight':'EF9680','Porcelain':'FFFAE9','Ink':'425D66',
    'Leaf':'A0B79E','LeafDark':'8DA795','LeafLight':'BDCEB1',
    'Trunk':'A2B5A6','PlanterPale':'D1DBCD','PlanterSide':'BBCBBF','PlanterRim':'8EACA4',
    'BackWall':'C6D8D3','BackEdge':'BACFCA',
    'BackPale':'D6E2DA','BackPlant':'B2C8BB','Sky':'AECBD2'
}.items()}
world = bpy.data.worlds.new('CH01_Sky')
scene.world = world
world.use_nodes = True
world.node_tree.nodes['Background'].inputs[0].default_value = color('AECBD2')
world.node_tree.nodes['Background'].inputs[1].default_value = 1

def collection(name):
    c = bpy.data.collections.new(name)
    scene.collection.children.link(c)
    return c
C = {key:collection(label) for key,label in {
    'terrain':'01_Exact_Gameplay_Terrain', 'detail':'02_Surface_Inlays',
    'closed':'03_Gate_Closed', 'fixed':'04_Gate_Housing_And_Switch_Base',
    'open':'05_Open_State_Visual_Alternative', 'back':'06_Background_Preview_Only',
    'plants':'07_Courtyard_Preview_Accents', 'proof':'08_Dimension_Proof_Only',
    'camera':'09_Presentation_Cameras'
}.items()}

def mesh_obj(name, verts, faces, materials, indices=None, group='detail'):
    mesh = bpy.data.meshes.new(name + '_Mesh')
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    C[group].objects.link(obj)
    for m in materials: mesh.materials.append(m)
    if indices:
        for p,i in zip(mesh.polygons,indices): p.material_index=i
    obj['role'] = 'visual_only_no_collision' if group not in ('terrain','closed') else 'measured_gameplay_core'
    return obj

def box(name, center, size, material, group='detail', face_mats=None):
    w,d,h = [v/2 for v in size]
    verts=[(-w,-d,-h),(w,-d,-h),(w,d,-h),(-w,d,-h),
           (-w,-d,h),(w,-d,h),(w,d,h),(-w,d,h)]
    faces=[(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0),(4,7,6,5),(0,1,2,3)]
    mats=face_mats if face_mats else [material]*6
    obj=mesh_obj(name,verts,faces,mats,list(range(6)),group)
    obj.location=center
    return obj

def terrain_box(src):
    name=src['name']; w,h,d=src['scale']; x,y,z=src['pos']
    # Surface subdivisions create inlaid face color without protruding geometry.
    xs=sorted(set([-w/2,w/2,-w/2+.12,w/2-.12] +
                  [-w/2+i for i in range(1,math.ceil(w)) if i<w]))
    zs=sorted(set([-h/2,h/2,-h/2+.14,h/2-.13,h/2-.25]))
    verts=[]; vi={}
    for side in (0,1):
        for i,xx in enumerate(xs):
            for j,zz in enumerate(zs):
                vi[(side,i,j)]=len(verts);verts.append((xx,(-d/2 if side==0 else d/2),zz))
    faces=[]; idx=[]
    mats=[M[n] for n in ('Plaster','PlasterTop','StoneSide','StoneBack','StoneBase','Inset','Teal','TealDark','Gold')]
    for s in (0,1):
        for i in range(len(xs)-1):
            for j in range(len(zs)-1):
                f=(vi[s,i,j],vi[s,i,j+1],vi[s,i+1,j+1],vi[s,i+1,j])
                if s: f=f[::-1]
                faces.append(f)
                c=3 if s else 0
                if not s:
                    midz=(zs[j]+zs[j+1])/2
                    edge=i in (0,len(xs)-2)
                    if midz < -h/2+.15: c=4
                    elif h/2-.25 < midz < h/2-.13: c=6 if name not in ('Notch_01','Notch_02') else 8
                    elif not edge and -h/2+.14 < midz < h/2-.25: c=5
                    if name=='HighPlatformOverhang' and midz<h/2-.25: c=6
                idx.append(c)
    for i in range(len(xs)-1):
        faces.append((vi[0,i,0],vi[0,i+1,0],vi[1,i+1,0],vi[1,i,0]));idx.append(4)
        j=len(zs)-1
        faces.append((vi[0,i,j],vi[1,i,j],vi[1,i+1,j],vi[0,i+1,j]));idx.append(1)
    for j in range(len(zs)-1):
        faces.append((vi[0,0,j],vi[1,0,j],vi[1,0,j+1],vi[0,0,j+1]));idx.append(2)
        i=len(xs)-1
        faces.append((vi[0,i,j],vi[0,i,j+1],vi[1,i,j+1],vi[1,i,j]));idx.append(2)
    obj=mesh_obj('CH01_'+name,verts,faces,mats,idx,'terrain')
    obj.location=(x-199,z-40,y)
    obj['unity_name']=name;obj['unity_position']=src['pos'];obj['unity_size']=src['scale']
    obj['collision_contract']='Use original Unity collider, never auto-generate from all artwork.'
    return obj

def front_poly(name, points, y, material, group='detail'):
    area=sum(points[i][0]*points[(i+1)%len(points)][1]-points[(i+1)%len(points)][0]*points[i][1] for i in range(len(points)))
    if area<0: points=list(reversed(points))
    return mesh_obj(name,[(x,y,z) for x,z in points],[tuple(range(len(points)))],[material],group=group)
def front_rect(name,x,z,w,h,y,material,group='detail'):
    return front_poly(name,[(x-w/2,z-h/2),(x+w/2,z-h/2),(x+w/2,z+h/2),(x-w/2,z+h/2)],y,material,group)
def ring_front(name,x,z,r,thickness,y,material,group='detail',n=24):
    v=[]; f=[]
    for rad in (r,r-thickness):
        for i in range(n):
            a=2*math.pi*i/n;v.append((x+rad*math.cos(a),y,z+rad*math.sin(a)))
    for i in range(n):j=(i+1)%n;f.append((i,j,n+j,n+i))
    return mesh_obj(name,v,f,[material],group=group)

for item in DATA['objects']:
    if item['name'] not in ('Door_A','Switch_A'): terrain_box(item)

# Insets lie only 0.0005 m in front of the surface; no collision or changes to top edges.
for x,z,w,h in [(1.5,0,2.5,.65),(7,0,5.3,.65),(12,.3,1.35,1.2),(14.5,0,2.4,.65),(21,1,1.35,2.25)]:
    front_rect('CH01_Recessed_Panel',x,z,w,h,-1.0005,M['Plaster'])
    front_rect('CH01_Panel_Bottom_Inlay',x,z-h/2+.035,w,.045,-1.001,M['StoneSide'])
    if w>2:
        for xx in [x-w/2+.11,x+w/2-.11]:
            front_rect('CH01_Panel_Join',xx,z,.018,h,-1.001,M['StoneSide'])
# The high face carries a simple botanical tile, contained inside its existing footprint.
front_rect('CH01_Ceramic_Tile',21,1.15,.93,1.24,-1.001,M['Teal'])
front_rect('CH01_Tile_Stem',21,1.05,.032,.72,-1.002,M['Gold'])
for side,dz in [(-1,0),(1,.14),(-1,.28),(1,.40)]:
    front_poly('CH01_Tile_Leaf',[(21,1+dz),(21+side*.24,1.12+dz),(21+side*.17,1.21+dz)],-1.002,M['Plaster'])
# Lower fascia joint bars communicate modular scale without outlining every grid cell.
for xx in [1.5,5.5,8.5,12,14.5,16.5,20.8,22.0]:
    front_rect('CH01_Base_Inlay',xx,-.66,.055,.30,-1.001,M['Gold'])

# Exact Door_A core and exact rotated Switch_A.
door_src=next(x for x in DATA['objects'] if x['name']=='Door_A')
door=box('CH01_Door_A',(20,0,4),(.22,2,2),M['Coral'],'closed',
    [M['Coral'],M['CoralDark'],M['CoralDark'],M['CoralLight'],M['CoralLight'],M['CoralDark']])
door['unity_name']='Door_A';door['unity_position']=door_src['pos'];door['unity_size']=door_src['scale']
door['open_behavior']='Hide door leaf and disable original collider; no invented slide or rotation.'
for z in [3.14,3.30,4.70,4.86]:front_rect('CH01_Gate_Inlay',20,z,.13,.035,-1.0005,M['Gold'],'closed')
front_rect('CH01_Gate_Central_Bar',20,4,.045,.75,-1.0005,M['Porcelain'],'closed')
# Thin edge caps belong to the disappearing leaf, so the open state reads unobstructed.
for yy in [-.84,.84]:
    cap=box('CH01_Gate_Leaf_Edge',(20,yy,4),(.216,.14,2),M['TealDark'],'closed')
    cap['role']='visual_leaf_detail_no_collision'
switch_src=next(x for x in DATA['objects'] if x['name']=='Switch_A')
sw=box('CH01_Switch_A',(18,-.05,.8),(.28,.28,.28),M['Coral'],'closed',
    [M['Coral'],M['CoralDark'],M['CoralDark'],M['CoralLight'],M['CoralLight'],M['CoralDark']])
sw.rotation_euler[1]=-math.pi/4
sw['unity_name']='Switch_A';sw['unity_position']=switch_src['pos'];sw['unity_size']=switch_src['scale']
sw['unity_rotation_z']=45.0
# Independent circular housing sits behind the interaction object, not below it as a new step.
ring_front('CH01_Switch_Housing',18,.8,.31,.055,.115,M['TealDark'],'fixed')
ring_front('CH01_Switch_Brass_Rim',18,.8,.277,.018,.113,M['Gold'],'fixed')
front_rect('CH01_Switch_One',18,.8,.035,.14,-.191,M['Porcelain'],'closed')
front_rect('CH01_Switch_Label',18,1.24,.24,.035,.11,M['Gold'],'fixed')
# Alternative state is supplied only as an art comparison, not an implementation.
open_sw=sw.copy();open_sw.data=sw.data.copy();C['open'].objects.link(open_sw)
open_sw.name='CH01_Switch_A_Activated_Preview'
for i in range(len(open_sw.data.materials)):open_sw.data.materials[i]=M['Gold']
front_poly('CH01_Activated_Check',[(17.91,.80),(17.98,.73),(18.12,.89),(18.09,.92),(17.98,.80),(17.94,.83)],-.192,M['TealDark'],'open')
C['open'].hide_render=True
C['open'].hide_viewport=True

def arch(name,cx,y,bottom,inner_r,thick,leg,material,depth=.26,group='back'):
    # Extruded arch with genuine opening. Always placed behind the gameplay volume.
    zc=bottom+leg
    for side in (-1,1):
        box(name+'_Pier',(cx+side*(inner_r+thick/2),y,bottom+leg/2),(thick,depth,leg),material,group)
    points=[];steps=16
    for rr in (inner_r+thick,inner_r):
        for i in range(steps+1):
            a=math.pi*i/steps;points.append((cx+rr*math.cos(a),zc+rr*math.sin(a)))
    verts=[]
    for yy in (y-depth/2,y+depth/2):verts.extend((x,yy,z) for x,z in points)
    n=len(points);faces=[]
    for i in range(steps):
        a=i;b=i+1;c=steps+1+i+1;d=steps+1+i
        faces.extend([(a,d,c,b),(n+a,n+b,n+c,n+d),(a,b,n+b,n+a),(d,n+d,n+c,c)])
    faces.extend([(0,n,n+steps+1,steps+1),(steps,2*steps+1,n+2*steps+1,n+steps)])
    ob=mesh_obj(name+'_Arch',verts,faces,[material],group=group)
    return ob

# A sparse courtyard backdrop supplies the selected art direction, not extra playable routes.
arch('CH01_Distant_Arch_A',6.75,7.5,-.8,1.9,.34,3.0,M['BackWall'],.38)
arch('CH01_Distant_Arch_B',13.7,8.2,-.8,2.4,.42,3.6,M['BackPale'],.4)
box('CH01_Distant_Pier',(9.8,8,-.8+2.15),(.7,.45,4.3),M['BackEdge'],'back')
box('CH01_Distant_Pier_Cap',(9.8,8,3.65),(1.2,.65,.32),M['BackWall'],'back')
# Keep the actual notch at local X3–4 clear against the sky in the 2D camera.
box('CH01_Back_Low_Wall',(7.225,6.2,.02),(5.95,.25,1.3),M['BackEdge'],'back')
box('CH01_Back_Low_Wall_Cap',(7.255,6.2,.73),(6.19,.42,.16),M['BackWall'],'back')
# Independent background gate portal, pale enough to keep the thin blocking leaf dominant.
arch('CH01_Gate_Back_Portal',20,3.5,3,1.15,.20,1.65,M['BackWall'],.22)

def cone_obj(name,center,r1,r2,h,materials,group='plants',n=8):
    verts=[]
    for z,rr in [(-h/2,r1),(h/2,r2)]:
        for i in range(n):
            a=2*math.pi*i/n;verts.append((rr*math.cos(a),rr*math.sin(a),z))
    faces=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]
    indices=[min(1,len(materials)-1),0]
    for i in range(n):
        j=(i+1)%n;faces.append((i,j,n+j,n+i));indices.append(i%len(materials))
    ob=mesh_obj(name,verts,faces,materials,indices,group);ob.location=center
    return ob
def leaf_cluster(name,location,scale,group='plants',pale=False):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=1,location=location)
    obj=bpy.context.object;obj.name=name;obj.scale=scale
    for c in list(obj.users_collection):c.objects.unlink(obj)
    C[group].objects.link(obj)
    mats=[M['BackPlant'],M['BackPale'],M['BackEdge']] if pale else [M['Leaf'],M['LeafLight'],M['LeafDark']]
    for m in mats:obj.data.materials.append(m)
    for poly in obj.data.polygons:
        poly.material_index=1 if poly.normal.z>.45 else (2 if poly.normal.y>.2 else 0)
    obj['role']='background_noncolliding'
    return obj
def planter_tree(x,y,z,scale=1):
    cone_obj('CH01_Planter',(x,y,z+.25*scale),.34*scale,.43*scale,.50*scale,[M['PlanterPale'],M['PlanterSide']])
    cone_obj('CH01_Planter_Rim',(x,y,z+.48*scale),.45*scale,.45*scale,.07*scale,[M['PlanterRim'],M['PlanterSide']])
    cone_obj('CH01_Trunk',(x,y,z+1.15*scale),.055*scale,.04*scale,1.4*scale,[M['Trunk']],n=6)
    leaf_cluster('CH01_Geometric_Crown',(x,y,z+2.05*scale),(.62*scale,.48*scale,.78*scale))
    leaf_cluster('CH01_Geometric_Crown_Side',(x+.36*scale,y,z+1.85*scale),(.45*scale,.40*scale,.48*scale))
# Decorative pots sit on the rear edge of the original platforms; no extra ledges.
planter_tree(1.1,.61,1,.85)
planter_tree(15.0,.63,1,.78)
planter_tree(22.0,.68,3,.68)
for x,y,z,sz in [(4.8,.72,1,.42),(8.1,.72,1,.38),(12.4,.72,2,.35)]:
    box('CH01_Herb_Planter',(x,y,z+.14),(.8,.5,.28),M['PlanterRim'],'plants')
    leaf_cluster('CH01_Herb_Cluster',(x,y,z+.45),(sz,.32,.37))

def camera(name,pos,target,scale):
    data=bpy.data.cameras.new(name)
    ob=bpy.data.objects.new(name,data);C['camera'].objects.link(ob)
    ob.location=pos;ob.rotation_euler=(Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()
    data.type='ORTHO';data.ortho_scale=scale;data.lens=50;data.clip_start=.1;data.clip_end=200
    return ob
front=camera('CAM_01_Side_Orthographic',(11.5,-35,2.5),(11.5,0,2.5),11.2*1920/900)
iso=camera('CAM_02_ThreeQuarter',(29,-37,25),(11.5,1,1.7),29)
detail=camera('CAM_03_Gate_Detail',(18.7,-25,2.5),(18.7,0,2.5),9.8)
notch=camera('CAM_04_Notch_Detail',(5.6,-25,1),(5.6,0,1),12.8)
game_frame=camera('CAM_05_Unity_Ortho_Size_5_6',(12.8,-35,2.5),(12.8,0,2.5),11.2*16/9)
game_frame['unity_orthographic_size']=5.6
game_frame['note']='Same 11.2 m visible height as Unity; preview camera centered on sample features.'

# Recalculate outward normals for every closed mesh. Front inlays remain single-sided.
closed_mesh_checks=[]
for obj in scene.objects:
    if obj.type != 'MESH': continue
    bm=bmesh.new();bm.from_mesh(obj.data)
    if bm.edges and all(e.is_manifold for e in bm.edges):
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.normal_update()
        if bm.calc_volume(signed=True)<0:
            bmesh.ops.reverse_faces(bm,faces=list(bm.faces))
            bm.normal_update()
        volume=bm.calc_volume(signed=True)
        if volume<=0: raise RuntimeError('Invalid closed mesh: '+obj.name)
        closed_mesh_checks.append({'name':obj.name,'positive_volume':True})
        bm.to_mesh(obj.data);obj.data.update()
    bm.free()

def bounds(obj):
    ps=[obj.matrix_world@Vector(v) for v in obj.bound_box]
    return {'min':[min(p[i] for p in ps) for i in range(3)],'max':[max(p[i] for p in ps) for i in range(3)]}
bpy.context.view_layer.update()
checks=[]
for src in DATA['objects']:
    obj=bpy.data.objects['CH01_'+src['name']]
    actual=bounds(obj); b=src['bounds']
    expected={'min':[b['min'][0]-199,b['min'][2]-40,b['min'][1]],
              'max':[b['max'][0]-199,b['max'][2]-40,b['max'][1]]}
    error=max(abs(actual[k][i]-expected[k][i]) for k in ('min','max') for i in range(3))
    checks.append({'name':src['name'],'error_m':error,'pass':error<.00005,'actual':actual,'unity_mapped':expected})
if not all(c['pass'] for c in checks):raise RuntimeError('Measured core bounds mismatch: '+str(checks))
report={'origin_unity':[199,0,40],'axis_mapping':'Blender [x-199,z-40,y]; front camera at negative Blender Y',
        'sample_width_m':23,'terrain_depth_m':2,'terrain_count':9,'core_checks':checks,
        'closed_mesh_normals_verified':len(closed_mesh_checks),
        'notch_01':{'x':[3,4],'floor':0,'rim':1,'width':1,'depth':1},
        'notch_02':{'x':[10,11],'floor':1,'left_top':1,'right_top':2,'note':'Step approach, not a second U-shaped hole'},
        'underhang_clearance_m':2,'rendering':'Emission/unlit, no shadows or AO',
        'states':'Closed default; open collection is an art preview only, not connected to Unity',
        'unity_files_modified':False,'existing_bedroom_modified':False}
(ROOT/'Geometry_Validation.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
scene['unity_origin']=[199,0,40]
scene['axis_mapping']=report['axis_mapping']
scene['scope']='Only x199–222 childhood sample. No Unity integration or full-level dressing.'
scene['preview_background']='Collections 06 and 07 are noncolliding art-direction context, separate from exact gameplay cores.'
text=bpy.data.texts.new('README_Sample01')
text.write('CHILD COURTYARD SAMPLE 01\n23 m sample from Unity X199–222.\n'+json.dumps(report,indent=2))
# Save clean source with the exact side camera selected and optional states hidden.
scene.camera=front
scene.render.resolution_x=1920;scene.render.resolution_y=900
for area in bpy.context.screen.areas if bpy.context.screen else []:
    if area.type=='VIEW_3D':
        area.spaces.active.region_3d.view_perspective='CAMERA'
        area.spaces.active.shading.type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'MOL_Child_Courtyard_Sample01.blend'))

def render(cam,filename,w,h):
    scene.camera=cam;scene.render.resolution_x=w;scene.render.resolution_y=h
    scene.render.filepath=str(PREVIEW/filename)
    bpy.ops.render.render(write_still=True)
    print('RENDER_READY '+filename,flush=True)
render(front,'01_Side_Closed.png',1920,900)
render(iso,'02_ThreeQuarter.png',1920,1080)
render(detail,'03_Gate_Detail.png',1440,1000)
render(notch,'04_Notch_Detail.png',1440,900)
C['closed'].hide_render=True;C['open'].hide_render=False
render(detail,'05_Gate_Open_Preview.png',1440,1000)
C['closed'].hide_render=False;C['open'].hide_render=True
render(game_frame,'06_Unity_Camera_Framing.png',1920,1080)
scene.camera=front;scene.render.resolution_x=1920;scene.render.resolution_y=900
scene.render.filepath=''
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'MOL_Child_Courtyard_Sample01.blend'))
print('SAMPLE_COMPLETE '+str(ROOT),flush=True)
