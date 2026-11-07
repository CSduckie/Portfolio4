"""Owner-invoked helper to build a NEW template copy after reviewing Apply_QA.

Never overwrites the canonical template or an existing output. Writes an exact
backup beside this revision, applies the audited donor module, and saves a new
curtained .blend. The root owner may promote it to the canonical path separately.
"""
import bpy,hashlib,json,runpy,shutil
from pathlib import Path

BASE=Path('E:/Portfolio4/ArtSource/SharedRoom');OUT=BASE/'Curtains_20261029'

def run(output_path=None):
    source=BASE/'Templates/MirrorOfLife_RoomTemplate.blend'
    target=Path(output_path) if output_path else OUT/'MirrorOfLife_RoomTemplate_Curtains.blend'
    if target.resolve()==source.resolve() or target.exists():raise RuntimeError('Use a new output path; canonical source is protected')
    qa=json.loads((OUT/'Apply_QA.json').read_text(encoding='utf-8'))
    digest=hashlib.sha256(source.read_bytes()).hexdigest()
    if qa['status']!='PASS' or digest!=qa['sourceSHA256']['Template']:raise RuntimeError('Template source changed since accepted audit')
    backup=OUT/'Before/MirrorOfLife_RoomTemplate_BeforeCurtains.blend';backup.parent.mkdir(exist_ok=True,parents=True)
    if backup.exists():
        if hashlib.sha256(backup.read_bytes()).hexdigest()!=digest:raise RuntimeError('Existing template backup differs')
    else:shutil.copy2(source,backup)
    bpy.ops.wm.open_mainfile(filepath=str(source))
    result=runpy.run_path(str(OUT/'13_add_curtains.py'))['apply'](bpy.context.scene)
    if result['status']!='APPLIED':raise RuntimeError('Template copy unexpectedly already curtained')
    target.parent.mkdir(exist_ok=True,parents=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(target))
    if hashlib.sha256(source.read_bytes()).hexdigest()!=digest:raise RuntimeError('Canonical source unexpectedly changed')
    report={'status':'NEW_TEMPLATE_COPY_SAVED','canonicalUnchanged':True,'canonicalSource':str(source),
            'canonicalBeforeSHA256':digest,'backup':str(backup),'newCopy':str(target),
            'newCopySHA256':hashlib.sha256(target.read_bytes()).hexdigest(),'apply':result}
    (OUT/'Template_Copy_Build.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    return report
