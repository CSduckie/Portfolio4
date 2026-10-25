"""Move existing computer and original GBA to the requested west-wall computer desk.
Run once against the current reviewed student source, never regenerate the room.
"""
import bpy, json, math, re
from pathlib import Path
from mathutils import Matrix, Vector

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
QA=Path('E:/Portfolio4/Documentation/Verification/StudentComputerCorner_20261022')
MODULE=BASE/'Revision20261022/ComputerCorner/ComputerDesk.blend'
COLLECTION='Student_ComputerCorner_20261022'

def bb(obj):
    points=[o.matrix_world@v.co for o in [obj,*obj.children_recursive] if o.type=='MESH' for v in o.data.vertices]
    if not points:return None
    lo=[min(v[i] for v in points) for i in range(3)]
    hi=[max(v[i] for v in points) for i in range(3)]
    return {'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}

def run():
    scene=bpy.context.scene
    assert Path(bpy.data.filepath).resolve()==(BASE/'MirrorOfLife_StudentRoom.blend').resolve()
    assert scene.name=='MOL_StudentBedroom' and scene.frame_current==1
    assert not scene.get('student_computer_corner_20261022'),'Already applied; inspect instead.'
    assert MODULE.exists() and (QA/'Before/MirrorOfLife_StudentRoom.blend').exists()
    root=scene.objects['MOL_SharedRoom_Root']
    before_names=set(o.name for o in scene.objects)
    before_matrices={o.name:o.matrix_world.copy() for o in scene.objects}
    before_materials={m.name:m for m in bpy.data.materials}
    before_actions=sorted(a.name for a in bpy.data.actions)
    gaming=scene.objects['StudentV2_Gaming']
    gba=scene.objects['Visual_game_console']
    changed={o.name for o in [gaming,*gaming.children_recursive,gba,*gba.children_recursive]}
    deleted=[]
    remove_roots=['StudentV2_BlueSneaker_Left','StudentV2_BlueSneaker_Right',
        'StudentV2_BrickTrainer_Left','StudentV2_BrickTrainer_Right',
        'StudentV2_DecorativeGameSystem','StudentV2_DecorativeGamepad','StudentV2_Gaming_Cable']
    for name in remove_roots:
        obj=scene.objects[name]
        branch=[*obj.children_recursive,obj]
        deleted.extend(o.name for o in branch)
        for o in branch:bpy.data.objects.remove(o,do_unlink=True)
    with bpy.data.libraries.load(str(MODULE),link=False) as (src,dst):
        assert COLLECTION in src.collections
        dst.collections=[COLLECTION]
    collection=dst.collections[0]
    scene.collection.children.link(collection)
    added=list(collection.all_objects)
    for o in added:
        if o.parent is None:o.parent=root
        if o.type=='MESH':
            for i,m in enumerate(o.data.materials):
                canonical=re.sub(r'\.\d{3}$','',m.name)
                if canonical in before_materials:o.data.materials[i]=before_materials[canonical]
    move=Matrix.Translation((-4.40,-.85,.895))@Matrix.Rotation(math.pi/2,4,'Z')@Matrix.Translation((-2.40,-5.425874,-.895))
    gaming.matrix_world=move@before_matrices[gaming.name]
    bpy.context.view_layer.update()
    # Leave 10 mm clear of the wall's projecting dado cap, and keep the stand on the slab.
    for o in gaming.children:
        if o.name.startswith(('StudentV2_Monitor_','StudentV2_Screen_')):
            o.matrix_world=Matrix.Translation((.01,0,0))@o.matrix_world.copy()
    bpy.context.view_layer.update()
    mat=scene.objects['StudentV2_Gaming_DeskMat']
    mat_pose=mat.matrix_world.copy();mat_pose.translation.x=-4.30
    mat_pivot=mat_pose.translation.copy()
    mat.matrix_world=Matrix.Translation(mat_pivot)@Matrix.Diagonal((.44/.61,1,1,1))@Matrix.Translation(-mat_pivot)@mat_pose
    gba.matrix_world=Matrix.Translation((-4.22,-.20,.898))@Matrix.Rotation(math.pi/2,4,'Z')
    bpy.context.view_layer.update()
    unchanged=0
    for name,world in before_matrices.items():
        if name in deleted or name in changed:continue
        assert name in scene.objects,name
        actual=scene.objects[name].matrix_world
        assert max(abs(actual[i][j]-world[i][j]) for i in range(4) for j in range(4))<1e-6,name
        unchanged+=1
    assert set(o.name for o in scene.objects)==(before_names-set(deleted))|{o.name for o in added}
    assert len([o for o in scene.objects if o.get('unity_independent_pickup')])==7
    assert before_actions==sorted(a.name for a in bpy.data.actions)
    assert len(gba.children_recursive)==20 and gba['student_pickup_id']=='game_console'
    assert abs(bb(scene.objects['Bed_Main'])['size'][1]-3.70)<1e-5
    scene['student_computer_corner_20261022']=True
    scene['computer_corner_note']='Original functional GBA and computer moved from L study desk to west wall; four sneakers removed, slippers/bat/glove kept.'
    report={'source':str(BASE/'MirrorOfLife_StudentRoom.blend'),'objects':len(scene.objects),
        'removedRoots':remove_roots,'removedObjects':deleted,'addedObjects':[o.name for o in added],
        'movedObjects':sorted(changed-set(deleted)),'otherWorldMatricesUnchanged':unchanged,
        'actionsUnchanged':True,'bedLengthUnchanged':3.7,
        'gbaPositionBlender':list(gba.matrix_world.translation),'gbaYawBlenderDegrees':90,
        'gbaBounds':bb(gba),'computerBounds':bb(gaming),'matBounds':bb(mat),
        'computerDeskRoots':[{'name':o.name,'bounds':bb(o)} for o in added if o.parent==root]}
    (QA/'Source_ComputerCorner.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_StudentRoom.blend'))
    print(json.dumps(report))
    return report

if __name__=='__main__':run()
