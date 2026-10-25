import bpy,json,math
from pathlib import Path
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')

def append(path):
    with bpy.data.libraries.load(str(path),link=False) as (src,dst):dst.objects=list(src.objects)
    objects=[o for o in dst.objects if o]
    for o in objects:bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.update()
    return objects

def run():
    s=bpy.context.scene
    assert s.get('student_room_stage1') and not s.get('student_room_modules')
    root=s.objects['MOL_SharedRoom_Root']
    old=s.objects['Desk_Main']
    for o in [*old.children_recursive,old]:bpy.data.objects.remove(o,do_unlink=True)
    study=append(BASE/'Modules/StudentStudy.blend')
    r=next(o for o in study if o.name=='Student_Study_Root');r.parent=root
    s.objects['Chair_Desk'].location=(3.06445,4.36963,.025)
    picks=append(BASE/'Modules/StudentPickups.blend')
    placements={
      'game_console':((4.10,5.09,.898),0),
      'lighter':((4.27,5.49,.898),-.12),
      'baseball_bat':((-4.37,-2.05,.017),0),
      'suitcase':((2.60,-5.50,.017),-.16),
      'student_weight_1':((-4.44,-3.85,1.22436),-math.pi/2),
      'student_weight_2':((-4.44,-3.345,1.22436),-math.pi/2),
      'student_weight_3':((-4.44,-2.84,1.22436),-math.pi/2)}
    for item,(p,yaw) in placements.items():
        obj=s.objects['Visual_'+item];obj.parent=root;obj.location=p;obj.rotation_euler=(0,0,yaw)
        obj['student_pickup_id']=item;obj['unity_independent_pickup']=True
    # Bottom of the plant pot must rest on the archive console's top.
    plant=s.objects['Child_PottedGrass_Root'];bpy.context.view_layer.update()
    low=min((o.matrix_world@v.co).z for o in plant.children_recursive if o.type=='MESH' for v in o.data.vertices)
    plant.location.z+=1.656-low
    s.objects['Room_Roof_Optional']['unity_default_visible']=True
    s.objects['Mirror_Surface']['student_export_exclude']=True
    s.objects['Window_Glass_Closed']['student_export_exclude']=True
    s['student_room_modules']=True
    s.camera=s.objects['Camera_Interior']
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
    s.frame_set(1);bpy.context.view_layer.update()
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_StudentRoom.blend'))
    print(json.dumps({'objects':len(s.objects),'pickups':placements,'plantBottom':1.656}))

if __name__=='__main__':run()
