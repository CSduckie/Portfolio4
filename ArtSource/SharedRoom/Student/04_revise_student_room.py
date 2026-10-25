"""Apply the user-requested student-room revision to the existing room only.
Requires the three reviewed modules; preserves room shell, mirror, cameras and lights.
Run through Blender MCP in MOL_StudentBedroom. Before backup is in the QA folder.
"""
import bpy, math, json
from pathlib import Path
from mathutils import Matrix, Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
REV=BASE/'Revision20261022'
QA=Path('E:/Portfolio4/Documentation/Verification/StudentRoomRevision_20261022')
PARTS=[(REV/'Study/StudentStudyRevision.blend','Student_Study_Revision'),
       (REV/'Pickups/StudentPickupsRevision.blend','Student_PickupRevision'),
       (REV/'Decor/StudentDecorRevision.blend','Student_Decor_Revision')]

def remove_branch(name):
    obj=bpy.context.scene.objects.get(name)
    if obj:
        for child in [*obj.children_recursive,obj]:bpy.data.objects.remove(child,do_unlink=True)

def append_collection(path,name):
    with bpy.data.libraries.load(str(path),link=False) as (src,dst):
        assert name in src.collections,(path,list(src.collections))
        dst.collections=[name]
    collection=dst.collections[0]
    bpy.context.scene.collection.children.link(collection)
    return list(collection.all_objects)

def cube(name,center,size,material,parent):
    x,y,z=[v/2 for v in size]
    vertices=[(a*x,b*y,c*z) for a,b,c in [(-1,-1,-1),(-1,-1,1),(-1,1,-1),(-1,1,1),(1,-1,-1),(1,-1,1),(1,1,-1),(1,1,1)]]
    faces=[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)]
    me=bpy.data.meshes.new(name+'_Mesh');me.from_pydata(vertices,[],[tuple(reversed(f)) for f in faces]);me.update()
    o=bpy.data.objects.new(name,me);bpy.context.scene.collection.objects.link(o);o.parent=parent;o.location=center;o.data.materials.append(material)
    o['unity_collider']='none';return o

def run():
    s=bpy.context.scene
    assert s.name=='MOL_StudentBedroom' and s.get('student_room_modules')
    assert not s.get('student_revision_20261022'), 'Revision already applied; inspect instead of duplicating.'
    for path,col in PARTS:assert path.exists(),str(path)
    root=s.objects['MOL_SharedRoom_Root']
    protected={n:[list(r) for r in s.objects[n].matrix_world] for n in ['Bed_Main','Mirror_Surface','Room_Roof_Optional','Window_Glass_Closed']}
    for name in ['Student_Study_Root','Chair_Desk','Student_WallArt_Root','Child_BedsideSlipper_L','Child_BedsideSlipper_R']:
        remove_branch(name)
    for name in [o.name for o in s.objects if o.get('unity_independent_pickup')]:
        remove_branch(name)
    imported=[]
    for path,col in PARTS:
        objects=append_collection(path,col);imported.extend(objects)
        for o in objects:
            if o.parent is None:o.parent=root
    # All six original source materials preserve the Blender wood-grain preview.
    matnames=['CHILD_Redwood_%02d'%i for i in range(5)]+['CHILD_Redwood_Edge']
    missing=[n for n in matnames if n not in bpy.data.materials]
    if missing:
        with bpy.data.libraries.load('E:/Portfolio4/ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend',link=False) as (src,dst):dst.materials=missing
    floor=s.objects['Floor_OakPlanks'];indices=[p.material_index for p in floor.data.polygons];floor.data.materials.clear()
    for n in matnames[:5]:floor.data.materials.append(bpy.data.materials[n])
    for polygon,index in zip(floor.data.polygons,indices):polygon.material_index=index
    floor['finish']='Original Level01 redwood materials; Unity reuses original GUIDs and world-space grain shader.'
    for name in ['Floor_Substrate','Floor_Fascia']:
        o=s.objects.get(name)
        if o:
            o.data.materials.clear();o.data.materials.append(bpy.data.materials['CHILD_Redwood_Edge'])
            for face in o.data.polygons:face.material_index=0
    placements={
       'game_console':((4.10,5.09,.898),0),
       'lighter':((-4.28,-3.345,.695),math.pi/2),
       'baseball_bat':((-4.37,-2.05,.017),0),
       'suitcase':((2.60,-5.50,.017),math.pi-.16),
       'student_weight_1':((-4.44,-3.85,1.22436),0),
       'student_weight_2':((-4.44,-3.345,1.22436),0),
       'student_weight_3':((-4.44,-2.84,1.22436),0)}
    for item,(p,yaw) in placements.items():
        obj=next(o for o in imported if o.name=='Visual_'+item)
        obj.parent=root;obj.location=p;obj.rotation_euler=(0,0,yaw);obj.scale=(1,1,1)
        obj['student_pickup_id']=item;obj['unity_independent_pickup']=True
    # Open compartment: small supply boxes and a shallow tray; leave the lighter visible in front.
    ivory=next(m for m in bpy.data.materials if m.name.startswith('STUDENT_MOL_Desk_PaintedWhite'))
    wood=next(m for m in bpy.data.materials if m.name.startswith('STUDENT_MOL_HoneyOak'))
    cabinet=bpy.data.objects.new('StudentV2_CabinetContents',None);s.collection.objects.link(cabinet);cabinet.parent=root
    for i,y in enumerate([-3.83,-2.84]):
        cube('StudentV2_CabinetSupplyBox_%d'%i,(-4.48,y,.800),(.32,.27,.235),ivory,cabinet)
        cube('StudentV2_CabinetSupplyLid_%d'%i,(-4.48,y,.923),(.34,.285,.018),wood,cabinet)
        cube('StudentV2_CabinetSupplyLabel_%d'%i,(-4.313,y,.805),(.003,.12,.05),wood,cabinet)
    cube('StudentV2_LighterTray',(-4.31,-3.345,.6865),(.22,.24,.013),wood,cabinet)
    bpy.context.view_layer.update()
    for n,old in protected.items():assert [list(r) for r in s.objects[n].matrix_world]==old,n
    assert len([o for o in s.objects if o.get('unity_independent_pickup')])==7
    s['student_revision_20261022']=True
    s['revision_description']='Lived-in student room; ergonomic study/gaming zone, posters, dumbbells, travel luggage, original Level01 redwood.'
    s.camera=s.objects['Camera_Interior'];s.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_StudentRoom.blend'))
    report={'source':bpy.data.filepath,'objects':len(s.objects),'imported':len(imported),'placementsBlender':placements,'sharedFloorMaterials':matnames,'protectedTransformsUnchanged':True}
    (QA/'Source_Revision.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(json.dumps(report))

if __name__=='__main__':run()
