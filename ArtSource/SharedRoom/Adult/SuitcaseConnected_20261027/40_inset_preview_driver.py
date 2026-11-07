from pathlib import Path
root=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/SuitcaseConnected_20261027')
for script in ['38_inset_hinge.py','39_motion_geometry_qa.py','37_preview_connected.py']:
    scope={'__name__':'batch_step'}
    exec(compile((root/script).read_text(encoding='utf8'),script,'exec'),scope)
    scope['run']()
