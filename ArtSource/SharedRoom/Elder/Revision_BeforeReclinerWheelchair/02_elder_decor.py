"""Independent Elder decor module. build(C, root); Blender XYZ=x,depth,height.

C is elder_common (Adult helper API, ELDER_ material prefix). No scene loading,
deletion, saving, exporting, gameplay components or external texture dependencies.
All supplied coordinates are local to the identity room root.
"""
import math


def build(C, root):
    made=[]
    def keep(o):
        made.append(o)
        return o
    def empty(name,pos,parent=root):
        o=keep(C.empty(name,pos,parent));o['unity_collider']='none'
        return o
    def box(name,pos,size,mat,parent,bevel=.006,collider=False,rot=(0,0,0)):
        return keep(C.box(name,pos,size,mat,parent,bevel=bevel,collider=collider,rot=rot))
    def cyl(name,pos,r,depth,mat,parent,vertices=12,rot=(0,0,0),collider=False,radius_top=None):
        return keep(C.cyl(name,pos,r,depth,mat,parent,vertices=vertices,rot=rot,collider=collider,radius_top=radius_top))
    def rod(name,a,b,r,mat,parent,vertices=8):
        return keep(C.rod(name,a,b,r,mat,parent,vertices=vertices))
    def ry(p,angle):
        x,y,z=p;c=math.cos(angle);s=math.sin(angle)
        return (c*x+s*z,y,-s*x+c*z)
    def plus(a,b):
        return tuple(x+y for x,y in zip(a,b))

    # Shifted .045m left from the initial anchor to clear the reused bookcase.
    # Front is -X; maximum worldX is about5.0022 versus bookcase minimum5.04.
    chair=empty('Elder_ReadingArmchair_Root',(4.405,6.80,0))
    chair['front_blender']='-X'
    for i,(x,y) in enumerate([(-.40,-.48),(-.40,.48),(.40,-.48),(.40,.48)]):
        box('Elder_Armchair_Foot_%02d'%i,(x,y,.115),(.105,.105,.23),'Walnut',chair,bevel=.014)
    box('Elder_Armchair_Base',(-.015,0,.31),(1.02,1.22,.22),'Fabric',chair,bevel=.05,collider=True)
    box('Elder_Armchair_Seat',(-.10,0,.475),(.96,1.04,.20),'SageLight',chair,bevel=.07,collider=True)
    box('Elder_Armchair_Back',(.435,0,.79),(.30,1.20,.92),'Fabric',chair,bevel=.06,collider=True)
    back_angle=math.radians(8)
    box('Elder_Armchair_BackCushion',(.272,0,.91),(.20,1.04,.60),'SageLight',chair,bevel=.065,collider=True,rot=(0,back_angle,0))
    for side in (-1,1):
        box('Elder_Armchair_Arm_%s'%side,(-.055,side*.60,.61),(1.05,.20,.48),'Fabric',chair,bevel=.055,collider=True)
        box('Elder_Armchair_ArmPad_%s'%side,(-.07,side*.60,.847),(1.00,.19,.045),'SageLight',chair,bevel=.014)
    box('Elder_Armchair_SeatSeam',(-.578,0,.48),(.003,.86,.012),'Fabric',chair,bevel=.001)

    # Three connected cloth panels follow the sloping cushion, back top and rear.
    # Narrow geometry stripes form a woven check, not a texture dependency.
    def cloth_panel(name,center,size,angle,front=True,top=False):
        box(name,center,size,'PaperEdge',chair,bevel=.001,rot=(0,angle,0))
        if top:
            for i,y in enumerate((-.22,0,.22)):
                p=plus(center,ry((0,y,.0042),angle))
                box(name+'_Long_%d'%i,p,(size[0],.008,.002),'Terracotta' if i!=1 else 'Fabric',chair,bevel=0,rot=(0,angle,0))
            for i,x in enumerate((-.11,.11)):
                p=plus(center,ry((x,0,.0043),angle))
                box(name+'_Cross_%d'%i,p,(.007,size[1],.002),'Terracotta',chair,bevel=0,rot=(0,angle,0))
        else:
            normal=-.0042 if front else .0042
            for i,y in enumerate((-.22,0,.22)):
                p=plus(center,ry((normal,y,0),angle))
                box(name+'_Long_%d'%i,p,(.002,.008,size[2]),'Terracotta' if i!=1 else 'Fabric',chair,bevel=0,rot=(0,angle,0))
            for i,z in enumerate((-.105,-.035,.035,.105)):
                p=plus(center,ry((normal,0,z),angle))
                box(name+'_Cross_%d'%i,p,(.002,size[1],.006),'Terracotta',chair,bevel=0,rot=(0,angle,0))
    cloth_panel('Elder_Armchair_Blanket_Front',(.1885,0,1.06),(.006,.66,.30),back_angle)
    cloth_panel('Elder_Armchair_Blanket_Back',(.592,0,1.065),(.006,.66,.37),0,front=False)
    cloth_panel('Elder_Armchair_Blanket_Top',(.402,0,1.231),(.377,.66,.006),-math.atan2(.04,.375),top=True)

    table=empty('Elder_TeaTable_Root',(4.30,5.65,0))
    cyl('Elder_TeaTable_Top',(0,0,.5975),.38,.045,'OakLight',table,vertices=24,collider=True)
    cyl('Elder_TeaTable_Underframe',(0,0,.557),.22,.055,'Walnut',table,vertices=16,collider=True)
    for i in range(3):
        a=2*math.pi*i/3
        foot=(.27*math.cos(a),.27*math.sin(a),.025)
        top=(.15*math.cos(a),.15*math.sin(a),.56)
        leg=rod('Elder_TeaTable_Leg_%d'%i,foot,top,.028,'Walnut',table)
        leg['unity_collider']='mesh'
        cyl('Elder_TeaTable_Foot_%d'%i,(foot[0],foot[1],.0125),.045,.025,'Walnut',table,vertices=10)
    # Saucer and cup. Dark liquid sits inside a cream rim, with a low-poly handle.
    cyl('Elder_TeaCup_Saucer',(-.13,-.09,.625),.089,.010,'Paper',table,vertices=20)
    cup=empty('Elder_TeaCup_Root',(-.13,-.09,.63),table)
    cyl('Elder_TeaCup_Foot',(0,0,.009),.032,.018,'Paper',cup)
    cyl('Elder_TeaCup_Body',(0,0,.063),.047,.104,'Paper',cup,vertices=16,radius_top=.057)
    cyl('Elder_TeaCup_Tea',(0,0,.1155),.049,.0015,'Walnut',cup,vertices=16)
    handle=[(.044+.034*math.sin(t),0,.065+.036*math.cos(t)) for t in [math.pi*i/6 for i in range(7)]]
    for i in range(6):rod('Elder_TeaCup_Handle_%d'%i,handle[i],handle[i+1],.006,'Paper',cup)
    pot=empty('Elder_TeaPot_Root',(.13,.09,.62),table)
    cyl('Elder_TeaPot_Foot',(0,0,.008),.055,.016,'Terracotta',pot,vertices=16)
    cyl('Elder_TeaPot_Body',(0,0,.065),.080,.106,'Terracotta',pot,vertices=16,radius_top=.060)
    cyl('Elder_TeaPot_Lid',(0,0,.122),.065,.016,'OakLight',pot,vertices=16)
    cyl('Elder_TeaPot_LidKnob',(0,0,.140),.016,.023,'Walnut',pot)
    rod('Elder_TeaPot_Spout',(-.061,0,.077),(-.123,0,.147),.019,'Terracotta',pot)
    handle=[(.065+.044*math.sin(t),0,.068+.047*math.cos(t)) for t in [math.pi*i/6 for i in range(7)]]
    for i in range(6):rod('Elder_TeaPot_Handle_%d'%i,handle[i],handle[i+1],.008,'Terracotta',pot)

    lamp=empty('Elder_FloorLamp_Root',(5.15,7.60,0))
    cyl('Elder_FloorLamp_Base',(0,0,.035),.25,.07,'Walnut',lamp,vertices=16,collider=True)
    cyl('Elder_FloorLamp_BaseRing',(0,0,.075),.115,.015,'Brass',lamp,vertices=16)
    cyl('Elder_FloorLamp_Stem',(0,0,.905),.022,1.66,'Brass',lamp)
    rod('Elder_FloorLamp_Arm',(0,0,1.735),(-.23,0,1.735),.022,'Brass',lamp)
    cyl('Elder_FloorLamp_Shade',(-.23,0,1.65),.245,.29,'Paper',lamp,vertices=16,radius_top=.135)
    cyl('Elder_FloorLamp_Diffuser',(-.23,0,1.504),.220,.004,'Lamp',lamp,vertices=16)

    # Cabinet accessories use a base-contact anchor at the supplied .80m top.
    # Radio's display width is along depth(Y); its front faces the room (-X).
    radio=empty('Elder_Radio_Decor_Root',(5.0,1.10,.80))
    radio['purpose']='decorative radio; no gameplay interaction'
    for i,y in enumerate((-.12,.12)):
        box('Elder_Radio_Foot_%d'%i,(0,y,.007),(.10,.028,.014),'Dark',radio,bevel=.003)
    box('Elder_Radio_WoodCase',(0,0,.12),(.16,.34,.22),'Walnut',radio,bevel=.013)
    box('Elder_Radio_Speaker',(-.081,-.05,.126),(.003,.19,.146),'Dark',radio,bevel=.003)
    for i in range(7):
        box('Elder_Radio_Grille_%d'%i,(-.084,-.05,.068+i*.019),(.003,.177,.004),'OakLight',radio,bevel=.001)
    cyl('Elder_Radio_TuningKnob',(-.087,.113,.090),.022,.012,'Brass',radio,rot=(0,math.pi/2,0))
    box('Elder_Radio_KnobMark',(-.094,.113,.090),(.002,.003,.025),'Paper',radio,bevel=0)
    box('Elder_Radio_DialWindow',(-.082,.113,.174),(.003,.070,.038),'PaperEdge',radio,bevel=.002)
    box('Elder_Radio_DialLine',(-.084,.113,.174),(.001,.055,.002),'Ink',radio,bevel=0)

    glasses=empty('Elder_ReadingGlasses_Root',(4.95,2.12,.805))
    for side in (-1,1):
        cyl('Elder_Glasses_Rim_%s'%side,(side*.035,0,-.0025),.030,.005,'Graphite',glasses,vertices=12)
        cyl('Elder_Glasses_Lens_%s'%side,(side*.035,0,.0003),.026,.0012,'Glass',glasses,vertices=12)
        rod('Elder_Glasses_Temple_%s'%side,(side*.064,0,-.001),(side*.067,.052,-.002),.002,'Graphite',glasses)
        rod('Elder_Glasses_Fold_%s'%side,(side*.067,.052,-.002),(side*.023,.066,-.002),.002,'Graphite',glasses)
    rod('Elder_Glasses_Bridge',(-.006,0,-.001),(.006,0,-.001),.002,'Graphite',glasses)

    photo=empty('Elder_PhotoFrame_Decor_Root',(5.22,2.34,.80))
    box('Elder_PhotoFrame_Foot',(.026,0,.004),(.078,.15,.008),'Walnut',photo,bevel=.002)
    box('Elder_PhotoFrame_Frame',(0,0,.12),(.018,.18,.22),'Walnut',photo,bevel=.006)
    box('Elder_PhotoFrame_Paper',(-.010,0,.12),(.002,.146,.182),'PaperEdge',photo,bevel=.001)
    for i,(y,color) in enumerate([(-.033,'Terracotta'),(.032,'Oak')]):
        cyl('Elder_PhotoFrame_SilhouetteHead_%d'%i,(-.012,y,.157),.020,.002,color,photo,rot=(0,math.pi/2,0))
        box('Elder_PhotoFrame_SilhouetteBody_%d'%i,(-.012,y,.111),(.002,.042,.054),color,photo,bevel=.006)
    box('Elder_PhotoFrame_Horizon',(-.013,0,.075),(.001,.127,.002),'Ink',photo,bevel=0)
    rod('Elder_PhotoFrame_BackStand',(.008,0,.14),(.063,0,.009),.007,'Walnut',photo)

    # Separate open book visual. No geometry is allowed outside x±.4,y±.3,z±.05.
    # The bottom is exactly -.05, hence it sits on the .80m top at rootZ=.85.
    book=empty('Elder_Functional_BookAnnotations',(4.95,1.70,.85))
    book['elder_export_separate']=True
    book['elder_functional_item']='book_annotations'
    book['purpose']='visual-only open annotated book; bind existing Level04 gameplay root'
    book['allowed_local_bounds']='[-.4,-.3,-.05] to [.4,.3,.05]'
    box('Elder_AnnotatedBook_Cover',(0,0,-.047),(.78,.57,.006),'Terracotta',book,bevel=.002)
    box('Elder_AnnotatedBook_Spine',(0,0,-.015),(.024,.558,.05),'Walnut',book,bevel=.003)
    for side in (-1,1):
        angle=-side*math.radians(4)
        center=(side*.197,0,-.013)
        box('Elder_AnnotatedBook_Pages_%s'%side,center,(.372,.528,.032),'PaperEdge',book,bevel=.002,rot=(0,angle,0))
        def surface(u,v,lift):
            return plus(center,ry((u,v,.016+lift),angle))
        box('Elder_AnnotatedBook_TopSheet_%s'%side,surface(0,0,.001),(.366,.522,.0018),'Paper',book,bevel=.0005,rot=(0,angle,0))
        for i,(y,length) in enumerate([(-.16,.23),(-.08,.20),(0,.225),(.08,.17),(.16,.205)]):
            box('Elder_AnnotatedBook_Ink_%s_%d'%(side,i),surface(-side*.012,y,.0024),(length,.0025,.0007),'Ink',book,bevel=0,rot=(0,angle,0))
        if side==1:
            for i,y in enumerate((-.21,-.07,.07,.21)):
                box('Elder_AnnotatedBook_OrangeTab_%d'%i,surface(.176,y,.0036),(.045,.062,.003),'Terracotta',book,bevel=.001,rot=(0,angle,0))

    assert len(made)<160, 'Elder decor object budget exceeded: '+str(len(made))
    return {'roots':[chair,table,lamp,radio,glasses,photo,book],
            'bookRoot':book,'objects':made,'objectCount':len(made),
            'bookLocalBoundsLimit':((- .4,-.3,-.05),(.4,.3,.05)),
            'bookBottomZ':-.05,'roomCoordinates':'Blender XYZ=(x,depth,height)'}
