"""Apply only the six reviewed transform deltas; no Unity or export writes."""
from pathlib import Path
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder/HomeRevision_20261031/UnityReverseSync_20261031/01_prepare_reverse.py')

def run_apply():
 H={'__name__':'helpers'};exec(compile(P.read_text(encoding='utf-8'),str(P),'exec'),H)
 bpy=H['bpy'];json=H['json'];Matrix=H['Matrix'];OUT=H['OUT'];BASE=H['BASE'];sha=H['sha'];state=H['state'];hierarchy=H['hierarchy'];bounds=H['bounds'];err=H['err'];mat=H['mat']
 s=bpy.context.scene;plan=json.loads((OUT/'Reverse_Plan.json').read_text(encoding='utf-8'));before=json.loads((OUT/'Before_SourceState.json').read_text(encoding='utf-8'))
 assert not s.get('elder_unity_reverse_sync_20261031') and not bpy.data.is_dirty
 assert sha(bpy.data.filepath)==plan['sourceSHA256Before'] and sha(plan['backup'])==plan['sourceSHA256Before']
 assert sha(plan['unitySnapshot'])==plan['snapshotSHA256']
 assert {o.name:state(o) for o in s.objects}==before,'Source changed since plan'
 snap=json.loads(Path(plan['unitySnapshot']).read_text(encoding='utf-8-sig'));byName={r['sourceName']:r for r in snap['objects'] if r.get('sourceName')};byPath={r['path']:r for r in snap['objects']}
 changedRoots=[a['sourceName'] for a in plan['assignments']];allowed=set()
 for n in changedRoots:allowed|={o.name for o in [s.objects[n],*s.objects[n].children_recursive]}
 def material_digest():
  records=[]
  for m in bpy.data.materials:
   nodes=[]
   if m.node_tree:
    for n in m.node_tree.nodes:
     vals=[]
     for v in n.inputs:
      if hasattr(v,'default_value'):
       val=v.default_value
       try:val=list(val)
       except TypeError:pass
       vals.append((v.identifier,str(val)))
     nodes.append((n.name,n.type,vals))
   records.append((m.name,list(m.diffuse_color),m.use_nodes,nodes))
  return H['hashlib'].sha256(json.dumps(records).encode()).hexdigest()
 materials_before=material_digest()
 try:
  # All target matrices were calculated from the same old source before any assignment.
  for a in plan['assignments']:
   o=s.objects[a['sourceName']];o.matrix_world=Matrix(a['targetBlenderWorld']);o.scale=before[o.name]['scale'];bpy.context.view_layer.update()
   assert err(hierarchy(o),Matrix(a['targetBlenderWorld']))<0.00001,o.name
  after={o.name:state(o) for o in s.objects};assert set(after)==set(before)
  worldChanged=[n for n in before if err(Matrix(before[n]['world']),Matrix(after[n]['world']))>1e-6]
  localChanged=[n for n in before if err(Matrix(before[n]['basis']),Matrix(after[n]['basis']))>1e-6]
  assert set(localChanged)==set(changedRoots),localChanged
  assert set(worldChanged)==allowed,(set(worldChanged)^allowed)
  assert all(before[n][k]==after[n][k] for n in before for k in ['geometry','parent','parentInverse','scale','type','hideRender','hideViewport','customProperties'])
  assert materials_before==material_digest()
  assert all(before[n]==after[n] for n in before if n not in allowed)
  checks=[]
  for n,r in byName.items():
   o=s.objects[n]
   if o.type!='MESH':continue
   assert 'boundsMin' in r,n
   b=bounds(o);e=max(abs(b[k][i]-r['boundsMin' if k=='min' else 'boundsMax'][i]) for k in ['min','max'] for i in range(3))
   checks.append({'sourceName':n,'unityPath':r['path'],'blenderWorldBoundsInUnity':b,'unityBounds':{'min':r['boundsMin'],'max':r['boundsMax']},'maxErrorMetres':e})
  assert len(checks)==651
  proxy_checks=[]
  for a in plan['assignments']:
   if not a.get('previewOnly'):continue
   o=s.objects[a['sourceName']];r=byPath[a['unityPath']+'/Body'];b=bounds(o)
   e=max(abs(b[k][i]-r['boundsMin' if k=='min' else 'boundsMax'][i]) for k in ['min','max'] for i in range(3))
   assert o.get('elder_export_exclude') is True
   proxy_checks.append({'sourceName':o.name,'unityPath':a['unityPath'],'blenderWorldBoundsInUnity':b,'unityBounds':{'min':r['boundsMin'],'max':r['boundsMax']},'maxErrorMetres':e,'unityHomePosition':a['unityHomePosition'],'unityPosition':a['unityPosition'],'homePositionStale':True})
  worst=max(r['maxErrorMetres'] for r in checks+proxy_checks)
  assert worst<0.0001,sorted(checks,key=lambda r:r['maxErrorMetres'],reverse=True)[:5]
  (OUT/'After_SourceState.json').write_text(json.dumps(after,indent=2),encoding='utf-8')
  (OUT/'All_StaticMeshBounds.json').write_text(json.dumps(checks,indent=2),encoding='utf-8')
  s['elder_unity_reverse_sync_20261031']=plan['unitySceneSHA256']
  s['elder_unity_reverse_snapshot']=plan['unitySnapshot']
  bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Level04_ElderRoom_Current.blend'))
  report={'passed':True,'completeSource':bpy.data.filepath,'sourceSHA256After':sha(bpy.data.filepath),'backup':plan['backup'],'sourceSHA256Before':plan['sourceSHA256Before'],'snapshotSHA256':plan['snapshotSHA256'],'unitySceneSHA256':plan['unitySceneSHA256'],'objects':len(s.objects),'actualTransformAssignments':changedRoots,'worldChangedObjectNames':worldChanged,'worldChangedObjectCount':len(worldChanged),'unchangedObjectCount':len(before)-len(worldChanged),'allGeometryMaterialsHierarchyScalePreserved':True,'materialDigestBeforeAndAfter':materials_before,'staticMeshesVerified':len(checks),'maximumBoundsErrorMetres':worst,'staticMeshBoundsFile':str(OUT/'All_StaticMeshBounds.json'),'functionalProxyChecks':proxy_checks,'unityAssetsAndExportUntouched':True,'unityHomePositionMismatchRecordedOnly':True}
  (OUT/'Blender_QA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
  print(json.dumps({k:report[k] for k in ['passed','actualTransformAssignments','worldChangedObjectCount','unchangedObjectCount','staticMeshesVerified','maximumBoundsErrorMetres','sourceSHA256After']}))
 except Exception:
  for n in changedRoots:s.objects[n].matrix_basis=Matrix(before[n]['basis'])
  bpy.context.view_layer.update()
  raise
if __name__=='__main__':run_apply()
