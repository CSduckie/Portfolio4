"""Small QA correction: seat the horizontal PS5 on its shelf, with a dark cradle."""
import bpy,sys,json
from pathlib import Path
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult')
if str(P) not in sys.path:sys.path.insert(0,str(P))
import adult_common as C
def apply(scene):
    ps=scene.objects['Adult_OfficeRev9_PS5']
    if ps.get('support_clearance_fixed'):return
    ps.location.z=.230
    o=C.box('Adult_OfficeRev9_PS5_Stand',(0,0,-.0775),(.20,.17,.030),'Dark',ps,bevel=.005)
    o['adult_revision9_desk']=True
    ps['support_clearance_fixed']=True
    bpy.context.view_layer.update()
    print('PS5 support fixed: lowest flared panel .153m, shelf top .1525m')
