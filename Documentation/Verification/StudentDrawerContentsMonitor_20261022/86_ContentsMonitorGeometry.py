"""Read-only saved-source QA in independent background Blender.
Sampling changes only disposable in-memory animation state; never saves a .blend.
"""
import ast
from pathlib import Path
helper=Path('E:/Portfolio4/Documentation/Verification/StudentComputerCabinet_20261022/SourceQA/84_ComputerCabinetGeometry.py')
tree=ast.parse(helper.read_text(encoding='utf-8'));definitions=[]
for node in tree.body:
    if isinstance(node,ast.Expr) and isinstance(node.value,ast.Call) and isinstance(node.value.func,ast.Attribute) and node.value.func.attr=='mkdir':break
    definitions.append(node)
exec(compile(ast.Module(body=definitions,type_ignores=[]),str(helper),'exec'),globals())
previous=Path('E:/Portfolio4/Documentation/Verification/StudentComputerDrawer_20261022/85_DrawerGeometry.py')
functions=[n for n in ast.parse(previous.read_text(encoding='utf-8')).body if isinstance(n,ast.FunctionDef) and n.name in ('sampled_geometry','action_curves','action_snapshot')]
exec(compile(ast.Module(body=functions,type_ignores=[]),str(previous),'exec'),globals())
OUT=BASE/'Documentation/Verification/StudentDrawerContentsMonitor_20261022/SourceQA'
BEFORE=OUT.parent/'Before/MirrorOfLife_StudentRoom.blend'
DRAWERS=['StudentV6_Drawer_Lower','StudentV6_Drawer_Upper']
SCREEN='StudentV7_Monitor_MirrorFeed'
REMOVED={'StudentV2_Screen_'+n for n in ('MountainBack','Platform','Player','PixelCloud_0','PixelCloud_1','PixelCloud_2','Paused','Continue','Save')}
def source_collider_tags():
    return {o.name:str(o.get('unity_collider','none')) for root in DRAWERS for o in bpy.data.objects[root].children_recursive}
def direct_bounds(obj):
    pts=[obj.matrix_world@v.co for v in obj.data.vertices]
    lo=[min(p[i] for p in pts) for i in range(3)];hi=[max(p[i] for p in pts) for i in range(3)]
    return {'min':lo,'max':hi,'size':[hi[i]-lo[i] for i in range(3)]}

OUT.mkdir(parents=True,exist_ok=True)
source_sha=sha(SOURCE);before_sha=sha(BEFORE)
old,_,_,old_ids=read(BEFORE);old_actions=action_snapshot();old_tags=source_collider_tags()
new,geo,_,ids=read(SOURCE,True);new_actions=action_snapshot();new_tags=source_collider_tags()
assert len(old)==1592 and len(new)==1598,'Unexpected source revision'
accessories={o.name for o in bpy.context.scene.objects if o.get('student_drawer_content')}
assert len(accessories)==14 and SCREEN in new,'Missing reviewed contents/screen'
protected=set(old)-REMOVED;failures=[]
for n in sorted(protected):
    a,b=old[n],new.get(n);why=[]
    if b is None:why=['missing']
    else:
        for keyname in ('type','parent','meshSHA256','modifiers'):
            if a.get(keyname)!=b.get(keyname):why.append(keyname+' changed')
        if delta(a['matrix'],b['matrix'])>TOL:why.append('world matrix changed')
    if why:failures.append({'name':n,'reasons':why})
added=set(new)-set(old)
groups={root:{n for n in accessories if bpy.data.objects[n].parent.name==root} for root in DRAWERS}
closed_geo=geo;closed_verts={n:[v.copy() for v in geo[n]['verts']] for n in accessories}
closed_root_x={root:bpy.data.objects[root].matrix_world.translation.x for root in DRAWERS}
accessory_reports=[]
for rootname in DRAWERS:
    root=bpy.data.objects[rootname];inv=root.matrix_world.inverted()
    body={n.split('_')[-1]:n for n in []}
    panel_names=[rootname+'_Back',rootname+'_Bottom',rootname+'_Side_North',rootname+'_Side_South']
    panel_local={}
    for n in panel_names:
        pts=[inv@p for p in geo[n]['verts']]
        panel_local[n]={'min':[min(p[i] for p in pts) for i in range(3)],'max':[max(p[i] for p in pts) for i in range(3)]}
    front_name='StudentV5_ComputerCabinet_DrawerFront_'+('0' if rootname.endswith('Lower') else '1')
    front_points=[inv@p for p in geo[front_name]['verts']]
    inside={'min':[panel_local[rootname+'_Back']['max'][0],panel_local[rootname+'_Side_South']['max'][1],panel_local[rootname+'_Bottom']['max'][2]],
            'max':[min(p.x for p in front_points),panel_local[rootname+'_Side_North']['min'][1],min(panel_local[rootname+'_Side_North']['max'][2],panel_local[rootname+'_Side_South']['max'][2])]}
    for name in sorted(groups[rootname]):
        o=bpy.data.objects[name];pts=[inv@v for v in geo[name]['verts']]
        lo=[min(p[i] for p in pts) for i in range(3)];hi=[max(p[i] for p in pts) for i in range(3)]
        fits=all(lo[i]>=inside['min'][i]-.00002 and hi[i]<=inside['max'][i]+.00002 for i in range(3))
        support_result=support({name},{name},lambda n:n==rootname+'_Bottom')
        accessory_reports.append({'name':name,'parent':rootname,'localBounds':{'min':lo,'max':hi},'interior':inside,
            'insideDrawer':fits,'collider':str(o.get('unity_collider','none')),'support':support_result,
            'externalMeshCrossingsClosed':crossing({name})})
screen=bpy.data.objects[SCREEN];screen_bounds=direct_bounds(screen)
normal_matrix=screen.matrix_world.to_3x3().inverted().transposed()
normals=[list((normal_matrix@p.normal).normalized()) for p in screen.data.polygons]
uv_layer=screen.data.uv_layers.active
uv_records=[{'worldVertex':list(screen.matrix_world@screen.data.vertices[loop.vertex_index].co),'uv':list(uv_layer.data[loop.index].uv)} for loop in screen.data.loops] if uv_layer else []
expected_uv={(0.0,0.0),(1.0,0.0),(1.0,1.0),(0.0,1.0)}
uv_ok=len(uv_records)==4 and {tuple(x['uv']) for x in uv_records}==expected_uv
uv_direction_ok=uv_ok and all(abs(x['worldVertex'][1]-(screen_bounds['min'][1]+x['uv'][0]*screen_bounds['size'][1]))<TOL and abs(x['worldVertex'][2]-(screen_bounds['min'][2]+x['uv'][1]*screen_bounds['size'][2]))<TOL for x in uv_records)
screen_ok=abs(screen_bounds['size'][1]-.7975)<TOL and abs(screen_bounds['size'][2]-.435)<TOL and screen_bounds['size'][0]<TOL and len(normals)==1 and Vector(normals[0]).dot(Vector((1,0,0)))>.99999 and uv_direction_ok and screen.get('unity_collider')=='none'
mirror=bpy.context.scene.objects.get('Mirror_Surface');mirror_bounds=direct_bounds(mirror) if mirror and mirror.type=='MESH' else None
screen_report={'bounds':screen_bounds,'worldNormals':normals,'uvRecords':uv_records,'uvRangeAndOrientationPass':uv_direction_ok,
    'widthHeightRatio':screen_bounds['size'][1]/screen_bounds['size'][2],'mirrorSurfaceBoundsForReference':mirror_bounds,
    'mirrorGeometryWidthHeightRatio':mirror_bounds['size'][1]/mirror_bounds['size'][2] if mirror_bounds else None,
    'aspectScope':'Physical screen dimensions are checked against the approved 0.7975 x 0.435 m; Unity render-texture aspect/UV binding is separate evidence.'}
samples=[];scene=bpy.context.scene
for kind in ('Open','Close'):
    for rootname in DRAWERS:
        root=bpy.data.objects[rootname];action=bpy.data.actions['StudentComputer_'+rootname.replace('StudentV6_','')+'_'+kind]
        root.animation_data.action=action;root.animation_data.action_slot=next(iter(action.slots))
    for frame in range(1,17):
        scene.frame_set(frame);bpy.context.view_layer.update();geo=sampled_geometry();one={'action':kind,'frame':frame,'accessories':[]}
        for rootname in DRAWERS:
            offset=bpy.data.objects[rootname].matrix_world.translation.x-closed_root_x[rootname]
            for name in sorted(groups[rootname]):
                max_deviation=max((v-(v0+Vector((offset,0,0)))).length for v,v0 in zip(geo[name]['verts'],closed_verts[name]))
                one['accessories'].append({'name':name,'rootTravelX':offset,'maximumVertexDeviationFromRigidFollow':max_deviation,'followPass':max_deviation<TOL,'externalMeshCrossings':crossing({name})})
        samples.append(one)
crossing_failures=[{'action':s['action'],'frame':s['frame'],'accessory':a['name'],'hits':a['externalMeshCrossings']['surfaceIntersections']} for s in samples for a in s['accessories'] if not a['externalMeshCrossings']['pass']]
tag_pass=all(new_tags.get(n)==v for n,v in old_tags.items()) and all(new_tags.get(n)=='none' for n in accessories)
collider_counts={root:sum(str(o.get('unity_collider','none'))=='mesh' for o in bpy.data.objects[root].children_recursive) for root in DRAWERS}
checks={'1583OldObjectsUnchanged':len(protected)==1583 and not failures,'exactNineFakeScreenNodesRemoved':set(old)-set(new)==REMOVED,
    'exact14AccessoriesPlusOneScreenAdded':added==accessories|{SCREEN},'sevenAccessoriesPerDrawerDirectParent':all(len(v)==7 for v in groups.values()) and set().union(*groups.values())==accessories,
    'oldActionsUnchanged':old_actions==new_actions,'sevenPickupIDsUnchanged':sorted(old_ids)==sorted(ids),
    'decorColliderNoneFiveOriginalPanelCollidersPerDrawer':tag_pass and all(n==5 for n in collider_counts.values()),
    'allAccessoriesInsideActualBoxInterior':all(a['insideDrawer'] for a in accessory_reports),
    'allAccessoriesSupportedByOwnDrawerBottom':all(a['support']['pass'] for a in accessory_reports),
    'allAccessoriesFollowRootAt32SampledPoses':all(a['followPass'] for s in samples for a in s['accessories']),
    'noAccessoryIntersectionsWithOtherPropsOrDrawerOrCabinet':not crossing_failures,
    'screenDimensionsNormalAndUVCorrect':screen_ok,'sourceUnchanged':sha(SOURCE)==source_sha,'backupUnchanged':sha(BEFORE)==before_sha}
report={'geometryPass':all(checks.values()),'generatedAtUTC':time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime()),'sourceSHA256':source_sha,'baselineSHA256':before_sha,
    'checks':checks,'protectedFailures':failures,'screen':screen_report,'accessories':accessory_reports,'colliderCounts':collider_counts,'samples':samples,'externalCrossingFailures':crossing_failures,
    'scope':'Independent saved-source QA; every accessory is one combined mesh, so designed overlap within that mesh is excluded. Other accessories, own drawer panels, fixed cabinet and nearby furniture remain tested. 16 frames of Open and 16 Close, 448 accessory samples. No source/Unity/Assets writes.'}
(OUT/'Blender_ContentsMonitorGeometryQA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
compact={k:report[k] for k in ('geometryPass','sourceSHA256','checks','protectedFailures','screen','colliderCounts','externalCrossingFailures')}
(OUT/'Blender_ContentsMonitorGeometryQA_Summary.txt').write_text(json.dumps(compact,indent=2),encoding='utf-8')
print('CONTENTS_MONITOR_QA '+json.dumps(compact),flush=True)
