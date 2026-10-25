"""Add a packed, readable student wardrobe using existing low-poly materials.

Only adds decorative clothes. Does not edit furniture, original garments, actions,
materials or draw state; does not save, export, render, or change the current frame.
Call run() from the parent modeling script after inspecting the active student room.
"""
import bpy, math, json, hashlib
from pathlib import Path
from mathutils import Vector, Matrix

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
PREFIX='StudentV9_Wardrobe_'
_builder_ns={'__name__':'wardrobe_builder_helpers'}
exec(compile((BASE/'10_drawer_contents_monitor.py').read_text(encoding='utf-8').split('\ndef gamepad(')[0],
             '10_drawer_contents_monitor_Builder','exec'),_builder_ns)
Builder=_builder_ns['Builder']

# Existing project materials only; the jacket and matching folded trousers use blue/white.
BLUE='StudentV2_Blue';CREAM='StudentV2_Cream';SAGE='StudentV2_Sage'
INK='StudentV2_Ink';OCHRE='StudentV2_Ochre';STEEL='StudentV2_SteelHighlight'
CORAL='STUDENT_CHILD_Box_coral';LINEN='STUDENT_MOL_Linen';OAK='STUDENT_MOL_HoneyOak'

def xz(b,outline,y0,y1,mat):
    """A closed extruded clothing silhouette, with its front toward local -Y."""
    n=len(outline)
    verts=[(x,y,z) for y in (y0,y1) for x,z in outline]
    faces=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]
    faces.extend((i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n))
    b.add(verts,faces,mat)

def hanger(b,width,depth_y):
    # Clothes fronts sit at a different depth from the old display-style garments.
    # Each hook still rests on the unchanged rail, y=.018, z=1.973.
    hook=[(.016*math.cos(math.radians(a)),.018,.016*math.sin(math.radians(a))+1.961)
          for a in range(-35,226,35)]
    b.tube(hook,.0025,STEEL,n=6)
    b.tube([hook[-1],(0,.018,1.922),(0,depth_y,1.888)],.0025,STEEL,n=6)
    w=width*.36
    b.tube([(0,depth_y,1.891),(-w,depth_y,1.806),(w,depth_y,1.806),(0,depth_y,1.891)],.0035,OAK,n=6)

def jacket(width,bottom,body_y,kind):
    b=Builder();w=width;front=body_y-.024;back=body_y+.024
    shell={'uniform':BLUE,'coat':CREAM,'hoodie':SAGE,'windbreaker':CORAL}[kind]
    cuff=1.285 if kind!='coat' else 1.235
    outline=[(-.11*w,1.835),(-.30*w,1.815),(-.46*w,1.745),(-.50*w,cuff+.015),
             (-.34*w,cuff),(-.30*w,1.62),(-.34*w,bottom),(.34*w,bottom),
             (.30*w,1.62),(.34*w,cuff),(.50*w,cuff+.015),(.46*w,1.745),
             (.30*w,1.815),(.11*w,1.835),(.07*w,1.79),(-.07*w,1.79)]
    xz(b,outline,front,back,shell)
    hanger(b,w,body_y)
    # Broad fabric panels, cuffs, folded collars, and shallow seams read at room scale.
    b.box((0,body_y,bottom+.012),(.68*w,.052,.024),BLUE if kind=='uniform' else shell)
    for sign in (-1,1):
        b.box((sign*.419*w,body_y,cuff+.016),(.17*w,.052,.030),CREAM if kind=='uniform' else shell)
    if kind=='uniform':
        # White torso/shoulder panels with cobalt sleeves: Chinese school tracksuit.
        xz(b,[(-.295*w,1.76),(-.24*w,bottom+.041),(.24*w,bottom+.041),(.295*w,1.76),
              (.11*w,1.792),(-.11*w,1.792)],front-.0025,front-.0005,CREAM)
        for sign in (-1,1):
            xz(b,[(sign*.31*w,1.79),(sign*.43*w,1.735),(sign*.468*w,cuff+.043),
                  (sign*.435*w,cuff+.039),(sign*.399*w,1.716),(sign*.29*w,1.771)],
               front-.003,front-.001,CREAM)
            xz(b,[(sign*.365*w,1.75),(sign*.397*w,1.715),(sign*.431*w,cuff+.041),
                  (sign*.404*w,cuff+.038),(sign*.369*w,1.702),(sign*.338*w,1.738)],
               front-.0035,front-.0015,CREAM)
            b.box((sign*.023,body_y,1.814),(.033,.055,.039),BLUE)
        b.box((0,front-.004,(1.783+bottom+.035)/2),(.005,.004,1.783-bottom-.035),INK)
        b.box((0,front-.007,1.737),(.010,.004,.019),STEEL)
        b.box((-.058,front-.004,1.665),(.031,.003,.035),BLUE)
        b.box((-.058,front-.006,1.666),(.019,.001,.006),CREAM)
        b.box((-.058,front-.006,1.655),(.014,.001,.004),CREAM)
        for sign in (-1,1):
            xz(b,[(sign*.018,bottom+.177),(sign*.080,bottom+.217),
                  (sign*.085,bottom+.209),(sign*.023,bottom+.169)],front-.003,front-.001,BLUE)
    elif kind=='coat':
        for sign in (-1,1):
            xz(b,[(sign*.032,1.826),(sign*.082,1.778),(sign*.047,1.654),(0,1.734)],
               front-.005,front-.001,OCHRE)
            b.box((sign*.067,front-.003,bottom+.235),(.062,.004,.013),OCHRE)
        b.box((.006,front-.002,(bottom+1.665)/2),(.008,.002,1.665-bottom),OCHRE)
        for z in [1.58,1.44,1.30,1.16]:
            b.tube([(.006,front-.003,z),(.006,front-.009,z)],.004,INK,n=8)
    else:
        b.box((0,front-.003,(1.79+bottom+.028)/2),(.005,.003,1.79-bottom-.028),CREAM if kind=='windbreaker' else INK)
        for sign in (-1,1):
            b.box((sign*.064,front-.003,bottom+.190),(.071,.003,.008),CREAM if kind=='windbreaker' else LINEN)
        if kind=='hoodie':
            xz(b,[(-.061,1.811),(-.061,1.857),(-.038,1.895),(0,1.904),(.038,1.895),(.061,1.857),(.061,1.811)],
               body_y-.015,body_y+.041,SAGE)
            xz(b,[(-.041,1.817),(-.040,1.851),(-.023,1.877),(0,1.884),(.023,1.877),(.040,1.851),(.041,1.817)],
               body_y-.017,body_y-.015,INK)
            for sign in (-1,1):b.tube([(sign*.026,front-.004,1.79),(sign*.022,front-.004,1.68)],.0017,CREAM,n=6)
        else:
            b.box((0,front-.003,1.69),(.62*w,.003,.034),CREAM)
    return b

def folded(width,depth,height,mat,kind='sweater'):
    b=Builder();w=width/2;d=depth/2;c=min(.012,width*.04)
    outline=[(-w+c,-d),(w-c,-d),(w,-d+c),(w,d-c),(w-c,d),(-w+c,d),(-w,d-c),(-w,-d+c)]
    b.prism(outline,0,height,mat,bevel=min(.006,height*.17))
    # A doubled front fold and side sleeve seams separate textile from a rigid box.
    b.box((0,-d-.0008,height*.30),(width*.87,.0016,.0025),LINEN if mat!=LINEN else CREAM)
    for sign in (-1,1):
        b.tube([(sign*w*.90,-d*.80,height+.0007),(sign*w*.77,d*.45,height+.0007)],.001,CREAM,n=6)
    if kind=='uniform_trousers':
        # Two folded legs with white outer stripes and a central crease.
        for sign in (-1,1):
            b.box((sign*w*.80,0,height+.001),(.010,depth*.87,.002),CREAM)
            b.box((sign*w*.80,-d-.001,height*.54),(.010,.002,height*.62),CREAM)
        b.box((0,0,height+.0006),(.002,depth*.87,.0012),INK)
    elif kind=='uniform_jacket':
        b.box((0,0,height+.001),(width*.62,depth*.88,.002),CREAM)
        b.box((0,0,height+.0025),(.005,depth*.90,.001),BLUE)
        for sign in (-1,1):b.box((sign*w*.83,0,height+.001),(.008,depth*.85,.002),CREAM)
    else:
        # Collar folded onto the top-facing shirt, with a small contrasting neck opening.
        b.prism([(-.025,d*.48),(-.034,d*.75),(.034,d*.75),(.025,d*.48)],height+.0002,height+.0025,INK)
        for sign in (-1,1):
            b.prism([(sign*.006,d*.70),(sign*.030,d*.80),(sign*.043,d*.51),(sign*.018,d*.40)],
                    height+.001,height+.0035,CREAM if mat!=CREAM else LINEN)
    return b

def signature(obj):
    geometry=None
    if obj.type=='MESH':
        geometry=hashlib.sha256(repr(([(tuple(v.co)) for v in obj.data.vertices],
                    [(tuple(f.vertices),f.material_index) for f in obj.data.polygons],
                    [m.name for m in obj.data.materials])).encode()).hexdigest()
    return geometry,tuple(tuple(row) for row in obj.matrix_world),obj.parent.name if obj.parent else None

def run():
    s=bpy.context.scene
    assert s.name=='MOL_StudentBedroom',s.name
    assert not any(o.name.startswith(PREFIX) for o in s.objects),'Wardrobe fill already exists.'
    cab=s.objects['Child_Wardrobe_Root'];trousers=s.objects['Child_Wardrobe_TrousersBody']
    layout=json.loads((BASE/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
    reference=next(o for o in layout['objects'] if o['sourceName']=='Child_Wardrobe_Root')
    expected=Matrix(reference['worldMatrixBlender'])
    bpy.context.view_layer.update()
    assert max(abs(cab.matrix_world[r][c]-expected[r][c]) for r in range(4) for c in range(4))<1e-4, \
        'Wardrobe root differs from the exported layout; inspect placement before adding clothes.'
    required={BLUE,CREAM,SAGE,INK,OCHRE,STEEL,CORAL,LINEN,OAK}
    assert all(m in bpy.data.materials for m in required),sorted(m for m in required if m not in bpy.data.materials)
    originals=[cab]+list(cab.children_recursive)
    before={o.name:signature(o) for o in originals};old_actions=sorted(bpy.data.actions.keys())
    old_materials=sorted(bpy.data.materials.keys());added=[];garments=[]

    def put(builder,label,position,kind,region):
        obj=builder.make(PREFIX+label,cab,position)
        # Builder belongs to the drawer-accessory script; wardrobe clothes are not drawer contents.
        if 'student_drawer_content' in obj:del obj['student_drawer_content']
        obj['unity_collider']='none';obj['decorative_only']=True
        obj['student_wardrobe_content']=True;obj['garment_type']=kind;obj['wardrobe_region']=region
        added.append(obj);garments.append({'name':obj.name,'garment_type':kind,'region':region})
        return obj

    # Original left trousers stay visible. Front coats occupy the center and right;
    # two more garments sit behind the original shirts, separated in depth.
    for label,x,y,w,bottom,kind,description in [
        ('SchoolTracksuit_Jacket',.005,-.115,.336,1.060,'uniform','Blue-white Chinese school tracksuit jacket'),
        ('Beige_LongCoat',.345,-.105,.310,.945,'coat','Cream long coat with lapels and buttons'),
        ('Sage_HoodedJacket',-.190,.145,.336,1.020,'hoodie','Sage hooded outer jacket behind existing clothes'),
        ('Coral_Windbreaker',.205,.145,.330,.940,'windbreaker','Coral sports windbreaker behind existing clothes'),
    ]:
        # Geometry is expressed in cabinet space, so only the X placement belongs to the object transform.
        put(jacket(w,bottom,y,kind),label,(x,0,0),description,'hanging bay')

    # Lower shelf left: fill the unused space below the retained left-hand trousers.
    z=.549
    for i,(mat,h,kind) in enumerate([(SAGE,.052,'sweater'),(CREAM,.049,'sweater'),(CORAL,.051,'sweater'),
                                    (LINEN,.050,'sweater'),(BLUE,.047,'uniform_trousers'),(BLUE,.046,'uniform_trousers')],1):
        put(folded(.332,.300,h,mat,kind),'LowerLeft_%02d'%i,(-.320+(i%2)*.003,-.020,z),
            'Folded school tracksuit trousers' if kind=='uniform_trousers' else 'Folded sweater','lower shelf left')
        z+=h+.004
    # Raise the existing central stack; its collar geometry reaches just above z .678.
    z=.683
    for i,(mat,h,kind) in enumerate([(SAGE,.045,'sweater'),(BLUE,.043,'uniform_jacket'),
                                    (CREAM,.046,'sweater'),(CORAL,.047,'sweater')],1):
        put(folded(.324,.252,h,mat,kind),'LowerCenter_%02d'%i,(.120+(i%2)*.003,-.040,z),
            'Folded school uniform top' if kind=='uniform_jacket' else 'Folded shirt','above existing folded shirts')
        z+=h+.004
    # The narrow right-hand slot holds compact folded shirts; no extra furniture is added.
    z=.549
    for i,mat in enumerate([CREAM,OCHRE,SAGE,BLUE,LINEN],1):
        put(folded(.190,.270,.039,mat),'LowerRight_%02d'%i,(.422,-.035,z),'Compact folded shirt','lower shelf right')
        z+=.043
    # Top shelf has approximately .16m headroom: three two-item stacks stay below z2.20.
    for stack,x in enumerate([-.340,0,.340],1):
        z=2.083
        for level,(mat,kind) in enumerate([(CREAM if stack!=2 else SAGE,'sweater'),
                                          (BLUE if stack==1 else CORAL if stack==2 else LINEN,
                                           'uniform_jacket' if stack==1 else 'sweater')],1):
            put(folded(.300,.344,.045,mat,kind),'Upper_%02d_%02d'%(stack,level),(x,-.010,z),
                'Folded school uniform top' if kind=='uniform_jacket' else 'Folded seasonal sweater','top shelf')
            z+=.049

    bpy.context.view_layer.update();inv=cab.matrix_world.inverted();bounds=[]
    for obj in added:
        points=[inv@obj.matrix_world@v.co for v in obj.data.vertices]
        lo=[min(v[i] for v in points) for i in range(3)];hi=[max(v[i] for v in points) for i in range(3)]
        # The original closed doors start around local y=-.307. Keep every new part
        # at least 10cm behind that plane; all garment shapes remain inside the carcass.
        assert lo[0]>-.525 and hi[0]<.525,(obj.name,lo,hi)
        assert lo[1]>-.205 and hi[1]<.235,(obj.name,lo,hi)
        assert lo[2]>=.5489 and hi[2]<2.220,(obj.name,lo,hi)
        assert obj.parent==cab and obj.get('unity_collider')=='none' and obj.animation_data is None
        assert not obj.get('student_drawer_content',False)
        bounds.append({'name':obj.name,'local_minimum':lo,'local_maximum':hi,'materials':[m.name for m in obj.data.materials]})
    changed=[o.name for o in originals if signature(o)!=before[o.name]]
    assert not changed,changed
    assert sorted(bpy.data.actions.keys())==old_actions,'Existing actions changed unexpectedly'
    assert sorted(bpy.data.materials.keys())==old_materials,'This script must not create or remove materials'
    assert signature(trousers)==before[trousers.name],'Original left trousers must remain unchanged'
    report={'added_count':len(added),'hanging_outerwear_count':4,'folded_garment_count':21,
            'root':cab.name,'root_matrix_from_layout':reference['worldMatrixBlender'],
            'local_structure_reference':{'closed_door_y':-.307,'lower_shelf_top':.548,'rail_z':1.973,'upper_shelf_top':2.082},
            'original_wardrobe_objects_preserved':not changed,'original_left_trousers_preserved':True,
            'existing_actions_and_materials_preserved':True,'garments':garments,'bounds':bounds,
            'note':'Only decorative meshes were added. No save/export/render or interaction components.'}
    print(json.dumps(report,ensure_ascii=False))
    return report
