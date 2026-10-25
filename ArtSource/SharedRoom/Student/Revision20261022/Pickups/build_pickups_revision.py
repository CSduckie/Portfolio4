"""Independent Student pickup revision. Background Blender only; original is read-only.
Keeps original console/lighter/bat; replaces three weights with horizontal dumbbells
and suitcase with a four-spinner international-size hard-shell case.
"""
import bpy, bmesh, math, json, hashlib
from pathlib import Path
from mathutils import Matrix, Vector

OUT=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Revision20261022/Pickups')
SOURCE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Modules/StudentPickups.blend')
OUT.mkdir(parents=True,exist_ok=True)
source_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
bpy.ops.wm.open_mainfile(filepath=str(SOURCE))
scene=bpy.context.scene;scene.name='StudentPickup_Revision20261022'
scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
collection=bpy.data.collections.new('Student_PickupRevision');scene.collection.children.link(collection)
unchanged=['Visual_game_console','Visual_lighter','Visual_baseball_bat']
revised=['Visual_suitcase']+['Visual_student_weight_'+str(i) for i in (1,2,3)]
roots=[bpy.data.objects[n] for n in unchanged+revised]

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
unchanged_hashes={n:visual_hash(bpy.data.objects[n]) for n in unchanged}
for name in revised:
    root=bpy.data.objects[name]
    for o in list(root.children_recursive):bpy.data.objects.remove(o,do_unlink=True)
    root.matrix_world=Matrix.Identity(4)
    for key in ['final_baked_geometry_scale','authoring_uniform_scale']:
        if key in root:del root[key]
    root['visual_revision']='20261022: horizontal dumbbells / international four-spinner suitcase'
    root['source_asset']='Original low-poly revision geometry'

def linear(h):
    c=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in c)
def mat(name,color,rough=.65,metal=0):
    m=bpy.data.materials.new('STUDENT_Revision_'+name);m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF');m.diffuse_color=(*linear(color),1)
    p.inputs['Base Color'].default_value=m.diffuse_color;p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    return m
M={
    'rubber':mat('RubberCharcoal','30383B',.9),
    'rubberedge':mat('RubberEdge','465053',.78),
    'steel':mat('BrushedSteel','A4B0AC',.42,.65),
    'darksteel':mat('DarkSteel','657577',.55,.55),
    'warm':mat('WarmMetal','A39471',.55,.5),
    'red':mat('TerracottaMark','C77C62',.72),
    'teal':mat('TealMark','649B98',.7),
    'yellow':mat('OchreMark','CEAB5D',.7),
    'case':mat('CaseSageBlue','66858C',.58,.03),
    'caserib':mat('CaseRibs','77979B',.62,.03),
    'strap':mat('LuggageWebbing','A28C70',.92),
    'paper':mat('TravelTag','DED8C7',.84),
    'ink':mat('TravelTagInk','586467',.82),
}
def mesh(name,verts,faces,material,parent):
    data=bpy.data.meshes.new(name+'_Mesh');data.from_pydata(verts,[],faces);data.update()
    o=bpy.data.objects.new(name,data);collection.objects.link(o);o.parent=parent
    if material:data.materials.append(material)
    return o
def box(name,pos,size,material,parent,bevel=0):
    x,y,z=[a/2 for a in size]
    vertices=[(a*x,b*y,c*z) for a,b,c in [(-1,-1,-1),(-1,-1,1),(-1,1,-1),(-1,1,1),(1,-1,-1),(1,-1,1),(1,1,-1),(1,1,1)]]
    faces=[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)]
    o=mesh(name,vertices,faces,material,parent);o.location=pos
    if bevel:
        mod=o.modifiers.new('Low-poly chamfer','BEVEL');mod.width=bevel;mod.segments=1
    return o
def xlathe(name,profile,material,parent,z=.11,y=0,n=16,phase=math.pi/16):
    vertices=[(x,y+r*math.cos(j*math.tau/n+phase),z+r*math.sin(j*math.tau/n+phase)) for x,r in profile for j in range(n)]
    faces=[(k*n+j,k*n+(j+1)%n,(k+1)*n+(j+1)%n,(k+1)*n+j) for k in range(len(profile)-1) for j in range(n)]
    faces += [tuple(reversed(range(n))),tuple((len(profile)-1)*n+j for j in range(n))]
    return mesh(name,vertices,faces,material,parent)
def zlathe(name,profile,material,parent,n=12):
    vertices=[(r*math.cos(j*math.tau/n),r*math.sin(j*math.tau/n),z) for z,r in profile for j in range(n)]
    faces=[(k*n+j,k*n+(j+1)%n,(k+1)*n+(j+1)%n,(k+1)*n+j) for k in range(len(profile)-1) for j in range(n)]
    faces += [tuple(reversed(range(n))),tuple((len(profile)-1)*n+j for j in range(n))]
    return mesh(name,vertices,faces,material,parent)
def ring_xz(name,center,outer,inner,thickness,material,parent,n=12):
    cx,cy,cz=center;vertices=[]
    for y in (-thickness/2,thickness/2):
        for rx,rz in (outer,inner):
            vertices.extend((cx+rx*math.cos(j*math.tau/n),cy+y,cz+rz*math.sin(j*math.tau/n)) for j in range(n))
    faces=[]
    for j in range(n):
        k=(j+1)%n
        faces.extend([(j,k,n+k,n+j),(2*n+j,3*n+j,3*n+k,2*n+k),(j,2*n+j,2*n+k,k),(n+j,n+k,3*n+k,3*n+j)])
    return mesh(name,vertices,faces,material,parent)
def bake(root):
    bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get();inv=root.matrix_world.inverted()
    for o in list(root.children_recursive):
        if o.type!='MESH':continue
        data=bpy.data.meshes.new_from_object(o.evaluated_get(deps));data.transform(inv@o.matrix_world)
        o.modifiers.clear();o.data=data;o.parent=root;o.matrix_parent_inverse=Matrix.Identity(4);o.matrix_basis=Matrix.Identity(4)
        o.animation_data_clear()
    for o in list(root.children_recursive):
        if o.type!='MESH':bpy.data.objects.remove(o,do_unlink=True)
    root.animation_data_clear();root.matrix_basis=Matrix.Identity(4);bpy.context.view_layer.update()
def bounds(root):
    pts=[v.co for o in root.children_recursive if o.type=='MESH' for v in o.data.vertices]
    return Vector([min(p[i] for p in pts) for i in range(3)]),Vector([max(p[i] for p in pts) for i in range(3)])
def fit(root,target):
    bake(root);lo,hi=bounds(root);center=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z));size=hi-lo
    for o in root.children_recursive:
        for v in o.data.vertices:v.co=Vector([(v.co[i]-center[i])*target[i]/size[i] for i in range(3)])
        o.data.update()
def join(root,name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in root.children_recursive:o.select_set(True)
    bpy.context.view_layer.objects.active=next(o for o in root.children_recursive if o.type=='MESH')
    bpy.ops.object.join();bpy.context.object.name=name
    # Thin chamfered detail can leave collinear cap triangles. Clean only the new
    # revision geometry, retaining every material assignment and visible surface.
    data=bpy.context.object.data;bm=bmesh.new();bm.from_mesh(data)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7)
    bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=1e-7)
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY',ngon_method='BEAUTY')
    bad=[f for f in bm.faces if f.calc_area()<1e-12]
    if bad:bmesh.ops.delete(bm,geom=bad,context='FACES_ONLY')
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(data);bm.free();data.update()

# Horizontal steel-grip dumbbells, each with two distinct plate stacks and no upright loop.
for index,color in [(1,'red'),(2,'teal'),(3,'yellow')]:
    root=bpy.data.objects['Visual_student_weight_'+str(index)]
    xlathe('Dumbbell_%d_ContinuousBar'%index,[(-.252,.014),(.252,.014)],M['steel'],root)
    xlathe('Dumbbell_%d_KnurledGrip'%index,[(-.098,.016),(-.091,.019),(.091,.019),(.098,.016)],M['darksteel'],root)
    for k in range(11):
        x=-.077+k*.0154
        xlathe('Dumbbell_%d_GripGroove_%02d'%(index,k),[(x-.0012,.0191),(x+.0012,.0191)],M['steel'],root)
    for side in (-1,1):
        def profile(values):return sorted((side*x,r) for x,r in values)
        xlathe('Dumbbell_%d_%s_InnerPlate'%(index,side),profile([(.122,.080),(.129,.104),(.139,.110),(.177,.110),(.186,.101),(.189,.081)]),M['rubberedge'],root)
        xlathe('Dumbbell_%d_%s_OuterPlate'%(index,side),profile([(.192,.079),(.196,.099),(.205,.107),(.235,.107),(.243,.098),(.246,.076)]),M['rubber'],root)
        xlathe('Dumbbell_%d_%s_InnerSteelCollar'%(index,side),profile([(.104,.031),(.111,.038),(.122,.038),(.128,.030)]),M['steel'],root)
        xlathe('Dumbbell_%d_%s_ColorBand'%(index,side),profile([(.112,.039),(.119,.039)]),M[color],root)
        xlathe('Dumbbell_%d_%s_RecessedEndHub'%(index,side),profile([(.246,.039),(.253,.039),(.260,.029)]),M['steel'],root)
        xlathe('Dumbbell_%d_%s_EndCap'%(index,side),profile([(.2601,.021),(.2608,.021)]),M['darksteel'],root)
    # Three small colour ticks remain recognisable from the normal horizontal shelf view.
    for k in range(index):
        box('Dumbbell_%d_IDTick_%d'%(index,k),(-.028+k*.022,-.020,.111),(.012,.002,.006),M[color],root,.001)
    fit(root,(.52,.22,.22));join(root,'Student_Dumbbell_%d_CompleteMesh'%index)
    root['form']='Horizontal X-axis dumbbell; two rubber-coated disc stacks with a steel grip'
    root['stable_resting_height_m']=.22

# Checked-baggage hard-shell case. Four actual caster assemblies, not painted feet.
case=bpy.data.objects['Visual_suitcase']
box('Luggage_ZipperCore',(0,0,.492),(.509,.026,.741),M['rubber'],case,.026)
box('Luggage_FrontShell',(0,-.081,.492),(.520,.145,.750),M['case'],case,.034)
box('Luggage_RearShell',(0,.081,.492),(.520,.145,.750),M['case'],case,.034)
for i in range(6):
    x=-.183+i*.0732
    box('Luggage_FrontRib_%02d'%i,(x,-.158,.493),(.024,.014,.579),M['caserib'],case,.010)
for i in range(5):
    x=-.16+i*.08
    box('Luggage_RearRib_%02d'%i,(x,.158,.42),(.019,.012,.43),M['caserib'],case,.008)
for side in (-1,1):
    for z in (.151,.831):
        box('Luggage_CornerGuard_%s_%s'%(side,z),(side*.241,-.129,z),(.048,.057,.064),M['rubberedge'],case,.014)
    for k in range(15):
        box('Luggage_ZipperTooth_%s_%02d'%(side,k),(side*.257,0,.205+k*.039),(.0035,.016,.012),M['warm'],case,.001)
    box('Luggage_ZipperRail_%s'%side,(side*.257,0,.495),(.004,.008,.645),M['darksteel'],case,.002)
# A wrapped luggage belt with a real buckle and returning strap tail.
for y in (-.170,.170):box('Luggage_BeltFace_'+str(y),(0,y,.467),(.506,.008,.041),M['strap'],case,.003)
for x in (-.265,.265):box('Luggage_BeltSide_'+str(x),(x,0,.467),(.009,.337,.041),M['strap'],case,.003)
box('Luggage_BeltBuckle',(.065,-.177,.467),(.061,.018,.055),M['darksteel'],case,.008)
box('Luggage_BuckleInset',(.065,-.187,.467),(.038,.003,.032),M['warm'],case,.004)
box('Luggage_StrapTail',(.127,-.179,.467),(.070,.006,.031),M['strap'],case,.003)
# Spinner wheels: swivel column, fork, tyre, inset rim, and axle cap at each corner.
for index,(x,y,angle) in enumerate([(-.195,-.107,-18),(.195,-.107,18),(-.195,.107,12),(.195,.107,-12)]):
    caster=bpy.data.objects.new('Luggage_Caster_%d'%index,None);collection.objects.link(caster);caster.parent=case
    caster.location=(x,y,0);caster.rotation_euler.z=math.radians(angle)
    xlathe('Luggage_WheelTyre_%d'%index,[(-.019,.034),(-.016,.043),(.016,.043),(.019,.034)],M['rubber'],caster,z=.047,n=12,phase=0)
    for side in (-1,1):
        xlathe('Luggage_WheelRim_%d_%s'%(index,side),sorted([(side*.0192,.023),(side*.0202,.023)]),M['darksteel'],caster,z=.047,n=12,phase=0)
        xlathe('Luggage_WheelAxle_%d_%s'%(index,side),sorted([(side*.0203,.007),(side*.022,.007)]),M['steel'],caster,z=.047,n=10,phase=0)
        box('Luggage_WheelFork_%d_%s'%(index,side),(side*.025,0,.071),(.010,.030,.057),M['rubberedge'],caster,.003)
    box('Luggage_ForkTop_%d'%index,(0,0,.104),(.061,.037,.018),M['rubberedge'],caster,.005)
    zlathe('Luggage_SwivelStem_%d'%index,[(.104,.016),(.130,.016),(.135,.024),(.146,.024)],M['darksteel'],caster)
    box('Luggage_CasterMount_%d'%index,(0,0,.140),(.083,.065,.026),M['rubber'],caster,.009)
# Rear-mounted telescopic pull handle, with exposed inner rails and locking grips.
for side in (-1,1):
    box('Luggage_OuterPullRail_%s'%side,(side*.084,.151,.695),(.028,.030,.370),M['rubberedge'],case,.005)
    box('Luggage_ExtendedInnerRail_%s'%side,(side*.084,.151,.986),(.015,.018,.294),M['steel'],case,.003)
    box('Luggage_RailGuide_%s'%side,(side*.084,.151,.854),(.039,.041,.033),M['darksteel'],case,.006)
box('Luggage_PullHandle',(0,.151,1.130),(.239,.048,.042),M['rubber'],case,.014)
box('Luggage_HandleRelease',(0,.145,1.153),(.056,.026,.005),M['darksteel'],case,.002)
# Top carry loop and a raised side handle with visible finger clearance.
ring_xz('Luggage_TopCarryLoop',(0,-.025,.880),(.090,.027),(.063,.013),.027,M['rubber'],case)
for x in (-.077,.077):box('Luggage_TopHandleAnchor_'+str(x),(x,-.025,.859),(.035,.043,.022),M['darksteel'],case,.005)
for z in (.584,.694):box('Luggage_SideHandleAnchor_'+str(z),(.270,.014,z),(.032,.044,.036),M['darksteel'],case,.006)
box('Luggage_SideCarryGrip',(.292,.014,.639),(.025,.033,.104),M['rubber'],case,.010)
# Two zipper pulls on the right seam, and a contrasting luggage name tag.
for i,z in enumerate((.739,.789)):
    pull=ring_xz('Luggage_ZipperPull_%d'%i,(0,0,0),(.013,.022),(.006,.014),.004,M['warm'],case,n=10)
    pull.rotation_euler.y=math.pi/2;pull.location=(.267,0,z)
box('Luggage_NameTag',(-.119,-.176,.695),(.111,.007,.064),M['paper'],case,.008)
for i in range(3):box('Luggage_NameTagInk_%d'%i,(-.119,-.1805,.710-i*.015),(.075-i*.013,.0015,.003),M['ink'],case)
box('Luggage_TravelPatch',(.144,-.175,.744),(.059,.006,.073),M['yellow'],case,.004)
box('Luggage_TravelPatchStripe',(.144,-.179,.744),(.044,.002,.008),M['paper'],case,.002)
fit(case,(.56,.34,1.15));join(case,'Student_InternationalLuggage_CompleteMesh')
case['form']='Checked-size hard-shell luggage with four spinner casters and an extended pull handle'
case['body_wheels_carry_handle_height_m']=.902
case['extended_handle_height_m']=1.15

bpy.context.view_layer.update()
assert unchanged_hashes=={n:visual_hash(bpy.data.objects[n]) for n in unchanged}
# The parent integrates by appending THIS collection, not the whole scene.
# Include old visual roots/meshes as well as the four new joined meshes.
for root in roots:
    for obj in [root,*root.children_recursive]:
        if obj.name not in collection.objects:collection.objects.link(obj)
assert set(collection.all_objects)=={o for r in roots for o in [r,*r.children_recursive]}
report={'blend':str(OUT/'StudentPickupsRevision.blend'),'scene':scene.name,
    'collection':collection.name,'appendCollection':collection.name,'collectionRootCount':7,
    'collectionObjectCount':len(collection.all_objects),
    'source':str(SOURCE),'sourceSHA256':source_hash,'sourceUnchanged':source_hash==hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
    'axes':'Blender Z up, -Y front; Unity=(x,z,y). Dumbbell long axis is local X.',
    'origin':'All seven identity roots at world origin, geometry bottom-center. Modules intentionally overlap until placed.',
    'unchangedVisuals':unchanged_hashes,'gameplayComponentsAdded':False,'collidersAdded':False,'animationsAdded':False,
    'modules':[],'materials':{},
    'dumbbellPhysicsNote':'Normal horizontal resting size is .52 x .22 x .22 m. A .52 m long object can exceed .30 m AABB height if rotated upright; no body constraints or behaviors were added.'}
for root in roots:
    lo,hi=bounds(root);size=hi-lo;meshes=[o for o in root.children_recursive if o.type=='MESH']
    assert abs(lo.z)<1e-6 and abs(lo.x+hi.x)<1e-6 and abs(lo.y+hi.y)<1e-6
    assert root.parent is None and root.location.length<1e-8 and list(root.scale)==[1,1,1]
    assert all(o.parent==root and not o.modifiers and o.animation_data is None for o in meshes)
    triangles=0;degenerate=0
    for o in meshes:
        o.data.calc_loop_triangles();triangles+=len(o.data.loop_triangles)
        degenerate+=sum(1 for tri in o.data.loop_triangles if tri.area<1e-12)
    # The preserved childhood handheld contains pre-existing degenerate triangles;
    # retaining its geometry is explicit scope. New revision meshes must be clean.
    if root.name in revised:assert degenerate==0,(root.name,degenerate)
    report['modules'].append({'root':root.name,'itemId':root['item_id'],'revised':root.name in revised,
        'boundsBlender':{'min':list(lo),'max':list(hi),'size':list(size)},'sizeUnity':[size.x,size.z,size.y],
        'floorToBoundsCenterUnity':[0,size.z/2,0],'suggestedColliderCenterUnity':[0,size.z/2,0],
        'supportPlaneBlenderZ':lo.z,'rootScale':[1,1,1],'meshCount':len(meshes),'triangles':triangles,
        'degenerateTriangles':degenerate,
        'meshes':[o.name for o in meshes],'materials':sorted({m.name for o in meshes for m in o.data.materials if m})})
    for o in meshes:
        for m in o.data.materials:
            if not m or m.name in report['materials']:continue
            p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
            report['materials'][m.name]={'baseColorLinear':list(p.inputs['Base Color'].default_value),
                'roughness':p.inputs['Roughness'].default_value,'metallic':p.inputs['Metallic'].default_value,
                'usedImageTextures':[n.image.name for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]}
assert report['sourceUnchanged']
bpy.ops.object.select_all(action='DESELECT');case.select_set(True);bpy.context.view_layer.objects.active=case
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'StudentPickupsRevision.blend'))
(OUT/'StudentPickupsRevision_Manifest.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('REVISION_SAVED '+json.dumps({'roots':len(roots),'modules':[{k:r[k] for k in ('root','sizeUnity','meshCount','triangles')} for r in report['modules']],
    'sourceUnchanged':report['sourceUnchanged'],'unchangedVisualsMatch':True}),flush=True)

# Review-only arrangement, never saved into the delivered asset.
positions={'Visual_game_console':(-.39,.62,0),'Visual_lighter':(-.03,.62,0),'Visual_baseball_bat':(-.93,.55,0),
           'Visual_suitcase':(.68,.61,0),'Visual_student_weight_1':(-.65,-.30,0),
           'Visual_student_weight_2':(.0,-.30,0),'Visual_student_weight_3':(.65,-.30,0)}
for root in roots:root.location=positions[root.name]
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.002));floor=bpy.context.object
floor.data.materials.append(mat('PreviewFloor','A2A59E',.9))
scene.world.use_nodes=True;scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.52,.58,.63,1)
scene.world.node_tree.nodes.get('Background').inputs[1].default_value=.55
for name,location,energy,size in [('PreviewKey',(-2.5,-3.5,4),460,3),('PreviewFill',(3.5,1.5,3.5),230,2.5)]:
    bpy.ops.object.light_add(type='AREA',location=location);light=bpy.context.object;light.name=name
    light.data.energy=energy;light.data.size=size;light.rotation_euler=(Vector((0,.1,.4))-light.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(2.8,-4.8,2.7));camera=bpy.context.object;scene.camera=camera
def camera_at(pos,target,scale):
    camera.location=pos;camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.type='ORTHO';camera.data.ortho_scale=scale
camera_at((2.8,-4.8,2.7),(0,.15,.45),2.8)
scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=32;scene.cycles.use_denoising=True
scene.render.resolution_x=1500;scene.render.resolution_y=1100;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX';scene.render.image_settings.file_format='PNG'
scene.render.filepath=str(OUT/'StudentPickupsRevision_Overview.png');bpy.ops.render.render(write_still=True)
for root in roots:
    if not root.name.startswith('Visual_student_weight_'):
        for o in [root,*root.children_recursive]:o.hide_render=True
camera_at((1.25,-2.8,1.5),(0,-.3,.11),2.1)
scene.render.resolution_x=1500;scene.render.resolution_y=750
scene.render.filepath=str(OUT/'Dumbbells_Detail.png');bpy.ops.render.render(write_still=True)
for root in roots:
    for o in [root,*root.children_recursive]:o.hide_render=root!=case
case.location=(0,0,0)
camera_at((1.7,-2.8,1.6),(0,0,.56),1.43)
scene.render.resolution_x=1100;scene.render.resolution_y=1400
scene.render.filepath=str(OUT/'Luggage_Front.png');bpy.ops.render.render(write_still=True)
camera_at((1.7,2.8,1.6),(0,0,.56),1.43)
scene.render.filepath=str(OUT/'Luggage_Rear.png');bpy.ops.render.render(write_still=True)
assert source_hash==hashlib.sha256(SOURCE.read_bytes()).hexdigest()
print('PREVIEWS_READY '+str(OUT),flush=True)
