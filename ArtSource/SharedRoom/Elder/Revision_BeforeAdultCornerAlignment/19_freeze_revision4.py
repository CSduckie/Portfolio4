"""Freeze the computer-corner revision after final preview and independent QA."""
import hashlib,json
from pathlib import Path
ROOT=Path('E:/Portfolio4');BASE=ROOT/'ArtSource/SharedRoom/Elder'
QA=ROOT/'Documentation/Verification/ElderRoom_20261024/Revision4'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
layout=json.loads((BASE/'UnityExport/Room_Layout.json').read_text(encoding='utf-8'))
assert layout['revision']==4
for name in ['Template_QA.json','Geometry_QA.json','Export_QA.json','Functional_Manifest_QA.json']:
 data=json.loads((QA/name).read_text(encoding='utf-8'))
 assert data.get('passed',data.get('issueCount')==0),name
 if isinstance(data.get('checks'),list):assert all(c['passed'] for c in data['checks']),name
files=sorted(p for p in (BASE/'UnityExport').rglob('*') if p.is_file());assert len(files)==8
audit=json.loads((QA/'Export_QA.json').read_text(encoding='utf-8'))
assert audit['inputFilesStable']
for relative,expected in audit['inputSHA256'].items():assert sha(BASE/'UnityExport'/relative)==expected.upper(),relative
previews=[BASE/'Previews'/('Elder_'+name+'.png') for name in ['ComputerDesk','Interior','Overview','Reading','Wheelchair','Desk','Clues']]
assert all(p.exists() for p in previews)
source=[BASE/'MirrorOfLife_ElderRoom.blend',BASE/'HANDOFF.txt',*previews]
checks=sorted(p for p in QA.glob('*.json') if p.name!='Delivery_Freeze.json')
data={'delivery':'ElderRoom_Template_v4','revision':4,'targetScene':'Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity',
 'previousVersionFolder':str(BASE/'Revision_BeforeComputerDesk'),
 'exportFileCount':len(files),'files':{str(p):sha(p) for p in files},'sourceFiles':{str(p):sha(p) for p in source},
 'verificationFiles':{str(p):sha(p) for p in checks},'unityImported':False,
 'note':'Additional computer desk at user-indicated blank wall. All prior furniture and functional contracts retained. Coordinator owns Unity integration.'}
serialized=json.dumps(data,ensure_ascii=False,indent=2)+'\n'
for path in [QA/'Delivery_Freeze.json',QA.parent/'Delivery_Freeze.json']:path.write_text(serialized,encoding='utf-8')
print(json.dumps({'freeze':str(QA/'Delivery_Freeze.json'),'sha256':sha(QA/'Delivery_Freeze.json'),'exports':len(files),'sourceSHA256':sha(source[0]),'layoutSHA256':sha(BASE/'UnityExport/Room_Layout.json')},indent=2))
