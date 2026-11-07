"""Offline Blender: compare original/current raw floor without saving either."""
import bpy
import hashlib
import json
from pathlib import Path

ROOT = Path('E:/Portfolio4/ArtSource/SharedRoom/Adult/OfficeRevision_20261028')
OLD = ROOT.parent / 'SuitcaseConnected_20261027/MirrorOfLife_Adult_Connected.blend'
NEW = ROOT / 'MirrorOfLife_Adult_OfficeRevision.blend'


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


assert Path(bpy.data.filepath).resolve() == NEW.resolve()
watched = {str(p): sha(p) for p in (OLD, NEW)}
current = bpy.context.scene.objects['Floor_OakPlanks']
with bpy.data.libraries.load(str(OLD), link=False) as (source, target):
    assert 'Floor_OakPlanks' in source.objects
    target.objects = ['Floor_OakPlanks']
original = target.objects[0]
assert original is not None and original != current
a, b = original.data, current.data
same_vertices = len(a.vertices) == len(b.vertices) and all(tuple(x.co) == tuple(y.co) for x, y in zip(a.vertices, b.vertices))
same_edges = len(a.edges) == len(b.edges) and all(tuple(x.vertices) == tuple(y.vertices) for x, y in zip(a.edges, b.edges))
same_polygons = len(a.polygons) == len(b.polygons) and all(tuple(x.vertices) == tuple(y.vertices) for x, y in zip(a.polygons, b.polygons))
same_material_indices = len(a.polygons) == len(b.polygons) and all(x.material_index == y.material_index for x, y in zip(a.polygons, b.polygons))
new_uv = current.data.uv_layers.get('TimberGrain')
checks = {
    'rawVerticesExactlyEqual': same_vertices,
    'rawEdgesExactlyEqual': same_edges,
    'rawPolygonsExactlyEqual': same_polygons,
    'perFaceMaterialIndicesExactlyEqual': same_material_indices,
    'originalUVLayerCountZero': len(original.data.uv_layers) == 0,
    'newTimberUVLayerPresent': bool(new_uv),
    'newFloorHasExactlyFiveScopedMaterials': [m.name for m in current.data.materials] == ['ADULT_Redwood_%02d' % i for i in range(5)],
    'sourceFilesUnchanged': watched == {str(p): sha(p) for p in (OLD, NEW)},
}
report = {'status': 'PASS' if all(checks.values()) else 'FAIL', 'checks': checks,
          'originalSource': str(OLD), 'currentSource': str(NEW),
          'rawVertices': len(b.vertices), 'rawEdges': len(b.edges), 'rawPolygons': len(b.polygons),
          'newUVLoopCount': len(new_uv.data) if new_uv else 0,
          'sourceSHA256': watched,
          'scope': 'Offline Blender library load of actual frozen/current raw meshes; neither source is saved or modified.'}
(ROOT / 'QA/Source_Floor_QA.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report))
assert report['status'] == 'PASS', checks
