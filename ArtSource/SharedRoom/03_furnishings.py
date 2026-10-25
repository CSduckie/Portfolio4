def duplicate(source,name,loc,col,rotation=None):
    o=source.copy();o.data=source.data;col.objects.link(o);o.name=name;o.location=loc
    if rotation is not None:o.rotation_euler.z=math.radians(rotation)
    return o

def flat_palette(obj,colors):
    image=next(n.image for n in atlas.node_tree.nodes if n.type=='TEX_IMAGE')
    pixels=list(image.pixels);w,h=image.size;uvs=obj.data.uv_layers.active
    choices=[]
    for p in obj.data.polygons:
        uv=sum((uvs.data[i].uv for i in p.loop_indices),Vector((0,0)))/len(p.loop_indices)
        i=(int(uv.y*h)%h*w+int(uv.x*w)%w)*4
        choices.append(sum(pixels[i:i+3])/3)
    obj.data.materials.clear()
    for m in colors:obj.data.materials.append(m)
    for p,v in zip(obj.data.polygons,choices):p.material_index=0 if v<.35 else 1 if v<.65 else 2 if v<.8 else 3

def rug(name,x,y,w,d,mat,col):
    o=cube(name,(x,y,.033),(w,d,.018),mat,col,.01)
    for xx in [x-w/2+.15,x+w/2-.15]:cube(name+'_Border',(xx,y,.045),(.06,d-.28,.006),M['linen'],col)
    for yy in [y-d/2+.15,y+d/2-.15]:cube(name+'_Border',(x,yy,.045),(w-.28,.06,.006),M['linen'],col)
    return o

def workbench(name,x,y,w,col):
    cube(name+'_Top',(x,y,.97),(w,1.2,.15),M['woodlight'],col,.035)
    for sx in [-1,1]:
        xx=x+sx*(w/2-.48)
        cube(name+'_Cabinet',(xx,y,.49),(.80,1.02,.82),M['sage'],col,.025)
        for z in [.35,.7]:
            cube(name+'_Drawer',(xx,y-.53,z),(.7,.045,.30),M['sage'],col,.015)
            cube(name+'_Handle',(xx,y-.58,z+.035),(.18,.07,.035),M['brass'],col,.008)
        for dy in [-.4,.4]:cube(name+'_Feet',(xx,y+dy,.10),(.65,.10,.19),M['wood'],col,.02)

def frame_art(name,x,z,w,h):
    yy=12.73
    cube(name+'_Canvas',(x,yy,z),(w,.05,h),M['linen'],decor)
    for xx in [x-w/2,x+w/2]:cube(name+'_Frame',(xx,yy-.02,z),(.07,.12,h+.1),M['woodlight'],decor,.012)
    for zz in [z-h/2,z+h/2]:cube(name+'_Frame',(x,yy-.02,zz),(w+.1,.12,.07),M['woodlight'],decor,.012)
    sun=cylinder(name+'_Sun',(x-.2,yy-.04,z+.42),w*.23,.012,M['clay'],decor,16);sun.rotation_euler.x=math.pi/2
    mesh(name+'_Hill',[(x-w*.48,yy-.055,z-h*.43),(x+w*.48,yy-.055,z-h*.43),(x+w*.1,yy-.055,z+.1)],[(0,1,2)],M['sage'],decor)
    mesh(name+'_HillLight',[(x-w*.48,yy-.06,z-h*.43),(x+w*.48,yy-.06,z-h*.43),(x-w*.2,yy-.06,z-.1)],[(0,1,2)],M['woodlight'],decor)

# Sleep corner: upholstered sage bedding on a warm timber bed.
bed=bpy.data.objects['Bed_Main'];bed.location=(-8.4,10.2,.04)
flat_palette(bed,[M['wood'],M['woodlight'],M['sage'],M['ivory']])
rug('Rug_Sleep',-8.4,8.9,6.2,6.2,M['clay'],sleep)
night=asset('SM_Prop_BedsideTable_01','Bedside_Table',(-6.25,10.3,.05),.82,2,0,sleep)
asset('SM_Prop_Lamp_01','Bedside_Lamp',(-6.25,10.3,.87),.62,2,0,sleep)
asset('SM_Prop_Book_Group_02','Bedside_Books',(-6.2,9.96,.87),.42,0,15,sleep)
asset('SM_Prop_Wardrobe_01_Combined','Wardrobe',(-3.65,12.15,.03),2.8,2,0,sleep)
frame_art('Bed_Artwork',-8.4,3.4,2.25,2.3)
# Window seat visually ties the broad window and sleeping area together.
cube('WindowBench_Base',(-12.8,6.3,.36),(1.25,5.3,.66),M['ivory'],sleep,.04)
cube('WindowBench_Cushion',(-12.8,6.3,.75),(1.22,5.25,.22),M['linen'],sleep,.10)
for yy in [4.3,6.3,8.3]:
    cube('WindowBench_Door',(-12.15,yy,.38),(.05,1.7,.47),M['sage'],sleep,.025)
    cylinder('WindowBench_Pull',(-12.10,yy,.42),.045,.045,M['brass'],sleep,8).rotation_euler.y=math.pi/2
asset('SM_Prop_Pillow_01','Window_Pillow',(-12.75,8.2,.91),.65,0,30,sleep)
asset('SM_Prop_PotPlant_01','Window_Plant',(-13.65,4.0,1.39),.68,2,0,decor)

# Matching working surfaces are kept outside the mirror's 10 x 6 clear zone.
desk=bpy.data.objects['Desk_Main'];desk.location=(7.4,-3,.04)
chair=bpy.data.objects['Chair_Reading'];chair.name='Chair_Desk';chair.location=(7.4,-4.1,.04);chair.rotation_euler.z=math.pi
bpy.data.objects.remove(bpy.data.objects['Cabinet_01'],do_unlink=True)
workbench('PreparationCabinet',-7.4,-3.0,4.2,work)
workbench('DeskSideboard',10.2,-2.7,2.0,work)
rug('Rug_LeftWork',-8.0,-3.1,5.5,4.0,M['linen'],work)
rug('Rug_RightWork',8.8,-3.4,6.0,4.6,M['linen'],work)
asset('SM_Prop_Lamp_02','Desk_Lamp',(8.25,-2.9,1.05),.75,2,-20,work)
asset('SM_Prop_BookOpen_01','Desk_OpenBook',(7.2,-3.15,1.05),.65,0,-12,work)
asset('SM_Prop_Book_Group_03','Cabinet_Books',(-8.8,-3.05,1.06),.65,0,5,work)
asset('SM_Prop_PotPlant_01','DeskSmallPlant',(10.6,-2.65,1.05),.56,2,0,work)
cube('Prop_Tray_Empty',(-6.2,-3.05,1.08),(.85,.60,.06),M['wood'],work,.035)
cube('Prop_Tray_Inlay',(-6.2,-3.05,1.115),(.72,.48,.015),M['linen'],work,.02)
asset('SM_Prop_Dresser_02_Combined','ExtraStorage',(-12.7,-7.9,.03),1.25,2,90,work)
asset('SM_Prop_Book_Group_06','Storage_Books',(-12.7,-7.9,1.3),.65,0,90,work)

# Reading cluster and a trio of bookcases along the back wall.
bookcase=bpy.data.objects['Bookshelf_01'];bookcase.location=(8.8,12.45,.03)
duplicate(bookcase,'Bookshelf_02',(7.3,12.45,.03),storage)
duplicate(bookcase,'Bookshelf_03',(10.3,12.45,.03),storage)
for i in range(5):
    asset('SM_Prop_Book_Group_0'+str(i%6+1),'Shelf_BookGroup_%02d'%i,(7.3+(i%3)*1.5,12.12,.5+(i//3)*.65),.65,0,0,storage)
sofa=bpy.data.objects['Reading_Armchair'];sofa.location=(8.5,8.0,.04)
flat_palette(sofa,[M['wood'],M['sage'],M['linen'],M['ivory']])
rug('Rug_Reading',8.2,7.5,6.4,5.0,M['sage'],storage)
asset('SM_Prop_CoffeeTable_02','Reading_CoffeeTable',(7.7,6.45,.04),.65,2,0,storage)
asset('SM_Prop_Book_Group_01','Reading_Books',(7.65,6.4,.70),.55,0,20,storage)
asset('SM_Prop_LampStanding_01','Reading_FloorLamp',(10.4,9.25,.04),2.0,2,0,storage)
asset('SM_Prop_PotPlant_03','Plant_Reading',(12.1,11.3,.04),2.3,2,0,decor)
frame_art('Reading_Artwork',4.8,3.45,1.8,2.2)

# A low memory console behind the mirror; the center remains walkable.
workbench('MemoryConsole',1.3,11.9,4.4,storage)
asset('SM_Prop_Book_Group_04','Memory_Books',(.2,11.9,1.06),.8,0,0,storage)
asset('SM_Prop_PotPlant_01','Memory_Plant',(2.6,11.85,1.06),.65,2,0,storage)
frame_art('Memory_Artwork',1.3,3.4,2.3,2.3)
duplicate(bpy.data.objects['Plant_Large'],'Plant_LeftWork',(-12.1,-1.0,.03),decor,40)
asset('SM_Prop_PotPlant_04','Plant_RightWork',(12.0,-.7,.04),1.8,2,0,decor)

# Floor marks are flush with the wood and never create a step.
for x in [-4.45,4.45]:
    for y in [-5.5,-2.5]:cube('Mirror_Clearance_Inlay',(x,y,.021),(.025,1.1,.005),M['brass'],arch)

# Named anchors make the intended clearances inspectable without exported geometry.
for name,loc in [('Anchor_PlayerStart',(0,-10,0)),('Anchor_MirrorReturn',(0,-3.8,0)),('Anchor_AgeProps_Left',(-7.4,-3,1.05)),('Anchor_AgeProps_Right',(7.4,-3,1.05))]:
    o=bpy.data.objects.new(name,None);scene.collection.objects.link(o);o.parent=root;o.location=loc;o.empty_display_size=.2
print('Furnishings complete.')
for o in scene.objects:
    if o.type=='MESH' and ('BookGroup' in o.name or o.name=='Cabinet_Books') and o.dimensions.z>.37:
        factor=.37/o.dimensions.z
        for v in o.data.vertices:v.co*=factor
for i in range(5):
    o=bpy.data.objects['Shelf_BookGroup_%02d'%i]
    o.location.y=12.40;o.location.z=.59+(i//3)*.51
next(n.image for n in atlas.node_tree.nodes if n.type=='TEX_IMAGE').pack()
