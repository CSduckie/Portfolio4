"""Recover the compact revision using the saved original and retained edit script."""
import bpy, pathlib, json
from mathutils import Vector
base=pathlib.Path('E:/Portfolio4/ArtSource/SharedRoom')
helper_source=(base/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0]
D={}
exec(compile(helper_source,'shared_room_helpers','exec'),D)
s=bpy.data.scenes['MOL_SharedRoom']
if bpy.context.window: bpy.context.window.scene=s
D['scene']=s;D['root']=s.objects['MOL_SharedRoom_Root']
for key,name in {'arch':'01_Architecture','close':'02_Closure_Front_Right_Ceiling','mirror':'03_CentralMirror',
                 'sleep':'04_SleepArea','work':'05_WorkAndProps','storage':'06_StorageReading','decor':'07_Decor',
                 'lights':'90_Lighting','cameras':'99_Cameras'}.items():
    D[key]=bpy.data.collections[name]
names={'plaster':'MOL_WarmPlaster','ivory':'MOL_IvoryTrim','sage':'MOL_SagePaint','wood':'MOL_WarmOak',
       'woodlight':'MOL_HoneyOak','dark':'MOL_Walnut','clay':'MOL_ClayAccent','linen':'MOL_Linen',
       'brass':'MOL_BrushedBrass','mirror':'MOL_Mirror_Preview'}
D['M']={k:bpy.data.materials[v] for k,v in names.items()}
bpy.app.driver_namespace['MOL']=D
exec(compile((base/'04_compact_revision.py').read_text(encoding='utf-8'),'04_compact_revision.py','exec'),{})
s=bpy.data.scenes['MOL_SharedRoom_Compact']
output=base/'Compact'
for im in bpy.data.images:
    if im.users and im.filepath and not im.packed_file: im.pack()
checks={'scene':s.name,'footprint_units':[8,7],'wall_height':3.2,'mirror_opening':[3.36,1.85],
        'object_count':len(s.objects),'furniture':['Bed_Main','Desk_Main','Chair_Desk'],'bounds':{}}
for name in checks['furniture']+['Mirror_Surface']:
    obj=s.objects[name];points=[obj.matrix_world@Vector(v) for v in obj.bound_box]
    checks['bounds'][name]=[[round(min(v[i] for v in points),4),round(max(v[i] for v in points),4)] for i in range(3)]
(output/'Model_Checks.json').write_text(json.dumps(checks,ensure_ascii=False,indent=2),encoding='utf-8')
bpy.ops.wm.save_as_mainfile(filepath=str(output/'MirrorOfLife_SharedRoom_Compact.blend'))
bpy.ops.render.render(write_still=True,layer='Presentation_Cutaway')
print('COMPACT_SAVED_AND_RENDERED',flush=True)
