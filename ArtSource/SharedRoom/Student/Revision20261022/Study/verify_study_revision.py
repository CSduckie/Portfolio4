"""Reopen model, audit and render temporary previews without resaving the module."""
import bpy, json, hashlib, math
from pathlib import Path
from mathutils import Vector, Matrix
OUT=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Revision20261022/Study')
FILE=OUT/'StudentStudyRevision.blend'
assert Path(bpy.data.filepath).resolve()==FILE.resolve()
before=hashlib.sha256(FILE.read_bytes()).hexdigest()
r=json.loads((OUT/'StudentStudyRevision_Manifest.json').read_text(encoding='utf-8'))
scene=bpy.context.scene;root=scene.objects[r['root']]
bpy.context.view_layer.update()
assert root.matrix_world==Matrix.Identity(4)
assert len(scene.objects)==r['objectCount']
assert len(root.children_recursive)==len(scene.objects)-1
assert all(o.name.startswith('StudentV2_') and o.type in ['MESH','EMPTY'] for o in scene.objects)
assert all(o.data.materials and all(m is not None for m in o.data.materials) for o in scene.objects if o.type=='MESH')
assert len([o for o in scene.objects if o.name.startswith('StudentV2_Chair_DoubleWheel_')])==10
assert len([o for o in scene.objects if o.name.startswith('StudentV2_Chair_StarArm_')])==5
assert not r['gameConsolePickup']['staticIntrusions']
assert not any(o.animation_data for o in scene.objects)
assert len(bpy.data.curves)==0 and not any(f.filepath for f in bpy.data.fonts if f.name!='Bfont')
mountain=scene.objects['StudentV2_Screen_MountainBack']
normalMatrix=mountain.matrix_world.to_3x3().inverted().transposed()
mountainNormals=[(normalMatrix@p.normal).normalized().dot(Vector((0,-1,0))) for p in mountain.data.polygons]
assert len(mountainNormals)==2 and all(v>.9999 for v in mountainNormals)
counts={'mesh':sum(o.type=='MESH' for o in scene.objects),'colliderMesh':sum(o.get('unity_collider')=='mesh' for o in scene.objects),'printedMeshes':sum(bool(o.get('printed_content')) for o in scene.objects)}
# Player clearance in plan, using only intentionally solid geometry.
def bb(o):
    ps=[o.matrix_world@v.co for v in o.data.vertices]
    return [min(p[i] for p in ps) for i in range(3)],[max(p[i] for p in ps) for i in range(3)]
stand=[]
for px,py in [(1.25,4.25),(1.4,3.65)]:
    hits=[];near=100
    for o in scene.objects:
        if o.type!='MESH' or o.get('unity_collider')!='mesh':continue
        lo,hi=bb(o)
        if hi[2]<.045 or lo[2]>1.83:continue
        d=math.hypot(max(lo[0]-px,0,px-hi[0]),max(lo[1]-py,0,py-hi[1]))
        near=min(near,d)
        if d<.30:hits.append(o.name)
    stand.append({'feetBlender':[px,py,.095],'radius':.30,'overlaps':hits,'minimumBoundsDistanceXY':near})
assert all(not s['overlaps'] for s in stand)
report={'success':True,'moduleSHA256':before,'oneIdentityRoot':True,'noActions':True,'meshMaterialsAssigned':True,'counts':counts,'standingPointChecks':stand,'savedModuleUnchangedByPreview':True,'previews':[]}
report['screenMountainFacesFront']=True
report['screenMountainNormalDots']=mountainNormals
floorDecor=[o for o in scene.objects if o.type=='MESH' and (o.name.startswith('StudentV2_FloorExam_') or o.name=='StudentV2_DiscardedPaperBall')]
report['floorDecorLowestZ']=min(bb(o)[0][2] for o in floorDecor)
assert report['floorDecorLowestZ']>=.016-1e-6
# Preview helpers never enter the saved .blend.
def mat(name,rgb):
    m=bpy.data.materials.new(name);m.diffuse_color=(*rgb,1);return m
def previewbox(name,pos,size,color):
    bpy.ops.mesh.primitive_cube_add(size=1,location=pos);o=bpy.context.object;o.name=name;o.dimensions=size;o.data.materials.append(mat(name,color));return o
previewbox('PreviewFloor',(3.05,4.7,-.01),(4.1,3.8,.045),(.24,.18,.125))
previewbox('PreviewNorthWall',(3.15,6.17,1.60),(4.15,.06,3.20),(.65,.66,.61))
previewbox('PreviewWainscot',(3.15,6.132,.70),(4.15,.02,1.40),(.22,.40,.41))
camdata=bpy.data.cameras.new('TemporaryPreviewCamera');cam=bpy.data.objects.new('TemporaryPreviewCamera',camdata);scene.collection.objects.link(cam);scene.camera=cam;camdata.type='ORTHO'
scene.render.engine='BLENDER_WORKBENCH';scene.display.shading.light='STUDIO';scene.display.shading.color_type='MATERIAL'
scene.display.shading.show_shadows=True;scene.display.shading.show_cavity=True;scene.display.shading.cavity_type='BOTH'
scene.display.shading.curvature_ridge_factor=1.1;scene.display.shading.curvature_valley_factor=.6
scene.display.shading.background_type='WORLD';scene.world.color=(.18,.20,.20)
scene.render.resolution_x=1600;scene.render.resolution_y=1300;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
for name,pos,target,scale in [
('StudentStudyRevision_Overview.png',(.4,1.35,3.25),(3.0,4.8,1.1),4.55),
('StudentStudyRevision_Desk.png',(1.70,3.05,3.05),(3.12,5.26,1.00),3.26),
('StudentStudyRevision_Chair.png',(1.30,2.80,1.85),(3.06445,4.36963,.73),1.9),
('StudentStudyRevision_Top.png',(3.05,4.75,8),(3.05,4.75,0),3.6)]:
    cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();camdata.ortho_scale=scale
    scene.render.filepath=str(OUT/name);bpy.ops.render.render(write_still=True);report['previews'].append(name)
assert hashlib.sha256(FILE.read_bytes()).hexdigest()==before
(OUT/'StudentStudyRevision_Verification.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('STUDY_REVISION_VERIFIED',json.dumps(report))
