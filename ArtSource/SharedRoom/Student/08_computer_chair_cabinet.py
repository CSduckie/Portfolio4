"""One-time current-source addition. Preserve existing study furniture and runtime IDs."""
import bpy, bmesh, json, math, hashlib
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
EVID=Path('E:/Portfolio4/Documentation/Verification/StudentComputerCabinet_20261022')

def bounds(objects):
    pts=[o.matrix_world@v.co for o in objects if o.type=='MESH' for v in o.data.vertices]
    lo=[min(p[i] for p in pts) for i in range(3)];hi=[max(p[i] for p in pts) for i in range(3)]
    return {'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}

def run():
    s=bpy.context.scene
    assert Path(bpy.data.filepath).resolve()==(BASE/'MirrorOfLife_StudentRoom.blend').resolve()
    assert not s.get('student_computer_chair_cabinet_20261022')
    assert (EVID/'Before/MirrorOfLife_StudentRoom.blend').is_file()
    prior={o.name:o.matrix_world.copy() for o in s.objects}
    chair=bpy.data.objects['StudentV2_Chair'];desk=bpy.data.objects['StudentV3_ComputerDesk_Root']
    gba=bpy.data.objects['Visual_game_console'];moved={o.name for o in [gba,*gba.children_recursive]}
    col=bpy.data.collections['Student_ComputerCorner_20261022']
    def link(o,parent):
        col.objects.link(o);o.parent=parent;o['decorative_only']=True;o['unity_collider']='none';return o
    newchair=link(bpy.data.objects.new('StudentV5_ComputerChair_Root',None),desk)
    newchair['facing']='Blender -X; independent copy of existing study chair'
    transform=Matrix.Translation((-3.60,-1.03,0))@Matrix.Rotation(math.pi/2,4,'Z')@Matrix.Translation((-3.06445,-4.36963,0))
    copied={chair:newchair}
    originals=list(chair.children_recursive)
    def depth(o):
        n=0
        while o.parent:n+=1;o=o.parent
        return n
    for old in sorted(originals,key=depth):
        new=old.copy();new.name=old.name.replace('StudentV2_Chair','StudentV5_ComputerChair',1)
        col.objects.link(new);new.parent=copied[old.parent];new.matrix_world=transform@old.matrix_world
        new['module']='StudentComputerChairCabinet';copied[old]=new
    cabinet=link(bpy.data.objects.new('StudentV5_ComputerCabinet_Root',None),desk)
    cabinet['design']='Open upper console compartment, two closed lower drawer fronts'
    def box(name,pos,size,mat,solid=True):
        x,y,z=[v/2 for v in size]
        vertices=[(a*x,b*y,c*z) for c in [-1,1] for b in [-1,1] for a in [-1,1]]
        faces=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)]
        mesh=bpy.data.meshes.new('StudentV5_ComputerCabinet_'+name+'_Mesh');mesh.from_pydata(vertices,[],faces);mesh.update()
        bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(mesh);bm.free()
        mesh.materials.append(bpy.data.materials['StudentV2_'+mat])
        obj=link(bpy.data.objects.new('StudentV5_ComputerCabinet_'+name,mesh),cabinet);obj.location=pos
        obj['unity_collider']='mesh' if solid else 'none'
        return obj
    # Cabinet fits clear of the existing rear brace, north legs and tabletop.
    box('Plinth',(-4.37,-.36,.043),(.50,.448,.056),'Steel')
    box('Bottom',(-4.36,-.36,.080),(.56,.52,.024),'Walnut')
    for tag,y in [('South',-.609),('North',-.111)]:
        box('Side_'+tag,(-4.36,y,.453),(.56,.022,.722),'Walnut')
        box('FrontEdge_'+tag,(-4.077,y,.453),(.006,.022,.722),'WalnutEdge',False)
    box('Back',(-4.629,-.36,.453),(.022,.476,.722),'WalnutEdge')
    box('Top',(-4.36,-.36,.820),(.56,.52,.020),'Walnut')
    box('ConsoleShelf',(-4.36,-.36,.488),(.516,.476,.020),'Walnut')
    box('ShelfFrontTrim',(-4.077,-.36,.488),(.006,.476,.020),'WalnutEdge',False)
    # Lower storage has tight, inset fronts and restrained metal pull handles.
    box('DrawerDivider',(-4.36,-.36,.281),(.516,.476,.014),'Walnut')
    for i,(z,height) in enumerate([(.184,.178),(.384,.180)]):
        box('DrawerFront_%d'%i,(-4.091,-.36,z),(.018,.466,height),'Walnut')
        for j,y in enumerate([-.43,-.29]):box('PullMount_%d_%d'%(i,j),(-4.070,y,z+.026),(.026,.014,.014),'Steel',False)
        box('Pull_%d'%i,(-4.054,-.36,z+.026),(.014,.166,.018),'SteelHighlight',False)
    # Original collectible, no duplicate and no change to its local geometry/orientation.
    old_gba=list(gba.location);gba.location=(-4.12,-.36,.501)
    bpy.context.view_layer.update()
    # Shorten the existing decorative cable tray so it clears the new north cabinet.
    tray=bpy.data.objects['StudentV3_ComputerDesk_CableTray']
    tray.data=tray.data.copy()
    for vertex in tray.data.vertices:vertex.co.y*=.46/.68
    tray.location.y=-.90
    tray.data.update();bpy.context.view_layer.update()
    moved.add(tray.name)
    changed=[name for name,mat in prior.items() if name not in moved and max(abs(bpy.data.objects[name].matrix_world[r][c]-mat[r][c]) for r in range(4) for c in range(4))>1e-6]
    assert not changed,changed
    cb=bounds([cabinet,*cabinet.children_recursive]);gb=bounds([gba,*gba.children_recursive]);ch=bounds([newchair,*newchair.children_recursive])
    assert gb['min'][2]>.498 and gb['max'][2]<.810
    assert gb['min'][1]>-.598 and gb['max'][1]<-.122
    assert gb['min'][0]>-4.618 and gb['max'][0]<-4.074
    assert abs(ch['min'][2]-.015)<1e-5
    assert ch['min'][0]>cb['max'][0]+.015
    s['student_computer_chair_cabinet_20261022']=True
    for a in bpy.context.screen.areas:
        if a.type=='VIEW_3D':
            rv=a.spaces.active.region_3d
            target=Vector((-4.0,-.73,.76));eye=Vector((-.85,1.65,2.25))
            rv.view_rotation=(target-eye).to_track_quat('-Z','Y');rv.view_location=target;rv.view_distance=(eye-target).length;rv.view_perspective='PERSP'
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_StudentRoom.blend'))
    report={'success':True,'source':bpy.data.filepath,'newObjectCount':len(s.objects)-len(prior),'chairObjects':len(copied),'cabinetObjects':len(cabinet.children_recursive)+1,'chairBoundsBlender':ch,'cabinetBoundsBlender':cb,'gbaBoundsBlender':gb,'gbaOldPosition':old_gba,'gbaPositionBlender':list(gba.location),'gbaPositionUnity':[-4.12,.501,-.36],'gbaRotationUnchanged':True,'protectedSourceObjects':len(prior)-len(moved),'unexpectedChangedObjects':changed,'sourceSHA256':hashlib.sha256(Path(bpy.data.filepath).read_bytes()).hexdigest()}
    (EVID/'Source_Revision.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(json.dumps(report))
