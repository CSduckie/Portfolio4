"""Enclosed compact room: rear-left bed/window, blue half walls, white writing desk."""
import bpy, pathlib, json, math
from mathutils import Vector

BASE=pathlib.Path('E:/Portfolio4/ArtSource/SharedRoom')
OUT=BASE/'Compact'
scene=bpy.context.scene
assert scene.name.startswith('MOL_SharedRoom_Compact'), scene.name
root=scene.objects['MOL_SharedRoom_Root']
H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
H.update(scene=scene,root=root)
cube=H['cube'];material=H['material'];aim=H['aim']
arch=bpy.data.collections['01_Architecture'];close=bpy.data.collections['02_Closure_Front_Right_Ceiling']
work=bpy.data.collections['05_WorkAndProps']
plaster=bpy.data.materials['MOL_WarmPlaster'];ivory=bpy.data.materials['MOL_IvoryTrim']
wood=bpy.data.materials['MOL_HoneyOak'];brass=bpy.data.materials['MOL_BrushedBrass']
blue=material('MOL_PowderBlue_Wall',(.18,.36,.58),.72)
white=material('MOL_Desk_PaintedWhite',(.86,.88,.90),.48)
gap=material('MOL_Desk_Recess',(.16,.22,.29),.75)
glass=material('MOL_Window_Glass',(.86,.94,1.0),.09)
gp=next(n for n in glass.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
gp.inputs[3].default_value=1.45
gp.inputs[19].default_value=.94

# The rear-left window now has actual sealed glazing and no overlapping frame faces.
for o in list(arch.objects):
    if o.name.startswith(('Wall_West_','Window_','Dado_')): bpy.data.objects.remove(o,do_unlink=True)
for o in list(close.objects):
    if o.name.startswith('Dado_'):bpy.data.objects.remove(o,do_unlink=True)
for a,b in [(-3.5,.45),(3.25,3.5)]:
    cube('Wall_West_Solid',(-4.11,(a+b)/2,1.6),(.22,b-a,3.2),plaster,arch)
cube('Wall_West_BelowWindow',(-4.11,1.85,.725),(.22,2.8,1.45),plaster,arch)
cube('Wall_West_AboveWindow',(-4.11,1.85,3.025),(.22,2.8,.35),plaster,arch)
for y in [.45,1.85,3.25]:cube('Window_Mullion',(-4.02,y,2.15),(.16,.09,1.49),ivory,arch,.009)
for z in [1.45,2.15,2.85]:
    for a,b in [(.495,1.805),(1.895,3.205)]:
        cube('Window_Rail',(-4.02,(a+b)/2,z),(.16,b-a,.09),ivory,arch,.008)
cube('Window_Sill',(-3.93,1.85,1.435),(.38,3.02,.10),wood,arch,.015)
pane=cube('Window_Glass_Closed',(-4.125,1.85,2.15),(.025,2.81,1.41),glass,arch)
pane['purpose']='Closed glazing covering the entire rear-left window aperture.'
pane['unity_note']='Use a glass material and a solid window collision surface when integrating.'

# Approximately half-height blue wall finish, independent of furniture materials.
cube('Dado_North',(0,3.465,.70),(8,.05,1.40),blue,arch)
cube('Dado_Cap_North',(0,3.42,1.415),(8,.14,.06),ivory,arch,.008)
for side,col in [(-1,arch),(1,close)]:
    cube('Dado_Side',(side*3.965,-.025,.70),(.05,6.85,1.40),blue,col)
    cube('Dado_Cap_Side',(side*3.93,-.025,1.415),(.14,6.79,.06),ivory,col,.008)
for a,b in [(-4,-.68),(.68,4)]:
    cube('Dado_South',((a+b)/2,-3.465,.70),(b-a,.05,1.40),blue,close)
    cube('Dado_Cap_South',((a+b)/2,-3.42,1.415),(b-a,.14,.06),ivory,close,.008)

# Continuous solid shell seams and overlapping door stops prevent light leaks.
for o in scene.objects:
    if o.name.startswith(('Wall_','Ceiling','Floor_Substrate')):
        for mod in list(o.modifiers):
            if mod.type=='BEVEL':o.modifiers.remove(mod)
leaf=scene.objects['Door_Leaf'];leaf.dimensions=(1.13,.10,2.27);leaf.location.z=1.125
leaf.data.materials.clear();leaf.data.materials.append(white)
scene.objects['Door_Header'].dimensions.x=1.10
for o in close.objects:
    if o.name.startswith('Door_Jamb'):
        o.dimensions.z=2.37;o.location.z=1.185
for o in close.objects:
    if o.name.startswith('Door_Panel'):
        o.data.materials.clear();o.data.materials.append(white)
for x in [-.55,.55]:cube('Door_Stop',(x,-3.515,1.13),(.10,.08,2.28),ivory,close)
cube('Door_Stop_Header',(0,-3.515,2.25),(1.20,.08,.10),ivory,close)
cube('Door_Threshold',(0,-3.56,.025),(1.13,.28,.04),wood,close,.006)

scene.objects['Bed_Main'].location=(-2.65,2.0,.025)

# Purpose-built writing desk: slender top, three-drawer pedestal, open knee space.
old=scene.objects.get('Desk_Main')
if old:bpy.data.objects.remove(old,do_unlink=True)
for o in list(work.objects):
    if o.name.startswith('WritingDesk_'):bpy.data.objects.remove(o,do_unlink=True)
desk_root=bpy.data.objects.new('Desk_Main',None);work.objects.link(desk_root);desk_root.parent=root
desk_root.location=(2.60,2.75,.015)
desk_root['purpose']='White writing desk, three right-hand drawers and open knee space.'
def part(name,loc,size,mat,bevel=.008):
    o=cube('WritingDesk_'+name,(2.60+loc[0],2.75+loc[1],.015+loc[2]),size,mat,work,bevel)
    world=o.matrix_world.copy();o.parent=desk_root;o.matrix_world=world
    return o
part('Top',(0,0,.765),(2.05,.80,.07),white,.018)
part('Top_Edge',(0,0,.715),(1.98,.74,.025),wood,.006)
part('Pedestal',(.72,.025,.385),(.49,.67,.65),white,.012)
part('Drawer_Recess',(.72,-.32,.41),(.455,.018,.57),gap,.002)
for i,z in enumerate([.235,.420,.605]):
    part('Drawer_%d'%(i+1),(.72,-.347,z),(.435,.055,.165),white,.006)
    part('Handle_%d'%(i+1),(.72,-.386,z+.025),(.14,.035,.018),brass,.005)
for yy in [-.28,.28]:part('Left_Leg',(-.90,yy,.365),(.065,.065,.73),white,.009)
part('Back_Apron',(-.17,.32,.645),(1.48,.055,.12),white,.005)
for yy in [-.25,.25]:
    for xx in [.55,.89]:part('Pedestal_Foot',(xx,yy,.045),(.065,.065,.09),wood,.008)
chair=scene.objects['Chair_Desk'];chair.location=(2.30,1.96,.025)
chair.data=chair.data.copy();chair.data.materials.clear();chair.data.materials.append(white)
for poly in chair.data.polygons:poly.material_index=0

# Lighting remains warm while the blue paint and white furniture stay legible.
lamp=scene.objects['Window_SoftLight'];lamp.location=(-3.80,1.85,2.55);aim(lamp,(0,0,.7));lamp.data.energy=210
scene.objects['Interior_Bounce_Front'].data.energy=100
scene.objects['Interior_Bounce_Rear'].data.energy=100
for o in scene.objects:
    if o.type=='LIGHT' and o.data.type=='AREA':
        o.data.specular_factor=0
        if hasattr(o,'visible_glossy'):o.visible_glossy=False

# Normal opening state is inside the complete room, not outside its front wall.
interior=scene.objects['Camera_Interior'];interior.location=(.25,-3.1,1.75);aim(interior,(-.1,1.2,1.35));interior.data.lens=20
overview=scene.objects['Camera_Overview'];overview.location=(10,-13,11.3);aim(overview,(0,0,1.15));overview.data.ortho_scale=12.8
scene.camera=interior
for layer in scene.view_layers:
    layer.use=(layer.name=='Complete_Room')
    if layer.name=='Complete_Room':layer.layer_collection.children[close.name].exclude=False
if bpy.context.window:bpy.context.window.view_layer=scene.view_layers['Complete_Room']
for area in (bpy.context.screen.areas if bpy.context.screen else []):
    if area.type=='VIEW_3D':
        sp=area.spaces.active;sp.region_3d.view_perspective='CAMERA';sp.region_3d.view_camera_zoom=8
        sp.shading.type='MATERIAL';sp.shading.use_scene_lights=True;sp.shading.use_scene_world=True;sp.overlay.show_overlays=False
root['layout_version']='Enclosed compact room: rear-left bed and glazed window, white writing desk, blue half walls'
scene['presentation_note']='Complete_Room is the default enclosed room. Presentation_Cutaway is a preview layer only; never omit the closure collection from game export.'
scene['room_enclosure']='Four solid walls, ceiling, floor, closed door with stops, and glazed window.'
scene.render.resolution_x=1500;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.cycles.samples=64
scene.render.filepath=str(OUT/'Room_Blue_Interior.png')
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MirrorOfLife_SharedRoom_Blue.blend'))
bpy.app.driver_namespace['MOL_BLUE_OUT']=str(OUT)
print(json.dumps({'scene':scene.name,'objects':len(scene.objects),'default_layer':'Complete_Room','file':bpy.data.filepath},ensure_ascii=False))
