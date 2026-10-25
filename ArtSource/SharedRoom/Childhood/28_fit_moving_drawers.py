"""Give formerly static furniture drawers real sliding clearance."""
import bpy,json
s=bpy.context.scene
drawer=s.objects['Child_BedsideTable_Drawer']
assert not drawer.get('sliding_clearance_adjusted',False)
for v in drawer.data.vertices:
 v.co.x*=.98;v.co.y-=.018;v.co.z-=.011
drawer.data.update();drawer['sliding_clearance_adjusted']=True
drawer['fit_note']='2 percent narrower tray, 18mm forward and 11mm lower to clear tapered legs and underside of the top'
for i in range(2):
 back=s.objects['Child_GameCabinet_DrawerBack_%02d'%i];back.location.y=.159
 base=s.objects['Child_GameCabinet_DrawerBase_%02d'%i]
 for v in base.data.vertices:
  if v.co.y>0:v.co.y=.169
 base.data.update()
 s.objects['Child_GameCabinet_Drawer_%02d'%i]['fit_note']='Rear wall and tray shortened to clear the cabinet back panel when closed'
bpy.context.view_layer.update()
print('Drawer clearance revised')
