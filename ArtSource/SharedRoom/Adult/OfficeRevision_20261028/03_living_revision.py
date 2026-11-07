"""Adult-only wardrobe, bedside plant, full paper bin and red timber floor."""
import bpy, math, json, random, sys
from pathlib import Path
from mathutils import Vector, Matrix
ROOT=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/OfficeRevision_20261028')
sys.path.insert(0,str(ROOT.parent))
from adult_common import empty,box,cyl,rod,mesh,mat,world_bounds

def material(name,h,rough=.85):
    m=bpy.data.materials.get(name) or bpy.data.materials.new(name);m.use_nodes=True
    rgb=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    rgba=tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in rgb)+(1,)
    m.diffuse_color=rgba;p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=rgba;p.inputs['Roughness'].default_value=rough
    return m

def outline(name,coords,y,thick,ma,parent):
    n=len(coords);v=[(x,y+d,z) for d in (-thick/2,thick/2) for x,z in coords]
    faces=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return mesh(name,v,faces,ma,parent)

def wardrobe(s):
    root=s.objects['Adult_Archive_Root'];deleted=[]
    for o in list(s.objects):
        if o.name.startswith(('Adult_Archive_InnerFile_','Adult_Archive_InnerBox_')) or o.name in ('Adult_Archive_InnerShelf_01','Adult_Archive_InnerShelf_02'):
            deleted.append(o.name);bpy.data.objects.remove(o,do_unlink=True)
    for n in ('Adult_Archive_Door_Left','Adult_Archive_Door_Right'):
        s.objects[n]['motion_label_zh']='衣柜左门' if n.endswith('Left') else '衣柜右门'
        s.objects[n]['purpose']='Wardrobe doors; preserve original paired interaction and pivot'
    r=empty('Adult_Wardrobe_Contents',parent=root)
    rod('Adult_Wardrobe_HangingRail',(5.77,9.19,2.30),(7.66,9.19,2.30),.015,'Metal',r,12)
    for x in (5.77,7.66):cyl('Adult_Wardrobe_RailMount',(x,9.19,2.30),.038,.018,'Metal',r,16,rot=(0,math.pi/2,0))
    box('Adult_Wardrobe_TopShelf',(6.74,9.11,2.43),(1.99,.65,.045),'OakLight',r,.008)
    cloth=[material('ADULT_Cloth_Navy','384959'),material('ADULT_Cloth_Shirt','D4D6CA'),material('ADULT_Cloth_Grey','79827D'),material('ADULT_Cloth_Stone','B8B09F')]
    for i,x in enumerate([5.99,6.32,6.66,7.00,7.34,7.57]):
        y=9.17+(.025 if i%2 else 0)
        for j,(a,b) in enumerate([((x-.20,y,2.115),(x,y,2.205)),((x,y,2.205),(x+.20,y,2.115)),((x+.20,y,2.115),(x-.20,y,2.115)),((x,y,2.205),(x,y,2.285))]):
            rod(f'Adult_Wardrobe_Hanger_{i}_{j}',a,b,.007,'OakLight',r)
        if i==5:
            coords=[(x-.11,2.115),(x+.11,2.115),(x+.10,1.25),(x+.025,1.25),(x,1.88),(x-.025,1.25),(x-.10,1.25)]
        else:
            coords=[(x-.17,2.13),(x-.25,2.03),(x-.22,1.69),(x-.14,1.72),(x-.14,1.29+.055*(i%2)),(x+.14,1.29+.055*(i%2)),(x+.14,1.72),(x+.22,1.69),(x+.25,2.03),(x+.17,2.13),(x+.055,2.155),(x,2.08),(x-.055,2.155)]
        outline(f'Adult_Wardrobe_Garment_{i}',coords,y,.05,cloth[i%4],r)
        if i<5:
            rod(f'Adult_Wardrobe_Seam_{i}',(x,y-.026,1.32),(x,y-.026,2.07),.002,cloth[(i+1)%4],r,4)
            for z in [1.52,1.68,1.84,2.0]:cyl(f'Adult_Wardrobe_Button_{i}',(x,y-.029,z),.005,.003,'Paper',r,6,rot=(math.pi/2,0,0))
    for stack,x in enumerate([6.05,6.62,7.22]):
        for i in range(3 if stack!=1 else 4):
            b=box(f'Adult_Wardrobe_Folded_{stack}_{i}',(x+.006*(i%2),9.07,.867+i*.067),(.43,.40,.063),cloth[(stack+i)%4],r,.02,rot=(0,0,.02*(i-1)))
            box(f'Adult_Wardrobe_FoldEdge_{stack}_{i}',(x,8.868,.865+i*.067),(.36,.004,.008),cloth[(stack+i+1)%4],r,.001)
    return deleted

def plant_and_bedside(s):
    r=empty('Adult_Bedside_Root',(-1.53,5.38,.025),s.objects['MOL_AdultRoom_Root'])
    for x in (-.30,.30):
        for y in (-.26,.26):box('Adult_Bedside_Foot',(x,y,.08),(.065,.065,.16),'Walnut',r,.009,True)
    box('Adult_Bedside_Back',(0,.29,.47),(.67,.035,.67),'Sage',r,.006)
    for x in (-.335,.335):box('Adult_Bedside_Side',(x,0,.47),(.045,.62,.67),'OakLight',r,.008,True)
    for z in (.15,.48,.83):box('Adult_Bedside_Shelf',(0,0,z),(.71,.65,.045),'OakLight',r,.008,True)
    # A modest open bedside cupboard; no unauthored interaction implied.
    box('Adult_Bedside_FoldedLinen',(0,.02,.235),(.47,.43,.12),'Fabric',r,.025)
    p=empty('Adult_Bedside_Plant',(0,.08,.855),r)
    cyl('Adult_Bedside_Pot',(0,0,.09),.09,.18,'Terracotta',p,12,radius_top=.118)
    cyl('Adult_Bedside_PotRim',(0,0,.174),.124,.025,'Terracotta',p,12)
    cyl('Adult_Bedside_Soil',(0,0,.188),.108,.006,'Walnut',p,12)
    green=material('ADULT_Bedside_Leaf','657B4E');light=material('ADULT_Bedside_LeafLight','8C9D67')
    for i in range(9):
        a=i*2.39996;h=.23+(i%3)*.055;tip=Vector((math.cos(a)*(.18+.025*(i%2)),math.sin(a)*.18,h+.13))
        start=Vector((0,0,.184));mid=start.lerp(tip,.52);rod('Adult_Bedside_Stem',start,mid,.0035,green,p,6)
        side=Vector((-math.sin(a),math.cos(a),0))*.048;ridge=mid.lerp(tip,.5)+Vector((0,0,.025))
        mesh(f'Adult_Bedside_Leaf_{i}',[mid,mid.lerp(tip,.46)+side,tip,mid.lerp(tip,.46)-side,ridge],[(0,1,4),(1,2,4),(2,3,4),(3,0,4)],green if i%2 else light,p)
    return r

def trash(s):
    r=s.objects['Adult_WasteBasket'];rng=random.Random(228)
    # Replace block-like old papers with faceted crumpled ones, retaining their names.
    originals=[o for o in r.children if o.name.startswith('Adult_WastePaper_')]
    for o in originals:bpy.data.objects.remove(o,do_unlink=True)
    for i in range(54):
        layer=i//9;j=i%9;a=j*math.tau/8 if j<8 else 0;rad=(.10+.012*layer) if j<8 else .02
        pos=(math.cos(a)*rad,math.sin(a)*rad,.11+layer*.077+rng.uniform(-.012,.012))
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=1)
        o=bpy.context.object;o.name=f'Adult_WastePaper_{i:02d}';o.parent=r;o.location=pos
        o.scale=(rng.uniform(.065,.085),rng.uniform(.055,.08),rng.uniform(.05,.07))
        for v in o.data.vertices:v.co*=rng.uniform(.83,1.14)
        o.rotation_euler=(rng.random(),rng.random(),rng.random()*6)
        o.data.materials.append(mat('Paper' if i%5 else 'PaperEdge'));o['unity_collider']='none'
    # Two creased receipt sheets emerge from the full bin, without littering the floor.
    for i in range(2):
        x=-.07+i*.14;y=.035-i*.07;z=.53+i*.02
        vs=[(x-.055,y-.055,z-.05),(x,y-.055,z+.035),(x+.055,y-.055,z-.015),(x-.055,y+.055,z-.035),(x,y+.055,z+.048),(x+.055,y+.055,z)]
        mesh(f'Adult_WasteReceipt_{i}',vs,[(0,1,4,3),(1,2,5,4)],'Paper',r)

def floor(s):
    f=s.objects['Floor_OakPlanks'];palette=['71382F','783B30','804334','73392F','854737']
    (ROOT/'Textures').mkdir(exist_ok=True)
    # Original geometry has no UVs. Add planar longitudinal grain coordinates only.
    uv=f.data.uv_layers.get('TimberGrain') or f.data.uv_layers.new(name='TimberGrain')
    for face in f.data.polygons:
        for li in face.loop_indices:
            v=f.data.vertices[f.data.loops[li].vertex_index].co
            uv.data[li].uv=(v.x/2.1,v.y/.36)
    for i,h in enumerate(palette):
        m=material(f'ADULT_Redwood_{i:02d}',h,.62);f.data.materials[i]=m
        size=256;im=bpy.data.images.new(f'Adult_Redwood_{i:02d}_Albedo',size,size,alpha=True)
        base=[int(h[j:j+2],16)/255 for j in (0,2,4)];pixels=[]
        for y in range(size):
            for x in range(size):
                u=x/size;v=y/size
                bend=.7*math.sin(math.tau*u)+.25*math.sin(math.tau*(2*u+v))
                wave=math.sin(math.tau*(v*33)+bend)
                fine=math.sin(math.tau*(v*71)+bend*.55)
                shade=.96+.052*wave+.018*fine+.026*math.sin(math.tau*(v*5+u))
                pixels.extend([min(1,c*shade) for c in base]+[1])
        im.pixels.foreach_set(pixels);im.filepath_raw=str(ROOT/'Textures'/f'Adult_Redwood_{i:02d}_Albedo.png');im.file_format='PNG';im.save();im.pack()
        p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=im;tex.extension='REPEAT'
        m.node_tree.links.new(tex.outputs['Color'],p.inputs['Base Color']);m['textureUse']='sRGB baseColor; UV TimberGrain; scale1, offset0; apply material color white when albedo assigned'
    edge=material('ADULT_Redwood_Edge','593026',.67)
    for n in ('Floor_Substrate','Floor_Fascia'):
        o=s.objects[n];o.data.materials.clear();o.data.materials.append(edge)
        for p in o.data.polygons:p.material_index=0
    f['finish']='Original plank geometry/proportions; reddish timber palette restored, exportable longitudinal UV grain'

def apply(s):
    assert s.name=='MOL_AdultOffice'
    if s.get('office_living_revision')=='20261028':return
    before=set(s.objects.keys());removed=wardrobe(s);plant_and_bedside(s);trash(s);floor(s)
    s['office_living_revision']='20261028';s['adult_room_version']=9
    s['adult_style_revision']='Warm low-poly adult office; lived-in solitary overtime'
    bpy.context.view_layer.update()
    result={'removedSourceNames':removed,'newSourceNames':sorted(set(s.objects.keys())-before),'wardrobeDoorsPreserved':['Adult_Archive_Door_Left','Adult_Archive_Door_Right'],'floorGeometryUnchanged':True,'floorUVAdded':'TimberGrain','lifeDirection':'Single adult working overtime; moderate desk clutter, clear circulation'}
    (ROOT/'QA/Living_Changes.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    return {'newObjects':len(result['newSourceNames']),'replacedArchiveObjects':len(removed),'garments':6,'foldedClothes':10,'paperFillPieces':54}
