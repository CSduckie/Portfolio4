"""Read-only V2 mouse FBX check against the frozen V1 and rev8 interfaces."""
from pathlib import Path
import importlib.util
import json

OUT=Path(__file__).resolve().parent
ROOT=OUT.parent
ADULT=ROOT.parent
spec=importlib.util.spec_from_file_location('mouse_reference_audit_helpers',ADULT/'MouseButtons_20261027/QA/inspect_mouse_baseline.py')
M=importlib.util.module_from_spec(spec);spec.loader.exec_module(M)
B=M.B
V1=ADULT/'MouseButtons_20261027/UnityExport'
V2=ROOT/'UnityExport'


def main():
    files=sorted(p for p in V2.rglob('*') if p.is_file())
    initial={p.relative_to(B.ROOT).as_posix():B.sha(p) for p in files}
    layout=B.read(M.PACKAGE/'Room_Layout.json')
    oldpatch=B.read(V1/'Mouse_Patch.json');patch=B.read(V2/'Mouse_Patch.json')
    old=B.fbx_record(V1/'Models/Pickup_mouse.fbx',layout)
    new=B.fbx_record(V2/'Models/Pickup_mouse.fbx',layout)
    f=B.parser.Fbx(V2/'Models/Pickup_mouse.fbx');oldf=B.parser.Fbx(V1/'Models/Pickup_mouse.fbx')
    oldmap={r['path']:r for r in old['models']};newmap={r['path']:r for r in new['models']}
    changes={'AssetRoot/Adult_Mouse_Button_0.001','AssetRoot/Adult_Mouse_Button_1.001','AssetRoot/Adult_Mouse_PalmShell.001'}
    palm='AssetRoot/Adult_Mouse_PalmShell.001'
    checks=[]
    def check(name,condition,details=None):
        checks.append({'check':name,'passed':bool(condition),**({'details':details} if details is not None else {})})
    check('V2 actual FBX hash matches frozen supplied hash and manifest',f.hash==patch['sha256']=='1ca2d7a3c42c7714c6c1f43c58cb4f45e6fdbc36a52c819875f40e6c1c80c5c9')
    check('Original V1 actual FBX matches its frozen manifest',oldf.hash==oldpatch['sha256']=='586a21c8a998927ee42fafac6491fa0bbc32614524723b9cc5cc062bc0d2a2f9')
    check('All six original nodes and paths retained; five meshes',set(oldmap)==set(newmap) and new['modelCount']==6 and new['meshCount']==5)
    check('All local properties, pivot, types and full hierarchy matrices exact',all(oldmap[p]['localProperties']==newmap[p]['localProperties'] and oldmap[p]['worldMatrixFbx']==newmap[p]['worldMatrixFbx'] and oldmap[p]['modelType']==newmap[p]['modelType'] for p in oldmap))
    check('FBX axis and unit convention unchanged',f.top['GlobalSettings'].props()==oldf.top['GlobalSettings'].props())
    actual_changed={p for p in oldmap if oldmap[p]['geometry']!=newmap[p]['geometry']}
    check('Only Button0, Button1 and PalmShell geometry changed',actual_changed==changes,sorted(actual_changed))
    preserved=['AssetRoot/Adult_Mouse_Base.001','AssetRoot/Adult_Mouse_Scroll.001']
    check('Base and Scroll geometry/topology/normals/UV/material assignment byte-identical',all(oldmap[p]['geometry']==newmap[p]['geometry'] for p in preserved),preserved)
    check('PalmShell has exactly ordered Paper then Graphite slots',newmap[palm]['orderedMaterialSlots']==['ADULT_Paper','ADULT_Graphite'])
    check('Every other renderer keeps original material slots',all(oldmap[p]['orderedMaterialSlots']==newmap[p]['orderedMaterialSlots'] for p in oldmap if p!=palm))
    material_slot_usage={p:sorted({i for g in row['geometry'] for layer in g['materialAssignments'] for i in layer['usedSlotIndices']}) for p,row in newmap.items() if row['geometry']}
    check('Palm uses both intended slots; all other mesh assignments use only slot zero',all(v==([0,1] if p==palm else [0]) for p,v in material_slot_usage.items()),material_slot_usage)
    slotmap={r['exportPath']:r['materialSlots'] for r in patch['rendererMaterials']}
    check('Patch ordered renderer slots match actual FBX',len(slotmap)==5 and all(slotmap[p]==r['orderedMaterialSlots'] for p,r in newmap.items() if r['geometry']))
    check('No animation added',not new['animationSummary'])
    overall=f.bounds();bounds_delta=B.parser.bounds_error(overall,oldf.bounds())
    check('Outer pickup-local bounds unchanged within one micrometre',bounds_delta<1e-6,{'maximumDeltaMetres':bounds_delta,'actualBounds':overall})
    check('Functional pickup interface preserved exactly',patch['pickupInterface']==oldpatch['pickupInterface'] and patch['unchangedInterface'] is True)
    check('Actual bounds match original pickup-interface bounds',B.parser.bounds_error(overall,patch['pickupInterface']['localBoundsUnity'])<1e-6)
    oldmaterials={r['name']:r for r in B.read(V1/'Mouse_Materials.json')['materials']}
    materials={r['name']:r for r in B.read(V2/'Mouse_Materials.json')['materials']}
    check('Same four existing rev8 material names and values',materials==oldmaterials and len(materials)==4 and set(new['materialNames'])==set(materials))
    embedded={f.name(n):n.props() for n in f.objects.values() if n.name=='Material'}
    color_errors={name:max(abs(a-b) for a,b in zip(embedded[name]['DiffuseColor'],record['baseColorLinear'][:3])) for name,record in materials.items()}
    check('Actual embedded FBX colors match rev8 palette',all(e<1e-7 for e in color_errors.values()),color_errors)
    frozen=B.read(OUT/'FrozenInputs.json')
    preserved_hashes={p:B.sha(Path(p))==h for p,h in frozen.items()}
    check('Frozen previous source and packages unchanged',all(preserved_hashes.values()),preserved_hashes)
    final={p.relative_to(B.ROOT).as_posix():B.sha(p) for p in files}
    check('All new inputs stable during audit',initial==final)
    issues=[r['check'] for r in checks if not r['passed']]
    meshes=[{'path':p,'slots':row['orderedMaterialSlots'],'vertices':sum(g['vertexCount'] for g in row['geometry']),
        'triangles':sum(g['polygonCount'] for g in row['geometry']),'boundsPickupLocalUnity':f.bounds([f.paths[p]])} for p,row in newmap.items() if row['geometry']]
    result={'status':'PASS' if not issues else 'FAIL','auditType':'Offline binary FBX comparison; no Blender/Unity/Assets operations',
        'baseModel':'MouseButtons_20261027 V1','newModel':'MouseReference_20261027 V2',
        'inputFilesStable':initial==final,'inputSHA256':final,'newFbxSHA256':f.hash,'checks':checks,'issues':issues,
        'actualNodes':new['modelCount'],'actualMeshes':new['meshCount'],'actualMaterialNames':new['materialNames'],
        'maximumOuterBoundsDeltaMetres':bounds_delta,'meshDetails':meshes,
        'integrationNote':'Keep original root/GUID/Collider/runtime. Update PalmShell renderer to two submesh materials by name (Paper, Graphite); retain all other slots. V2 supersedes V1 visual only; do not add a second mouse.',
        'scopeLimit':'File/contract check only. Source author reports 3mm internal thickness and reference appearance; no added live or geometric-clearance test was performed.'}
    (OUT/'Mouse_Export_Independent_QA.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'status':result['status'],'passed':sum(c['passed'] for c in checks),'checks':len(checks),'issues':issues,'sha256':f.hash,'boundsDelta':bounds_delta,'meshes':[{k:r[k] for k in ['path','vertices','triangles','slots']} for r in meshes]}))
    return not issues


if __name__=='__main__':raise SystemExit(0 if main() else 1)
