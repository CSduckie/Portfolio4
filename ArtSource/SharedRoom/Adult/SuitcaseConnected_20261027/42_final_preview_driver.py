import bpy,json
from pathlib import Path
root=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/SuitcaseConnected_20261027')
scope={'__name__':'final_preview'}
exec(compile((root/'37_preview_connected.py').read_text(encoding='utf8'),'final_preview','exec'),scope)
scope['run']()
s=bpy.context.scene
report={'source':bpy.data.filepath,'scene':s.name,'objects':len(s.objects),'frame':s.frame_current,'lidRotation':list(s.objects['Suitcase_LidPivot'].rotation_euler),'handlePosition':list(s.objects['Suitcase_HandleSlide'].location),'meshObjects':[o.name for o in s.objects['Adult_Pickup_suitcase'].children_recursive if o.type=='MESH']}
(root/'QA/Final_Preview_State.json').write_text(json.dumps(report,indent=2),encoding='utf8')
print(json.dumps(report))
