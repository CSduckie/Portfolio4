"""Independent reversible interaction clips, plus a synchronized room preview."""
import bpy,math,json
from pathlib import Path
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
LIB={};exec(compile((P/'26_animation_clip_library.py').read_text(encoding='utf-8'),'26_animation_clip_library.py','exec'),LIB)
s=bpy.context.scene;s.frame_set(1)
assert s.name=='MOL_ChildhoodBedroom'
records=[]
def motion(name,group,path,axis,closed,opened,first=1,last=36):
 records.append(LIB['create_motion_clips'](s.objects[name],s.objects[group],name,path,axis,closed,opened,open_start=first,open_end=last))

motion('Child_BedsideTable_Drawer','Child_BedsideTable_Root','location',1,0,-.27)
for i in range(2):motion('Child_GameCabinet_Drawer_%02d'%i,'Child_GameCabinet_Root','location',1,-.008,-.288)
for suffix,sign in [('L',-1),('R',1)]:
 motion('Child_Cabinet_Door_'+suffix,'Child_Cabinet_Root','rotation_euler',2,0,math.radians(105*sign))
 motion('Child_Wardrobe_Door_'+suffix,'Child_Wardrobe_Root','rotation_euler',2,0,math.radians(97*sign))
motion('Child_Wardrobe_Drawer','Child_Wardrobe_Root','location',1,0,-.36)
for name,sign in [('Front',1),('Back',-1)]:
 motion('Child_BlockBox_Flap_'+name,'Child_Box_Blocks','rotation_euler',0,0,math.radians(85*sign),1,23)
 motion('Child_BubbleBox_Flap_'+name,'Child_Box_04_Coral','rotation_euler',0,0,math.radians(85*sign))
for name,sign in [('Left',-1),('Right',1)]:
 motion('Child_BlockBox_Flap_'+name,'Child_Box_Blocks','rotation_euler',1,0,math.radians(80*sign),24,36)

s.frame_start=1;s.frame_end=95
for name,frame in [('Closed / 全部关闭',1),('Open / 全部打开',36),('Hold / 保持打开',60),('Closed / 关闭完成',95)]:
 marker=s.timeline_markers.get(name) or s.timeline_markers.new(name);marker.frame=frame
manifest=LIB['write_animation_guide'](records,P,scene=s)
s['interaction_animation_summary']='14 moving components in six interaction groups; independent Open/Close clips; 1-95 timeline preview. Open bookcase unchanged.'
s.frame_set(36);bpy.context.view_layer.update()
print(json.dumps({'component_count':len(records),'groups':list(manifest['groups']),'independent_clips':len(records)*2,'preview_actions':len(records),'timeline':[1,36,60,95]}))
