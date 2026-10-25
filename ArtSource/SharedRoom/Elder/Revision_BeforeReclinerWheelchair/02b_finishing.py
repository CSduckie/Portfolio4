import bpy,sys,json,math
from pathlib import Path
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder')
if str(BASE) not in sys.path:sys.path.insert(0,str(BASE))
import elder_common as C
s=bpy.context.scene;root=s.objects['MOL_ElderRoom_Root']
assert not s.objects.get('Elder_CentralRug_Root')
r=C.empty('Elder_CentralRug_Root',(.30,2.75,0),root)
for label,radius,z,mat in [('Edge',1.70,.004,'Carpet'),('Binding',1.65,.007,'PaperEdge'),('Weave',1.61,.010,'SageLight')]:
 C.cyl('Elder_CentralRug_'+label,(0,0,z),radius,.004,mat,r,vertices=64)
# A small wall landscape uses the same flat palette as the room.
p=C.empty('Elder_LandscapeFrame_Root',(-6.48,4.15,2.65),root)
C.box('Elder_Landscape_Frame',(0,0,0),(.055,1.62,.96),'Oak',p,.01)
C.box('Elder_Landscape_Mat',(.030,0,0),(.007,1.50,.84),'Paper',p,.001)
C.box('Elder_Landscape_Sky',(.035,0,0),(.003,1.37,.71),'Sky',p,0)
C.cyl('Elder_Landscape_Sun',(.038,-.37,.16),.085,.002,'Mustard',p,vertices=16,rot=(0,math.pi/2,0))
C.mesh('Elder_Landscape_FarHill',[(.04,-.685,-.34),(.04,-.685,-.12),(.04,-.32,.13),(.04,.05,-.16),(.04,.38,.08),(.04,.685,-.14),(.04,.685,-.34)],[(6,5,4,3,2,1,0)],'SageLight',p)
C.mesh('Elder_Landscape_NearHill',[(.043,-.685,-.34),(.043,-.685,-.26),(.043,-.12,-.05),(.043,.32,-.18),(.043,.685,-.10),(.043,.685,-.34)],[(5,4,3,2,1,0)],'Sage',p)
# Upgrade report aliases for independent existing-template audit tooling.
path=Path('E:/Portfolio4/Documentation/Verification/ElderRoom_20261024/Template_Inheritance.json')
d=json.loads(path.read_text(encoding='utf-8'));d['sourceBlend']=str(BASE/'MirrorOfLife_ElderRoom.blend')
for row in d['objects']:
 row['finalName']=row['sourceName'];row['before']['matrixWorld']=row['before']['matrix'];row['after']['matrixWorld']=row['after']['matrix']
path.write_text(json.dumps(d,ensure_ascii=False,indent=2),encoding='utf-8')
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ElderRoom.blend'))
