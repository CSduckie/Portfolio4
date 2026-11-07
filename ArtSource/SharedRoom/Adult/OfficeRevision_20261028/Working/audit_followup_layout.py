"""Independent offline source check. Does not save the loaded source file."""
import bpy,runpy,json,hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/OfficeRevision_20261028')
source=Path(bpy.data.filepath);source_hash=hashlib.sha256(source.read_bytes()).hexdigest()
ns=runpy.run_path(str(P/'06_followup_layout.py'));s=bpy.context.scene;result=ns['apply'](s);assert ns['apply'](s)==result
bb=ns['bounds'];checks=[]
def check(name,ok,data=None):checks.append({'name':name,'passed':bool(ok),'detail':data})
def b(o):return bb([o,*o.children_recursive])
def overlap(a,c):return all(min(a['max'][i],c['max'][i])-max(a['min'][i],c['min'][i])>1e-6 for i in range(3))
mouse=s.objects['Adult_Pickup_mouse'];basket=s.objects['Adult_WasteBasket'];kbd=s.objects['Adult_Keyboard_Base'];pad=s.objects['Adult_VF_WorkDeskPad']
mb=b(mouse);kb=b(kbd);pb=b(pad);binb=b(basket);chair=b(s.objects['Chair_Desk'])
right=(kbd.matrix_world.to_3x3()@Vector((1,0,0))).normalized();offset=mouse.matrix_world.translation-kbd.matrix_world.translation
check('Mouse on seated right of keyboard',offset.dot(right)>.4,{'dotRight':offset.dot(right),'rightVector':list(right)})
check('Mouse has at least 5 cm lateral keyboard clearance',mb['min'][0]-kb['max'][0]>.05,mb['min'][0]-kb['max'][0])
check('Mouse entirely within existing desk pad XY',all(mb['min'][i]>=pb['min'][i]-1e-5 and mb['max'][i]<=pb['max'][i]+1e-5 for i in (0,1)),{'mouse':mb,'pad':pb})
check('Mouse bottom sits on desk pad',abs(mb['min'][2]-pb['max'][2])<1e-5,mb['min'][2]-pb['max'][2])
for name in ['Adult_Pickup_work_documents','Adult_OfficeRev9_TeaCup_Ceramic','Adult_OfficeRev9_TeaSaucer','Adult_Keyboard_Base']:
 check('Mouse clears '+name,not overlap(mb,b(s.objects[name])))
check('Bin still has 54 crumpled papers and 2 receipts',result['paperPieces']==54 and result['receipts']==2)
check('Bin contents remain above full rim',binb['max'][2]>.59,binb['max'][2])
check('Bin and writing chair free roll gap over 80 cm',binb['min'][1]-chair['max'][1]>.8,binb['min'][1]-chair['max'][1])
check('Bin moved beside western wall',binb['min'][0]>-4.846 and binb['min'][0]<-4.75,binb)
check('Bin root stays floor height',abs(basket.matrix_world.translation.z-.015)<1e-5)
dg=bpy.context.evaluated_depsgraph_get()
def tree(o):
 e=o.evaluated_get(dg);m=e.to_mesh();verts=[e.matrix_world@v.co for v in m.vertices];polys=[tuple(p.vertices) for p in m.polygons];t=BVHTree.FromPolygons(verts,polys);e.to_mesh_clear();return t
against=[s.objects['Skirting_West'],s.objects['Dado_West_Solid'],s.objects['Chair_Desk']]+[o for o in s.objects['Desk_Main'].children_recursive if o.type=='MESH']
collisions=[]
for o in basket.children_recursive:
 if o.type!='MESH':continue
 ob=bb([o]);ot=None
 for q in against:
  qb=bb([q])
  if not overlap(ob,qb):continue
  if ot is None:ot=tree(o)
  if ot.overlap(tree(q)):collisions.append([o.name,q.name])
check('Full bin has no intersections with skirting, wall, chair or white desk',not collisions,collisions)
check('All bin/mouse descendant local transforms and mesh data unchanged',all(ns['fingerprint'](s.objects[n])==h for n,h in result['descendantLocalHashesUnchanged'].items()),len(result['descendantLocalHashesUnchanged']))
check('Saved input source unchanged',hashlib.sha256(source.read_bytes()).hexdigest()==source_hash)
qa={'source':str(source),'passed':sum(x['passed'] for x in checks),'total':len(checks),'mouseTargetUnity':result['mouseTargetUnity'],'basketTargetUnity':result['basketTargetUnity'],'checks':checks}
(P/'QA/Mouse_Bin_Followup_QA.json').write_text(json.dumps(qa,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(qa,ensure_ascii=False));assert all(x['passed'] for x in checks)
