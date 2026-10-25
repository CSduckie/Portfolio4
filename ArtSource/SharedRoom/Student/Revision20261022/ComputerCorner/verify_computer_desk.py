import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector,Matrix
OUT=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/Revision20261022/ComputerCorner')
FILE=OUT/'ComputerDesk.blend';prefix='StudentV3_ComputerDesk_'
report=json.loads((OUT/'ComputerDesk_Manifest.json').read_text(encoding='utf-8'))
before=hashlib.sha256(FILE.read_bytes()).hexdigest();assert before==report['moduleSHA256']
scene=bpy.context.scene;bpy.context.view_layer.update();root=scene.objects[prefix+'Root']
def bounds(o):
    ps=[o.matrix_world@v.co for v in o.data.vertices]
    return {'min':[min(v[i] for v in ps) for i in range(3)],'max':[max(v[i] for v in ps) for i in range(3)]}
def front_dots(o,front):
    n=o.matrix_world.to_3x3().inverted().transposed()
    return [(n@p.normal).normalized().dot(Vector(front)) for p in o.data.polygons]
top=bounds(scene.objects[prefix+'Top']);keyboard=bounds(scene.objects[prefix+'Keyboard_Body']);mouse=bounds(scene.objects[prefix+'Mouse_Body'])
assert abs(top['max'][2]-.895)<1e-5
assert .0003<keyboard['min'][2]-.8986<.0005
assert .0003<mouse['min'][2]-.8986<.0005
assert len(scene.objects)==report['objectCount'] and root.matrix_world==Matrix.Identity(4)
assert all(o.name.startswith(prefix) and o.type in ['EMPTY','MESH'] for o in scene.objects)
assert all(o.data.materials and all(m for m in o.data.materials) for o in scene.objects if o.type=='MESH')
assert len(root.children_recursive)==len(scene.objects)-1
assert sum(o.get('unity_collider')=='mesh' for o in scene.objects)==6
assert all(v>.999 for v in front_dots(scene.objects[prefix+'Tower_Label'],(1,0,0)))
assert all(all(v>.999 for v in front_dots(o,(0,0,1))) for o in scene.objects if 'Keyboard_Legend_' in o.name)
assert not report['gameConsoleReserved']['intrusions']
assert len(bpy.data.curves)==0 and not any(o.animation_data for o in scene.objects)
case=bounds(scene.objects[prefix+'Tower_Case']);legclear=[]
braceGap=bounds(scene.objects[prefix+'RearBrace'])['min'][2]-case['max'][2]
assert braceGap>.043
for o in scene.objects:
    if not o.name.startswith(prefix+'Leg_'):continue
    b=bounds(o);gaps=[max(case['min'][i]-b['max'][i],b['min'][i]-case['max'][i],0) for i in range(3)]
    assert max(gaps)>.10;legclear.append({'leg':o.name,'separationOnAtLeastOneAxis':max(gaps)})
result={'success':True,'moduleSHA256':before,'singleIdentityRoot':True,'meshMaterialsAssigned':True,'rootCount':1,'meshColliderCount':6,
 'tableTopZ':top['max'][2],'keyboardBodyBottomZ':keyboard['min'][2],'mouseBodyBottomZ':mouse['min'][2],
 'expectedMatTopZ':.8986,'keyboardSupportGap':keyboard['min'][2]-.8986,'mouseSupportGap':mouse['min'][2]-.8986,
 'towerFrontLabelFacesPositiveX':True,'keyboardLegendsFaceUp':True,'towerLegClearances':legclear,'towerRearBraceVerticalGap':braceGap,'reservedGBAEnvelopeClear':True,'previews':[]}
def previewbox(name,pos,size,color):
    bpy.ops.mesh.primitive_cube_add(size=1,location=pos);o=bpy.context.object;o.name=name;o.dimensions=size
    m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);o.data.materials.append(m)
previewbox('PreviewFloor',(-4.35,-.85,-.01),(1.6,2.6,.05),(.30,.20,.13))
previewbox('PreviewWall',(-4.91,-.85,.9),(.035,2.6,1.8),(.23,.39,.40))
camdata=bpy.data.cameras.new('PreviewCamera');cam=bpy.data.objects.new('PreviewCamera',camdata);scene.collection.objects.link(cam);scene.camera=cam;camdata.type='ORTHO'
scene.render.engine='BLENDER_WORKBENCH';scene.display.shading.light='STUDIO';scene.display.shading.color_type='MATERIAL';scene.display.shading.show_shadows=True
scene.display.shading.show_cavity=True;scene.display.shading.cavity_type='BOTH';scene.display.shading.background_type='WORLD';scene.world=bpy.data.worlds.new('PreviewWorld');scene.world.color=(.24,.27,.28)
scene.render.resolution_x=1400;scene.render.resolution_y=1100;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG'
for name,pos,target,scale in [('ComputerDesk_Overview.png',(-1.9,-3.4,2.3),(-4.36,-.85,.54),2.60),('ComputerDesk_Keyboard.png',(-3.25,-1.32,1.75),(-4.26,-.83,.92),.96)]:
    cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();camdata.ortho_scale=scale
    scene.render.filepath=str(OUT/name);bpy.ops.render.render(write_still=True);result['previews'].append(name)
assert before==hashlib.sha256(FILE.read_bytes()).hexdigest()
result['moduleUnchangedByPreview']=True
(OUT/'ComputerDesk_Verification.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print('COMPUTER_DESK_VERIFIED '+json.dumps(result))
