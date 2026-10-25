"""Extend the approved sample in a separate Blender process, leaving its source unchanged."""
import ast, bpy, bmesh, math, json, hashlib
from pathlib import Path
from mathutils import Vector, Matrix

ROOT=Path(__file__).resolve().parent
SAMPLE=ROOT.parent/'Sample01'
SOURCE=SAMPLE/'MOL_Child_Courtyard_Sample01.blend'
assert Path(bpy.data.filepath).resolve()==SOURCE.resolve()
source_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
PREVIEW=ROOT/'Preview';PREVIEW.mkdir(exist_ok=True)
DATA=json.loads((ROOT/'Unity_Geometry.json').read_text(encoding='utf-8-sig'))
BY_PATH={x['path']:x for x in DATA}
scene=bpy.context.scene;scene.name='MOL_Child_Courtyard_Full01'
helper_names={'lin','color','mat','collection','mesh_obj','box','terrain_box','front_poly','front_rect','ring_front','arch','cone_obj','leaf_cluster','planter_tree','camera','bounds'}
parsed=ast.parse((SAMPLE/'build_sample.py').read_text(encoding='utf-8'))
exec(compile(ast.Module(body=[x for x in parsed.body if isinstance(x,ast.FunctionDef) and x.name in helper_names],type_ignores=[]),'sample_helpers','exec'))
M={m.name.removeprefix('CH01_'):m for m in bpy.data.materials if m.name.startswith('CH01_')}
C={key:bpy.data.collections.get(label) for key,label in {
 'terrain':'01_Exact_Gameplay_Terrain','detail':'02_Surface_Inlays','closed':'03_Gate_Closed',
 'fixed':'04_Gate_Housing_And_Switch_Base','open':'05_Open_State_Visual_Alternative',
 'back':'06_Background_Preview_Only','plants':'07_Courtyard_Preview_Accents',
 'proof':'08_Dimension_Proof_Only','camera':'09_Presentation_Cameras'}.items()}
for key,label in [('intro','10_Starting_Courtyard'),('cloud','11_Cloud_Garden'),('school','12_School_Entrance'),('checkpoint','13_Checkpoint_Inlays'),('npc','14_School_Reception_Character')]: C[key]=collection(label)
for key,h in {'SchoolGold':'D9B966','SchoolPanel':'E0DCC6','SchoolWindow':'A3C1BF','CloudPale':'D4E0DD','Skin':'DDBB98','Hair':'64716C','Coat':'6D9490','Book':'D4AC56','Shoes':'6A7975','BackPlant':'B2C8BB','Ink':'425D66','TealLight':'6B9993','Sky':'AECBD2'}.items():
    if key not in M:M[key]=mat(key,h)

def set_meta(obj,role=None,**kwargs):
    if role: obj['role']=role
    for k,v in kwargs.items():obj[k]=v
    return obj
def local(pos):return (pos[0]-199,pos[2]-40,pos[1])
def wbox(name,pos,size,material,group='back'):
    return box(name,local(pos),(size[0],size[2],size[1]),material,group)
def mark_new(before,role='visual_only_no_collision',**kwargs):
    for o in set(scene.objects)-before:set_meta(o,role,**kwargs)
def merge_meshes(objects,name,group):
    verts=[];faces=[];materials=[];indices=[]
    for ob in objects:
        base=len(verts);material_base=len(materials)
        verts.extend(tuple(ob.matrix_world@v.co) for v in ob.data.vertices)
        materials.extend(list(ob.data.materials))
        for poly in ob.data.polygons:
            faces.append(tuple(base+i for i in poly.vertices));indices.append(material_base+poly.material_index)
    for ob in objects:bpy.data.objects.remove(ob,do_unlink=True)
    return mesh_obj(name,verts,faces,materials,indices,group)
def expected_bounds(src):
    # Disabled Collider.bounds is zero; use source transform for the thin checkpoints.
    if src['colliders'] and src['colliders'][0]['enabled']:
        c=src['colliders'][0]
        return {'min':[c['min'][0]-199,c['min'][2]-40,c['min'][1]],'max':[c['max'][0]-199,c['max'][2]-40,c['max'][1]]}
    p=local(src['pos']);s=(src['scale'][0],src['scale'][2],src['scale'][1])
    return {'min':[p[i]-s[i]/2 for i in range(3)],'max':[p[i]+s[i]/2 for i in range(3)]}

# Identify only the actual fixed terrain. Gate children and logical triggers are excluded.
terrain=[x for x in DATA if x['path'].count('/')==1 and x['path'].split('/')[0] in ('Section_01','Section_02','ContinuousConnector')
         and 'UnityEngine.MeshFilter' in x['components'] and x['colliders'] and not x['colliders'][0]['trigger']
         and not any(k in x['components'] for k in ('MirrorOfLife.LockedDoor','MirrorOfLife.LevelSwitch','MirrorOfLife.LevelGoal'))]
assert len(terrain)==33,len(terrain)
cores=[]
for src in terrain:
    name=src['name'] if src['path']!='Section_02/Start' else 'S02_Start'
    obj=bpy.data.objects.get('CH01_'+name)
    created=obj is None
    if created: obj=terrain_box(dict(src,name=name))
    set_meta(obj,'terrain_core',targetPath=src['path'])
    cores.append((obj,src))
    if created:
        x,y,z=src['pos'];w,h,d=src['scale'];xx=x-199
        if h>=1 and w>=1 and src['name']!='SwitchPerch':
            pw=max(.38,w-.48);ph=max(.3,min(h-.55,1.65));zz=y-.05
            panel=front_rect('CH01_'+name+'_Panel',xx,zz,pw,ph,-1.001,M['Plaster'])
            set_meta(panel,attachmentPath=src['path'])
            edge=front_rect('CH01_'+name+'_PanelFoot',xx,zz-ph/2+.03,pw,.045,-1.002,M['StoneSide'])
            set_meta(edge,attachmentPath=src['path'])
            if w>=2:
                for dd in (-.24,.24) if w>4 else (0,):
                    strip=front_rect('CH01_'+name+'_BrassJoin',xx+dd*w,y-h/2+.34,.05,.29,-1.002,M['Gold'])
                    set_meta(strip,attachmentPath=src['path'])

# Explicitly associate the approved first gate's existing visuals with their original logic.
for source_name,path in [('CH01_Door_A','Section_01/Door_A'),('CH01_Switch_A','Section_01/Switch_A')]:
    obj=bpy.data.objects[source_name];set_meta(obj,'interaction_core',targetPath=path);cores.append((obj,BY_PATH[path]))
for obj in list(C['closed'].objects):
    if obj.name.startswith('CH01_Gate_') or obj.name=='CH01_Door_A':
        set_meta(obj,attachmentPath='Section_01/Door_A',doorGroup='Section_01/Door_A')
set_meta(bpy.data.objects['CH01_Switch_One'],attachmentPath='Section_01/Switch_A',switchMark='off')
set_meta(bpy.data.objects['CH01_Activated_Check'],attachmentPath='Section_01/Switch_A',switchMark='on')
set_meta(bpy.data.objects['CH01_Switch_A_Activated_Preview'],'preview_only',export_enabled=False)

# Second gate, with two short strokes to distinguish the binding at a glance.
dp='Section_02/Door_B';sp='Section_02/Switch_B'
door_src=BY_PATH[dp];sw_src=BY_PATH[sp]
door=wbox('CH01_Door_B',door_src['pos'],door_src['scale'],M['Coral'],'closed')
set_meta(door,'interaction_core',targetPath=dp,doorGroup=dp);cores.append((door,door_src))
dx=door_src['pos'][0]-199;dz=door_src['pos'][1]
for z in [dz-.86,dz-.70,dz+.70,dz+.86]:
    set_meta(front_rect('CH01_GateB_Inlay',dx,z,.13,.035,-1.0005,M['Gold'],'closed'),attachmentPath=dp,doorGroup=dp)
for z in [dz-.15,dz+.15]:
    set_meta(front_rect('CH01_GateB_DoubleMark',dx,z,.045,.21,-1.0005,M['Porcelain'],'closed'),attachmentPath=dp,doorGroup=dp)
for yy in [-.84,.84]:set_meta(box('CH01_GateB_LeafEdge',(dx,yy,dz),(.216,.14,2),M['TealDark'],'closed'),attachmentPath=dp,doorGroup=dp)
sx=sw_src['pos'][0]-199;sz=sw_src['pos'][1]
sw=wbox('CH01_Switch_B',sw_src['pos'],sw_src['scale'],M['Coral'],'closed');sw.rotation_euler[1]=-math.pi/4
set_meta(sw,'interaction_core',targetPath=sp);cores.append((sw,sw_src))
# The original centre intersects the perch's top. A thin face on the front fascia
# makes the complete symbol visible while the exact trigger/core stays unmoved.
diamond=[(sx-.198,sz),(sx,sz-.198),(sx+.198,sz),(sx,sz+.198)]
off_parts=[front_poly('CH01_Switch_B_OffFace',diamond,-1.015,M['Coral'],'closed')]
for z in [sz-.045,sz+.045]:off_parts.append(front_rect('CH01_Switch_B_DoubleMark',sx,z,.14,.026,-1.017,M['Porcelain'],'closed'))
set_meta(merge_meshes(off_parts,'CH01_Switch_B_OffMark','closed'),attachmentPath=sp,switchMark='off')
on_parts=[front_poly('CH01_Switch_B_OnFace',diamond,-1.015,M['Gold'],'open'),
          front_poly('CH01_Switch_B_Check',[(sx-.09,sz),(sx-.02,sz-.07),(sx+.12,sz+.09),(sx+.09,sz+.12),(sx-.02,sz),(sx-.06,sz+.03)],-1.017,M['TealDark'],'open')]
set_meta(merge_meshes(on_parts,'CH01_Switch_B_Activated_Check','open'),attachmentPath=sp,switchMark='on')
for rad,th,yy,matkey in [(.31,.055,-1.012,'TealDark'),(.277,.018,-1.013,'Gold')]:
    set_meta(ring_front('CH01_Switch_B_Housing',sx,sz,rad,th,yy,M[matkey],'fixed'),attachmentPath=sp)
for off in [-.065,.065]:set_meta(front_rect('CH01_Switch_B_Label',sx+off,sz+.44,.08,.035,-1.011,M['Gold'],'fixed'),attachmentPath=sp)
arch('CH01_Gate_B_Portal',dx,3.5,1,1.15,.20,1.65,M['BackWall'],.22)

# The original barriers remain the same size, expressed as slim courtyard end posts.
for path in ('LeftBoundary','RightBoundary'):
    src=BY_PATH[path];ob=wbox('CH01_'+path,src['pos'],src['scale'],M['Teal'],'terrain')
    set_meta(ob,'boundary_core',targetPath=path);cores.append((ob,src))
    p=local(src['pos'])
    for zz in [p[2]-1.7,p[2]+1.7]:
        set_meta(front_rect('CH01_'+path+'_Brass',p[0],zz,.20,.09,-1.001,M['Gold']),attachmentPath=path)

# Checkpoint strips keep exact original dimensions; fascia lamp centres are independently tintable.
for cp in ('Checkpoint_Upper','Checkpoint_BubbleIslands','Checkpoint_FinalStair'):
    src=BY_PATH[cp+'/Strip'];ob=wbox('CH01_'+cp+'_Strip',src['pos'],src['scale'],M['Gold'],'checkpoint')
    set_meta(ob,'checkpoint_strip',targetPath=src['path']);cores.append((ob,src))
    x=src['pos'][0]-199;z=src['pos'][1]-.36
    set_meta(ring_front('CH01_'+cp+'_Rim',x,z,.145,.038,-1.003,M['TealDark'],'checkpoint',16),attachmentPath=cp)
    pts=[(x+.096*math.cos(2*math.pi*i/12),z+.096*math.sin(2*math.pi*i/12)) for i in range(12)]
    set_meta(front_poly('CH01_'+cp+'_Lamp',pts,-1.004,M['Gold'],'checkpoint'),attachmentPath=cp,checkpointGroup=cp)

# Introduction: smaller, sparse garden architecture, all behind the exact route.
arch('CH01_Intro_GardenArch',-14.3,6,-.8,1.45,.28,2.0,M['BackWall'],.3,group='intro')
arch('CH01_Intro_WindowArch',-5.5,7,-.8,1.1,.24,2.65,M['BackPale'],.3,group='intro')
for wx,top,s in [(181.0,0,.65),(190.2,0,.65),(197.8,2,.55),(225.2,0,.55),(231.2,0,.5),(240.8,0,.6)]:
    before=set(scene.objects);planter_tree(wx-199,.69,top,s);mark_new(before,'background_noncolliding',zone='courtyard')
for wx,top in [(187.4,1),(194.8,1),(234.1,0)]:
    ob=wbox('CH01_BackHerbPlanter',(wx,top+.12,40.73),(.7,.24,.45),M['PlanterRim'],'plants')
    leaf_cluster('CH01_BackHerb',(wx-199,.73,top+.38),(.35,.28,.30))
arch('CH01_Exit_GardenArch',27.5,7,-.8,1.6,.3,2.5,M['BackWall'],.3)
arch('CH01_Connector_Arch',34.5,8,-.8,1.3,.27,2.4,M['BackPale'],.3)

# Floating garden: sculpted bases only underneath each island; open air remains truly empty.
for srcpath in ('Section_02/BubbleIsland_01','Section_02/BubbleIsland_02'):
    src=BY_PATH[srcpath];x=src['pos'][0]-199
    v=[(x-1,-1,-1),(x+1,-1,-1),(x+1,1,-1),(x-1,1,-1),
       (x-.55,-.55,-2.25),(x+.55,-.55,-2.25),(x+.55,.55,-2.25),(x-.55,.55,-2.25),(x,.05,-3.15)]
    f=[(0,3,2,1),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,8),(5,6,8),(6,7,8),(7,4,8)]
    ob=mesh_obj('CH01_'+src['name']+'_TaperedBase',v,f,[M['StoneSide'],M['BackEdge'],M['StoneBack']],[0,0,1,2,1,0,1,2,1],'cloud')
    set_meta(ob,attachmentPath=srcpath)
    # A narrow coloured band is on the front face below the original walk surface.
    front_rect('CH01_'+src['name']+'_Tile',x,-.30,.45,.6,-1.002,M['Teal'],'cloud')
    front_poly('CH01_'+src['name']+'_Leaf',[(x-.12,-.42),(x+.13,-.12),(x-.08,-.18)],-1.003,M['Plaster'],'cloud')
for x,z,scale in [(49.0,6.5,1.4),(57.0,5.7,1.1),(64.0,7.2,1.5)]:
    for dx,dz,s in [(-.9,-.2,.8),(0,.1,1.0),(.85,-.05,.7)]:
        ob=leaf_cluster('CH01_DistantCloud',(x+dx*scale,15,z+dz*scale),(1.1*s*scale,.45,.55*s*scale),'cloud',True)
        for i in range(len(ob.data.materials)):ob.data.materials[i]=M['CloudPale']
        set_meta(ob,'distant_background_no_platform')
# Sparse distant tower silhouettes are behind solid landing areas, never across a gap.
for wx,top,w,h in [(265.0,0,1.5,3.6),(270.0,1,1.0,4.8)]:
    wbox('CH01_DistantGardenTower',(wx,top+h/2,50),(w,h,.6),M['BackWall'],'cloud')
    wbox('CH01_DistantGardenTowerCap',(wx,top+h+.12,50),(w+.25,.24,.7),M['BackPale'],'cloud')

# School landmark: a quiet cream facade, open central porch, gold pediment and book emblem.
# It is entirely behind the gameplay plane; no third gameplay door is added.
school_x=281-199
for dx in [-2.55,2.55]:
    box('CH01_School_Wing',(school_x+dx,4.5,5.15),(1.25,.65,4.3),M['SchoolPanel'],'school')
    front_rect('CH01_School_Window',school_x+dx,5.25,.65,1.75,4.16,M['SchoolWindow'],'school')
    front_rect('CH01_School_WindowMullion',school_x+dx,5.25,.045,1.75,4.15,M['BackPale'],'school')
    front_rect('CH01_School_WindowCrossbar',school_x+dx,5.20,.65,.045,4.15,M['BackPale'],'school')
    box('CH01_School_WingBase',(school_x+dx,4.5,3.15),(1.4,.8,.3),M['BackEdge'],'school')
arch('CH01_School_MainPorch',school_x,3.2,3,1.45,.30,1.95,M['Plaster'],.38,'school')
box('CH01_School_Frieze',(school_x,4.35,7.18),(6.6,.82,.36),M['SchoolGold'],'school')
v=[(school_x-3.35,3.89,7.36),(school_x+3.35,3.89,7.36),(school_x,3.89,9.0),
   (school_x-3.35,4.72,7.36),(school_x+3.35,4.72,7.36),(school_x,4.72,9.0)]
mesh_obj('CH01_School_Pediment',v,[(0,1,2),(5,4,3),(0,3,4,1),(1,4,5,2),(2,5,3,0)],[M['BackPale'],M['SchoolPanel'],M['SchoolGold']],[0,1,2,1,1],'school')
ring_front('CH01_School_EmblemRing',school_x,7.98,.40,.052,3.87,M['SchoolGold'],'school',24)
front_poly('CH01_School_BookLeft',[(school_x-.25,7.82),(school_x,7.76),(school_x,8.10),(school_x-.25,8.16)],3.86,M['Teal'],'school')
front_poly('CH01_School_BookRight',[(school_x,7.76),(school_x+.25,7.82),(school_x+.25,8.16),(school_x,8.10)],3.86,M['Teal'],'school')
front_rect('CH01_School_BookSpine',school_x,7.94,.027,.32,3.85,M['Plaster'],'school')
# Recessed sign with restrained lettering; the actual interactive hint remains Unity UI.
box('CH01_School_NamePlate',(school_x,2.88,6.85),(2.25,.12,.47),M['SchoolGold'],'school')
font_curve=bpy.data.curves.new('CH01_School_Sign_Text','FONT');font_curve.body='S C H O O L';font_curve.size=.22;font_curve.align_x='CENTER';font_curve.align_y='CENTER'
label=bpy.data.objects.new('CH01_School_SignLetters',font_curve);C['school'].objects.link(label)
label.location=(school_x,2.81,6.85);label.rotation_euler=(math.pi/2,0,0);font_curve.materials.append(M['TealDark'])
bpy.context.view_layer.objects.active=label
for o in bpy.context.selected_objects:o.select_set(False)
label.select_set(True);bpy.ops.object.convert(target='MESH');label=bpy.context.object
set_meta(label,'visual_only_no_collision')
for wx,top,s in [(279.0,3,.75),(281.8,3,.62)]:
    before=set(scene.objects);planter_tree(wx-199,.69,top,s);mark_new(before,'background_noncolliding',zone='school')

# Minimal low-poly reception teacher, entirely inside the existing NPC trigger bounds.
before=set(scene.objects);nx=84.0
for off in [-.105,.105]:box('CH01_Teacher_Shoe',(nx+off,-.015,3.08),(.145,.32,.16),M['Shoes'],'npc')
for off in [-.105,.105]:box('CH01_Teacher_Leg',(nx+off,.02,3.34),(.135,.21,.44),M['TealDark'],'npc')
body=cone_obj('CH01_Teacher_Coat',(nx,.025,3.85),.28,.24,.86,[M['Coat'],M['TealLight']],'npc',8);body.scale.y=.67
cone_obj('CH01_Teacher_Neck',(nx,0,4.32),.065,.065,.13,[M['Skin']],'npc',8)
head=cone_obj('CH01_Teacher_Head',(nx,0,4.53),.175,.18,.34,[M['Skin']],'npc',8)
cone_obj('CH01_Teacher_Hair',(nx,.01,4.73),.188,.15,.10,[M['Hair']],'npc',8)
box('CH01_Teacher_Book',(nx+.025,-.225,3.87),(.28,.09,.36),M['Book'],'npc')
front_rect('CH01_Teacher_BookSpine',nx-.08,3.87,.018,.34,-.273,M['Plaster'],'npc')
for off in [-.22,.22]:box('CH01_Teacher_Hand',(nx+off,-.14,3.85),(.09,.12,.16),M['Skin'],'npc')
for off in [-.063,.063]:front_rect('CH01_Teacher_Eye',nx+off,4.57,.023,.035,-.183,M['Ink'],'npc')
front_rect('CH01_Teacher_Smile',nx,4.46,.055,.015,-.183,M['Trunk'],'npc')
parts=list(set(scene.objects)-before)
for ob in parts:
    bm=bmesh.new();bm.from_mesh(ob.data)
    if bm.edges and all(e.is_manifold for e in bm.edges):
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.normal_update()
        if bm.calc_volume(signed=True)<0:bmesh.ops.reverse_faces(bm,faces=list(bm.faces))
        bm.to_mesh(ob.data);ob.data.update()
    bm.free()
for o in bpy.context.selected_objects:o.select_set(False)
for o in parts:o.select_set(True)
bpy.context.view_layer.objects.active=body;bpy.ops.object.join();npc=bpy.context.object;npc.name='CH01_SchoolNPC'
set_meta(npc,'goal_visual',targetPath='Section_02/SchoolNPC')

# A flat backdrop supplies the approved sky without changing Unity's room camera settings.
set_meta(front_rect('CH01_Full_Sky_Backdrop',33,3,112,28,25,M['Sky'],'back'),'sky_backdrop')

# All closed solids point outward; all front inlays were authored towards the side camera.
closed_count=0
for ob in scene.objects:
    if ob.type!='MESH':continue
    bm=bmesh.new();bm.from_mesh(ob.data)
    if bm.edges and all(e.is_manifold for e in bm.edges):
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.normal_update()
        if bm.calc_volume(signed=True)<0:bmesh.ops.reverse_faces(bm,faces=list(bm.faces))
        bm.to_mesh(ob.data);ob.data.update();closed_count+=1
    bm.free()
bpy.context.view_layer.update()
checks=[]
for ob,src in cores:
    actual=bounds(ob);expected=expected_bounds(src)
    error=max(abs(actual[k][i]-expected[k][i]) for k in ('min','max') for i in range(3))
    checks.append({'targetPath':src['path'],'name':ob.name,'boundsErrorMetres':error,'passed':error<.00006})
assert all(x['passed'] for x in checks),[x for x in checks if not x['passed']]
npc_actual=bounds(npc);npc_expected=expected_bounds(BY_PATH['Section_02/SchoolNPC'])
assert all(npc_actual['min'][i]>=npc_expected['min'][i]-.00003 and npc_actual['max'][i]<=npc_expected['max'][i]+.00003 for i in range(3)),npc_actual
assert hashlib.sha256(SOURCE.read_bytes()).hexdigest()==source_hash
report={'success':True,'terrainCount':33,'exactCoreCount':len(cores),'checks':checks,'npcInsideOriginalBounds':True,
        'closedMeshNormalsVerified':closed_count,'sourceSampleUnchanged':True,'routeWorldX':[180,284],
        'originUnity':[199,0,40],'coordinateMapping':'Blender = Unity (x-199,z-40,y)','unityFbxRootRotationEuler':[0,180,0],
        'gapWidthsMetres':[4,8],'fixedCollidersCreated':0,'note':'Artwork only; Unity keeps original collision and gameplay.'}
(ROOT/'Geometry_Validation.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
scene['scope']='Complete childhood artwork X180–284, 33 terrain cores, 2 gates, 2 switches, 3 checkpoints, school.'
scene['unity_origin']=[199,0,40];scene['unity_fbx_root_rotation_euler']=[0,180,0]
readme=bpy.data.texts.new('README_FullLevel01');readme.write(json.dumps(report,indent=2))

# Actual side views at the game's visible height, plus one full-strip overview.
def render(cam,name,w=1920,h=1080):
    scene.camera=cam;scene.render.resolution_x=w;scene.render.resolution_y=h;scene.render.filepath=str(PREVIEW/name)
    bpy.ops.render.render(write_still=True);print('RENDER_READY '+name,flush=True)
overview=camera('CAM_FULL_Overview',(33,-70,3.5),(33,0,3.5),109)
cams=[]
for name,cx,cz in [('01_Starting_Courtyard',189.5,2.5),('02_Block_Courtyard',209.5,2.5),('03_Garden_Exit',234.5,2.5),('04_Cloud_Garden',255.5,2.4),('05_School_Approach',275.5,4.3)]:
    cam=camera('CAM_FULL_'+name,(cx-199,-50,cz),(cx-199,0,cz),11.2*16/9);cams.append(cam);render(cam,name+'.png')
render(overview,'00_Full_Route_Overview.png',6000,900)
school_cam=camera('CAM_FULL_School_ThreeQuarter',(90,-16,13),(81.0,1.5,5),13)
render(school_cam,'06_School_ThreeQuarter.png')
scene.camera=cams[1];scene.render.resolution_x=1920;scene.render.resolution_y=1080;scene.render.filepath=''
for area in bpy.context.screen.areas if bpy.context.screen else []:
    if area.type=='VIEW_3D':area.spaces.active.region_3d.view_perspective='CAMERA';area.spaces.active.shading.type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'MOL_Child_Courtyard_Full01.blend'))
print('FULL_LEVEL_COMPLETE '+str(ROOT),flush=True)
