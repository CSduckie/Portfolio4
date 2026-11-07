"""File-only contract and real-reference C# compile; never executes Unity."""
from pathlib import Path
import hashlib
import json
import math
import subprocess

root = Path(__file__).resolve().parents[6]
patch = Path(__file__).resolve().parents[1]
source = patch / "TVConsole_Case_WorldMesh.json"
manifest_path = patch / "Patch_Manifest.json"
body_path = patch / "Unity_ApplyDoorPatch.cs.txt"
data = json.loads(source.read_text(encoding="utf-8-sig"))
manifest = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
checks = {}
def check(name, value):
    checks[name] = bool(value)
def xyz(value):
    return [value[k] for k in ("x", "y", "z")]
def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

vertices = data["vertices"]
normals = data["normals"]
subs = data["submeshes"]
check("reviewedTargetPath", data["targetPath"] == manifest["targetPath"] == "_Room3D/_ElderRoom_Model/Model/AssetRoot/Elder_HomeRevision_Root.001/ELDERHOME_TVConsole_Case.001")
check("positionsAndNormalsFinite", len(vertices) == len(normals) == 5184 and all(len(v) == 3 and all(math.isfinite(c) for c in v) for v in vertices + normals))
normal_error = max(abs(math.sqrt(sum(c*c for c in n))-1) for n in normals)
check("normalsUnitLength", normal_error < 1e-5)
check("sourceSlotNamesAndOrder", [s["material"] for s in subs] == manifest["originalMaterialNames"])
check("triangleIndexRange", all(len(s["triangles"]) % 3 == 0 and all(isinstance(i, int) and 0 <= i < len(vertices) for i in s["triangles"]) for s in subs))
triangles = sum(len(s["triangles"]) // 3 for s in subs)
check("triangleCount", triangles == manifest["remainingTriangles"] == 1728)
minimum = [min(v[k] for v in vertices) for k in range(3)]
maximum = [max(v[k] for v in vertices) for k in range(3)]
error = max(abs(a-b) for a,b in zip(minimum+maximum, xyz(data["boundsUnity"]["minimumUnity"])+xyz(data["boundsUnity"]["maximumUnity"])))
check("actualWorldBounds", error < 1e-7 and data["boundsUnity"] == manifest["boundsUnity"])
old_layout = json.loads((patch.parent / "UnityExport/Room_Layout.json").read_text(encoding="utf-8-sig"))
old_rows = [r for r in old_layout["objects"] if r["sourceName"] == "ELDERHOME_TVConsole_Case"]
check("frozenBaselineBoundsAndMaterials", len(old_rows) == 1 and old_rows[0]["boundsUnity"] == data["boundsUnity"] and old_rows[0]["materialSlots"] == manifest["originalMaterialNames"])

body = body_path.read_text(encoding="utf-8-sig")
wrapper = "public static class ElderDoorPatch { public static string Run() {\n" + body + "\n} }\n"
(patch / "QA/Compile.cs").write_text(wrapper, encoding="utf-8")
rsp = patch / "QA/Compile.rsp"
result = subprocess.run(["dotnet", "C:/Program Files/dotnet/sdk/8.0.303/Roslyn/bincore/csc.dll", "@"+str(rsp)], cwd=root, capture_output=True, text=True, encoding="utf-8", errors="replace")
check("realReferenceCSharp6Compile", result.returncode == 0)
report = {"passed": all(checks.values()), "checks": checks, "sourceSHA256": sha(source), "patchSHA256": sha(body_path), "manifestSHA256": sha(manifest_path), "vertices": len(vertices), "triangles": triangles, "submeshes": [{"material": s["material"], "triangles": len(s["triangles"])//3} for s in subs], "maximumNormalUnitError": normal_error, "maximumBoundsErrorMetres": error, "compile": {"exitCode": result.returncode, "languageVersion": "6", "actualProjectReferenceCount": sum(line.startswith(("-r:", "-reference:")) for line in rsp.read_text(encoding="utf-8-sig").splitlines()), "diagnostics": result.stdout + result.stderr}, "executedInUnity": False, "sceneOrAssetsModified": False}
(patch / "QA/Offline_Compile_Schema_QA.json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
print(json.dumps(report, ensure_ascii=False, indent=2))
raise SystemExit(0 if report["passed"] else 1)
