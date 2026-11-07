from pathlib import Path
import re,json,hashlib
ROOT=Path('E:/Portfolio4')
SOURCE=ROOT/'Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity'
OUT=ROOT/'ArtSource/SharedRoom/Elder/Refinement_20261028/Working/Level04_Saved_Preflight.json'
text=SOURCE.read_text(encoding='utf-8-sig')
blocks={int(m.group(2)):{'classId':int(m.group(1)),'body':m.group(3)} for m in re.finditer(r'^--- !u!(\d+) &(-?\d+)[^\n]*\n(.*?)(?=^--- !u!|\Z)',text,re.M|re.S)}
def get(body,key):
 m=re.search(r'^  '+re.escape(key)+r':\s*(.+)$',body,re.M);return m.group(1) if m else None
def ref(v):return int(re.search(r'fileID:\s*(-?\d+)',v).group(1)) if v else 0
gos={i:{'name':get(d['body'],'m_Name'),'layer':get(d['body'],'m_Layer'),'components':[int(n) for n in re.findall(r'component: \{fileID: (-?\d+)\}',d['body'])]} for i,d in blocks.items() if d['classId']==1}
trans={i:{'go':ref(get(d['body'],'m_GameObject')),'parent':ref(get(d['body'],'m_Father')),'position':get(d['body'],'m_LocalPosition'),'rotation':get(d['body'],'m_LocalRotation'),'scale':get(d['body'],'m_LocalScale')} for i,d in blocks.items() if d['classId'] in (4,224)}
got={t['go']:i for i,t in trans.items()}
def path(i):
 t=trans[i];name=gos.get(t['go'],{}).get('name','<?>');return (path(t['parent'])+'/' if t['parent'] in trans else '')+name
paths={path(i):i for i in trans}
rows=[]
for p,i in paths.items():
 if p.startswith('_Room3D') or p in ('Camera_Room','CM_Room'):
  t=trans[i];g=gos[t['go']];cs=[]
  for c in g['components']:
   d=blocks[c];b=d['body'];cs.append({'id':c,'class':d['classId'],'script':get(b,'m_Script'),'editorClass':get(b,'m_EditorClassIdentifier'),'enabled':get(b,'m_Enabled'),'size':get(b,'m_Size'),'center':get(b,'m_Center'),'mesh':get(b,'m_Mesh'),'homePosition':get(b,'homePosition'),'projectionScale':get(b,'projectionScale'),'worldUnitsPerSourceUnit':get(b,'worldUnitsPerSourceUnit'),'visual':get(b,'visual')})
  rows.append({'path':p,'gameObject':t['go'],'transform':i,'layer':g['layer'],'position':t['position'],'rotation':t['rotation'],'scale':t['scale'],'components':cs})
data={'scene':str(SOURCE),'sha256':hashlib.sha256(SOURCE.read_bytes()).hexdigest(),'rootPaths':[p for p,i in paths.items() if not trans[i]['parent']],'roomObjects':rows,'hasImportedElderModel':any('ElderRoom_Model' in p or 'ElderRoom_Static' in p for p in paths),'note':'Saved-file read only; live editor state may differ.'}
OUT.parent.mkdir(exist_ok=True,parents=True);OUT.write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'sceneSHA256':data['sha256'],'roomObjects':len(rows),'hasImportedElderModel':data['hasImportedElderModel'],'keyRows':[r for r in rows if r['path'] in ['_Room3D/Floor','_Room3D/FloorMirror','_Room3D/FloorMirror/Enter the mirror','_Room3D/Explorer_Room','_Room3D/ElderSupplies/ProjectionBlock_Long','_Room3D/ElderSupplies/ProjectionBlock_Longer','_Room3D/ElderSupplies/BookAnnotations','_Room3D/ElderSupplies/InheritedBat_WalkingSupport']]},ensure_ascii=False))
