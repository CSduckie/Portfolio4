"""Read-only FBX islands and source geometry research, no live Blender/Unity."""
from pathlib import Path
import importlib.util,json,hashlib
import numpy as np
ROOT=Path('E:/Portfolio4')
OUT=ROOT/'ArtSource/SharedRoom/Adult/SuitcasePacking_20261027/QA'
FBX=ROOT/'ArtSource/SharedRoom/Adult/ViewfinderStyle_20261027/UnityExport/Models/Pickup_suitcase.fbx'
P=ROOT/'Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py'
spec=importlib.util.spec_from_file_location('fbx_readonly',P);B=importlib.util.module_from_spec(spec);spec.loader.exec_module(B)

def main():
    before=hashlib.sha256(FBX.read_bytes()).hexdigest();f=B.Fbx(FBX)
    mid=next(i for i in f.models if f.geometry[i]);g=f.geometry[mid][0]
    verts=np.array(g.child('Vertices').values[0]).reshape(-1,3)
    world=f.model_points_unity(mid)
    polygons=[];p=[]
    for val in g.child('PolygonVertexIndex').values[0]:
        p.append(val if val>=0 else -val-1)
        if val<0:polygons.append(p);p=[]
    mids=list(g.child('LayerElementMaterial').child('Materials').values[0])
    names=f.materials[mid]
    parents=list(range(len(verts)))
    def find(x):
        while parents[x]!=x:parents[x]=parents[parents[x]];x=parents[x]
        return x
    def union(a,b):parents[find(a)]=find(b)
    for p in polygons:
        for v in p[1:]:union(p[0],v)
    comps={}
    for i in range(len(verts)):comps.setdefault(find(i),[]).append(i)
    rows=[]
    for ci,ids in enumerate(sorted(comps.values(),key=min)):
        faces=[i for i,p in enumerate(polygons) if find(p[0])==find(ids[0])]
        w=world[ids];v=verts[ids];lo=w.min(0);hi=w.max(0)
        used=sorted(set(mids[i] for i in faces))
        rows.append({'island':ci,'vertexIndices':ids,'faceIndices':faces,'vertexCount':len(ids),'triangleCount':len(faces),'materialSlots':used,'materialNames':[names[i] for i in used],
            'localUnityMin':lo.tolist(),'localUnityMax':hi.tolist(),'localUnityCenter':((lo+hi)/2).tolist(),'localUnitySize':(hi-lo).tolist(),
            'meshRawMin':v.min(0).tolist(),'meshRawMax':v.max(0).tolist()})
    report={'readOnly':True,'path':str(FBX),'sha256':before,'modelPath':f.path_of(mid),'materialSlots':names,'localUnityBounds':f.bounds(),'coordinateNote':'local Unity means whole exported visual relative to existing pickup wrapper, including full FBX hierarchy and handedness. Root gameplay world placement is separate.','modelHierarchy':[{'path':f.path_of(i),'props':f.models[i].props()} for i in f.models], 'vertexCount':len(verts),'triangleCount':len(polygons),'islandCount':len(rows),'islands':rows}
    assert before==hashlib.sha256(FBX.read_bytes()).hexdigest()
    OUT.mkdir(parents=True,exist_ok=True)
    (OUT/'Suitcase_Islands.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    lines=['island | vertices / tri | material | center local Unity XYZ | size XYZ']
    for r in rows:
        mats=','.join(n.replace('ADULT_Reuse_STUDENT_Revision_','') for n in r['materialNames'])
        lines.append(f"{r['island']:3d} | {r['vertexCount']:3d}/{r['triangleCount']:3d} | {mats} | "+','.join(f'{v:.6f}' for v in r['localUnityCenter'])+' | '+','.join(f'{v:.6f}' for v in r['localUnitySize']))
    (OUT/'Suitcase_Island_Table.txt').write_text('\n'.join(lines),encoding='utf-8')
    print(json.dumps({k:report[k] for k in ['sha256','modelPath','localUnityBounds','vertexCount','triangleCount','islandCount','materialSlots']}))
    print('\n'.join(lines[:18]))

if __name__=='__main__':main()
