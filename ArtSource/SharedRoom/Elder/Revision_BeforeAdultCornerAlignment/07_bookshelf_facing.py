"""Resolve inherited root rotation using the open (+Y) case face."""
import bpy,math,json
from pathlib import Path
from mathutils import Matrix,Vector
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Elder');s=bpy.context.scene
assert not s.get('elder_bookshelf_front_resolved')
H={'__name__':'h'};exec(compile((BASE.parent/'Adult/10_template_rebase.py').read_text(encoding='utf-8'),'h','exec'),H)
r=s.objects['Elder_Bookshelf'];p=Vector((5.285,5.6,0))
r.matrix_world=Matrix.Translation(p)@Matrix.Rotation(math.pi/2,4,'Z')@Matrix.Translation(-p)@r.matrix_world
bpy.context.view_layer.update();b=H['bounds']([r,*r.children_recursive]);a=Vector(b['min']);z=Vector(b['max']);lo=Vector((5.04,4.75,0));hi=Vector((5.53,6.45,2.4))
k=Vector([(hi[i]-lo[i])/(z[i]-a[i]) for i in range(3)])
r.matrix_world=Matrix.Translation(lo)@Matrix.Diagonal((*k,1))@Matrix.Translation(-a)@r.matrix_world
s['elder_bookshelf_front_resolved']=True;bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'MirrorOfLife_ElderRoom.blend'))
