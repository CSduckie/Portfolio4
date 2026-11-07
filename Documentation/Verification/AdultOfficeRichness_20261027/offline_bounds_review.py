import json, itertools
from pathlib import Path
P=Path('Documentation/Verification/AdultOfficeRichness_20261027')
C={x['name']:x for x in json.loads((P/'SourceAssets.json').read_text())}
O=json.loads((P/'ExistingRendererBounds.json').read_text())
def box(n,center,size,anchor=None):
 return {'name':n,'min':[center[i]-size[i]/2 for i in range(3)],'max':[center[i]+size[i]/2 for i in range(3)],'anchor':anchor}
def put(out,n,x,y,z,s,yaw=180,anchor=None):
 d=[v*s for v in C[n]['size']]
 if yaw==90:d=[d[2],d[1],d[0]]
 b=box(n,[x,y+d[1]/2,z],d,anchor);out.append(b);return b
def face(out,n,x,y,back,w,h,anchor=None):
 d=C[n]['size'];dep=d[2]*min(w/d[0],h/d[1]); b=box(n,[x,y,back-dep/2],[w,h,dep],anchor);out.append(b);return b
def on(out,n,support,u,v,s):
 x=support['min'][0]+u*(support['max'][0]-support['min'][0]);z=support['min'][2]+v*(support['max'][2]-support['min'][2])
 return put(out,n,x,support['max'][1]+.004,z,s,anchor=support['name'])
def cubicle(x,y,var=0):
 out=[];back=put(out,'SM_Prop_CubicalWall_01',x,y+.008,49.10,.9)
 for side in [-1,1]:
  put(out,'SM_Prop_CubicalWall_01_Half',x+side*.9,y+.008,48.66,.88,90)
  put(out,'SM_Prop_CubicalWall_Pillar_01',x+side*.9,y+.008,49.10,.9)
 d=put(out,'SM_Prop_Desk_04',x,y+.008,48.20,.8)
 put(out,'SM_Prop_Chair_03',x+(.38 if var==0 else -.38),y+.008,47.25,.78)
 for n,u,v,s in [('SM_Prop_Computer_Setup_02',.54,.64,.64),('SM_Prop_Paper_Pile_03',.13,.38,.58),('SM_Prop_Folder_Holder_02',.16,.79,.58),('SM_Prop_Cup_Pens_01',.88,.78,.62),('SM_Prop_Cup_Red_01',.84,.20,.62)]:on(out,n,d,u,v,s)
 face(out,'SM_Prop_Poster_01' if var==0 else 'SM_Prop_Poster_03',x-.49,y+.98,back['min'][2]-.008,.31,.38,back['name'])
 return out
def coffee(x,y):
 out=[];back=face(out,'SM_Bld_FeatureWall_Wood_01',x,y+.95,49.34,1.75,1.9)
 c=put(out,'SM_Prop_Kitchen_Counter_01',x-.37,y+.008,48.12,.74)
 d=put(out,'SM_Prop_Kitchen_Cabinet_01',x+.37,y+.008,48.12,.74)
 on(out,'SM_Prop_CoffeeMachine_Dripper_01',c,.5,.67,.58)
 on(out,'SM_Prop_Coffee_Tray_01_Full',d,.42,.47,.64)
 on(out,'SM_Prop_Plant_08',d,.77,.76,.55)
 face(out,'SM_Prop_Sign_Kitchen_01',x-.33,y+1.52,back['min'][2]-.008,.52,.17,back['name'])
 face(out,'SM_Prop_Poster_03',x+.38,y+1.42,back['min'][2]-.008,.38,.49,back['name'])
 return out
def filing(x,y):
 out=[];back=face(out,'SM_Bld_FeatureWall_Wood_01',x,y+.93,49.34,1.72,1.86)
 left=put(out,'SM_Prop_Cabinets_02',x-.3,y+.008,48.08,.84)
 right=put(out,'SM_Prop_Cabinets_02',x+.3,y+.008,48.08,.84)
 on(out,'SM_Prop_PaperTray_01_Full_01',left,.5,.48,.65)
 on(out,'SM_Prop_Folder_Holder_02',right,.32,.52,.64)
 on(out,'SM_Prop_Folder_PVC_01',right,.70,.52,.64)
 z=back['min'][2]-.012-C['SM_Prop_Shelf_Wall_03']['size'][2]*.88/2
 shelf=put(out,'SM_Prop_Shelf_Wall_03',x,y+1.02,z,.88,anchor=back['name'])
 on(out,'SM_Prop_Book_Group_05',shelf,.23,.5,.63)
 on(out,'SM_Prop_Folder_PVC_01',shelf,.55,.5,.62)
 on(out,'SM_Prop_Folder_PVC_01',shelf,.75,.5,.62)
 face(out,'SM_Prop_Poster_Stocks_01',x,y+1.66,back['min'][2]-.008,.72,.38,back['name'])
 return out
def intersects(a,b,shrink=.006):
 return all(a['min'][i]+shrink<b['max'][i]-shrink and a['max'][i]-shrink>b['min'][i]+shrink for i in range(3))
def conflicts(props):
 return [{'new':a['name'],'old':b['path']} for a in props for b in O if b['enabled'] and intersects(a,b)]
def scan(kind,lo,hi,y,var=0):
 f={'cubicle':cubicle,'coffee':coffee,'filing':filing}[kind]
 good=[]
 for j in range(round(lo*100),round(hi*100)+1,5):
  x=j/100;props=f(x,y,var) if kind=='cubicle' else f(x,y)
  if not conflicts(props):good.append(x)
 return good
layouts=[('OfficeA','cubicle',222.3,0,0,221.95,225),('OfficeB','cubicle',233,0,1,232.85,234.4),('Admin','cubicle',260.2,0,1,257.1,261.4),('Reading','cubicle',279.95,.800095,0,277,280.8),('Coffee','coffee',202.55,0,0,202,204),('Records','filing',239.05,0,0,238.4,241),('Departure','filing',327,.5,0,325.8,327.08)]
report=[]
for label,kind,x,y,var,lo,hi in layouts:
 f={'cubicle':cubicle,'coffee':coffee,'filing':filing}[kind];props=f(x,y,var) if kind=='cubicle' else f(x,y)
 conf=conflicts(props); candidates=scan(kind,lo,hi,y,var)
 report.append({'label':label,'candidateX':x,'conflicts':conf,'safeXCandidates':candidates})
(P/'OfflineBoundsReview.json').write_text(json.dumps(report,indent=2))
for r in report: print(r['label'],r['candidateX'],'conflicts=',r['conflicts'],'safe=',r['safeXCandidates'])
