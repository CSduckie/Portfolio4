"""Future Elder inheritance audit. Only explicit report/layout inputs; no live calls.

Expected report schema matches the established Template_Rebase_Report convention.
This checks recorded source inheritance and protected files, not binary FBX or Unity.
"""
from pathlib import Path
import argparse,hashlib,json
import numpy as np

HERE=Path(__file__).resolve().parent
PROJECT=HERE.parents[2]
read=lambda p:json.loads(Path(p).read_text(encoding='utf-8-sig'))
sha=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()

def run(report_path,layout_path=None):
    baseline=read(HERE/'Elder_QA_Baseline.json');report=read(report_path)
    issues=[];checks=[]
    def check(ok,label):
        checks.append({'check':label,'passed':bool(ok)})
        if not ok:issues.append(label)
    for name,h in baseline['protectedFileHashes'].items():
        p=PROJECT/name
        check(p.is_file() and sha(p)==h,'Protected file unchanged: '+name)
    check(report.get('templateSHA256')==baseline['templateSHA256'],'Canonical template SHA in report')
    check(Path(report['sourceBlend']).resolve()!=Path(baseline['templateFile']).resolve(),'Independent Elder blend path')
    check('/Adult/' not in str(Path(report['sourceBlend'])).replace('\\','/'),'Source is not an Adult delivery overwrite')
    expected={o['name']:o for o in baseline['objects']}
    rows=report['objects'];names=[o['sourceName'] for o in rows]
    check(len(rows)==94 and len(set(names))==94 and set(names)==set(expected),'Exactly all94 original meshes preserved')
    M=np.array(report['templateToBlenderWorld'],dtype=float)
    check(M.shape==(4,4) and np.isfinite(M).all(),'Finite declared template transform')
    if M.shape!=(4,4):raise ValueError('templateToBlenderWorld must be4x4')
    rot=M[:3,:3]
    check(np.max(np.abs(rot.T@rot-np.eye(3)))<1e-5 and abs(np.linalg.det(rot)-1)<1e-5,'Template shell rigid transform only')
    furniture={'Bed_Main','Chair_Desk'}|{n for n in expected if n.startswith('WritingDesk_')}
    desk_deltas=[];exported=[]
    for row in rows:
        name=row['sourceName']
        if name not in expected:continue
        original=expected[name];before,after=row['before'],row['after']
        check(before['hashes']==after['hashes']==original['hashes'],name+' original mesh/UV/modifier/material hashes')
        b=np.array(before['matrixWorld'],dtype=float);a=np.array(after['matrixWorld'],dtype=float)
        check(np.max(np.abs(b-np.array(original['matrixWorld'])))<1e-5,name+' original matrix matches frozen inventory')
        if name not in furniture:
            check(np.max(np.abs(a-M@b))<1e-5,name+' follows common shell transform')
        else:
            delta=a@np.linalg.inv(M@b);r=delta[:3,:3]
            check(np.max(np.abs(r.T@r-np.eye(3)))<1e-5 and abs(np.linalg.det(r)-1)<1e-5,name+' furniture move is rigid')
            if name.startswith('WritingDesk_'):desk_deltas.append(delta)
        check(bool(row['exported'])==original['expectedDefaultExport'],name+' declared export policy')
        if row['exported']:exported.append(row['finalName'])
    check(len(desk_deltas)==17 and all(np.max(np.abs(d-desk_deltas[0]))<1e-5 for d in desk_deltas),'17 white desk parts share one rigid move')
    check(len(exported)==93 and len(set(exported))==93,'93 unique inherited export meshes')
    if layout_path:
        layout=read(layout_path)
        check(layout.get('targetScene','').endswith('/Level04.unity'),'Manifest targets formal Level04')
        static=[o['sourceName'] for o in layout['objects']]
        check(all(static.count(name)==1 for name in exported),'Each declared inherited mesh present once in static manifest')
        check('Mirror_Surface' not in static,'Source-preview mirror excluded from static export')
    result={'scope':'Recorded source inheritance and manifest-only audit; actual FBX and Unity are NOT verified.',
            'reportFile':str(Path(report_path).resolve()),'reportSHA256':sha(report_path),
            'issueCount':len(issues),'issues':issues,'checks':checks,'actualFbxVerified':False,'unityVerified':False}
    (HERE/'Elder_Template_QA.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf8')
    print(json.dumps({'issueCount':len(issues),'issues':issues,'actualFbxVerified':False,'unityVerified':False}))
    return result

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--report',required=True,type=Path)
    p.add_argument('--layout',type=Path)
    a=p.parse_args()
    raise SystemExit(1 if run(a.report,a.layout)['issueCount'] else 0)
