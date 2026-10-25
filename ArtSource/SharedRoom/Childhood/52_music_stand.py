"""Add one static folding music stand beside the violin case; no Unity writes."""
import bpy, json, math, shutil
from pathlib import Path
from mathutils import Vector, Matrix

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
OUT = BASE/'UnityMusicStand'
REPORT = Path('E:/Portfolio4/Documentation/Verification/ChildhoodPhase2_20261021')
NAME = 'Child_MusicStand_Root'

def bounds(root):
    pts=[o.matrix_world@v.co for o in [root,*root.children_recursive] if o.type=='MESH' for v in o.data.vertices]
    lo=Vector([min(p[i] for p in pts) for i in range(3)])
    hi=Vector([max(p[i] for p in pts) for i in range(3)])
    return lo,hi

def run():
    scene=bpy.context.scene
    assert scene.name=='MOL_ChildhoodBedroom'
    assert Path(bpy.data.filepath).resolve()==(BASE/'MirrorOfLife_ChildhoodRoom.blend').resolve()
    assert NAME not in bpy.data.objects, 'Music stand already exists; inspect before rerunning.'
    backup=BASE/'MirrorOfLife_ChildhoodRoom_PreMusicStand_52.blend'
    assert not backup.exists(), 'Backup already exists; inspect before rerunning.'
    shutil.copy2(bpy.data.filepath,backup)
    original_names=set(o.name for o in scene.objects)
    original_actions=set(a.name for a in bpy.data.actions)
    collection=bpy.data.collections.new('35_Childhood_MusicStand')
    scene.collection.children.link(collection)
    root=bpy.data.objects.new(NAME,None); collection.objects.link(root)
    root.parent=scene.objects['MOL_SharedRoom_Root']
    root.location=(2.72,-5.83,.015)
    root.rotation_euler=(math.radians(12),0,math.radians(-4))
    root['unity_additive_export']=True
    root['description']='Foldable metal music stand, leaning beside violin case; static decoration.'
    paint=bpy.data.materials['CHILD_GameConsole_Charcoal']
    metal=bpy.data.materials['CHADD_Violin_Strings']
    brass=bpy.data.materials['MOL_BrushedBrass']
    def mesh(name,verts,faces,material):
        data=bpy.data.meshes.new('Child_MusicStand_'+name+'_Mesh')
        data.from_pydata(verts,[],faces); data.update()
        obj=bpy.data.objects.new('Child_MusicStand_'+name,data); collection.objects.link(obj)
        obj.parent=root; data.materials.append(material)
        return obj
    def box(name,center,size,material=paint):
        x,y,z=center; a,b,c=[s*.5 for s in size]
        v=[(x+sx*a,y+sy*b,z+sz*c) for sx,sy,sz in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
        return mesh(name,v,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],material)
    def rod(name,a,b,radius,material=paint,sides=8):
        a,b=Vector(a),Vector(b); axis=(b-a).normalized()
        helper=Vector((1,0,0)) if abs(axis.x)<.8 else Vector((0,1,0))
        u=axis.cross(helper).normalized(); v=axis.cross(u).normalized()
        verts=[tuple(p+radius*(math.cos(2*math.pi*i/sides)*u+math.sin(2*math.pi*i/sides)*v)) for p in (a,b) for i in range(sides)]
        faces=[tuple(reversed(range(sides))),tuple(range(sides,2*sides))]
        faces += [(i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides)]
        return mesh(name,verts,faces,material)
    rod('LowerTube',(0,0,.06),(0,0,.77),.015)
    rod('TelescopicUpper',(0,0,.69),(0,0,1.10),.010,metal)
    rod('HeightClamp',(0,0,.715),(0,0,.755),.022)
    rod('HeightThumbScrew',(0,.015,.735),(0,.043,.735),.009,brass)
    rod('ThumbWheel',(0,.041,.735),(0,.052,.735),.018)
    rod('TripodCollar',(0,0,.12),(0,0,.19),.026)
    for i,endpoint in enumerate([(-.17,.12,.025),(.17,.12,.025),(0,-.15,.025)]):
        rod('Leg_%02d'%i,(0,0,.18),endpoint,.012)
        rod('Foot_%02d'%i,(endpoint[0],endpoint[1],endpoint[2]-.004),(endpoint[0],endpoint[1],endpoint[2]+.018),.018)
        rod('Brace_%02d'%i,(0,0,.09),(endpoint[0]*.72,endpoint[1]*.72,.07),.0055,metal)
    # Open folding sheet support: perimeter, cross braces, page rest and clips.
    box('RestLip',(0,.021,.965),(.49,.052,.018))
    box('RestFront',(0,.047,.976),(.49,.009,.028))
    box('FrameTop',(0,0,1.285),(.49,.016,.016))
    box('FrameLeft',(-.237,0,1.125),(.016,.016,.32))
    box('FrameRight',(.237,0,1.125),(.016,.016,.32))
    rod('BackCross_L',(-.23,0,.975),(.23,0,1.277),.006)
    rod('BackCross_R',(.23,.002,.975),(-.23,.002,1.277),.006)
    rod('FrameMid',(-.23,0,1.12),(.23,0,1.12),.006)
    rod('HeadPivot',(-.025,-.012,1.07),(.025,-.012,1.07),.023)
    rod('HeadScrew',(.025,-.012,1.07),(.042,-.012,1.07),.013,brass)
    rod('PageClip_L',(-.18,.027,.98),(-.17,.028,1.075),.0045,metal)
    rod('PageClip_R',(.18,.027,.98),(.17,.028,1.075),.0045,metal)
    return finalize(original_names,original_actions,backup)

def finalize(original_names,original_actions,backup):
    scene=bpy.context.scene; root=scene.objects[NAME]
    bpy.context.view_layer.update()
    lo,hi=bounds(root)
    root.location.z += .015-lo.z
    # The blue dado projects beyond the structural wall. Seat the stand in
    # front of its actual face, not the architectural room boundary.
    dado_front=bounds(scene.objects['Dado_South.001'])[1].y
    root.location.y += max(0,dado_front+.008-lo.y)
    bpy.context.view_layer.update()
    lo,hi=bounds(root)
    case_lo,case_hi=bounds(scene.objects['Child_ViolinCase_Root'])
    wardrobe_lo,wardrobe_hi=bounds(scene.objects['Child_Wardrobe_Root'])
    assert lo.x-case_hi.x>.08, (lo.x,case_hi.x)
    assert wardrobe_lo.x-hi.x>.20, (wardrobe_lo.x,hi.x)
    assert lo.y>=dado_front+.0079 and abs(lo.z-.015)<1e-5
    collisions=[]
    barriers=[scene.objects[n] for n in ['Wall_South.001','Dado_South.001','Dado_Cap_South.001','Skirting_South.001']]
    for part in root.children_recursive:
        pmin,pmax=bounds(part)
        for barrier in barriers:
            bmin,bmax=bounds(barrier)
            if all(min(pmax[i],bmax[i])-max(pmin[i],bmin[i])>1e-5 for i in range(3)):
                collisions.append([part.name,barrier.name])
    assert not collisions,collisions
    assert set(a.name for a in bpy.data.actions)==original_actions
    rec={'success':True,'sourceRoot':NAME,'backup':str(backup),'worldBoundsBlender':{'min':list(lo),'max':list(hi),'size':list(hi-lo)},'tiltTowardWallDegrees':12,'yawDegrees':-4,'violinCaseSideClearance':lo.x-case_hi.x,'wardrobeSideClearance':wardrobe_lo.x-hi.x,'wallClearance':lo.y+6.11625,'existingObjectsRetained':original_names.issubset(set(o.name for o in scene.objects)),'actionsUnchanged':len(original_actions),'objectCount':len(root.children_recursive)+1,'materials':sorted({m.name for o in root.children_recursive if o.type=='MESH' for m in o.data.materials})}
    root['source_asset']='Custom low-poly folding music stand; mesh tubes/rails.'
    rec['blueDadoClearance']=lo.y-dado_front
    rec['wallDadoSkirtingOverlaps']=collisions
    REPORT.mkdir(parents=True,exist_ok=True)
    (REPORT/'MusicStand_Source.json').write_text(json.dumps(rec,indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
    return rec

def export():
    scope={'__name__':'music_stand_export_helpers'}
    exec(compile((BASE/'39_additions_export.py').read_text(encoding='utf-8'),'music_stand_export_helpers','exec'),scope)
    scope['H']['HELPERS']['enum_check']()
    scene=bpy.context.scene; root=scene.objects[NAME]
    world=root.matrix_world.copy(); inverse=world.inverted(); objects=scope['trees']([root])
    original_names=set(o.name for o in scene.objects)
    original_actions=set(a.name for a in bpy.data.actions)
    layer=bpy.context.window.view_layer
    scratch=None
    (OUT/'Models').mkdir(parents=True,exist_ok=True)
    try:
        expected=scope['local_bounds'](objects,inverse)
        scratch=scope['Scratch'](scene); frame=scratch.empty('AssetRoot'); copies={}
        for obj in sorted(objects,key=lambda o:(scope['depth'](o),o.name)):
            parent=copies.get(obj.parent,frame)
            local=obj.matrix_local.copy() if obj.parent in copies else inverse@obj.matrix_world
            copies[obj]=scratch.clone(obj,parent,local)
        scratch.export(OUT/'Models/MusicStand.fbx',False)
        rec={'id':'MusicStand','sourceRoot':NAME,'model':'Models/MusicStand.fbx','animated':False,**scope['H']['unity_transform'](world),'expectedBounds':expected,'meshCount':sum(o.type=='MESH' for o in objects),'materials':[scope['material_record'](m) for m in sorted({m for o in objects if o.type=='MESH' for m in o.data.materials},key=lambda m:m.name)]}
        (OUT/'MusicStand_Manifest.json').write_text(json.dumps(rec,indent=2),encoding='utf-8')
    finally:
        if scratch:scratch.close()
        bpy.context.window.scene=scene; bpy.context.window.view_layer=layer
        bpy.context.view_layer.update()
    assert original_names==set(o.name for o in scene.objects)
    assert original_actions==set(a.name for a in bpy.data.actions)
    return rec
