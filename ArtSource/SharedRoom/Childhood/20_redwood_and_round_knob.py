"""Reddish natural-wood floor, restrained grain, and a round brass entry knob."""
import bpy,math,json
from pathlib import Path
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom');H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
s=bpy.context.scene;root=s.objects['MOL_SharedRoom_Root'];H.update(scene=s,root=root)
assert s.name=='MOL_ChildhoodBedroom' and 'Door_Knob_Root' not in s.objects
def rgb(h):
 c=[int(h[i:i+2],16)/255 for i in (0,2,4)]
 return tuple(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in c)
floor=s.objects['Floor_OakPlanks']
palette=['71382F','783B30','804334','73392F','854737']
for i,h in enumerate(palette):
 color=rgb(h);m=H['material']('CHILD_Redwood_%02d'%i,color,.62,0)
 nodes=m.node_tree.nodes;links=m.node_tree.links;p=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
 coord=nodes.new('ShaderNodeTexCoord');mapping=nodes.new('ShaderNodeVectorMath');mapping.operation='MULTIPLY';mapping.inputs[1].default_value=(.65,42,3)
 noise=nodes.new('ShaderNodeTexNoise');noise.noise_dimensions='3D';noise.noise_type='FBM';noise.normalize=True
 noise.inputs[2].default_value=2.0;noise.inputs[3].default_value=2.0;noise.inputs[4].default_value=.58;noise.inputs[8].default_value=1.4
 ramp=nodes.new('ShaderNodeValToRGB');ramp.color_ramp.elements[0].position=.20;ramp.color_ramp.elements[0].color=(*(x*.76 for x in color),1)
 ramp.color_ramp.elements[1].position=.80;ramp.color_ramp.elements[1].color=(*(x*1.14 for x in color),1)
 bump=nodes.new('ShaderNodeBump');bump.inputs[0].default_value=.13;bump.inputs[1].default_value=.0006
 links.new(coord.outputs[3],mapping.inputs[0]);links.new(mapping.outputs[0],noise.inputs[0]);links.new(noise.outputs[0],ramp.inputs[0]);links.new(ramp.outputs[0],p.inputs[0]);links.new(noise.outputs[0],bump.inputs[3]);links.new(bump.outputs[0],p.inputs[6])
 coord.location=(-700,0);mapping.location=(-520,0);noise.location=(-330,0);ramp.location=(-100,90);bump.location=(-90,-160);p.location=(180,90)
 m['style']='Dark reddish natural wood; low-contrast grain running along plank X axis';floor.data.materials[i]=m
edge=H['material']('CHILD_Redwood_Edge',rgb('593026'),.67)
for name in ['Floor_Substrate','Floor_Fascia']:
 o=s.objects[name];o.data.materials.clear();o.data.materials.append(edge)
 for f in o.data.polygons:f.material_index=0
floor['finish']='Dark reddish mahogany-toned timber, longitudinal subtle wood grain'

old=s.objects['Door_Handle'];col=old.users_collection[0];bpy.data.objects.remove(old,do_unlink=True)
knob=bpy.data.objects.new('Door_Knob_Root',None);col.objects.link(knob);knob.parent=root;knob.location=(.38,-3.774,1.10)
knob['design']='Spherical brass passage knob with circular rose and short neck';ma=bpy.data.materials['MOL_BrushedBrass']
for name,loc,r,d in [('Door_Knob_Rose',(0,0,0),.040,.010),('Door_Knob_Neck',(0,.036,0),.011,.065)]:
 o=H['cylinder'](name,loc,r,d,ma,col,20);o.parent=knob;o.rotation_euler.x=math.pi/2
bpy.ops.mesh.primitive_uv_sphere_add(segments=20,ring_count=10,radius=.032,location=(0,.094,0))
o=bpy.context.object;o.name='Door_Handle';H['move_to'](o,col);o.parent=knob;o.data.materials.append(ma)
for f in o.data.polygons:f.use_smooth=True
name='Camera_DoorKnob';cd=bpy.data.cameras.new(name);cam=bpy.data.objects.new(name,cd);bpy.data.collections['99_Cameras'].objects.link(cam)
cam.location=(1.02,-2.72,1.38);H['aim'](cam,(.38,-3.70,1.10));cd.lens=58
bpy.context.view_layer.update()
print(json.dumps({'floor_palette':palette,'floor_only_materials':[m.name for m in floor.data.materials],'knob_ball_diameter_m':.064,'knob_location':list(knob.location)}))
