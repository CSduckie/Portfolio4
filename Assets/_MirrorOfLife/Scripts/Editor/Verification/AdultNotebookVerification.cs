#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Read-only scene/assets validation. The only writes are verification reports.
    public static class AdultNotebookVerification
    {
        const string Dir = "Documentation/Verification/AdultNotebooks_20261023/UnityPreparation/";
        const string Before = Dir + "Before/Core_Before.json";
        const string BeforeSHA = "3F2A125F66E6E7EDA9E6CDDFAC4251A72A81F89AFA182EB3609769442769C49F";
        const string Freeze = "Documentation/Verification/AdultNotebooks_20261023/Notebook_Freeze.json";
        const string FreezeSHA = "C5D84A22B2A9957EB8A16898432416D6B251365CACC5BFC7415FBC116FEC418F";
        const string Source = "ArtSource/SharedRoom/Adult/NotebookPatch/";
        const string Art = "Assets/_MirrorOfLife/Art/AdultRoom/NotebookPatch/";
        const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
        const string CubeRef = "asset:Library/unity default resources#0000000000000000e000000000000000:10202";
        // Reviewed performance patch only. Its .meta and every other Runtime file
        // retain the fresh baseline hash; do not exempt the Runtime directory.
        static readonly Dictionary<string, string> ReviewedRuntimeSources = new Dictionary<string, string>(StringComparer.Ordinal) {
            { "Assets/_MirrorOfLife/Scripts/Runtime/Projection/BookProjectionSource.cs", "05E495E137369B9754EA32D88093B28AE0F4E57E41ADDF27914200AE00548A3E" },
            { "Assets/_MirrorOfLife/Scripts/Runtime/Projection/MirrorProjection.cs", "0321856B109EFAA95075653DBEB94557987B7E24A817219C0292AF8943B72C9F" }
        };
        static readonly string[] Kinds = { "Climb", "Islands" };
        static string Root(string kind) => "_Room3D/BookProjector_" + kind;
        static string Book(string kind) => Root(kind) + "/Book";
        static string Proxy(string kind) => Book(kind) + "/ProjectionShape";
        static string MeshPath(string kind) => Art + "Meshes/Notebook_" + kind + ".asset";
        static string MaterialPath(string name) => Art + "Materials/" + name + ".mat";
        static string Key(string path, string type) => path + "::UnityEngine." + type + "[0]";

        public static string ValidateCurrent(bool requireSaved = false)
        {
            Require(Hash(Before) == BeforeSHA, "Fresh Notebook baseline changed.");
            Require(Hash(Freeze) == FreezeSHA, "Notebook frozen receipt changed.");
            Require(SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath, "Require formal Level03 alone.");
            JObject before = Json(Before);
            var capture = typeof(AdultRoomTemplateVerification).GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic);
            Require(capture != null, "Accepted stable-reference capture API is missing.");
            JObject after = JObject.Parse(((JObject)capture.Invoke(null, new object[] { requireSaved ? "Saved" : "Current" })).ToString(Formatting.None));
            var failures = new JArray(); var changes = new JArray(); var addedFiles = new JArray(); var reviewedRuntimeSources = new JArray();
            Action<bool, string> check = (ok, reason) => { if (!ok) failures.Add(reason); };
            JObject oldObjects = (JObject)before["objects"], newObjects = (JObject)after["objects"];
            check(oldObjects.Count == 5519 && newObjects.Count == 5525, "Expected exactly 5519 original records plus six proxy records.");
            JObject manifest = Json(Source + "Notebook_Manifest.json");
            JObject materialManifest = Json(Source + "Materials.json");
            var expectedMaterials = materialManifest["materials"].ToDictionary(m => (string)m["name"], m => m, StringComparer.Ordinal);
            check(expectedMaterials.Count == 7, "Expected seven notebook materials.");
            var allowedAssets = new HashSet<string>(Kinds.Select(MeshPath).Concat(expectedMaterials.Keys.Select(MaterialPath)), StringComparer.Ordinal);
            var allowedFiles = new HashSet<string>(allowedAssets.Concat(allowedAssets.Select(p => p + ".meta")), StringComparer.Ordinal);
            foreach (string folder in new[] { Art.TrimEnd('/'), Art + "Meshes", Art + "Materials" }) allowedFiles.Add(folder + ".meta");
            var newKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (string kind in Kinds) {
                newKeys.Add(Proxy(kind) + "::GameObject"); newKeys.Add(Key(Proxy(kind), "Transform")); newKeys.Add(Key(Proxy(kind), "MeshFilter"));
            }

            foreach (var property in oldObjects.Properties()) {
                var actualRecord = newObjects[property.Name] as JObject;
                if (actualRecord == null) { failures.Add("Original record removed: " + property.Name); continue; }
                var expected = (JObject)property.Value.DeepClone(); var actual = (JObject)actualRecord.DeepClone();
                string kind = Kinds.FirstOrDefault(k => property.Name.StartsWith(Book(k) + "::", StringComparison.Ordinal));
                if (kind != null) {
                    JObject eb = Body(expected), ab = Body(actual), er = (JObject)expected["refs"], ar = (JObject)actual["refs"];
                    if (property.Name == Key(Book(kind), "MeshFilter")) {
                        check((string)er["m_Mesh"] == CubeRef, "Unexpected original Cube: " + kind);
                        check((string)ar["m_Mesh"] == AssetReference(AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath(kind))), "Wrong notebook mesh binding: " + kind);
                        eb["m_Mesh"] = ab["m_Mesh"]?.DeepClone(); er["m_Mesh"] = ar["m_Mesh"]?.DeepClone();
                    }
                    if (property.Name == Key(Book(kind), "MeshRenderer")) {
                        string[] names = manifest["entries"].Single(e => (string)e["kind"] == kind)["materialNames"].Values<string>().ToArray();
                        check(names.Length == 6 && (ab["m_Materials"] as JArray)?.Count == 6, "Notebook must have exactly six material slots: " + kind);
                        var slots = ar.Properties().Where(p => p.Name.StartsWith("m_Materials.Array.data[", StringComparison.Ordinal)).ToArray();
                        check(slots.Length == 6, "Unexpected material reference slots: " + kind);
                        for (int i = 0; i < names.Length; i++) check((string)ar["m_Materials.Array.data[" + i + "]"] ==
                            AssetReference(AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(names[i]))), "Wrong material slot " + kind + "/" + i);
                        eb["m_Materials"] = ab["m_Materials"]?.DeepClone();
                        foreach (var p in er.Properties().Where(p => p.Name.StartsWith("m_Materials.Array.data[", StringComparison.Ordinal)).ToArray()) p.Remove();
                        foreach (var p in slots) er[p.Name] = p.Value.DeepClone();
                    }
                    if (property.Name == Key(Book(kind), "Transform")) {
                        var oldChildren = er.Properties().Where(p => p.Name.StartsWith("m_Children.Array.data[", StringComparison.Ordinal)).ToArray();
                        var children = ar.Properties().Where(p => p.Name.StartsWith("m_Children.Array.data[", StringComparison.Ordinal)).ToArray();
                        check(oldChildren.Length == 0 && children.Length == 1 && children[0].Name == "m_Children.Array.data[0]" &&
                            (string)children[0].Value == "scene:" + Key(Proxy(kind), "Transform"), "Book must gain exactly its own sole ProjectionShape child: " + kind);
                        if (children.Length == 1) er[children[0].Name] = children[0].Value.DeepClone();
                        // Capture currently exposes child refs separately; handle a native
                        // direct m_Children field only if Unity includes that exact field.
                        if (ab["m_Children"] != null) eb["m_Children"] = ab["m_Children"].DeepClone();
                    }
                }
                string sourceKind = Kinds.FirstOrDefault(k => property.Name == Root(k) + "::MirrorOfLife.BookProjectionSource[0]");
                if (sourceKind != null) {
                    JObject eb = Body(expected), ab = Body(actual), er = (JObject)expected["refs"], ar = (JObject)actual["refs"];
                    string proxyRef = "scene:" + Key(Proxy(sourceKind), "MeshFilter");
                    var zeroReference = new JObject { ["instanceID"] = 0 };
                    check(eb["projectionShape"] == null && er["projectionShape"] == null, "Fresh source already had projectionShape: " + sourceKind);
                    check(JToken.DeepEquals(ab["projectionShape"], zeroReference) && (string)ar["projectionShape"] == proxyRef,
                        "BookProjectionSource must reference only its exact active Cube proxy: " + sourceKind);
                    // Add only this serialized field and exact stable reference to
                    // the expected record. All pre-existing source fields stay exact.
                    eb["projectionShape"] = zeroReference; er["projectionShape"] = proxyRef;
                }
                check(JToken.DeepEquals(expected, actual), "Protected original record changed: " + property.Name);
                if (!JToken.DeepEquals(property.Value, actualRecord)) changes.Add(property.Name);
            }
            foreach (var property in newObjects.Properties()) if (oldObjects[property.Name] == null)
                check(newKeys.Contains(property.Name), "Unexpected added record: " + property.Name);
            foreach (string key in newKeys) check(newObjects[key] != null && oldObjects[key] == null, "Missing/previously occupied proxy record: " + key);
            foreach (var p in ((JObject)before["poses"]).Properties()) check(JToken.DeepEquals(p.Value, after["poses"][p.Name]), "Original local/world pose changed: " + p.Name);
            var extraPoses = ((JObject)after["poses"]).Properties().Where(p => before["poses"][p.Name] == null).ToArray();
            check(extraPoses.Length == 2 && extraPoses.All(p => Kinds.Any(k => p.Name == Proxy(k))), "Unexpected new transform pose.");
            foreach (string section in new[] { "renderSettings", "savedRenderAndLightmapSettings" }) check(JToken.DeepEquals(before[section], after[section]), "Protected section changed: " + section);

            foreach (string kind in Kinds) {
                try { ValidateBook(kind, before, after, manifest, expectedMaterials, requireSaved, check); }
                catch (Exception e) { failures.Add("Notebook content validation " + kind + ": " + e.Message); }
            }
            foreach (var p in ((JObject)before["protectedFiles"]).Properties()) {
                string approved;
                string expectedHash = ReviewedRuntimeSources.TryGetValue(p.Name, out approved) ? approved : (string)p.Value;
                check(File.Exists(p.Name) && Hash(p.Name).Equals(expectedHash, StringComparison.OrdinalIgnoreCase), "Original protected file changed/missing: " + p.Name);
            }
            foreach (var approved in ReviewedRuntimeSources) {
                string backup = Dir + "Before/" + Path.GetFileName(approved.Key) + ".txt";
                string originalHash = (string)before["protectedFiles"][approved.Key];
                string currentHash = File.Exists(approved.Key) ? Hash(approved.Key) : "<missing>";
                check(originalHash != null && File.Exists(backup) && Hash(backup).Equals(originalHash, StringComparison.OrdinalIgnoreCase), "Original Runtime backup does not match the fresh baseline: " + approved.Key);
                check(currentHash == approved.Value, "Reviewed Runtime source differs from its exact approved SHA: " + approved.Key);
                reviewedRuntimeSources.Add(new JObject { ["path"] = approved.Key, ["beforeSHA256"] = originalHash,
                    ["approvedSHA256"] = approved.Value, ["currentSHA256"] = currentHash, ["originalBackup"] = backup });
            }
            foreach (var p in ((JObject)after["protectedFiles"]).Properties()) if (before["protectedFiles"][p.Name] == null) {
                check(allowedFiles.Contains(p.Name), "Unexpected added scene dependency: " + p.Name); addedFiles.Add(p.Name);
            }
            foreach (string file in allowedFiles) check(File.Exists(file), "Required notebook resource/meta absent: " + file);
            if (Directory.Exists(Art)) foreach (string f in Directory.GetFiles(Art, "*", SearchOption.AllDirectories)) {
                string path = f.Replace('\\', '/'); check(allowedFiles.Contains(path), "Unexpected file within notebook asset scope: " + path);
            }
            foreach (string asset in allowedAssets) {
                var value = AssetDatabase.LoadMainAssetAtPath(asset);
                check(value != null && !EditorUtility.IsDirty(value), "Missing/unsaved new asset: " + asset);
                check(asset.EndsWith(".asset", StringComparison.Ordinal) ? value is Mesh : value is Material, "Wrong new asset type: " + asset);
                var parts = AssetDatabase.LoadAllAssetsAtPath(asset).Where(o => o != null).ToArray();
                if (value is Mesh) check(parts.Length == 1 && parts[0] is Mesh, "Unexpected mesh subassets: " + asset);
            }
            try { ValidateFrozenSource(check); } catch (Exception e) { failures.Add("Frozen input: " + e.Message); }

            string suffix = requireSaved ? "Saved" : "Current";
            var result = new JObject { ["passed"] = failures.Count == 0, ["requireSaved"] = requireSaved,
                ["beforeSHA256"] = BeforeSHA, ["savedSceneSHA256"] = after["savedSceneSha256"],
                ["beforeRecords"] = oldObjects.Count, ["afterRecords"] = newObjects.Count,
                ["changedOriginalRecords"] = changes, ["newDependencyFiles"] = addedFiles, ["reviewedRuntimeSources"] = reviewedRuntimeSources, ["failures"] = failures,
                ["scope"] = "Read-only exact original-record/pose/file protection plus two frozen notebook meshes, six material slots, original-Cube proxies and two exact-hash reviewed Runtime projection optimizations. No gameplay test claim." };
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Dir + "Core_After_" + suffix + ".json", after.ToString());
            File.WriteAllText(Dir + "Notebook_Protection_" + suffix + ".json", result.ToString());
            return result.ToString();
        }

        static void ValidateBook(string kind, JObject before, JObject after, JObject manifest,
            Dictionary<string, JToken> materials, bool requireSaved, Action<bool, string> check)
        {
            Transform root = Find(Root(kind)), book = Find(Book(kind)), proxy = Find(Proxy(kind));
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            check(filters.Length == 2 && filters.All(f => f.transform == book || f.transform == proxy), "Exactly two descendant MeshFilters required: " + kind);
            check(book.childCount == 1 && book.GetChild(0) == proxy, "ProjectionShape is not sole direct Book child: " + kind);
            check(proxy.parent == book && proxy.childCount == 0 && proxy.localPosition == Vector3.zero && proxy.localRotation == Quaternion.identity && proxy.localScale == Vector3.one,
                "Proxy must inherit original Book TRS without another offset/scale: " + kind);
            var components = proxy.GetComponents<Component>();
            check(components.Length == 2 && components.Count(c => c is Transform) == 1 && components.Count(c => c is MeshFilter) == 1,
                "Proxy gained Renderer/Collider/script/extra component: " + kind);
            check(proxy.gameObject.activeSelf && proxy.gameObject.activeInHierarchy && proxy.gameObject.layer == book.gameObject.layer &&
                proxy.gameObject.tag == "Untagged" && proxy.gameObject.hideFlags == HideFlags.None && !proxy.gameObject.isStatic &&
                components.All(c => c != null && c.hideFlags == HideFlags.None) && !PrefabUtility.IsPartOfPrefabInstance(proxy), "Proxy active/flags/layer/prefab state invalid: " + kind);
            foreach (Object item in new Object[] { proxy.gameObject }.Concat(components)) {
                var id = GlobalObjectId.GetGlobalObjectIdSlow(item);
                if (requireSaved) check(id.targetObjectId != 0, "Saved proxy object has no persistent ID: " + kind);
            }
            Mesh cube = proxy.GetComponent<MeshFilter>().sharedMesh;
            check(cube != null && AssetReference(cube) == CubeRef && cube.isReadable, "Proxy must retain the original readable built-in Cube: " + kind);
            var projection = root.GetComponent<BookProjectionSource>();
            check(projection != null && projection.projectionShape == proxy.GetComponent<MeshFilter>() && projection.projectionShape.transform.IsChildOf(root),
                "Optimized book source is not bound to its own exact descendant Cube MeshFilter: " + kind);
            JToken oldBook = before["books"][Root(kind)].Single();
            check((string)oldBook["mesh"] == CubeRef, "Fresh baseline is not the original Cube.");
            var newBooks = (JArray)after["books"][Root(kind)];
            check(newBooks.Count == 2, "Exactly visual and proxy geometry records required: " + kind);
            var proxyRecord = newBooks.Single(m => (string)m["component"] == Key(Proxy(kind), "MeshFilter"));
            check((string)proxyRecord["mesh"] == CubeRef && (bool)proxyRecord["activeSelf"] && (bool)proxyRecord["activeInHierarchy"] &&
                JToken.DeepEquals(oldBook["rootLocalVerticesIncludingInactive"], proxyRecord["rootLocalVerticesIncludingInactive"]), "Proxy changed the exact original root-local Cube vertices: " + kind);
            JObject oldPose = (JObject)after["poses"][Book(kind)], newPose = (JObject)after["poses"][Proxy(kind)];
            foreach (string f in new[] { "worldPosition", "worldRotation", "worldScale" }) check(JToken.DeepEquals(oldPose[f], newPose[f]), "Proxy inherited world pose mismatch: " + kind + "/" + f);

            var entry = manifest["entries"].Single(e => (string)e["kind"] == kind);
            JObject source = Json(Source + (string)entry["meshFile"]);
            Require((string)source["schema"] == "NormalizedUnityNotebookMesh1", "Wrong normalized mesh schema.");
            var mf = book.GetComponent<MeshFilter>(); var renderer = book.GetComponent<MeshRenderer>();
            Mesh mesh = mf.sharedMesh;
            check(mesh != null && mesh == AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath(kind)) && mesh.isReadable && mesh.hideFlags == HideFlags.None, "Wrong/unreadable new persistent notebook mesh: " + kind);
            Require(mesh != null && mesh.isReadable, "Cannot inspect unreadable/missing notebook mesh.");
            Vector3[] vertices = mesh.vertices, normals = mesh.normals; Vector2[] uv = mesh.uv;
            check(vertices.Length == 19008 && normals.Length == 19008 && uv.Length == 19008 && mesh.subMeshCount == 6 && mesh.blendShapeCount == 0,
                "Notebook vertex channels/submesh count changed: " + kind);
            check(Exact3(vertices, source["vertices"]) && Exact3(normals, source["normals"]) && Exact2(uv, source["uv"]), "Notebook vertex/normal/UV differs from normalized source: " + kind);
            check(vertices.All(v => Finite(v) && v.x >= -.500001f && v.x <= .500001f && v.y >= -.500001f && v.y <= .500001f && v.z >= -.500001f && v.z <= .500001f),
                "Visible notebook extends outside original projection Cube: " + kind);
            check(Near(mesh.bounds.min, Arr3(source["bounds"]["min"]), .000001f) && Near(mesh.bounds.max, Arr3(source["bounds"]["max"]), .000001f), "Notebook mesh bounds differ: " + kind);
            int total = 0; string[] names = entry["materialNames"].Values<string>().ToArray();
            check(renderer.sharedMaterials.Length == 6, "Incorrect material slot count: " + kind);
            for (int i = 0; i < 6; i++) {
                JToken sub = source["submeshes"][i]; int[] expected = sub["triangles"].Values<int>().ToArray();
                check(mesh.GetTopology(i) == MeshTopology.Triangles && mesh.GetTriangles(i).SequenceEqual(expected), "Notebook triangle topology/order differs: " + kind + "/" + i);
                total += expected.Length / 3; check((string)sub["materialName"] == names[i], "Frozen source material slot mismatch.");
                if (i < renderer.sharedMaterials.Length) {
                    var material = renderer.sharedMaterials[i];
                    check(material != null && AssetDatabase.GetAssetPath(material) == MaterialPath(names[i]) && material.name == names[i], "Wrong isolated notebook material: " + kind + "/" + i);
                    if (material != null) ValidateMaterial(material, materials[names[i]], check);
                }
            }
            check(total == 6336, "Notebook triangle total changed: " + kind);
        }
        static void ValidateMaterial(Material m, JToken spec, Action<bool, string> check)
        {
            var color = spec["baseColorSrgb"]; Color expected = new Color((float)color[0], (float)color[1], (float)color[2], (float)color[3]);
            check(m.shader != null && m.shader.name == "Universal Render Pipeline/Lit" && m.HasProperty("_BaseColor") && ColorNear(m.GetColor("_BaseColor"), expected), "Notebook material color/shader mismatch: " + m.name);
            check(m.HasProperty("_Metallic") && Mathf.Abs(m.GetFloat("_Metallic") - (float)spec["metallic"]) < .000001f &&
                m.HasProperty("_Smoothness") && Mathf.Abs(m.GetFloat("_Smoothness") - (1f - (float)spec["roughness"])) < .000001f,
                "Notebook surface properties mismatch: " + m.name);
            check(m.GetFloat("_Surface") == 0 && m.GetTexture("_BaseMap") == null, "Notebook material must remain opaque and use supplied flat colors: " + m.name);
        }
        static void ValidateFrozenSource(Action<bool, string> check)
        {
            JObject frozen = Json(Freeze); check((string)frozen["patchId"] == "paper-notebooks-v1" && (int)frozen["baseRoomRevision"] == 4 && (int)frozen["fileCount"] == 8, "Wrong patch identity.");
            string folder = Path.GetFullPath(Source).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            foreach (JObject f in frozen["files"]) {
                string path = Path.GetFullPath((string)f["path"]);
                check(path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && File.Exists(path) && Hash(path).Equals((string)f["sha256"], StringComparison.OrdinalIgnoreCase), "Frozen patch file changed: " + path);
            }
            // This patch must not replace any of the already accepted room exports.
            const string roomFreeze = "Documentation/Verification/AdultCorner_20261023/Export_Freeze_Rev4.json";
            Require(Hash(roomFreeze) == "76EDCD512DEC1B013C846B932C1A693F0031AE6EF55225CB290A29347E3A882C", "Accepted room export receipt changed.");
            var room = Json(roomFreeze);
            string roomSource = Path.GetFullPath("ArtSource/SharedRoom/Adult/UnityExport").TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            foreach (JObject f in room["files"]) {
                string source = Path.GetFullPath((string)f["path"]); Require(source.StartsWith(roomSource, StringComparison.OrdinalIgnoreCase), "Room frozen path escaped its folder.");
                string asset = "Assets/_MirrorOfLife/Art/AdultRoom/" + source.Substring(roomSource.Length).Replace('\\', '/');
                check(Hash(source).Equals((string)f["sha256"], StringComparison.OrdinalIgnoreCase) && Hash(asset).Equals((string)f["sha256"], StringComparison.OrdinalIgnoreCase), "Unrelated room export changed: " + asset);
            }
        }
        static bool Exact3(Vector3[] values, JToken source) { if (source.Count() != values.Length) return false; for (int i = 0; i < values.Length; i++) if (!values[i].Equals(Arr3(source[i]))) return false; return true; }
        static bool Exact2(Vector2[] values, JToken source) { if (source.Count() != values.Length) return false; for (int i = 0; i < values.Length; i++) if (!values[i].Equals(new Vector2((float)source[i][0], (float)source[i][1]))) return false; return true; }
        static bool ColorNear(Color a, Color b) => Mathf.Abs(a.r-b.r)<.000001f && Mathf.Abs(a.g-b.g)<.000001f && Mathf.Abs(a.b-b.b)<.000001f && Mathf.Abs(a.a-b.a)<.000001f;
        static bool Near(Vector3 a, Vector3 b, float epsilon) => (a-b).sqrMagnitude < epsilon*epsilon;
        static bool Finite(Vector3 p) => !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) && !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z);
        static Vector3 Arr3(JToken p) => new Vector3((float)p[0], (float)p[1], (float)p[2]);
        static JObject Body(JObject record) => (JObject)((JObject)record["raw"]).Properties().Single().Value;
        static string AssetReference(Object value) { if (value == null) return "<missing>"; string guid; long local; Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value, out guid, out local), "Asset reference identity missing."); return "asset:"+AssetDatabase.GetAssetPath(value)+"#"+guid+":"+local; }
        static Transform Find(string path) { int split=path.IndexOf('/'); var root=SceneManager.GetActiveScene().GetRootGameObjects().Single(g=>g.name==path.Substring(0,split)).transform; var value=root.Find(path.Substring(split+1)); Require(value!=null,"Missing "+path); return value; }
        static JObject Json(string path) => JObject.Parse(File.ReadAllText(path));
        static string Hash(string path) { using (var sha=SHA256.Create()) using (var stream=File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }
        static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    }
}
#endif
