"""Existing authored furniture is reused read-only with dedicated adult data."""
from adult_common import *
import json
STUDENT=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
def append_group(source_root,new_name,target,angle=0,scale=1,pivot=(0,0,0),parent=None,fit=None):
 layout=json.loads((STUDENT/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
 # Pickups are omitted from static layout; an explicit recursive library pass includes them.
 with bpy.data.libraries.load(str(STUDENT/'MirrorOfLife_StudentRoom.blend'),link=False) as (src,dst):
  # Load object datablocks once; only requested hierarchy is linked into this adult scene.
  dst.objects=list(src.objects)
 loaded=[o for o in dst.objects if o]
 root=next(o for o in loaded if o.name==source_root)
 group={root,*root.children_recursive}
 def depth(o):
  n=0
  while o.parent is not None:n+=1;o=o.parent
  return n
 material_copies={}
 for o in sorted(group,key=depth):
  if o.name not in bpy.context.scene.objects:bpy.context.scene.collection.objects.link(o)
 bpy.context.view_layer.update()
 matrices={o:o.matrix_world.copy() for o in group}
 if fit:
  lo,hi=world_bounds(group);s=min(fit[i]/(hi[i]-lo[i]) for i in range(3));scale=s
  pivot=tuple((lo[i]+hi[i])/2 for i in range(3))
 transform=Matrix.Translation(Vector(target))@Matrix.Rotation(angle,4,'Z')@Matrix.Scale(scale,4)@Matrix.Translation(-Vector(pivot))
 wrapper=empty(new_name,parent=parent)
 for o in sorted(group,key=depth):
  o.name='AdultReuse_'+o.name
  o.animation_data_clear()
  for k in list(o.keys()):del o[k]
  o['unity_collider']='none'
  if o.data:o.data=o.data.copy()
  if o.type=='MESH':
   for i,m in enumerate(o.data.materials):
    if m:
     if m.name not in material_copies:
      old=m.name;nm=m.copy();nm.name='ADULT_Reuse_'+old;material_copies[old]=nm
     o.data.materials[i]=material_copies[m.name]
  if o==root:o.parent=wrapper
  o.matrix_world=transform@matrices[o]
 for o in loaded:
  if o not in group:bpy.data.objects.remove(o,do_unlink=True)
 # Structural root collider is supplied separately, no invisible per-detail obstacles.
 return wrapper
def build(parent):
 r=empty('Adult_Details',parent=parent)
 c=append_group('StudentV5_ComputerChair_Root','Adult_OfficeChair',(5.65,.45,0),-math.pi/2,1,(-3.6,-1.03,0),r)
 c['collider_recommendation']='One solid seat/back compound or conservative .70 x 1.25 x .70 box; casters not individual.'
 c2=append_group('StudentV2_Chair','Adult_ReadingChair',(-5.2,.4,0),0,1,(3.06445,4.36963,0),r)
 for group in [c,c2]:
  for o in group.children_recursive:
   if o.type!='MESH':continue
   n=o.name.lower()
   if any(s in n for s in ['seatcushion','backmidframe','backsideframe','backtopframe']):o['unity_collider']='mesh'
   if any(s in n for s in ['seat','backrest','back_','cushion','upholst']):
    for j in range(len(o.data.materials)):o.data.materials[j]=mat('Fabric' if group==c else 'Sage')
 # Original source suitcase, uniformly fitted inside the existing adult pickup collider.
 case=append_group('Visual_suitcase','Adult_Pickup_suitcase',(7,.9,.4),0,1,(0,0,0),r,fit=(1.2,.7,.8))
 case['adult_pickup']='suitcase';case['unity_original_root']='_Room3D/StudentSupplies/SuitcasePickup'
 # Its exported wrapper origin is the existing functional root, not Blender world zero.
 bpy.context.view_layer.update();inv=case.matrix_world.inverted()
 children=list(case.children);world={o:o.matrix_world.copy() for o in children};case.location=(7,.9,.45);bpy.context.view_layer.update()
 for o in children:o.matrix_world=world[o]
 # An office mouse, with recognisable separate buttons and wheel.
 m=empty('Adult_Pickup_mouse',(4.9,1.9,1.04),r);m['adult_pickup']='mouse';m['unity_original_root']='_Room3D/AdultSupplies/MousePickup'
 n=12;vs=[]
 for z,rx,ry,cy in [(-.08,.073,.125,0),(-.065,.09,.145,0),(-.018,.083,.133,-.003),(.018,.055,.083,-.035)]:
  vs.extend((rx*math.cos(i*math.tau/n),cy+ry*math.sin(i*math.tau/n),z) for i in range(n))
 fs=[tuple(reversed(range(n))),tuple(range(3*n,4*n))]+[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(3) for i in range(n)]
 mesh('Adult_Mouse_PalmShell',vs,fs,'Paper',m)
 cyl('Adult_Mouse_Base',(0,0,-.074),.078,.012,'Dark',m,vertices=12).scale.y=1.65
 for i,x in enumerate([-.039,.039]):box('Adult_Mouse_Button_'+str(i),(x,.077,-.001),(.073,.098,.017),'Ceiling',m,bevel=.006,rot=(-.19,0,0))
 cyl('Adult_Mouse_Scroll',(0,.067,.012),.014,.012,'Graphite',m,vertices=12,rot=(0,math.pi/2,0))
 # Folder height exactly .08m, original pickup center retained horizontally.
 d=empty('Adult_Pickup_work_documents',(7,1.9,1.00),r);d['adult_pickup']='work_documents';d['unity_original_root']='_Room3D/AdultSupplies/WorkDocuments'
 box('Adult_DocFolder',(0,0,-.034),(.65,.48,.012),'Navy',d,bevel=.003)
 box('Adult_DocPages',(0,.003,0),(.62,.452,.056),'PaperEdge',d,bevel=.001)
 for zz in [-.019,-.006,.008,.022]:box('Adult_DocPageLine',(0,-.224,zz),(.61,.002,.0015),'Paper',d,bevel=0)
 box('Adult_DocTopSheet',(0,0,.030),(.60,.435,.006),'Paper',d,bevel=.001)
 box('Adult_DocSpine',(-.318,0,0),(.014,.48,.08),'Navy',d,bevel=.002)
 box('Adult_DocTitleStripe',(-.09,.11,.034),(.3,.012,.002),'Navy',d,bevel=0)
 text('Adult_DocTitle','项目资料',(-.19,.043,.034),.058,'Ink',d,rot=(0,0,0),align='LEFT')
 text('Adult_DocSubtitle','归档 / 03',(-.19,-.07,.034),.029,'Ink',d,rot=(0,0,0),align='LEFT')
 for y in [-.115,-.14,-.165]:box('Adult_DocTextRule',(.04,y,.034),(.38,.004,.001),'PaperEdge',d,bevel=0)
 # Gameplay books are preview-only. Unity keeps its exact original meshes/TRS.
 for name,x,color in [('Climb',-5.4,'Mustard'),('Islands',-4.122,'Terracotta')]:
  b=box('Preview_ProjectionBook_'+name,(x,1.8,1.002),(.525,.385,.084),color,parent,bevel=0)
  bm=bpy.data.materials.get('ADULT_ProjectionBook_'+name)
  if bm is None:bm=b.data.materials[0].copy();bm.name='ADULT_ProjectionBook_'+name
  b.data.materials[0]=bm
  b['adult_export_exclude']=True;b['unity_material_only']=True
 # Wastepaper basket is shallowly filled with faceted sheets, tucked to the side.
 b=empty('Adult_WasteBasket',(7.95,4.65,0),r)
 cyl('Adult_Basket_Bottom',(0,0,.04),.21,.055,'Graphite',b,vertices=12)
 for i in range(12):
  a=i*math.tau/12;rod('Adult_Basket_Rib',(math.cos(a)*.18,math.sin(a)*.18,.04),(math.cos(a)*.23,math.sin(a)*.23,.52),.012,'Graphite',b)
 for zz,rr in [(.13,.19),(.31,.211),(.51,.233)]:
  for i in range(12):
   a=i*math.tau/12;aa=(i+1)*math.tau/12;rod('Adult_Basket_Ring',(math.cos(a)*rr,math.sin(a)*rr,zz),(math.cos(aa)*rr,math.sin(aa)*rr,zz),.009,'Graphite',b)
 for i in range(10):
  a=i*2.4;box('Adult_WastePaper_%02d'%i,(math.cos(a)*.11,math.sin(a)*.11,.25+i*.023),(.18,.17,.045),'Paper',b,bevel=.018,rot=(.15*math.sin(a),.23*math.cos(a),a))
 return r
