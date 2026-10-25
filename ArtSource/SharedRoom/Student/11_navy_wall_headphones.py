"""One-time deep-blue dado paint and a decorative desktop headset."""
import bpy,json,math,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
OUT=Path('E:/Portfolio4/Documentation/Verification/StudentNavyWallHeadphones_20261022')
helpers={'__name__':'headset_mesh_helpers'}
exec(compile((BASE/'10_drawer_contents_monitor.py').read_text(encoding='utf-8'),'headset_mesh_helpers','exec'),helpers)
Builder=helpers['Builder']

def signature(o):
    mesh=None
    if o.type=='MESH':mesh=([(tuple(v.co)) for v in o.data.vertices],[(tuple(p.vertices),p.material_index) for p in o.data.polygons],[m.name for m in o.data.materials],[(uv.name,[tuple(v.uv) for v in uv.data]) for uv in o.data.uv_layers])
    return hashlib.sha256(repr((o.parent.name if o.parent else None,[list(row) for row in o.matrix_world],mesh)).encode()).hexdigest()

def run():
    s=bpy.context.scene;assert s.name=='MOL_StudentBedroom' and not s.get('student_navy_headphones_20261022')
    assert (OUT/'Before/MirrorOfLife_StudentRoom.blend').exists()
    s.frame_set(1);bpy.context.view_layer.update();before={o.name:signature(o) for o in s.objects};actions=sorted(bpy.data.actions.keys())
    wall=bpy.data.materials['STUDENT_MOL_PowderBlue_Wall'];users=[o.name for o in s.objects if o.type=='MESH' and wall.name in [m.name for m in o.data.materials if m]]
    assert len(users)==7 and all(n.startswith('Dado_') for n in users),users
    oldcolor=list(wall.diffuse_color);bsdf=next(n for n in wall.node_tree.nodes if n.type=='BSDF_PRINCIPLED');oldbase=list(bsdf.inputs['Base Color'].default_value)
    srgb=[48/255,78/255,110/255,1]
    linear=[v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in srgb[:3]]+[1]
    wall.diffuse_color=linear;bsdf.inputs['Base Color'].default_value=linear
    b=Builder();ink='StudentV2_Ink';rubber='StudentV2_Rubber';steel='StudentV2_SteelHighlight'
    def arc_band(rx,ry,halfwidth,z0,z1,mat,start=0,end=math.pi,n=20):
        outer=[(.035-(rx+halfwidth)*math.sin(start+(end-start)*i/n),(ry+halfwidth)*math.cos(start+(end-start)*i/n)) for i in range(n+1)]
        inner=[(.035-(rx-halfwidth)*math.sin(start+(end-start)*i/n),(ry-halfwidth)*math.cos(start+(end-start)*i/n)) for i in reversed(range(n+1))]
        b.prism(outer+inner,z0,z1,mat)
    arc_band(.139,.090,.010,.019,.031,ink)
    arc_band(.139,.090,.003,.031,.033,steel)
    arc_band(.130,.081,.007,.014,.020,rubber,start=.25,end=math.pi-.25,n=16)
    # Two oval earcups facing upward, with recessed inner fabric and soft cushion rings.
    for side in [-1,1]:
        cx=.035;cy=side*.082
        poly=[(cx+.044*math.cos(i*math.tau/16),cy+.032*math.sin(i*math.tau/16)) for i in range(16)]
        b.prism(poly,.001,.025,ink,.003)
        b.prism([(cx+.042*math.cos(i*math.tau/16),cy+.030*math.sin(i*math.tau/16)) for i in range(16)],.024,.028,steel)
        n=16;vs=[]
        for z,rx,ry in [(.027,.040,.028),(.046,.037,.025),(.043,.026,.016),(.030,.025,.015)]:
            vs.extend((cx+rx*math.cos(i*math.tau/n),cy+ry*math.sin(i*math.tau/n),z) for i in range(n))
        fs=[]
        for ring in range(3):fs.extend((ring*n+i,ring*n+(i+1)%n,(ring+1)*n+(i+1)%n,(ring+1)*n+i) for i in range(n))
        b.add(vs,fs,rubber)
        b.prism([(cx+.025*math.cos(i*math.tau/n),cy+.015*math.sin(i*math.tau/n)) for i in range(n)],.027,.030,'StudentV2_Steel')
        b.box((.017,cy+side*.023,.019),(.018,.025,.012),ink)
        for i in range(3):b.box((cx-.012+i*.011,cy,.0305),(.0015,.019,.0008),rubber)
    # A compact folded microphone and loose 3.5mm lead, kept within the desktop footprint.
    b.tube([(.058,-.105,.018),(.087,-.114,.020),(.109,-.093,.018),(.118,-.060,.017)],.003,ink)
    b.box((.119,-.055,.017),(.014,.022,.011),rubber)
    b.tube([(.060,.104,.012),(.089,.132,.006),(.115,.131,.003),(.133,.107,.003),(.151,.110,.003),(.164,.124,.003)],.0018,rubber)
    b.box((.171,.129,.003),(.017,.007,.006),ink);b.box((.184,.129,.003),(.010,.003,.003),'StudentV2_Ochre')
    parent=bpy.data.objects['StudentV3_ComputerDesk_Frame_Root']
    obj=b.make('StudentV8_ComputerDesk_Headphones',parent,(0,0,0))
    del obj['student_drawer_content'];obj['student_desktop_headphones']=True
    obj.matrix_world=Matrix.Translation((-4.355,-.210,.8955))@Matrix.Rotation(math.radians(-12),4,'Z')
    bpy.context.view_layer.update()
    points=[obj.matrix_world@v.co for v in obj.data.vertices];lo=[min(p[i] for p in points) for i in range(3)];hi=[max(p[i] for p in points) for i in range(3)]
    assert lo[0]>-4.76 and hi[0]<-4.04 and lo[1]>-1.75 and hi[1]<.05 and lo[2]>=.895, (lo,hi)
    bad=[name for name,sig in before.items() if signature(bpy.data.objects[name])!=sig];assert not bad,bad
    assert actions==sorted(bpy.data.actions.keys())
    s['student_navy_headphones_20261022']=True
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_StudentRoom.blend'))
    report={'success':True,'source':bpy.data.filepath,'sourceSHA256':hashlib.sha256(Path(bpy.data.filepath).read_bytes()).hexdigest(),'sourceObjectCount':len(s.objects),'preservedObjects':len(before),'wall':{'material':wall.name,'unityMaterial':'Assets/_MirrorOfLife/Art/StudentRoom/Materials/STUDENT_MOL_PowderBlue_Wall.mat','oldLinear':oldbase,'targetHexSRGB':'#304E6E','targetSRGB':srgb,'targetLinear':linear,'users':users,'roughness':float(bsdf.inputs['Roughness'].default_value)},'headphones':{'name':obj.name,'parent':obj.parent.name,'materials':[m.name for m in obj.data.materials],'collider':'none','worldMinBlender':lo,'worldMaxBlender':hi,'vertices':len(obj.data.vertices),'polygons':len(obj.data.polygons)},'allExistingObjectsMeshesUVTransformsPreserved':True,'existingActionsPreserved':True}
    (OUT/'Source_Revision.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print(json.dumps(report))

if __name__=='__main__':run()
