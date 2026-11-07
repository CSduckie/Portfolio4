import bpy,runpy,json
from pathlib import Path
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/OfficeRevision_20261028')
ns=runpy.run_path(str(P/'02_desks_revision.py'));report=ns['apply'](bpy.context.scene)
assert ns['apply'](bpy.context.scene)==report
bpy.ops.wm.save_as_mainfile(filepath=str(P/'Working/Desks_Only_Test.blend'))
print('DESK_MODULE_OK',len(report['addedObjects']))
