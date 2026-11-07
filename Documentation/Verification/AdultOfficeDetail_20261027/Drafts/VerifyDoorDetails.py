"""Offline saved-scene audit for the five office doors and one new detail subtree.
No Unity calls; reads project/snapshots and writes only the requested JSON report.
"""
import argparse
import copy
import hashlib
import json
import re
from pathlib import Path

DOOR_ROOT = '_MirrorWorld/_AdultOfficeDoorFrames_Level03'
DETAIL_ROOT = '_MirrorWorld/_AdultOfficeSynty_Level03/11_OfficeDetails'
ART = 'Assets/_MirrorOfLife/Art/AdultOfficeSynty2D'
PLAIN = {'UnityEngine.GameObject','UnityEngine.Transform','UnityEngine.MeshFilter',
         'UnityEngine.MeshRenderer','UnityEngine.TextMesh'}
MISSING = object()


def load(p): return json.loads(Path(p).read_text(encoding='utf-8-sig'))
def sha(p): return hashlib.sha256(Path(p).read_bytes()).hexdigest()
def normal(v):
    if isinstance(v, dict): return {k: 0 if k == 'instanceID' else normal(w) for k,w in v.items()}
    if isinstance(v, list): return [normal(w) for w in v]
    return v


def changed_fields(a,b,path='',limit=8):
    out=[]
    def walk(x,y,p):
        if len(out)>=limit or x==y: return
        if isinstance(x,dict) and isinstance(y,dict):
            for k in sorted(set(x)|set(y)): walk(x.get(k,MISSING),y.get(k,MISSING),p+'/'+k)
        elif isinstance(x,list) and isinstance(y,list) and len(x)==len(y):
            for i,(u,v) in enumerate(zip(x,y)): walk(u,v,p+'/'+str(i))
        else: out.append(p or '/')
    walk(a,b,path)
    return out


def mesh_reference(project, path):
    text=(project/path).read_text(encoding='utf-8-sig')
    guid=re.search(r'^guid: ([0-9a-f]+)$',(project/(path+'.meta')).read_text(),re.M).group(1)
    file_id=int(re.search(r'^--- !u!43 &(-?\d+)',text,re.M).group(1))
    return {'fileID':file_id,'guid':guid,'type':2},'asset:'+path+'#'+guid+':'+str(file_id)


def world_box(snapshot,path,raw):
    pose=snapshot['poses'][path]
    if pose['worldRotation'] != [0,0,0,1]: raise ValueError('Expected axis-aligned box: '+path)
    center=[pose['worldPosition'][i]+pose['worldScale'][i]*raw['m_Center'][axis] for i,axis in enumerate('xyz')]
    size=[abs(pose['worldScale'][i])*raw['m_Size'][axis] for i,axis in enumerate('xyz')]
    return center,size


def verify(before,after,doors,detail,project):
    errors=[]; checks=[]; expected=copy.deepcopy(before['objects']); actual=after['objects']
    def fail(message,**data): errors.append(dict(error=message,**data))
    def near(a,b): return abs(a-b)<=.00002  # geometry intent only; receipt field comparison below stays exact
    def append(parent,child):
        refs=expected[parent+'::UnityEngine.Transform[0]']['refs']
        n=len([k for k in refs if re.fullmatch(r'm_Children\.Array\.data\[\d+\]',k)])
        key='m_Children.Array.data[%d]'%n
        if key in refs: fail('Non-contiguous original child references',path=parent)
        else: refs[key]='scene:'+child+'::UnityEngine.Transform[0]'
    append('_MirrorWorld',DOOR_ROOT); append('_MirrorWorld/_AdultOfficeSynty_Level03',DETAIL_ROOT)
    paths={letter:'_MirrorWorld/Level03_Adult/'+('02_LowerRoute' if letter=='E' else '01_UpperRoute')+'/Gate_'+letter+'/Door_'+letter for letter in 'ABCDE'}
    if len(doors)!=5 or {r['path'] for r in doors}!=set(paths.values()): fail('Door receipt must name the five original doors exactly')
    header_paths={DOOR_ROOT+'/Door_'+letter+'_Architecture/OfficeHeader_Door_'+letter for letter in 'ABCDE'}
    for row in doors:
        path=row['path']; letter=path[-1]
        if path not in paths.values(): continue
        key=path+'::UnityEngine.BoxCollider[0]'; old=before['objects'][key]['raw']
        declared_before=normal(json.loads(row['originalBox'])); declared_after=normal(json.loads(row['updatedBox']))
        if declared_before!=old: fail('Door receipt before differs from baseline',key=key)
        permitted=copy.deepcopy(old)
        for field in ('m_Center','m_Size'): permitted['BoxCollider'][field]['y']=declared_after['BoxCollider'][field]['y']
        if permitted!=declared_after: fail('Door collider changed outside center.y/size.y',key=key)
        expected[key]['raw']=permitted
        old_center,old_size=world_box(before,path,old['BoxCollider'])
        center,size=world_box(before,path,permitted['BoxCollider']); floor=3.7 if letter=='D' else 4.9 if letter=='E' else 0
        if not all((near(center[0],old_center[0]),near(center[1],floor+.925),near(center[2],40),near(size[0],old_size[0]),near(size[1],1.85),near(size[2],old_size[2]))):
            fail('Door dimensions do not match agreed 1.85m leaf',key=key,center=center,size=size)
        mf=path+'::UnityEngine.MeshFilter[0]'; new_path=ART+'/Meshes/OfficeLeaf_Door_'+letter+'.asset'
        if row['newMesh']!=new_path or not before['objects'][mf]['refs']['m_Mesh'].startswith('asset:'+row['oldMesh']+'#'):
            fail('Door mesh receipt does not match original/new mesh paths',key=mf)
        raw_ref,ref=mesh_reference(project,new_path)
        expected[mf]['raw']['MeshFilter']['m_Mesh']=raw_ref; expected[mf]['refs']['m_Mesh']=ref
        # The source Door_02 has one submesh; all five original doors already use the selected Gate material.
        # Keep their MeshRenderer identity, enabled/shadow/settings and material reference exactly unchanged.
        hp=DOOR_ROOT+'/Door_'+letter+'_Architecture/OfficeHeader_Door_'+letter
        hk=hp+'::UnityEngine.BoxCollider[0]'
        if hk not in actual: fail('Header collider missing',key=hk); continue
        header=actual[hk]['raw']['BoxCollider']; hc,hs=world_box(after,hp,header)
        for field,value in old['BoxCollider'].items():
            if field not in ('m_Center','m_Size') and header.get(field)!=value:
                fail('Header physics flags differ from original barrier',key=hk,field=field)
        hm=hp+'::UnityEngine.MeshFilter[0]'; hr=hp+'::UnityEngine.MeshRenderer[0]'
        if hm not in actual or hr not in actual or not actual[hr]['raw']['MeshRenderer']['m_Enabled']:
            fail('Header collider lacks its enabled visible wall',key=hk)
        old_top=old_center[1]+old_size[1]/2; bottom=floor+1.85
        if not all((near(hc[0],old_center[0]),near(hc[1],(bottom+old_top)/2),near(hc[2],40),near(hs[0],old_size[0]),near(hs[1],old_top-bottom),near(hs[2],old_size[2]))):
            fail('Header does not fill the exact old upper barrier',key=hk,center=hc,size=hs)
        if header['m_IsTrigger'] or not header['m_Enabled'] or actual[hp+'::GameObject']['raw']['GameObject']['m_Layer']!=0:
            fail('Header must be enabled solid on original terrain layer',key=hk)
        if actual[hk]['refs'].get('m_Material')!=before['objects'][key]['refs'].get('m_Material'):
            fail('Header physics material differs from original door',key=hk)
        checks.append(dict(door=letter,leafCenter=center,leafSize=size,headerCenter=hc,headerSize=hs))

    if detail['newRoot']!=DETAIL_ROOT or detail['parent']!='_MirrorWorld/_AdultOfficeSynty_Level03': fail('Unexpected background attachment root')
    if any(detail[k]!=0 for k in ('addedColliders','addedScripts','addedLights')): fail('Detail receipt declares behavior/physics')
    for key,value in expected.items():
        if key not in actual: fail('Original object/component removed',key=key)
        elif value!=actual[key]: fail('Unapproved original change',key=key,fields=changed_fields(value,actual[key]))
    new_keys=set(actual)-set(expected); new_boxes=[]
    for key in sorted(new_keys):
        path=key.split('::')[0]; record=actual[key]
        if not any(path==r or path.startswith(r+'/') for r in (DOOR_ROOT,DETAIL_ROOT)): fail('New record outside approved additions',key=key)
        if record['type']=='UnityEngine.BoxCollider':
            new_boxes.append(path)
            if path not in header_paths: fail('Extra new collider',key=key)
        elif record['type'] not in PLAIN: fail('New non-static art component',key=key,type=record['type'])
        if record['type']=='UnityEngine.MeshRenderer':
            raw=record['raw']['MeshRenderer']
            if raw['m_CastShadows']!=0 or raw['m_ReceiveShadows'] or raw.get('m_RenderingLayerMask',1)&4: fail('New 2D art shadow/room-light leakage',key=key)
            if any(v=='null' for k,v in record['refs'].items() if k.startswith('m_Materials.Array.data[')): fail('Missing new material',key=key)
        if record['type']=='UnityEngine.MeshFilter' and record['refs'].get('m_Mesh','null')=='null': fail('Missing new mesh',key=key)
    if len(new_boxes)!=5 or set(new_boxes)!=header_paths: fail('Exactly five new header boxes required',paths=new_boxes)
    for root in (DOOR_ROOT,DETAIL_ROOT):
        if root+'::GameObject' not in actual or not actual[root+'::GameObject']['raw']['GameObject']['m_IsActive']: fail('New root absent/inactive',path=root)
    for path,pose in before['poses'].items():
        if after['poses'].get(path)!=pose: fail('Original pose changed',path=path,fields=changed_fields(pose,after['poses'].get(path)))
    for section in ('books','renderSettings','savedRenderAndLightmapSettings'):
        if before[section]!=after[section]: fail('Protected section changed',section=section,fields=changed_fields(before[section],after[section]))
    for path,digest in before['protectedFiles'].items():
        if not (project/path).is_file() or sha(project/path)!=digest.lower(): fail('Protected file changed/missing',path=path)
    folders=('Assets/_MirrorOfLife/Scripts/Runtime/','Assets/_MirrorOfLife/Data/','Assets/_MirrorOfLife/Scenes/','ProjectSettings/','Packages/')
    for path in set(after['protectedFiles'])-set(before['protectedFiles']):
        if path.startswith(folders): fail('New protected code/data/scene/settings file',path=path)
    if before['scene']!=after['scene'] or after['dirty']: fail('Expected clean saved same scene')
    if sha(project/after['scene'])!=after['savedSceneSha256'].lower(): fail('Saved scene SHA no longer matches snapshot')
    return dict(passed=not errors,baselineUtc=before['utc'],afterUtc=after['utc'],baselineSceneSha256=before['savedSceneSha256'],afterSceneSha256=after['savedSceneSha256'],originalRecords=len(expected),newRecords=len(new_keys),doors=checks,addedProps=detail['addedProps'],errors=errors,scope='Door/background saved structural protection only; before later suitcase Runtime/3D integration.')


def main():
    p=argparse.ArgumentParser(); p.add_argument('before');p.add_argument('after');p.add_argument('door_receipt');p.add_argument('detail_receipt');p.add_argument('report');p.add_argument('--project',default='.')
    a=p.parse_args();r=verify(load(a.before),load(a.after),load(a.door_receipt),load(a.detail_receipt),Path(a.project).resolve())
    Path(a.report).write_text(json.dumps(r,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps({'passed':r['passed'],'errors':len(r['errors']),'report':a.report}));raise SystemExit(0 if r['passed'] else 1)
if __name__=='__main__': main()
