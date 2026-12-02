"""File-only scene/prefab inventory. Never imports Library or calls Unity."""
from pathlib import Path
import re, json, hashlib
ROOT=Path('E:/Portfolio4');OUT=Path(__file__).resolve().parent
def field(s,k):
 m=re.search(r'^  '+re.escape(k)+r':[ \t]*(.*)$',s,re.M)
 if not m:return None
 v=m[1].strip()
 if v.startswith('"'):
  try:return json.loads(v)
  except Exception:pass
 return v
def ref(s,k):
 m=re.search(r'fileID: (-?\d+)',field(s,k) or '')
 return int(m[1]) if m else 0
cache={}
def docs(p):
 if p in cache:return cache[p]
 s=p.read_text(encoding='utf-8-sig',errors='replace');ms=list(re.finditer(r'^--- !u!(\d+) &(-?\d+)( stripped)?\s*$',s,re.M));d={}
 for i,m in enumerate(ms):d[int(m[2])]={'type':int(m[1]),'id':int(m[2]),'stripped':bool(m[3]),'text':s[m.end():ms[i+1].start() if i+1<len(ms) else len(s)],'line':s.count('\n',0,m.start())+1}
 cache[p]=d;return d
guids={}
for p in (ROOT/'Assets/_MirrorOfLife').rglob('*.meta'):
 m=re.search(r'^guid: ([a-f0-9]+)',p.read_text(encoding='utf-8-sig',errors='replace'),re.M)
 if m:guids[m[1]]=Path(str(p)[:-5])
scripts={}
side=set()
for guid,p in guids.items():
 if p.suffix=='.cs':
  scripts[guid]=p.stem
  if ': SideInteractable' in p.read_text(encoding='utf-8-sig',errors='replace'):side.add(p.stem)
def klass(d):
 s=field(d['text'],'m_Script') or '';m=re.search(r'guid: ([a-f0-9]+)',s)
 return scripts.get(m[1],'') if m else ''
def modifications(text):
 return [{'id':int(m[1]),'guid':m[2],'key':m[3].strip(),'value':m[4].strip()} for m in re.finditer(r'- target: \{fileID: (-?\d+), guid: ([a-f0-9]+), type: \d+\}\s+propertyPath: ([^\n]+)\s+value:([^\n]*)\s+objectReference:',text)]
KINDS=['Mirror','Move','Rotate','Open','Acquire','Deliver','Cane','Inspect']
def inspect(p,prefix='',ancestor=True,overrides=None,depth=0):
 if depth>5:return [],[]
 ds=docs(p);ts={i:d for i,d in ds.items() if d['type'] in (4,224)};gos={i:d for i,d in ds.items() if d['type']==1};bygo={ref(d['text'],'m_GameObject'):i for i,d in ts.items() if ref(d['text'],'m_GameObject')};ovs=overrides or {};instances={i:d for i,d in ds.items() if d['type']==1001}
 def val(d,k):return ovs.get((d['id'],k),field(d['text'],k))
 def asset(inst):
  m=re.search(r'guid: ([a-f0-9]+)',field(inst['text'],'m_SourcePrefab') or '')
  return guids.get(m[1]) if m else None
 def instance_parent(inst):
  m=re.search(r'm_TransformParent: \{fileID: (-?\d+)\}',inst['text']);return int(m[1]) if m else 0
 def path(tid,seen=None):
  if not tid:return prefix.rstrip('/')
  seen=set() if seen is None else seen
  if tid in seen:return prefix+'/?CYCLE'
  seen.add(tid);d=ts.get(tid)
  if not d:return prefix+'/?Transform'+str(tid)
  if d['stripped']:
   inst=instances.get(ref(d['text'],'m_PrefabInstance'));ap=asset(inst) if inst else None
   if inst and ap and ap.suffix=='.prefab':
    sourceid=ref(d['text'],'m_CorrespondingSourceObject');sd=docs(ap);st=sd.get(sourceid);sg=sd.get(ref(st['text'],'m_GameObject')) if st else None
    n=field(sg['text'],'m_Name') if sg else '?Stripped'+str(tid)
    for mod in modifications(inst['text']):
     if sg and mod['id']==sg['id'] and mod['key']=='m_Name':n=mod['value']
    return path(instance_parent(inst),seen)+'/'+n
   return prefix+'/?Stripped'+str(tid)
  go=gos.get(ref(d['text'],'m_GameObject'));n=val(go,'m_Name') if go else '?GO';return path(ref(d['text'],'m_Father'),seen)+'/'+(n or '?')
 def active(tid):
  if not tid:return ancestor
  t=ts.get(tid)
  if not t or t['stripped']:return None
  go=gos.get(ref(t['text'],'m_GameObject'))
  if go and val(go,'m_IsActive')=='0':return False
  return active(ref(t['text'],'m_Father'))
 components={}
 for d in ds.values():
  if d['type']==114:components.setdefault(ref(d['text'],'m_GameObject'),[]).append(klass(d))
 rows=[];prefabs=[]
 for d in ds.values():
  if d['type']!=114:continue
  k=klass(d)
  if k!='LabInteractable' and k not in side:continue
  gid=ref(d['text'],'m_GameObject');tid=bygo.get(gid);kind=val(d,'kind');kind=KINDS[int(kind)] if kind and kind.isdigit() and int(kind)<len(KINDS) else None
  row={'path':path(tid) if tid else prefix+'/?GameObject'+str(gid),'component':k,'componentId':d['id'],'gameObjectId':gid,'sourceFile':str(p.relative_to(ROOT)).replace('\\','/'),'sourceLine':d['line'],'activeInHierarchy':active(tid) if tid else None,'componentEnabled':val(d,'m_Enabled')!='0','kind':kind,'itemId':val(d,'itemId') or None,'displayName':val(d,'displayName'),'ageMask':val(d,'ageMask'),'components':components.get(gid,[]),'visualReference':val(d,'visual'),'requiredItemId':val(d,'requiredItemId'),'nextSceneName':val(d,'nextSceneName')}
  rows.append(row)
 for inst in instances.values():
  ap=asset(inst)
  if not ap or ap.suffix!='.prefab':continue
  parent=instance_parent(inst);ps=path(parent);ac=active(parent);mods=modifications(inst['text']);ov={(m['id'],m['key']):m['value'] for m in mods}
  rs,prs=inspect(ap,ps,ac,ov,depth+1)
  for r in rs:r['scenePrefabInstanceId']=inst['id']
  rows+=rs;prefabs+=prs
  if rs:prefabs.append({'asset':str(ap.relative_to(ROOT)).replace('\\','/'),'parent':ps,'instanceId':inst['id']})
 return rows,prefabs

scenes=[]
for i in range(1,5):
 for family,name in [('WallProjection',f'Scenes/Tests/Level{i}WallProjectionTestScene.unity'),('Prototype','Scenes/Prototype/'+(['Level1TestScene','Level02','Level03','Level04'][i-1])+'.unity')]:
  p=ROOT/'Assets/_MirrorOfLife'/name;rows,prefabs=inspect(p)
  scenes.append({'level':i,'family':family,'scene':str(p.relative_to(ROOT)).replace('\\','/'),'sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'interactions':rows,'interactionPrefabs':prefabs})
result={'scope':'Saved scene/prefab text; live state and nested FBX leaves must be confirmed by coordinator. No Library traversal.','sceneFamilyRecommendation':'Prefer WallProjection chain currently opened and linked 1->2->3->4; Prototype still enabled in BuildSettings.','inventoryCatalogRule':'student_weight_1/2/3 share type student_weight and icon student_weight_1; all other IDs retain their identities.','scenes':scenes}
(OUT/'Inventory_ReadAudit.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
for s in scenes:
 print('\n'+s['family']+' Level'+str(s['level']))
 for r in s['interactions']:
  if r['component']=='LabInteractable' and (r['itemId'] or r['kind'] in ('Move','Rotate')):print(json.dumps({k:r[k] for k in ('path','activeInHierarchy','kind','itemId','displayName','ageMask')},ensure_ascii=False))
 print('otherInteractions',len([r for r in s['interactions'] if not r['itemId']]))
