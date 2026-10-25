"""Freeze a separate template-coordinate delivery after final previews."""
import json,hashlib
from pathlib import Path
ROOT=Path('E:/Portfolio4');BASE=ROOT/'ArtSource/SharedRoom/Adult';OUT=BASE/'DimensionAlignedExport'
QA=ROOT/'Documentation/Verification/AdultDimensionAudit_20261024'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
layout=json.loads((OUT/'Room_Layout.json').read_text(encoding='utf-8'));assert layout['revision']==5
files=sorted(p for p in OUT.rglob('*') if p.is_file());assert len(files)==11
reports=[QA/'Aligned_Source_QA.json',QA/'AlignedExport_QA/Aligned_Export_QA.json',QA/'AlignedExport_QA/Source_Alignment_QA.json',QA/'AlignedExport_QA/Protected_QA.json']
for path in reports:
 r=json.loads(path.read_text(encoding='utf-8'))
 allowed_status={'PASS','PASS_RECORDED_GEOMETRY_AND_CLOSED_POSES_WITH_ANIMATION_EVIDENCE_LIMIT'}
 assert r.get('passed',r.get('issueCount',0)==0) and r.get('status','PASS') in allowed_status and not r.get('issues'),path
 if isinstance(r.get('checks'),list):assert all(c['passed'] for c in r['checks']),path
 if 'inputFilesStable' in r:assert r['inputFilesStable'],path
 for name,expected in r.get('inputSHA256',{}).items():
  p=Path(name)
  if not p.is_absolute():p=(OUT if path.name=='Aligned_Export_QA.json' else ROOT)/p
  assert p.is_file() and sha(p)==expected.upper(),(path,name)
previews=[BASE/'Previews/DimensionAligned'/('Adult_'+n+'.png') for n in ['Overview','Interior','Reading','Bed']]
assert all(p.is_file() for p in previews)
source=[BASE/'MirrorOfLife_AdultOffice.blend',BASE/'DimensionAligned_README.txt',BASE/'HANDOFF.txt',*previews]
evidence=[p for p in QA.rglob('*') if p.is_file() and p.suffix in {'.json','.txt'} and p.name!='Delivery_Freeze.json']
data={'delivery':'AdultRoom_TemplateCoordinates_v5','revision':5,'targetScene':'Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity','unityImported':False,
 'previousVersionFolder':str(BASE/'Revision_BeforeDimensionAudit_20261024'),'independentExportFolder':str(OUT),
 'oldToNewUnityMatrix':layout['coordinateMigration']['oldToNewUnity'],
 'files':{str(p):sha(p) for p in files},'sourceFiles':{str(p):sha(p) for p in source},'verificationFiles':{str(p):sha(p) for p in evidence},
 'protectedPreviousExportsAndNotebookPatchUnchanged':True,'note':'Static and motion exports are already rebased. Unity coordinator migrates original functional roots once, preserving child local TRS, scripts and projection behavior. Do not move the 2D world or apply D twice. New static includes slippers; retire older separate pair.'}
target=QA/'Delivery_Freeze.json';target.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps({'freeze':str(target),'freezeSHA256':sha(target),'sourceSHA256':sha(source[0]),'layoutSHA256':sha(OUT/'Room_Layout.json'),'exportFiles':len(files)},indent=2))
