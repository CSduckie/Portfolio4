"""Author a separate openable low-poly violin case in the childhood room.

Only run() mutates Blender. No save/export/global timeline changes are performed.
The source lid has independent ViolinCase_Open/Close actions (1-25, 24 fps)
and an assigned preview action (1 closed, 25 open, 49 open, 73 closed).
The entire branch is flagged unity_additive_export for the separate add-on FBX.
"""
import math
import bpy
import bmesh
from mathutils import Vector

ROOT_NAME = 'Child_ViolinCase_Root'
LID_NAME = 'Child_ViolinCase_Lid'
HINGE = Vector((0.0, -0.160, 0.094))


def run():
    scene = bpy.context.scene
    assert scene.name == 'MOL_ChildhoodBedroom', scene.name
    assert ROOT_NAME not in scene.objects, 'Violin case exists; do not duplicate it.'
    shared = scene.objects['MOL_SharedRoom_Root']
    assert 'XYZ' in {x.identifier for x in bpy.types.Object.bl_rna.properties['rotation_mode'].enum_items}
    col = bpy.data.collections.new('37_Childhood_ViolinCase')
    scene.collection.children.link(col)
    made = []

    def empty(name, parent, loc=(0, 0, 0)):
        o = bpy.data.objects.new(name, None)
        col.objects.link(o)
        o.parent = parent
        o.location = loc
        made.append(o)
        return o

    root = empty(ROOT_NAME, shared, (1.95, -3.67, 0.015))
    root['unity_additive_export'] = True
    root['description'] = 'Navy shaped violin case, burgundy velvet, amber violin and fitted bow'
    root['interaction_name_zh'] = '小提琴盒'
    root['units'] = 'metres'
    lid = empty(LID_NAME, root, HINGE)
    lid.rotation_mode = 'XYZ'
    lid['unity_animator_parameter'] = 'IsOpen'
    lid['open_axis_blender'] = 'X'
    lid['open_degrees'] = 100.0

    def material(name, rgb, roughness=.65, metal=0.0):
        m = bpy.data.materials.get(name)
        if m is None:
            m = bpy.data.materials.new(name)
            m.use_nodes = True
            bsdf = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
            c = tuple(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in rgb)
            bsdf.inputs['Base Color'].default_value = (*c, 1)
            bsdf.inputs['Roughness'].default_value = roughness
            bsdf.inputs['Metallic'].default_value = metal
            m.diffuse_color = (*c, 1)
            m.roughness = roughness
            m.metallic = metal
        return m

    navy = material('CHADD_ViolinCase_Navy', (.165, .215, .245), .73)
    trim = material('CHADD_ViolinCase_Piping', (.335, .365, .345), .57)
    velvet = material('CHADD_ViolinCase_Burgundy', (.375, .125, .155), .94)
    velvet_lite = material('CHADD_ViolinCase_VelvetHighlight', (.47, .19, .20), .95)
    amber = material('CHADD_Violin_Amber', (.66, .31, .12), .35)
    honey = material('CHADD_Violin_HoneyFace', (.79, .45, .20), .38)
    darkwood = material('CHADD_Violin_DarkWood', (.145, .105, .085), .46)
    maple = material('CHADD_Violin_BridgeMaple', (.82, .66, .43), .70)
    string = material('CHADD_Violin_Strings', (.72, .70, .60), .36, .45)
    brass = bpy.data.materials['MOL_BrushedBrass']

    def mesh(name, verts, faces, mat, parent=root):
        # Authored coordinates are in case space, including for lid descendants.
        if parent == lid:
            verts = [Vector(v) - HINGE for v in verts]
        me = bpy.data.meshes.new(name + '_Mesh')
        me.from_pydata(verts, [], faces)
        me.materials.append(mat)
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(me)
        bm.free()
        me.update()
        o = bpy.data.objects.new(name, me)
        col.objects.link(o)
        o.parent = parent
        o['source_asset'] = 'Original low-poly modelling for Mirror of Life'
        made.append(o)
        return o

    def prism(name, outline, z0, z1, mat, parent=root):
        n = len(outline)
        verts = [(x, y, z) for z in (z0, z1) for x, y in outline]
        faces = [tuple(reversed(range(n))), tuple(range(n, 2*n))]
        faces += [(i, (i+1) % n, (i+1) % n+n, i+n) for i in range(n)]
        return mesh(name, verts, faces, mat, parent)

    def box(name, c, size, mat, parent=root):
        x, y, z = c
        a, b, h = (q/2 for q in size)
        return prism(name, [(x-a,y-b),(x+a,y-b),(x+a,y+b),(x-a,y+b)], z-h, z+h, mat, parent)

    def ring(name, outer, inner, z0, z1, mat, parent=root):
        n = len(outer)
        verts = [(x,y,z) for z in (z0,z1) for loop in (outer,inner) for x,y in loop]
        faces = []
        for i in range(n):
            j = (i+1)%n
            faces.extend([(i,j,2*n+j,2*n+i), (n+j,n+i,3*n+i,3*n+j),
                          (2*n+i,2*n+j,3*n+j,3*n+i), (j,i,n+i,n+j)])
        return mesh(name, verts, faces, mat, parent)

    def rod(name, start, end, radius, mat, parent=root, sides=8):
        a, b = Vector(start), Vector(end)
        d = (b-a).normalized()
        n = d.cross(Vector((0,0,1)))
        if n.length < 1e-6:
            n = d.cross(Vector((0,1,0)))
        n.normalize()
        v = d.cross(n)
        verts = [p + radius*(math.cos(math.tau*i/sides)*n + math.sin(math.tau*i/sides)*v)
                 for p in (a,b) for i in range(sides)]
        faces = [tuple(reversed(range(sides))), tuple(range(sides,2*sides))]
        faces += [(i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides)]
        return mesh(name, verts, faces, mat, parent)

    def path(name, pts, radius, mat, parent=root):
        # Merge tube sections into one mesh object; keeps export hierarchy compact.
        vs, fs = [], []
        for a,b in zip(pts,pts[1:]):
            a,b = Vector(a),Vector(b)
            d = (b-a).normalized()
            n = d.cross(Vector((0,0,1)))
            if n.length < 1e-6:
                n = d.cross(Vector((0,1,0)))
            n.normalize()
            v = d.cross(n)
            off = len(vs)
            vs.extend(p+radius*(math.cos(math.tau*i/6)*n+math.sin(math.tau*i/6)*v)
                      for p in (a,b) for i in range(6))
            fs.extend([tuple(off+i for i in reversed(range(6))),tuple(off+i for i in range(6,12))])
            fs.extend((off+i,off+(i+1)%6,off+(i+1)%6+6,off+i+6) for i in range(6))
        return mesh(name,vs,fs,mat,parent)

    # Fitted hard-shell outline: roomy lower bout, narrowing towards the scroll.
    upper = [(-.420,.050),(-.402,.103),(-.365,.142),(-.310,.160),(-.210,.160),
             (-.120,.146),(-.055,.121),(.050,.104),(.230,.093),(.352,.082),
             (.402,.058),(.420,.025)]
    outline = upper + [(x,-y) for x,y in reversed(upper)]
    inner = [(x*.958,y*.898) for x,y in outline]
    inner_velvet = [(x*.949,y*.875) for x,y in outline]
    prism('Child_ViolinCase_BaseFloor',outline,.004,.015,navy)
    ring('Child_ViolinCase_BaseShell',outline,inner,.014,.091,navy)
    prism('Child_ViolinCase_FloorLining',inner,.015,.020,velvet)
    ring('Child_ViolinCase_BaseVelvetWall',inner,inner_velvet,.020,.089,velvet)
    ring('Child_ViolinCase_BaseRim',outline,inner,.089,.093,trim)
    # Lid is a real hollow shell. The velvet underside and bow become visible on opening.
    ring('Child_ViolinCase_LidShell',outline,inner,.096,.153,navy,lid)
    prism('Child_ViolinCase_LidRoof',outline,.153,.160,navy,lid)
    prism('Child_ViolinCase_LidLining',inner,.145,.153,velvet,lid)
    ring('Child_ViolinCase_LidVelvetWall',inner,inner_velvet,.099,.146,velvet,lid)
    ring('Child_ViolinCase_LidRim',outline,inner,.095,.099,trim,lid)
    # Shallow faceted top patch gives the closed case a padded, purpose-made silhouette.
    patch = [(x*.91,y*.76) for x,y in outline]
    prism('Child_ViolinCase_TopPanel',patch,.160,.164,navy,lid)
    for i,x in enumerate((-.29,-.17)):
        box('Child_ViolinCase_HingeBase_%d'%i,(x,-.162,.078),(.040,.008,.023),brass)
        rod('Child_ViolinCase_HingeBarrel_%d'%i,(x-.022,-.163,.094),(x+.022,-.163,.094),.006,brass)
        box('Child_ViolinCase_HingeLeaf_%d'%i,(x,-.162,.111),(.040,.008,.025),brass,lid)
    # Two brass latches along front and a soft arch carry handle.
    for i,(x,y) in enumerate(((-.245,.163),(.125,.102))):
        box('Child_ViolinCase_LatchBase_%d'%i,(x,y,.074),(.031,.008,.029),brass)
        box('Child_ViolinCase_LatchCatch_%d'%i,(x,y,.109),(.029,.008,.022),brass,lid)
    path('Child_ViolinCase_CarryHandle',[(-.100,.132,.057),(-.080,.178,.057),
         (.012,.178,.057),(.035,.126,.057)],.011,navy)
    for i,x in enumerate((-.10,.035)):
        box('Child_ViolinCase_HandleAnchor_%d'%i,(x,.125,.057),(.022,.013,.028),brass)
    for i,(x,y) in enumerate(((-.30,-.10),(-.30,.10),(.29,-.045),(.29,.045))):
        box('Child_ViolinCase_Foot_%d'%i,(x,y,.002),(.032,.020,.004),darkwood)

    # Soft support blocks cradle the real violin above the floor lining.
    box('Child_ViolinCase_NeckSupport',(.135,0,.033),(.065,.078,.026),velvet_lite)
    box('Child_ViolinCase_LowerSupport',(-.252,0,.025),(.09,.18,.010),velvet_lite)
    # Small accessory well next to the scroll, with a restrained rosin block.
    box('Child_ViolinCase_AccessoryDivider',(.320,0,.047),(.008,.13,.052),velvet_lite)
    box('Child_ViolinCase_RosinBox',(.355,0,.033),(.041,.042,.025),darkwood)
    box('Child_ViolinCase_RosinLabel',(.355,0,.046),(.031,.030,.0015),maple)

    # Violin body: deliberately faceted bouts with a narrow waist and arching top.
    half = [(-.314,.018),(-.302,.057),(-.277,.087),(-.239,.103),(-.205,.106),
            (-.173,.092),(-.152,.066),(-.144,.047),(-.127,.043),(-.112,.051),
            (-.102,.071),(-.080,.085),(-.045,.087),(-.010,.073),(.018,.044),(.026,.022)]
    body = half+[(x,-y) for x,y in reversed(half)]
    prism('Child_Violin_BodyRibs',body,.031,.052,amber)
    prism('Child_Violin_BackRim',[(x,y*1.025) for x,y in body],.031,.034,honey)
    n = len(body)
    center_x = -.144
    topinner = [(center_x+(x-center_x)*.79,y*.79,.0625) for x,y in body]
    v = [(x,y,.0525) for x,y in body]+topinner+[(center_x,0,.066)]
    f = [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    f += [(n+i,n+(i+1)%n,2*n) for i in range(n)]
    mesh('Child_Violin_ArchedFace',v,f,honey)
    # Fine dark purfling follows the body perimeter, remaining a geometric accent.
    purf_outer=[(center_x+(x-center_x)*.953,y*.953) for x,y in body]
    purf_inner=[(center_x+(x-center_x)*.940,y*.940) for x,y in body]
    ring('Child_Violin_Purfling',purf_outer,purf_inner,.0551,.0558,darkwood)
    # Neck, tapered fingerboard, peg box and faceted scroll.
    prism('Child_Violin_Neck',[(.008,-.019),(.214,-.012),(.214,.012),(.008,.019)],.046,.066,amber)
    prism('Child_Violin_Fingerboard',[(-.077,-.021),(.218,-.0105),(.218,.0105),(-.077,.021)],.067,.074,darkwood)
    prism('Child_Violin_Pegbox',[(.201,-.014),(.266,-.021),(.286,-.015),(.286,.015),(.266,.021),(.201,.014)],.050,.078,amber)
    box('Child_Violin_PegboxSlot',(.246,0,.079),(.054,.014,.0018),darkwood)
    for i,x in enumerate((.219,.235,.251,.267)):
        side = -1 if i%2==0 else 1
        rod('Child_Violin_Peg_%d'%i,(x,-.030,.066),(x,.030,.066),.0038,darkwood)
        box('Child_Violin_PegHead_%d'%i,(x,side*.035,.066),(.012,.013,.009),darkwood)
    rod('Child_Violin_Scroll',(.283,-.021,.067),(.283,.021,.067),.019,amber,sides=10)
    rod('Child_Violin_ScrollEye',(.283,-.023,.067),(.283,.023,.067),.008,darkwood,sides=10)
    # Bridge has two feet and an arch-like central notch.
    box('Child_Violin_BridgeFoot_L',(-.156,-.020,.071),(.007,.010,.018),maple)
    box('Child_Violin_BridgeFoot_R',(-.156,.020,.071),(.007,.010,.018),maple)
    box('Child_Violin_BridgeCrown',(-.156,0,.0805),(.007,.050,.009),maple)
    prism('Child_Violin_Tailpiece',[(-.292,-.012),(-.222,-.025),(-.209,-.019),(-.209,.019),(-.222,.025),(-.292,.012)],.065,.072,darkwood)
    chin = [(-.303,-.051),(-.284,-.080),(-.248,-.086),(-.218,-.068),(-.221,-.038),(-.252,-.029),(-.286,-.035)]
    prism('Child_Violin_Chinrest',chin,.063,.076,darkwood)
    for i in range(4):
        y=(i-1.5)*.006
        path('Child_Violin_String_%d'%i,[(-.280,y,.074),(-.156,y,.086),(.213,y*.60,.077)],.00065,string)
    # Readable f holes with curved stems and separate terminal dots.
    for side in (-1,1):
        y=side*.043
        pts=[(-.195,y+side*.010,.061),(-.187,y+side*.003,.063),
             (-.171,y+side*.004,.064),(-.153,y-side*.004,.064),
             (-.137,y-side*.004,.063),(-.127,y-side*.012,.061)]
        path('Child_Violin_FHole_%s'%side,pts,.0023,darkwood)
        for k,p in enumerate((pts[0],pts[-1])):
            rod('Child_Violin_FHoleDot_%s_%s'%(side,k),p,(p[0],p[1],p[2]+.001),.0042,darkwood,sides=8)
        box('Child_Violin_FHoleNotch_%s'%side,(-.160,y,.065),(.004,.010,.0015),darkwood)
    rod('Child_Violin_Endpin',(-.328,0,.044),(-.309,0,.044),.0045,darkwood)
    # Bow sits in the lid, held by two keeper tabs. Visible when the case is open.
    path('Child_Violin_BowStick',[(-.342,.040,.134),(-.19,.045,.127),(.10,.045,.127),(.318,.040,.134)],.0032,amber,lid)
    rod('Child_Violin_BowHair',(-.305,.040,.137),(.312,.040,.137),.0019,maple,lid,sides=6)
    box('Child_Violin_BowFrog',(-.309,.040,.133),(.032,.015,.016),darkwood,lid)
    box('Child_Violin_BowTip',(.316,.040,.133),(.014,.014,.018),maple,lid)
    rod('Child_Violin_BowScrew',(-.348,.040,.133),(-.325,.040,.133),.0045,brass,lid)
    for i,x in enumerate((-.21,.19)):
        box('Child_ViolinCase_BowKeeper_%d'%i,(x,.040,.124),(.020,.035,.007),trim,lid)

    def curves(action):
        return [c for layer in action.layers for strip in layer.strips
                for bag in strip.channelbags for c in bag.fcurves]

    def action(name, values):
        lid.animation_data_create().action = None
        for frame,value in values:
            lid.rotation_euler.x=value
            lid.keyframe_insert(data_path='rotation_euler',index=0,frame=frame)
        a=lid.animation_data.action
        a.name=name
        a.use_fake_user=True
        for c in curves(a):
            for k in c.keyframe_points:
                assert 'LINEAR' in {e.identifier for e in k.bl_rna.properties['interpolation'].enum_items}
                k.interpolation='LINEAR'
        return a

    opened=math.radians(100)
    smooth=lambda t:t*t*(3-2*t)
    aopen=action('ViolinCase_Open',[(f,opened*smooth((f-1)/24)) for f in range(1,26)])
    aclose=action('ViolinCase_Close',[(f,opened*(1-smooth((f-1)/24))) for f in range(1,26)])
    apreview=action('ViolinCase_Preview',[(f,opened*smooth((f-1)/24)) for f in range(1,26)]
                    +[(49,opened)]+[(f,opened*(1-smooth((f-49)/24))) for f in range(50,74)])
    for a in (aopen,aclose):
        a['independent_clip']=True
        a['duration_seconds']=1.0
        a['fps']=24
    lid['independent_open_action']=aopen.name
    lid['independent_close_action']=aclose.name
    lid['preview_action']=apreview.name
    lid['closed_rotation_euler']=[0.0,0.0,0.0]
    lid['opened_rotation_euler']=[opened,0.0,0.0]
    # Evaluating the current frame updates only the newly authored branch as intended.
    scene.frame_set(scene.frame_current)
    bpy.context.view_layer.update()
    frame=scene.frame_current
    bounds={}
    for label,targetframe in [('closed',1),('open',25)]:
        scene.frame_set(targetframe)
        bpy.context.view_layer.update()
        ps=[o.matrix_world@v.co for o in made if o.type=='MESH' for v in o.data.vertices]
        lo=[min(p[i] for p in ps) for i in range(3)]
        hi=[max(p[i] for p in ps) for i in range(3)]
        bounds[label]={'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}
        assert lo[1] > -4.10, ('Case intersects south wall',label,lo)
        assert lo[2] >= .0149, ('Case below floor',label,lo)
    scene.frame_set(frame)
    bpy.context.view_layer.update()
    return {'root':root.name,'lid':lid.name,'objects':len(made),'mesh_objects':sum(o.type=='MESH' for o in made),
            'source_root_position':list(root.location),'lid_rest_position':list(HINGE),
            'open_degrees':100,'axis':'X','actions':{'open':aopen.name,'close':aclose.name,'preview':apreview.name},
            'standalone_frames':[1,25],'fps':24,'preview_frames':[1,25,49,73],
            'bounds_blender':bounds,'materials':sorted({m.name for o in made if o.type=='MESH' for m in o.data.materials})}
