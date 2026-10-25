"""Independent background QA; source/backup read-only, in-memory animation sampling.
Reuse only definitions from the previous reviewed local geometry helper; its main
routine is never executed. Do not call against an unsaved/live scene.
"""
import ast
from pathlib import Path
helper=Path('E:/Portfolio4/Documentation/Verification/StudentComputerCabinet_20261022/SourceQA/84_ComputerCabinetGeometry.py')
tree=ast.parse(helper.read_text(encoding='utf-8'))
definitions=[]
for node in tree.body:
    if isinstance(node,ast.Expr) and isinstance(node.value,ast.Call) and isinstance(node.value.func,ast.Attribute) and node.value.func.attr=='mkdir':break
    definitions.append(node)
exec(compile(ast.Module(body=definitions,type_ignores=[]),str(helper),'exec'),globals())
OUT=BASE/'Documentation/Verification/StudentComputerDrawer_20261022/SourceQA'
BEFORE=OUT.parent/'Before/MirrorOfLife_StudentRoom.blend'
DRAWERS=['StudentV6_Drawer_Lower','StudentV6_Drawer_Upper']
REPARENTED={'StudentV5_ComputerCabinet_'+n for i in range(2) for n in ('DrawerFront_%d'%i,'Pull_%d'%i,'PullMount_%d_0'%i,'PullMount_%d_1'%i)}
STATIC_RAILS={root+'_StaticRail_'+side for root in DRAWERS for side in ('North','South')}
NEW_ACTIONS={'StudentComputer_Drawer_'+label+'_'+kind for label in ('Lower','Upper') for kind in ('Open','Close')}

def action_curves(action):
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:yield from bag.fcurves
def action_snapshot():
    return {a.name:[{'path':f.data_path,'index':f.array_index,'keys':[[float(k.co.x),float(k.co.y),k.interpolation] for k in f.keyframe_points]} for f in action_curves(a)] for a in bpy.data.actions}
def sampled_geometry():
    dg=bpy.context.evaluated_depsgraph_get();out={}
    for o in bpy.context.scene.objects:
        if o.type!='MESH' or o.get('student_export_exclude') or o.name.startswith('Presentation_'):continue
        corners=[o.matrix_world@Vector(p) for p in o.bound_box]
        lo=[min(p[i] for p in corners) for i in range(3)];hi=[max(p[i] for p in corners) for i in range(3)]
        if not all(hi[i]>=(-4.9,-1.8,-.05)[i] and lo[i]<=(-2.9,.15,1.65)[i] for i in range(3)):continue
        ev=o.evaluated_get(dg);mesh=ev.to_mesh();vs=[ev.matrix_world@v.co for v in mesh.vertices]
        if vs:out[o.name]={'verts':vs,'min':[min(p[i] for p in vs) for i in range(3)],'max':[max(p[i] for p in vs) for i in range(3)],'bvh':BVHTree.FromPolygons(vs,[list(p.vertices) for p in mesh.polygons],epsilon=.000001)}
        ev.to_mesh_clear()
    return out

OUT.mkdir(parents=True,exist_ok=True)
source_sha=sha(SOURCE);before_sha=sha(BEFORE)
old,_,oldgroups,oldids=read(BEFORE);old_actions=action_snapshot()
new,geo,groups,ids=read(SOURCE,True);new_actions=action_snapshot()
assert len(old)==1574 and len(new)==1592,'Wrong source version'
drawer_sets={root:names(root) for root in DRAWERS}
assert all(len(v)==11 for v in drawer_sets.values()),'Each independent drawer must contain root plus ten meshes'
protected=set(old)-oldgroups[GBA]-REPARENTED;failures=[]
for n in sorted(protected):
    a,b=old[n],new.get(n);why=[]
    if b is None:why=['missing']
    else:
        for keyname in ('type','parent','meshSHA256','modifiers'):
            if a.get(keyname)!=b.get(keyname):why.append(keyname+' changed')
        if delta(a['matrix'],b['matrix'])>TOL:why.append('world matrix changed')
    if why:failures.append({'name':n,'reasons':why})
reparent_failures=[]
for n in sorted(REPARENTED):
    a,b=old[n],new[n]
    if a.get('meshSHA256')!=b.get('meshSHA256') or delta(a['matrix'],b['matrix'])>TOL or b['parent'] not in DRAWERS:reparent_failures.append(n)
gba_transform=Matrix(new[GBA]['matrix'])@Matrix(old[GBA]['matrix']).inverted();gba_failures=[]
for n in sorted(oldgroups[GBA]):
    a,b=old[n],new[n]
    if a.get('meshSHA256')!=b.get('meshSHA256') or a['parent']!=b['parent'] or delta(gba_transform@Matrix(a['matrix']),b['matrix'])>TOL:gba_failures.append(n)
expected_new=(set().union(*drawer_sets.values())|STATIC_RAILS)-REPARENTED
actual_new=set(new)-set(old)
actions_ok=set(new_actions)-set(old_actions)==NEW_ACTIONS and all(new_actions.get(n)==v for n,v in old_actions.items())
closed_geo=geo
gba_support=support(groups[GBA],groups[GBA],lambda n:n=='StudentV5_ComputerCabinet_ConsoleShelf')
gba_crossing=crossing(groups[GBA]);gba_bounds=bb(groups[GBA]);shelf=geo['StudentV5_ComputerCabinet_ConsoleShelf']
gba_fits_shelf=all(gba_bounds['min'][i]>=shelf['min'][i]-.00002 and gba_bounds['max'][i]<=shelf['max'][i]+.00002 for i in (0,1))
gba_flat=abs(gba_bounds['size'][2]-.0608156)<.00002 and abs(gba_bounds['min'][2]-.500)<.00002
samples=[];action_checks=[]
scene=bpy.context.scene
for kind in ('Open','Close'):
    for rootname in DRAWERS:
        root=bpy.data.objects[rootname];aname='StudentComputer_'+rootname.replace('StudentV6_','')+'_'+kind
        action=bpy.data.actions[aname];root.animation_data.action=action
        root.animation_data.action_slot=next(iter(action.slots))
        fs=list(action_curves(action))
        action_checks.append({'name':aname,'oneXLocationCurve':len(fs)==1 and fs[0].data_path=='location' and fs[0].array_index==0,
            'keyCount':sum(len(f.keyframe_points) for f in fs),'durationSeconds':15/(scene.render.fps/scene.render.fps_base)})
    for frame in range(1,17):
        scene.frame_set(frame);bpy.context.view_layer.update();geo=sampled_geometry()
        item={'action':kind,'frame':frame,'drawers':{}}
        for rootname in DRAWERS:
            t=(frame-1)/15;smooth=t*t*(3-2*t);expected_x=-4.091+.32*(smooth if kind=='Open' else 1-smooth)
            actual_x=bpy.data.objects[rootname].matrix_world.translation.x
            c=crossing(drawer_sets[rootname]);item['drawers'][rootname]={'bounds':bb(drawer_sets[rootname]),'actualX':actual_x,'expectedX':expected_x,'posePass':abs(actual_x-expected_x)<TOL,'externalCrossings':c}
        samples.append(item)
# Final in-memory pose is restored only for readable final measurements, not saved.
for rootname in DRAWERS:
    root=bpy.data.objects[rootname];action=bpy.data.actions['StudentComputer_'+rootname.replace('StudentV6_','')+'_Open'];root.animation_data.action=action;root.animation_data.action_slot=next(iter(action.slots))
scene.frame_set(1);bpy.context.view_layer.update();geo=closed_geo
crossing_failures=[{'action':s['action'],'frame':s['frame'],'root':root,'hits':r['externalCrossings']['surfaceIntersections']} for s in samples for root,r in s['drawers'].items() if not r['externalCrossings']['pass']]
checks={'1545ProtectedObjectsUnchanged':len(protected)==1545 and not failures,'8OldFrontHandleMeshesReparentedWithoutPoseOrGeometryChange':not reparent_failures,
    '18NewObjectsOnlyDrawersAndRails':len(actual_new)==18 and actual_new==expected_new,
    'sevenPickupIDsPreserved':len(ids)==7 and sorted(ids)==sorted(oldids),'originalGBAOnlyRigidPoseChanged':not gba_failures,
    'gbaFlatSupportedAndFullyOnShelf':gba_flat and gba_fits_shelf and gba_support['pass'] and gba_crossing['pass'],
    'fourSeparateNewActionsOldActionsPreserved':actions_ok,'newActionsOnlyX16Keys625ms':all(a['oneXLocationCurve'] and a['keyCount']==16 and abs(a['durationSeconds']-.625)<1e-6 for a in action_checks),
    'all32SampledPosesCorrect':all(r['posePass'] for s in samples for r in s['drawers'].values()),
    'noExternalIntersectionsClosedOpenIntermediate':not crossing_failures,'sourceUnchanged':sha(SOURCE)==source_sha,'backupUnchanged':sha(BEFORE)==before_sha}
report={'geometryPass':all(checks.values()),'generatedAtUTC':time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime()),'sourceSHA256':source_sha,'baselineSHA256':before_sha,
    'checks':checks,'protectedFailures':failures,'reparentedFailures':reparent_failures,'gbaUnexpectedChanges':gba_failures,'gbaBounds':gba_bounds,'gbaSupport':gba_support,'gbaExternalCrossings':gba_crossing,
    'actionChecks':action_checks,'sampleCount':len(samples),'samples':samples,'externalCrossingFailures':crossing_failures,
    'scope':'Saved source read-only; 16 integer frames of each Open/Close action, both drawers evaluated independently against external geometry. Intended internal drawer wall/front/bottom joints excluded. Runtime E/Animator behavior needs separate Unity QA.'}
(OUT/'Blender_DrawerGeometryQA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
compact={k:report[k] for k in ('geometryPass','sourceSHA256','checks','protectedFailures','gbaBounds','actionChecks','sampleCount','externalCrossingFailures')}
(OUT/'Blender_DrawerGeometryQA_Summary.txt').write_text(json.dumps(compact,indent=2),encoding='utf-8')
print('DRAWER_GEOMETRY_QA '+json.dumps(compact),flush=True)
