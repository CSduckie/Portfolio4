"""Revision5 Elder template audit; file reads and Revision5 report writes only.

The original 94 template meshes keep mesh/UV/modifier/material hashes. Relative
to the frozen revision4 report, exactly 17 WritingDesk_* meshes and Chair_Desk
receive the independently specified Dwhite; the other 76 records stay unchanged.
No live Blender/Unity, source edits, binary-FBX checks or earlier report writes.

The delivered authorizedTransformExceptions.revision5Relocation schema is
cross-checked with the separate Revision_Changes report. Neither declaration
supplies the independently authorized numeric target used for matrix checks.
"""
from pathlib import Path
import argparse
import hashlib
import json
import numpy as np

HERE = Path(__file__).resolve().parent
V1 = HERE.parent
PROJECT = V1.parents[2]
FROZEN_V4 = (PROJECT / "ArtSource/SharedRoom/Elder/"
             "Revision_BeforeAdultCornerAlignment/Verification/Template_Inheritance.json")
TOL = 1e-5


def read(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def translation(x, y, z):
    matrix = np.eye(4)
    matrix[:3, 3] = [x, y, z]
    return matrix


def approved_revision5_delta():
    """Independent constants supplied by the parent, not report-derived values."""
    rz_plus_90 = np.array([[0, -1, 0, 0], [1, 0, 0, 0],
                           [0, 0, 1, 0], [0, 0, 0, 1]], dtype=float)
    return (translation(2.15, -.40, 0) @ rz_plus_90
            @ translation(5.779469013, -6.632641792, 0))


def transformed_bounds(bounds, matrix):
    """An exact +/-90-degree turn maps the frozen AABB to the new AABB."""
    lo, hi = bounds["min"], bounds["max"]
    points = np.array([[x, y, z, 1]
                       for x in (lo[0], hi[0])
                       for y in (lo[1], hi[1])
                       for z in (lo[2], hi[2])], dtype=float)
    moved = (matrix @ points.T).T[:, :3]
    return {"min": moved.min(axis=0).tolist(), "max": moved.max(axis=0).tolist()}


def verify_relocation_metadata(report, changes, frozen_v4, delta, desk_names, check, close):
    """Validate the actual delivered nested schema against independent constants."""
    results = []

    def require(ok, label):
        results.append(bool(ok))
        check(ok, label)

    metadata = report.get("authorizedTransformExceptions", {}).get("revision5Relocation")
    require(isinstance(metadata, dict) and bool(metadata),
            "Nested revision5Relocation metadata is explicitly present")
    if not isinstance(metadata, dict):
        return False
    require(set(metadata) == {"deskAndChairDeltaWorldBlender", "request",
                              "preserveOriginalMeshUvModifierMaterial"},
            "Revision5 relocation uses the exact delivered metadata schema")
    require(close(metadata.get("deskAndChairDeltaWorldBlender", []), delta),
            "Declared revision5 desk/chair delta matches independent Dwhite")
    require(metadata.get("preserveOriginalMeshUvModifierMaterial") is True,
            "Revision5 explicitly preserves original mesh/UV/modifier/material data")
    require(changes.get("revision") == 5, "Companion changes report explicitly declares revision5")
    require(Path(changes.get("previousVersionFolder", "")).resolve()
            == FROZEN_V4.parent.parent.resolve(),
            "Companion changes use the exact frozen revision4 folder")
    require(isinstance(metadata.get("request"), str) and bool(metadata["request"])
            and metadata["request"] == changes.get("userRequest"),
            "Nested relocation request agrees with companion changes report")
    require(close(changes.get("whiteDeskDeltaWorldBlender", []), delta),
            "Companion white-desk delta matches independent Dwhite")
    require(metadata.get("deskAndChairDeltaWorldBlender")
            == changes.get("whiteDeskDeltaWorldBlender"),
            "Both revision5 metadata files declare the same numeric desk/chair delta")
    require(changes.get("allExistingGeometryMaterialHashesUnchanged") is True,
            "Companion changes declare existing geometry/material preservation")
    inherited_names = {row["sourceName"] for row in frozen_v4["objects"]}
    moved = [row for row in changes.get("changedObjects", [])
             if row.get("name") in inherited_names]
    require(len(moved) == 18 and {row["name"] for row in moved} == desk_names | {"Chair_Desk"},
            "Companion changed-object list contains only the18 authorized inherited meshes")
    frozen_rows = {row["sourceName"]: row for row in frozen_v4["objects"]}
    current_rows = {row["sourceName"]: row for row in report["objects"]}
    for row in moved:
        name = row["name"]
        require(close(row.get("beforeWorldMatrixBlender", []),
                      frozen_rows[name]["after"]["matrixWorld"]),
                name + " companion before matrix agrees with frozen revision4")
        require(name in current_rows and close(row.get("afterWorldMatrixBlender", []),
                      current_rows[name]["after"]["matrixWorld"]),
                name + " companion after matrix agrees with inheritance report")
    return all(results)


def run(report_path, layout_path=None):
    export_dir = Path(layout_path).resolve().parent if layout_path else None
    def export_hashes():
        return ({str(p.relative_to(export_dir)).replace('\\', '/'): sha(p)
                 for p in sorted(export_dir.rglob('*')) if p.is_file()}
                if export_dir else {})
    input_hashes = export_hashes()
    baseline = read(V1 / "Elder_QA_Baseline.json")
    previous_v1 = read(V1 / "Template_Inheritance.json")
    frozen_v4 = read(FROZEN_V4)
    report = read(report_path)
    changes_path = Path(report_path).parent / "Revision_Changes.json"
    changes = read(changes_path)
    checks, issues = [], []

    def check(ok, label, data=None):
        checks.append({"check": label, "passed": bool(ok), "data": data})
        if not ok:
            issues.append(label)

    def close(actual, wanted):
        try:
            a, b = np.asarray(actual, dtype=float), np.asarray(wanted, dtype=float)
        except (TypeError, ValueError):
            return False
        return (a.shape == b.shape and a.size > 0 and np.isfinite(a).all()
                and np.isfinite(b).all() and np.max(np.abs(a - b)) < TOL)

    for name, wanted in baseline["protectedFileHashes"].items():
        path = PROJECT / name
        check(path.is_file() and sha(path) == wanted,
              "Protected Adult/template file unchanged: " + name)
    check(frozen_v4.get("revision") == 4, "Frozen comparison is explicitly revision4")
    check(report.get("revision") == 5, "Report explicitly declares revision5")
    check(report.get("templateSHA256") == baseline["templateSHA256"],
          "Canonical template SHA retained")
    check(Path(report["templateFile"]).resolve() == Path(baseline["templateFile"]).resolve(),
          "Canonical template path retained")
    check(Path(report["sourceBlend"]).resolve() != Path(baseline["templateFile"]).resolve(),
          "Independent Elder blend")
    check("/Adult/" not in str(report["sourceBlend"]).replace("\\", "/"),
          "Adult source not overwritten")
    check(report["sourceBlend"] == frozen_v4["sourceBlend"], "Existing Elder source path retained")

    expected = {obj["name"]: obj for obj in baseline["objects"]}
    frozen_names = [row["sourceName"] for row in frozen_v4["objects"]]
    frozen_rows = {row["sourceName"]: row for row in frozen_v4["objects"]}
    rows = report["objects"]
    names = [row["sourceName"] for row in rows]
    desk_names = {name for name in expected if name.startswith("WritingDesk_")}
    relocated_names = desk_names | {"Chair_Desk"}
    check(len(rows) == 94 and len(set(names)) == 94 and set(names) == set(expected),
          "Exactly94 original template meshes")
    check(len(frozen_names) == 94 and len(set(frozen_names)) == 94
          and set(frozen_names) == set(expected), "Frozen revision4 has the same94 template meshes")
    check(len(desk_names) == 17 and len(relocated_names) == 18,
          "Exactly17 desk meshes and one original chair are authorized to relocate")
    check(len(set(expected) - relocated_names) == 76,
          "Exactly76 template meshes are outside the relocation exception")
    check(report.get("templateMeshCount") == 94, "Declared template count remains94")

    canonical = np.array([[0, -1, 0, -.45], [1, 0, 0, 3.73675],
                          [0, 0, 1, -.015], [0, 0, 0, 1]], dtype=float)
    check(close(report["templateToBlenderWorld"], canonical),
          "Common shell transform remains approved M")
    check(report["templateToBlenderWorld"] == frozen_v4["templateToBlenderWorld"],
          "Common shell transform record unchanged from frozen revision4")

    # Retain original-template checks for the prior approved 1.2x desk scaling
    # and chair translation; revision5 adds a new rigid delta after frozen v4.
    old_top = next(row for row in previous_v1["objects"]
                   if row["sourceName"] == "WritingDesk_Top")
    old_bounds = old_top["after"]["boundsBlender"]
    anchor = np.array([old_bounds["min"][0], old_bounds["max"][1], 0.0])
    prior_desk_delta = np.diag([1.2, 1.2, 1.0, 1.0])
    prior_desk_delta[:3, 3] = anchor - prior_desk_delta[:3, :3] @ anchor
    prior_chair_delta = translation(.24, 0, 0)
    exceptions = report.get("authorizedTransformExceptions", {})
    prior_exceptions = {key: value for key, value in exceptions.items()
                        if key != "revision5Relocation"}
    check(prior_exceptions == frozen_v4.get("authorizedTransformExceptions"),
          "Prior authorized transform exception records unchanged from frozen revision4")
    desk, chair = exceptions.get("desk", {}), exceptions.get("chair", {})
    listed = desk.get("sourceMeshes", [])
    check(set(listed) == desk_names and len(listed) == 17,
          "Prior desk exception names exactly17 original mesh sources")
    check(desk.get("root") == "Desk_Main", "Prior desk exception belongs to original Desk_Main")
    check(close(desk.get("planeScale", []), [1.2, 1.2]) and desk.get("heightScale") == 1,
          "Prior desk scaling remains1.2 horizontally and1 vertically")
    check(close(desk.get("fixedAnchorBlender", []), anchor),
          "Prior desk anchor matches frozen v1 tabletop")
    check(close(desk.get("deltaWorldBlender", []), prior_desk_delta),
          "Prior desk delta exactly matches anchored planar scaling")
    check(desk.get("preserveOriginalMeshUvModifierMaterial") is True,
          "Prior desk source-data preservation remains declared")
    check(chair.get("sourceObject") == "Chair_Desk"
          and close(chair.get("worldTranslationBlender", []), [.24, 0, 0]),
          "Prior chair translation remains only +X.24")
    check(chair.get("preserveOriginalMeshUvModifierMaterial") is True,
          "Prior chair source-data preservation remains declared")

    delta = approved_revision5_delta()
    check(close(delta[2], [0, 0, 1, 0])
          and close(delta[:3, :3].T @ delta[:3, :3], np.eye(3))
          and abs(np.linalg.det(delta[:3, :3]) - 1) < TOL,
          "Independent Dwhite is rigid +90deg in XY and preserves height")
    metadata_verified = verify_relocation_metadata(report, changes, frozen_v4, delta,
                                                  desk_names, check, close)

    exported, actual_deltas, unchanged_names = [], [], []
    for row in rows:
        name = row["sourceName"]
        if name not in expected or name not in frozen_rows:
            continue
        original, frozen = expected[name], frozen_rows[name]
        before, after = row["before"], row["after"]
        check(before["hashes"] == after["hashes"] == frozen["after"]["hashes"]
              == original["hashes"], name + " original mesh/UV/modifier/material hashes unchanged")
        check(before == frozen["before"], name + " complete original-template before record unchanged")
        check(close(before["matrixWorld"], original["matrixWorld"]),
              name + " frozen original source matrix unchanged")
        base_matrix = canonical @ np.asarray(original["matrixWorld"], dtype=float)
        if name in desk_names:
            prior_wanted = prior_desk_delta @ base_matrix
        elif name == "Chair_Desk":
            prior_wanted = prior_chair_delta @ base_matrix
        else:
            prior_wanted = base_matrix
        frozen_matrix = np.asarray(frozen["after"]["matrixWorld"], dtype=float)
        after_matrix = np.asarray(after["matrixWorld"], dtype=float)
        check(close(frozen_matrix, prior_wanted),
              name + " frozen revision4 matches the previously approved template transform")
        if name in relocated_names:
            wanted = delta @ frozen_matrix
            check(close(after_matrix, wanted), name + " follows exactly Dwhite times frozen revision4")
            if frozen_matrix.shape == (4, 4) and after_matrix.shape == (4, 4):
                actual_deltas.append(after_matrix @ np.linalg.inv(frozen_matrix))
            if "matrix" in after or "matrix" in frozen["after"]:
                check(close(after.get("matrix", []), wanted), name + " after matrix alias is also updated")
            desired_bounds = transformed_bounds(frozen["after"]["boundsBlender"], delta)
            actual_bounds = after.get("boundsBlender", {})
            check(close(actual_bounds.get("min", []), desired_bounds["min"])
                  and close(actual_bounds.get("max", []), desired_bounds["max"]),
                  name + " recorded bounds follow the same rigid relocation")
        else:
            check(close(after_matrix, frozen_matrix), name + " after matrix unchanged from frozen revision4")
            check(row == frozen, name + " complete inherited record unchanged outside the18 exceptions")
            unchanged_names.append(name)
        check(row.get("finalName") == frozen.get("finalName"), name + " inherited export name unchanged")
        check(bool(row["exported"]) == original["expectedDefaultExport"]
              and row["exported"] == frozen["exported"], name + " original export policy unchanged")
        if row["exported"]:
            exported.append(row["finalName"])
    check(len(actual_deltas) == 18 and all(close(item, delta) for item in actual_deltas),
          "All17 original desk meshes plus Chair_Desk share exactly Dwhite")
    check(len(unchanged_names) == 76 and len(set(unchanged_names)) == 76,
          "Exactly76 other inherited records were checked unchanged")
    check(len(exported) == 93 and len(set(exported)) == 93,
          "Exactly93 unique inherited export meshes")

    if layout_path:
        layout = read(layout_path)
        check(layout.get("targetScene") == "Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity",
              "Formal Level04 target only")
        check(layout.get("revision") == 5, "Manifest explicitly declares revision5")
        static = [obj["sourceName"] for obj in layout["objects"]]
        check(all(static.count(name) == 1 for name in exported),
              "Every retained export mesh occurs once")
        check("Mirror_Surface" not in static, "Preview mirror excluded from static export")
        inheritance = layout.get("templateInheritance", {})
        check(inheritance.get("retainedMeshes") == 94 and inheritance.get("exportedMeshes") == 93,
              "Manifest retains94/93 inherited counts")
        check("Revision5/" in inheritance.get("report", "").replace("\\", "/"),
              "Manifest references revision5 inheritance evidence")

    final_hashes = export_hashes()
    input_stable = input_hashes == final_hashes and (not export_dir or len(final_hashes) == 8)
    if not input_stable:
        issues.append("Export files changed during template audit")
    result = {"scope": "Revision5 template inheritance against original template data and frozen revision4; no live or FBX verification.",
              "inputFilesStable": input_stable, "inputSHA256": final_hashes,
              "revision": 5, "reportFile": str(Path(report_path).resolve()),
              "reportSHA256": sha(report_path), "frozenRevision4File": str(FROZEN_V4.resolve()),
              "frozenRevision4SHA256": sha(FROZEN_V4), "templateSHA256": baseline["templateSHA256"],
              "revisionChangesFile": str(changes_path.resolve()),
              "revisionChangesSHA256": sha(changes_path),
              "issueCount": len(issues), "issues": issues, "checks": checks,
              "authorizedRevision5DeltaBlender": delta.tolist(),
              "authorizedRevision5Sources": sorted(relocated_names),
              "revision5RelocationMetadataVerified": metadata_verified,
              "priorAuthorizedDeskDeltaBlender": prior_desk_delta.tolist(),
              "priorAuthorizedChairTranslationBlender": [.24, 0, 0],
              "actualFbxVerified": False, "unityVerified": False}
    if layout_path:
        result["layoutSHA256"] = sha(layout_path)
    (HERE / "Template_QA.json").write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf8")
    print(json.dumps({"checks": len(checks), "issueCount": len(issues), "issues": issues,
                      "revision5RelocationMetadataVerified": metadata_verified,
                      "actualFbxVerified": False, "unityVerified": False}))
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--report", required=True, type=Path)
    parser.add_argument("--layout", type=Path)
    args = parser.parse_args()
    raise SystemExit(1 if run(args.report, args.layout)["issueCount"] else 0)
