"""Purpose-built architecture around the existing 6.72 x 3.70m mirror."""
from adult_common import *
def build(parent):
 r=empty('Adult_Architecture',parent=parent)
 box('Adult_Floor_Substrate',(0,2.475,-.15),(17.2,14.55,.26),'Walnut',r,bevel=0,collider=False)
 # Quiet staggered oak strip floor; one continuous substrate is the walk collider.
 rng=random.Random(382)
 for row in range(29):
  y=-4.6+row*.49+.245
  cuts=[-8.4];x=-8.4+(1.9 if row%2 else 3.1)
  while x<8.4:cuts.append(x);x+=3.1
  cuts.append(8.4)
  for j,(a,b) in enumerate(zip(cuts,cuts[1:])):
   box('Adult_Floor_Plank_%02d_%02d'%(row,j),((a+b)/2,y,-.008),(b-a-.006,.484,.016),rng.choice(['Oak','OakLight','Oak']),r,bevel=.0015)
 # Wall shell, large west window with actual opening, full ceiling.
 box('Adult_Wall_Back',(0,9.66,2.3),(17.2,.22,4.6),'Plaster',r,collider=True)
 box('Adult_Wall_East',(8.51,2.475,2.3),(.22,14.55,4.6),'Plaster',r,collider=True)
 for name,y,dy,z,dz in [('WestFront',-1.3,6.6,2.3,4.6),('WestRear',8.6,1.9,2.3,4.6),('WestBelow',4.825,5.65,.58,1.16),('WestAbove',4.825,5.65,4.25,.7)]:
  box('Adult_Wall_'+name,(-8.51,y,z),(.22,dy,dz),'Plaster',r,collider=True)
 box('Adult_Wall_Front',(0,-4.71,2.3),(17.2,.22,4.6),'Plaster',r,collider=True)
 roof=box('Adult_Ceiling',(0,2.475,4.71),(17.2,14.55,.22),'Ceiling',r,bevel=.005,collider=True)
 roof['blender_hide_for_inspection']=True
 # Painted dado in a muted office sage, with flush oak and cream shadow trims.
 for name,pos,size in [('Back',(0,9.535,.62),(16.8,.025,1.24)),('East',(8.385,2.475,.62),(.025,14.15,1.24)),('Front',(0,-4.585,.62),(16.8,.025,1.24))]:
  box('Adult_Dado_'+name,pos,size,'Sage',r,bevel=0)
 for name,pos,size in [('Back',(0,9.51,.08),(16.8,.06,.16)),('East',(8.36,2.475,.08),(.06,14.15,.16)),('West',(-8.36,2.475,.08),(.06,14.15,.16)),('Front',(0,-4.56,.08),(16.8,.06,.16))]:
  box('Adult_Skirting_'+name,pos,size,'Walnut',r,bevel=.004)
 for name,pos,size in [('Back',(0,9.50,1.27),(16.8,.07,.055)),('East',(8.35,2.475,1.27),(.07,14.15,.055)),('Front',(0,-4.55,1.27),(16.8,.07,.055))]:
  box('Adult_DadoCap_'+name,pos,size,'OakLight',r,bevel=.005)
 for name,pos,size in [('Back',(0,9.48,4.43),(16.8,.15,.16)),('East',(8.33,2.475,4.43),(.15,14.15,.16)),('West',(-8.33,2.475,4.43),(.15,14.15,.16)),('Front',(0,-4.53,4.43),(16.8,.15,.16))]:
  box('Adult_Cornice_'+name,pos,size,'Ceiling',r,bevel=.006)
 # Wood reveal, pale blue glazing and partially raised Venetian blinds.
 win=empty('Adult_WestWindow',parent=r)
 for i,y in enumerate([2,3.88,5.76,7.65]):box('Adult_Window_Mullion_%d'%i,(-8.4,y,2.53),(.19,.065,2.82),'Ceiling',win,collider=True)
 for i,z in enumerate([1.13,2.52,3.94]):box('Adult_Window_Rail_%d'%i,(-8.4,4.825,z),(.19,5.82,.08),'Ceiling',win,collider=True)
 box('Adult_Window_Sill',(-8.29,4.825,1.12),(.45,6,.09),'OakLight',win,collider=True)
 box('Adult_Window_Glazing',(-8.53,4.825,2.53),(.014,5.6,2.75),'Glass',win,bevel=0,collider=True)
 # Glazing is translucent in previews; importer receives explicit transmission/alpha.
 gm=mat('Glass');p=next(n for n in gm.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Transmission Weight'].default_value=.85;p.inputs['Alpha'].default_value=.16
 gm.diffuse_color=(*gm.diffuse_color[:3],.16)
 for i in range(8):
  box('Adult_Blind_Slat_%02d'%i,(-8.22,4.825,3.86-i*.09),(.15,5.67,.024),'Paper',win,bevel=.003,rot=(0,math.radians(-12),0))
 for y in [2.28,4.8,7.36]:rod('Adult_Blind_Cord',(-8.18,y,3.92),(-8.18,y,3.16),.007,'PaperEdge',win)
 # Exterior context uses solid stylised buildings, kept outside all walkable space.
 city=empty('Adult_Exterior',parent=r)
 box('Adult_Exterior_Sky',(-14,4.7,3.5),(.12,20,13),'Sky',city,bevel=0)
 for i in range(8):
  y=-3.5+i*2.2;h=rng.uniform(2.5,5.0)
  box('Adult_City_Block_%02d'%i,(-11.5+rng.uniform(-.8,.3),y,h/2-1.3),(1.2,1.6,h),'City' if i%2 else 'SageLight',city,bevel=.025)
  for zz in range(2,5):
   for yy in (-.4,.4):box('Adult_City_Window',(-10.82,y+yy,zz*.56-.6),(.015,.32,.25),'Sky',city,bevel=0)
 # Closed visual entry; it is not a restored company gate/key gameplay object.
 door=empty('Adult_OfficeEntry',pos=(.3,-4.47,0),parent=r)
 box('Adult_EntryLeaf',(0,0,1.2),(1.25,.085,2.4),'Oak',door,collider=True)
 for x in (-.69,.69):box('Adult_EntryJamb',(x,.01,1.24),(.1,.17,2.48),'Walnut',door,collider=True)
 box('Adult_EntryHeader',(0,.01,2.51),(1.48,.17,.12),'Walnut',door)
 box('Adult_EntryGlass',(0,.049,1.69),(.82,.018,.83),'SageLight',door,bevel=.012)
 for x in (-.45,.45):box('Adult_EntryGlassBead',(x,.064,1.69),(.045,.025,.91),'Walnut',door)
 for z in (1.235,2.145):box('Adult_EntryGlassBead',(0,.064,z),(.94,.025,.045),'Walnut',door)
 cyl('Adult_EntryLatch',(.46,.08,1.04),.045,.045,'Brass',door,rot=(math.pi/2,0,0))
 rod('Adult_EntryLever',(.46,.11,1.04),(.28,.11,1.04),.017,'Brass',door)
 text('Adult_EntryNumber','03',(0,.072,2.23),.13,'Paper',door,rot=(math.pi/2,0,math.pi))
 # Felt rug grounds the open centre, with no collider lip.
 rug=box('Adult_Central_Rug',(0,2.35,.008),(5.65,6.2,.016),'Carpet',r,bevel=.006)
 for x in [-2.75,2.75]:box('Adult_Rug_Stitch',(x,2.35,.017),(.014,6,.003),'PaperEdge',r,bevel=0)
 for y in [-.65,5.35]:box('Adult_Rug_Stitch',(0,y,.017),(5.5,.014,.003),'PaperEdge',r,bevel=0)
 # Three suspended linear luminaires; housing and emissive diffuser are exportable.
 for i,(x,y) in enumerate([(-5.1,2.3),(5.8,2.4),(0,5.3)]):
  for dx in [-.75,.75]:rod('Adult_PendantCable_%d'%i,(x+dx,y,4.58),(x+dx,y,3.93),.007,'Graphite',r)
  box('Adult_PendantHousing_%d'%i,(x,y,3.9),(2,.2,.09),'Graphite',r)
  box('Adult_PendantDiffuser_%d'%i,(x,y,3.852),(1.92,.14,.008),'Lamp',r,bevel=.002)
 # Existing live mirror is preview-only: never exported as a duplicate.
 mirror=empty('Preview_ExistingFloorMirror',parent=parent)
 box('Preview_ExistingMirrorSurface',(0,8.4,2),(6.72,.12,3.7),'Teal',mirror,bevel=0)
 for x in (-3.465,3.465):box('Preview_ExistingMirrorStile',(x,8.48,2),(.21,.2,4),'Walnut',mirror)
 for z in (.0,4):box('Preview_ExistingMirrorRail',(0,8.48,z),(7.14,.2,.16),'Walnut',mirror)
 for x in (-3.08,3.08):box('Preview_ExistingMirrorFoot',(x,8.52,.12),(.448,1.1,.24),'Walnut',mirror)
 box('Preview_ExistingMirrorBase',(0,8.32,.16),(7.42,.3,.32),'Walnut',mirror)
 exclude(mirror)
 return r
