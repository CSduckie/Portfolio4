"""Targeted static-art edits: 25% larger screen, remove plant, fill wastebasket."""
import bpy, math, json, random
from pathlib import Path
from mathutils import Matrix, Vector, Euler

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student')
QA=Path('E:/Portfolio4/Documentation/Verification/StudentScreenBin_20261022')

def points(obj):return [obj.matrix_world@v.co for v in obj.data.vertices]
def bounds(objects):
    pts=[p for o in objects if o.type=='MESH' for p in points(o)]
    lo=[min(p[i] for p in pts) for i in range(3)]
    hi=[max(p[i] for p in pts) for i in range(3)]
    return {'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}

def run():
    scene=bpy.context.scene
    assert Path(bpy.data.filepath).resolve()==(BASE/'MirrorOfLife_StudentRoom.blend').resolve()
    assert scene.name=='MOL_StudentBedroom' and not scene.get('student_screen_bin_20261022')
    assert (QA/'Before/MirrorOfLife_StudentRoom.blend').exists()
    old_names=set(o.name for o in scene.objects)
    matrices={o.name:o.matrix_world.copy() for o in scene.objects}
    body=scene.objects['StudentV2_Monitor_Body']
    old_bounds=bounds([body]);pivot=Vector((0,body.matrix_world.translation.y,old_bounds['min'][2]))
    screen=[o for o in scene.objects['StudentV2_Gaming'].children
            if o.name.startswith('StudentV2_Screen_') or o.name in ['StudentV2_Monitor_Body','StudentV2_Monitor_Display','StudentV2_Monitor_Brand']]
    transform=Matrix.Translation(pivot)@Matrix.Diagonal((1,1.25,1.25,1))@Matrix.Translation(-pivot)
    for o in screen:o.matrix_world=Matrix.Translation((0,0,-.12))@transform@matrices[o.name]
    stand=scene.objects['StudentV2_Monitor_Stand'];stand_before=bounds([stand])
    stand_pivot=Vector((0,0,stand_before['min'][2]))
    stand_factor=(stand_before['size'][2]-.12)/stand_before['size'][2]
    stand.matrix_world=Matrix.Translation(stand_pivot)@Matrix.Diagonal((1,1,stand_factor,1))@Matrix.Translation(-stand_pivot)@matrices[stand.name]
    plant=scene.objects['Child_PottedGrass_Root'];removed=[o.name for o in [*plant.children_recursive,plant]]
    for name in removed:bpy.data.objects.remove(bpy.data.objects[name],do_unlink=True)
    parent=scene.objects['StudentV2_Wastebasket'];collection=parent.users_collection[0]
    templates=[scene.objects['StudentV2_CrumpledPaper_%d'%i] for i in range(7)]
    template_data=[o.data for o in templates]
    new=[];papers=[];rng=random.Random(20261022)
    specs=[(.080,.070,.038),(.145,.074,.039),(.212,.078,.041),(.278,.081,.042),(.345,.084,.044)]
    cx,cy=1.665,4.99
    for layer,(z,ring_radius,xy_radius) in enumerate(specs):
        for slot in range(7):
            index=layer*7+slot
            if index<7:o=templates[index]
            else:
                o=bpy.data.objects.new('StudentV4_BinPaper_%02d'%index,template_data[index%7].copy())
                collection.objects.link(o);o.parent=parent;new.append(o)
            angle=(slot-1)*math.tau/6+(layer%2)*math.pi/6
            x=cx+(ring_radius*math.cos(angle) if slot else 0)
            y=cy+(ring_radius*math.sin(angle) if slot else 0)
            r=Euler((rng.uniform(-.16,.16),rng.uniform(-.16,.16),rng.uniform(-math.pi,math.pi))).to_matrix().to_4x4()
            rotated=[r.to_3x3()@v.co for v in o.data.vertices]
            radial=max(math.hypot(v.x,v.y) for v in rotated)
            vertical=max(abs(v.z) for v in rotated)
            target_radius=xy_radius*(1.05 if slot==0 else rng.uniform(.96,1.0))
            zradius=.039 if layer==0 else (.0405 if layer==4 else .041)
            height=z+(rng.uniform(-.006,.005) if layer==4 else 0)
            scale=Matrix.Diagonal((target_radius/radial,target_radius/radial,zradius/vertical,1))
            o.matrix_world=Matrix.Translation((x,y,height))@scale@r
            o['unity_collider']='none';o['decorative_only']=True;papers.append(o)
    # Two wrinkled sheets partly buried in the top layer make the contents read as paper.
    for idx,(x,y,z,yaw) in enumerate([(1.624,4.977,.370,-.45),(1.704,5.014,.366,1.1)]):
        heights=[0,.006,-.004,.009,-.004,.012,-.002,.008,.001]
        front=[(u*.040,v*.030,heights[j*3+i]) for j,v in enumerate([-1,0,1]) for i,u in enumerate([-1,0,1])]
        verts=front+[(x,y,z-.0007) for x,y,z in front]
        fs=[]
        for j in range(2):
            for i in range(2):
                a=j*3+i;face=(a,a+1,a+4,a+3);fs.extend([face,tuple(k+9 for k in reversed(face))])
        edge=[0,1,2,5,8,7,6,3]
        for k,a in enumerate(edge):
            b=edge[(k+1)%len(edge)];fs.append((a,a+9,b+9,b))
        mesh=bpy.data.meshes.new('StudentV4_BinFoldedPaper_%02d_Mesh'%idx)
        mesh.from_pydata(verts,[],fs);mesh.materials.append(template_data[0].materials[0]);mesh.update()
        o=bpy.data.objects.new('StudentV4_BinFoldedPaper_%02d'%idx,mesh);collection.objects.link(o);o.parent=parent
        o.matrix_world=Matrix.Translation((x,y,z))@Euler((.12,-.10,yaw)).to_matrix().to_4x4()
        o['unity_collider']='none';o['decorative_only']=True;new.append(o);papers.append(o)
    bpy.context.view_layer.update()
    after=bounds([body]);paper_bounds=bounds(papers)
    assert abs(after['size'][1]/old_bounds['size'][1]-1.25)<1e-5
    assert abs(after['size'][2]/old_bounds['size'][2]-1.25)<1e-5
    assert abs(after['min'][0]-old_bounds['min'][0])<1e-6
    assert abs(after['min'][2]-(old_bounds['min'][2]-.12))<1e-6
    assert .375<paper_bounds['max'][2]<.40
    assert paper_bounds['min'][2]>=.039
    for o in papers:
        for p in points(o):
            inner=.115+(min(.365,max(.04,p.z))-.04)*(.028/.325)
            assert math.hypot(p.x-cx,p.y-cy)<inner-.002,(o.name,list(p),inner)
    changed={o.name for o in screen}|{o.name for o in templates}|{stand.name}
    preserved=0
    for n,matrix in matrices.items():
        if n in changed or n in removed:continue
        assert max(abs(scene.objects[n].matrix_world[i][j]-matrix[i][j]) for i in range(4) for j in range(4))<1e-6,n
        preserved+=1
    assert len([o for o in scene.objects if o.get('unity_independent_pickup')])==7
    assert set(o.name for o in scene.objects)==old_names-set(removed)|{o.name for o in new}
    report={'success':True,'source':bpy.data.filepath,'monitorScaleYZ':1.25,'monitorBefore':old_bounds,'monitorAfter':after,
       'monitorLoweredBy':.12,'monitorDepthAndStandBasePreserved':True,'screenObjects':[o.name for o in screen],
       'standShortened':stand.name,
       'removedPlantObjects':removed,'newPaperObjects':[o.name for o in new],'rearrangedPaperObjects':[o.name for o in templates],
       'binCrumpledPapers':35,'binFoldedPapers':2,'paperBounds':paper_bounds,'paperInsideBasket':True,
       'otherWorldMatricesUnchanged':preserved,'sourceObjectCount':len(scene.objects)}
    (QA/'Source_Revision.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    scene['student_screen_bin_20261022']=True
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_StudentRoom.blend'))
    print(json.dumps(report))
    return report

if __name__=='__main__':run()
