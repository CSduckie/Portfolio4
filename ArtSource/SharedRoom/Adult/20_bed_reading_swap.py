"""User-requested furniture swap; run once on the currently open revision 5."""
import bpy, json, math, shutil, hashlib
from pathlib import Path
from mathutils import Matrix, Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
OUT=BASE/'BedReadingSwap_20261026'

def matrix(m): return [list(r) for r in m]
def bounds(o):
    points=[x.matrix_world@Vector(c) for x in [o,*o.children_recursive] if x.type=='MESH' for c in x.bound_box]
    return {'min':[min(p[i] for p in points) for i in range(3)],'max':[max(p[i] for p in points) for i in range(3)]} if points else None
def move(o,delta): o.matrix_world=Matrix.Translation(Vector(delta))@o.matrix_world

def run():
    s=bpy.context.scene
    assert s.name=='MOL_AdultOffice' and s.get('adult_room_version')==5
    assert Path(bpy.data.filepath).resolve()==(BASE/'MirrorOfLife_AdultOffice.blend').resolve()
    OUT.mkdir(exist_ok=True);backup=OUT/'Before';backup.mkdir(exist_ok=True)
    assert not (OUT/'Changes.json').exists(), 'Swap already recorded; do not apply twice.'
    shutil.copy2(BASE/'MirrorOfLife_AdultOffice.blend',backup/'Disk_Revision5.blend')
    bpy.ops.wm.save_as_mainfile(filepath=str(backup/'Live_BeforeSwap.blend'),copy=True)
    before={o.name:{'worldMatrix':matrix(o.matrix_world),'localMatrix':matrix(o.matrix_basis),'parent':o.parent.name if o.parent else None} for o in s.objects}
    (backup/'Objects.json').write_text(json.dumps(before,indent=2),encoding='utf-8')
    s.frame_set(1)
    names=['Desk_Main','Chair_Desk','Adult_WasteBasket','Preview_ProjectionBook_Climb','Preview_ProjectionBook_Islands']+[o.name for o in s.objects if o.name.startswith('Adult_ReadingLamp_')]
    changes=[]
    for name,delta in [('Bed_Main',(0,9.38,0)),('Adult_Slippers_Root',(0,6.04,0))]+[(n,(0,-9.38,0)) for n in names]:
        o=s.objects[name];old=matrix(o.matrix_world);oldbounds=bounds(o)
        move(o,delta);bpy.context.view_layer.update()
        changes.append({'name':name,'deltaBlender':delta,'beforeMatrix':old,'afterMatrix':matrix(o.matrix_world),'beforeBounds':oldbounds,'afterBounds':bounds(o)})
    positions=json.loads(s['adult_functional_positions']);oldpositions=json.loads(s['adult_functional_positions'])
    for key in ('book_climb','book_islands'):positions[key]['z']-=9.38
    s['adult_functional_positions']=json.dumps(positions)
    frame=s.objects['Adult_LowArchive_OldPicture'];stand=s.objects['Adult_LowArchive_PictureStand']
    old=matrix(frame.matrix_world);frame.rotation_euler.x=math.radians(-12)
    bpy.context.view_layer.update()
    support=max((s.objects['Adult_LowArchive_Top'].matrix_world@Vector(c)).z for c in s.objects['Adult_LowArchive_Top'].bound_box)
    framebottom=min((s.objects['Adult_LowArchive_PictureFrame'].matrix_world@Vector(c)).z for c in s.objects['Adult_LowArchive_PictureFrame'].bound_box)
    move(frame,(0,0,support+.001-framebottom));bpy.context.view_layer.update()
    # Reuse the original stand geometry. Fit its endpoints to the frame and shelf.
    a=frame.matrix_world@Vector((0,.018,.23))
    b=Vector((frame.matrix_world.translation.x-.23,frame.matrix_world.translation.y,support+.008))
    v=b-a;length=max(v.co.z for v in stand.data.vertices)-min(v.co.z for v in stand.data.vertices)
    stand.matrix_world=Matrix.Translation((a+b)/2)@v.to_track_quat('Z','Y').to_matrix().to_4x4()@Matrix.Diagonal((1,1,v.length/length,1))
    bpy.context.view_layer.update()
    changes.append({'name':frame.name,'beforeMatrix':old,'afterMatrix':matrix(frame.matrix_world),'leanDegrees':-12,'shelfTop':support,'frameBounds':bounds(s.objects['Adult_LowArchive_PictureFrame']),'standBounds':bounds(stand)})
    for name,eye,target in [('Preview_Reading',(-.8,-1.7,2.2),(-4.05,-4.55,.85)),('Preview_Bed',(.4,1.5,2.5),(-2.7,4.7,.6))]:
        o=s.objects[name];o.matrix_world=Matrix.Translation(Vector(eye))@(Vector(target)-Vector(eye)).to_track_quat('-Z','Y').to_matrix().to_4x4()
    s['adult_room_version']=6;s['adult_layout_revision']='bed-reading-desk-swap-20261026'
    s['adult_bed_reading_swap_report']=str(OUT/'Changes.json')
    s['adult_bed_reading_swap_delta_unity']=json.dumps({'readingDesk':[0,0,-9.38],'bed':[0,0,9.38],'slippers':[0,0,6.04]})
    bpy.context.view_layer.update()
    report={'request':'招聘往后倒倒。然后床和白色书桌换个位置','revision':6,'changes':changes,'functionalPositionsBefore':oldpositions,'functionalPositionsAfter':positions,'unchangedRoomAndMirrorDimensions':True,'sourceObjectCount':len(s.objects)}
    (OUT/'Changes.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    s.objects['Room_Roof_Optional'].hide_set(True)
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_AdultOffice.blend'))
    print(json.dumps({'success':True,'changedGroups':len(changes),'report':str(OUT/'Changes.json'),'source':bpy.data.filepath,'positions':positions},ensure_ascii=False))
