"""Reference-led integrated button surfaces cut from the existing mouse shell."""
import bpy,json,hashlib,shutil
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult');OUT=BASE/'MouseReference_20261027';OLD=BASE/'MouseButtons_20261027';REV8=BASE/'ViewfinderStyle_20261027'

def clipped(poly,axis,value,above):
    result=[]
    for a,b in zip(poly,poly[1:]+poly[:1]):
        ina=(a[axis]>=value-1e-10) if above else (a[axis]<=value+1e-10)
        inb=(b[axis]>=value-1e-10) if above else (b[axis]<=value+1e-10)
        if ina:result.append(a.copy())
        if ina!=inb:
            t=(value-a[axis])/(b[axis]-a[axis]);p=a.lerp(b,t);p[axis]=value;result.append(p)
    clean=[]
    for p in result:
        if not clean or (p-clean[-1]).length>1e-8:clean.append(p)
    if len(clean)>1 and (clean[0]-clean[-1]).length<1e-8:clean.pop()
    return clean if len(clean)>=3 else []

def make_mesh(o,polys,materials,transform,solidify=False):
    vertices=[];faces=[];slots=[];lookup={}
    for coords,slot in polys:
        if len(coords)<3:continue
        ids=[]
        for p in coords:
            key=tuple(round(v,8) for v in p)
            if key not in lookup:lookup[key]=len(vertices);vertices.append(p.copy())
            ids.append(lookup[key])
        faces.append(ids);slots.append(slot)
    if solidify:
        count=len(vertices);top=list(faces);edges={}
        for face in top:
            for a,b in zip(face,face[1:]+face[:1]):
                key=tuple(sorted((a,b)));edges.setdefault(key,[]).append((a,b))
        vertices.extend(v-Vector((0,0,.003)) for v in list(vertices))
        for face in top:faces.append([v+count for v in reversed(face)]);slots.append(0)
        for edges_here in edges.values():
            if len(edges_here)==1:
                a,b=edges_here[0];faces.append([a,b,b+count,a+count]);slots.append(0)
    o.data.clear_geometry();o.data.from_pydata([transform@v for v in vertices],[],faces);o.data.materials.clear()
    for m in materials:o.data.materials.append(m)
    for p,slot in zip(o.data.polygons,slots):p.material_index=slot;p.use_smooth=False
    for modifier in list(o.modifiers):
        if modifier.type=='BEVEL':o.modifiers.remove(modifier)
    o.data.update()

def run():
    s=bpy.context.scene;assert 'MouseButtons_20261027' in bpy.data.filepath
    assert not bpy.app.is_job_running('RENDER');assert not (OUT/'MirrorOfLife_Adult_MouseReference.blend').exists()
    (OUT/'QA').mkdir(parents=True,exist_ok=True);(OUT/'Previews').mkdir(exist_ok=True)
    ns={'__name__':'snapshot'};exec(compile((REV8/'25_style_adult.py').read_text(encoding='utf-8'),'snapshot','exec'),ns)
    (OUT/'QA/Source_Before.json').write_text(json.dumps(ns['snapshot'](s),indent=2),encoding='utf-8')
    frozen=[Path(bpy.data.filepath),*(p for p in (OLD/'UnityExport').rglob('*') if p.is_file()),REV8/'MirrorOfLife_Adult_Viewfinder.blend',*(p for p in (REV8/'UnityExport').rglob('*') if p.is_file())]
    (OUT/'QA/FrozenInputs.json').write_text(json.dumps({str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in frozen},indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MirrorOfLife_Adult_MouseReference.blend'))
    palm=s.objects['Adult_Mouse_PalmShell'];body=[];buttons=[[],[]]
    for p in palm.data.polygons:
        points=[palm.data.vertices[i].co.copy() for i in p.vertices]
        if p.normal.z<.35:
            body.append((points,0));continue
        rear=clipped(points,1,.0325,False)
        if rear:body.append((rear,0))
        seam=clipped(clipped(points,1,.0325,True),1,.035,False)
        if seam:body.append(([v-Vector((0,0,.0014)) for v in seam],1))
        front=clipped(points,1,.035,True)
        if not front:continue
        mid=clipped(clipped(front,0,-.0024,True),0,.0024,False)
        if mid:body.append(([v-Vector((0,0,.0014)) for v in mid],1))
        left=clipped(front,0,-.0024,False);right=clipped(front,0,.0024,True)
        if left:buttons[0].append((left,0))
        if right:buttons[1].append((right,0))
    paper=bpy.data.materials['ADULT_Paper'];seammat=bpy.data.materials['ADULT_Graphite'];keymat=bpy.data.materials['ADULT_Ceiling']
    for index,polys in enumerate(buttons):
        o=s.objects[f'Adult_Mouse_Button_{index}'];make_mesh(o,polys,[keymat],o.matrix_world.inverted()@palm.matrix_world,True)
    make_mesh(palm,body,[paper,seammat],Matrix.Identity(4))
    s['adult_mouse_geometry_revision']='reference-integrated-front-buttons-20261027'
    bpy.context.view_layer.update()
    data={'revision':'mouse-reference-v2','baseline':'MouseButtons_20261027','referenceURL':'https://booth.pm/ja/items/7683969','referenceUse':'Visual reference only; no commercial model purchased or downloaded. Existing project mouse geometry reused and edited.','changedObjects':['Adult_Mouse_PalmShell','Adult_Mouse_Button_0','Adult_Mouse_Button_1'],'unchangedParts':['Adult_Mouse_Base','Adult_Mouse_Scroll'],'policy':'Original object transforms/pivots/parent paths and whole pickup external bounds preserved. Front shell surface is split into two integrated click panels with narrow recessed seams.','seams':{'rearGapMetres':.0025,'centerGapMetres':.0048,'recessMetres':.0014},'materialSlotChange':{'Adult_Mouse_PalmShell':['ADULT_Paper','ADULT_Graphite']}}
    (OUT/'Changes.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
    shutil.copyfile(OLD/'Previews/Mouse_Before.png',OUT/'Previews/Mouse_Original.png');shutil.copyfile(OLD/'Previews/Mouse_After.png',OUT/'Previews/Mouse_FirstRevision.png')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MirrorOfLife_Adult_MouseReference.blend'))
    cam=s.objects['Preview_WorkDesk'];backup={'name':cam.name,'matrix':[list(r) for r in cam.matrix_world],'lens':cam.data.lens};(OUT/'QA/PreviewCamera_Before.json').write_text(json.dumps(backup),encoding='utf-8')
    pos=Vector((2.13,5.47,1.36));target=Vector((1.85325,5.09,1.015));cam.matrix_world=Matrix.Translation(pos)@(target-pos).to_track_quat('-Z','Y').to_matrix().to_4x4();cam.data.lens=58;cam.data.clip_start=.005;s.camera=cam
    s.render.resolution_x=1000;s.render.resolution_y=800;s.render.resolution_percentage=100;s.cycles.samples=48;s.render.filepath=str(OUT/'Previews/Mouse_ReferenceRevision.png')
    bpy.ops.render.render('INVOKE_DEFAULT',write_still=True)
    print(json.dumps({'source':bpy.data.filepath,'changed':data['changedObjects'],'geometry':[{'name':o.name,'vertices':len(o.data.vertices),'faces':len(o.data.polygons)} for o in [palm,*[s.objects[f'Adult_Mouse_Button_{i}'] for i in (0,1)]]]}))

if __name__=='__main__':run()
