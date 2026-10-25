"""Adult office modelling helpers. Metres; Blender (x, depth, height).
All coordinates are LOCAL to the supplied parent. Flat, exportable materials.
"""
import bpy, math, random
from mathutils import Vector, Matrix
from pathlib import Path
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder')
PALETTE={
 'Plaster':('#DDD6C3',.86,0), 'Ceiling':('#EEE9DC',.9,0),
 'Sage':('#63786B',.76,0), 'SageLight':('#8E9B84',.76,0),
 'Oak':('#9D7850',.64,0), 'OakLight':('#BB9565',.64,0),
 'Walnut':('#624733',.66,0), 'Graphite':('#303B3F',.72,0),
 'Dark':('#1C282B',.68,0), 'Metal':('#8B9793',.4,.65),
 'Brass':('#B49A5B',.42,.55), 'Paper':('#F0E9D5',.87,0),
 'PaperEdge':('#CEC7AF',.87,0), 'Ink':('#33414A',.78,0),
 'Terracotta':('#A36A4C',.72,0), 'Mustard':('#C3A768',.73,0),
 'Navy':('#3D586D',.76,0), 'Teal':('#5A8583',.76,0),
 'Fabric':('#5C6460',.92,0), 'Carpet':('#9B9D88',.92,0),
 'Sky':('#C2D4CF',.75,0), 'City':('#9CAEAA',.8,0),
 'Glass':('#C9D7D4',.22,.1), 'Screen':('#284248',.5,0),
 'Lamp':('#FFF0CA',.48,0), 'Red':('#A85F4E',.72,0)
}
def linear(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
def mat(key):
 name='ELDER_'+key
 if name in bpy.data.materials:return bpy.data.materials[name]
 hx,rough,metal=PALETTE[key];rgb=[linear(int(hx[i:i+2],16)/255) for i in (1,3,5)]
 m=bpy.data.materials.new(name);m.use_nodes=True;m.diffuse_color=(*rgb,1)
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 p.inputs['Base Color'].default_value=(*rgb,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
 if key in ('Lamp','Screen'):
  p.inputs['Emission Color'].default_value=(*rgb,1);p.inputs['Emission Strength'].default_value=.7 if key=='Lamp' else .2
 m['adult_material']=True
 return m
def empty(name,pos=(0,0,0),parent=None):
 o=bpy.data.objects.new(name,None);bpy.context.scene.collection.objects.link(o);o.parent=parent;o.location=pos;return o
def mesh(name,verts,faces,material,parent=None,pos=(0,0,0),collider=False):
 d=bpy.data.meshes.new(name+'_Mesh');d.from_pydata(verts,[],faces);d.update()
 o=bpy.data.objects.new(name,d);bpy.context.scene.collection.objects.link(o);o.parent=parent;o.location=pos
 if material:d.materials.append(mat(material) if isinstance(material,str) else material)
 o['unity_collider']='mesh' if collider else 'none';return o
def box(name,pos,size,material,parent=None,bevel=.008,collider=False,rot=(0,0,0)):
 x,y,z=(s/2 for s in size)
 verts=[(-x,-y,-z),(-x,-y,z),(-x,y,-z),(-x,y,z),(x,-y,-z),(x,-y,z),(x,y,-z),(x,y,z)]
 faces=[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)]
 o=mesh(name,verts,[tuple(reversed(f)) for f in faces],material,parent,pos,collider);o.rotation_euler=rot
 o['adult_box']=True
 if bevel>0:
  b=o.modifiers.new('Small edge chamfers','BEVEL');b.width=min(bevel,min(size)/3);b.segments=1
 return o
def cyl(name,pos,radius,depth,material,parent=None,vertices=12,rot=(0,0,0),collider=False,radius_top=None):
 r2=radius if radius_top is None else radius_top
 vs=[(r*math.cos(i*2*math.pi/vertices),r*math.sin(i*2*math.pi/vertices),z) for z,r in [(-depth/2,radius),(depth/2,r2)] for i in range(vertices)]
 fs=[tuple(reversed(range(vertices))),tuple(range(vertices,2*vertices))]+[(i,(i+1)%vertices,(i+1)%vertices+vertices,i+vertices) for i in range(vertices)]
 o=mesh(name,vs,fs,material,parent,pos,collider);o.rotation_euler=rot;return o
def rod(name,a,b,radius,material,parent=None,vertices=8):
 v=Vector(b)-Vector(a);o=cyl(name,(Vector(a)+Vector(b))/2,radius,v.length,material,parent,vertices);o.rotation_euler=v.to_track_quat('Z','Y').to_euler();return o
def text(name,body,pos,size,material,parent=None,rot=(math.pi/2,0,0),align='CENTER'):
 d=bpy.data.curves.new(name+'_Text','FONT');d.body=body;d.size=size;d.extrude=.0004
 assert align in {i.identifier for i in d.bl_rna.properties['align_x'].enum_items};d.align_x=align
 fp='C:/Windows/Fonts/msyh.ttc'
 if Path(fp).exists():d.font=bpy.data.fonts.get('Microsoft YaHei') or bpy.data.fonts.load(fp)
 o=bpy.data.objects.new(name,d);bpy.context.scene.collection.objects.link(o);o.parent=parent;o.location=pos;o.rotation_euler=rot;d.materials.append(mat(material))
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH');o=bpy.context.object;o['unity_collider']='none';return o
def book(name,pos,size=(.3,.22,.045),color='Navy',parent=None,rot=0):
 r=empty(name,pos,parent);r.rotation_euler.z=rot;x,y,z=size
 box(name+'_Pages',(0,0,0),(x-.016,y-.013,z-.012),'PaperEdge',r,bevel=.002)
 for s in (-1,1):box(name+'_Cover_'+str(s),(0,0,s*(z-.006)/2),(x,y,.006),color,r,bevel=.002)
 box(name+'_Spine',(-x/2+.004,0,0),(.008,y,z),color,r,bevel=.002);return r
def motion(root,kind,axis,amount,pair_id='',side=''):
 root['adult_motion']=True;root['motion_kind']=kind;root['motion_axis']=axis;root['motion_amount']=amount;root['motion_duration']=.625
 root['pair_id']=pair_id;root['pair_side']=side
def exclude(root):
 for o in [root,*root.children_recursive]:o['adult_export_exclude']=True
def world_bounds(objects):
 bpy.context.view_layer.update();pts=[];dg=bpy.context.evaluated_depsgraph_get()
 for o in objects:
  if o.type!='MESH':continue
  e=o.evaluated_get(dg);m=e.to_mesh();pts.extend(e.matrix_world@v.co for v in m.vertices);e.to_mesh_clear()
 return ([min(p[i] for p in pts) for i in range(3)],[max(p[i] for p in pts) for i in range(3)]) if pts else None
