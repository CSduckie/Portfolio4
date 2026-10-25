"""Verify final curtains, plant, books and wardrobe clothes without changing modeling."""
import bpy,json
from pathlib import Path
from mathutils import Vector
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood')
exec(compile((P/'15_verify_wardrobe_awards.py').read_text(encoding='utf-8'),'15_verify_wardrobe_awards.py','exec'))
assert not result['external_intersections'] and not result['internal_moving_intersections'], result
names=[o.name for o in s.objects if o.type=='MESH' and o.name.startswith(('Child_WindowCurtains','Child_PottedGrass','Child_Desk_ExtraBook','Child_FloorBook_','Child_Wardrobe_Trousers','Child_Wardrobe_ShelfFold'))]
changed=[s.objects[n] for n in names]
others=[o for o in s.objects if o.type=='MESH' and o not in changed and not o.hide_render and not o.name.startswith(('Presentation','Child_CurtainMount'))]
data={o.name:geom(o) for o in others};hits=[];contacts=[]
for o in changed:
 a,ta=geom(o)
 for n,(b,tb) in data.items():
  if overlap(a,b) and ta.overlap(tb):
   if o.name.startswith('Child_Wardrobe_TrousersClip_') and n=='Child_Wardrobe_Hanger_01_01':contacts.append([o.name,n])
   else:hits.append([o.name,n])
assert not hits,hits
assert all('Child_Desk_ExtraBook_%02d'%i in s.objects for i in range(1,5))
assert abs(geom(s.objects['Child_PottedGrass'])[0][2][0]-.995)<.00001
for name in ['Child_FloorBook_01','Child_FloorBook_02','Child_FloorBook_03_Open']:
 o=s.objects[name];assert 1.7<o.location.x<3.1 and 1.1<o.location.y<2.1,(name,list(o.location))
curtain_bounds=geom(s.objects['Child_WindowCurtains_DrapesAndRod'])[0]
assert curtain_bounds[2][0]>.985 and curtain_bounds[0][1]<-3.87,curtain_bounds
report={'objects':len(s.objects),'external_intersections':hits,'intentional_hanger_clip_contacts':contacts,'curtain_bounds':curtain_bounds,'potted_grass_support_z':.995,'floor_book_count':3,'floor_book_placement':'Beside writing-desk chair','additional_desk_book_count':4,'wardrobe_hanging_clothes':['left trousers','striped shirt','coral shirt'],'open_shelf_folded_count':3,'drawer_folded_count':5,'wardrobe_animation_checked_frames':[1,36],'template_sha256':result['template_sha256']}
(P/'Curtains_Study_Checks.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
checks=json.loads((P/'Model_Checks.json').read_text(encoding='utf-8'));checks['objects']=len(s.objects);checks['curtains_study_clothes']=report;checks['wardrobe_awards_floor_books']['objects']=len(s.objects)
checks['wardrobe_awards_floor_books']['hanging_clothes']=3;checks['wardrobe_awards_floor_books']['folded_clothes']=8;checks['wardrobe_awards_floor_books']['floor_book_placement']='Beside writing-desk chair'
(P/'Model_Checks.json').write_text(json.dumps(checks,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False))
