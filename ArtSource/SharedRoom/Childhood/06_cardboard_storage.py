"""Adapt existing project box assets into a grouped block tray and varied storage."""
from pathlib import Path
import bpy,math,json
from mathutils import Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom')
H={}
exec(compile((BASE/'build_shared_room.py').read_text(encoding='utf-8').split('\ndef setup():')[0],'room_helpers','exec'),H)
s=bpy.context.scene
assert s.name=='MOL_ChildhoodBedroom'
assert 'Child_Box_Blocks' not in s.objects,'Boxes already exist'
root=s.objects['MOL_SharedRoom_Root'];cab=s.objects['Child_Cabinet_Root']
H.update(scene=s,root=root)
col=H['collection']('13_Childhood_StorageBoxes')
source_dir='E:/Portfolio4/Assets/Synty/PolygonTown/Models/Props/'
sources={}
for num in ['01','04','05']:
 name='SM_Prop_CardboardBox_'+num
 if name not in bpy.data.objects:
  bpy.ops.import_scene.fbx(filepath=source_dir+name+'.fbx',use_image_search=False)
 bpy.context.view_layer.update()
 o=bpy.data.objects[name]
 pts=[o.matrix_world@v.co for v in o.data.vertices]
 sources[num]={'obj':o,'verts':pts,'faces':[tuple(p.vertices) for p in o.data.polygons]}

def linear(h):
 vals=[int(h[i:i+2],16)/255 for i in (0,2,4)]
 return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in vals)
colors={'kraft':'BA9B6E','inner':'D3B98C','tape':'D9BF86','label':'E9E4D2','ink':'3D5A60','teal':'5F9298','sage':'99A68B','ochre':'C79C4F','coral':'BE7865','ivory':'DDD8C9'}
M={k:H['material']('CHILD_Box_'+k,linear(v),.90) for k,v in colors.items()}
for m in M.values():
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 p.inputs[14].default_value=.20
 m['material_family']='Matte paperboard'

def empty(name,loc):
 o=bpy.data.objects.new(name,None);col.objects.link(o);o.parent=root;o.location=loc
 o['decorative_only']=True
 return o
def part(name,loc,size,mat,parent,bevel=0):
 o=H['cube'](name,loc,size,mat,col,bevel);o.parent=parent
 o['decorative_only']=True
 return o
def boxmesh(name,verts,faces,mat,parent):
 o=H['mesh'](name,verts,faces,mat,col);o.parent=parent
 o['decorative_only']=True
 return o

# Existing open cardboard asset retains its folded-down flaps and uneven paper edges.
tray=empty('Child_Box_Blocks',cab.location+Vector((0,-.04,.575)))
tray['contents']='2 cube blocks + 3 wedge blocks; all separate gameplay meshes'
tray['source_asset']=source_dir+'SM_Prop_CardboardBox_04.fbx'
v=[(p.x*2.56,p.y*.68,p.z*.13/.4651) for p in sources['04']['verts']]
traybody=boxmesh('Child_Box_Blocks_Cardboard',v,sources['04']['faces'],M['kraft'],tray)
traybody.data.materials.append(M['inner'])
for p in traybody.data.polygons:
 if p.normal.z>.5 or (abs(p.center.x)<.59 and abs(p.center.y)<.159):p.material_index=1
liner=part('Child_Box_Blocks_BaseLiner',(0,0,.018),(1.14,.30,.006),M['inner'],tray)
tray['inside_floor_local_z']=.021
for name,x in [
 ('Child_Block_Cube_01',-.45),('Child_Block_Ramp_01',-.225),
 ('Child_Block_Cube_02',0),('Child_Block_Ramp_02',.225),('Child_Block_Ramp_03',.45),
]:
 o=s.objects[name]
 assert all(abs(d-.2)<1e-5 for d in o.dimensions)
 o.location=tray.location+Vector((x,0,.121))
 o['storage_location']='Inside Child_Box_Blocks; remains an independent gameplay mesh'

def closed(name,offset,size,color,lidcolor,variant='01',tape=False):
 w,d,h=size
 group=empty(name,cab.location+Vector(offset))
 group['kind']='Lidded paperboard storage box'
 group['source_asset']=source_dir+'SM_Prop_CardboardBox_'+variant+'.fbx'
 group['authored_dimensions_m']=list(size)
 src=sources[variant]
 pts=src['verts'];low=min(p.z for p in pts);high=max(p.z for p in pts)
 verts=[(p.x*w/.50,p.y*d/.50,(p.z-low)*(h-.022)/(high-low)) for p in pts]
 body=boxmesh(name+'_Body',verts,src['faces'],M[color],group)
 lid=part(name+'_Lid',(0,0,h-.011),(w+.014,d+.014,.022),M[lidcolor],group,.002)
 if tape:
  part(name+'_PaperTape_Top',(w*.13,0,h+.0008),(.048,d+.014,.0015),M['tape'],group)
  part(name+'_PaperTape_Front',(w*.13,-d/2-.0018,h-.045),(.048,.0015,.09),M['tape'],group)
 # A paper label with small graphic ink strokes, rather than gameplay UI text.
 lw=min(.145,w*.34)
 part(name+'_Label',(0,-d/2-.003,h*.52),(lw,.0015,.049),M['label'],group)
 for i,(length,zoff) in enumerate([(lw*.53,.012),(lw*.72,0),(lw*.38,-.012)]):
  part(name+'_LabelLine_%02d'%i,(-lw*.06,-d/2-.0042,h*.52+zoff),(length,.0007,.0035),M['ink'],group)
 return group

bottom=float(cab['storage_shelf_tops_local_m'][0])
boxes=[
 closed('Child_Box_01_Kraft',(-.39,-.01,bottom),(.68,.37,.28),'kraft','kraft','01',True),
 closed('Child_Box_02_Blue',(.40,-.01,bottom),(.54,.35,.25),'teal','ivory','05'),
 closed('Child_Box_03_Sage',(-.43,-.01,1.10),(.62,.35,.26),'sage','ivory','05'),
 closed('Child_Box_04_Coral',(.38,-.01,1.10),(.50,.34,.14),'coral','coral','01'),
 closed('Child_Box_05_Cream',(.38,-.01,1.24),(.46,.31,.12),'ivory','ivory','05'),
 closed('Child_Box_06_Archive',(-.43,-.01,1.55),(.58,.34,.26),'kraft','kraft','05',True),
 closed('Child_Box_07_Teal',(.36,-.01,1.55),(.52,.33,.15),'teal','teal','01'),
 closed('Child_Box_08_Ochre',(.36,-.01,1.70),(.48,.30,.12),'ochre','ivory','05'),
]
for src in sources.values():
 o=src['obj'];me=o.data;bpy.data.objects.remove(o,do_unlink=True)
 if me.users==0:bpy.data.meshes.remove(me)
for o in s.objects:o.select_set(False)
s['childhood_prop_manifest']='Five .20m blocks together in one open cardboard box; eight additional storage boxes; bubble wand on desk'
s['storage_box_count']=9
s.frame_set(36)
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
print(json.dumps({'open_block_box':tray.name,'additional_boxes':[o.name for o in boxes],'box_total':9,'gameplay_blocks':5,'objects':len(s.objects)},ensure_ascii=False))
