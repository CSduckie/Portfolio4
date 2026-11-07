"""Build the requested v10 follow-up, preserving the complete frozen v9 delivery."""
import bpy, json, hashlib, shutil
from pathlib import Path

ROOT=Path(__file__).resolve().parent
OLD=ROOT.parent/'OfficeRevision_20261028'
SOURCE=ROOT/'MirrorOfLife_Adult_OfficeFollowup.blend'

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def module(p):
    ns={'__name__':'followup_module','__file__':str(p)}
    exec(compile(p.read_text(encoding='utf-8'),str(p),'exec'),ns)
    return ns

assert not SOURCE.exists(),'Preserve the completed follow-up source.'
assert Path(bpy.data.filepath).resolve()==(OLD/'MirrorOfLife_Adult_OfficeRevision.blend').resolve()
frozen={str(p):sha(p) for p in [OLD/'MirrorOfLife_Adult_OfficeRevision.blend',*list((OLD/'UnityExport').rglob('*'))] if p.is_file()}
(ROOT/'QA').mkdir(exist_ok=True)
(ROOT/'Working').mkdir(exist_ok=True)
for name in ['Before.json','Living_Changes.json']:
    shutil.copy2(OLD/'QA'/name,ROOT/'QA'/name)
shutil.copytree(OLD/'Textures',ROOT/'Textures',dirs_exist_ok=True)
scene=bpy.context.scene
module(OLD/'06_followup_layout.py')['apply'](scene)
module(OLD/'Working/07_more_papers.py')['apply'](scene)
scene['adult_room_version']=10
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
code=(OLD/'05_export_revision.py').read_text(encoding='utf-8')
code=code.replace("'revision': 9","'revision': 10").replace('adult-office-living-20261028','adult-office-followup-20261028')
ns={'__name__':'followup_export','__file__':str(OLD/'05_export_revision.py')}
exec(compile(code,'followup_export','exec'),ns)
ns.update(ROOT=ROOT,OUT=ROOT/'UnityExport',SOURCE=SOURCE)
report=ns['run']()
assert all(sha(Path(p))==h for p,h in frozen.items()),'Frozen v9 changed'
(ROOT/'QA/V9_Frozen.json').write_text(json.dumps({'passed':True,'files':frozen},indent=2),encoding='utf-8')
print(json.dumps({'status':'PASS','revision':10,'staticNodes':report['staticNodes'],'staticMeshes':report['staticMeshes'],'source':str(SOURCE)}))
