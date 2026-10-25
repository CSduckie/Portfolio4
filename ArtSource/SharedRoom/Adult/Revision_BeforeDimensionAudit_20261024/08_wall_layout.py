"""User revision: both desks against the side walls, facing the wall.
Apply once to the canonical builder layout, before source actions are created.
Gameplay book rotations and child offset remain identity / -.222 X in Unity.
"""
from adult_common import *
import json
def layout_transform(pivot,target,angle):
 return Matrix.Translation(Vector(target))@Matrix.Rotation(angle,4,'Z')@Matrix.Translation(-Vector(pivot))
LEFT=layout_transform((-5.15,1.975,0),(-7.525,3.5,0),math.pi/2)
RIGHT=layout_transform((5.975,2.025,0),(7.475,2.9,0),-math.pi/2)
PLACEMENTS={
 'book_climb':(-7.35,3.25,1.002),
 'book_islands':(-7.35,4.75,1.002),
 'mouse':(7.35,3.975,1.04),
 'work_documents':(7.35,1.875,1.0),
 'suitcase':(5.6,.45,.45)
}
def unity(v):return {'x':v[0],'y':v[2],'z':v[1]}
def apply():
 s=bpy.context.scene;assert not s.get('adult_wall_layout'),'Apply to canonical build only'
 bpy.context.view_layer.update()
 for name,t in [('Adult_WorkDesk_Root',RIGHT),('Adult_OfficeChair',RIGHT),('Adult_ReadingDesk_Root',LEFT),('Adult_ReadingChair',LEFT)]:
  o=s.objects[name];o.matrix_world=t@o.matrix_world
 bpy.context.view_layer.update()
 for key in ['mouse','work_documents','suitcase']:
  s.objects['Adult_Pickup_'+key].location=PLACEMENTS[key]
 # The small mouse points toward the monitor; rotate only its visual children.
 m=s.objects['Adult_Pickup_mouse'];rz=Matrix.Rotation(-math.pi/2,4,'Z')
 for child in m.children:child.matrix_basis=rz@child.matrix_basis
 # Preserve original gameplay root orientation and Islands' local-X offset.
 s.objects['Preview_ProjectionBook_Climb'].location=PLACEMENTS['book_climb']
 v=list(PLACEMENTS['book_islands']);v[0]-=.222
 s.objects['Preview_ProjectionBook_Islands'].location=v
 s.objects['Adult_WasteBasket'].location=(7.9,5.25,0)
 for i,t in [(0,LEFT),(1,RIGHT)]:
  for o in s.objects:
   if o.name.startswith('Adult_PendantCable_'+str(i)) or o.name in ['Adult_PendantHousing_'+str(i),'Adult_PendantDiffuser_'+str(i),'Preview_PendantLight_'+str(i)]:
    o.matrix_world=t@o.matrix_world
 s['adult_wall_layout']=True;s['adult_room_version']=2
 s['adult_functional_positions']=json.dumps({k:unity(v) for k,v in PLACEMENTS.items()})
 bpy.context.view_layer.update()
