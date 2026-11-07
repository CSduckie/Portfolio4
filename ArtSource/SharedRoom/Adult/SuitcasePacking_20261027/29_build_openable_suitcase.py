"""Split the original suitcase islands, retaining their exterior vertices/materials."""
import bpy,json,math,hashlib
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
ROOT=BASE/'SuitcasePacking_20261027'

class Build:
    def __init__(self,source,mats):
        self.source=source;self.materials=mats;self.vertices=[];self.faces=[];self.indices=[];self.uv=[];self.smooth=[];self.source_faces=[];self.mapping={}
    def original(self,p):
        face=[]
        for idx in p.vertices:
            if idx not in self.mapping:self.mapping[idx]=len(self.vertices);self.vertices.append(self.source.vertices[idx].co.copy())
            face.append(self.mapping[idx])
        self.faces.append(face);self.indices.append(p.material_index);self.smooth.append(p.use_smooth);self.source_faces.append(p.index)
        self.uv.append([[tuple(layer.data[li].uv) for li in p.loop_indices] for layer in self.source.uv_layers])
    def poly(self,points,mat,uv=None):
        n=len(self.vertices);self.vertices.extend(Vector(v) for v in points);self.faces.append(list(range(n,n+len(points))));self.indices.append(mat);self.smooth.append(False);self.source_faces.append(None)
        self.uv.append(uv if uv is not None else [[(p[0],p[2]) for p in points] for layer in self.source.uv_layers])
    def object(self,name,parent,offset=(0,0,0)):
        off=Vector(offset);mesh=bpy.data.meshes.new(name+'_Mesh');mesh.from_pydata([v-off for v in self.vertices],[],self.faces);mesh.update()
        used=sorted(set(self.indices));remap={m:i for i,m in enumerate(used)}
        for i in used:mesh.materials.append(self.materials[i])
        for p,mat,smooth in zip(mesh.polygons,self.indices,self.smooth):p.material_index=remap[mat];p.use_smooth=smooth
        for li,sourceLayer in enumerate(self.source.uv_layers):
            layer=mesh.uv_layers.new(name=sourceLayer.name)
            for p,values in zip(mesh.polygons,self.uv):
                for index,value in zip(p.loop_indices,values[li]):layer.data[index].uv=value
        obj=bpy.data.objects.new(name,mesh);bpy.context.scene.collection.objects.link(obj);obj.parent=parent;obj.matrix_parent_inverse=Matrix.Identity(4);obj.matrix_basis=Matrix.Identity(4)
        obj['unity_collider']='none';obj['adult_pickup_part']='suitcase'
        return obj,{'sourceFacesRetained':self.source_faces,'sourceVertexMap':{str(k):v for k,v in self.mapping.items()},'offsetRaw':list(off),'materials':[m.name for m in mesh.materials]}

def empty(name,parent,mat=None):
    o=bpy.data.objects.new(name,None);bpy.context.scene.collection.objects.link(o);o.parent=parent;o.matrix_parent_inverse=Matrix.Identity(4);o.matrix_basis=mat or Matrix.Identity(4);return o

def rect(x0,x1,z0,z1,y):return [Vector((x0,y,z0)),Vector((x1,y,z0)),Vector((x1,y,z1)),Vector((x0,y,z1))]
def ring(b,a,c,mat):
    for i in range(len(a)):j=(i+1)%len(a);b.poly([a[i],a[j],c[j],c[i]],mat)

def run():
    s=bpy.context.scene;assert s.name=='MOL_AdultOffice';assert not bpy.app.is_job_running('RENDER')
    assert 'MouseReference_20261027' in bpy.data.filepath
    (ROOT/'Previews').mkdir(exist_ok=True)
    assert not (ROOT/'MirrorOfLife_Adult_Packing.blend').exists()
    snap={'__name__':'snap'};exec(compile((BASE/'ViewfinderStyle_20261027/25_style_adult.py').read_text(encoding='utf-8'),'snapshot','exec'),snap)
    (ROOT/'QA/Source_Before.json').write_text(json.dumps(snap['snapshot'](s),indent=2),encoding='utf-8')
    frozen=[]
    for directory,src in [('ViewfinderStyle_20261027','MirrorOfLife_Adult_Viewfinder.blend'),('MouseButtons_20261027','MirrorOfLife_Adult_MouseButtons.blend'),('MouseReference_20261027','MirrorOfLife_Adult_MouseReference.blend')]:
        frozen.append(BASE/directory/src);frozen.extend(p for p in (BASE/directory/'UnityExport').rglob('*') if p.is_file())
    (ROOT/'QA/FrozenInputs.json').write_text(json.dumps({str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in frozen},indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'MirrorOfLife_Adult_Packing.blend'))
    root=s.objects['Adult_Pickup_suitcase'];old=next(o for o in root.children_recursive if o.type=='MESH');data=old.data
    assert len(data.vertices)==2872 and len(data.polygons)==5280
    study=json.loads((ROOT/'QA/Suitcase_Islands.json').read_text(encoding='utf-8'));plan=json.loads((ROOT/'QA/Suitcase_Partition_Proposal.json').read_text(encoding='utf-8'))
    # Verify the offline indices against actual Blender connectivity and bounds.
    vertex_island={};island_faces={}
    for rec in study['islands']:
        ids=rec['vertexIndices'];points=[data.vertices[i].co for i in ids]
        assert max(abs(min(v[j] for v in points)-rec['meshRawMin'][j]) for j in range(3))<1e-7
        assert max(abs(max(v[j] for v in points)-rec['meshRawMax'][j]) for j in range(3))<1e-7
        for i in ids:vertex_island[i]=rec['island']
        island_faces[rec['island']]=[]
    for p in data.polygons:
        ids={vertex_island[v] for v in p.vertices};assert len(ids)==1
        island_faces[ids.pop()].append(p)
    old_root_matrix=root.matrix_world.copy();old_mesh_world=old.matrix_world.copy();old_mesh_local=old.matrix_local.copy();wrapper=old.parent
    old_points=[root.matrix_world.inverted()@old.matrix_world@v.co for v in data.vertices]
    packing=empty('Suitcase_PackingPose',root);keep=wrapper.matrix_local.copy();wrapper.parent=packing;wrapper.matrix_local=keep
    assembly=empty('Suitcase_Assembly',wrapper,old_mesh_local)
    pivot=Vector(plan['hingeProposalRaw'])+Vector((0,0,.012));lidpivot=empty('Suitcase_LidPivot',assembly,Matrix.Translation(pivot))
    mats=list(data.materials)+[bpy.data.materials['ADULT_Dark'],bpy.data.materials['ADULT_Fabric']];dark,fabric=11,12
    body=Build(data,mats);lid=Build(data,mats);zipper=Build(data,mats)
    excluded_caps=[]
    body_set=set(plan['bodyIslands']);lid_set=set(plan['lidIslands']);seam=plan['naturalSeamY']
    cap_planes={2:-.001636863686144352,3:.014264103956520557}
    for idx in sorted(body_set|lid_set):
        builder=body if idx in body_set else lid
        for p in island_faces[idx]:
            if idx in cap_planes and all(abs(data.vertices[v].co.y-cap_planes[idx])<1e-7 for v in p.vertices):excluded_caps.append(p.index);continue
            builder.original(p)
    # Keep the zipper's exterior bevels, replace its two solid cap faces by rims.
    core_planes=(-.005845940206199884,.018473180010914803)
    for p in island_faces[1]:
        if any(all(abs(data.vertices[v].co.y-y)<1e-7 for v in p.vertices) for y in core_planes):excluded_caps.append(p.index);continue
        zipper.original(p)
    x0,x1,z0,z1=-.2375609576702118,.20341461896896362,.14680851995944977,.8279200196266174
    inner=(x0+.008,x1-.008,z0+.008,z1-.008)
    for y in core_planes:
        outer=rect(-.2526829243,.2185365856,.1303300261,.8443985581,y);inside=rect(*inner,y)
        if y==core_planes[1]:outer.reverse();inside.reverse()
        ring(zipper,outer,inside,1)
    ring(zipper,rect(*inner,core_planes[0]),rect(*inner,core_planes[1]),1)
    # Split the two wrapped side straps at the true raw seam, keeping exterior triangles.
    cuts=[]
    for idx in (53,54):
        crossing=[]
        for p in island_faces[idx]:
            points=[(data.vertices[v].co.copy(),[Vector(l.data[li].uv) for l in data.uv_layers]) for v,li in zip(p.vertices,p.loop_indices)]
            for side,builder in [(-1,lid),(1,body)]:
                output=[]
                for a,b in zip(points,points[1:]+points[:1]):
                    ina=side*(a[0].y-seam)>=-1e-9;inb=side*(b[0].y-seam)>=-1e-9
                    if ina:output.append(a)
                    if ina!=inb:
                        t=(seam-a[0].y)/(b[0].y-a[0].y);co=a[0].lerp(b[0],t);co.y=seam;uv=[u.lerp(v,t) for u,v in zip(a[1],b[1])];output.append((co,uv));crossing.append(co)
                if len(output)>=3:builder.poly([p[0] for p in output],p.material_index,[[tuple(p[1][li]) for p in output] for li in range(len(data.uv_layers))])
        unique={tuple(round(c,8) for c in p):p for p in crossing};points=list(unique.values());cx=sum(p.x for p in points)/len(points);cz=sum(p.z for p in points)/len(points)
        points.sort(key=lambda p:math.atan2(p.z-cz,p.x-cx));body.poly(points,6);lid.poly(list(reversed(points)),6);cuts.append(idx)
    # Genuine recessed fabric-lined interiors, connected to the original opening rims.
    body_inside=Build(data,mats);lid_inside=Build(data,mats)
    for builder,opening_y,floor_y in [(body_inside,cap_planes[3],.130),(lid_inside,cap_planes[2],-.117)]:
        outside=rect(x0,x1,z0,z1,opening_y);inside=rect(*inner,opening_y);floor=rect(inner[0]+.006,inner[1]-.006,inner[2]+.006,inner[3]-.006,floor_y)
        ring(builder,outside,inside,dark);ring(builder,inside,floor,dark);builder.poly(floor,fabric)
    lid_inside.faces=[list(reversed(f)) for f in lid_inside.faces]
    # Small hinge knuckles on the existing upper short seam.
    hinges=Build(data,mats)
    for a,b in [(-.17,-.07),(-.055,.055),(.07,.17)]:
        rings=[]
        for x in (pivot.x+a,pivot.x+b):rings.append([Vector((x,pivot.y+.005*math.cos(i*math.tau/12),pivot.z+.005*math.sin(i*math.tau/12))) for i in range(12)])
        ring(hinges,rings[0],rings[1],7);hinges.poly(list(reversed(rings[0])),7);hinges.poly(rings[1],7)
    builders=[('Suitcase_Body',body,assembly,(0,0,0)),('Suitcase_Lid',lid,lidpivot,pivot),('Suitcase_ZipperRim',zipper,assembly,(0,0,0)),('Suitcase_BodyInterior',body_inside,assembly,(0,0,0)),('Suitcase_LidInterior',lid_inside,lidpivot,pivot),('Suitcase_Hinge',hinges,assembly,(0,0,0))]
    provenance={}
    for name,builder,parent,offset in builders:
        obj,rec=builder.object(name,parent,offset);provenance[name]=rec
    bpy.context.view_layer.update()
    # Document target uses unit total scale: file visual may use world scale .70.
    A=root.matrix_world.inverted()@assembly.matrix_world;scale=A.to_scale();assert max(scale)-min(scale)<1e-6
    orientation=Matrix(((0,-1,0),(0,0,-1),(1,0,0))).to_4x4()
    target=empty('ContentsTarget',assembly,Matrix.Translation((-.01707317,.092,.48736427))@orientation@Matrix.Scale(1/scale.x,4))
    target['packing_target']='Work documents, long edge along suitcase long axis';target['document_world_scale']=.70
    bpy.data.objects.remove(old,do_unlink=True)
    bpy.context.view_layer.update()
    # Flat placement is a genuine support pose separate from the lid animation.
    flat_rotation=Matrix.Rotation(-math.pi/2,4,'X')@A.to_quaternion().inverted().to_matrix().to_4x4()
    rotated=[flat_rotation@p for p in old_points]
    lo=Vector([min(v[i] for v in rotated) for i in range(3)]);hi=Vector([max(v[i] for v in rotated) for i in range(3)])
    support=min(v.z for v in old_points)
    translate=Vector((-(lo.x+hi.x)/2,-(lo.y+hi.y)/2,support-lo.z))
    flat=Matrix.Translation(translate)@flat_rotation
    cfg={'sourceBlend':str(ROOT/'MirrorOfLife_Adult_Packing.blend'),'sourceBaseline':str(BASE/'MouseReference_20261027/MirrorOfLife_Adult_MouseReference.blend'),'baseRoomRevision':8,'pickupRoot':'Adult_Pickup_suitcase','packingPose':'Suitcase_PackingPose','assembly':'Suitcase_Assembly','lidPivot':'Suitcase_LidPivot','contentsTarget':'ContentsTarget','hingeRaw':list(pivot),'hingeAxisRaw':'X','closedRadians':0,'openRadians':math.radians(-110),'openDegreesBlender':-110,'flatPoseMatrixBlender':[list(r) for r in flat],'flatSupportRootLocalBlenderZ':support,'placementNote':'Keep original root/collider support plane -0.45. When pickup root Unity Y=groundY+0.45, applying this PackingPose puts the rear of the suitcase on the ground. All rotations are local to existing pickup root; do not apply the historical coordinate migration again.','documentWorldScale':.70,'contentsTargetRaw':[-.01707317,.092,.48736427],'contentsTargetCancelsInheritedScale':True,'innerOpeningRaw':{'xMin':inner[0],'xMax':inner[1],'zMin':inner[2],'zMax':inner[3],'floorY':.130},'cavityBottomInnerSizeMeters':[(inner[1]-inner[0]-.012)*scale.x,(inner[3]-inner[2]-.012)*scale.x],'removedInteriorCaps':excluded_caps,'splitBeltIslands':cuts,'preservedOriginalMatrixWorld':[list(r) for r in old_mesh_world],'originalClosedRootBoundsBlender':{'min':[min(p[i] for p in old_points) for i in range(3)],'max':[max(p[i] for p in old_points) for i in range(3)]},'newSourceNames':['Suitcase_PackingPose','Suitcase_Assembly','Suitcase_LidPivot','ContentsTarget',*[r[0] for r in builders]],'retiredSourceMesh':old.name if False else 'AdultReuse_Student_InternationalLuggage_CompleteMesh'}
    (ROOT/'Rig_Config.json').write_text(json.dumps(cfg,ensure_ascii=False,indent=2),encoding='utf-8')
    (ROOT/'QA/Exterior_Provenance.json').write_text(json.dumps(provenance,indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'MirrorOfLife_Adult_Packing.blend'))
    print(json.dumps({'sourceObjects':len(s.objects),'newRig':cfg['newSourceNames'],'removedCaps':len(excluded_caps),'splitStraps':cuts,'innerBottomMetres':cfg['cavityBottomInnerSizeMeters'],'flatSupportPlane':support}))

if __name__=='__main__':run()

