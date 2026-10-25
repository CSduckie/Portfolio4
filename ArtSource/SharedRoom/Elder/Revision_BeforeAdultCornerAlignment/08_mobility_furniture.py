"""Level04 recliner and wheelchair visuals. build(C,root), no live side effects.

Uses elder_common helpers and palette; all coordinates are Blender (x,depth,height)
relative to the identity room root. Never loads/deletes/saves/exports a scene.
Offline helper geometry check:107 objects/105 meshes. Rear-wheel annuli are closed
and outward-wound; wheelchair collider bounds include footrests and push handles.
"""
import math


def build(C,root):
    made=[]
    def keep(o):
        made.append(o)
        return o
    def empty(name,pos):
        o=keep(C.empty(name,pos,root));o['unity_collider']='none'
        return o
    def box(name,pos,size,material,parent,bevel=.006,collider=False,rot=(0,0,0)):
        return keep(C.box(name,pos,size,material,parent,bevel=bevel,collider=collider,rot=rot))
    def cyl(name,pos,r,depth,material,parent,vertices=16,rot=(0,0,0),collider=False):
        return keep(C.cyl(name,pos,r,depth,material,parent,vertices=vertices,rot=rot,collider=collider))
    def rod(name,a,b,r,material,parent,collider=False,vertices=8):
        o=keep(C.rod(name,a,b,r,material,parent,vertices=vertices))
        o['unity_collider']='mesh' if collider else 'none'
        return o
    def mesh(name,vertices,faces,material,parent,pos=(0,0,0),collider=False):
        return keep(C.mesh(name,vertices,faces,material,parent=parent,pos=pos,collider=collider))
    def add(a,b):return tuple(x+y for x,y in zip(a,b))
    def rx(p,angle):
        x,y,z=p;c=math.cos(angle);s=math.sin(angle)
        return (x,c*y-s*z,s*y+c*z)

    recliner=empty('Elder_Recliner_Root',(4.35,7.25,0))
    recliner['front_blender']='-Y'
    recliner['purpose']='upholstered reclining lounge chair with extended leg support; static decor'
    # Six wood feet leave the nearby floor-lamp base entirely outside their X.
    for i,(x,y,h) in enumerate([(-.41,-.16,.25),(.41,-.16,.25),(-.41,.62,.25),(.41,.62,.25),(-.36,-1.15,.23),(.36,-1.15,.23)]):
        box('Elder_Recliner_WoodFoot_%02d'%i,(x,y,h/2),(.10,.10,h),'Walnut',recliner,bevel=.014,collider=True)
    box('Elder_Recliner_LowerFrame',(0,.22,.29),(1.06,1.10,.15),'Walnut',recliner,bevel=.028,collider=True)
    box('Elder_Recliner_Seat',(0,.24,.415),(1.04,1.10,.13),'SageLight',recliner,bevel=.046,collider=True)
    back_center=(0,.908,.66);back_angle=-math.pi/6
    box('Elder_Recliner_ReclinedBack',back_center,(1.04,.19,.76),'SageLight',recliner,bevel=.047,collider=True,rot=(back_angle,0,0))
    # Back's long axis leans 30 degrees away from vertical toward the rear (+Y).
    box('Elder_Recliner_BackSeam',add(back_center,rx((0,-.099,-.14),back_angle)),(.89,.002,.008),'Sage',recliner,bevel=.001,rot=(back_angle,0,0))
    leg_angle=math.radians(8)
    box('Elder_Recliner_ExtendedLegrest',(0,-.86,.335),(1.00,1.17,.13),'SageLight',recliner,bevel=.045,collider=True,rot=(leg_angle,0,0))
    box('Elder_Recliner_LegrestUnderframe',(0,-.85,.255),(.90,1.00,.060),'Walnut',recliner,bevel=.014,collider=True,rot=(leg_angle,0,0))
    for side in (-1,1):
        rod('Elder_Recliner_LegrestBrace_%s'%side,(side*.40,-.34,.27),(side*.40,-1.22,.17),.022,'Graphite',recliner,collider=True)
        box('Elder_Recliner_Arm_%s'%side,(side*.535,.18,.555),(.13,.98,.28),'Sage',recliner,bevel=.040,collider=True)
        box('Elder_Recliner_ArmPad_%s'%side,(side*.535,.18,.709),(.13,1.03,.055),'SageLight',recliner,bevel=.018,collider=True)
    for i,y in enumerate((-.42,.04)):
        center=add((0,-.86,.335),rx((0,y,.0665),leg_angle))
        box('Elder_Recliner_LegrestSeam_%d'%i,center,(.88,.005,.002),'Sage',recliner,bevel=0,rot=(leg_angle,0,0))

    # Small woven-check blanket follows the leaned back rather than floating
    # upright. All coordinates below are in the backrest's own local frame.
    def blanket(name,local,size):
        return box(name,add(back_center,rx(local,back_angle)),size,'PaperEdge',recliner,bevel=.001,rot=(back_angle,0,0))
    blanket('Elder_Recliner_Blanket_Front',(-.12,-.102,.165),(.65,.008,.43))
    for i,x in enumerate((-.34,-.12,.10)):
        box('Elder_Recliner_Blanket_FrontLong_%d'%i,add(back_center,rx((x,-.107,.165),back_angle)),(.007,.002,.43),'Terracotta' if i!=1 else 'Fabric',recliner,bevel=0,rot=(back_angle,0,0))
    for i,z in enumerate((.01,.11,.21,.31)):
        box('Elder_Recliner_Blanket_FrontCross_%d'%i,add(back_center,rx((-.12,-.107,z),back_angle)),(.65,.002,.006),'Terracotta',recliner,bevel=0,rot=(back_angle,0,0))
    blanket('Elder_Recliner_Blanket_Top',(-.12,.004,.382),(.65,.216,.008))
    for i,x in enumerate((-.34,-.12,.10)):
        box('Elder_Recliner_Blanket_TopCheck_%d'%i,add(back_center,rx((x,.004,.387),back_angle)),(.007,.216,.002),'Terracotta' if i!=1 else 'Fabric',recliner,bevel=0,rot=(back_angle,0,0))
    blanket('Elder_Recliner_Blanket_Rear',(-.12,.104,.30),(.65,.008,.16))
    for i,x in enumerate((-.34,-.12,.10)):
        box('Elder_Recliner_Blanket_RearCheck_%d'%i,add(back_center,rx((x,.109,.30),back_angle)),(.007,.002,.16),'Terracotta' if i!=1 else 'Fabric',recliner,bevel=0,rot=(back_angle,0,0))

    wheelchair=empty('Elder_Wheelchair_Root',(-3.5,2.80,0))
    wheelchair['front_blender']='+Y'
    wheelchair['purpose']='manual wheelchair; static furniture, no new gameplay'
    # A true annular mesh leaves the wheel centre open so spokes and push rings
    # have an unmistakable wheelchair silhouette. Axis is Blender X.
    def x_ring(name,center,outer,inner,width,material,segments=24,collider=True):
        vertices=[]
        for x,radius in [(-width/2,outer),(width/2,outer),(-width/2,inner),(width/2,inner)]:
            vertices.extend((x,radius*math.cos(2*math.pi*i/segments),radius*math.sin(2*math.pi*i/segments)) for i in range(segments))
        faces=[]
        for i in range(segments):
            j=(i+1)%segments;a,b,c,d=i,segments+i,2*segments+i,3*segments+i
            aj,bj,cj,dj=j,segments+j,2*segments+j,3*segments+j
            faces.extend([(a,aj,bj,b),(c,d,dj,cj),(a,c,cj,aj),(b,bj,dj,d)])
        return mesh(name,vertices,faces,material,wheelchair,pos=center,collider=collider)
    for side in (-1,1):
        x=side*.43;center=(x,-.22,.31)
        x_ring('Elder_Wheelchair_RearWheel_Tire_%s'%side,center,.31,.267,.055,'Dark')
        x_ring('Elder_Wheelchair_RearWheel_Rim_%s'%side,center,.276,.261,.018,'Metal')
        x_ring('Elder_Wheelchair_RearWheel_PushRing_%s'%side,(side*.488,-.22,.31),.268,.256,.012,'Metal')
        cyl('Elder_Wheelchair_RearWheel_Hub_%s'%side,center,.032,.11,'Metal',wheelchair,rot=(0,math.pi/2,0),collider=True)
        for i in range(8):
            a=2*math.pi*i/8
            rim=(x,-.22+.261*math.cos(a),.31+.261*math.sin(a))
            rod('Elder_Wheelchair_RearWheel_Spoke_%s_%d'%(side,i),(x+side*.012,-.22,.31),rim,.0033,'Metal',wheelchair)
        for i in range(3):
            a=2*math.pi*i/3;y=-.22+.260*math.cos(a);z=.31+.260*math.sin(a)
            rod('Elder_Wheelchair_RearWheel_PushRingMount_%s_%d'%(side,i),(x,y,z),(side*.488,y,z),.004,'Metal',wheelchair,collider=True)
    rod('Elder_Wheelchair_RearWheel_Axle',(-.43,-.22,.31),(.43,-.22,.31),.018,'Metal',wheelchair,collider=True)
    box('Elder_Wheelchair_SeatFabric',(0,-.03,.49),(.56,.56,.055),'Dark',wheelchair,bevel=.012,collider=True)
    box('Elder_Wheelchair_BackFabric',(0,-.34,.76),(.57,.045,.49),'Dark',wheelchair,bevel=.012,collider=True,rot=(math.radians(8),0,0))
    for side in (-1,1):
        x=side*.30
        rod('Elder_Wheelchair_SeatRail_%s'%side,(x,-.32,.467),(x,.27,.467),.019,'Metal',wheelchair,collider=True)
        rod('Elder_Wheelchair_BackRail_%s'%side,(side*.29,-.31,.40),(side*.29,-.405,1.04),.018,'Metal',wheelchair,collider=True)
        rod('Elder_Wheelchair_PushHandleTube_%s'%side,(side*.29,-.405,1.04),(side*.29,-.59,1.071),.018,'Metal',wheelchair,collider=True)
        rod('Elder_Wheelchair_PushHandleGrip_%s'%side,(side*.29,-.48,1.053),(side*.29,-.615,1.075),.022,'Graphite',wheelchair,collider=True)
        rod('Elder_Wheelchair_FrontFrame_%s'%side,(x,.27,.467),(x,.39,.27),.017,'Metal',wheelchair,collider=True)
        box('Elder_Wheelchair_Armrest_%s'%side,(side*.335,-.035,.72),(.09,.53,.045),'Graphite',wheelchair,bevel=.012,collider=True)
        for i,y in enumerate((-.25,.18)):
            rod('Elder_Wheelchair_ArmSupport_%s_%d'%(side,i),(side*.305,y,.48),(side*.335,y,.696),.014,'Metal',wheelchair,collider=True)
        # Small front casters, including forks and the vertical swivel mounting.
        cyl('Elder_Wheelchair_FrontCaster_Tire_%s'%side,(x,.39,.0675),.0675,.045,'Dark',wheelchair,rot=(0,math.pi/2,0),collider=True)
        cyl('Elder_Wheelchair_FrontCaster_Hub_%s'%side,(x,.39,.0675),.018,.060,'Metal',wheelchair,rot=(0,math.pi/2,0),collider=True)
        for j,offset in enumerate((-.030,.030)):
            rod('Elder_Wheelchair_FrontCaster_Fork_%s_%d'%(side,j),(x+offset,.39,.0675),(x+offset,.39,.23),.010,'Metal',wheelchair,collider=True)
        rod('Elder_Wheelchair_FrontCaster_ForkBridge_%s'%side,(x-.030,.39,.23),(x+.030,.39,.23),.010,'Metal',wheelchair,collider=True)
        cyl('Elder_Wheelchair_FrontCaster_Swivel_%s'%side,(x,.39,.265),.016,.070,'Metal',wheelchair,collider=True)
        # Every piece of the footrest and push-handle assembly is collidable.
        rod('Elder_Wheelchair_Footrest_Hanger_%s'%side,(side*.275,.26,.46),(side*.275,.49,.18),.016,'Metal',wheelchair,collider=True)
        rod('Elder_Wheelchair_Footrest_Bracket_%s'%side,(side*.275,.49,.18),(side*.16,.55,.16),.016,'Metal',wheelchair,collider=True)
        box('Elder_Wheelchair_Footrest_Plate_%s'%side,(side*.16,.575,.16),(.25,.23,.025),'Graphite',wheelchair,bevel=.008,collider=True,rot=(math.radians(6),0,0))
    rod('Elder_Wheelchair_FoldingCross_A',(-.30,-.18,.30),(.30,.20,.45),.014,'Metal',wheelchair,collider=True)
    rod('Elder_Wheelchair_FoldingCross_B',(.30,-.18,.30),(-.30,.20,.45),.014,'Metal',wheelchair,collider=True)

    assert len(made)<150,'Mobility furniture budget exceeded: '+str(len(made))
    return {'roots':[recliner,wheelchair],'reclinerRoot':recliner,'wheelchairRoot':wheelchair,
            'objects':made,'objectCount':len(made),'coordinateSpace':'Blender XYZ=(x,depth,height)',
            'newGameplay':False,'wheelchairFront':'+Y','reclinerFront':'-Y'}
