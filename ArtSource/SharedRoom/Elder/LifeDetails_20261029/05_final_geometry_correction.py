import bpy,bmesh,json,math
from pathlib import Path
from mathutils import Vector,Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/LifeDetails_20261029');s=bpy.context.scene
assert not s.get('elder_life_details_normals_corrected')
# Move the blanket wholly onto the flat foot area of the existing duvet.
bed=s.objects['Bed_Main'];inv=bed.matrix_world.inverted();blanket=s.objects['ELDERLIFE_Bed_FootBlanket']
for v in blanket.data.vertices:
 x=max(-4.42,min(-2.14,v.co.x));oldy=v.co.y
 hit,p,n,index=bed.ray_cast(inv@Vector((x,oldy,2)),(inv.to_3x3()@Vector((0,0,-1))).normalized());assert hit
 previousShift=(bed.matrix_world@p).z+.019-.876
 v.co.z-=previousShift;v.co.z+=.812659204+.019-.876
 v.co.y=2.66+(oldy-2.77)*.68
blanket.data.update()
# Match the backwards lean of the wooden chair back instead of opposing it.
pillow=s.objects['ELDERLIFE_RockingChair_LumbarPillow']
center=Vector((3.645,-4.8,.686))
A=Matrix.Translation(Vector((3.61,-4.8,.686)))@Matrix.Rotation(.36,4,'Y')@Matrix.Translation(-center)
pillow.data.transform(A)
report=[]
for o in s.objects:
 if not o.name.startswith('ELDERLIFE_') or o.type!='MESH':continue
 bm=bmesh.new();bm.from_mesh(o.data)
 bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free();o.data.update()
 report.append({'object':o.name,'normalsRecalculated':True})
s['elder_life_details_normals_corrected']=True;bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Level04_ElderRoom_Current.blend'))
(BASE/'QA/Final_Geometry_Correction.json').write_text(json.dumps({'meshNormals':report,'blanketAreaBlenderY':[2.415,2.905],'pillowBackLeanDegrees':math.degrees(.18)},indent=2))
print({'meshesCorrected':len(report),'saved':bpy.data.filepath})
