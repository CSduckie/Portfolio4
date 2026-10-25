"""Read-only background Blender audit; never saves the source file."""
import bpy
import json
from pathlib import Path

def bounds(objects):
    points = [o.matrix_world @ v.co for o in objects if o.type == 'MESH'
              for v in o.data.vertices]
    if not points:
        return None
    lo = [min(p[i] for p in points) for i in range(3)]
    hi = [max(p[i] for p in points) for i in range(3)]
    return {'min': lo, 'max': hi, 'size': [hi[i]-lo[i] for i in range(3)]}

scene = bpy.context.scene
bpy.context.view_layer.update()
objects = []
for obj in scene.objects:
    objects.append({'name': obj.name, 'type': obj.type,
                    'parent': obj.parent.name if obj.parent else None,
                    'localPosition': list(obj.location),
                    'worldPosition': list(obj.matrix_world.translation),
                    'worldMatrix': [list(r) for r in obj.matrix_world],
                    'rotationEuler': list(obj.rotation_euler), 'scale': list(obj.scale),
                    'dimensions': list(obj.dimensions),
                    'bounds': bounds([obj]),
                    'treeBounds': bounds([obj, *obj.children_recursive]),
                    'properties': {key: str(obj[key]) for key in obj.keys()}})
result = {'filepath': bpy.data.filepath, 'scene': scene.name,
          'objectCount': len(scene.objects), 'allGeometryBounds': bounds(scene.objects),
          'sceneProperties': {key: str(scene[key]) for key in scene.keys()},
          'objects': objects}
path = Path('E:/Portfolio4/Documentation/Verification/ChildhoodRefinement_20261022/Template_Before.json')
path.parent.mkdir(parents=True, exist_ok=True)
path.write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
print('TEMPLATE_AUDIT ' + str(path) + ' objects=' + str(len(scene.objects)))
