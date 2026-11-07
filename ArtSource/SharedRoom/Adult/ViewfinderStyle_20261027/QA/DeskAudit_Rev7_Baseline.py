"""Offline immutable rev7 baseline for the Viewfinder material refinement.

Reads frozen exports only. No bpy, Unity, asset or scene mutation.
"""
from pathlib import Path
import array
import hashlib
import importlib.util
import json
import struct

ROOT = Path('E:/Portfolio4')
ADULT = ROOT / 'ArtSource/SharedRoom/Adult'
BASE = ADULT / 'BedOrientation_20261026/UnityExport'
NOTEBOOK = ADULT / 'NotebookPatch'
OUT = Path(__file__).resolve().parent
PARSER = ROOT / 'Documentation/Verification/AdultCorner_20261023/audit_export_fbx_rev4.py'
spec = importlib.util.spec_from_file_location('readonly_fbx_baseline', PARSER)
parser = importlib.util.module_from_spec(spec)
spec.loader.exec_module(parser)


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def node_hash(nodes):
    h = hashlib.sha256()
    def put(v):
        if isinstance(v, array.array):
            put(v.typecode); put(v.tobytes())
        elif isinstance(v, bytes):
            h.update(b'bytes' + struct.pack('<Q', len(v)) + v)
        elif isinstance(v, (list, tuple)):
            h.update(b'[')
            for item in v: put(item)
            h.update(b']')
        else:
            b = json.dumps(v, ensure_ascii=False, separators=(',', ':')).encode('utf-8')
            h.update(struct.pack('<Q', len(b)) + b)
    def visit(n):
        put(n.name); put(n.values)
        for c in n.children: visit(c)
    for n in nodes: visit(n)
    return h.hexdigest()


def fbx_record(path, layout):
    f = parser.Fbx(path)
    source = {o['exportPath']:o['sourceName'] for o in layout['objects']} if path.name == 'AdultRoom_Static.fbx' else {}
    rows = []
    for p, model in sorted(f.paths.items()):
        n = f.models[model]
        gs = f.geometry[model]
        geometry = []
        for g in gs:
            indices = g.child('PolygonVertexIndex').values[0]
            layers = [x for x in g.children if x.name == 'LayerElementMaterial']
            assignments = []
            for layer in layers:
                a = layer.child('Materials')
                assignments.append({'mapping':layer.child('MappingInformationType').values[0],
                    'reference':layer.child('ReferenceInformationType').values[0],
                    'indicesSHA256':node_hash([a]),
                    'usedSlotIndices':sorted(set(a.values[0]))})
            geometry.append({'vertexCount':len(g.child('Vertices').values[0])//3,
                'polygonCount':sum(i<0 for i in indices),
                'shapeSHA256':node_hash([g.child('Vertices'),g.child('PolygonVertexIndex')]),
                'normalUvSmoothingSHA256':node_hash([x for x in g.children if x.name.startswith(('LayerElementNormal','LayerElementUV','LayerElementSmoothing','LayerElementTangent','LayerElementBinormal'))]),
                'materialAssignments':assignments})
        rows.append({'path':p,'sourceName':source.get(p),'modelType':n.values[2],
            'localProperties':n.props(),'worldMatrixFbx':f.matrix(model).tolist(),
            'orderedMaterialSlots':f.materials[model],'geometry':geometry})
    return {'sha256':f.hash,'fbxVersion':f.version,'modelCount':len(rows),
        'meshCount':sum(bool(r['geometry']) for r in rows),
        'materialNames':sorted({name for r in rows for name in r['orderedMaterialSlots']}),
        'animationSummary':f.animations(),
        'animationPayloadSHA256':node_hash([n for n in f.objects.values() if n.name in {'AnimationStack','AnimationLayer','AnimationCurveNode','AnimationCurve'}]),
        'models':rows}


def main():
    files = sorted(p for p in BASE.rglob('*') if p.is_file())
    notebook_files = sorted(p for p in NOTEBOOK.iterdir() if p.suffix in {'.json','.fbx','.txt'})
    protected = files + notebook_files
    before = {p.relative_to(ROOT).as_posix():sha(p) for p in protected}
    layout = read(BASE/'Room_Layout.json')
    animation = read(BASE/'Furniture_Animations.json')
    material = read(BASE/'Materials.json')['materials']
    data = {'auditType':'Offline FBX/material/protected-manifest baseline; no live apps',
        'baselineRevision':7,'baselinePackage':str(BASE),
        'staticNodeCount':len(layout['objects']),
        'staticMeshCount':sum(o['type']=='MESH' for o in layout['objects']),
        'staticManifestObjects':layout['objects'],
        'protectedManifestFields':{k:layout[k] for k in ['coordinateNote','staticModel','bookPolicy','roofDefaultVisible','optionalRoofSourceName','excludedExportPaths','previewOnlySourceNames','pickups','bookMaterials','dimensionsUnity','existingFloorPolicy','supportSurfaces','relocations','roomInteriorBoundsUnity','mirrorIntegration','playerStartProposal','protectedRootPolicy','coordinateMigration','notebookPatch','slippersIntegration','integrationBaselinePolicy']},
        'animationManifest':animation,'globalMaterials':material,
        'fbx':{p.relative_to(BASE).as_posix():fbx_record(p,layout) for p in files if p.suffix=='.fbx'},
        'notebookManifest':read(NOTEBOOK/'Notebook_Manifest.json'),
        'notebookMaterials':read(NOTEBOOK/'Materials.json')['materials'],
        'notebookGeometry':{kind:{'sha256':sha(NOTEBOOK/(kind+'_Mesh.json')),
            'orderedMaterialSlots':[s['materialName'] for s in read(NOTEBOOK/(kind+'_Mesh.json'))['submeshes']],
            'expectedBookLocalScale':read(NOTEBOOK/(kind+'_Mesh.json'))['expectedBookLocalScale'],
            'expectedBookLocalPosition':read(NOTEBOOK/(kind+'_Mesh.json'))['expectedBookLocalPosition'],
            'projectionProxy':read(NOTEBOOK/(kind+'_Mesh.json'))['projectionProxy']} for kind in ['Climb','Islands']}}
    after = {p.relative_to(ROOT).as_posix():sha(p) for p in protected}
    data['inputFilesStable'] = before == after
    data['inputSHA256'] = after
    assert data['inputFilesStable']
    assert data['staticNodeCount']==942 and data['staticMeshCount']==912
    assert len(animation['parts'])==4
    assert sum(len(r['animationSummary']) for r in data['fbx'].values())==8
    for file,r in data['fbx'].items():
        for row in r['models']:
            for g in row['geometry']:
                for layer in g['materialAssignments']:
                    assert all(0<=i<len(row['orderedMaterialSlots']) for i in layer['usedSlotIndices']), (file,row['path'])
    data['status']='PASS'
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT/'DeskAudit_Rev7_Baseline.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'status':data['status'],'nodes':data['staticNodeCount'],'meshes':data['staticMeshCount'],
        'materials':len(material),'parts':len(animation['parts']),
        'clips':sum(len(r['animationSummary']) for r in data['fbx'].values()),
        'fbxFiles':len(data['fbx']),'protectedFiles':len(after),'inputFilesStable':data['inputFilesStable']}))


if __name__=='__main__':main()
