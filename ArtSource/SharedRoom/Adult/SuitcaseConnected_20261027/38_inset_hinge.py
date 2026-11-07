"""Bring the hinge inward and remove its obsolete side strap and buckle."""
import bpy,json,math
from pathlib import Path
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree

ROOT=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/SuitcaseConnected_20261027')
BASE=ROOT.parent

def run():
    source=ROOT/'MirrorOfLife_Adult_Connected.blend'
    assert Path(bpy.data.filepath).resolve()==source.resolve()
    s=bpy.context.scene;s.frame_set(1)
    pivot=s.objects['Suitcase_LidPivot'];old=pivot.location.copy();new=old.copy();new.x=-.26
    assert abs(old.x+.28)<1e-6
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'QA/Before_Inset.blend'),copy=True)
    prov=json.loads((ROOT/'QA/Exterior_Provenance.json').read_text())
    study=json.loads((BASE/'SuitcasePacking_20261027/QA/Suitcase_Islands.json').read_text())
    buckle=set(next(x['faceIndices'] for x in study['islands'] if x['island']==24))
    hinge_hardware={i for x in study['islands'] if x['island'] in range(17,33) for i in x['faceIndices']}
    builders={'__name__':'builders'}
    exec(compile((BASE/'SuitcasePacking_20261027/29_build_openable_suitcase.py').read_text(encoding='utf8'),'builders','exec'),builders)
    before={n:[s.objects[n].matrix_world@v.co for v in s.objects[n].data.vertices] for n in ['Suitcase_Lid','Suitcase_LidInterior']}
    removed={};new_to_old={}
    for name in ['Suitcase_Body','Suitcase_Lid']:
        o=s.objects[name];data=o.data;prev=prov[name];builder=builders['Build'](data,list(data.materials));rm=[]
        off=old if name=='Suitcase_Lid' else Vector((0,0,0))
        for poly in data.polygons:
            face_source=prev['sourceFacesRetained'][poly.index]
            strip=face_source is None and max((data.vertices[i].co+off).x for i in poly.vertices)<-.269
            if strip or face_source in hinge_hardware:
                rm.append({'currentFace':poly.index,'originalFace':face_source,'reason':'obsolete_hinge_side_strap' if strip else 'hinge_side_zipper_hardware'})
            else:builder.original(poly)
        temporary,rec=builder.object('__Inset_'+name,o.parent)
        o.data=temporary.data;bpy.data.objects.remove(temporary,do_unlink=True)
        mapping={int(k):v for k,v in rec['sourceVertexMap'].items()}
        new_to_old[name]={v:k for k,v in mapping.items()}
        rec['sourceFacesRetained']=[prev['sourceFacesRetained'][i] for i in rec['sourceFacesRetained']]
        rec['sourceVertexMap']={k:mapping[v] for k,v in prev['sourceVertexMap'].items() if v in mapping}
        rec['offsetRaw']=list(new if name=='Suitcase_Lid' else Vector((0,0,0)))
        prov[name]=rec;removed[name]=rm
    # The mechanical hinge replaces the zipper on this one long edge. Keep the
    # other three zipper edges, including interpolated UVs at the trimmed ends.
    zipper=s.objects['Suitcase_ZipperRim'];data=zipper.data;prev=prov[zipper.name]
    builder=builders['Build'](data,list(data.materials));cut=-.22956095767021178;trimmed=[]
    for poly in data.polygons:
        points=[(data.vertices[i].co.copy(),[Vector(layer.data[li].uv) for layer in data.uv_layers]) for i,li in zip(poly.vertices,poly.loop_indices)]
        if all(co.x>=cut-1e-8 for co,uv in points):builder.original(poly);continue
        trimmed.append(prev['sourceFacesRetained'][poly.index]);out=[]
        for a,b in zip(points,points[1:]+points[:1]):
            ina=a[0].x>=cut;inb=b[0].x>=cut
            if ina:out.append(a)
            if ina!=inb:
                t=(cut-a[0].x)/(b[0].x-a[0].x);co=a[0].lerp(b[0],t);co.x=cut
                out.append((co,[u.lerp(v,t) for u,v in zip(a[1],b[1])]))
        if len(out)>=3:builder.poly([x[0] for x in out],poly.material_index,[[tuple(x[1][li]) for x in out] for li in range(len(data.uv_layers))])
    temp,rec=builder.object('__Inset_Zipper',zipper.parent);zipper.data=temp.data;bpy.data.objects.remove(temp,do_unlink=True)
    mapping={int(k):v for k,v in rec['sourceVertexMap'].items()}
    rec['sourceFacesRetained']=[prev['sourceFacesRetained'][i] if i is not None else None for i in rec['sourceFacesRetained']]
    rec['sourceVertexMap']={k:mapping[v] for k,v in prev['sourceVertexMap'].items() if v in mapping};rec['offsetRaw']=[0,0,0]
    prov[zipper.name]=rec
    pivot.location=new
    for name in ['Suitcase_Lid','Suitcase_LidInterior']:
        o=s.objects[name]
        for v in o.data.vertices:v.co+=old-new
        o.data.update();prov[name]['offsetRaw']=list(new)
    bpy.context.view_layer.update()
    error=max((s.objects[n].matrix_world@v.co-before[n][new_to_old[n][i] if n in new_to_old else i]).length for n in before for i,v in enumerate(s.objects[n].data.vertices))
    assert error<2e-6,error
    cfg=json.loads((ROOT/'Rig_Config.json').read_text());cfg['hingeRaw']=list(new)
    cfg['hingeClearanceNote']='Pivot brought inward by .02 raw; interfering hinge-side generated strap and its obsolete buckle removed. Remaining closed shell vertices are preserved.'
    cfg['removedOriginalBuckleFaces']=sorted(buckle)
    cfg['removedOriginalHingeHardwareFaces']=sorted(hinge_hardware)
    cfg['replacedOriginalZipperFaces']=sorted({i for i in trimmed if i is not None})
    cfg['hingeSideZipperTrimRawX']=cut
    cfg['closedBoundsPolicy']='The connected hinge and removed obsolete strap may shrink the old bounds. No expansion greater than .0005 metres; gameplay root and existing colliders remain unchanged.'
    (ROOT/'Rig_Config.json').write_text(json.dumps(cfg,indent=2),encoding='utf8')
    ns={'__name__':'hinge_geometry'};exec(compile((ROOT/'35_hinge_geometry.py').read_text(encoding='utf8'),'hinge_geometry','exec'),ns)
    report=ns['apply_hinge'](s)
    (ROOT/'QA/Hinge_Connection_Geometry.json').write_text(json.dumps(report,indent=2),encoding='utf8')
    for name,off in [('Suitcase_Hinge',[0,0,0]),('Suitcase_LidHinge',list(new))]:
        o=s.objects[name];prov[name]={'sourceFacesRetained':[None]*len(o.data.polygons),'sourceVertexMap':{},'offsetRaw':off,'materials':[m.name for m in o.data.materials]}
    (ROOT/'QA/Exterior_Provenance.json').write_text(json.dumps(prov,indent=2),encoding='utf8')
    (ROOT/'QA/Hinge_Inset_Changes.json').write_text(json.dumps({'oldPivot':list(old),'newPivot':list(new),'closedRetainedLidVertexMaxError':error,'removedFaces':removed,'removedOriginalHingeHardwareFaces':sorted(hinge_hardware),'zipperClippedOriginalFaces':cfg['replacedOriginalZipperFaces']},indent=2),encoding='utf8')
    bpy.context.view_layer.update();bpy.ops.wm.save_as_mainfile(filepath=str(source))
    print(json.dumps({'insetRaw':.02,'pivot':list(new),'retainedLidError':error,'removedCounts':{n:len(v) for n,v in removed.items()},'objects':len(s.objects)}))

if __name__=='__main__':run()
