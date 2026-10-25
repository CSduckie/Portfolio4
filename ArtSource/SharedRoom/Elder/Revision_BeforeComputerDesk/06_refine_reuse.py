"""Correct reused furniture-facing directions after rendered review."""
import bpy,math,sys,json
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder');s=bpy.context.scene
assert not s.get('elder_reuse_facing_refined')
H={'__name__':'h'};exec(compile((BASE.parent/'Adult/10_template_rebase.py').read_text(encoding='utf-8'),'h','exec'),H)
bounds=H['bounds']
def turn(name,p,angle):
 o=s.objects[name];o.matrix_world=Matrix.Translation(Vector(p))@Matrix.Rotation(angle,4,'Z')@Matrix.Translation(-Vector(p))@o.matrix_world
 bpy.context.view_layer.update()
turn('Elder_Bookshelf',(5.285,5.6,0),math.pi)
s.objects['Elder_Reuse_Child_Bookshelf_Case']['unity_collider']='mesh'
turn('Elder_BedsideTable',(-5.86,2.4,0),math.pi)
r=s.objects['Elder_ClueCabinet'];turn(r.name,(4.975,1.7,0),-math.pi/2)
b=bounds([r,*r.children_recursive]);a=Vector(b['min']);z=Vector(b['max']);lo=Vector((4.45,.9,0));hi=Vector((5.5,2.5,.8))
scale=Vector([(hi[i]-lo[i])/(z[i]-a[i]) for i in range(3)])
r.matrix_world=Matrix.Translation(lo)@Matrix.Diagonal((*scale,1))@Matrix.Translation(-a)@r.matrix_world
for i in range(5):s.objects['Elder_StoredBook_'+str(i)].location=(4.85,1.30,.44081634+.0275+i*.055)
if str(BASE) not in sys.path:sys.path.insert(0,str(BASE))
import elder_common as C
root=s.objects['MOL_ElderRoom_Root']
C.box('Elder_ArchiveBox',(4.95,2.04,.56082),(.50,.45,.24),'PaperEdge',root,.006)
C.box('Elder_ArchiveBox_Lid',(4.95,2.04,.68982),(.52,.47,.018),'Paper',root,.003)
C.box('Elder_ArchiveBox_Label',(4.698,2.04,.575),(.004,.19,.075),'Paper',root,.001)
C.box('Elder_ArchiveBox_Pull',(4.693,2.04,.605),(.008,.09,.012),'Walnut',root,.001)
s['elder_reuse_facing_refined']=True
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ElderRoom.blend'))
