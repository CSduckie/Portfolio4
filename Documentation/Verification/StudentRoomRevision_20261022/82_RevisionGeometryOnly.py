"""Revision source QA, run only AFTER owner confirms main source integration/save.

Separate background Blender; never saves or exports the source. Requires the new
dumbbell/luggage signatures, so the previous main source cannot produce a false pass.
Support probes use actual bottom contact vertices: two plate ends / four casters.
"""
import bpy, json, hashlib, time
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

OUT=Path('E:/Portfolio4/Documentation/Verification/StudentRoomRevision_20261022')
SOURCE=Path('E:/Portfolio4/ArtSource/SharedRoom/Student/MirrorOfLife_StudentRoom.blend')
EXPECTED={'game_console','lighter','baseball_bat','suitcase','student_weight_1','student_weight_2','student_weight_3'}
before_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
assert Path(bpy.data.filepath).resolve()==SOURCE.resolve(),'Open the saved final main source explicitly'
scene=bpy.context.scene
roots=[o for o in scene.objects if o.get('unity_independent_pickup')]
assert len(roots)==7 and {str(o.get('student_pickup_id','')) for o in roots}==EXPECTED
by_id={str(o['student_pickup_id']):o for o in roots}
for item in ('student_weight_1','student_weight_2','student_weight_3'):
    assert any('Dumbbell' in o.name for o in by_id[item].children_recursive),item+' is not the revision geometry'
assert any('InternationalLuggage' in o.name for o in by_id['suitcase'].children_recursive),'Revision luggage is missing'

# Evaluation-only visibility correction, confined to this disposable process.
scene.frame_set(1)
if 'Complete_Room' in scene.view_layers:bpy.context.window.view_layer=scene.view_layers['Complete_Room']
for obj in scene.objects:
    if obj.type=='MESH':obj.hide_viewport=False;obj.hide_set(False)
bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
geometry={}
for obj in scene.objects:
    if obj.type!='MESH':continue
    ev=obj.evaluated_get(dg);data=ev.to_mesh()
    verts=[ev.matrix_world@v.co for v in data.vertices]
    polygons=[list(p.vertices) for p in data.polygons]
    if verts:
        lo=Vector([min(v[i] for v in verts) for i in range(3)])
        hi=Vector([max(v[i] for v in verts) for i in range(3)])
        geometry[obj.name]={'object':obj,'min':lo,'max':hi,'verts':verts,
            'bvh':BVHTree.FromPolygons(verts,polygons,all_triangles=False,epsilon=.00001)}
    ev.to_mesh_clear()

def branch(root):return [root,*root.children_recursive]
def bounds(objects):
    gs=[geometry[o.name] for o in objects if o.name in geometry]
    if not gs:return None
    lo=[min(g['min'][i] for g in gs) for i in range(3)]
    hi=[max(g['max'][i] for g in gs) for i in range(3)]
    return {'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}
def overlap(a,b):return [min(a['max'][i],b['max'][i])-max(a['min'][i],b['min'][i]) for i in range(3)]
def export_relevant(g):
    # Match 03_export_student_room inclusion. Roof render hide-state is not an exclusion.
    obj=g['object']
    return not obj.get('student_export_exclude') and not obj.name.startswith('Presentation_')
def unique(points):
    found={}
    for p in points:found[tuple(round(float(c),6) for c in p)]=p
    return list(found.values())
def group_contacts(root,item,own,b):
    contacts=unique([v for o in own if o.name in geometry for v in geometry[o.name]['verts']
                     if abs(v.z-b['min'][2])<.00002])
    inv=root.matrix_world.inverted();groups={}
    for p in contacts:
        local=inv@p
        if item.startswith('student_weight_'):key='left_endplate' if local.x<0 else 'right_endplate'
        elif item=='suitcase':key=('left' if local.x<0 else 'right')+'_'+('front' if local.y<0 else 'back')+'_caster'
        else:key='actual_base_contact'
        groups.setdefault(key,[]).append(p)
    return groups
def on_actual_bottom(point,own,bottom):
    # The mean of contact vertices may lie in a cavity. Keep it only when an upward
    # ray verifies the object's own underside at the same bottom plane.
    for o in own:
        if o.name not in geometry:continue
        hit,norm,index,d=geometry[o.name]['bvh'].ray_cast(Vector((point.x,point.y,bottom-.01)),Vector((0,0,1)),.021)
        if hit is not None and abs(hit.z-bottom)<.00005:return True
    return False
def support_at(point,ownnames):
    hits=[];origin=point+Vector((0,0,.01))
    for name,g in geometry.items():
        if name in ownnames or not export_relevant(g):continue
        if not (g['min'].x-.001<=point.x<=g['max'].x+.001 and g['min'].y-.001<=point.y<=g['max'].y+.001):continue
        hit,norm,index,d=g['bvh'].ray_cast(origin,Vector((0,0,-1)),2.0)
        if hit is not None:hits.append((d,name,hit,norm))
    if not hits:return {'sample':list(point),'hit':False,'supportedWithin5mm':False}
    distance,name,hit,norm=min(hits,key=lambda h:h[0]);gap=point.z-hit.z
    return {'sample':list(point),'hit':True,'surface':name,'point':list(hit),'normal':list(norm),
        'bottomGap':gap,'surfaceWithin5mm':-.0005<=gap<=.005,'surfaceNormalFacesUp':norm.z>.5,
        'supportedWithin5mm':-.0005<=gap<=.005 and norm.z>.5}
def support_name_expected(item,name):
    if item.startswith('student_weight_'):return 'GameCabinet' in name or 'Supply' in name
    if item=='lighter':return any(s in name for s in ('Cabinet','Shelf','Bookcase','Bookshelf','Wardrobe','Storage','Archive','LighterTray'))
    if item in ('suitcase','baseball_bat'):return name.startswith('Floor_')
    return 'Desk' in name or 'Study' in name

report={'source':str(SOURCE),'sourceSha256Before':before_hash,'generatedAtUTC':time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime()),
    'scene':scene.name,'objectCount':len(scene.objects),'coordinateSystem':'Blender=(X,Y horizontal,Z up); Unity=(X,Z,Y)',
    'scope':'Evaluated source triangle intersections plus actual bottom-contact support. Unity colliders/reach/gameplay require separate evidence.',
    'revisionGeometryRequired':True,'pickups':[],'furniture':[],'checks':{},'sourceUnchanged':False}
for item,root in sorted(by_id.items()):
    own=branch(root);ownnames={o.name for o in own};b=bounds(own)
    candidates=[];intersections=[]
    for name,g in geometry.items():
        if name in ownnames or not export_relevant(g):continue
        ov=overlap(b,g)
        if min(ov)>.002:
            candidates.append({'other':name,'aabbOverlap':ov})
            pairs=0
            for o in own:
                if o.name not in geometry:continue
                pg=geometry[o.name]
                if min(overlap(pg,g))>.001:pairs+=len(pg['bvh'].overlap(g['bvh']))
            if pairs:intersections.append({'other':name,'triangleIntersections':pairs,'aabbOverlap':ov})
    groups=group_contacts(root,item,own,b)
    expected_count=2 if item.startswith('student_weight_') else 4 if item=='suitcase' else 1
    contact_reports=[]
    for name,pts in sorted(groups.items()):
        centre=sum(pts,Vector())/len(pts)
        # Always use actual mesh contact vertices. Add a centre probe only after proving
        # actual underside exists there: no suitcase-centre or dumbbell-handle void probes.
        probes=list(pts)
        if on_actual_bottom(centre,own,b['min'][2]):probes.insert(0,centre)
        samples=[support_at(p,ownnames) for p in unique(probes)]
        supported=[s for s in samples if s['supportedWithin5mm']]
        contact_reports.append({'group':name,'actualBottomVertexCount':len(pts),'samples':samples,
            'hasSupportWithin5mm':bool(supported),
            'hasExpectedSupport':any(support_name_expected(item,s['surface']) for s in supported)})
    support_ok=len(groups)==expected_count and all(g['hasSupportWithin5mm'] and g['hasExpectedSupport'] for g in contact_reports)
    local_x=root.matrix_world.to_3x3()@Vector((1,0,0));local_x.normalize()
    report['pickups'].append({'itemId':item,'root':root.name,'position':list(root.matrix_world.translation),
        'bounds':b,'rootScale':list(root.scale),'worldLocalXAxis':list(local_x),
        'expectedContactGroupCount':expected_count,'actualContactGroupCount':len(groups),
        'contactGroups':contact_reports,'supportPass':support_ok,'aabbCandidatesOver2mm':candidates,
        'actualSurfaceIntersections':intersections,'surfaceIntersectionPass':len(intersections)==0})

# Check that the lighter is really inside a cabinet's outer envelope, below its top.
# This does not claim that a Unity ray reaches it; a real camera/raycast test is required.
lighter_b=bounds(branch(by_id['lighter']));cabinet_candidates=[]
for o in scene.objects:
    if o.type!='EMPTY' or not any(s in o.name for s in ('Cabinet','Bookshelf','Wardrobe','Storage','Archive')):continue
    b=bounds(branch(o))
    if not b:continue
    inside=all(lighter_b['min'][i]>=b['min'][i]-.001 and lighter_b['max'][i]<=b['max'][i]+.001 for i in range(3))
    if inside and lighter_b['max'][2]<b['max'][2]-.02:
        cabinet_candidates.append({'root':o.name,'bounds':b,'lighterTopBelowCabinetTop':b['max'][2]-lighter_b['max'][2]})
report['checks']['lighterInsideCabinetEnvelope']={'pass':bool(cabinet_candidates),'candidates':cabinet_candidates,
    'unityVisibilityAndReach':'PENDING real standing-position camera ray / E test'}
report['checks']['dumbbellsHorizontalAlongCabinetDepth']={'pass':all(abs(p['worldLocalXAxis'][0])>.99 and abs(p['bounds']['size'][2]-.22)<.002
    for p in report['pickups'] if p['itemId'].startswith('student_weight_'))}
report['checks']['allSevenSupport']=all(p['supportPass'] for p in report['pickups'])
report['checks']['allSevenNoSurfaceIntersections']=all(p['surfaceIntersectionPass'] for p in report['pickups'])
# The aged violin case is a static decoration and must remain beside the bed,
# independent from the seven pickup roots. Test its real lowest shell contact too.
violin=scene.objects.get('StudentV2_Aged_ViolinCase_Root')
assert violin is not None,'Bedside aged violin case is missing'
violin_own=branch(violin);violin_names={o.name for o in violin_own};violin_bounds=bounds(violin_own)
violin_contacts=group_contacts(violin,'violin_case',violin_own,violin_bounds)
violin_samples=[support_at(p,violin_names) for ps in violin_contacts.values() for p in ps]
violin_hits=[];violin_aabb=[]
for name,g in geometry.items():
    if name in violin_names or not export_relevant(g):continue
    ov=overlap(violin_bounds,g)
    if min(ov)>.002:
        violin_aabb.append({'other':name,'aabbOverlap':ov})
        count=0
        for o in violin_own:
            if o.name in geometry and min(overlap(geometry[o.name],g))>.001:
                count+=len(geometry[o.name]['bvh'].overlap(g['bvh']))
        if count:violin_hits.append({'other':name,'triangleIntersections':count,'aabbOverlap':ov})
bed=scene.objects.get('Bed_Main');bed_bounds=bounds(branch(bed)) if bed else None
violin_supported=any(s['supportedWithin5mm'] and s.get('surface','').startswith('Floor_') for s in violin_samples)
report['bedsideViolinCase']={'root':violin.name,'position':list(violin.matrix_world.translation),'bounds':violin_bounds,
    'actualBottomContactSamples':violin_samples,'supportPass':violin_supported,
    'aabbCandidatesOver2mm':violin_aabb,'actualSurfaceIntersections':violin_hits,
    'surfaceIntersectionPass':not violin_hits,'bedBounds':bed_bounds,
    'bedToCaseHorizontalGapX':violin_bounds['min'][0]-bed_bounds['max'][0] if bed_bounds else None,
    'visualDustAppearance':'PENDING Unity screenshot; geometry does not certify visible dust'}
report['checks']['bedsideViolinCaseSupportedAndClear']=violin_supported and not violin_hits
names=['Floor_Substrate','Floor_OakPlanks','Room_Roof_Optional','Bed_Main','Child_GameCabinet_Root',
       'Child_Bookshelf_Root','Child_Wardrobe_Root','StudentV2_Study_Root','StudentV2_Decor_Root','Mirror_Surface']
names+=sorted(o.name for o in scene.objects if o.name.startswith('Wall_'))
for name in names:
    obj=scene.objects.get(name)
    if obj:report['furniture'].append({'name':name,'bounds':bounds(branch(obj)),'position':list(obj.matrix_world.translation),
        'hiddenRenderInSource':obj.hide_render,'studentExportExclude':bool(obj.get('student_export_exclude'))})
report['sourceSha256After']=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
report['sourceUnchanged']=report['sourceSha256After']==before_hash
report['geometryPass']=report['sourceUnchanged'] and report['checks']['allSevenSupport'] and report['checks']['allSevenNoSurfaceIntersections'] and bool(cabinet_candidates) and report['checks']['dumbbellsHorizontalAlongCabinetDepth']['pass'] and report['checks']['bedsideViolinCaseSupportedAndClear']
OUT.mkdir(parents=True,exist_ok=True)
(OUT/'Blender_RevisionGeometryQA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('REVISION_GEOMETRY_QA '+json.dumps({'geometryPass':report['geometryPass'],'sourceUnchanged':report['sourceUnchanged'],
    'sourceSHA256':before_hash,'checks':report['checks'],'pickups':[{'id':p['itemId'],'supportPass':p['supportPass'],
        'groups':p['actualContactGroupCount'],'intersections':p['actualSurfaceIntersections']} for p in report['pickups']]}),flush=True)
