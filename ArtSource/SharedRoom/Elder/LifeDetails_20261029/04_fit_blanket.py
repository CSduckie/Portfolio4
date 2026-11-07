import bpy,json
from pathlib import Path
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/LifeDetails_20261029');s=bpy.context.scene
blanket=s.objects['ELDERLIFE_Bed_FootBlanket'];assert not blanket.get('surface_fitted')
bed=s.objects['Bed_Main'];inv=bed.matrix_world.inverted();shifts=[]
for v in blanket.data.vertices:
 x=max(-4.42,min(-2.14,v.co.x));start=inv@Vector((x,v.co.y,2))
 hit,p,n,index=bed.ray_cast(start,(inv.to_3x3()@Vector((0,0,-1))).normalized());assert hit
 delta=(bed.matrix_world@p).z+.019-.876;v.co.z+=delta;shifts.append(delta)
blanket.data.update();blanket['surface_fitted']=True
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Level04_ElderRoom_Current.blend'))
report={'sampledSurface':'Bed_Main','verticesFitted':len(shifts),'minHeightAdjustment':min(shifts),'maxHeightAdjustment':max(shifts)}
(BASE/'QA/Blanket_SurfaceFit.json').write_text(json.dumps(report,indent=2));print(report)
