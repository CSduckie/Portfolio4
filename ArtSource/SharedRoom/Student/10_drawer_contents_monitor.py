"""One-time drawer accessories and UV-correct monitor feed surface, 2026-10-22."""
import bpy,bmesh,json,math,hashlib
from pathlib import Path
from mathutils import Vector,Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
OUT=Path('E:/Portfolio4/Documentation/Verification/StudentDrawerContentsMonitor_20261022')

class Builder:
    def __init__(self): self.v=[];self.f=[];self.mi=[];self.mats=[]
    def add(self,verts,faces,mat):
        offset=len(self.v);self.v.extend(verts)
        if mat not in self.mats:self.mats.append(mat)
        self.f.extend(tuple(offset+i for i in f) for f in faces);self.mi.extend([self.mats.index(mat)]*len(faces))
    def box(self,c,d,mat):
        v=[tuple(c[i]+s[i]*d[i]/2 for i in range(3)) for s in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
        self.add(v,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],mat)
    def prism(self,poly,z0,z1,mat,bevel=0):
        n=len(poly)
        if bevel:
            cx=sum(p[0] for p in poly)/n;cy=sum(p[1] for p in poly)/n
            rings=[]
            for z,inset in [(z0,bevel),(z0+bevel,0),(z1-bevel,0),(z1,bevel)]:
                rings.extend((x+(cx-x)*inset/max(abs(x-cx),.03),y+(cy-y)*inset/max(abs(y-cy),.03),z) for x,y in poly)
            faces=[tuple(reversed(range(n))),tuple(range(3*n,4*n))]
            for ring in range(3):faces.extend((ring*n+i,ring*n+(i+1)%n,(ring+1)*n+(i+1)%n,(ring+1)*n+i) for i in range(n))
            self.add(rings,faces,mat)
        else:
            self.add([(x,y,z) for z in [z0,z1] for x,y in poly],[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],mat)
    def disc(self,c,r,h,mat,n=12):self.prism([(c[0]+r*math.cos(i*math.tau/n),c[1]+r*math.sin(i*math.tau/n)) for i in range(n)],c[2]-h/2,c[2]+h/2,mat)
    def tube(self,pts,r,mat,n=6):
        vs=[]
        for i,p in enumerate(pts):
            p=Vector(p);t=(Vector(pts[min(i+1,len(pts)-1)])-Vector(pts[max(0,i-1)])).normalized()
            a=t.cross(Vector((0,0,1)))
            if a.length<.01:a=t.cross(Vector((0,1,0)))
            a.normalize();b=t.cross(a).normalized()
            vs.extend(tuple(p+r*(math.cos(j*math.tau/n)*a+math.sin(j*math.tau/n)*b)) for j in range(n))
        fs=[tuple(reversed(range(n))),tuple(range((len(pts)-1)*n,len(pts)*n))]
        fs.extend((i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for i in range(len(pts)-1) for j in range(n))
        self.add(vs,fs,mat)
    def make(self,name,parent,position,angle=0):
        mesh=bpy.data.meshes.new(name+'_Mesh');mesh.from_pydata(self.v,[],self.f);mesh.update()
        for m in self.mats:mesh.materials.append(bpy.data.materials[m])
        for p,idx in zip(mesh.polygons,self.mi):p.material_index=idx
        bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(mesh);bm.free()
        obj=bpy.data.objects.new(name,mesh);parent.users_collection[0].objects.link(obj);obj.parent=parent;obj.location=position;obj.rotation_euler.z=math.radians(angle)
        obj['unity_collider']='none';obj['decorative_only']=True;obj['student_drawer_content']=True
        return obj

def gamepad(light=False):
    b=Builder();shell='StudentV2_Cream' if light else 'StudentV2_Ink';rubber='StudentV2_Rubber';steel='StudentV2_SteelHighlight'
    # XY: width along Y; hand grips flare toward the viewer (+X).
    poly=[(-.044,-.061),(-.032,-.080),(.018,-.088),(.061,-.071),(.067,-.052),(.030,-.026),(.025,.026),(.067,.052),(.061,.071),(.018,.088),(-.032,.080),(-.044,.061)]
    b.prism(poly,.001,.026,shell,.003)
    b.box((-.027,0,.028),(.026,.048,.003),rubber)
    # One solid, correct cross pad.
    cross=[(-.011,-.004),(-.004,-.004),(-.004,-.011),(.004,-.011),(.004,-.004),(.011,-.004),(.011,.004),(.004,.004),(.004,.011),(-.004,.011),(-.004,.004),(-.011,.004)]
    b.prism([(x-.010,y-.055) for x,y in cross],.026,.032,rubber)
    for x,y,mat in [(-.022,.055,'StudentV2_Blue'),(-.010,.043,'StudentV2_Sage'),(.002,.055,'StudentV2_RedMark'),(-.010,.067,'StudentV2_Ochre')]:b.disc((x,y,.030),.005,.006,mat)
    for y in [-.026,.026]:
        b.disc((.017,y,.029),.012,.008,rubber);b.disc((.017,y,.036),.008,.008,steel)
    for y in [-.055,.055]:b.box((-.043,y,.026),(.012,.032,.010),rubber)
    for y in [-.011,.011]:b.box((-.004,y,.029),(.009,.004,.003),steel)
    b.disc((.007,0,.029),.004,.003,'StudentV2_Blue')
    return b

def cartridge(color,index):
    b=Builder();poly=[(-.025,-.027),(.020,-.027),(.027,-.020),(.027,.020),(.020,.027),(-.025,.027)]
    b.prism(poly,0,.010,'StudentV2_Rubber',.0015)
    b.box((0,0,.0108),(.034,.043,.0016),color)
    # Cream label border / small pixel mascot and title stripes.
    b.box((-.009,0,.0118),(.003,.034,.0006),'StudentV2_Cream')
    b.box((.005,-.007,.0118),(.013,.011,.0006),'StudentV2_Cream')
    b.box((.005,.007,.0118),(.007,.006,.0006),'StudentV2_Ink')
    for y in [-.016,-.008,0,.008,.016]:b.box((-.023,y,.005),(.006,.004,.006),'StudentV2_Ochre')
    return b

def cable(rx,ry,loops=2,light=False):
    b=Builder();mat='StudentV2_Cream' if light else 'StudentV2_Rubber'
    pts=[]
    count=loops*30
    for i in range(count+1):
        a=i/count*math.tau*loops;f=1-.12*i/count
        pts.append((rx*f*math.cos(a),ry*f*math.sin(a),.004+.003*i/count))
    # Clear tails and two recognizable plugs; all built into this one decorative mesh.
    start=pts[0];end=pts[-1]
    pts=[(rx+.030,-.012,.004),(rx+.015,-.004,.004),start]+pts[1:]+[(end[0]+.012,.008,.007),(end[0]+.027,.021,.007)]
    b.tube(pts,.0024,mat)
    b.box((rx+.034,-.012,.004),(.018,.010,.008),mat)
    b.box((rx+.046,-.012,.004),(.010,.008,.005),'StudentV2_SteelHighlight')
    b.box((end[0]+.030,.021,.007),(.014,.010,.008),mat)
    b.box((end[0]+.040,.021,.007),(.008,.007,.004),'StudentV2_SteelHighlight')
    # Small retaining strap across the coiled section.
    b.box((-.012,0,.010),(.010,ry*1.85,.004),'StudentV2_Ink' if light else 'StudentV2_Sage')
    return b

def geometry_signature(o):
    if o.type!='MESH':return None
    return hashlib.sha256(repr(([(tuple(v.co)) for v in o.data.vertices],[(tuple(p.vertices),p.material_index) for p in o.data.polygons],[m.name for m in o.data.materials])).encode()).hexdigest()

def run():
    s=bpy.context.scene;assert s.name=='MOL_StudentBedroom' and not s.get('student_drawer_contents_20261022')
    assert (OUT/'Before/MirrorOfLife_StudentRoom.blend').exists()
    s.frame_set(1);bpy.context.view_layer.update()
    before={o.name:(o.matrix_world.copy(),geometry_signature(o)) for o in s.objects}
    actions=sorted(bpy.data.actions.keys());added=[]
    for label in ['Lower','Upper']:
        root=bpy.data.objects['StudentV6_Drawer_'+label];floor=-.069
        def put(builder,suffix,xy,ang=0,z=0):
            obj=builder.make('StudentV7_Drawer_'+label+'_'+suffix,root,(xy[0],xy[1],floor+z),ang);added.append(obj);return obj
        if label=='Upper':
            put(gamepad(True),'Gamepad_01',(-.360,.070),-8)
            for i,(y,mat,ang) in enumerate([(-.135,'StudentV2_Blue',-9),(-.040,'StudentV2_RedMark',7),(.067,'StudentV2_Sage',-4)]):put(cartridge(mat,i),'Cartridge_%02d'%i,(-.082,y),ang)
            put(cartridge('StudentV2_Ochre',3),'Cartridge_03',(-.386,-.139),8)
            put(cable(.047,.030),'USBCable_01',(-.242,-.128),18)
            put(cable(.038,.027,1,True),'LinkCable_02',(-.210,.126),-12)
        else:
            put(gamepad(False),'Gamepad_01',(-.131,-.077),18)
            for i,(x,y,mat,ang) in enumerate([(-.096,.132,'StudentV2_Ochre',-5),(-.185,.128,'StudentV2_Blue',11),(-.407,-.131,'StudentV2_RedMark',-8)]):put(cartridge(mat,i),'Cartridge_%02d'%i,(x,y),ang)
            put(cable(.053,.043,3),'ControllerCable_01',(-.368,.092),-8)
            put(cable(.044,.026,2,True),'ChargingCable_02',(-.293,-.118),-12)
            adapter=Builder();adapter.prism([(-.028,-.022),(.024,-.022),(.028,-.016),(.028,.016),(.024,.022),(-.028,.022)],0,.023,'StudentV2_Rubber',.003)
            adapter.box((0,0,.0235),(.027,.024,.001),'StudentV2_SteelHighlight')
            for y in [-.011,.011]:adapter.box((-.031,y,.011),(.012,.004,.009),'StudentV2_SteelHighlight')
            put(adapter,'PowerAdapter_01',(-.431,.005),6)
    # Replace obsolete static game pixels with a normalised UV display surface.
    overlays=[o for o in s.objects if o.name.startswith('StudentV2_Screen_')]
    assert len(overlays)==9
    removed=[o.name for o in overlays]
    for o in overlays:bpy.data.objects.remove(o,do_unlink=True)
    parent=bpy.data.objects['StudentV2_Gaming'];name='StudentV7_Monitor_MirrorFeed'
    center=Vector((-4.6905,-.849999219,1.280750036));width=.7975;height=.435
    verts=[(-width/2,-height/2),(width/2,-height/2),(width/2,height/2),(-width/2,height/2)]
    me=bpy.data.meshes.new(name+'_Mesh');me.from_pydata([(0,u,v) for u,v in verts],[],[(0,1,2,3)]);me.update();me.materials.append(bpy.data.materials['StudentV2_Screen'])
    uv=me.uv_layers.new(name='UVMap')
    for i,coord in enumerate([(0,0),(1,0),(1,1),(0,1)]):uv.data[i].uv=coord
    feed=bpy.data.objects.new(name,me);parent.users_collection[0].objects.link(feed);feed.parent=parent;feed.matrix_world=Matrix.Translation(center)
    feed['unity_collider']='none';feed['mirror_feed_target']=True;feed['display_width_m']=width;feed['display_height_m']=height;feed['uv_u_world']='Blender+Y / Unity+Z';feed['uv_v_world']='Blender+Z / Unity+Y'
    bpy.context.view_layer.update()
    # Every accessory must fit within its own closed box; movement is inherited.
    content_records=[]
    for obj in added:
        root=obj.parent;local=[root.matrix_world.inverted()@obj.matrix_world@v.co for v in obj.data.vertices]
        lo=[min(v[i] for v in local) for i in range(3)];hi=[max(v[i] for v in local) for i in range(3)]
        assert lo[0]>-.481 and hi[0]<-.018,(obj.name,lo,hi)
        assert lo[1]>-.210 and hi[1]<.210,(obj.name,lo,hi)
        assert lo[2]>=-.0691 and hi[2]<.068,(obj.name,lo,hi)
        content_records.append({'name':obj.name,'parent':root.name,'localMinimum':lo,'localMaximum':hi,'materials':[m.name for m in obj.data.materials],'collider':'none','meshVertices':len(obj.data.vertices)})
    bad=[]
    for name,(matrix,sig) in before.items():
        if name in removed:continue
        o=bpy.data.objects.get(name)
        if o is None or geometry_signature(o)!=sig or max(abs(o.matrix_world[r][c]-matrix[r][c]) for r in range(4) for c in range(4))>1e-6:bad.append(name)
    assert not bad,bad
    assert actions==sorted(bpy.data.actions.keys())
    s['student_drawer_contents_20261022']=True
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_StudentRoom.blend'))
    report={'success':True,'source':bpy.data.filepath,'sourceSHA256':hashlib.sha256(Path(bpy.data.filepath).read_bytes()).hexdigest(),'objectCount':len(s.objects),'oldObjectCount':len(before),'newAccessories':content_records,'removedScreenOverlays':removed,'newScreen':{'name':feed.name,'material':'StudentV2_Screen','width':width,'height':height,'worldPositionBlender':list(center),'worldPositionUnity':[center.x,center.z,center.y],'uvCorners':[(0,0),(1,0),(1,1),(0,1)],'normalWorldBlender':[1,0,0]},'allOtherObjectsPreserved':True,'allExistingActionsPreserved':True}
    (OUT/'Source_Revision.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print(json.dumps(report))

if __name__=='__main__':run()
