import bpy,json,runpy,math
from pathlib import Path
from mathutils import Vector,Matrix
P=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/OfficeRevision_20261028')
ns=runpy.run_path(str(P/'02_desks_revision.py'));bb=ns['bb'];s=bpy.context.scene;s.frame_set(1);bpy.context.view_layer.update()
rows=[]
def check(n,ok,detail=None):rows.append({'name':n,'passed':bool(ok),'detail':detail})
def bounds(n):return bb([s.objects[n],*s.objects[n].children_recursive])
def overlap(a,b):return all(min(a['max'][i],b['max'][i])-max(a['min'][i],b['min'][i])>1e-5 for i in range(3))
check('Main top raised 6 cm',abs(bounds('Adult_WorkDesk_Top')['max'][2]-1.035)<2e-5,bounds('Adult_WorkDesk_Top'))
check('Writing top raised 8 cm',abs(bounds('WritingDesk_Top')['max'][2]-.895)<2e-5,bounds('WritingDesk_Top'))
old=json.loads((P/'Working/Desks_Before.json').read_text(encoding='utf-8'))
od={o['name']:o for o in old['objects']}
for n in ['Adult_WorkDesk_Drawer_Lower','Adult_WorkDesk_Drawer_Upper']:
 err=max(abs(s.objects[n].matrix_world[i][j]-od[n]['world'][i][j]) for i in range(4) for j in range(4))
 check(n+' preserved closed root',err<1e-6,err)
check('PS5 above supporting shelf',bounds('Adult_OfficeRev9_PS5')['min'][2]>=bounds('Adult_OfficeRev9_ConsoleShelf_Top')['max'][2]-1e-5,{'console':bounds('Adult_OfficeRev9_PS5'),'shelf':bounds('Adult_OfficeRev9_ConsoleShelf_Top')})
check('Computer tower seated on floor',abs(bounds('Adult_OfficeRev9_ComputerTower')['min'][2]-.015)<2e-5,bounds('Adult_OfficeRev9_ComputerTower'))
check('Writing chair five-wheeled geometry retained',len(s.objects['Chair_Desk'].data.vertices)>1000,len(s.objects['Chair_Desk'].data.vertices))
chair=bounds('Chair_Desk');check('Writing chair clears L-return',not overlap(chair,bounds('Adult_OfficeRev9_FileDesk_ReturnTop')),chair)
for kind in ('Climb','Islands'):
 o=s.objects['Preview_ProjectionBook_'+kind]
 check(kind+' six material slots retained',len(o.data.materials)==6,[m.name for m in o.data.materials])
 check(kind+' notebook lands on top',abs(bounds(o.name)['min'][2]-.895)<2e-5,bounds(o.name))
 check(kind+' unchanged functional heading',max(abs(o.matrix_world[i][j]-od[o.name]['world'][i][j]) for i in range(3) for j in range(3))<1e-6)
for n in ('Adult_Pickup_mouse','Adult_Pickup_work_documents'):
 check(n+' lands on raised desktop',abs(bounds(n)['min'][2]-1.035)<2e-5,bounds(n))
 # Independent new furniture/decor must not overlap the interaction visual.
 collisions=[]
 for o in s.objects:
  if o.type!='MESH' or not (o.name.startswith('Adult_OfficeRev9_') or o.name.startswith('Adult_SecondaryMonitor_')):continue
  if overlap(bb([o]),bounds(n)):collisions.append(o.name)
 check(n+' new props do not occlude visual',not collisions,collisions)
for kind in ('Climb','Islands'):
 n='Preview_ProjectionBook_'+kind;collisions=[]
 for o in s.objects:
  if o.type!='MESH' or not o.name.startswith('Adult_OfficeRev9_'):continue
  if overlap(bb([o]),bounds(n)):collisions.append(o.name)
 check(kind+' new file props do not occlude notebook',not collisions,collisions)
# Fixed main room gap in the central corridor: no additions cross x[-1.8,1].
intrusions=[]
for o in s.objects:
 if o.type!='MESH' or not o.name.startswith('Adult_OfficeRev9_'):continue
 b=bb([o])
 if min(b['max'][0],1)-max(b['min'][0],-1.8)>0 and b['min'][2]<1.8:intrusions.append(o.name)
check('Central floor corridor remains open',not intrusions,intrusions)
result={'source':bpy.data.filepath,'passed':sum(x['passed'] for x in rows),'total':len(rows),'checks':rows}
(P/'QA/Desks_Independent_QA.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(result,ensure_ascii=False))
assert all(x['passed'] for x in rows),[x for x in rows if not x['passed']]
