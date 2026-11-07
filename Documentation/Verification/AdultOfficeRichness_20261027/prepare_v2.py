from pathlib import Path
import hashlib,json
P=Path('Documentation/Verification/AdultOfficeRichness_20261027')
s=(P/'AdultOfficeRichnessBuilder.cs.txt').read_text()
s=s.replace('Cubicle(g, 222.30f,','Cubicle(g, 223.35f,')
s=s.replace('Cubicle(g, 232.45f,','Cubicle(g, 233.45f,')
s=s.replace('FilingPoint(g, 239.05f,','FilingPoint(g, 240.60f,')
s=s.replace('if (zone == "06_Manager") Cubicle(g, 260.20f, "02_LowerRoute/Lower_StartGround", 1);\n                    if (zone == "07_UpperRecords") Cubicle(g, 279.95f, "02_LowerRoute/Lower_BossPlateau", 0);\n                    if (zone == "09_Departure") FilingPoint(g, 327.00f, "02_LowerRoute/ArrivalFloor");', '''if (zone == "06_Manager") {
                        Cubicle(g, 260.20f, "02_LowerRoute/Lower_StartGround", 1);
                        Cubicle(g, 271.40f, "02_LowerRoute/Lower_BossPlateau", 0);
                    }
                    // Existing Departure noticeboard/poster wall is already full.
                    // No new opaque panel or shelf is added there.''')
begin=s.index('        static Renderer OnTop(');end=s.index('        // Only LightTouch',begin)
guard=(P/'OnTop_StrictGuard.cs.txt').read_text();guard=guard[guard.index('static Renderer OnTop('):]
s=s[:begin]+''.join('        '+line+'\n' if line else '\n' for line in guard.splitlines())+'\n'+s[end:]
s=s.replace('// Only LightTouch uses this.', '// Retained optional helper; no fixed layout relies on it.')
s=s.replace('Unexpected life-detail count','Unexpected richness-detail count')
(P/'AdultOfficeRichnessBuilder_v2.cs.txt').write_text(s)
(P/'Draft_v2_SHA256.txt').write_text(hashlib.sha256(s.encode()).hexdigest()+'\n')
# Independent source-catalog AABB simulation, never calls Unity.
env={};exec((P/'offline_bounds_review.py').read_text().split('layouts=')[0],env)
layouts=[('OfficeA',env['cubicle'](223.35,0,0)),('OfficeB',env['cubicle'](233.45,0,1)),('Admin',env['cubicle'](260.2,0,1)),('ManagerBack',env['cubicle'](271.4,.800095,0)),('Coffee',env['coffee'](202.55,0)),('Records',env['filing'](240.6,0))]
report=[]
for label,props in layouts:
 conflicts=env['conflicts'](props)
 report.append({'label':label,'props':props,'conflicts':conflicts})
 assert not conflicts,(label,conflicts)
(P/'OfflineBoundsReview_v2.json').write_text(json.dumps(report,indent=2))
print('v2:',hashlib.sha256(s.encode()).hexdigest(),'6 groups,',sum(len(x[1]) for x in layouts),'fixed props + board + optional desktop props; 0 existing-renderer AABB overlaps')
