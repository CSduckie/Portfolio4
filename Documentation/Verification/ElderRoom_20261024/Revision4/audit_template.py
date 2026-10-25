"""Revision4-only Elder template audit. File reads and QA report writes; no live calls.

Allows precisely the authorized 1.2x planar transform of the 17 original desk
meshes and the .24m +X chair translation. Original template mesh/UV/modifier/
material data, the remaining 76 template transforms, and 94/93 counts stay strict.
All previous evidence is left untouched; all 94 template meshes remain at their frozen v3 transforms.
"""
from pathlib import Path
import argparse
import hashlib
import json
import numpy as np

HERE = Path(__file__).resolve().parent
V1 = HERE.parent
PROJECT = V1.parents[2]
TOL = 1e-5


def read(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def run(report_path, layout_path=None):
    baseline = read(V1 / "Elder_QA_Baseline.json")
    previous = read(V1 / "Template_Inheritance.json")
    report = read(report_path)
    checks, issues = [], []

    def check(ok, label, data=None):
        checks.append({"check": label, "passed": bool(ok), "data": data})
        if not ok:
            issues.append(label)

    def close(actual, wanted):
        a, b = np.asarray(actual, dtype=float), np.asarray(wanted, dtype=float)
        return a.shape == b.shape and np.isfinite(a).all() and np.max(np.abs(a - b)) < TOL

    for name, wanted in baseline["protectedFileHashes"].items():
        p = PROJECT / name
        check(p.is_file() and sha(p) == wanted, "Protected file unchanged: " + name)
    check(report.get("revision") == 4, "Report explicitly declares revision4")
    check(report.get("templateSHA256") == baseline["templateSHA256"], "Canonical template SHA retained")
    check(Path(report["templateFile"]).resolve() == Path(baseline["templateFile"]).resolve(), "Canonical template path retained")
    check(Path(report["sourceBlend"]).resolve() != Path(baseline["templateFile"]).resolve(), "Independent Elder blend")
    check("/Adult/" not in str(report["sourceBlend"]).replace("\\", "/"), "Adult source not overwritten")

    expected = {o["name"]: o for o in baseline["objects"]}
    rows = report["objects"]
    names = [o["sourceName"] for o in rows]
    desk_names = {name for name in expected if name.startswith("WritingDesk_")}
    check(len(rows) == 94 and len(set(names)) == 94 and set(names) == set(expected), "Exactly94 original template meshes")
    check(len(desk_names) == 17, "Frozen inventory contains exactly17 desk meshes")
    check(report.get("templateMeshCount") == 94, "Declared template count remains94")
    canonical_m = np.array([[0, -1, 0, -.45], [1, 0, 0, 3.73675],
                            [0, 0, 1, -.015], [0, 0, 0, 1]], dtype=float)
    declared_m = np.asarray(report["templateToBlenderWorld"], dtype=float)
    check(close(declared_m, canonical_m), "Common shell transform remains approved M")
    if declared_m.shape != (4, 4):
        raise ValueError("templateToBlenderWorld must be4x4")

    # Anchor is read from frozen v1 actual tabletop, never trusted from the new report.
    old_top = next(r for r in previous["objects"] if r["sourceName"] == "WritingDesk_Top")
    old_bounds = old_top["after"]["boundsBlender"]
    anchor = np.array([old_bounds["min"][0], old_bounds["max"][1], 0.0])
    desk_delta = np.diag([1.2, 1.2, 1.0, 1.0])
    desk_delta[:3, 3] = anchor - desk_delta[:3, :3] @ anchor
    chair_delta = np.eye(4)
    chair_delta[0, 3] = .24
    exceptions = report.get("authorizedTransformExceptions", {})
    desk = exceptions.get("desk", {})
    chair = exceptions.get("chair", {})
    listed_desk = desk.get("sourceMeshes", [])
    check(set(listed_desk) == desk_names and len(listed_desk) == 17,
          "Desk exception names exactly the17 authorized source meshes")
    check(desk.get("root") == "Desk_Main", "Desk exception belongs to original Desk_Main")
    check(close(desk.get("planeScale", []), [1.2, 1.2]) and desk.get("heightScale") == 1,
          "Only1.2 planar scale; height remains1")
    check(close(desk.get("fixedAnchorBlender", []), anchor), "Desk anchor matches frozen v1 tabletop corner")
    check(close(desk.get("deltaWorldBlender", []), desk_delta), "Desk delta exactly matches anchored planar scaling")
    check(desk.get("preserveOriginalMeshUvModifierMaterial") is True,
          "Desk declares source mesh/UV/modifier/material preservation")
    check(chair.get("sourceObject") == "Chair_Desk" and
          close(chair.get("worldTranslationBlender", []), [.24, 0, 0]), "Only approved chair +X.24 translation")
    check(chair.get("preserveOriginalMeshUvModifierMaterial") is True, "Chair source-data preservation declared")

    exported, actual_deltas = [], []
    for row in rows:
        name = row["sourceName"]
        if name not in expected:
            continue
        original, before, after = expected[name], row["before"], row["after"]
        check(before["hashes"] == after["hashes"] == original["hashes"],
              name + " original mesh/UV/modifier/material hashes unchanged")
        before_m = np.asarray(before["matrixWorld"], dtype=float)
        after_m = np.asarray(after["matrixWorld"], dtype=float)
        check(close(before_m, original["matrixWorld"]), name + " frozen source matrix unchanged")
        base_m = canonical_m @ np.asarray(original["matrixWorld"], dtype=float)
        if name in desk_names:
            wanted = desk_delta @ base_m
            actual_deltas.append(after_m @ np.linalg.inv(base_m))
            label = name + " follows exact authorized planar desk transform"
        elif name == "Chair_Desk":
            wanted = chair_delta @ base_m
            label = name + " follows exact approved chair translation"
        else:
            wanted = base_m
            label = name + " follows unchanged common shell transform"
        check(close(after_m, wanted), label)
        check(bool(row["exported"]) == original["expectedDefaultExport"], name + " original export policy")
        if row["exported"]:
            exported.append(row["finalName"])
    check(len(actual_deltas) == 17 and all(close(delta, desk_delta) for delta in actual_deltas),
          "All17 desk meshes share one authorized planar delta, with no extra transform")
    check(len(exported) == 93 and len(set(exported)) == 93, "Exactly93 unique inherited export meshes")

    if layout_path:
        layout = read(layout_path)
        check(layout.get("targetScene") == "Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity", "Formal Level04 target only")
        check(layout.get("revision") == 4, "Manifest explicitly declares revision4")
        static = [o["sourceName"] for o in layout["objects"]]
        check(all(static.count(name) == 1 for name in exported), "Every retained export mesh occurs once")
        check("Mirror_Surface" not in static, "Preview mirror excluded from static export")
        inheritance = layout.get("templateInheritance", {})
        check(inheritance.get("retainedMeshes") == 94 and inheritance.get("exportedMeshes") == 93,
              "Manifest retains94/93 inherited counts")
        check("Revision4/" in inheritance.get("report", "").replace("\\", "/"),
              "Manifest references revision4 inheritance evidence")

    frozen_v3 = read(PROJECT / "ArtSource/SharedRoom/Elder/Revision_BeforeComputerDesk/Verification/Template_Inheritance.json")
    frozen_rows = {row["sourceName"]: row for row in frozen_v3["objects"]}
    check(report["authorizedTransformExceptions"] == frozen_v3["authorizedTransformExceptions"],
          "Revision3 authorized transform exceptions unchanged")
    for row in rows:
        old = frozen_rows.get(row["sourceName"])
        check(old is not None and row == old, row["sourceName"] + " complete inherited record identical to frozen revision3")

    result = {"scope": "Revision4 recorded template inheritance and optional manifest audit; no live Blender/Unity or binary FBX verification.",
              "revision": 4, "reportFile": str(Path(report_path).resolve()), "reportSHA256": sha(report_path),
              "templateSHA256": baseline["templateSHA256"], "issueCount": len(issues), "issues": issues,
              "checks": checks, "authorizedDeskDeltaBlender": desk_delta.tolist(),
              "authorizedChairTranslationBlender": [.24, 0, 0],
              "actualFbxVerified": False, "unityVerified": False}
    if layout_path:
        result["layoutSHA256"] = sha(layout_path)
    (HERE / "Template_QA.json").write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf8")
    print(json.dumps({"checks": len(checks), "issueCount": len(issues), "issues": issues,
                      "actualFbxVerified": False, "unityVerified": False}))
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--report", required=True, type=Path)
    parser.add_argument("--layout", type=Path)
    args = parser.parse_args()
    raise SystemExit(1 if run(args.report, args.layout)["issueCount"] else 0)
