"""Compact revision of the existing MOL_SharedRoom. Run once on the large version."""
import bpy, math, random, os, json
from mathutils import Vector

D = bpy.app.driver_namespace['MOL']
scene = D['scene']; root = D['root']; M = D['M']
cube = D['cube']; mesh = D['mesh']; aim = D['aim']
arch = D['arch']; close = D['close']; mirror = D['mirror']
OUT = 'E:/Portfolio4/ArtSource/SharedRoom/Compact'
os.makedirs(OUT, exist_ok=True)
assert scene.name == 'MOL_SharedRoom', 'Run only against the original large room.'

# Keep the core assets. The original large .blend remains untouched on disk.
keep = {'Bed_Main','Desk_Main','Chair_Desk'}
for col in [arch,close,D['sleep'],D['work'],D['storage'],D['decor']]:
    for obj in list(col.objects):
        if obj.name not in keep: bpy.data.objects.remove(obj,do_unlink=True)
for name in ['Anchor_AgeProps_Left','Anchor_AgeProps_Right']:
    obj=scene.objects.get(name)
    if obj: bpy.data.objects.remove(obj,do_unlink=True)

bed=scene.objects['Bed_Main'];bed.scale=(.68,)*3;bed.location=(-2.65,2.0,.025)
desk=scene.objects['Desk_Main'];desk.scale=(.76,)*3;desk.location=(2.65,2.75,.025)
chair=scene.objects['Chair_Desk'];chair.scale=(.83,)*3;chair.location=(2.65,1.85,.025)
for obj in mirror.objects:
    obj.location *= .5
    obj.scale *= .5
surface=scene.objects['Mirror_Surface']
surface['opening_width']=3.36;surface['opening_height']=1.85

# A correctly proportioned 8 x 7 room, rather than compressed furniture.
cube('Floor_Substrate',(0,0,-.12),(8.44,7.44,.24),M['dark'],arch,.035)
cube('Floor_Fascia',(0,0,-.14),(8.48,7.48,.12),M['wood'],arch,.025)
woods=[bpy.data.materials['MOL_FloorOak_%02d'%i] for i in range(5)]
random.seed(12);verts=[];faces=[];indices=[]
for row in range(20):
    y=-3.5+(row+.5)*.35
    cuts=sorted(set([-4,4]+[v for v in [-5+(row%2)*.8+i*1.6 for i in range(7)] if -4<v<4]))
    for a,b in zip(cuts[:-1],cuts[1:]):
        x=(a+b)/2;w=b-a-.008;d=.342;start=len(verts)
        verts.extend([(x-w/2,y-d/2,-.04),(x+w/2,y-d/2,-.04),(x+w/2,y+d/2,-.04),(x-w/2,y+d/2,-.04),
                      (x-w/2,y-d/2,.015),(x+w/2,y-d/2,.015),(x+w/2,y+d/2,.015),(x-w/2,y+d/2,.015)])
        mi=random.randrange(5)
        for f in [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:
            faces.append(tuple(start+j for j in f));indices.append(mi)
floor=mesh('Floor_OakPlanks',verts,faces,None,arch)
for m in woods:floor.data.materials.append(m)
for p,mi in zip(floor.data.polygons,indices):p.material_index=mi

cube('Wall_North',(0,3.61,1.6),(8.44,.22,3.2),M['plaster'],arch,.012)
for a,b in [(-3.5,-.2),(2.6,3.5)]:
    cube('Wall_West_Solid',(-4.11,(a+b)/2,1.6),(.22,b-a,3.2),M['plaster'],arch,.01)
cube('Wall_West_BelowWindow',(-4.11,1.2,.525),(.22,2.8,1.05),M['plaster'],arch)
cube('Wall_West_AboveWindow',(-4.11,1.2,3.0),(.22,2.8,.4),M['plaster'],arch)
cube('Wall_East',(4.11,0,1.6),(.22,7,3.2),M['plaster'],close,.01)
for a,b in [(-4.22,-.55),(.55,4.22)]:
    cube('Wall_South',((a+b)/2,-3.61,1.6),(b-a,.22,3.2),M['plaster'],close,.01)
cube('Wall_South_Lintel',(0,-3.61,2.725),(1.1,.22,.95),M['plaster'],close)
cube('Door_Leaf',(0,-3.58,1.115),(1.04,.10,2.23),M['sage'],close,.018)
for x in [-.60,.60]:cube('Door_Jamb',(x,-3.46,1.16),(.10,.15,2.32),M['ivory'],close,.008)
cube('Door_Header',(0,-3.46,2.32),(1.30,.15,.10),M['ivory'],close,.008)
for z in [.65,1.65]:cube('Door_Panel',(0,-3.51,z),(.8,.05,.75),M['sage'],close,.015)
cube('Door_Handle',(.38,-3.42,1.1),(.16,.08,.035),M['brass'],close,.01)
cube('Ceiling',(0,0,3.30),(8.44,7.44,.20),M['ivory'],close,.01)

# Simple sage dado and timber skirting; no additional furnishings.
cube('Dado_North',(0,3.465,.40),(8,.05,.8),M['sage'],arch)
cube('Dado_Cap_North',(0,3.42,.82),(8,.14,.06),M['ivory'],arch,.008)
cube('Skirting_North',(0,3.42,.08),(8,.14,.14),M['woodlight'],arch,.01)
for side,col in [(-1,arch),(1,close)]:
    cube('Dado_Side',(side*3.965,0,.40),(.05,6.9,.8),M['sage'],col)
    cube('Dado_Cap_Side',(side*3.93,-.025,.82),(.14,6.79,.06),M['ivory'],col,.008)
    cube('Skirting_Side',(side*3.93,-.025,.08),(.14,6.79,.14),M['woodlight'],col,.01)
for a,b in [(-4,-.68),(.68,4)]:
    cube('Dado_South',((a+b)/2,-3.465,.40),(b-a,.05,.8),M['sage'],close)
    cube('Skirting_South',((a+b)/2,-3.42,.08),(b-a,.14,.14),M['woodlight'],close,.01)
cube('Cornice_North',(0,3.44,3.03),(8,.12,.10),M['ivory'],arch,.01)
cube('Cornice_West',(-3.94,-.03,3.03),(.12,6.82,.10),M['ivory'],arch,.01)
cube('Cornice_East',(3.94,-.03,3.03),(.12,6.82,.10),M['ivory'],close,.01)
cube('Cornice_South',(0,-3.44,3.03),(8,.12,.10),M['ivory'],close,.01)

# West window is architectural; the view and daylight stay uncluttered.
for y in [-.2,1.2,2.6]:cube('Window_Mullion',(-4.02,y,1.925),(.16,.09,1.75),M['ivory'],arch,.01)
for z in [1.05,2.05,2.80]:
    for a,b in [(-.155,1.155),(1.245,2.555)]:
        cube('Window_Rail',(-4.02,(a+b)/2,z),(.16,b-a,.09),M['ivory'],arch,.01)
cube('Window_Sill',(-3.91,1.2,1.04),(.42,3.08,.10),M['woodlight'],arch,.018)

# Retune existing lights and cameras for the smaller room.
light_specs={
    'Window_SoftLight':((-3.75,1.2,2.65),(0,0,0),170,2.7),
    'Ceiling_SoftFill':((0,-.5,6),(0,0,0),600,6),
    'Front_Fill':((0,-7,4),(0,1,1),350,5),
    'Interior_Bounce_Front':((0,-1.9,3.05),(0,-1.9,0),75,3),
    'Interior_Bounce_Rear':((0,2,3.05),(0,2,0),65,3),
}
for name,(loc,target,energy,size) in light_specs.items():
    o=scene.objects[name];o.location=loc;aim(o,target);o.data.energy=energy;o.data.size=size
sun=scene.objects['Warm_AfternoonSun'];sun.data.energy=1.8
ground=scene.objects['Presentation_Ground'];ground.location.z=-.31
overview=scene.objects['Camera_Overview'];overview.location=(10,-13,10);aim(overview,(0,0,1.1));overview.data.ortho_scale=12.8
interior=scene.objects['Camera_Interior'];interior.location=(0,-3.1,1.65);aim(interior,(0,1,1.35));interior.data.lens=22
detail=scene.objects['Camera_BedDetail'];detail.location=(1.5,-1.5,2.2);aim(detail,(-2.65,2,.65));detail.data.lens=30
scene.camera=overview
scene.objects['Anchor_PlayerStart'].location=(0,-2.9,0)
scene.objects['Anchor_MirrorReturn'].location=(0,-2.35,0)
root['room_footprint']='8 x 7 Unity-scale units'
root['layout_version']='Compact revision: bed, desk and central mirror'
root['interaction_clearance']='Mirror front: x [-2.1,2.1], y [-3.2,-.4]'
scene.name='MOL_SharedRoom_Compact'
scene['revision_notes']='Only bed and desk/chair furniture retained. Mirror kept as the core gameplay object. Previous large version remains in its original file.'
for layer in scene.view_layers:layer.use=(layer.name=='Presentation_Cutaway')
if bpy.context.window: bpy.context.window.view_layer=scene.view_layers['Presentation_Cutaway']
for area in (bpy.context.screen.areas if bpy.context.screen else []):
    if area.type=='VIEW_3D':
        sp=area.spaces.active;sp.region_3d.view_location=(0,0,1.1);sp.region_3d.view_distance=13
        sp.region_3d.view_rotation=overview.rotation_euler.to_quaternion()
        sp.shading.type='MATERIAL';sp.overlay.show_overlays=False
scene.render.resolution_x=1400;scene.render.resolution_y=1100;scene.render.resolution_percentage=100
scene.cycles.samples=48;scene.render.filepath=OUT+'/Room_Compact_Overview.png'
bpy.context.view_layer.update()
D['OUT']=OUT
bpy.app.driver_namespace['MOL_COMPACT_OUT']=OUT
print(json.dumps({'scene':scene.name,'objects':len(scene.objects),'room':[8,7,3.2],
                  'bed_dimensions':list(bed.dimensions),'desk_dimensions':list(desk.dimensions),
                  'mirror_dimensions':list(surface.dimensions)},ensure_ascii=False))
