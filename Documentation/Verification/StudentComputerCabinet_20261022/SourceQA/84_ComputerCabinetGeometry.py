"""Local source QA only: opens backup/final in disposable background Blender.
Never saves either blend, exports models, calls Unity, or writes Assets.
"""
import bpy, hashlib, json, time
from pathlib import Path
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

BASE=Path('E:/Portfolio4')
OUT=BASE/'Documentation/Verification/StudentComputerCabinet_20261022/SourceQA'
BEFORE=OUT.parent/'Before/MirrorOfLife_StudentRoom.blend'
SOURCE=BASE/'ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend'
CHAIR='StudentV5_ComputerChair_Root'
CABINET='StudentV5_ComputerCabinet_Root'
GBA='Visual_game_console'
TRAY='StudentV3_ComputerDesk_CableTray'
TOL=.00002
SURFACE_TOL=.0002

def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def names(root):
    o=bpy.context.scene.objects.get(root)
    return {x.name for x in [o,*o.children_recursive]} if o else set()
def expose(lc):
    lc.exclude=False;lc.hide_viewport=False
    for ch in lc.children:expose(ch)
def read(path,local_geometry=False):
    bpy.ops.wm.open_mainfile(filepath=str(path),load_ui=False,use_scripts=False)
    s=bpy.context.scene;s.frame_set(1)
    if 'Complete_Room' in s.view_layers:bpy.context.window.view_layer=s.view_layers['Complete_Room']
    expose(bpy.context.view_layer.layer_collection)
    for o in s.objects:o.hide_viewport=False;o.hide_set(False)
    bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
    result={};geo={}
    for o in s.objects:
        r={'type':o.type,'parent':o.parent.name if o.parent else None,
           'matrix':[[float(v) for v in row] for row in o.matrix_world]}
        if o.type=='MESH':
            m=o.data
            raw={'v':[[round(float(c),8) for c in v.co] for v in m.vertices],
                 'p':[[list(p.vertices),p.material_index,p.use_smooth] for p in m.polygons],
                 'uv':[[[round(float(c),8) for c in d.uv] for d in layer.data] for layer in m.uv_layers],
                 'materials':[x.material.name if x.material else None for x in o.material_slots]}
            r['meshSHA256']=hashlib.sha256(json.dumps(raw,separators=(',',':')).encode()).hexdigest()
            if o.name==TRAY:
                r['localVertices']=[[float(c) for c in v.co] for v in m.vertices]
                r['nonVertexMeshSHA256']=hashlib.sha256(json.dumps({k:v for k,v in raw.items() if k!='v'},separators=(',',':')).encode()).hexdigest()
            r['modifiers']=[(x.name,x.type,x.show_viewport,x.show_render) for x in o.modifiers]
            if local_geometry and not o.get('student_export_exclude') and not o.name.startswith('Presentation_'):
                corners=[o.matrix_world@Vector(p) for p in o.bound_box]
                lo=[min(p[i] for p in corners) for i in range(3)]
                hi=[max(p[i] for p in corners) for i in range(3)]
                # Build BVHs only around the computer furniture and approach opening.
                if all(hi[i]>=(-4.9,-1.8,-.05)[i] and lo[i]<=(-2.9,.15,1.65)[i] for i in range(3)):
                    ev=o.evaluated_get(dg);em=ev.to_mesh()
                    vs=[ev.matrix_world@v.co for v in em.vertices]
                    if vs:
                        geo[o.name]={'verts':vs,'min':[min(p[i] for p in vs) for i in range(3)],
                            'max':[max(p[i] for p in vs) for i in range(3)],
                            'bvh':BVHTree.FromPolygons(vs,[list(p.vertices) for p in em.polygons],epsilon=.000001)}
                    ev.to_mesh_clear()
        result[o.name]=r
    groups={root:names(root) for root in (CHAIR,CABINET,GBA)}
    ids=[str(o.get('student_pickup_id')) for o in s.objects if o.get('unity_independent_pickup')]
    return result,geo,groups,ids
def delta(a,b):return max(abs(a[i][j]-b[i][j]) for i in range(4) for j in range(4))
def bb(ns):
    gs=[geo[n] for n in ns if n in geo]
    if not gs:return None
    lo=[min(g['min'][i] for g in gs) for i in range(3)]
    hi=[max(g['max'][i] for g in gs) for i in range(3)]
    return {'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}
def crossing(ns):
    hits=[]
    for n in sorted(ns):
        if n not in geo:continue
        a=geo[n]
        for other,b in geo.items():
            if other in ns:continue
            ov=[min(a['max'][i],b['max'][i])-max(a['min'][i],b['min'][i]) for i in range(3)]
            if min(ov)<=SURFACE_TOL:continue
            pairs=a['bvh'].overlap(b['bvh'])
            if pairs:hits.append({'mesh':n,'other':other,'aabbOverlap':ov,'trianglePairCount':len(pairs)})
    return {'pass':not hits,'surfaceIntersections':hits}
def support(ns,exclude,expected):
    b=bb(ns)
    points={tuple(round(float(c),7) for c in v):v for n in ns if n in geo for v in geo[n]['verts'] if abs(v.z-b['min'][2])<TOL}
    points=list(points.values())
    if points:
        centre=sum(points,Vector())/len(points)
        if any(geo[n]['bvh'].ray_cast(centre-Vector((0,0,.01)),Vector((0,0,1)),.02)[0] is not None for n in ns if n in geo):points.insert(0,centre)
    samples=[]
    for p in points:
        found=[]
        for other,g in geo.items():
            if other in exclude:continue
            hit,normal,index,d=g['bvh'].ray_cast(p+Vector((0,0,.01)),Vector((0,0,-1)),1.0)
            if hit is not None:found.append((d,other,hit,normal))
        if found:
            d,other,hit,normal=min(found,key=lambda x:x[0]);gap=p.z-hit.z
            samples.append({'sample':list(p),'surface':other,'gap':gap,'normal':list(normal),
                'pass':expected(other) and -.0002<=gap<=.005 and normal.z>.5})
        else:samples.append({'sample':list(p),'surface':None,'pass':False})
    return {'bounds':b,'samples':samples,'supportedCount':sum(bool(x['pass']) for x in samples),
            'pass':any(x['pass'] for x in samples)}

OUT.mkdir(parents=True,exist_ok=True)
source_sha=sha(SOURCE);before_sha=sha(BEFORE)
old,_,oldgroups,oldids=read(BEFORE)
new,geo,groups,ids=read(SOURCE,True)
assert CHAIR in new and CABINET in new,'New furniture not saved into main source'
assert len(old)==1483 and len(new)==1574,'Unexpected source version/object counts'
protected=set(old)-oldgroups[GBA]-{TRAY};failures=[]
for n in sorted(protected):
    a=old[n];b=new.get(n);why=[]
    if b is None:why=['missing']
    else:
        for k in ('type','parent','meshSHA256','modifiers'):
            if a.get(k)!=b.get(k):why.append(k+' changed')
        if delta(a['matrix'],b['matrix'])>TOL:why.append('world matrix changed')
    if why:failures.append({'name':n,'reasons':why})
added=set(new)-set(old);expected_added=groups[CHAIR]|groups[CABINET]
gba_transform=Matrix(new[GBA]['matrix'])@Matrix(old[GBA]['matrix']).inverted()
gba_changes=[]
for n in sorted(oldgroups[GBA]):
    if n not in new:gba_changes.append({'name':n,'reason':'missing'});continue
    a,b=old[n],new[n]
    if a.get('meshSHA256')!=b.get('meshSHA256') or a['parent']!=b['parent'] or delta(gba_transform@Matrix(a['matrix']),b['matrix'])>TOL:
        gba_changes.append({'name':n,'reason':'Geometry, hierarchy, or rigid translation mismatch'})
gba_pose=Matrix(new[GBA]['matrix'])
pose_ok=(gba_pose.translation-Vector((-4.12,-.36,.501))).length<TOL and max(abs(gba_pose[i][j]-old[GBA]['matrix'][i][j]) for i in range(3) for j in range(3))<TOL
tray_old,tray_new=old[TRAY],new[TRAY]
tray_expected=Matrix(tray_old['matrix']);tray_expected.translation.y=-.90
tray_vertices_old,tray_vertices_new=tray_old['localVertices'],tray_new['localVertices']
tray_max_delta=max((Vector((a[0],a[1]*.46/.68,a[2]))-Vector(b)).length for a,b in zip(tray_vertices_old,tray_vertices_new)) if len(tray_vertices_old)==len(tray_vertices_new) else None
tray_ok=(tray_max_delta is not None and tray_max_delta<TOL and delta(tray_expected,tray_new['matrix'])<TOL
         and tray_old['nonVertexMeshSHA256']==tray_new['nonVertexMeshSHA256']
         and tray_old['parent']==tray_new['parent'] and tray_old['modifiers']==tray_new['modifiers'])
crossings={label:crossing(groups[root]) for label,root in [('chair',CHAIR),('cabinet',CABINET),('game_console',GBA)]}
supports={'game_console':support(groups[GBA],groups[GBA],lambda n:n=='StudentV5_ComputerCabinet_ConsoleShelf'),
          'cabinet_plinth':support({'StudentV5_ComputerCabinet_Plinth'},groups[CABINET],lambda n:n.startswith('Floor_'))}
wheel_names=sorted(n for n in groups[CHAIR] if n.startswith('StudentV5_ComputerChair_DoubleWheel_'))
for n in wheel_names:supports[n]=support({n},groups[CHAIR],lambda x:x.startswith('Floor_'))
gba_bounds=bb(groups[GBA]);chair_bounds=bb(groups[CHAIR]);cabinet_bounds=bb(groups[CABINET])
shelf=geo['StudentV5_ComputerCabinet_ConsoleShelf'];top=geo['StudentV5_ComputerCabinet_Top']
south=geo['StudentV5_ComputerCabinet_Side_South'];north=geo['StudentV5_ComputerCabinet_Side_North'];back=geo['StudentV5_ComputerCabinet_Back']
opening={'min':[back['max'][0],south['max'][1],shelf['max'][2]],'max':[top['max'][0],north['min'][1],top['min'][2]]}
opening['size']=[opening['max'][i]-opening['min'][i] for i in range(3)]
margins={'back':gba_bounds['min'][0]-opening['min'][0],'front':opening['max'][0]-gba_bounds['max'][0],
         'south':gba_bounds['min'][1]-opening['min'][1],'north':opening['max'][1]-gba_bounds['max'][1],
         'below':gba_bounds['min'][2]-opening['min'][2],'above':opening['max'][2]-gba_bounds['max'][2]}
approach=[]
for y in (-.48,-.36,-.24):
    for z in (.54,.60,.66):
        origin=Vector((-3.0,y,z));endx=gba_bounds['max'][0]+.002;hits=[]
        for n,g in geo.items():
            if n in groups[GBA]:continue
            hit,normal,index,d=g['bvh'].ray_cast(origin,Vector((-1,0,0)),origin.x-endx)
            if hit is not None:hits.append({'mesh':n,'point':list(hit),'distance':d})
        approach.append({'origin':list(origin),'endX':endx,'clear':not hits,'hits':hits})
clearances={'chairToCabinetGapX':chair_bounds['min'][0]-cabinet_bounds['max'][0],
            'cabinetToTabletopGapZ':geo['StudentV3_ComputerDesk_Top']['min'][2]-cabinet_bounds['max'][2],
            'cabinetToRearBraceGapX':cabinet_bounds['min'][0]-geo['StudentV3_ComputerDesk_RearBrace']['max'][0],
            'cabinetToShortenedCableTrayGapY':cabinet_bounds['min'][1]-geo[TRAY]['max'][1],
            'cabinetToNorthLegGapY':min(geo[n]['min'][1]-cabinet_bounds['max'][1] for n in geo if n.startswith('StudentV3_ComputerDesk_Leg_') and geo[n]['min'][1]>cabinet_bounds['max'][1]),
            'gbaOpening':opening,'gbaClearance':margins,
            'gbaShelfFrontOverhang':max(0,gba_bounds['max'][0]-shelf['max'][0]),
            'gbaRootCentreInsideShelfFootprint':all(shelf['min'][i]<=gba_pose.translation[i]<=shelf['max'][i] for i in (0,1)),
            'frontApproachSamples':approach,
            'approachScope':'Nine horizontal geometric sight/reach rays to the open bay; Unity camera ray, capsule walking and E pickup require separate runtime QA.'}
checks={'1461ProtectedObjectsUnchanged':len(protected)==1461 and not failures,
        'onlyAuthorizedCableTrayShapeAndPoseChange':tray_ok,
        '91NewObjectsInTwoBranches':len(added)==91 and added==expected_added,
        'sevenPickupIDsUnchanged':len(ids)==7 and sorted(ids)==sorted(oldids),
        'originalGBAGeometryAndRotationPreserved':not gba_changes and pose_ok,
        'localExternalMeshCrossings':all(c['pass'] for c in crossings.values()),
        'tenChairWheelsAndCabinetSupported':len(wheel_names)==10 and all(v['pass'] for k,v in supports.items() if k!='game_console'),
        'gbaSupportedOnConsoleShelf':supports['game_console']['pass'],
        'gbaFitsOpening':min(margins.values())>=-.0002,
        'frontApproachClear':all(v['clear'] for v in approach),
        'sourceUnchanged':sha(SOURCE)==source_sha,'backupUnchanged':sha(BEFORE)==before_sha}
report={'generatedAtUTC':time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime()),'source':str(SOURCE),
    'sourceSHA256':source_sha,'baselineSHA256':before_sha,'coordinateSystem':'Blender X/Y horizontal,Z up; Unity=(X,Z,Y)',
    'objects':{'before':len(old),'after':len(new),'protected':len(protected),'localEvaluatedMeshes':len(geo)},
    'geometryPass':all(checks.values()),'checks':checks,'protectedFailures':failures,'gbaUnexpectedChanges':gba_changes,
    'newUnexpectedObjects':sorted(added-expected_added),'intersections':crossings,'supports':supports,
    'authorizedCableTrayAdjustment':{'localVertexYFactor':.46/.68,'worldCentreY':-.90,
        'maximumLocalVertexDeviationFromExpected':tray_max_delta,'bounds':bb({TRAY})},
    'bounds':{'chair':chair_bounds,'cabinet':cabinet_bounds,'gba':gba_bounds},'clearances':clearances,
    'scope':'Local evaluated BVH surfaces and actual underside supports; global protected raw mesh/UV/material slots/hierarchy/world matrices. No live-editor or source writes.'}
(OUT/'Blender_ComputerCabinetGeometryQA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
summary={k:report[k] for k in ('geometryPass','sourceSHA256','objects','checks','protectedFailures','gbaUnexpectedChanges','intersections','clearances')}
(OUT/'Blender_ComputerCabinetGeometryQA_Summary.txt').write_text(json.dumps(summary,indent=2),encoding='utf-8')
print('COMPUTER_CABINET_QA '+json.dumps(summary),flush=True)
