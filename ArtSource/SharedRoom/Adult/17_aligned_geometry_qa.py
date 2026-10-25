"""Check current source against freshly measured canonical template and recovery baseline."""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Matrix
BASE=Path('E:/Portfolio4/ArtSource/SharedRoom/Adult');QA=Path('E:/Portfolio4/Documentation/Verification/AdultDimensionAudit_20261024')
s=bpy.context.scene;assert s.get('adult_room_version')==5
for o in s.objects:o.hide_set(False)
s.frame_set(1);bpy.context.view_layer.update()
H={'__name__':'helpers'};exec(compile((BASE/'10_template_rebase.py').read_text(encoding='utf-8'),'helpers','exec'),H)
template=json.loads((QA/'Source_Dimensions.json').read_text(encoding='utf-8'))['sources']['Template']
baseline=json.loads((QA/'Source_Alignment.json').read_text(encoding='utf-8'))
checks=[]
def check(ok,name,data=None):checks.append({'check':name,'passed':bool(ok),'data':data})
for row in template['architecture']:
 o=s.objects.get(row['canonicalName']);check(o is not None,'Template object exists: '+row['canonicalName'])
 if not o:continue
 b=H['bounds']([o]);expected=row['bounds']
 error=max(abs(b[k][i]-expected[j][i]) for k,j in [('min','minimumBlender'),('max','maximumBlender')] for i in range(3))
 check(error<1e-5,'Canonical template world bounds: '+o.name,{'maxErrorMetres':error,'actual':b})
for row in baseline['objects']:
 o=s.objects.get(row['name']);check(o is not None,'Recovered object exists: '+row['name'])
 if not o:continue
 check(H['fingerprint'](o)==row['before']['fingerprint'],'Recovered geometry/material unchanged: '+o.name)
 expected=Matrix(row['after']['matrix']);error=max(abs(o.matrix_world[i][j]-expected[i][j]) for i in range(4) for j in range(4))
 check(error<3e-5,'Exact rigid placement: '+o.name,error)
floor=H['bounds']([s.objects['Floor_OakPlanks']]);roof=H['bounds']([s.objects['Room_Roof_Optional']]);mirror=H['bounds']([s.objects['Mirror_Surface']])
check(abs(floor['max'][2]-.015)<1e-5,'Finished floor top at canonical .015m',floor)
check(abs(roof['min'][2]-4.72425)<1e-5,'Roof underside at canonical 4.72425m',roof)
check(abs(roof['min'][2]-floor['max'][2]-4.70925)<1e-5,'Clear height 4.70925m')
check(abs(mirror['max'][1]-mirror['min'][1]-6.72)<1e-5 and abs(mirror['max'][2]-mirror['min'][2]-3.70)<1e-5,'Mirror 6.72 x3.70m at canonical east wall',mirror)
for name in ['Preview_ProjectionBook_Climb','Preview_ProjectionBook_Islands']:
 o=s.objects[name];b=H['bounds']([o]);check(len(o.data.vertices)==6140 and abs(b['min'][2]-.815)<1e-5,'Recovered paper notebook sits on migrated white desk: '+name,b)
slippers=s.objects['Adult_Slippers_Root'];b=H['bounds']([slippers,*slippers.children_recursive]);check(abs(b['min'][2]-.019)<1e-5,'Recovered slippers retain .004m floor clearance',b)
check(len(s.objects)==1035,'Expected1034 recovered objects plus one coordinate parent')
check(all(hashlib.sha256(Path(p).read_bytes()).hexdigest()==h for p,h in baseline['protectedFilesSHA256'].items()),'Original frozen exports and canonical template unchanged')
s.objects['Room_Roof_Optional'].hide_set(True);s.objects['Room_Roof_Optional'].hide_render=False
report={'revision':5,'passed':all(c['passed'] for c in checks),'checks':checks,'issues':[c for c in checks if not c['passed']],'unityTested':False,'note':'A common rigid transform preserves relative furniture clearances; frozen source geometry, material and original animation tracks are retained. Unity must migrate functional roots and floor together.'}
(QA/'Aligned_Source_QA.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'passed':report['passed'],'checks':len(checks),'issues':report['issues']}))
