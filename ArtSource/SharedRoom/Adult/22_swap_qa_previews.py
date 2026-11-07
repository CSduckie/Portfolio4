import bpy,json,math
from pathlib import Path
from mathutils import Vector,Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult');OUT=BASE/'BedReadingSwap_20261026'
def bounds(objects):
 ps=[o.matrix_world@Vector(c) for o in objects if o.type=='MESH' for c in o.bound_box]
 return {'min':[min(p[i] for p in ps) for i in range(3)],'max':[max(p[i] for p in ps) for i in range(3)]}
def qa():
 s=bpy.context.scene;bpy.context.view_layer.update()
 before=json.loads((OUT/'Before/Objects.json').read_text(encoding='utf-8'));report=json.loads((OUT/'Changes.json').read_text(encoding='utf-8'))
 allowed={'Preview_Reading','Preview_Bed'}
 for row in report['changes']:
  o=s.objects[row['name']];allowed.update(x.name for x in [o,*o.children_recursive])
 unexpected=[];max_error=0
 for o in s.objects:
  if o.name in allowed:continue
  old=before[o.name]['worldMatrix'];error=max(abs(o.matrix_world[i][j]-old[i][j]) for i in range(4) for j in range(4));max_error=max(max_error,error)
  if error>1e-5:unexpected.append({'name':o.name,'error':error})
 assert not unexpected,unexpected
 assert len(s.objects)==len(before)==1035
 groups={name:bounds([s.objects[name],*s.objects[name].children_recursive]) for name in ['Bed_Main','Desk_Main','Chair_Desk','Adult_WasteBasket','Adult_Slippers_Root','Adult_LowArchive_Root','Adult_WorkDesk_Root','Adult_Archive_Root']}
 for name in ['Bed_Main','Desk_Main','Chair_Desk','Adult_WasteBasket','Adult_Slippers_Root']:
  b=groups[name];assert b['min'][0]>-4.90875 and b['max'][0]<4.90875 and b['min'][1]>-6.11625 and b['max'][1]<6.11625,(name,b)
 pairs=[('Bed_Main','Adult_WorkDesk_Root'),('Bed_Main','Adult_LowArchive_Root'),('Bed_Main','Adult_Slippers_Root'),('Desk_Main','Adult_LowArchive_Root'),('Chair_Desk','Adult_WasteBasket')]
 for a,b in pairs:
  aa=groups[a];bb=groups[b]
  assert any(aa['max'][i]<bb['min'][i] or bb['max'][i]<aa['min'][i] for i in range(2)),(a,b)
 pic=s.objects['Adult_LowArchive_OldPicture'];frame=s.objects['Adult_LowArchive_PictureFrame'];pb=bounds([frame]);support=bounds([s.objects['Adult_LowArchive_Top']])['max'][2]
 assert abs(math.degrees(pic.rotation_euler.x)+12)<1e-4
 assert abs(pb['min'][2]-support-.001)<1e-5
 stand=bounds([s.objects['Adult_LowArchive_PictureStand']]);assert stand['min'][2]>=support-0.001
 result={'status':'PASS','objectCount':len(s.objects),'unchangedObjects':len(s.objects)-len(allowed),'maxUnchangedMatrixError':max_error,'groupsBlender':groups,'pairwiseClearanceChecked':pairs,'frameLeanDegrees':-12,'frameBottomGap':pb['min'][2]-support,'standBottomGap':stand['min'][2]-support,'mirrorAndArchitectureUnmoved':True,'unmodifiedAnimationsAndPickups':'9 original files copied byte-identically; see Export_QA.json'}
 (OUT/'Source_QA.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
 print(json.dumps(result,ensure_ascii=False))

def previews():
 s=bpy.context.scene;a=next(a for a in bpy.context.screen.areas if a.type=='VIEW_3D');r=next(r for r in a.regions if r.type=='WINDOW');v=a.spaces.active.region_3d
 cached=(s.render.filepath,s.render.resolution_x,s.render.resolution_y,s.render.resolution_percentage,s.render.image_settings.file_format,v.view_location.copy(),v.view_rotation.copy(),v.view_distance)
 folder=OUT/'Previews';folder.mkdir(exist_ok=True)
 try:
  s.render.resolution_x=1500;s.render.resolution_y=900;s.render.resolution_percentage=100;s.render.image_settings.file_format='PNG'
  s.render.filepath=str(folder/'Adult_BedDeskSwap.png')
  with bpy.context.temp_override(area=a,region=r):bpy.ops.render.opengl(write_still=True,view_context=True)
  eye=Vector((-3.60,-1.45,1.72));target=Vector((-4.45,-.81,1.45));v.view_location=target;v.view_distance=(eye-target).length;v.view_rotation=(target-eye).to_track_quat('-Z','Y')
  s.render.resolution_x=1100;s.render.resolution_y=850;s.render.filepath=str(folder/'Adult_PictureLean.png')
  with bpy.context.temp_override(area=a,region=r):bpy.ops.render.opengl(write_still=True,view_context=True)
 finally:
  s.render.filepath,s.render.resolution_x,s.render.resolution_y,s.render.resolution_percentage,s.render.image_settings.file_format=cached[:5]
  v.view_location=cached[5];v.view_rotation=cached[6];v.view_distance=cached[7]
 print(json.dumps({'previews':str(folder)}))
