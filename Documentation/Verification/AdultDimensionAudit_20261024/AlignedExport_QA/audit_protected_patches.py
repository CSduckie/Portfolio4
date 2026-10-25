"""Protect frozen Adult exports/patches while a separate aligned export is built.

Capture once with --capture. Run without --layout for protected-file hashes only.
Pass --layout only AFTER the new export owner declares that package complete.
No Blender, Unity, Assets or source writes; outputs stay beside this auditor.
"""
from __future__ import annotations

import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import sys

sys.dont_write_bytecode = True
OUT = Path(__file__).resolve().parent
ROOT = OUT.parents[3]
ADULT = Path("ArtSource/SharedRoom/Adult")
NOTEBOOK = ADULT / "NotebookPatch"
OLD_EXPORT = ADULT / "UnityExport"
SLIPPERS = ADULT / "SlippersPatch/Source_Sync.json"
BASELINE = OUT / "Protected_Baseline.json"
LOCAL_FIELDS = (
    "schema", "space", "vertices", "normals", "uv", "submeshes", "bounds",
    "expectedBookLocalScale", "expectedBookLocalPosition", "projectionProxy",
    "preserveRootColliderAndGameplay",
)
NOTEBOOK_FILES = {"Climb_Mesh.json": "Climb", "Islands_Mesh.json": "Islands"}


def digest_bytes(data):
    return hashlib.sha256(data).hexdigest()


def digest_file(path):
    return digest_bytes(path.read_bytes())


def semantic_digest(value):
    return digest_bytes(json.dumps(value, sort_keys=True, separators=(",", ":"),
                                  ensure_ascii=False, allow_nan=False).encode("utf-8"))


def relative(path):
    return path.resolve().relative_to(ROOT.resolve()).as_posix()


def list_files(folder):
    return sorted(relative(p) for p in folder.rglob("*") if p.is_file())


def inventory():
    return {
        "NotebookPatch": list_files(ROOT / NOTEBOOK),
        "SlippersSourceSync": [SLIPPERS.as_posix()],
        "OldUnityExport": list_files(ROOT / OLD_EXPORT),
    }


def snapshot(groups):
    return {p: digest_file(ROOT / p) if (ROOT / p).is_file() else None
            for p in sorted({p for paths in groups.values() for p in paths})}


def local_signature(path):
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    missing = [key for key in LOCAL_FIELDS if key not in data]
    if missing:
        raise ValueError(f"Missing normalized Book-local fields: {missing}: {path}")
    return {
        "fieldSHA256": {key: semantic_digest(data[key]) for key in LOCAL_FIELDS},
        "schema": data["schema"],
        "space": data["space"],
        "vertexCount": len(data["vertices"]),
        "triangleCount": sum(len(s["triangles"]) // 3 for s in data["submeshes"]),
        "expectedBookLocalScale": data["expectedBookLocalScale"],
        "expectedBookLocalPosition": data["expectedBookLocalPosition"],
        "bounds": data["bounds"],
    }


def write_output(path, data):
    path = Path(path).resolve()
    if path.parent != OUT:
        raise ValueError("Auditor outputs must remain in its AlignedExport_QA directory")
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def capture():
    if BASELINE.exists():
        raise FileExistsError("Protected baseline already exists; refusing to replace it")
    groups = inventory()
    if len(groups["OldUnityExport"]) != 11:
        raise ValueError("Expected exactly 11 frozen old UnityExport resources")
    if not groups["NotebookPatch"]:
        raise ValueError("NotebookPatch is missing or empty")
    before = snapshot(groups)
    if any(v is None for v in before.values()):
        raise FileNotFoundError("A protected baseline input is missing")
    local = {name: local_signature(ROOT / NOTEBOOK / name) for name in NOTEBOOK_FILES}
    if inventory() != groups or snapshot(groups) != before:
        raise RuntimeError("Protected inputs changed while capturing baseline")
    report = {
        "schemaVersion": 1,
        "capturedAtUTC": datetime.now(timezone.utc).isoformat(),
        "scope": "Frozen NotebookPatch all files, SlippersPatch/Source_Sync.json, old UnityExport 11 resources only.",
        "newAlignedExportInspected": False,
        "groups": groups,
        "protectedFileCount": len(before),
        "protectedSHA256": before,
        "normalizedNotebookBookLocalSignatures": local,
        "inputFilesStable": True,
        "localSpacePolicy": "World alignment changes room/root poses, never normalized original Book-local mesh arrays, Book local TRS, projection proxy or gameplay preservation fields.",
    }
    write_output(BASELINE, report)
    return report


def walk_strings(value, path="$", parent_key=""):
    if isinstance(value, dict):
        for key, child in value.items():
            yield from walk_strings(child, f"{path}.{key}", key)
    elif isinstance(value, list):
        for index, child in enumerate(value):
            yield from walk_strings(child, f"{path}[{index}]", parent_key)
    elif isinstance(value, str):
        yield path, parent_key, value


def resolve_mesh_reference(value, layout_path):
    value = value.replace("\\", "/")
    p = Path(value)
    candidates = [p] if p.is_absolute() else [layout_path.parent / p, ROOT / p]
    candidates = list(dict.fromkeys(p.resolve() for p in candidates if p.is_file()))
    if len(candidates) != 1:
        raise ValueError(f"Notebook reference missing or ambiguous: {value}")
    candidates[0].relative_to(ROOT.resolve())
    return candidates[0]


def audit(layout_path=None, output_path=None):
    baseline_hash = digest_file(BASELINE)
    baseline = json.loads(BASELINE.read_text(encoding="utf-8"))
    expected = baseline["protectedSHA256"]
    before_groups = inventory()
    before = snapshot(baseline["groups"])
    issues = []
    for group, paths in baseline["groups"].items():
        if before_groups.get(group) != paths:
            issues.append({"type": "protected_inventory_changed", "group": group,
                           "expected": paths, "actual": before_groups.get(group)})
    for p, wanted in expected.items():
        if before.get(p) != wanted:
            issues.append({"type": "protected_hash_changed_or_missing", "path": p,
                           "expected": wanted, "actual": before.get(p)})
    references = []
    patch_manifests = []
    new_inputs = {}
    if layout_path is not None:
        layout_path = Path(layout_path).resolve()
        layout = json.loads(layout_path.read_text(encoding="utf-8-sig"))
        new_inputs[relative(layout_path)] = digest_file(layout_path)
        candidates = []
        for field, key, value in walk_strings(layout):
            filename = value.replace("\\", "/").rsplit("/", 1)[-1]
            if filename in NOTEBOOK_FILES:
                candidates.append((field, value, filename, layout_path))
            elif filename == "Notebook_Manifest.json":
                try:
                    patch_path = resolve_mesh_reference(value, layout_path)
                    new_inputs[relative(patch_path)] = digest_file(patch_path)
                    patch = json.loads(patch_path.read_text(encoding="utf-8-sig"))
                    entries = patch["entries"]
                    kinds = [entry["kind"] for entry in entries]
                    if sorted(kinds) != ["Climb", "Islands"]:
                        raise ValueError(f"Expected exactly Climb and Islands patch entries: {kinds}")
                    patch_manifests.append({"manifestField": field, "resolvedPath": relative(patch_path),
                                            "entryCount": len(entries)})
                    for index, entry in enumerate(entries):
                        mesh_ref = entry["meshFile"]
                        mesh_name = mesh_ref.replace("\\", "/").rsplit("/", 1)[-1]
                        if NOTEBOOK_FILES.get(mesh_name) != entry["kind"]:
                            raise ValueError(f"Unrecognized or mismatched notebook mesh reference: {mesh_ref}")
                        candidates.append((f"{field}->entries[{index}].meshFile", mesh_ref,
                                           mesh_name, patch_path))
                except (ValueError, KeyError, OSError, TypeError) as exc:
                    issues.append({"type": "notebook_patch_manifest_reference_error",
                                   "field": field, "error": str(exc)})
            elif value.lower().endswith(".json") and "notebook" in key.lower() and "normal" in key.lower():
                issues.append({"type": "unrecognized_normalized_notebook_reference",
                               "field": field, "value": value})
        if patch_manifests and {item[2] for item in candidates} != set(NOTEBOOK_FILES):
            issues.append({"type": "notebook_patch_does_not_resolve_both_local_meshes"})
        for field, value, filename, referencing_manifest in candidates:
            try:
                path = resolve_mesh_reference(value, referencing_manifest)
                new_inputs[relative(path)] = digest_file(path)
                actual = local_signature(path)
                original = baseline["normalizedNotebookBookLocalSignatures"][filename]
                changed = [key for key in LOCAL_FIELDS
                           if actual["fieldSHA256"][key] != original["fieldSHA256"][key]]
                references.append({"manifestField": field, "reference": value,
                                   "resolvedPath": relative(path), "kind": NOTEBOOK_FILES[filename],
                                   "bookLocalDataUnchanged": not changed, "changedFields": changed})
                if changed:
                    issues.append({"type": "normalized_book_local_data_changed", "path": relative(path),
                                   "fields": changed})
            except (ValueError, KeyError, OSError) as exc:
                issues.append({"type": "normalized_notebook_reference_error", "field": field,
                               "error": str(exc)})
    after = snapshot(baseline["groups"])
    new_after = {p: digest_file(ROOT / p) if (ROOT / p).is_file() else None for p in new_inputs}
    stable = (before == after and before_groups == inventory() and new_inputs == new_after
              and digest_file(BASELINE) == baseline_hash)
    if not stable:
        issues.append({"type": "audit_inputs_changed_during_read"})
    report = {
        "schemaVersion": 1, "status": "PASS" if not issues else "FAIL",
        "baselinePath": relative(BASELINE), "baselineSHA256": baseline_hash,
        "protectedFileCount": len(expected), "protectedFilesUnchanged": before == expected,
        "protectedInventoryUnchanged": before_groups == baseline["groups"],
        "inputFilesStable": stable, "inputSHA256": {**before, **new_inputs},
        "newAlignedExportInspected": layout_path is not None,
        "referencedNotebookPatchManifests": patch_manifests,
        "normalizedNotebookReferences": references,
        "notebookComparisonPolicy": "Compare original Book-local arrays/TRS/proxy fields only; do not compare or transform room/world poses against old local data.",
        "issues": issues,
    }
    if output_path is not None:
        write_output(output_path, report)
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true", help="Capture immutable baseline once; inspect no new package")
    parser.add_argument("--layout", type=Path, help="Completed new Room_Layout.json; omitted means hashes only")
    parser.add_argument("--output", type=Path, help="Optional QA JSON filename in this auditor directory")
    args = parser.parse_args()
    if args.capture and (args.layout is not None or args.output is not None):
        parser.error("--capture cannot be combined with --layout or --output")
    result = capture() if args.capture else audit(args.layout, args.output)
    print(json.dumps({key: result.get(key) for key in ["status", "protectedFileCount",
                     "protectedFilesUnchanged", "inputFilesStable", "newAlignedExportInspected", "issues"]}, indent=2))
    return 1 if result.get("issues") else 0


if __name__ == "__main__":
    raise SystemExit(main())
