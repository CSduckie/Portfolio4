import bpy, json, hashlib
from pathlib import Path

source = Path('E:/Portfolio4/ArtSource/SharedRoom/Childhood/MirrorOfLife_ChildhoodRoom.blend')
assert Path(bpy.data.filepath).resolve() == source.resolve()
before_hash = hashlib.sha256(source.read_bytes()).hexdigest()
bpy.context.view_layer.update()
scene = bpy.context.scene

def bounds(objects):
    ps = [o.matrix_world @ v.co for o in objects if o.type == 'MESH' for v in o.data.vertices]
    if not ps:
        return None
    lo = [min(p[i] for p in ps) for i in range(3)]
    hi = [max(p[i] for p in ps) for i in range(3)]
    return {'min': lo, 'max': hi, 'size': [hi[i]-lo[i] for i in range(3)]}

names = ['Desk_Main', 'Chair_Desk', 'Child_Study_Root', 'Child_DeskBookStack_Root',
         'Child_Desk_ExtraBook_04', 'Child_StudyExpansion_Root']
names += ['Child_Desk_NewBook_%02d'%i for i in range(1,7)]
items = {}
for name in names:
    root = scene.objects.get(name)
    if not root:
        continue
    items[name] = {'bounds': bounds([root, *root.children_recursive]),
                   'directChildren': [o.name for o in root.children],
                   'children': [{'name': o.name, 'parent': o.parent.name if o.parent else None,
                                 'type': o.type, 'bounds': bounds([o]),
                                 'worldMatrix': [list(r) for r in o.matrix_world],
                                 'materials': [m.name if m else None for m in o.data.materials] if o.type == 'MESH' else []}
                                for o in [root, *root.children_recursive]]}
out = Path('E:/Portfolio4/Documentation/Verification/ChildToStudent_20261022/StudentStudy')
out.mkdir(parents=True, exist_ok=True)
assert before_hash == hashlib.sha256(source.read_bytes()).hexdigest()
report = {'sourceFile': str(source), 'sourceSHA256': before_hash, 'objects': items}
(out/'Source_Audit.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps({'sourceSHA256': before_hash,
                 'objects': {n: {'bounds': v['bounds'], 'count': len(v['children']),
                                 'directChildren': v['directChildren']} for n,v in items.items()}}))
