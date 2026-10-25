"""Read-only Unity YAML evidence extraction. Writes only this audit directory."""
from pathlib import Path
import re,json,hashlib
import numpy as np
ROOT=Path('E:/Portfolio4');OUT=Path(__file__).resolve().parent

def field(text,key):
 m=re.search(r'^  '+re.escape(key)+r':\s*(.*)$',text,re.M)
 return m.group(1).strip() if m else None
def inline(value):
 return {k:float(v) for k,v in re.findall(r'(\w+): ([\-+\deE.]+)',value or '')}
def ref(text,key):
 m=re.search(r'fileID: (-?\d+)',field(text,key) or '')
 return int(m[1]) if m else 0
def docs(path):
 text=path.read_text(encoding='utf-8-sig');matches=list(re.finditer(r'^--- !u!(\d+) &(-?\d+)( stripped)?\s*$',text,re.M));result={}
 for i,m in enumerate(matches):
  result[int(m[2])]={'type':int(m[1]),'id':int(m[2]),'line':text.count('\n',0,m.start())+1,'stripped':bool(m[3]),'text':text[m.end():matches[i+1].start() if i+1<len(matches) else len(text)]}
 return result
def modifications(text):
 pattern=r'- target: \{fileID: (-?\d+), guid: ([a-f0-9]+), type: \d+\}\s+propertyPath: ([^\n]+)\s+value:([^\n]*)\s+objectReference: ([^\n]+)'
 return [{'target':int(m[1]),'guid':m[2],'property':m[3].strip(),'value':m[4].strip(),'objectReference':m[5].strip()} for m in re.finditer(pattern,text)]
def trs(d):
 return {k:inline(field(d['text'],'m_Local'+k)) for k in ('Position','Rotation','Scale')}
def matrix(data):
 p=data['Position'];q=data['Rotation'];s=data['Scale']
 if not p or not q or not s:return None
 x,y,z,w=[q[k] for k in 'xyzw'];R=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
 M=np.eye(4);M[:3,:3]=R@np.diag([s[k] for k in 'xyz']);M[:3,3]=[p[k] for k in 'xyz'];return M

guids={}
for p in (ROOT/'Assets/_MirrorOfLife').rglob('*.meta'):
 text=p.read_text(encoding='utf-8-sig',errors='replace');m=re.search(r'^guid: ([a-f0-9]+)',text,re.M)
 if m:guids[m[1]]=str(p.relative_to(ROOT))[:-5].replace('\\','/')

def inspect(path):
 records=docs(path);trans={i:d for i,d in records.items() if d['type'] in (4,224)};gos={i:d for i,d in records.items() if d['type']==1};bygo={ref(d['text'],'m_GameObject'):i for i,d in trans.items() if ref(d['text'],'m_GameObject')}
 def tpath(tid,seen=None):
  if tid==0:return ''
  seen=set() if seen is None else seen
  if tid in seen:return 'CYCLE'
  seen.add(tid);d=trans.get(tid)
  if not d:return '?Transform'+str(tid)
  go=gos.get(ref(d['text'],'m_GameObject'),{});name=field(go.get('text',''),'m_Name') or ('?Stripped'+str(tid))
  parent=ref(d['text'],'m_Father');return (tpath(parent,seen)+'/' if parent else '')+name
 def world(tid):
  if tid==0:return np.eye(4)
  if tid not in trans:return None
  d=trans[tid];m=matrix(trs(d));p=world(ref(d['text'],'m_Father')) if not d['stripped'] else None
  return p@m if p is not None and m is not None else None
 selected=[]
 for gid,g in gos.items():
  name=field(g['text'],'m_Name') or ''
  tid=bygo.get(gid);path_name=tpath(tid) if tid else name
  if not (name.startswith(('_Room3D','_ChildhoodRoom_Model','_StudentRoom_Model','_AdultRoom_Model','PF_AdultRoom_Static','PF_StudentRoom_Static')) or name in ('Floor','Wall_Left','Wall_Right','Wall_Front','Wall_Back','FloorMirror','MirrorFrame','MirrorSurface','Mirror_Surface','BaseRail','Foot_Left','Foot_Right','Enter the mirror') or 'Roof' in name and '_Room3D' in path_name):continue
  components=[]
  for cid,c in records.items():
   if c['type'] not in (1,4,224,1001) and ref(c['text'],'m_GameObject')==gid:
    components.append({'id':cid,'type':c['type'],'line':c['line'],'enabled':field(c['text'],'m_Enabled'),'mesh':field(c['text'],'m_Mesh'),'size':inline(field(c['text'],'m_Size')),'center':inline(field(c['text'],'m_Center'))})
  wm=world(tid) if tid else None
  selected.append({'name':name,'path':path_name,'goID':gid,'transformID':tid,'line':g['line'],'activeSelf':field(g['text'],'m_IsActive'),'localTRS':trs(trans[tid]) if tid else None,'worldMatrix':wm.tolist() if wm is not None else None,'components':components})
 instances=[]
 for iid,d in records.items():
  if d['type']!=1001:continue
  source=field(d['text'],'m_SourcePrefab');m=re.search(r'guid: ([a-f0-9]+)',source or '');guid=m[1] if m else '';asset=guids.get(guid,'UNKNOWN')
  if not any(s in asset for s in ('Rooms/','ChildhoodRoom','StudentRoom','AdultRoom')):continue
  mods=modifications(d['text']);interesting=[m for m in mods if m['property'].startswith(('m_Local','m_Name','m_IsActive','m_Enabled'))]
  parent=ref(d['text'],'m_TransformParent')
  # m_TransformParent is nested one indent deeper.
  if not parent:
   p=re.search(r'm_TransformParent: \{fileID: (-?\d+)\}',d['text']);parent=int(p[1]) if p else 0
  instances.append({'instanceID':iid,'line':d['line'],'sourceGUID':guid,'asset':asset,'parentTransformID':parent,'parentPath':tpath(parent),'modificationCount':len(mods),'transformVisibilityOverrides':interesting})
 return {'file':str(path.relative_to(ROOT)).replace('\\','/'),'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'selectedObjects':selected,'roomPrefabInstances':instances}

if __name__=='__main__':
 scenes=[inspect(ROOT/'Assets/_MirrorOfLife/Scenes/Prototype'/name) for name in ['Level1TestScene.unity','Level02.unity','Level03.unity']]
 prefabs=[]
 for p in ['Assets/_MirrorOfLife/Prefabs/Rooms/Student/PF_StudentRoom_Static.prefab','Assets/_MirrorOfLife/Prefabs/Rooms/Adult/PF_AdultRoom_Static.prefab']:
  prefabs.append(inspect(ROOT/p))
 result={'scope':'Saved scene/prefab text only; no Unity Editor execution','scenes':scenes,'prefabs':prefabs}
 (OUT/'Saved_Scenes_Raw.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf8')
 for s in scenes:
  print('\nSCENE',s['file'])
  for o in s['selectedObjects']:print(o['path'],'GO',o['goID'],'T',o['transformID'],'active',o['activeSelf'],'TRS',o['localTRS'],'components',o['components'])
  for i in s['roomPrefabInstances']:
   if '/Rooms/' in i['asset'] and 'Animated' not in i['asset'] or i['asset'].endswith('Room_Static.fbx'):print('PREFAB',i)
