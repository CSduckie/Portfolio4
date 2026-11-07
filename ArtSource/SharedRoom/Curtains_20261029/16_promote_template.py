"""Save the audited curtain template, preserving its exact previous version."""
import bpy,json,runpy,hashlib
from pathlib import Path
ROOT=Path(__file__).resolve().parent
r=runpy.run_path(str(ROOT/'15_build_template_copy.py'))['run']()
source=Path(r['canonicalSource']);backup=Path(r['backup'])
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert sha(source)==sha(backup)==r['canonicalBeforeSHA256']
versions=bpy.context.preferences.filepaths.save_version
try:
 bpy.context.preferences.filepaths.save_version=0
 bpy.ops.wm.save_as_mainfile(filepath=str(source))
finally:bpy.context.preferences.filepaths.save_version=versions
r.update(status='CANONICAL_TEMPLATE_UPDATED',canonicalUnchanged=False,canonicalAfterSHA256=sha(source),previousVersionPreserved=sha(backup)==r['canonicalBeforeSHA256'])
(ROOT/'Template_Promotion.json').write_text(json.dumps(r,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:r[k] for k in ['status','canonicalSource','backup','previousVersionPreserved']}))
