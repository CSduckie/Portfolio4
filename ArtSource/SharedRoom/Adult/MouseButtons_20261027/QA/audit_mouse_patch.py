"""Independent offline mouse-only FBX comparison; writes only QA files."""
from pathlib import Path
import importlib.util
import json
import numpy as np

OUT=Path(__file__).resolve().parent
spec=importlib.util.spec_from_file_location('mouse_baseline_helpers',OUT/'inspect_mouse_baseline.py')
M=importlib.util.module_from_spec(spec);spec.loader.exec_module(M)
B=M.B
ROOT=OUT.parent
PACKAGE=ROOT/'UnityExport'


def main():
    inputs=sorted(p for p in PACKAGE.rglob('*') if p.is_file())
    before={p.relative_to(B.ROOT).as_posix():B.sha(p) for p in inputs}
    baseline=B.read(OUT/'Mouse_Rev8_Baseline.json')
    patch=B.read(PACKAGE/'Mouse_Patch.json')
    material_reference=B.read(PACKAGE/'Mouse_Materials.json')
    f=B.parser.Fbx(PACKAGE/patch['model'])
    oldf=B.parser.Fbx(Path(baseline['modelPath']))
    layout=B.read(M.PACKAGE/'Room_Layout.json')
    new_record=B.fbx_record(PACKAGE/patch['model'],layout)
    old_record=baseline['fbxFullFingerprint']
    old={r['path']:r for r in old_record['models']}
    new={r['path']:r for r in new_record['models']}
    expected={'AssetRoot/Adult_Mouse_Button_0.001','AssetRoot/Adult_Mouse_Button_1.001'}
    checks=[]
    def check(name,ok,details=None):
        checks.append({'check':name,'passed':bool(ok),**({'details':details} if details is not None else {})})
    check('Exactly original six paths and hierarchy, five mesh nodes',set(old)==set(new) and new_record['modelCount']==6 and new_record['meshCount']==5)
    check('All original local properties, pivot, world matrices and node types exact',all(old[p]['localProperties']==new[p]['localProperties'] and old[p]['worldMatrixFbx']==new[p]['worldMatrixFbx'] and old[p]['modelType']==new[p]['modelType'] for p in old))
    check('FBX units and axis settings unchanged',f.top['GlobalSettings'].props()==oldf.top['GlobalSettings'].props())
    check('No added animation',not new_record['animationSummary'])
    changed=[p for p in old if old[p]['geometry']!=new[p]['geometry']]
    check('Only Button_0 and Button_1 evaluated geometry changed',set(changed)==expected,changed)
    unchanged=[p for p in old if old[p]['geometry'] and p not in expected]
    check('Base, PalmShell and Scroll vertices/topology/normals/UV/material indices exact',len(unchanged)==3 and all(old[p]['geometry']==new[p]['geometry'] for p in unchanged),unchanged)
    check('All material slot names and counts retained',all(old[p]['orderedMaterialSlots']==new[p]['orderedMaterialSlots'] for p in old))
    used_valid=all(layer['usedSlotIndices']==[0] for r in new.values() for g in r['geometry'] for layer in g['materialAssignments'])
    check('All five meshes use only original material slot zero',used_valid)
    slotmap={r['exportPath']:r['materialSlots'] for r in patch['rendererMaterials']}
    check('Patch renderer-material manifest matches actual FBX',len(slotmap)==5 and all(slotmap[p]==r['orderedMaterialSlots'] for p,r in new.items() if r['geometry']))
    oldbounds=baseline['overallBoundsInPickupLocalUnity'];newbounds=f.bounds()
    outererror=B.parser.bounds_error(oldbounds,newbounds)
    check('Overall pickup-local outer bounds unchanged within 1 micrometre',outererror<1e-6,{'maximumErrorMetres':outererror,'actualBounds':newbounds})
    interface=baseline['pickupManifestRecord']
    check('Pickup root, position, rotation, scale, pivot and interface manifest exact',patch['pickupInterface']==interface and patch['unchangedInterface'] is True)
    check('Actual local bounds agree with retained interface manifest',B.parser.bounds_error(newbounds,interface['localBoundsUnity'])<1e-6)
    check('Patch contains exactly the two declared source mesh changes',set(patch['changedObjects'])=={'Adult_Mouse_Button_0','Adult_Mouse_Button_1'})
    button_rows=[]
    olddetails={r['path']:r for r in baseline['meshDetails']}
    for path in sorted(expected):
        bounds=f.bounds([f.paths[path]]);previous=olddetails[path]['boundsInPickupLocalUnity']
        geom=new[path]['geometry'][0]
        points=f.model_points_unity(f.paths[path])
        inside=all(float(points[:,i].min())>=newbounds['minimumUnity'][axis]-1e-7 and float(points[:,i].max())<=newbounds['maximumUnity'][axis]+1e-7 for i,axis in enumerate('xyz'))
        button_rows.append({'path':path,'oldBoundsPickupLocalUnity':previous,'newBoundsPickupLocalUnity':bounds,
            'newVertices':geom['vertexCount'],'newTriangles':geom['polygonCount'],
            'lengthRatioX':bounds['sizeUnity']['x']/previous['sizeUnity']['x'],
            'widthRatioZ':bounds['sizeUnity']['z']/previous['sizeUnity']['z'],
            'insideOverallBounds':inside,
            'verticalAabbNote':'Y AABB follows the curved/sloped shell; it is not material thickness. Source nominal thickness is 5 mm.'})
    check('Both actual button footprints smaller and still inside unchanged mouse bounds',all(r['lengthRatioX']<1 and r['widthRatioZ']<1 and r['insideOverallBounds'] for r in button_rows),button_rows)
    check('Both button lengths are 65 mm in pickup-local Unity X',all(abs(r['newBoundsPickupLocalUnity']['sizeUnity']['x']-.065)<1e-6 for r in button_rows))
    material_by_name={r['name']:r for r in material_reference['materials']}
    baseline_material={r['name']:r for r in baseline['currentRev8MouseMaterialRecords']}
    check('Mouse_Materials is exact existing rev8 four-material reference',material_reference['referenceOnly'] is True and material_by_name==baseline_material)
    embedded={f.name(n):n.props() for n in f.objects.values() if n.name=='Material'}
    embedded_rows=[]
    for name,r in material_by_name.items():
        p=embedded[name]
        color_error=max(abs(x-y) for x,y in zip(p['DiffuseColor'],r['baseColorLinear'][:3]))
        embedded_rows.append({'name':name,'diffuseColorLinear':p['DiffuseColor'],'maximumColorErrorVersusRev8':color_error,
            'reflectionFactor':p['ReflectionFactor'][0],'expectedMetallic':r['metallic'],
            'emissiveFactor':p['EmissiveFactor'][0],'expectedEmissionStrength':r['emissionStrength']})
    check('Four embedded FBX colors updated to rev8 palette, no historical color regression',set(embedded)==set(material_by_name) and all(r['maximumColorErrorVersusRev8']<1e-7 and abs(r['reflectionFactor']-r['expectedMetallic'])<1e-7 and abs(r['emissiveFactor']-r['expectedEmissionStrength'])<1e-7 for r in embedded_rows),embedded_rows)
    check('New FBX SHA matches patch declaration',f.hash==patch['sha256'])
    frozen=B.read(OUT/'Frozen_Rev8_Hashes.json')
    frozen_results={p:B.sha(Path(p))==h for p,h in frozen.items()}
    check('Frozen rev8 source and eleven package files unchanged',len(frozen_results)==12 and all(frozen_results.values()),frozen_results)
    check('Independent baseline eleven frozen package hashes remain unchanged',all(B.sha(B.ROOT/p)==h for p,h in baseline['inputSHA256'].items()))
    check('No mouse visual was baked into frozen static room',not any(r['sourceName']=='Adult_Pickup_mouse' or r['sourceName'].startswith('Adult_Mouse_') for r in layout['objects']))
    after={p.relative_to(B.ROOT).as_posix():B.sha(p) for p in inputs}
    check('All patch inputs stable during audit',before==after)
    issues=[r['check'] for r in checks if not r['passed']]
    result={'status':'PASS' if not issues else 'FAIL','auditType':'Independent offline FBX comparison; no Blender/Unity/Assets operations',
        'inputFilesStable':before==after,'inputSHA256':after,'newFbxSHA256':f.hash,'baselineFbxSHA256':oldf.hash,
        'checks':checks,'issues':issues,'actualNodeCount':new_record['modelCount'],'actualMeshCount':new_record['meshCount'],
        'changedGeometryPaths':changed,'buttons':button_rows,'overallBoundsInPickupLocalUnity':newbounds,
        'maximumOuterBoundsDeltaMetres':outererror,'embeddedMaterialComparison':embedded_rows,
        'coordinateConvention':baseline['coordinateConvention'],
        'scopeLimits':['Source shell-clearance sampling is reported separately in Button_Surface_Clearance.json and was not repeated with live tools.','No Unity scene/importer/runtime behavior was changed or tested. Existing GUIDs/colliders/components/material asset references must be retained during coordinator import.']}
    (OUT/'Mouse_Export_Independent_QA.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'status':result['status'],'passed':sum(r['passed'] for r in checks),'checks':len(checks),'issues':issues,'hash':f.hash,'outerBoundsDelta':outererror,'buttons':[{'name':r['path'],'vertices':r['newVertices'],'triangles':r['newTriangles'],'size':r['newBoundsPickupLocalUnity']['sizeUnity'],'lengthRatio':r['lengthRatioX'],'widthRatio':r['widthRatioZ']} for r in button_rows]}))
    return not issues


if __name__=='__main__':raise SystemExit(0 if main() else 1)
