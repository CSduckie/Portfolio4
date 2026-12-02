"""Join saved-scene audit to coordinator-provided live inventory; read-only on Assets."""
from pathlib import Path
import json

HERE = Path(__file__).resolve().parent
path = HERE / 'Inventory_ReadAudit.json'
data = json.loads(path.read_text(encoding='utf-8'))

def included(row):
    return (row['component'] == 'LabInteractable'
            and row['activeInHierarchy'] is not False
            and (row['kind'] in ('Acquire', 'Move', 'Cane')
                 or 'ElderBookClue' in row['components']))

def names(level, row):
    leaf = row['path'].rsplit('/', 1)[-1]
    item = row['itemId']
    if leaf.startswith('BuildingBlock_'):
        form = 'Cube' if '_Cube_' in leaf else 'Ramp'
        number = int(leaf[-2:])
        colors = {('Cube', 1): ('青色', 'Cyan'), ('Cube', 2): ('蜂蜜黄', 'Honey'),
                  ('Ramp', 1): ('薄荷绿', 'Mint'), ('Ramp', 2): ('杏色', 'Apricot'),
                  ('Ramp', 3): ('蓝色', 'Blue')}
        zh, en = colors[(form, number)]
        return (f'{zh}{"方形积木" if form == "Cube" else "三角积木"}',
                f'{en} {"Cube Block" if form == "Cube" else "Triangular Ramp Block"}')
    if leaf.startswith('BookProjector_'):
        return ('投影笔记本（攀爬）', 'Projection Notebook — Climb') if leaf.endswith('Climb') else ('投影笔记本（岛屿）', 'Projection Notebook — Islands')
    if leaf.startswith('ProjectionBlock_'):
        return ('投影笔记本（长）', 'Projection Notebook — Long') if leaf.endswith('_Long') else ('投影笔记本（加长）', 'Projection Notebook — Longer')
    if leaf == 'BookAnnotations':
        return '批注书', 'Annotated Book'
    if item and item.startswith('student_weight_'):
        n = item[-1]
        return f'书堆 {n}', f'Book Stack {n}'
    if level == 4 and item == 'baseball_bat':
        return '拐杖（继承棒球棍身份）', 'Walking Cane (Inherited Bat Identity)'
    return {
        'bubble_wand': ('泡泡棒', 'Bubble Wand'),
        'game_console': ('游戏机', 'Game Console'),
        'lighter': ('打火机', 'Lighter'),
        'baseball_bat': ('棒球棍', 'Baseball Bat'),
        'suitcase': ('工作行李箱', 'Work Suitcase') if level == 3 else ('行李箱', 'Suitcase'),
        'mouse': ('鼠标', 'Computer Mouse'),
        'work_documents': ('工作资料', 'Work Documents'),
    }[item]

core = []
comparisons = []
for level in range(1, 5):
    new = next(s for s in data['scenes'] if s['level'] == level and s['family'] == 'WallProjection')
    old = next(s for s in data['scenes'] if s['level'] == level and s['family'] == 'Prototype')
    live_path = HERE / f'Level{level}WallProjectionTestScene.Inventory.json'
    live = json.loads(live_path.read_text(encoding='utf-8-sig'))
    live_by_path = {r['path'].lstrip('/'): r for r in live['items']}
    new_rows = [r for r in new['interactions'] if included(r)]
    old_rows = [r for r in old['interactions'] if included(r)]
    def key(row):
        return row['path'].rsplit('/', 1)[-1], row['itemId']
    new_keys = {key(r) for r in new_rows}
    old_keys = {key(r) for r in old_rows}
    comparisons.append({
        'level': level, 'prototypeCoreCount': len(old_rows), 'wallProjectionCoreCount': len(new_rows),
        'prototypeOnlyUnmatched': [r['path'] for r in old_rows if key(r) not in new_keys],
        'wallProjectionOnly': [r['path'].lstrip('/') for r in new_rows if key(r) not in old_keys],
        'note': 'BubbleWand moved from Level01Items into the cabinet; same prop identity.' if level == 1 else None,
    })
    for row in sorted(new_rows, key=lambda r: r['path']):
        p = row['path'].lstrip('/')
        actual = live_by_path.get(p)
        if actual is None:
            candidates = [r for r in live['items'] if r['path'].startswith('_Room3D/')
                          and r['path'].rsplit('/', 1)[-1] == p.rsplit('/', 1)[-1]
                          and (not row['itemId'] or row['itemId'] in r['itemIds'])]
            assert len(candidates) == 1, (p, [r['path'] for r in candidates])
            actual = candidates[0]
            p = actual['path']
        assert actual is not None, p
        assert actual['active'] is True, p
        zh, en = names(level, row)
        renderers = [r for r in actual['renderers'] if r['active'] and r['enabled']]
        assert renderers, p
        core.append({
            'captureKey': f'Level{level:02d}/{p.rsplit("/", 1)[-1]}',
            'level': level, 'scene': new['scene'], 'path': p,
            'itemId': row['itemId'], 'nameZh': zh, 'nameEn': en,
            'kind': row['kind'], 'activeConfirmedByCoordinatorInventory': actual['active'],
            'captureTargetRecommendation': 'Capture active visible renderer descendants of this exact interaction root; omit disabled legacy renderers and outline effects.',
            'visibleRendererPaths': [r['path'] for r in renderers],
            'visibleMeshes': [r['mesh'] for r in renderers],
            'sourceFile': row['sourceFile'], 'sourceLine': row['sourceLine'],
            'fileAuditPathMayOmitStrippedPrefabAncestors': row['path'],
            'liveInventoryEvidence': str(live_path.relative_to(HERE.parent.parent.parent)).replace('\\', '/'),
        })

assert len(core) == 26
assert [sum(r['level'] == x for r in core) for x in range(1, 5)] == [6, 7, 7, 6]
assert not any(r['prototypeOnlyUnmatched'] for r in comparisons)
data['finalUserScope'] = 'Only pickup, inventory, and quest props; excludes decorative inspection targets, cabinets/drawers, NPCs, doors, switches, and other mechanisms.'
data['coreCaptureTargets'] = core
data['coreCountsByLevel'] = {'Level01': 6, 'Level02': 7, 'Level03': 7, 'Level04': 6, 'total': 26}
data['prototypeCoverageComparison'] = comparisons
data['prototypeSupplementRequired'] = False
data['identityNotes'] = [
    'Capture keys use level plus physical hierarchy target, never itemId alone.',
    'Two Adult projection books share book identity; seven block/notebook Move targets have no serialized itemId.',
    'Elder walking cane retains baseball_bat inventory identity and is visually distinct from younger bat props.',
    'Student weight IDs are book stacks. InventoryItemCatalog only merges their HUD stack type, not physical variants.',
    'Elder BookAnnotations has Inspect kind plus ElderBookClue and is included as a quest prop.',
    'Disabled test_token/lab instructions and retired student carryover models do not expand the requested scope.',
    'Portable suitcase/weight and work-suitcase runtime forms reuse these item identities; no additional saved-scene prop identity found.',
    'Cabinet-contained BubbleWand and Student GameLighter are active in coordinator live inventory, resolving stripped-prefab uncertainty in raw file audit.',
]
data['flowEvidence'] = {
    'currentSceneAtStartReportedByCoordinator': 'Assets/_MirrorOfLife/Scenes/Tests/Level2WallProjectionTestScene.unity',
    'newFlow': [
        {'file': 'Assets/_MirrorOfLife/Scenes/Tests/Level1WallProjectionTestScene.unity', 'line': 18908, 'nextSceneName': 'Level2WallProjectionTestScene'},
        {'file': 'Assets/_MirrorOfLife/Scenes/Tests/Level2WallProjectionTestScene.unity', 'line': 25477, 'nextSceneName': 'Level3WallProjectionTestScene'},
        {'file': 'Assets/_MirrorOfLife/Scenes/Tests/Level3WallProjectionTestScene.unity', 'line': 11674, 'nextSceneName': 'Level4WallProjectionTestScene'},
    ],
    'buildSettings': 'ProjectSettings/EditorBuildSettings.asset',
    'caveat': 'Both old and new scene families remain enabled. The new chain is current capture scope, not a claim of a unique shipping build entry.',
}
path.write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps({'coreCount': len(core), 'prototypeSupplementRequired': False, 'counts': data['coreCountsByLevel']}, ensure_ascii=True))
