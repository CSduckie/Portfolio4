"""Add the south-wall trophy display and room decorations. Run in Blender.

Standalone additive assets; original template, animated furniture and lighting are untouched.
"""
import bpy, math, json
from pathlib import Path
from mathutils import Matrix, Vector

BASE = Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')

def run():
    s = bpy.context.scene
    assert s.name == 'MOL_ChildhoodBedroom'
    assert 'Child_AwardsDisplay_Root' not in s.objects, 'Already created; do not duplicate.'
    col = bpy.data.collections.new('36_Childhood_AwardsAndDecor')
    s.collection.children.link(col)
    root = s.objects['MOL_SharedRoom_Root']
    made = []
    def empty(name, pos, parent=root):
        o=bpy.data.objects.new(name,None);col.objects.link(o);o.parent=parent;o.location=pos;made.append(o);return o
    def mesh(name, vs, fs, mat, parent, pos=(0,0,0)):
        d=bpy.data.meshes.new(name+'_Mesh');d.from_pydata(vs,[],fs);d.update()
        o=bpy.data.objects.new(name,d);col.objects.link(o);o.parent=parent;o.location=pos
        if mat:d.materials.append(mat)
        made.append(o);return o
    def box(name,pos,size,mat,parent,bevel=0):
        x,y,z=[v/2 for v in size]
        vs=[(a*x,b*y,c*z) for a,b,c in [(-1,-1,-1),(-1,-1,1),(-1,1,-1),(-1,1,1),(1,-1,-1),(1,-1,1),(1,1,-1),(1,1,1)]]
        o=mesh(name,vs,[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)],mat,parent,pos)
        if bevel:
            m=o.modifiers.new('Soft faceted edges','BEVEL');m.width=bevel;m.segments=1
        return o
    def material(name,color,rough=.65,metal=0,alpha=1):
        m=bpy.data.materials.get(name) or bpy.data.materials.new(name);m.use_nodes=True
        rgb=tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in color)
        m.diffuse_color=(*rgb,alpha)
        p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        p.inputs['Base Color'].default_value=(*rgb,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal;p.inputs['Alpha'].default_value=alpha
        return m
    def lathe(name,profile,mat,parent,pos=(0,0,0),n=12):
        vs=[(r*math.cos(math.tau*j/n),r*math.sin(math.tau*j/n),z) for r,z in profile for j in range(n)]
        fs=[(k*n+j,k*n+(j+1)%n,(k+1)*n+(j+1)%n,(k+1)*n+j) for k in range(len(profile)-1) for j in range(n)]
        fs += [tuple(reversed(range(n))),tuple((len(profile)-1)*n+j for j in range(n))]
        return mesh(name,vs,fs,mat,parent,pos)
    def rod(name,a,b,r,mat,parent,n=8):
        a,b=Vector(a),Vector(b);o=lathe(name,[(r,0),(r,(b-a).length)],mat,parent,a,n)
        o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o
    white=bpy.data.materials['MOL_Desk_PaintedWhite'];oak=bpy.data.materials['MOL_HoneyOak'];brass=bpy.data.materials['MOL_BrushedBrass']
    gold=material('CHADD_TrophyGold',(.81,.61,.26),.28,.75)
    silver=material('CHADD_TrophySilver',(.76,.80,.78),.25,.75)
    bronze=material('CHADD_TrophyBronze',(.60,.34,.20),.31,.70)
    base=material('CHADD_TrophyBase',(.14,.18,.19),.6)
    glass=material('CHADD_DisplayGlass',(.80,.93,.94),.14,0,.10)
    edge=material('CHADD_GlassEdge',(.48,.68,.68),.3,0,.36)
    for m in [glass,edge]:
        if hasattr(m,'surface_render_method'):
            allowed=[e.identifier for e in m.bl_rna.properties['surface_render_method'].enum_items]
            if 'BLENDED' in allowed:m.surface_render_method='BLENDED'
    cabinet=empty('Child_AwardsDisplay_Root',(-2.30,-3.84,.015));cabinet['unity_additive_export']=True
    cabinet['contents']='Nine low-poly awards, six Chinese school certificates on the wall behind'
    # Low plinth and narrow ivory rails frame a transparent display case.
    box('Child_Display_Plinth',(0,0,.105),(2.1,.46,.11),white,cabinet,.008)
    box('Child_Display_OakBase',(0,0,.17),(2.12,.475,.035),oak,cabinet,.004)
    for x in [-.96,.96]:
        for y in [-.16,.16]:box('Child_Display_Foot_%s_%s'%(x,y),(x,y,.025),(.07,.07,.05),oak,cabinet,.004)
    for x in [-1.025,1.025]:
        for y in [-.205,.205]:box('Child_Display_Post_%s_%s'%(x,y),(x,y,.80),(.035,.035,1.23),white,cabinet,.002)
    box('Child_Display_Top',(0,0,1.45),(2.12,.48,.045),white,cabinet,.004)
    box('Child_Display_OakCrown',(0,0,1.477),(2.13,.49,.012),oak,cabinet,.002)
    for z in [.605,1.015]:
        box('Child_Display_GlassShelf_%s'%z,(0,0,z),(2.01,.40,.012),glass,cabinet)
        box('Child_Display_ShelfEdge_%s'%z,(0,.201,z),(2.01,.003,.012),edge,cabinet)
    for x in [-1.02,1.02]:box('Child_Display_SideGlass_%s'%x,(x,0,.80),(.004,.39,1.22),glass,cabinet)
    for x in [-.507,.507]:
        box('Child_Display_FrontGlass_%s'%x,(x,.224,.80),(1.005,.004,1.22),glass,cabinet)
        for z in [.199,1.407]:box('Child_Display_DoorRail_%s_%s'%(x,z),(x,.228,z),(1.018,.018,.022),white,cabinet,.001)
    box('Child_Display_CentralMullion',(0,.23,.80),(.022,.022,1.22),white,cabinet,.001)
    for x in [-.045,.045]:rod('Child_Display_Handle_%s'%x,(x,.258,.74),(x,.258,.86),.008,brass,cabinet)
    def plaque(parent,z):
        box(parent.name+'_Base',(0,0,z+.027),(.19,.15,.054),base,parent,.005)
        box(parent.name+'_Plate',(0,.076,z+.032),(.095,.002,.020),gold,parent,.001)
    def cup(name,pos,mat,scale=1):
        t=empty(name,pos,cabinet);t.scale=(scale,)*3;plaque(t,0)
        lathe(name+'_Foot',[(.063,.055),(.063,.067),(.032,.079),(.022,.105),(.022,.145),(.040,.164)],mat,t)
        lathe(name+'_Bowl',[(.035,.154),(.065,.175),(.088,.22),(.097,.282),(.088,.282),(.079,.227),(.055,.188),(.029,.173)],mat,t)
        for side in [-1,1]:
            pts=[(side*.086,0,.254),(side*.137,0,.264),(side*.158,0,.235),(side*.15,0,.196),(side*.112,0,.174),(side*.062,0,.178)]
            for i,(a,b) in enumerate(zip(pts,pts[1:])):rod(name+'_Handle_%s_%s'%(side,i),a,b,.009,mat,t)
        return t
    def star(name,pos,mat):
        t=empty(name,pos,cabinet);plaque(t,0);rod(name+'_Stem',(0,0,.05),(0,0,.17),.014,mat,t)
        outline=[]
        for i in range(10):
            a=math.pi/2+math.tau*i/10;r=.095 if i%2==0 else .043;outline.append((r*math.cos(a),.205+r*math.sin(a)))
        vs=[(x,y,z) for y in [-.012,.012] for x,z in outline]
        fs=[tuple(reversed(range(10))),tuple(range(10,20))]+[(i,(i+1)%10,(i+1)%10+10,i+10) for i in range(10)]
        mesh(name+'_Star',vs,fs,mat,t);return t
    def crystal(name,pos,mat):
        t=empty(name,pos,cabinet);plaque(t,0)
        vs=[(-.06,-.035,.056),(.06,-.035,.056),(.06,.035,.056),(-.06,.035,.056),(-.04,-.025,.27),(.03,-.025,.32),(.03,.025,.32),(-.04,.025,.27)]
        mesh(name+'_FacetedAward',vs,[(0,3,2,1),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)],mat,t)
        return t
    for row,z in enumerate([.1875,.611,1.021]):
        for j,x in enumerate([-.66,0,.66]):
            idx=row*3+j;kind=[cup,star,crystal][(j+row)%3]
            kind('Child_Trophy_%02d'%(idx+1),(x,-.015,z),[gold,silver,bronze][(j+row)%3])
    # Reuse our already authored mesh certificates, including original Chinese print.
    for i in range(6):
        src=s.objects['Child_Award_%02d'%(i+1)]
        a=empty('Child_DisplayAward_%02d'%(i+1),(0,0,0),cabinet)
        a.rotation_euler=src.rotation_euler
        a.location=([.68,0,-.68][i%3],-4.111-cabinet.location.y,[2.32,1.91][i//3]-cabinet.location.z)
        a.scale=(1.18,)*3
        for ch in src.children:
            cp=ch.copy();cp.name='Child_DisplayAward_%02d_Print'%(i+1);cp.animation_data_clear();col.objects.link(cp);cp.parent=a;cp.matrix_local=ch.matrix_local.copy();made.append(cp)
    decor=empty('Child_RoomDecor_Root',(0,0,0));decor['unity_additive_export']=True
    rugcolors=[material('CHADD_RugCream',(.77,.73,.63),1),material('CHADD_RugTeal',(.31,.47,.48),1),material('CHADD_RugRust',(.59,.34,.27),1)]
    rug=empty('Child_RoundRug_Root',(0,0,.0151),decor)
    # One thin circular carpet; visual only, so the calibrated floor/eye height is preserved.
    for idx,(r0,r1,mi) in enumerate([(0,1.22,0),(1.22,1.27,1),(1.27,1.30,0),(1.30,1.34,2),(1.34,1.37,0)]):
        vs=[];fs=[];n=80
        for j in range(n):
            a,b=math.tau*j/n,math.tau*(j+1)/n;v=len(vs)
            vs.extend([(r0*math.cos(a),r0*math.sin(a),.0015),(r1*math.cos(a),r1*math.sin(a),.0015),(r1*math.cos(b),r1*math.sin(b),.0015),(r0*math.cos(b),r0*math.sin(b),.0015)])
            fs.append(tuple(range(v,v+4)))
        mesh('Child_RoundRug_Ring_%02d'%idx,vs,fs,rugcolors[mi],rug)
    # Single familiar fluorescent tube and compact painted ceiling housing.
    lamp=empty('Child_CeilingTube_Root',(0,0,3.2),decor)
    box('Child_CeilingTube_Housing',(0,0,-.025),(1.29,.14,.05),white,lamp,.009)
    tubeMat=material('CHADD_TubeDiffuser',(.96,.95,.88),.36)
    p=next(n for n in tubeMat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Emission Color'].default_value=(.85,.80,.65,1);p.inputs['Emission Strength'].default_value=.7
    for x in [-.59,.59]:box('Child_CeilingTube_Socket_%s'%x,(x,0,-.062),(.065,.065,.065),white,lamp,.005)
    rod('Child_CeilingTube_Diffuser',(-.56,0,-.072),(.56,0,-.072),.022,tubeMat,lamp,12)
    clothes=empty('Child_AdditionalClothes_Root',(0,0,0),decor)
    src=next(o for o in s.objects if o.name=='Child_Wardrobe_ShelfFolded_01')
    color_names=['MOL_Linen','CHILD_Textile_SkyBlue','CHILD_Box_sage','CHILD_Box_coral','CHILD_Trousers_BlueGrey']
    # Existing leftmost hanging trousers and all animated drawer clothes remain intact.
    for stack,(x,y,z,count) in enumerate([(4.02,-3.64,.564,4),(3.43,-3.66,2.098,3),(3.99,-3.66,2.098,3)]):
        for level in range(count):
            cp=src.copy();cp.data=src.data.copy();cp.name='Child_ExtraFolded_%02d_%02d'%(stack,level);cp.animation_data_clear();col.objects.link(cp);cp.parent=clothes;cp.matrix_parent_inverse=Matrix.Identity(4)
            pts=[v.co for v in cp.data.vertices];lo=Vector([min(v[i] for v in pts) for i in range(3)]);hi=Vector([max(v[i] for v in pts) for i in range(3)])
            mid=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
            size=(.31,.29,.031)
            for v in cp.data.vertices:v.co=Vector([(v.co[k]-mid[k])*size[k]/(hi[k]-lo[k]) for k in range(3)])
            cp.location=(x+(.003 if level%2 else -.003),y,z+level*.0315);cp.rotation_euler=(0,0,math.radians(-1 if level%2 else 1));cp.scale=(1,1,1)
            if cp.data.materials:cp.data.materials[0]=bpy.data.materials[color_names[(stack+level)%len(color_names)]]
            cp.data.update();made.append(cp)
    bpy.context.view_layer.update()
    report={'awardsRoot':cabinet.name,'decorRoot':decor.name,'newObjects':len(made),'trophies':9,'certificates':6,'extraFoldedClothes':10,'rugDiameter':2.74,'awardsPositionBlender':list(cabinet.location)}
    (BASE/'Awards_Decor_Report.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(json.dumps(report))
    return report
