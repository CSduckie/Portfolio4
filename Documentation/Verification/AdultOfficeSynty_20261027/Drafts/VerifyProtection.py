"""Read-only Level03 Synty art protection audit. Python 3, standard library only.
Usage: python VerifyProtection.py BEFORE AFTER ArtInstallAudit.json REPORT --project E:/Portfolio4
Consumes the builder's root/presentationChanges/childAppend receipt directly.
The builder's other receipt fields are not treated as permission to alter gameplay.
"""
import argparse
import copy
import hashlib
import json
import re
from pathlib import Path

OLD_ROOT = '_MirrorWorld/_AdultOffice_Level03'
NEW_ROOT = '_MirrorWorld/_AdultOfficeSynty_Level03'
ROUTE = '_MirrorWorld/Level03_Adult/'
ALLOWED_TYPES = {'UnityEngine.GameObject', 'UnityEngine.Transform',
                 'UnityEngine.MeshFilter', 'UnityEngine.MeshRenderer', 'UnityEngine.TextMesh'}
MISSING = object()


def load(path):
    return json.loads(Path(path).read_text(encoding='utf-8-sig'))


def sha(path):
    h = hashlib.sha256()
    with open(path, 'rb') as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b''):
            h.update(block)
    return h.hexdigest()


def first_differences(a, b, prefix='', limit=10):
    result = []
    def visit(x, y, p):
        if len(result) >= limit or x == y:
            return
        if isinstance(x, dict) and isinstance(y, dict):
            for k in sorted(set(x) | set(y)):
                visit(x.get(k, MISSING), y.get(k, MISSING), p + '/' + str(k))
        elif isinstance(x, list) and isinstance(y, list) and len(x) == len(y):
            for i, (v, w) in enumerate(zip(x, y)):
                visit(v, w, p + '/' + str(i))
        else:
            result.append(p or '/')
    visit(a, b, prefix)
    return result


def allowed_visual_field(key, record, path):
    if not key.split('::')[0].startswith(ROUTE):
        return False
    kind = record.get('type')
    if kind == 'UnityEngine.MeshRenderer':
        return (len(path) == 3 and path[:2] == ['raw', 'MeshRenderer'] and
                path[2] in ('m_Materials', 'm_Enabled', 'm_CastShadows', 'm_ReceiveShadows')) or (
                len(path) == 2 and path[0] == 'refs' and
                re.fullmatch(r'm_Materials\.Array\.data\[\d+\]', path[1]) is not None)
    if kind == 'UnityEngine.MeshFilter':
        return path in (['raw', 'MeshFilter', 'm_Mesh'], ['refs', 'm_Mesh'])
    return False


def normalize_raw(value):
    # Exactly the same transient-instance normalization as MCP Capture, not a float tolerance.
    if isinstance(value, dict):
        return {k: 0 if k == 'instanceID' else normalize_raw(v) for k, v in value.items()}
    if isinstance(value, list):
        return [normalize_raw(v) for v in value]
    return value


def receipt_deltas(audit, original, errors):
    deltas = []
    for entry in audit.get('presentationChanges', []):
        key = entry['recordKey']
        if key not in original:
            errors.append({'error': 'receipt targets non-original component', 'key': key})
            continue
        before = normalize_raw(entry['rawBefore'])
        after = normalize_raw(entry['rawAfter'])
        if before != original[key]['raw']:
            errors.append({'error': 'receipt rawBefore differs from baseline', 'key': key})
            continue
        if key == OLD_ROOT + '::GameObject':
            expected = copy.deepcopy(before)
            expected['GameObject']['m_IsActive'] = False
            if after != expected or entry['allowedFields'] != ['m_IsActive']:
                errors.append({'error': 'old root receipt exceeds active=false', 'key': key})
            continue
        if set(before) != set(after) or len(before) != 1:
            errors.append({'error': 'receipt changes raw component type', 'key': key})
            continue
        body = next(iter(before))
        for field in sorted(set(before[body]) | set(after[body])):
            old, new = before[body].get(field, MISSING), after[body].get(field, MISSING)
            if old == new:
                continue
            if field not in entry['allowedFields']:
                errors.append({'error': 'receipt changed undeclared field', 'key': key, 'field': field})
            delta = {'key': key, 'path': ['raw', body, field]}
            if old is not MISSING: delta['before'] = old
            if new is not MISSING: delta['after'] = new
            deltas.append(delta)
        original_refs = {k: v for k, v in original[key]['refs'].items()
                         if k == 'm_Mesh' or k.startswith('m_Materials.Array.data[')}
        if entry.get('refsBefore', {}) != original_refs:
            errors.append({'error': 'receipt visual refsBefore differs from baseline', 'key': key})
        old_refs, new_refs = entry.get('refsBefore', {}), entry.get('refsAfter', {})
        for field in sorted(set(old_refs) | set(new_refs)):
            if old_refs.get(field, MISSING) == new_refs.get(field, MISSING):
                continue
            delta = {'key': key, 'path': ['refs', field]}
            if field in old_refs: delta['before'] = old_refs[field]
            if field in new_refs: delta['after'] = new_refs[field]
            deltas.append(delta)
    return deltas


def verify(before, after, audit, project):
    errors, changed, applied = [], [], []
    original, current = before['objects'], after['objects']
    new_root = audit.get('root', '')
    if new_root != NEW_ROOT:
        errors.append({'error': 'receipt root must be the agreed Synty root', 'value': new_root})
    if new_root == OLD_ROOT or new_root + '::GameObject' in original:
        errors.append({'error': 'newRoot is not new', 'value': new_root})
    if errors:
        return {'passed': False, 'errors': errors}
    expected = copy.deepcopy(original)
    old_key = OLD_ROOT + '::GameObject'
    if old_key not in expected:
        errors.append({'error': 'old art root missing from baseline'})
    else:
        expected[old_key]['raw']['GameObject']['m_IsActive'] = False

    # Existing children keep their exact order and identity. Only append the new art root.
    parent_key = '_MirrorWorld::UnityEngine.Transform[0]'
    if audit.get('childAppend') != {'recordKey': parent_key, 'field': 'm_Children', 'appendedPath': new_root}:
        errors.append({'error': 'receipt childAppend does not match the single allowed new root'})
    refs = expected[parent_key]['refs']
    children = [k for k in refs if re.fullmatch(r'm_Children\.Array\.data\[\d+\]', k)]
    next_child = 'm_Children.Array.data[%d]' % len(children)
    if next_child in refs:
        errors.append({'error': 'baseline child indices are not contiguous'})
    else:
        refs[next_child] = 'scene:' + new_root + '::UnityEngine.Transform[0]'

    seen = set()
    for delta in receipt_deltas(audit, original, errors):
        key, field = delta.get('key', ''), delta.get('path', [])
        token = (key, tuple(field))
        if token in seen:
            errors.append({'error': 'duplicate receipt field', 'key': key, 'path': field})
            continue
        seen.add(token)
        record = expected.get(key)
        if not record or not allowed_visual_field(key, record, field):
            errors.append({'error': 'receipt exceeds 2D renderer/mesh boundary', 'key': key, 'path': field})
            continue
        node = record
        try:
            for segment in field[:-1]:
                node = node[segment]
            actual_old = node.get(field[-1], MISSING)
            declared_old = delta.get('before', MISSING)
            if actual_old != declared_old:
                raise ValueError('receipt before value does not match baseline')
            if 'after' in delta:
                node[field[-1]] = delta['after']
            elif field[0] == 'refs':
                node.pop(field[-1], None)
            else:
                raise ValueError('cannot remove a raw serialized field')
            applied.append({'key': key, 'path': field})
        except (KeyError, TypeError, ValueError) as exc:
            errors.append({'error': str(exc), 'key': key, 'path': field})

    for key, record in expected.items():
        if key not in current:
            errors.append({'error': 'original object/component removed', 'key': key})
        elif record != current[key]:
            errors.append({'error': 'unapproved original change', 'key': key,
                           'fields': first_differences(record, current[key])})
        if key in current and original[key] != current[key]:
            changed.append(key)

    additions = sorted(set(current) - set(original))
    for key in additions:
        obj_path = key.split('::')[0]
        record = current[key]
        if not (obj_path == new_root or obj_path.startswith(new_root + '/')):
            errors.append({'error': 'new component outside new art root', 'key': key})
        if record['type'] not in ALLOWED_TYPES:
            errors.append({'error': 'new art contains behavior/physics/light', 'key': key, 'type': record['type']})
        if record['type'] == 'UnityEngine.MeshRenderer':
            raw = record['raw']['MeshRenderer']
            if raw.get('m_CastShadows') != 0 or raw.get('m_ReceiveShadows') is not False:
                errors.append({'error': 'new 2D art casts/receives shadows', 'key': key})
            if raw.get('m_RenderingLayerMask', 1) & 4:
                errors.append({'error': 'new 2D art receives room-only layer 4 lights', 'key': key})
            for ref, value in record['refs'].items():
                if ref.startswith('m_Materials.Array.data[') and value == 'null':
                    errors.append({'error': 'missing new material', 'key': key, 'field': ref})
        if record['type'] == 'UnityEngine.MeshFilter' and record['refs'].get('m_Mesh', 'null') == 'null':
            errors.append({'error': 'missing new mesh', 'key': key})
    if new_root + '::GameObject' not in current:
        errors.append({'error': 'new art root not present'})
    elif current[new_root + '::GameObject']['raw']['GameObject']['m_IsActive'] is not True:
        errors.append({'error': 'new art root is inactive'})

    for key, pose in before['poses'].items():
        if pose != after['poses'].get(key, MISSING):
            errors.append({'error': 'original pose changed', 'key': key,
                           'fields': first_differences(pose, after['poses'].get(key, MISSING))})
    for section in ('books', 'renderSettings', 'savedRenderAndLightmapSettings'):
        if before[section] != after[section]:
            errors.append({'error': 'protected section changed', 'section': section,
                           'fields': first_differences(before[section], after[section])})
    if before['scene'] != after['scene'] or after.get('dirty') is not False:
        errors.append({'error': 'after must be clean saved same scene', 'scene': after.get('scene'), 'dirty': after.get('dirty')})
    scene_path = project / after['scene']
    if not scene_path.is_file() or sha(scene_path) != after['savedSceneSha256'].lower():
        errors.append({'error': 'current saved scene does not match after snapshot SHA'})

    # Dependency capture may stop listing unused old art, so verify its actual file on disk.
    for path, digest in before['protectedFiles'].items():
        file = project / path
        if not file.is_file() or sha(file) != digest.lower():
            errors.append({'error': 'protected file changed/missing', 'path': path})
    protected_folders = ('Assets/_MirrorOfLife/Scripts/Runtime/', 'Assets/_MirrorOfLife/Data/',
                         'Assets/_MirrorOfLife/Scenes/', 'ProjectSettings/', 'Packages/')
    for path in set(after['protectedFiles']) - set(before['protectedFiles']):
        if path.startswith(protected_folders):
            errors.append({'error': 'new file in protected code/data/scene/settings folder', 'path': path})
    return {'passed': not errors, 'baselineUtc': before['utc'], 'afterUtc': after['utc'],
            'baselineSceneSha256': before['savedSceneSha256'], 'afterSceneSha256': after['savedSceneSha256'],
            'originalRecords': len(original), 'approvedVisualFields': applied,
            'changedOriginalKeys': changed, 'newRoot': new_root, 'newRecords': len(additions),
            'protectedFileCount': len(before['protectedFiles']), 'errors': errors,
            'scope': 'Saved structural/file protection only; not a Play or visual-quality result.'}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('before'); parser.add_argument('after'); parser.add_argument('audit'); parser.add_argument('report')
    parser.add_argument('--project', default='.')
    args = parser.parse_args()
    report = verify(load(args.before), load(args.after), load(args.audit), Path(args.project).resolve())
    Path(args.report).write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps({'passed': report['passed'], 'errors': len(report['errors']), 'report': args.report}, ensure_ascii=False))
    raise SystemExit(0 if report['passed'] else 1)


if __name__ == '__main__':
    main()
