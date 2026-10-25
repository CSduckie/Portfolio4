def build_architecture():
    cube('Floor_Substrate',(0,0,-.2),(28.5,26.5,.4),M['dark'],arch,.08)
    cube('Floor_Fascia',(0,0,-.27),(28.6,26.6,.22),M['clay'],arch,.05)
    random.seed(12)
    woods=[material('MOL_FloorOak_%02d'%i,(.49+i*.018,.34+i*.013,.20+i*.01)) for i in range(5)]
    verts=[];faces=[];mats=[]
    def plank(x,y,w,d,mi):
        start=len(verts); z=.015;h=.08
        verts.extend([(x-w/2,y-d/2,z-h),(x+w/2,y-d/2,z-h),(x+w/2,y+d/2,z-h),(x-w/2,y+d/2,z-h),
                      (x-w/2,y-d/2,z),(x+w/2,y-d/2,z),(x+w/2,y+d/2,z),(x-w/2,y+d/2,z)])
        for f in [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:faces.append(tuple(start+j for j in f));mats.append(mi)
    for row in range(40):
        y=-12.675+row*.65;start=-14
        cuts=[-14]+[x for x in [-16+(row%2)*1.75+i*3.5 for i in range(10)] if -14<x<14]+[14]
        for a,b in zip(cuts[:-1],cuts[1:]):plank((a+b)/2,y,b-a-.018,.632,random.randrange(5))
    o=mesh('Floor_OakPlanks',verts,faces,None,arch)
    for m in woods:o.data.materials.append(m)
    for p,mi in zip(o.data.polygons,mats):p.material_index=mi
    for x in [-13.7,13.7]:cube('Floor_Edge_Inlay',(x,0,.021),(.035,25.4,.008),M['dark'],arch)
    for y in [-12.7,12.7]:cube('Floor_Edge_Inlay',(0,y,.021),(27.4,.035,.008),M['dark'],arch)
    # Main rear wall and left wall with a true window aperture.
    cube('Wall_North',(0,13.18,2.75),(28.7,.36,5.5),M['plaster'],arch,.025)
    for a,b in [(-13,2.2),(10.8,13)]:cube('Wall_West_Solid',(-14.18,(a+b)/2,2.75),(.36,b-a,5.5),M['plaster'],arch,.025)
    cube('Wall_West_BelowWindow',(-14.18,6.5,.65),(.36,8.6,1.3),M['plaster'],arch)
    cube('Wall_West_AboveWindow',(-14.18,6.5,5.2),(.36,8.6,.6),M['plaster'],arch)
    cube('Wall_East',(14.18,0,2.75),(.36,26.7,5.5),M['plaster'],close,.025)
    # South wall has a decorative entrance opening, with closed door.
    for a,b in [(-14,-1),(1,14)]:cube('Wall_South',( (a+b)/2,-13.18,2.75),(b-a,.36,5.5),M['plaster'],close,.025)
    cube('Wall_South_Lintel',(0,-13.18,4.3),(2,.36,2.4),M['plaster'],close)
    cube('Door_Leaf',(0,-13.13,1.55),(1.9,.16,3.1),M['sage'],close,.03)
    for x in [-1.1,1.1]:cube('Door_Jamb',(x,-12.94,1.65),(.18,.22,3.3),M['ivory'],close,.025)
    cube('Door_Header',(0,-12.94,3.3),(2.38,.22,.18),M['ivory'],close,.025)
    for z in [.85,2.25]:cube('Door_Panel',(0,-13.02,z),(1.45,.08,1.05),M['sage'],close,.025)
    cylinder('Door_Knob',(.66,-12.89,1.5),.07,.16,M['brass'],close,12).rotation_euler.x=math.pi/2
    cube('Ceiling',(0,0,5.7),(28.7,26.7,.32),M['ivory'],close,.02)
    for x in [-8,0,8]:cube('Ceiling_Beam',(x,0,5.44),(.25,26,.24),M['woodlight'],close,.025)
    # Muted painted dado and restrained panel rhythm, no ornate details.
    cube('Dado_North',(0,12.96,.62),(28,.08,1.22),M['sage'],arch)
    cube('Skirting_North',(0,12.88,.16),(28,.16,.28),M['woodlight'],arch,.025)
    cube('Dado_Cap_North',(0,12.85,1.25),(28,.20,.09),M['ivory'],arch,.015)
    for x in [-12,-9,-6,-3,0,3,6,9,12]:cube('Dado_Batten_North',(x,12.88,.64),(.06,.07,1.10),M['ivory'],arch,.01)
    cube('Dado_West',(-13.96,0,.62),(.08,26,1.22),M['sage'],arch)
    cube('Skirting_West',(-13.88,0,.16),(.16,26,.28),M['woodlight'],arch,.025)
    cube('Dado_Cap_West',(-13.85,0,1.25),(.20,26,.09),M['ivory'],arch,.015)
    for y in [-12,-9,-6,-3,0,3,6,9,12]:cube('Dado_Batten_West',(-13.88,y,.64),(.07,.06,1.10),M['ivory'],arch,.01)
    for x,c in [(14,close)]:
        cube('Dado_East',(13.96,0,.62),(.08,26,1.22),M['sage'],c)
        cube('Skirting_East',(13.88,0,.16),(.16,26,.28),M['woodlight'],c,.025)
        cube('Dado_Cap_East',(13.85,0,1.25),(.20,26,.09),M['ivory'],c,.015)
    for a,b in [(-14,-1.2),(1.2,14)]:
        cube('Dado_South',((a+b)/2,-12.96,.62),(b-a,.08,1.22),M['sage'],close)
        cube('Skirting_South',((a+b)/2,-12.88,.16),(b-a,.16,.28),M['woodlight'],close,.025)
    cube('Cornice_North',(0,12.90,5.22),(28,.32,.16),M['ivory'],arch,.025)
    cube('Cornice_West',(-13.90,0,5.22),(.32,26,.16),M['ivory'],arch,.025)
    cube('Cornice_East',(13.90,0,5.22),(.32,26,.16),M['ivory'],close,.025)
    cube('Cornice_South',(0,-12.90,5.22),(28,.32,.16),M['ivory'],close,.025)
    # Large, three-bay west window. Open apertures admit real directional light.
    for y in [2.2,5.05,7.95,10.8]:cube('Window_Mullion',(-14.02,y,3.1),(.22,.14,3.8),M['ivory'],arch,.015)
    for z in [1.3,3.5,4.9]:cube('Window_Horizontal',(-14.02,6.5,z),(.22,8.75,.12),M['ivory'],arch,.015)
    cube('Window_DeepSill',(-13.7,6.5,1.29),(.9,9.15,.18),M['woodlight'],arch,.035)
    for y in [1.95,11.05]:cube('Window_OuterTrim',(-13.91,y,3.1),(.25,.18,4),M['ivory'],arch,.02)
    cube('Window_OuterHeader',(-13.91,6.5,5.08),(.25,9.28,.18),M['ivory'],arch,.02)
    # Gentle folded drapes; faceted meshes keep the low-poly language.
    for yc in [2.65,10.35]:
        v=[];f=[]
        for j in range(9):
            yy=yc-.6+j*.15;xx=-13.65+(.12 if j%2 else -.12)
            v.extend([(xx,yy,4.93),(xx+.035,yy,1.05+(.06 if j%2 else 0))])
        for j in range(8):f.append((2*j,2*j+1,2*j+3,2*j+2))
        mesh('Window_LinenCurtain',v,f,M['linen'],arch)
    rod('Curtain_Rail',(-13.54,1.7,5.03),(-13.54,11.3,5.03),.045,M['brass'],arch)
    # Presentation layer leaves the actual complete room available unchanged.
    scene.view_layers[0].name='Complete_Room'
    layer=scene.view_layers.new('Presentation_Cutaway')
    layer.layer_collection.children[close.name].exclude=True
    bpy.context.window.view_layer=layer
    scene['presentation_note']='Presentation_Cutaway hides front/right wall and ceiling. Complete_Room contains all enclosure parts.'

def build_mirror():
    # A separate plane with four UV corners is reserved for Unity RenderTexture.
    w=6.72;bottom=.40;top=4.10
    o=mesh('Mirror_Surface',[(-w/2,-.151,bottom),(w/2,-.151,bottom),(w/2,-.151,top),(-w/2,-.151,top)],[(0,1,2,3)],M['mirror'],mirror)
    uv=o.data.uv_layers.new(name='UVMap')
    for loop,co in zip(uv.data,[(0,0),(1,0),(1,1),(0,1)]):loop.uv=co
    o['purpose']='Replace Blender mirror preview material with the existing Unity live 2D view material.'
    o['opening_width']=6.72;o['opening_height']=3.7
    cube('Mirror_BackPanel',(0,.035,2.25),(6.95,.34,3.95),M['sage'],mirror,.06)
    for x in [-3.50,3.50]:
        cube('Mirror_Oak_Side',(x,-.06,2.25),(.28,.42,3.70),M['wood'],mirror,.055)
        cube('Mirror_InnerBrass',(x-math.copysign(.12,x),-.19,2.25),(.025,.045,3.72),M['brass'],mirror,.006)
    for z in [.26,4.24]:
        cube('Mirror_Oak_Rail',(0,-.06,z),(7.28,.42,.28),M['wood'],mirror,.055)
        cube('Mirror_InnerBrass',(0,-.19,z+(.12 if z<1 else -.12)),(6.75,.045,.025),M['brass'],mirror,.006)
    for x in [-2.8,2.8]:
        cube('Mirror_Foot',(x,.08,.12),(.40,1.30,.22),M['wood'],mirror,.065)
        cube('Mirror_Stand',(x,.16,.35),(.24,.27,.65),M['wood'],mirror,.03)
        cube('Mirror_Foot_BrassCap',(x,-.55,.10),(.42,.12,.16),M['brass'],mirror,.015)
    for x in [-2.8,-1.4,0,1.4,2.8]:cube('Mirror_BackDetail',(x,.218,2.25),(.025,.03,3.5),M['woodlight'],mirror)
    o=mesh('Mirror_Back_Emblem',[(-.4,.24,2.25),(0,.24,2.75),(.4,.24,2.25),(0,.24,1.75)],[(0,1,2,3)],M['brass'],mirror)

def presentation():
    data=bpy.data.cameras.new('Overview_Camera');enum_set(data,'type','ORTHO');data.ortho_scale=43
    cam=bpy.data.objects.new('Camera_Overview',data);cameras.objects.link(cam);cam.location=(30,-37,30);aim(cam,(0,1,1));scene.camera=cam
    data=bpy.data.cameras.new('Interior_Camera');data.lens=25
    cam2=bpy.data.objects.new('Camera_Interior',data);cameras.objects.link(cam2);cam2.location=(0,-10,2.0);aim(cam2,(0,1,2.1))
    data=bpy.data.cameras.new('Bed_Camera');data.lens=32
    cam3=bpy.data.objects.new('Camera_BedDetail',data);cameras.objects.link(cam3);cam3.location=(-3,1,4);aim(cam3,(-8,8,1.3))
    def area(name,loc,target,energy,color,size):
        d=bpy.data.lights.new(name,'AREA');d.energy=energy;d.color=color;d.shape='DISK';d.size=size
        d.specular_factor=0
        o=bpy.data.objects.new(name,d);lights.objects.link(o);o.location=loc;aim(o,target)
        if hasattr(o,'visible_glossy'): o.visible_glossy=False
        return o
    area('Window_SoftLight',(-12,6,4.7),(0,0,0),2300,(1,.86,.67),7)
    area('Ceiling_SoftFill',(0,-2,10),(0,1,0),4000,(1,.92,.80),14)
    area('Front_Fill',(0,-15,7),(0,2,1),2600,(.85,.92,1),10)
    area('Interior_Bounce_Front',(0,-5,5.15),(0,-5,0),1800,(1,.92,.8),9)
    area('Interior_Bounce_Rear',(2,7,5.15),(2,7,0),1400,(1,.92,.8),7)
    d=bpy.data.lights.new('Warm_AfternoonSun','SUN');d.energy=2.1;d.angle=math.radians(8);d.color=(1,.86,.65)
    o=bpy.data.objects.new('Warm_AfternoonSun',d);lights.objects.link(o);o.location=(-20,8,18);aim(o,(2,-3,0))
    ground=cube('Presentation_Ground',(0,0,-.55),(200,200,.1),M['linen'],lights)
    ground['presentation_only']=True
    for area0 in bpy.context.screen.areas:
        if area0.type=='VIEW_3D':
            v=area0.spaces.active;v.region_3d.view_location=(0,0,1);v.region_3d.view_distance=42;v.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
            v.shading.type='MATERIAL';v.overlay.show_overlays=False
    scene.render.filepath=OUT+'/Room_Overview.png'

build_architecture()
build_mirror()
presentation()
print('Architecture and central mirror complete; cutaway and complete room layers available.')
