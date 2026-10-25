"""Read saved Student room in a separate background Blender; no source writes."""
import bpy, json, math, hashlib, time
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
OUT=Path('E:/Portfolio4/Documentation/Verification/StudentRoom_20261022')
SOURCE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend')
before_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
scene=bpy.context.scene
assert Path(bpy.data.filepath).resolve()==SOURCE.resolve()
scene.frame_set(1)
if 'Complete_Room' in scene.view_layers:bpy.context.window.view_layer=scene.view_layers['Complete_Room']
for obj in scene.objects:
    if obj.type=='MESH': obj.hide_viewport=False; obj.hide_set(False)
bpy.context.view_layer.update()
dg=bpy.context.evaluated_depsgraph_get()
geometry={}
for obj in scene.objects:
    if obj.type!='MESH':continue
    ev=obj.evaluated_get(dg);mesh=ev.to_mesh()
    verts=[ev.matrix_world@v.co for v in mesh.vertices]
    polygons=[list(p.vertices) for p in mesh.polygons]
    if verts:
        lo=Vector([min(v[i] for v in verts) for i in range(3)])
        hi=Vector([max(v[i] for v in verts) for i in range(3)])
        geometry[obj.name]={'object':obj,'min':lo,'max':hi,'verts':verts,'bvh':BVHTree.FromPolygons(verts,polygons,all_triangles=False,epsilon=0.00001)}
    ev.to_mesh_clear()
def branch(root):return [root,*root.children_recursive]
def bb(objects):
    gs=[geometry[o.name] for o in objects if o.name in geometry]
    if not gs:return None
    lo=[min(g['min'][i] for g in gs) for i in range(3)];hi=[max(g['max'][i] for g in gs) for i in range(3)]
    return {'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}
def overlap(a,b):return [min(a['max'][i],b['max'][i])-max(a['min'][i],b['min'][i]) for i in range(3)]
roots=[o for o in scene.objects if o.get('unity_independent_pickup')]
assert len(roots)==7
report={'source':str(SOURCE),'sourceSha256Before':before_hash,'scene':scene.name,'objectCount':len(scene.objects),'coordinateSystem':'Blender x,y horizontal,z vertical; Unity=(x,z,y)','pickups':[],'furniture':[],'camera':None,'sourceUnchanged':False}
for root in sorted(roots,key=lambda o:o.name):
    own=branch(root);ownnames={o.name for o in own};bounds=bb(own)
    candidates=[];surface_hits=[]
    for name,g in geometry.items():
        if name in ownnames or g['object'].hide_render or g['object'].get('student_export_exclude'):continue
        ov=overlap(bounds,g)
        if min(ov)>.002:
            candidates.append({'other':name,'aabbOverlap':ov})
            count=0
            for o in own:
                if o.name not in geometry:continue
                pg=geometry[o.name]
                if min(overlap(pg,g))>.001:count+=len(pg['bvh'].overlap(g['bvh']))
            if count:surface_hits.append({'other':name,'triangleIntersections':count,'aabbOverlap':ov})
    # Measure real surfaces immediately below the object's lowest vertex plane.
    lo,hi=bounds['min'],bounds['max'];cx,cy=(lo[0]+hi[0])/2,(lo[1]+hi[1])/2
    samples=[(cx,cy)]+[(cx+sx*(hi[0]-lo[0])*.3,cy+sy*(hi[1]-lo[1])*.3) for sx in (-1,1) for sy in (-1,1)]
    support=[]
    for x,y in samples:
        origin=Vector((x,y,lo[2]+.0005));hits=[]
        for name,g in geometry.items():
            if name in ownnames or g['object'].hide_render or g['object'].get('student_export_exclude'):continue
            if not (g['min'].x-.001<=x<=g['max'].x+.001 and g['min'].y-.001<=y<=g['max'].y+.001):continue
            hit,norm,index,distance=g['bvh'].ray_cast(origin,Vector((0,0,-1)),2.0)
            if hit is not None:hits.append((distance,name,list(hit),list(norm)))
        if hits:
            distance,name,point,normal=min(hits)
            support.append({'sampleXY':[x,y],'surface':name,'point':point,'normal':normal,'bottomGap':lo[2]-point[2]})
    report['pickups'].append({'itemId':root['student_pickup_id'],'root':root.name,'position':list(root.matrix_world.translation),'bounds':bounds,'supportSamples':support,'aabbCandidatesOver2mm':candidates,'actualSurfaceIntersections':surface_hits})
names=['Floor_Substrate','Floor_OakPlanks','Room_Roof_Optional','Bed_Main','Chair_Desk','Child_BedsideTable_Root','Child_Wardrobe_Root','Child_GameCabinet_Root','Child_Bookshelf_Root','Student_Archive_Root','Student_Study_Root','Child_PottedGrass_Root','Mirror_Surface']
names+=sorted(o.name for o in scene.objects if o.name.startswith('Wall_'))
for name in names:
    obj=scene.objects.get(name)
    if obj:report['furniture'].append({'name':name,'bounds':bb(branch(obj)),'position':list(obj.matrix_world.translation),'hiddenRender':obj.hide_render})
cam=scene.objects.get('Camera_Interior');assert cam is not None
report['camera']={'name':cam.name,'position':list(cam.matrix_world.translation),'rotation':list(cam.rotation_euler),'lens':cam.data.lens}
report['sourceUnchanged']=hashlib.sha256(SOURCE.read_bytes()).hexdigest()==before_hash
(OUT/'Blender_GeometryQA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('GEOMETRY_QA_READY '+json.dumps({'pickups':[{'id':p['itemId'],'bottom':p['bounds']['min'][2],'support':[s['surface'] for s in p['supportSamples']],'intersections':p['actualSurfaceIntersections']} for p in report['pickups']],'sourceUnchanged':report['sourceUnchanged']}),flush=True)
# Rendering changes are intentionally confined to this transient background process.
scene.camera=cam
roof=scene.objects.get('Room_Roof_Optional')
if roof:roof.hide_render=False;roof.hide_viewport=False;roof.hide_set(False)
aspect=scene.render.resolution_y/max(1,scene.render.resolution_x)
scene.render.resolution_x=1000;scene.render.resolution_y=round(1000*aspect);scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.filepath=str(OUT/'Blender_Interior.png')
if hasattr(scene,'cycles'):scene.cycles.samples=32;scene.cycles.use_denoising=True
if scene.render.engine=='CYCLES':scene.cycles.device='CPU'
print('RENDER_BEGIN '+json.dumps({'engine':scene.render.engine,'width':scene.render.resolution_x,'height':scene.render.resolution_y,'samples':32,'roofVisible':not roof.hide_render}),flush=True)
bpy.ops.render.render(write_still=True)
report['render']={'path':scene.render.filepath,'width':scene.render.resolution_x,'height':scene.render.resolution_y,'samples':32,'roofVisible':not roof.hide_render}
report['sourceSha256After']=hashlib.sha256(SOURCE.read_bytes()).hexdigest();report['sourceUnchanged']=report['sourceSha256After']==before_hash
(OUT/'Blender_GeometryQA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('RENDER_COMPLETE '+json.dumps(report['render']),flush=True)
