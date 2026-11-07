"""Fresh source, template, clearance and inherited-data checks; no Unity claims."""
import bpy, json, math, hashlib, collections
from pathlib import Path
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/Refinement_20261028');OLD=BASE.parent
s=bpy.context.scene;assert s.get('elder_room_revision')==6
bpy.context.window.view_layer=s.view_layers['Complete_Room']
for o in s.objects:o.hide_set(False)
s.frame_set(1);bpy.context.view_layer.update()
H={'__name__':'qa_fingerprints'};p=OLD.parent/'Adult/10_template_rebase.py';exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),H)
layout=json.loads((BASE/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
alignment=json.loads((BASE/'QA/Source_Alignment.json').read_text(encoding='utf-8'));D=Matrix(alignment['oldToNewBlender'])
checks=[]
def check(ok,label,data=None):checks.append({'check':label,'passed':bool(ok),'data':data})
def world(o):return world(o.parent)@o.matrix_parent_inverse@o.matrix_basis if o.parent else o.matrix_basis.copy()
def pts(o):
    if o.type!='MESH':return []
    e=o.evaluated_get(bpy.context.evaluated_depsgraph_get());m=e.to_mesh();r=[world(o)@v.co for v in m.vertices];e.to_mesh_clear();return r
def bounds(objects):
    p=[v for o in objects for v in pts(o)]
    return {'min':[min(v[i] for v in p) for i in range(3)],'max':[max(v[i] for v in p) for i in range(3)]} if p else None
def branch(name):r=s.objects[name];return [r,*r.children_recursive]
def difference(a,b):return max(abs(a[i][j]-b[i][j]) for i in range(4) for j in range(4))
original={r['name']:r for r in alignment['originalObjects']}
data_errors=[];matrix_errors=[]
for name,row in original.items():
    o=s.objects.get(name)
    if o is None:data_errors.append(name+' missing');continue
    if H['fingerprint'](o)!=row['before']['fingerprint']:data_errors.append(name+' fingerprint')
    expected=Matrix(row['before']['matrix']) if name=='MOL_ElderRoom_Root' else D@Matrix(row['before']['matrix'])
    if difference(world(o),expected)>4e-5:matrix_errors.append([name,difference(world(o),expected)])
check(not data_errors,'All738 existing objects retained; old mesh/UV/modifier/material fingerprints unchanged',data_errors)
check(not matrix_errors,'All old object world transforms are exactly one canonical rigid delta',matrix_errors)
bad_files=[p for p,h in alignment['previousFilesSHA256'].items() if hashlib.sha256(Path(p).read_bytes()).hexdigest()!=h]
check(not bad_files,'Original Blender source,template and old exports byte-identical',bad_files)
check(alignment['animatedObjectCount']==0,'Original Elder source has no animated objects; no motion was accidentally frozen')
check(len(layout['objects'])==685 and sum(r['type']=='MESH' for r in layout['objects'])==649,'Static export contains685nodes649meshes')
check('Mirror_Surface' not in {r['sourceName'] for r in layout['objects']},'Preview mirror is not duplicated into static export')
check(s.objects['Room_Roof_Optional'].hide_render is False,'Ceiling renders by default')
floor=bounds([s.objects['Floor_OakPlanks']]);roof=bounds([s.objects['Room_Roof_Optional']]);mirror=bounds([s.objects['Mirror_Surface']])
check(abs(floor['max'][2]-.015)<2e-5,'Floor top canonicalY=.015',floor)
check(abs(roof['min'][2]-4.72425)<2e-5,'Roof bottom canonicalY=4.72425',roof)
check(abs((mirror['max'][1]-mirror['min'][1])-6.72)<2e-5 and abs((mirror['max'][2]-mirror['min'][2])-3.70)<2e-5,'Mirror exact6.72×3.70 metres',mirror)
check(max(abs((mirror['min'][i]+mirror['max'][i])/2-v) for i,v in enumerate((4.66325,-.45,2.015)))<2e-5,'Mirror center matches template',mirror)
white=bounds([s.objects['WritingDesk_Top']]);pc=bounds([s.objects['Elder_ComputerDesk_Top']]);wheel=bounds(branch('Elder_Wheelchair_Root'));rock=bounds(branch('Elder_RockingChair_Root'))
check(abs(white['max'][2]-.815)<2e-5 and abs(white['max'][1]-white['min'][1]-3.03072)<.003,'Approved enlarged white desk retained',white)
check(abs(pc['max'][2]-.795)<2e-5 and abs(pc['max'][0]-pc['min'][0]-2.25)<.002,'Single-computer desk dimensions retained',pc)
check(abs(wheel['min'][2]-.015)<2e-5 and abs(rock['min'][2]-.015)<2e-5,'Wheelchair and rocking rails touch canonical finished floor')
check('Elder_Recliner_Root' not in s.objects,'Later-approved rockingchair retained; old recliner not restored')
check(sum(o.name=='Elder_ComputerDesk_Monitor_Display' for o in s.objects)==1,'Elder still has a single computer display')
throw=branch('Elder_KnitThrow_Root');check(all(o.get('unity_collider')=='none' for o in throw),'New cloth has no functional/collider component')
check(bounds(throw)['min'][2]>.25,'Throw and tassels remain off floor',bounds(throw))
def tree(objects):
    vs=[];fs=[];names=[]
    for o in objects:
        if o.type!='MESH':continue
        e=o.evaluated_get(bpy.context.evaluated_depsgraph_get());m=e.to_mesh();off=len(vs);vs.extend(world(o)@v.co for v in m.vertices)
        for p in m.polygons:fs.append([off+i for i in p.vertices]);names.append(o.name)
        e.to_mesh_clear()
    return BVHTree.FromPolygons(vs,fs),names
chair_only=[o for o in branch('Elder_RockingChair_Root') if o not in throw]
t,n=tree(throw);c,cn=tree(chair_only);hits=t.overlap(c)
check(not hits,'Knitted throw clears chair wood/cushion without mesh penetration',[[n[a],cn[b]] for a,b in hits[:12]])
old_layout=json.loads((OLD/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
check({r['sourceName']:r['collider'] for r in old_layout['objects']}=={r['sourceName']:r['collider'] for r in layout['objects'] if r['sourceName'] in {q['sourceName'] for q in old_layout['objects']}},'Every prior collider declaration retained')
ob=[];colliders=[]
for r in layout['objects']:
    if r['type']!='MESH' or r['collider']!='mesh':continue
    o=s.objects[r['sourceName']];colliders.append(o);b=bounds([o]);a,z=b['min'],b['max']
    if z[2]>.095 and a[2]<1.815:ob.append((o.name,a[0],z[0],a[1],z[1]))
def clear(x,z,radius=.30):
    if not(-4.90875+radius<x<4.90875-radius and -6.11625+radius<z<6.11625-radius):return False
    for n,a,b,c,d in ob:
        if max(a-x,0,x-b)**2+max(c-z,0,z-d)**2<radius**2:return False
    return True
start=layout['playerStartProposal']['positionUnity'];start=(start['x'],start['z'])
targets=[(r['rootPath'],r['standingRootUnity']['x'],r['standingRootUnity']['z']) for r in layout['relocations']]
targets += [('MirrorNear',3.96325,-.45),('MirrorReturn',.86325,-.45),('RockingChairViewing',3.26325,-3.75),('WheelchairViewing',-.33675,4.05)]
v=layout['computerCorner']['viewingPointUnity'];targets.append(('ComputerViewing',v['x'],v['z']))
check(clear(*start),'Spawn has conservative.30m-radius standing clearance',start)
step=.1;index=lambda x,z:(round(x/step),round(z/step));seed=index(*start);seen={seed};queue=collections.deque([seed]);cache={}
while queue:
    a,b=queue.popleft()
    for ix in [(a+1,b),(a-1,b),(a,b+1),(a,b-1)]:
        if ix in seen:continue
        if ix not in cache:cache[ix]=clear(ix[0]*step,ix[1]*step)
        if cache[ix]:seen.add(ix);queue.append(ix)
for name,x,z in targets:
    check(clear(x,z) and index(x,z) in seen,'Standing+walk route '+name,{'x':x,'z':z})
for z in layout['clearances']:
    bad=[n for n,a,b,c,d in ob if min(b,z['xMax'])>max(a,z['xMin'])+.001 and min(d,z['zMax'])>max(c,z['zMin'])+.001]
    check(not bad,'Reserved area clear: '+z['id'],bad)
solid_tree,solid_names=tree(colliders)
def ray_box(eye,direction,center,size):
    low=center-size/2;high=center+size/2;near=0;far=100
    for i in range(3):
        if abs(direction[i])<1e-10:
            if eye[i]<low[i] or eye[i]>high[i]:return None
        else:
            a=(low[i]-eye[i])/direction[i];b=(high[i]-eye[i])/direction[i]
            near=max(near,min(a,b));far=min(far,max(a,b))
    return near if near<=far else None
for r in layout['relocations']:
    p=r['positionUnity'];size=r['preserveBoxColliderSize']
    e=r['standingEyeUnity'];eye=Vector((e['x'],e['z'],e['y']));target=Vector((p['x'],p['z'],p['y']));direction=(target-eye).normalized()
    actual_size=Vector((size['z'],size['x'],size['y']))
    reach=ray_box(eye,direction,target,actual_size);hit=solid_tree.ray_cast(eye,direction,3.5)
    check(reach is not None and reach<3.5 and (hit[0] is None or reach<hit[3]-.0001),'Interaction ray reaches original collider first: '+r['rootPath'],{'targetDistance':reach,'furnitureHit':solid_names[hit[2]] if hit[0] is not None else None,'furnitureDistance':hit[3] if hit[0] is not None else None})
    if r['support']=='template_desk':
        # Old .8x.45 plan footprint is rigidly rotated90°, preserving local Cube dimensions.
        check(p['x']-.45/2>=white['min'][0]-1e-5 and p['x']+.45/2<=white['max'][0]+1e-5 and p['z']-.8/2>=white['min'][1]-1e-5 and p['z']+.8/2<=white['max'][1]+1e-5 and abs(p['y']-.06-white['max'][2])<1e-5,'Projection block supported after canonical root rotation: '+r['rootPath'])
for rel in ('BookAnnotations_Mesh.json','InheritedBat_WalkingSupport_Mesh.json','Models/BookAnnotations.fbx','Models/InheritedBat_WalkingSupport.fbx','Furniture_Animations.json'):
    check((BASE/'UnityExport'/rel).read_bytes()==(OLD/'UnityExport'/rel).read_bytes(),'Functional local asset byte-identical: '+rel)
# Fresh template load verifies physical shell and mirror; do not compare intentionally moved furniture.
prefixes=('Wall_','Dado_','Skirting_','Cornice_','Door_','Window_','Mirror_','Room_Roof_','Floor_')
shell={o.name:{'bounds':bounds([o]),'fingerprint':H['fingerprint'](o)} for o in s.objects if o.type=='MESH' and o.get('template_source_object') and o.name.startswith(prefixes)}
template=OLD.parent/'Templates/MirrorOfLife_RoomTemplate.blend';bpy.ops.wm.open_mainfile(filepath=str(template))
ts=bpy.context.scene
if 'Complete_Room' in ts.view_layers:bpy.context.window.view_layer=ts.view_layers['Complete_Room']
for o in ts.objects:o.hide_set(False)
ts.frame_set(1);bpy.context.view_layer.update()
errors=[]
for name,row in shell.items():
    o=ts.objects.get(name)
    if not o:errors.append([name,'missing']);continue
    b=bounds([o]);err=max(abs(row['bounds'][k][i]-b[k][i]) for k in ('min','max') for i in range(3))
    if err>4e-5:errors.append([name,'bounds',err])
    if H['fingerprint'](o)!=row['fingerprint']:errors.append([name,'fingerprint'])
check(len(shell)>=70 and not errors,'Fresh template shell/mirror meshes match canonical bounds and geometry',{'meshCount':len(shell),'errors':errors})
report={'passed':all(r['passed'] for r in checks),'checks':checks,'count':len(checks),'reachableWalkCells':len(seen),'meshColliderCount':len(colliders),'scope':'Blender geometry/source/template/files only. No Unity execution claimed.'}
(BASE/'QA/Geometry_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'passed':report['passed'],'checks':len(checks),'failed':[r for r in checks if not r['passed']]}))
assert report['passed'],'Geometry/source/template checks failed; inspect report before handoff.'
