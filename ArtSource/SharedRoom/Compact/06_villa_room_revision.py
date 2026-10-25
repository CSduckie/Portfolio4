"""Open-top second-floor villa bedroom, wall mirror and expanded outer-wall window."""
import bpy, pathlib, math, random, json
from mathutils import Vector, Matrix

BASE=pathlib.Path('E:/Portfolio4/ArtSource/SharedRoom')
OUT=BASE/'VillaRoom';OUT.mkdir(exist_ok=True)
W=8.5;DEPTH=7.5;HEIGHT=3.2
hx=W/2;hy=DEPTH/2
scene=bpy.context.scene
assert scene.objects.get('WritingDesk_Top') and scene.objects.get('Mirror_Surface')
root=scene.objects['MOL_SharedRoom_Root']
H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
H.update(scene=scene,root=root)
cube=H['cube'];mesh=H['mesh'];aim=H['aim']
arch=bpy.data.collections['01_Architecture'];close=bpy.data.collections['02_Closure_Front_Right_Ceiling']
mirrors=bpy.data.collections['03_CentralMirror']
plaster=bpy.data.materials['MOL_WarmPlaster'];ivory=bpy.data.materials['MOL_IvoryTrim']
wood=bpy.data.materials['MOL_HoneyOak'];dark=bpy.data.materials['MOL_Walnut']
blue=bpy.data.materials['MOL_PowderBlue_Wall'];white=bpy.data.materials['MOL_Desk_PaintedWhite']
brass=bpy.data.materials['MOL_BrushedBrass'];glass=bpy.data.materials['MOL_Window_Glass']

# Rebuild architectural dimensions while retaining normal furniture proportions.
for col in [arch,close]:
    for o in list(col.objects):bpy.data.objects.remove(o,do_unlink=True)
close.name='02_Front_Right_Walls'
cube('Floor_Substrate',(0,0,-.14),(W+.52,DEPTH+.44,.28),dark,arch)
cube('Floor_Fascia',(0,0,-.17),(W+.56,DEPTH+.48,.12),wood,arch,.02)
woods=[bpy.data.materials['MOL_FloorOak_%02d'%i] for i in range(5)]
verts=[];faces=[];mi=[];random.seed(12)
rows=18;spacing=DEPTH/rows
for row in range(rows):
    y=-hy+(row+.5)*spacing
    cuts=sorted(set([-hx,hx]+[v for v in [-hx-1.6+(row%2)*.8+i*1.6 for i in range(int(W/1.6)+4)] if -hx<v<hx]))
    for a,b in zip(cuts[:-1],cuts[1:]):
        x=(a+b)/2;w=b-a-.008;d=spacing-.008;off=len(verts)
        verts.extend([(x-w/2,y-d/2,-.045),(x+w/2,y-d/2,-.045),(x+w/2,y+d/2,-.045),(x-w/2,y+d/2,-.045),
                      (x-w/2,y-d/2,.015),(x+w/2,y-d/2,.015),(x+w/2,y+d/2,.015),(x-w/2,y+d/2,.015)])
        shade=random.randrange(5)
        for f in [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:
            faces.append(tuple(off+i for i in f));mi.append(shade)
floor=mesh('Floor_OakPlanks',verts,faces,None,arch)
for mat in woods:floor.data.materials.append(mat)
for p,i in zip(floor.data.polygons,mi):p.material_index=i

# Four walls only. The thicker west wall is the villa's exterior-facing wall.
cube('Wall_North',(-.05,hy+.11,1.6),(W+.54,.22,HEIGHT),plaster,arch)
cube('Wall_East',(hx+.11,0,1.6),(.22,DEPTH,HEIGHT),plaster,close)
for a,b in [(-hx-.32,-.55),(.55,hx+.22)]:
    cube('Wall_South',((a+b)/2,-hy-.11,1.6),(b-a,.22,HEIGHT),plaster,close)
cube('Wall_South_Lintel',(0,-hy-.11,2.725),(1.1,.22,.95),plaster,close)

window_w=3.6;window_low=.95;window_high=2.90
end=hy-.45;start=end-window_w;center=(start+end)/2
for a,b in [(-hy,start),(end,hy)]:
    cube('Wall_West_Solid',(-hx-.16,(a+b)/2,1.6),(.32,b-a,HEIGHT),plaster,arch)
cube('Wall_West_BelowWindow',(-hx-.16,center,window_low/2),(.32,window_w,window_low),plaster,arch)
cube('Wall_West_AboveWindow',(-hx-.16,center,(window_high+HEIGHT)/2),(.32,window_w,HEIGHT-window_high),plaster,arch)

# Wide three-bay villa window, continuous glass, deep reveal and exterior sill.
ys=[start,start+window_w/3,start+2*window_w/3,end]
for y in ys: cube('Window_Mullion',(-hx-.025,y,(window_low+window_high)/2),(.18,.075,window_high-window_low+.075),white,arch,.008)
for z in [window_low,2.28,window_high]:
    for a,b in zip(ys[:-1],ys[1:]):
        cube('Window_Rail',(-hx-.025,(a+b)/2,z),(.18,b-a-.075,.075),white,arch,.006)
cube('Window_InnerSill',(-hx+.07,center,window_low-.015),(.52,window_w+.16,.10),wood,arch,.012)
cube('Window_OuterSill',(-hx-.32,center,window_low-.04),(.32,window_w+.20,.12),ivory,arch,.012)
for y in [start-.075,end+.075]:
    cube('Window_Reveal_Trim',(-hx-.015,y,1.925),(.12,.075,2.13),ivory,arch,.006)
cube('Window_OuterHeader',(-hx-.335,center,2.98),(.08,window_w+.20,.13),ivory,arch,.008)
pane=cube('Window_Glass_Closed',(-hx-.16,center,1.925),(.025,window_w+.01,1.96),glass,arch)
pane['purpose']='Large closed outer-wall window of a second-floor villa bedroom.'
gp=next(n for n in glass.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
gp.inputs[2].default_value=.12

# Powder-blue half walls step down beneath the lower window sill.
cube('Dado_North',(0,hy-.035,.70),(W,.05,1.40),blue,arch)
cube('Dado_Cap_North',(0,hy-.08,1.415),(W,.14,.06),ivory,arch,.006)
cube('Skirting_North',(0,hy-.08,.08),(W,.14,.14),wood,arch,.008)
cube('Dado_East',(hx-.035,0,.70),(.05,DEPTH-.14,1.40),blue,close)
cube('Dado_Cap_East',(hx-.07,-.025,1.415),(.14,DEPTH-.21,.06),ivory,close,.006)
cube('Skirting_East',(hx-.07,-.025,.08),(.14,DEPTH-.21,.14),wood,close,.008)
for a,b in [(-hy+.07,start-.075),(end+.075,hy-.14)]:
    if b>a:
        cube('Dado_West_Solid',(-hx+.035,(a+b)/2,.70),(.05,b-a,1.40),blue,arch)
        cube('Dado_Cap_West',(-hx+.07,(a+b)/2,1.415),(.14,b-a,.06),ivory,arch,.006)
cube('Dado_UnderWindow',(-hx+.035,center,.455),(.05,window_w+.15,.91),blue,arch)
cube('Skirting_West',(-hx+.07,-.025,.08),(.14,DEPTH-.21,.14),wood,arch,.008)
for a,b in [(-hx,-.68),(.68,hx)]:
    cube('Dado_South',((a+b)/2,-hy+.035,.70),(b-a,.05,1.40),blue,close)
    cube('Dado_Cap_South',((a+b)/2,-hy+.08,1.415),(b-a,.14,.06),ivory,close,.006)
    cube('Skirting_South',((a+b)/2,-hy+.08,.08),(b-a,.14,.14),wood,close,.008)
cube('Cornice_North',(0,hy-.06,3.03),(W,.12,.10),ivory,arch,.008)
cube('Cornice_West',(-hx+.06,-.03,3.03),(.12,DEPTH-.18,.10),ivory,arch,.008)
cube('Cornice_East',(hx-.06,-.03,3.03),(.12,DEPTH-.18,.10),ivory,close,.008)
cube('Cornice_South',(0,-hy+.06,3.03),(W,.12,.10),ivory,close,.008)

# Hall-side door retained; no roof or ceiling object is created.
cube('Door_Leaf',(0,-hy-.08,1.125),(1.13,.10,2.27),white,close,.008)
for x in [-.60,.60]:cube('Door_Jamb',(x,-hy+.04,1.185),(.10,.15,2.37),ivory,close,.006)
cube('Door_Header',(0,-hy+.04,2.32),(1.10,.15,.10),ivory,close,.006)
for z in [.65,1.65]:cube('Door_Panel',(0,-hy-.01,z),(.8,.05,.75),white,close,.012)
cube('Door_Handle',(.38,-hy+.08,1.1),(.16,.08,.035),brass,close,.008)
for x in [-.55,.55]:cube('Door_Stop',(x,-hy-.015,1.13),(.10,.08,2.28),ivory,close)
cube('Door_Stop_Header',(0,-hy-.015,2.25),(1.20,.08,.10),ivory,close)
cube('Door_Threshold',(0,-hy-.06,.025),(1.13,.28,.04),wood,close,.006)

scene.objects['Bed_Main'].location=(-hx+1.35,hy-1.45,.025)
scene.objects['Desk_Main'].location=(hx-1.40,hy-.75,.015)
scene.objects['Chair_Desk'].location=(hx-1.70,hy-1.54,.025)

# Transfer the complete framed mirror as a group onto the right wall.
for o in list(mirrors.objects):
    if o.name.startswith(('Mirror_Foot','Mirror_Stand','Mirror_BackDetail','Mirror_Back_Emblem')):bpy.data.objects.remove(o,do_unlink=True)
mount=bpy.data.objects.new('Mirror_WallMount',None);mirrors.objects.link(mount);mount.parent=root
mount.location=(hx-.17,-.65,.18);mount.rotation_euler.z=-math.pi/2
bpy.context.view_layer.update()
for o in list(mirrors.objects):
    if o==mount:continue
    old=o.matrix_world.copy();o.parent=mount;o.matrix_parent_inverse=Matrix.Identity(4);o.matrix_basis=old
mount['purpose']='Wall mirror on the right wall, facing inward (-X). Freestanding feet removed.'

scene.objects['Anchor_PlayerStart'].location=(0,-hy+.7,0)
scene.objects['Anchor_MirrorReturn'].location=(hx-2.35,-.65,0)
root['room_footprint']=f'{W:g} x {DEPTH:g} Unity-scale units'
root['layout_version']='Villa second-floor outer bedroom; open top, large left window, right-wall mirror'
root['mirror_front']='Blender -X'
root['floor_placement']='Room-local floor is z=0. Place the whole module on the second-floor level in Unity.'
root['interaction_clearance']='Open center, approach the mirror from the left; no longer use the former center-mirror return point.'
scene.name='MOL_VillaBedroom'
scene['room_enclosure']='Four walls, floor, closed door and glazing. No ceiling or roof by design.'
scene['presentation_note']='Default overview uses all four walls and no ceiling. Cutaway is optional only.'
scene['setting']='A villa second-floor bedroom facing the exterior on its left side.'

lamp=scene.objects['Window_SoftLight'];lamp.location=(-hx+.2,center,2.6);aim(lamp,(0,0,.4));lamp.data.energy=160;lamp.data.size=3.2
scene.objects['Ceiling_SoftFill'].data.energy=300
scene.objects['Front_Fill'].data.energy=200
scene.objects['Interior_Bounce_Front'].data.energy=45
scene.objects['Interior_Bounce_Rear'].data.energy=45
for o in scene.objects:
    if o.type=='LIGHT' and o.data.type=='AREA':
        o.data.specular_factor=0
        if hasattr(o,'visible_glossy'):o.visible_glossy=False
        if hasattr(o,'visible_transmission'):o.visible_transmission=False
overview=scene.objects['Camera_Overview'];overview.location=(-8.5,-12,15);aim(overview,(0,0,1.0));overview.data.ortho_scale=14.0
interior=scene.objects['Camera_Interior'];interior.location=(-.4,-hy+.45,1.7);aim(interior,(.15,.7,1.15));interior.data.lens=19
scene.camera=overview
for layer in scene.view_layers:
    layer.use=(layer.name=='Complete_Room')
    if layer.name=='Complete_Room':layer.layer_collection.children[close.name].exclude=False
if bpy.context.window:bpy.context.window.view_layer=scene.view_layers['Complete_Room']
for area in (bpy.context.screen.areas if bpy.context.screen else []):
    if area.type=='VIEW_3D':
        sp=area.spaces.active;sp.region_3d.view_perspective='CAMERA';sp.region_3d.view_camera_zoom=6
        sp.shading.type='MATERIAL';sp.shading.use_scene_lights=True;sp.shading.use_scene_world=True;sp.overlay.show_overlays=False
scene.render.resolution_x=1400;scene.render.resolution_y=1200;scene.render.resolution_percentage=100
scene.cycles.samples=48;scene.render.filepath=str(OUT/'VillaRoom_Overview.png')
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MirrorOfLife_VillaRoom.blend'))
print(json.dumps({'scene':scene.name,'objects':len(scene.objects),'room':[W,DEPTH,HEIGHT],
                  'window':[window_w,window_high-window_low],'ceiling_objects':[o.name for o in scene.objects if o.type=='MESH' and ('Ceiling' in o.name or 'Roof' in o.name)],
                  'file':bpy.data.filepath},ensure_ascii=False))
