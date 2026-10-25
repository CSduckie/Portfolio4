"""Little Oak School: authored low-poly mesh, metre scale, Blender Z up.
Run in the connected Blender. Preserves all existing scenes and room sources.
"""
import bpy, math, json, os
from mathutils import Vector

ROOT = 'E:/Portfolio4'
OUT = ROOT + '/ArtSource/ChildTownSchool'
ASSET = ROOT + '/Assets/_MirrorOfLife/Art/ChildTownSchool'
os.makedirs(OUT, exist_ok=True)
os.makedirs(ASSET + '/Models', exist_ok=True)
scene = bpy.data.scenes.new('LittleOakSchool_Model')
bpy.context.window.scene = scene
palette = {
 'School_Brick': (.64,.34,.23,1),
 'School_BrickAccent': (.74,.43,.29,1),
 'School_Cream': (.92,.84,.65,1),
 'School_Stone': (.73,.69,.57,1),
 'School_Teal': (.16,.34,.33,1),
 'School_Roof': (.23,.29,.29,1),
 'School_Glass': (.24,.47,.76,1),
 'School_Dark': (.12,.22,.24,1),
 'School_Gold': (.93,.66,.25,1),
}
mats={}; geo={}
for name,color in palette.items():
 m=bpy.data.materials.new(name); m.diffuse_color=color; m.use_nodes=True
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 p.inputs['Base Color'].default_value=color; p.inputs['Roughness'].default_value=.86
 if name=='School_Glass':
  p.inputs['Roughness'].default_value=1.0;p.inputs['Specular IOR Level'].default_value=0.0
 mats[name]=m; geo[name]=[[],[]]
def mesh_part(v,f,mat):
 vs,fs=geo[mat]; off=len(vs);vs.extend(v);fs.extend([tuple(i+off for i in face) for face in f])
def box(name, p, s, mat):
 x,y,z=p;a,b,c=[q/2 for q in s]
 v=[(x-a,y-b,z-c),(x+a,y-b,z-c),(x+a,y+b,z-c),(x-a,y+b,z-c),(x-a,y-b,z+c),(x+a,y-b,z+c),(x+a,y+b,z+c),(x-a,y+b,z+c)]
 mesh_part(v,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],mat)
def front_poly(points,front,back,mat):
 n=len(points);v=[(x,front,z) for x,z in points]+[(x,back,z) for x,z in points]
 mesh_part(v,[tuple(range(n)),tuple(range(2*n-1,n-1,-1))]+[(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)],mat)
def disc(cx,cz,r,front,depth,mat,n=32):
 front_poly([(cx+math.cos(a*2*math.pi/n)*r,cz+math.sin(a*2*math.pi/n)*r) for a in range(n)],front,front+depth,mat)

# Broad, two-storey classroom wings; a shallow flat roof instead of a house roof.
box('Plinth',(0,0,.12),(7.6,3.35,.24),'School_Stone')
box('Classrooms',(0,.05,2.18),(7.4,3.1,4.02),'School_Brick')
box('Floor_String',(0,-1.55,2.18),(7.55,.14,.16),'School_Cream')
box('Roof_Cornice',(0,0,4.22),(7.7,3.4,.20),'School_Cream')
box('Parapet',(0,0,4.39),(7.52,3.2,.16),'School_Teal')
box('Roof_Cap',(0,0,4.50),(7.75,3.44,.09),'School_Roof')
for x in [-3.54,-1.2,1.2,3.54]:
 box('Pilaster',(x,-1.58,2.13),(.19,.22,4.02),'School_Cream')
 box('Foot',(x,-1.62,.28),(.32,.30,.23),'School_Stone')
for z in [.42,.68,1.94,2.39,3.95]:
 for x in [-3.22,-2.68,-2.14,-1.6,1.6,2.14,2.68,3.22]:
  box('Brick_Face',(x,-1.508,z),(.38,.025,.075),'School_BrickAccent')

def window(x,z,width=.87,height=1.21,offset=0):
 starts={k:len(g[0]) for k,g in geo.items()}
 box('Window_Shadow',(x,-1.58,z),(width+.18,.13,height+.18),'School_Dark')
 box('Glass',(x,-1.665,z),(width,.045,height),'School_Glass')
 for dx in [-width/2,width/2]:box('Frame',(x+dx,-1.72,z),(.065,.10,height+.13),'School_Cream')
 for dz in [-height/2,height/2]:box('Frame',(x,-1.72,z+dz),(width+.065,.10,.065),'School_Cream')
 box('Mullion',(x,-1.73,z),(.048,.10,height),'School_Cream')
 box('Transom',(x,-1.73,z+.15),(width,.10,.048),'School_Cream')
 box('Sill',(x,-1.75,z-height/2-.055),(width+.25,.25,.10),'School_Stone')
 for key,(verts,faces) in geo.items():
  for i in range(starts[key],len(verts)):
   a,b,c=verts[i];verts[i]=(a,b+offset,c)
for x in [-2.93,-1.81,1.81,2.93]:
 for z in [1.25,3.14]:window(x,z)

# Projecting institutional entrance, tall clock bay, and a pair of glazed doors.
box('Central_Bay',(0,-1.61,2.44),(2.22,.36,4.55),'School_Cream')
box('Central_Top',(0,-1.64,4.78),(2.42,.48,.16),'School_Stone')
front_poly([(-1.22,4.84),(1.22,4.84),(0,5.34)],-1.92,-1.35,'School_Teal')
box('Door_Recess',(0,-1.83,1.04),(1.57,.12,1.95),'School_Dark')
for x in [-.38,.38]:
 box('Door',(x,-1.92,1.02),(.70,.10,1.90),'School_Teal')
 box('Door_Glass',(x,-1.978,1.30),(.52,.018,1.02),'School_Glass')
 box('Door_LowerPanel',(x,-1.978,.40),(.51,.018,.28),'School_Roof')
 box('Door_Kickplate',(x,-1.989,.13),(.62,.018,.10),'School_Stone')
 box('Door_Handle',(x+(.21 if x<0 else -.21),-2.015,.91),(.032,.045,.22),'School_Gold')
box('Canopy',(0,-1.89,2.13),(2.40,.94,.16),'School_Teal')
box('Canopy_Edge',(0,-2.37,2.13),(2.43,.06,.08),'School_Cream')
for x in [-.99,.99]:box('Portal_Column',(x,-2.02,1.05),(.16,.20,1.94),'School_Cream')
box('Entrance_Threshold',(0,-2.02,.035),(2.25,.90,.07),'School_Stone')
box('School_Nameboard',(0,-1.825,2.55),(2.08,.07,.51),'School_Teal')
window(0,3.47,1.16,.75,-.28)
disc(0,4.48,.40,-1.94,.06,'School_Teal')
disc(0,4.48,.336,-2.008,.015,'School_Cream')
for n in range(12):
 a=2*math.pi*n/12; x=math.sin(a)*.277; z=4.48+math.cos(a)*.277
 box('Clock_Tick',(x,-2.031,z),(.032,.016,.048),'School_Dark')
box('Clock_Minute',(0,-2.042,4.58),(.025,.018,.23),'School_Dark')
box('Clock_Hour',(.076,-2.046,4.48),(.18,.018,.03),'School_Dark')
disc(0,4.48,.032,-2.06,.014,'School_Gold',12)

# A simple open-book crest in the pediment, readable from the side camera.
front_poly([(-.26,4.98),(-.03,4.94),(-.03,5.13),(-.26,5.16)],-1.948,-1.93,'School_Cream')
front_poly([(.03,4.94),(.26,4.98),(.26,5.16),(.03,5.13)],-1.948,-1.93,'School_Cream')
objects=[]
for name,(verts,faces) in geo.items():
 if not verts:continue
 me=bpy.data.meshes.new(name+'_Mesh');me.from_pydata(verts,[],faces);me.materials.append(mats[name]);me.update()
 ob=bpy.data.objects.new(name,me);scene.collection.objects.link(ob);objects.append(ob)

font=bpy.data.curves.new('School_Sign_Lettering','FONT');font.body='LITTLE OAK\nSCHOOL';font.align_x='CENTER';font.size=.24;font.space_line=1.0;font.extrude=.002
txt=bpy.data.objects.new('School_Lettering',font);scene.collection.objects.link(txt);txt.location=(0,-1.875,2.64);txt.rotation_euler=(math.pi/2,0,0);font.materials.append(mats['School_Cream'])
bpy.context.view_layer.update()
me=bpy.data.meshes.new_from_object(txt.evaluated_get(bpy.context.evaluated_depsgraph_get()));ob=bpy.data.objects.new('School_Lettering_Mesh',me);scene.collection.objects.link(ob);ob.matrix_world=txt.matrix_world.copy();objects.append(ob);bpy.data.objects.remove(txt,do_unlink=True)

# Preview camera is kept in the source, excluded from the FBX export.
cam=bpy.data.cameras.new('School_Preview');camera=bpy.data.objects.new('School_Preview',cam);scene.collection.objects.link(camera)
camera.location=(10,-17,9);target=Vector((0,0,2.4));camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler();cam.type='ORTHO';cam.ortho_scale=11;scene.camera=camera
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':
  space=area.spaces.active;space.shading.type='SOLID';space.shading.color_type='MATERIAL';space.shading.light='STUDIO';space.overlay.show_overlays=False;space.region_3d.view_perspective='ORTHO'
  space.region_3d.view_rotation=camera.rotation_euler.to_quaternion();space.region_3d.view_distance=13;space.region_3d.view_location=target
for ob in scene.objects:ob.select_set(ob in objects)
bpy.context.view_layer.objects.active=objects[0]
bpy.context.view_layer.update()
os.makedirs(ASSET+'/Materials',exist_ok=True)
with open(ASSET+'/SchoolPalette.json','w') as f:json.dump({'colors':[{'name':k,'rgba':v} for k,v in palette.items()]},f,indent=2)
bpy.data.libraries.write(OUT+'/LittleOakSchool.blend',{scene},fake_user=True)
bpy.ops.export_scene.fbx(filepath=ASSET+'/Models/LittleOakSchool.fbx',use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,bake_anim=False,mesh_smooth_type='FACE',add_leaf_bones=False)
print(json.dumps({'scene':scene.name,'meshes':len(objects),'vertices':sum(len(o.data.vertices) for o in objects),'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in objects),'source':OUT+'/LittleOakSchool.blend','fbx':ASSET+'/Models/LittleOakSchool.fbx'}))
