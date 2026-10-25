"""Assemble a separate student room from the saved shared template and owned room assets."""
import bpy,json,math
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
QA=Path('E:/Portfolio4/Documentation/Verification/StudentRoom_20261022')
CHILD=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend')

def bounds(objects):
    pts=[o.matrix_world@v.co for o in objects if o.type=='MESH' for v in o.data.vertices]
    lo=[min(p[i] for p in pts) for i in range(3)];hi=[max(p[i] for p in pts) for i in range(3)]
    return dict(min=lo,max=hi,size=[hi[i]-lo[i] for i in range(3)])

def branch(o):return [o,*o.children_recursive]

def append_child():
    s=bpy.context.scene;before=set(bpy.data.objects)
    with bpy.data.libraries.load(str(CHILD),link=False) as (src,dst):
        names=list(src.objects);dst.objects=list(names)
    source=dict(zip(names,dst.objects))
    names=['Child_BedsideTable_Root','Child_BedsideAlarm_Root','Child_BedsideSlipper_L','Child_BedsideSlipper_R',
           'Child_Wardrobe_Root','Child_Bookshelf_Root','Child_GameCabinet_Root','Child_WindowCurtains_Root',
           'Child_DoorClock_Root','Child_RoundRug_Root','Child_CeilingTube_Root','Child_PottedGrass_Root']
    wanted=set()
    for name in names:
        wanted.update(branch(source[name]))
    # The supply cabinet contains student inventory weights, never the childhood console props.
    wanted={o for o in wanted if not any(k in o.name for k in ['Child_PS_','Child_GBA_'])}
    for o in wanted:s.collection.objects.link(o)
    bpy.context.view_layer.update()
    root=s.objects['MOL_SharedRoom_Root']
    for name in names:
        o=source[name];m=o.matrix_world.copy();o.parent=root;o.matrix_world=m
    for o in set(bpy.data.objects)-before-wanted:bpy.data.objects.remove(o,do_unlink=True)
    bpy.context.view_layer.update()
    for o in wanted:
        if o.name.startswith('Child_GameCabinet'):
            o['student_role']='supply_cabinet'
    # Place the plant on the north wall shelf instead of the supply cabinet top.
    plant=source['Child_PottedGrass_Root']; plant.matrix_world.translation=Vector((-.35,5.61,1.64))
    return wanted

def material(name,color,roughness=.8,metallic=0):
    m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True
    n=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    n.inputs['Base Color'].default_value=(*color,1);n.inputs['Roughness'].default_value=roughness;n.inputs['Metallic'].default_value=metallic
    return m

def box(name,pos,size,mat,parent,bevel=.008):
    x,y,z=[v*.5 for v in size]
    vs=[(a*x,b*y,c*z) for a,b,c in [(-1,-1,-1),(-1,-1,1),(-1,1,-1),(-1,1,1),(1,-1,-1),(1,-1,1),(1,1,-1),(1,1,1)]]
    fs=[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)]
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vs,[],fs);mesh.materials.append(mat)
    o=bpy.data.objects.new(name,mesh);bpy.context.scene.collection.objects.link(o);o.parent=parent;o.location=pos
    if bevel>0:
        mod=o.modifiers.new('Soft edges','BEVEL');mod.width=bevel;mod.segments=1
    return o

def run():
    s=bpy.context.scene
    assert Path(bpy.data.filepath).resolve()==(BASE/'MirrorOfLife_StudentRoom.blend').resolve()
    assert not s.get('student_room_stage1')
    s.name='MOL_StudentBedroom';s.frame_set(1)
    append_child()
    # Independent material copies ensure future student edits never affect a shared file.
    used={m for o in s.objects if o.type=='MESH' for m in o.data.materials if m}
    for m in used:
        base=m.name.split('.')[0]
        m.name='STUDENT_'+base
        if base=='MOL_PowderBlue_Wall':
            node=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');c=(.105,.24,.285,1)
            node.inputs['Base Color'].default_value=c;m.diffuse_color=c
        if base=='MOL_SagePaint':
            node=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');c=(.16,.235,.265,1)
            node.inputs['Base Color'].default_value=c;m.diffuse_color=c
    root=s.objects['MOL_SharedRoom_Root']
    oak=material('STUDENT_ArchiveOak',(.43,.30,.17))
    paper=material('STUDENT_ArchivePaper',(.75,.70,.57))
    ink=material('STUDENT_DeepInk',(.055,.085,.10))
    ochre=material('STUDENT_Mustard',(.51,.34,.10))
    # An open archive console occupies the clear wall between the bed and the study corner.
    archive=bpy.data.objects.new('Student_Archive_Root',None);s.collection.objects.link(archive);archive.parent=root
    archive.location=(.15,5.68,.015)
    box('Student_Archive_Top',(0,0,1.60),(2.02,.64,.08),oak,archive)
    box('Student_Archive_Base',(0,0,.12),(1.98,.60,.10),oak,archive)
    for x in (-.96,.96):box('Student_Archive_Side', (x,0,.86),(.08,.60,1.4),oak,archive)
    box('Student_Archive_Back',(0,.28,.86),(1.92,.04,1.4),ink,archive)
    box('Student_Archive_Shelf',(0,0,.80),(1.92,.58,.06),oak,archive)
    for i,x in enumerate([-.90,.90]):
        for j,y in enumerate([-.22,.22]):
            box('Student_Archive_Foot_'+str(i)+str(j),(x,y,.06),(.10,.10,.12),oak,archive,.005)
    for level,z in enumerate((.22,.87)):
        for i in range(4):
            x=-.70+i*.47
            box(f'Student_FileBox_{level}_{i}',(x,-.025,z+.23),(.37,.43,.46),paper if i%2 else ochre,archive,.012)
            box(f'Student_FileLabel_{level}_{i}',(x,-.246,z+.28),(.19,.005,.09),paper,archive,.001)
            box(f'Student_FileSlot_{level}_{i}',(x,-.250,z+.14),(.07,.005,.014),ink,archive,0)
    # Abstract geometry poster, visibly separate from any interactable or clue.
    art=bpy.data.objects.new('Student_WallArt_Root',None);s.collection.objects.link(art);art.parent=root;art.location=(-.35,6.015,2.65)
    box('Student_WallArt_Frame',(0,0,0),(1.28,.045,.85),oak,art,.01)
    box('Student_WallArt_Paper',(0,-.028,0),(1.18,.01,.75),paper,art,.003)
    for i in range(6):
        box(f'Student_WallArt_Grid_{i}',(-.48+i*.19,-.036,0),(.006,.004,.58),ink,art,0)
    for i in range(4):box(f'Student_WallArt_Horiz_{i}',(0,-.038,-.27+i*.18),(.96,.004,.005),ink,art,0)
    box('Student_WallArt_Accent',(.25,-.045,.10),(.28,.008,.22),ochre,art,.002)
    # Template lamp handle is replaced with the already-established round knob form.
    h=s.objects.get('Door_Handle')
    if h:
        h.hide_render=True;h.hide_viewport=True;h['student_export_exclude']=True
        mat=next(m for m in used if 'BrushedBrass' in m.name)
        import bmesh
        mesh=bpy.data.meshes.new('Student_Door_RoundKnob')
        bm=bmesh.new();bmesh.ops.create_uvsphere(bm,u_segments=12,v_segments=6,radius=.055);bm.to_mesh(mesh);bm.free()
        knob=bpy.data.objects.new('Student_Door_RoundKnob',mesh);s.collection.objects.link(knob)
        knob.parent=root;knob.location=(.42,-6.04,1.15);mesh.materials.append(mat)
    s['student_room_stage1']=True
    s['student_scope']='Student room and independent inventory visuals; no childhood projection toys.'
    s.objects['Room_Roof_Optional'].hide_viewport=True;s.objects['Room_Roof_Optional'].hide_render=False
    bpy.context.view_layer.update()
    QA.mkdir(parents=True,exist_ok=True)
    report={'objects':len(s.objects),'bed':bounds([s.objects['Bed_Main']]),'reusedRoots':[]}
    for n in ['Child_BedsideTable_Root','Child_Wardrobe_Root','Child_GameCabinet_Root','Child_Bookshelf_Root','Student_Archive_Root']:
        report['reusedRoots'].append({'name':n,'bounds':bounds(branch(s.objects[n]))})
    (QA/'Source_Stage1.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_StudentRoom.blend'))
    print(json.dumps(report))

if __name__=='__main__':run()
