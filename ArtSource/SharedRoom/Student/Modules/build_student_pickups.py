"""Build seven standalone visual modules in a disposable background Blender process.

Reads the childhood source only. Never opens Unity, connects to the live Blender,
or writes Assets. All saved roots are identity transforms at bottom-center origin.
"""
import bpy, math, json, hashlib
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Modules')
VERIFY=Path('E:/Portfolio4/Documentation/Verification/ChildToStudent_20261022/StudentPickups')
SOURCE=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend')
BASE.mkdir(parents=True,exist_ok=True);VERIFY.mkdir(parents=True,exist_ok=True)
source_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
scene=bpy.context.scene;scene.name='StudentPickup_Modules';scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
collection=bpy.data.collections.new('Student_IndependentPickupVisuals');scene.collection.children.link(collection)
roots=[];origins={};source_materials={}

def linear(h):
    values=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in values)

def mat(name,color,rough=.7,metal=0):
    m=bpy.data.materials.new('STUDENT_Pickup_'+name);m.use_nodes=True
    m.diffuse_color=(*linear(color),1)
    p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=m.diffuse_color
    p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    return m

M={
    'charcoal':mat('Charcoal','394449'), 'rubber':mat('Rubber','34373B',.92),
    'coral':mat('LighterCoral','B86B55'), 'chrome':mat('BrushedSteel','A7AEAA',.38,.7),
    'wood':mat('BatWarmWood','B88B58'), 'woodlight':mat('BatEndGrain','C6A378'),
    'grip':mat('BatGrip','556161',.88), 'case':mat('SuitcaseBlueGrey','627D82',.83),
    'leather':mat('SuitcaseTrim','685342',.8), 'brass':mat('AgedBrass','B59A65',.5,.62),
    'copper':mat('WeightCopper','A87C52',.6,.5), 'darkmetal':mat('WeightDarkMetal','505C5C',.62,.5),
    'paper':mat('SuitcaseLabel','D4CBB6',.92), 'ink':mat('EngravedMarks','343F40',.8),
}

def root(item_id,source):
    o=bpy.data.objects.new('Visual_'+item_id,None);collection.objects.link(o);roots.append(o)
    o['item_id']=item_id;o['visual_only']=True;o['source_asset']=source
    o['axis_convention']='Blender Z up, front -Y; Unity Y up, front -Z after standard room axis swap'
    o['origin_convention']='Bottom center, identity transform, all modules at world origin'
    origins[item_id]=source
    return o

def mesh(name,verts,faces,material,parent):
    d=bpy.data.meshes.new(name+'_Mesh');d.from_pydata(verts,[],faces);d.update()
    o=bpy.data.objects.new(name,d);collection.objects.link(o);o.parent=parent
    if material:d.materials.append(material)
    return o

def box(name,pos,size,material,parent,bevel=0):
    x,y,z=[v/2 for v in size]
    verts=[(a*x,b*y,c*z) for a,b,c in [(-1,-1,-1),(-1,-1,1),(-1,1,-1),(-1,1,1),(1,-1,-1),(1,-1,1),(1,1,-1),(1,1,1)]]
    faces=[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)]
    o=mesh(name,verts,faces,material,parent);o.location=pos
    if bevel:
        mod=o.modifiers.new('Single facet chamfer','BEVEL');mod.width=bevel;mod.segments=1
    return o

def lathe(name,profile,material,parent,n=12,angle=0):
    verts=[(r*math.cos(math.tau*j/n+angle),r*math.sin(math.tau*j/n+angle),z) for r,z in profile for j in range(n)]
    faces=[(k*n+j,k*n+(j+1)%n,(k+1)*n+(j+1)%n,(k+1)*n+j) for k in range(len(profile)-1) for j in range(n)]
    faces+=[tuple(reversed(range(n))),tuple((len(profile)-1)*n+j for j in range(n))]
    return mesh(name,verts,faces,material,parent)

def handle(name,cx,cy,cz,outer,inner,thickness,material,parent,n=12):
    # Extruded polygon ring in XZ: an actual visible opening, not a solid block.
    verts=[]
    for y in [-thickness/2,thickness/2]:
        for rx,rz in [outer,inner]:
            verts.extend((cx+rx*math.cos(math.tau*j/n),cy+y,cz+rz*math.sin(math.tau*j/n)) for j in range(n))
    faces=[]
    for j in range(n):
        k=(j+1)%n
        faces.extend([(j,k,n+k,n+j),(2*n+j,3*n+j,3*n+k,2*n+k),
                      (j,2*n+j,2*n+k,k),(n+j,n+k,3*n+k,3*n+j)])
    return mesh(name,verts,faces,material,parent)

def bake(root_obj):
    # Make mesh coordinates truly local to the identity root; no unapplied modifiers/TRS.
    bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get()
    inv=root_obj.matrix_world.inverted()
    for o in list(root_obj.children_recursive):
        if o.type!='MESH':continue
        evaluated=o.evaluated_get(deps);data=bpy.data.meshes.new_from_object(evaluated)
        data.transform(inv @ o.matrix_world);o.modifiers.clear();o.data=data
        o.parent=root_obj;o.matrix_parent_inverse=Matrix.Identity(4);o.matrix_basis=Matrix.Identity(4)
        o.animation_data_clear()
    root_obj.animation_data_clear();root_obj.matrix_basis=Matrix.Identity(4)
    bpy.context.view_layer.update()

def bounds(r):
    pts=[v.co for o in r.children_recursive if o.type=='MESH' for v in o.data.vertices]
    lo=Vector([min(p[i] for p in pts) for i in range(3)]);hi=Vector([max(p[i] for p in pts) for i in range(3)])
    return lo,hi

def normalize(r,axis,target):
    bake(r);lo,hi=bounds(r);factor=target/(hi[axis]-lo[axis]);center=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
    for o in r.children_recursive:
        if o.type=='MESH':
            for v in o.data.vertices:v.co=(v.co-center)*factor
            o.data.update()
    r['authoring_uniform_scale']=factor

# Reuse our original GBA mesh and colors, excluding its non-portable wooden display stand.
with bpy.data.libraries.load(str(SOURCE),link=False) as (available,loaded):
    loaded.objects=[n for n in available.objects if n=='Child_GBA_Handheld' or (n.startswith('Child_GBA_') and not n.startswith('Child_GBA_Stand'))]
source_objects=[o for o in loaded.objects if o]
for o in source_objects:collection.objects.link(o)
source_root=next(o for o in source_objects if o.name=='Child_GBA_Handheld')
source_root.parent=None;source_root.matrix_world=Matrix.Identity(4)
bpy.context.view_layer.update()
gba=root('game_console',str(SOURCE)+' :: Child_GBA_Handheld, original authored handheld geometry')
material_copies={}
for obj in list(source_root.children_recursive):
    if obj.type!='MESH':continue
    evaluated=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());data=bpy.data.meshes.new_from_object(evaluated)
    data.transform(obj.matrix_world)
    copy=bpy.data.objects.new(obj.name.replace('Child_','Student_Pickup_',1),data);collection.objects.link(copy);copy.parent=gba
    copy['source_object']=obj.name
    for i,material in enumerate(data.materials):
        if material is None:continue
        if material.name not in material_copies:
            new=material.copy();new.name='STUDENT_Pickup_'+material.name.removeprefix('CHILD_')
            material_copies[material.name]=new;source_materials[new.name]=material.name
        data.materials[i]=material_copies[material.name]
for o in source_objects:bpy.data.objects.remove(o,do_unlink=True)
normalize(gba,0,.32)
# The original crossed pair had coplanar front faces at their intersection.
# Keep its exact silhouette/color while making this independent copy one solid D-pad.
dpad=[o for o in gba.children if o.name in {'Student_Pickup_GBA_Dpad_V','Student_Pickup_GBA_Dpad_H'}]
assert len(dpad)==2
points=[v.co for o in dpad for v in o.data.vertices]
lo=Vector([min(p[i] for p in points) for i in range(3)]);hi=Vector([max(p[i] for p in points) for i in range(3)])
c=(lo+hi)/2;hx=(hi.x-lo.x)/2;hz=(hi.z-lo.z)/2;ax=hx*.009/.031;az=hz*.009/.031
outline=[(-ax,-hz),(ax,-hz),(ax,-az),(hx,-az),(hx,az),(ax,az),(ax,hz),(-ax,hz),(-ax,az),(-hx,az),(-hx,-az),(-ax,-az)]
vertices=[(c.x+x,y,c.z+z) for y in (lo.y,hi.y) for x,z in outline]
faces=[tuple(range(12)),tuple(reversed(range(12,24)))]+[(j,j+12,(j+1)%12+12,(j+1)%12) for j in range(12)]
dpad_material=dpad[0].data.materials[0]
for o in dpad:bpy.data.objects.remove(o,do_unlink=True)
pad=mesh('Student_Pickup_GBA_Dpad_Solid',vertices,faces,dpad_material,gba)
pad['source_note']='Childhood D-pad silhouette reused; coplanar overlapping bars replaced by one solid cross'

lighter=root('lighter','Original low-poly geometry authored for StudentRoom')
box('Student_Lighter_Body',(0,0,.043),(.046,.023,.086),M['coral'],lighter,.006)
box('Student_Lighter_Base',(0,0,.004),(.043,.023,.008),M['leather'],lighter,.003)
box('Student_Lighter_Collar',(0,0,.087),(.045,.024,.011),M['chrome'],lighter,.003)
box('Student_Lighter_WindGuard',(-.011,0,.103),(.025,.021,.027),M['chrome'],lighter,.003)
box('Student_Lighter_Outlet',(-.012,-.001,.117),(.010,.009,.002),M['charcoal'],lighter,.001)
wheel=lathe('Student_Lighter_Striker',[(.008,0),(.009,.003),(.009,.013),(.008,.016)],M['charcoal'],lighter,12)
wheel.rotation_euler.x=math.pi/2;wheel.location=(.011,.008,.108)
box('Student_Lighter_ThumbLever',(.013,-.006,.094),(.018,.022,.009),M['coral'],lighter,.002)
for i in range(3):box('Student_Lighter_Vent_%02d'%i,(-.019+i*.007,-.0108,.105),(.003,.001,.007),M['charcoal'],lighter)
normalize(lighter,2,.12)

bat=root('baseball_bat','Original low-poly turned wooden bat, no external model found')
lathe('Student_Bat_Wood',[(.021,0),(.023,.007),(.022,.016),(.015,.024),(.014,.22),(.016,.31),(.025,.45),(.034,.59),(.040,.72),(.040,.84),(.037,.884),(.027,.90)],M['wood'],bat,14)
lathe('Student_Bat_TopEnd',[(.027,.899),(.025,.902)],M['woodlight'],bat,14)
for i in range(12):lathe('Student_Bat_GripBand_%02d'%i,[(.0168,.034+i*.014),(.0174,.036+i*.014),(.0174,.044+i*.014),(.0168,.046+i*.014)],M['grip'],bat,12)
lathe('Student_Bat_GripCuff',[(.0175,.205),(.0175,.218)],M['charcoal'],bat,12)
box('Student_Bat_Label',(0,-.0385,.718),(.027,.0015,.075),M['woodlight'],bat,.002)
for i in range(2):box('Student_Bat_LabelMark_%02d'%i,(0,-.0395,.704+i*.025),(.014,.0008,.004),M['leather'],bat)
normalize(bat,2,.9)

suitcase=root('suitcase','Original low-poly carry suitcase, independent from portable-platform gameplay prefab')
box('Student_Suitcase_Body',(0,0,.239),(.65,.238,.432),M['case'],suitcase,.025)
box('Student_Suitcase_MiddleSeam',(0,-.003,.239),(.654,.010,.405),M['leather'],suitcase,.009)
for x in [-.207,.207]:
    box('Student_Suitcase_LeatherStrap_'+str(x),(x,-.124,.239),(.035,.010,.386),M['leather'],suitcase,.003)
    box('Student_Suitcase_Latch_'+str(x),(x,-.131,.352),(.040,.009,.033),M['brass'],suitcase,.003)
    for z in [.046,.427]:box('Student_Suitcase_Corner_'+str(x)+'_'+str(z),(math.copysign(.286,x),-.122,z),(.056,.013,.045),M['leather'],suitcase,.005)
for x in [-.244,.244]:box('Student_Suitcase_Foot_'+str(x),(x,0,.014),(.062,.125,.028),M['rubber'],suitcase,.004)
handle('Student_Suitcase_Handle',0,0,.463,(.093,.044),(.064,.023),.030,M['leather'],suitcase,12)
for x in [-.075,.075]:box('Student_Suitcase_HandleMount_'+str(x),(x,0,.445),(.035,.042,.018),M['brass'],suitcase,.004)
box('Student_Suitcase_Tag',(.091,-.134,.285),(.081,.005,.048),M['paper'],suitcase,.004)
for i in range(2):box('Student_Suitcase_TagLine_%02d'%i,(.091,-.137,.281+i*.012),(.052-i*.008,.001,.003),M['leather'],suitcase)
normalize(suitcase,0,.65)
# Preserve the intended 0.50m total height with a small proportional vertical adjustment.
lo,hi=bounds(suitcase)
for o in suitcase.children_recursive:
    for v in o.data.vertices:v.co.z*=.5/hi.z

for index in (1,2,3):
    weight=root('student_weight_'+str(index),'Original low-poly balance weight with geometric '+str(index)+' tally marks')
    metal=M['copper'] if index!=2 else M['darkmetal'];trim=M['darkmetal'] if index!=2 else M['brass']
    lathe('Student_Weight_%d_Body'%index,[(.113,0),(.125,.012),(.125,.035),(.115,.095),(.091,.150),(.073,.165)],metal,weight,12)
    lathe('Student_Weight_%d_BaseRim'%index,[(.124,.010),(.126,.017),(.126,.028),(.124,.035)],trim,weight,12)
    lathe('Student_Weight_%d_Shoulder'%index,[(.073,.157),(.073,.171),(.063,.177)],trim,weight,12)
    handle('Student_Weight_%d_OpenHandle'%index,0,0,.212,(.075,.068),(.044,.036),.027,metal,weight,12)
    for x in [-.052,.052]:box('Student_Weight_%d_HandleFoot_%s'%(index,x),(x,0,.166),(.025,.034,.036),metal,weight,.004)
    box('Student_Weight_%d_MarkPanel'%index,(0,-.119,.078),(.098,.011,.057),metal,weight,.005)
    for i in range(index):
        x=(i-(index-1)/2)*.022
        box('Student_Weight_%d_EngravedTally_%d'%(index,i+1),(x,-.125,.079),(.006,.0015,.029),M['ink'],weight,.001)
    normalize(weight,0,.25)
    lo,hi=bounds(weight)
    for o in weight.children_recursive:
        for v in o.data.vertices:v.co.z*=.28/hi.z
    # Each weight is one independent mesh/renderable, with retained multi-material slots.
    bpy.ops.object.select_all(action='DESELECT')
    for o in weight.children_recursive:o.select_set(True)
    bpy.context.view_layer.objects.active=next(o for o in weight.children_recursive if o.type=='MESH')
    bpy.ops.object.join();joined=bpy.context.object;joined.name='Student_Weight_%d_CompleteMesh'%index

# Preserve original .25 x .28 x .25 m weights. Level02's existing
# pushLowBlocksBeforeStep handles these low objects; enlarging them to .36 m
# exceeds its .30 m fallback threshold and does not solve the step-over problem.
# Do not change the shared motor threshold or bake any additional visual scale.
bpy.context.view_layer.update()
report={'blend':str(BASE/'StudentPickups.blend'),'scene':scene.name,'axes':'Blender +Z up, -Y front; Unity +Y up, -Z front via (x,z,y)',
        'origin':'Each root is identity at (0,0,0), bottom-center geometry; intentionally overlap until attached separately',
        'sourceSHA256':source_hash,'sourceUnchanged':source_hash==hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
        'gameplayComponentsAdded':False,'collidersAdded':False,'animationsAdded':False,'modules':[],'materials':{}}
for r in roots:
    lo,hi=bounds(r);size=hi-lo;meshes=[o for o in r.children_recursive if o.type=='MESH'];triangles=0
    assert abs(lo.z)<1e-6 and abs(lo.x+hi.x)<1e-6 and abs(lo.y+hi.y)<1e-6,(r.name,lo,hi)
    assert r.location.length<1e-8 and list(r.scale)==[1,1,1] and sum(abs(v) for v in r.rotation_euler)<1e-8
    assert all(o.animation_data is None and not o.modifiers and o.parent==r for o in meshes)
    for o in meshes:o.data.calc_loop_triangles();triangles+=len(o.data.loop_triangles)
    used=sorted({m.name for o in meshes for m in o.data.materials if m})
    report['modules'].append({'root':r.name,'itemId':r['item_id'],'source':origins[r['item_id']],
        'boundsBlender':{'min':list(lo),'max':list(hi),'size':list(size)},
        'sizeUnity':[size.x,size.z,size.y],'suggestedColliderCenterUnity':[0,size.z/2,0],
        'meshCount':len(meshes),'triangles':triangles,'meshes':[o.name for o in meshes],'materials':used})
    for o in meshes:
        for m in o.data.materials:
            if not m or m.name in report['materials']:continue
            p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
            report['materials'][m.name]={'baseColorLinear':list(p.inputs['Base Color'].default_value),
                'roughness':p.inputs['Roughness'].default_value,'metallic':p.inputs['Metallic'].default_value,
                'copiedFromChildhoodMaterial':source_materials.get(m.name),'usedImageTextures':[n.image.name for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]}
assert len(roots)==7 and report['sourceUnchanged']
assert all(len(r.children)==1 for r in roots if r.name.startswith('Visual_student_weight_'))
(BASE/'StudentPickups_Manifest.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
(VERIFY/'Source_And_Dimensions.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
bpy.ops.object.select_all(action='DESELECT');roots[0].select_set(True);bpy.context.view_layer.objects.active=roots[0]
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'StudentPickups.blend'))

# Review arrangement is created only AFTER saving, so no preview transforms enter the asset.
preview_positions=[(-.94,-.40,0),(-.43,-.4,0),(-1.05,.45,0),(-.05,.44,0),(.15,-.39,0),(.56,-.39,0),(.97,-.39,0)]
for r,pos in zip(roots,preview_positions):r.location=pos
# A slightly reclined handheld is easier to read in the review, without a permanent display stand.
gba.rotation_euler.x=math.radians(-12)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.002));floor=bpy.context.object
floor_mat=mat('ReviewFloor','9E9F97',.9);floor.data.materials.append(floor_mat)
scene.world.use_nodes=True;scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.52,.58,.63,1)
scene.world.node_tree.nodes.get('Background').inputs[1].default_value=.5
for name,location,energy,size in [('ReviewKey',(-2,-3,4),450,3),('ReviewFill',(3,1,3),180,2)]:
    bpy.ops.object.light_add(type='AREA',location=location);light=bpy.context.object;light.name=name
    light.data.energy=energy;light.data.size=size;light.rotation_euler=(Vector((0,0,.3))-light.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(2.1,-4.8,2.5));camera=bpy.context.object
target=Vector((0,.1,.31));camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.type='ORTHO';camera.data.ortho_scale=2.9;scene.camera=camera
scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=32;scene.cycles.use_denoising=True
scene.render.resolution_x=1500;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX';scene.render.image_settings.file_format='PNG'
scene.render.filepath=str(VERIFY/'StudentPickups_Overview.png');bpy.ops.render.render(write_still=True)
# Detail sheet for the small tabletop pickups, all at their true authored scale.
for r in roots:
    for obj in [r,*r.children_recursive]:obj.hide_render=r not in [gba,lighter]
gba.location=(-.19,0,0);gba.rotation_euler=(0,0,0);lighter.location=(.12,0,0)
camera.location=(.44,-1,.48);target=Vector((-.04,0,.09));camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=.62
scene.render.resolution_x=1100;scene.render.resolution_y=750
scene.render.filepath=str(VERIFY/'StudentPickups_Handheld_Lighter.png');bpy.ops.render.render(write_still=True)
print(json.dumps({'saved':report['blend'],'modules':[{k:v for k,v in row.items() if k in ['root','meshCount','triangles','sizeUnity']} for row in report['modules']],
                  'sourceUnchanged':report['sourceUnchanged']},indent=2))
