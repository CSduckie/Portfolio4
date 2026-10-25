#if UNITY_EDITOR
// Read-only validation draft. Root installs/compiles through Unity MCP after final export is fixed.
// Does not change, save or open a scene. Compare against immutable Core_Baseline.json.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using MirrorOfLife;
namespace MirrorOfLife.Editor {
public static class AdultRoomTemplateVerification {
    static JObject reviewedTemplatePolicy;
    const string ExplorerPath = "_Room3D/Explorer_Room";
    static readonly string[] ExplorerCameraChildren = {
        "_Room3D/Explorer_Room/Camera_Room", "_Room3D/Explorer_Room/ViewTarget_Cinemachine"
    };
    static JObject Capture(string captureLabel) {
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating)
    throw new System.InvalidOperationException("Require idle Edit Mode.");
if (!scene.IsValid() || !scene.isLoaded || scene.path != scenePath)
    throw new System.InvalidOperationException("Require the current formal Level03; do not auto-open a scene.");
if ((captureLabel == "Baseline" || captureLabel == "Saved") && scene.isDirty)
    throw new System.InvalidOperationException("Baseline/Saved capture requires an already saved scene.");
System.Func<UnityEngine.Transform, string> pathOf = transform => {
    var names = new System.Collections.Generic.List<string>();
    for (var t = transform; t != null; t = t.parent) {
        var siblings = t.parent == null ? System.Linq.Enumerable.Select(scene.GetRootGameObjects(), g => g.transform).ToArray() : System.Linq.Enumerable.Cast<UnityEngine.Transform>(t.parent).ToArray();
        var same = System.Linq.Enumerable.Where(siblings, v => v.name == t.name).ToArray();
        names.Add(t.name + (same.Length > 1 ? "[" + System.Array.IndexOf(same, t) + "]" : ""));
    }
    names.Reverse(); return string.Join("/", names.ToArray());
};
System.Func<UnityEngine.Component, string> keyOf = c => pathOf(c.transform) + "::" + c.GetType().FullName + "[" + System.Array.IndexOf(c.GetComponents(c.GetType()), c) + "]";
System.Func<UnityEngine.Object, string> reference = o => {
    if (o == null) return "null";
    var asset = UnityEditor.AssetDatabase.GetAssetPath(o);
    if (!string.IsNullOrEmpty(asset)) {
        string guid; long fileId;
        return UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out guid, out fileId) ? "asset:" + asset + "#" + guid + ":" + fileId : "asset:" + asset + "#" + o.name;
    }
    var c = o as UnityEngine.Component; if (c != null) return "scene:" + keyOf(c);
    var g = o as UnityEngine.GameObject; if (g != null) return "scene:" + pathOf(g.transform) + "::GameObject";
    return "object:" + o.GetType().FullName + ":" + o.name;
};
System.Func<UnityEngine.Object, Newtonsoft.Json.Linq.JObject> record = o => {
    var raw = Newtonsoft.Json.Linq.JObject.Parse(UnityEditor.EditorJsonUtility.ToJson(o));
    foreach (var property in raw.Descendants().OfType<Newtonsoft.Json.Linq.JProperty>().Where(p => p.Name == "instanceID").ToArray()) property.Value = 0;
    var refs = new Newtonsoft.Json.Linq.JObject();
    var so = new UnityEditor.SerializedObject(o); var it = so.GetIterator();
    while (it.Next(true)) if (it.propertyType == UnityEditor.SerializedPropertyType.ObjectReference) refs[it.propertyPath] = reference(it.objectReferenceValue);
    return new Newtonsoft.Json.Linq.JObject {
        ["type"] = o.GetType().FullName,
        ["globalObjectId"] = UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(o).ToString(),
        ["raw"] = raw, ["refs"] = refs
    };
};
System.Func<string, string> sha = file => {
    using (var h = System.Security.Cryptography.SHA256.Create()) return System.BitConverter.ToString(h.ComputeHash(System.IO.File.ReadAllBytes(file))).Replace("-", "").ToLowerInvariant();
};
var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<UnityEngine.Transform>(true)).ToArray();
var objects = new Newtonsoft.Json.Linq.JObject();
var poses = new Newtonsoft.Json.Linq.JObject();
foreach (var t in all) {
    var path = pathOf(t);
    if (UnityEditor.GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0) throw new System.InvalidOperationException("Missing script: " + path);
    objects[path + "::GameObject"] = record(t.gameObject);
    poses[path] = Newtonsoft.Json.Linq.JObject.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(new {
        localPosition = new float[] { t.localPosition.x, t.localPosition.y, t.localPosition.z },
        localRotation = new float[] { t.localRotation.x, t.localRotation.y, t.localRotation.z, t.localRotation.w },
        localScale = new float[] { t.localScale.x, t.localScale.y, t.localScale.z },
        worldPosition = new float[] { t.position.x, t.position.y, t.position.z },
        worldRotation = new float[] { t.rotation.x, t.rotation.y, t.rotation.z, t.rotation.w },
        worldScale = new float[] { t.lossyScale.x, t.lossyScale.y, t.lossyScale.z }
    }));
    foreach (var c in t.GetComponents<UnityEngine.Component>()) {
        if (c == null) throw new System.InvalidOperationException("Missing component: " + path);
        objects[keyOf(c)] = record(c);
    }
}
var books = new Newtonsoft.Json.Linq.JObject();
foreach (var name in new string[] { "BookProjector_Climb", "BookProjector_Islands" }) {
    var root = all.Single(t => pathOf(t) == "_Room3D/" + name);
    var meshes = new Newtonsoft.Json.Linq.JArray();
    foreach (var mf in root.GetComponentsInChildren<UnityEngine.MeshFilter>(true)) {
        var mesh = mf.sharedMesh; if (mesh == null) continue;
        if (!mesh.isReadable) throw new System.InvalidOperationException("Unreadable book source mesh: " + keyOf(mf));
        // Compose child-local TRS only: approved root relocation must not introduce
        // world-position cancellation error in this exact root-local geometry record.
        var chain = new System.Collections.Generic.List<UnityEngine.Transform>();
        for (var node = mf.transform; node != root; node = node.parent) chain.Add(node);
        chain.Reverse(); var toRoot = UnityEngine.Matrix4x4.identity;
        foreach (var node in chain) toRoot = toRoot * UnityEngine.Matrix4x4.TRS(node.localPosition, node.localRotation, node.localScale);
        var vertices = new Newtonsoft.Json.Linq.JArray();
        foreach (var v in mesh.vertices) {
            var local = toRoot.MultiplyPoint3x4(v);
            vertices.Add(new Newtonsoft.Json.Linq.JArray(local.x, local.y, local.z));
        }
        meshes.Add(new Newtonsoft.Json.Linq.JObject {
            ["component"] = keyOf(mf), ["mesh"] = reference(mesh),
            ["activeSelf"] = mf.gameObject.activeSelf, ["activeInHierarchy"] = mf.gameObject.activeInHierarchy,
            ["rootLocalVerticesIncludingInactive"] = vertices
        });
    }
    books[pathOf(root)] = meshes;
}
var protectedPaths = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
foreach (var asset in UnityEditor.AssetDatabase.GetDependencies(scenePath, true)) if (asset.StartsWith("Assets/") && asset != scenePath) protectedPaths.Add(asset);
foreach (var folder in new string[] { "Assets/_MirrorOfLife/Scripts/Runtime", "Assets/_MirrorOfLife/Data", "Assets/_MirrorOfLife/Scenes", "ProjectSettings" })
    if (System.IO.Directory.Exists(folder)) foreach (var file in System.IO.Directory.GetFiles(folder, "*", System.IO.SearchOption.AllDirectories)) {
        var filePath = file.Replace('\\', '/'); if (filePath != scenePath) protectedPaths.Add(filePath);
    }
foreach (var path in protectedPaths.ToArray()) if (System.IO.File.Exists(path + ".meta")) protectedPaths.Add(path + ".meta");
var hashes = new Newtonsoft.Json.Linq.JObject();
foreach (var path in protectedPaths.OrderBy(p => p)) if (System.IO.File.Exists(path)) hashes[path] = sha(path);
var getter = typeof(UnityEngine.RenderSettings).GetMethod("GetRenderSettings", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
if (getter == null) throw new System.InvalidOperationException("RenderSettings accessor unavailable.");
var renderSettings = getter.Invoke(null, null) as UnityEngine.Object;
if (renderSettings == null) throw new System.InvalidOperationException("RenderSettings object unavailable.");
var savedScene = System.IO.File.ReadAllText(scenePath).Replace("\r\n", "\n");
var savedSettings = string.Join("\n", System.Text.RegularExpressions.Regex.Matches(savedScene, @"^--- !u!(104|157) &[^\n]+\n[\s\S]*?(?=^--- !u!|\z)", System.Text.RegularExpressions.RegexOptions.Multiline).Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value.TrimEnd()));
var snapshot = new Newtonsoft.Json.Linq.JObject {
    ["schema"] = 1, ["label"] = captureLabel, ["scene"] = scene.path,
    ["utc"] = System.DateTime.UtcNow.ToString("O"), ["dirty"] = scene.isDirty,
    ["savedSceneSha256"] = sha(scenePath), ["objects"] = objects, ["poses"] = poses,
    ["books"] = books, ["renderSettings"] = record(renderSettings),
    ["savedRenderAndLightmapSettings"] = savedSettings, ["protectedFiles"] = hashes
};

return snapshot;
}
    // Exact reviewed runtime patches only. Original .meta files remain protected.
    static readonly Dictionary<string, string> ReviewedSourceHashes = new Dictionary<string, string> {
        { "Assets/_MirrorOfLife/Scripts/Runtime/Presentation/ChildhoodRoomHighlight.cs", "b1d0d45463bf57ea14e6c361838ca0f2444027c3066c46d6a0b2237830d2c88e" },
        { "Assets/_MirrorOfLife/Scripts/Runtime/Presentation/ChildhoodRoomChinese.cs", "894e87bb41c2efa0726540f4a0e1ba8166977a438f2e6697a823f454b903b331" }
    };
    static readonly string[] PickupRoots = { "_Room3D/AdultSupplies/MousePickup", "_Room3D/AdultSupplies/WorkDocuments", "_Room3D/StudentSupplies/SuitcasePickup" };
    static readonly string[] BookRoots = { "_Room3D/BookProjector_Climb", "_Room3D/BookProjector_Islands" };
    static readonly string[] LegacyVisuals = { "_Room3D/AdultSupplies/MousePickup/Body", "_Room3D/AdultSupplies/WorkDocuments/Body", "_Room3D/StudentSupplies/SuitcasePickup/Shell", "_Room3D/StudentSupplies/SuitcasePickup/Handle" };
    static readonly HashSet<string> RetiredSolids = new HashSet<string>(new[] {
        "_Room3D/Wall_Back", "_Room3D/Wall_Left", "_Room3D/Wall_Right", "_Room3D/Wall_Front",
        "_Room3D/Desk_LinkedObjects", "_Room3D/Desk_State", "_Room3D/AgeAccent",
        "_Room3D/FloorGuide_0", "_Room3D/FloorGuide_1", "_Room3D/FloorGuide_2", "_Room3D/FloorGuide_3", "_Room3D/FloorGuide_4",
        "_Room3D/Dressing_Adult/MemoryBlock_0", "_Room3D/Dressing_Adult/MemoryBlock_1", "_Room3D/Dressing_Adult/MemoryBlock_2", "_Room3D/Dressing_Adult/MemoryBlock_3",
        "_Room3D/FloorMirror/MirrorFrame", "_Room3D/FloorMirror/Foot_Left", "_Room3D/FloorMirror/Foot_Right", "_Room3D/FloorMirror/BaseRail"
    }, StringComparer.Ordinal);
    static readonly HashSet<string> RetiredRenderers = new HashSet<string>(RetiredSolids.Concat(new[] {
        "_Room3D/Floor", "_Room3D/AgeTitle", "_Room3D/DeskLabel", "_Room3D/StateLabel", "_Room3D/AdultSupplies/SuppliesHint",
        "_Room3D/BookProjector_Climb_Instruction", "_Room3D/BookProjector_Islands_Instruction", "_Room3D/FloorMirror/MirrorLabel"
    }), StringComparer.Ordinal);
    static readonly HashSet<string> BaseArtTypes = new HashSet<string>(new[] {
        "UnityEngine.GameObject", "UnityEngine.Transform", "UnityEngine.MeshFilter", "UnityEngine.MeshRenderer", "UnityEngine.BoxCollider", "UnityEngine.MeshCollider"
    }, StringComparer.Ordinal);
    const string EvidenceRoot = "Documentation/Verification/AdultRoom_20261023/UnityPreparation";
    const string ArtRoot = "_Room3D/_AdultRoom_Model";
    const string AssetRoot = "Assets/_MirrorOfLife/Art/AdultRoom/";
    static void Check(bool okay, string reason, JArray failures) { if (!okay) failures.Add(reason); }
    static bool Under(string path, string root) { return path == root || path.StartsWith(root + "/", StringComparison.Ordinal); }
    static string ObjectPath(string key) { return key.Split(new[] { "::" }, StringSplitOptions.None)[0]; }
    static JObject Body(JToken record) { return (JObject)((JObject)record["raw"]).Properties().Single().Value; }
    static Vector3 Vector(JToken token)
    {
        if (!(token is JObject) || token["x"] == null || token["y"] == null || token["z"] == null)
            throw new InvalidOperationException("Expected an explicitly reviewed x/y/z vector.");
        var value = new Vector3(token.Value<float>("x"), token.Value<float>("y"), token.Value<float>("z"));
        if (float.IsNaN(value.x) || float.IsNaN(value.y) || float.IsNaN(value.z) || float.IsInfinity(value.x) || float.IsInfinity(value.y) || float.IsInfinity(value.z))
            throw new InvalidOperationException("Nonfinite reviewed vector.");
        return value;
    }
    static void RequireFinalTemplatePolicy(JObject policy)
    {
        if (policy.Value<int>("schemaVersion") != 1 || !policy.Value<bool>("reviewedFinalDelivery"))
            throw new InvalidOperationException("Final template delivery is not reviewed; pending policy intentionally cannot pass.");
        foreach (string name in new[] { "layoutSha256", "animationSha256" })
            if (!System.Text.RegularExpressions.Regex.IsMatch(policy.Value<string>(name) ?? "", "^[0-9a-fA-F]{64}$"))
                throw new InvalidOperationException("Provide actual final " + name + "; never reuse an old revision fingerprint.");
        if (string.IsNullOrWhiteSpace(policy.Value<string>("layoutRevision")) || policy["revision"] == null || policy["revision"].Type != JTokenType.Integer)
            throw new InvalidOperationException("Exact final revision fields are required.");
        Vector(policy["explorerPositionUnity"]);
        string bedPath = policy.Value<string>("retainedBedScenePath");
        if (string.IsNullOrWhiteSpace(bedPath) || !bedPath.StartsWith(ArtRoot + "/StaticRoom/", StringComparison.Ordinal))
            throw new InvalidOperationException("Map the retained template Bed_Main to its exact new static-art path.");
        var bounds = policy["retainedBedBoundsUnity"];
        if (bounds == null) throw new InvalidOperationException("Final retained-bed world bounds are required.");
        var min = Vector(bounds["minimumUnity"]); var max = Vector(bounds["maximumUnity"]);
        if (max.x <= min.x || max.y <= min.y || max.z <= min.z) throw new InvalidOperationException("Invalid retained-bed bounds.");
    }
    static void ValidateRetainedBed(Func<string, Transform> find, JArray failures)
    {
        var bed = find(reviewedTemplatePolicy.Value<string>("retainedBedScenePath"));
        Check(bed.gameObject.activeInHierarchy && bed.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled && r.gameObject.activeInHierarchy),
            "Retained template bed is missing/hidden", failures);
        bool found = false; var bounds = new Bounds();
        foreach (var filter in bed.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || !filter.sharedMesh.isReadable) { failures.Add("Retained bed mesh is null/unreadable"); continue; }
            foreach (var vertex in filter.sharedMesh.vertices)
            {
                var point = filter.transform.TransformPoint(vertex);
                if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; } else bounds.Encapsulate(point);
            }
        }
        var expected = reviewedTemplatePolicy["retainedBedBoundsUnity"];
        Check(found && Vector3.Distance(bounds.min, Vector(expected["minimumUnity"])) < .004f && Vector3.Distance(bounds.max, Vector(expected["maximumUnity"])) < .004f,
            "Retained bed actual vertices differ from reviewed final template bounds", failures);
    }
    static JObject RawVector(Vector3 p) { return JObject.FromObject(new { x = (double)p.x, y = (double)p.y, z = (double)p.z }); }
    static JArray PoseVector(Vector3 p) { return JArray.Parse(JsonConvert.SerializeObject(new[] { p.x, p.y, p.z })); }
    static string Hash(string path) { using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant(); }
    static void SetMaterials(JObject before, JObject after)
    {
        Body(before)["m_Materials"] = Body(after)["m_Materials"].DeepClone();
        var refs = (JObject)before["refs"];
        foreach (var property in refs.Properties().Where(p => p.Name.StartsWith("m_Materials.", StringComparison.Ordinal)).ToArray()) property.Remove();
        foreach (var property in ((JObject)after["refs"]).Properties().Where(p => p.Name.StartsWith("m_Materials.", StringComparison.Ordinal))) refs[property.Name] = property.Value.DeepClone();
    }
    static bool NewPathAllowed(string path)
    {
        return Under(path, ArtRoot) || PickupRoots.Any(root => Under(path, root + "/AdultVisual"));
    }
    static JObject StripNewChildReferences(JObject value, HashSet<string> newPaths)
    {
        var result = (JObject)value.DeepClone();
        if ((string)result["type"] != "UnityEngine.Transform") return result;
        var refs = (JObject)result["refs"];
        var children = refs.Properties().Where(p => p.Name.StartsWith("m_Children.Array.data[", StringComparison.Ordinal)).ToArray();
        var keep = children.Where(p => !newPaths.Contains(ObjectPath(((string)p.Value).Replace("scene:", "")))).Select(p => p.Value.DeepClone()).ToArray();
        foreach (var child in children) child.Remove();
        for (int i = 0; i < keep.Length; i++) refs["m_Children.Array.data[" + i + "]"] = keep[i];
        // Some Unity versions serialize this array in raw data, too. Remove only validated new children.
        if (Body(result)["m_Children"] != null) Body(result)["m_Children"] = new JArray(keep.Select(p => new JObject { ["instanceID"] = 0 }));
        return result;
    }
    static Dictionary<string, Vector3> ReadReviewedRelocations(JObject layout)
    {
        // The schema is fixed; values come only from the final manifest installed by root.
        if (reviewedTemplatePolicy == null || layout.Value<int>("revision") != reviewedTemplatePolicy.Value<int>("revision") ||
            layout.Value<string>("layoutRevision") != reviewedTemplatePolicy.Value<string>("layoutRevision"))
            throw new InvalidOperationException("Require the reviewed final template delivery revision.");
        var baseline = JObject.Parse(File.ReadAllText(EvidenceRoot + "/Core_Baseline.json"));
        var entries = layout["relocations"] as JArray;
        if (entries == null || entries.Count != 5) throw new InvalidOperationException("Require all five explicit relocation records.");
        var allowed = new HashSet<string>(PickupRoots.Concat(BookRoots), StringComparer.Ordinal);
        var result = new Dictionary<string, Vector3>(StringComparer.Ordinal);
        foreach (JObject entry in entries)
        {
            string path = entry.Value<string>("rootPath");
            if (!allowed.Remove(path)) throw new InvalidOperationException("Unknown or duplicated relocation root: " + path);
            Func<JToken, Vector3> vector = value => new Vector3(value.Value<float>("x"), value.Value<float>("y"), value.Value<float>("z"));
            var old = vector(entry["oldPositionUnity"]); var target = vector(entry["positionUnity"]);
            var bp = (JArray)baseline["poses"][path]["worldPosition"];
            var expectedOld = new Vector3((float)bp[0], (float)bp[1], (float)bp[2]);
            if (!old.Equals(expectedOld)) throw new InvalidOperationException("Manifest old position disagrees with immutable baseline: " + path);
            bool updateHome = entry.Value<bool>("updateHomePosition");
            if (entry.Value<string>("rotationPolicy") != "preserve-original-root-rotation-and-scale") throw new InvalidOperationException("Wrong relocation rotation policy: " + path);
            if (updateHome) result.Add(path, target);
            else if (!target.Equals(old)) throw new InvalidOperationException("A moved original prop must explicitly update its homePosition: " + path);
        }
        if (allowed.Count != 0) throw new InvalidOperationException("Missing original gameplay-root relocation records.");
        return result;
    }
    public static string ValidateCurrent(string policyPath, bool requireSaved = false)
    {
        reviewedTemplatePolicy = JObject.Parse(File.ReadAllText(policyPath));
        RequireFinalTemplatePolicy(reviewedTemplatePolicy);
        var baseline = JObject.Parse(File.ReadAllText(EvidenceRoot + "/Core_Baseline.json"));
        var layoutPath = AssetRoot + "Room_Layout.json";
        if (Hash(layoutPath) != reviewedTemplatePolicy.Value<string>("layoutSha256").ToLowerInvariant() ||
            Hash(AssetRoot + "Furniture_Animations.json") != reviewedTemplatePolicy.Value<string>("animationSha256").ToLowerInvariant())
            throw new InvalidOperationException("Final template manifest hashes changed; review the new source before validation.");
        var layout = JObject.Parse(File.ReadAllText(layoutPath));
        var animation = JObject.Parse(File.ReadAllText(AssetRoot + "Furniture_Animations.json"));
        var declaredParts = ((JArray)animation["parts"]).OfType<JObject>().ToArray();
        if (declaredParts.Length == 0 || declaredParts.Select(p => p.Value<string>("id")).Any(string.IsNullOrEmpty) ||
            declaredParts.Select(p => p.Value<string>("id")).Distinct().Count() != declaredParts.Length)
            throw new InvalidOperationException("Final animation inventory must contain nonempty unique part IDs.");
        var relocations = ReadReviewedRelocations(layout);
        var explorerPosition = Vector(reviewedTemplatePolicy["explorerPositionUnity"]);
        // Canonicalize every live float JValue through JSON before exact equality with disk baseline.
        var after = JObject.Parse(Capture(requireSaved ? "Saved" : "Current").ToString(Formatting.None));
        if (requireSaved && (bool)after["dirty"]) throw new InvalidOperationException("Saved validation requires saved Level03.");
        var failures = new JArray(); var changes = new JArray();
        Check((string)baseline["scene"] == "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity" && (int)baseline["schema"] == 1, "Unexpected baseline", failures);
        var oldObjects = (JObject)baseline["objects"]; var newObjects = (JObject)after["objects"];
        var newPaths = new HashSet<string>(((JObject)after["poses"]).Properties().Where(p => baseline["poses"][p.Name] == null).Select(p => p.Name), StringComparer.Ordinal);
        var all = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
        Func<string, Transform> find = path => all.Single(t => PathOf(t) == path);
        // Only this original zero-offset Cinemachine output may follow the approved player translation.
        // Serialized CM_Room Transform must still be byte-equivalent to the original YAML block.
        const string cmRoomPath = "_Presentation/PF_CinemachineRig/CM_Room";
        const string cmTargetPath = "_Room3D/Explorer_Room/ViewTarget_Cinemachine";
        Func<JToken, Vector3> posePosition = p => new Vector3((float)p[0], (float)p[1], (float)p[2]);
        var cmOriginal = posePosition(baseline["poses"][cmRoomPath]["worldPosition"]);
        var targetOriginal = posePosition(baseline["poses"][cmTargetPath]["worldPosition"]);
        var explorerOriginal = posePosition(baseline["poses"][ExplorerPath]["worldPosition"]);
        var cmDerived = targetOriginal + (explorerPosition - explorerOriginal);
        var cmTransform = find(cmRoomPath);
        bool cmIsOriginal = cmTransform.position.Equals(cmOriginal);
        bool cmIsDerived = cmTransform.position.Equals(cmDerived);
        bool cmUseDerived = !cmIsOriginal && cmIsDerived;
        var cmDerivedLocal = cmTransform.parent.InverseTransformPoint(cmDerived);
        Check(cmOriginal.Equals(targetOriginal) && find(cmTargetPath).position.Equals(cmDerived),
            "CM_Room target no longer equals the approved original view-target plus Explorer translation", failures);
        Check(cmIsOriginal || cmIsDerived, "CM_Room live position is neither its saved baseline nor exact derived Follow position", failures);
        var cmRecord = after["objects"][cmRoomPath + "::Unity.Cinemachine.CinemachineCamera[0]"];
        var cmFollow = after["objects"][cmRoomPath + "::Unity.Cinemachine.CinemachineFollow[0]"];
        Check((string)cmRecord["refs"]["Target.TrackingTarget"] == "scene:" + cmTargetPath + "::UnityEngine.Transform[0]" &&
            Vector(Body(cmFollow)["FollowOffset"]).Equals(Vector3.zero) &&
            Vector(Body(cmFollow)["TrackerSettings"]["PositionDamping"]).Equals(Vector3.zero),
            "CM_Room must retain the original exact target, zero offset and zero position damping", failures);
        Func<string, string> cmDiskBlock = file => {
            var text = File.ReadAllText(file).Replace("\r\n", "\n");
            var blocks = System.Text.RegularExpressions.Regex.Matches(text,
                @"(?ms)^--- !u!4 &3364004969250127145\n.*?(?=^--- !u!|\z)");
            if (blocks.Count != 1) throw new InvalidOperationException("Expected exactly one original CM_Room Transform YAML block: " + file);
            return blocks[0].Value;
        };
        bool cmDiskUnchanged = cmDiskBlock("Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity") ==
            cmDiskBlock("Documentation/Verification/AdultRoom_20261023/Level03.Before.unity.txt");
        Check(cmDiskUnchanged, "Saved CM_Room Transform changed; derived live exception does not permit a scene edit", failures);
        foreach (var pair in relocations)
        {
            Check(find(pair.Key).position.Equals(pair.Value), "Root position differs from final manifest: " + pair.Key, failures);
        }
        Check(find(ExplorerPath).position.Equals(explorerPosition), "Explorer position differs from reviewed final indoor point", failures);
        foreach (var item in oldObjects.Properties())
        {
            var current = newObjects[item.Name] as JObject;
            if (current == null) { failures.Add("Original object/component missing: " + item.Name); continue; }
            var expected = (JObject)item.Value.DeepClone(); string path = ObjectPath(item.Name), type = (string)expected["type"];
            if (relocations.ContainsKey(path))
            {
                if (type == "UnityEngine.Transform") Body(expected)["m_LocalPosition"] = RawVector(find(path).parent.InverseTransformPoint(relocations[path]));
                if (type == "MirrorOfLife.LabInteractable") Body(expected)["homePosition"] = RawVector(relocations[path]);
            }
            if (path == ExplorerPath && type == "UnityEngine.Transform")
                Body(expected)["m_LocalPosition"] = RawVector(find(path).parent.InverseTransformPoint(explorerPosition));
            if (path == cmRoomPath && type == "UnityEngine.Transform" && cmUseDerived)
                Body(expected)["m_LocalPosition"] = RawVector(cmDerivedLocal);
            if (type == "UnityEngine.MeshRenderer" && RetiredRenderers.Contains(path)) Body(expected)["m_Enabled"] = false;
            if ((type == "UnityEngine.BoxCollider" || type == "UnityEngine.MeshCollider") && RetiredSolids.Contains(path)) Body(expected)["m_Enabled"] = false;
            if (LegacyVisuals.Contains(path))
            {
                if (type == "UnityEngine.MeshFilter")
                {
                    Check((string)current["refs"]["m_Mesh"] == "null" && find(path).GetComponent<MeshFilter>().sharedMesh == null, "Old pickup mesh not cleared: " + path, failures);
                    Body(expected)["m_Mesh"] = Body(current)["m_Mesh"].DeepClone(); expected["refs"]["m_Mesh"] = "null";
                }
                if (type == "UnityEngine.MeshRenderer")
                {
                    Check(((JArray)Body(current)["m_Materials"]).Count == 0, "Old pickup materials not cleared: " + path, failures);
                    Body(expected)["m_Enabled"] = false; SetMaterials(expected, current);
                }
            }
            if (PickupRoots.Contains(path) && type == "MirrorOfLife.LabInteractable")
            {
                string visual = (string)current["refs"]["visual"];
                Check(visual != null && visual.StartsWith("scene:" + path + "/AdultVisual/", StringComparison.Ordinal) && visual.Contains("::UnityEngine.MeshRenderer["), "Pickup visual must be a new owned child renderer: " + path, failures);
                expected["refs"]["visual"] = visual; Body(expected)["visual"] = Body(current)["visual"].DeepClone();
            }
            if (BookRoots.Any(root => path == root + "/Book") && type == "UnityEngine.MeshRenderer")
            {
                string name = path.Contains("BookProjector_Climb") ? "ADULT_ProjectionBook_Climb" : "ADULT_ProjectionBook_Islands";
                var refs = ((JObject)current["refs"]).Properties().Where(p => p.Name.StartsWith("m_Materials.", StringComparison.Ordinal)).ToArray();
                Check(refs.Length == 1 && ((string)refs[0].Value).StartsWith("asset:" + AssetRoot + "Materials/", StringComparison.Ordinal) && ((string)refs[0].Value).Contains(name), "Book material is not the dedicated adult material: " + path, failures);
                SetMaterials(expected, current);
                uint oldMask = Body(expected).Value<uint>("m_RenderingLayerMask"), newMask = Body(current).Value<uint>("m_RenderingLayerMask");
                Check(newMask == oldMask || newMask == (oldMask | 4u), "Only optional room-light mask value 4 may be added to original book: " + path, failures);
                Body(expected)["m_RenderingLayerMask"] = newMask;
            }
            var normalizedExpected = StripNewChildReferences(expected, newPaths);
            var normalizedCurrent = StripNewChildReferences(current, newPaths);
            if (!JToken.DeepEquals(normalizedExpected, normalizedCurrent)) failures.Add("Protected original changed: " + item.Name);
            else if (!JToken.DeepEquals(item.Value, current)) changes.Add(item.Name);
        }
        foreach (var item in ((JObject)baseline["poses"]).Properties())
        {
            var actual = after["poses"][item.Name] as JObject;
            if (actual == null) { failures.Add("Original transform gone: " + item.Name); continue; }
            var expected = (JObject)item.Value.DeepClone();
            if (item.Name == cmRoomPath && cmUseDerived)
            {
                expected["localPosition"] = PoseVector(cmDerivedLocal);
                expected["worldPosition"] = PoseVector(cmDerived);
            }
            if (relocations.ContainsKey(item.Name)) expected["localPosition"] = PoseVector(find(item.Name).parent.InverseTransformPoint(relocations[item.Name]));
            if (item.Name == ExplorerPath) expected["localPosition"] = PoseVector(find(item.Name).parent.InverseTransformPoint(explorerPosition));
            if (item.Name == ExplorerPath || ExplorerCameraChildren.Contains(item.Name))
            {
                // Exact child local TRS/parent refs and all camera components remain protected above.
                // Only these three world positions inherit the reviewed root translation.
                expected["worldPosition"] = actual["worldPosition"].DeepClone();
            }
            if (relocations.Keys.Any(root => Under(item.Name, root)))
            {
                // All raw local TRS, old parent refs and old component IDs are checked above.
                // Their world translation is derived solely from explicit final-manifest roots.
                // Do not numerically subtract large world positions; this avoids float cancellation noise.
                expected["worldPosition"] = actual["worldPosition"].DeepClone();
            }
            if (!JToken.DeepEquals(expected, actual)) failures.Add("Protected pose changed: " + item.Name);
        }
        foreach (var section in new[] { "books", "renderSettings", "savedRenderAndLightmapSettings" })
            Check(JToken.DeepEquals(baseline[section], after[section]), "Protected section changed: " + section, failures);
        foreach (var item in ((JObject)baseline["protectedFiles"]).Properties())
        {
            string expected = ReviewedSourceHashes.ContainsKey(item.Name) ? ReviewedSourceHashes[item.Name] : (string)item.Value;
            Check(File.Exists(item.Name) && Hash(item.Name) == expected, "Protected file changed: " + item.Name, failures);
        }
        foreach (var item in newObjects.Properties().Where(p => oldObjects[p.Name] == null))
        {
            string path = ObjectPath(item.Name), type = (string)item.Value["type"];
            bool ownPath = newPaths.Contains(path) && NewPathAllowed(path);
            Check(ownPath, "Added object/component outside permitted new art: " + item.Name, failures);
            if (!ownPath) continue;
            bool pickup = PickupRoots.Any(root => Under(path, root + "/AdultVisual"));
            bool okay = BaseArtTypes.Contains(type);
            if (pickup) okay = type == "UnityEngine.GameObject" || type == "UnityEngine.Transform" || type == "UnityEngine.MeshFilter" || type == "UnityEngine.MeshRenderer";
            else if (Under(path, ArtRoot + "/AnimatedFurniture"))
                okay |= new[] { "UnityEngine.Animator", "MirrorOfLife.LabInteractable", "MirrorOfLife.AnimatedRoomFurniture", "MirrorOfLife.ChildhoodRoomHighlight" }.Contains(type) ||
                    (path == ArtRoot + "/AnimatedFurniture" && type == "MirrorOfLife.ChildhoodRoomChinese");
            else if (Under(path, ArtRoot + "/_AdultRoomLighting"))
                okay |= type == "UnityEngine.Light" || type == "UnityEngine.Rendering.Universal.UniversalAdditionalLightData";
            else if (path == ArtRoot) okay |= type == "MirrorOfLife.ChildhoodRoomChinese";
            Check(okay, "Unexpected new component type: " + item.Name, failures);
        }
        Check(newPaths.Contains(ArtRoot), "Missing dedicated adult art root", failures);
        foreach (var root in PickupRoots) Check(newPaths.Contains(root + "/AdultVisual"), "Missing dedicated pickup visual root: " + root, failures);
        foreach (var renderer in find("_MirrorWorld").GetComponentsInChildren<Renderer>(true))
            Check((renderer.renderingLayerMask & 4u) == 0, "2D renderer receives optional room-only light mask 4: " + PathOf(renderer.transform), failures);
        var lightRoot = find(ArtRoot).Find("_AdultRoomLighting");
        if (lightRoot != null)
            foreach (var light in lightRoot.GetComponentsInChildren<Light>(true))
            {
                var data = light.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                Check(data != null && data.renderingLayers == 4u && data.shadowRenderingLayers == 4u && !data.customShadowLayers,
                    "New room light must affect only rendering/shadow layer value 4: " + PathOf(light.transform), failures);
            }
        var furniture = find(ArtRoot).GetComponentsInChildren<AnimatedRoomFurniture>(true);
        Check(furniture.Length == declaredParts.Length, "Furniture count differs from final manifest; possible old-revision leftovers", failures);
        foreach (var part in declaredParts)
        {
            string id = part.Value<string>("id");
            Check(furniture.Count(f => PathOf(f.transform).Contains("/" + id + "/")) == 1, "Missing/duplicate final furniture part: " + id, failures);
        }
        foreach (var value in furniture)
        {
            var prop = value.GetComponent<LabInteractable>(); var highlight = value.GetComponent<ChildhoodRoomHighlight>();
            Check(value.interactionAgeMask == 4 && value.IsConfigured && prop != null && prop.kind == InteractionKind.Open && prop.ageMask == 4 &&
                prop.session != null && prop.session.transform.name == "_Systems" && string.IsNullOrEmpty(prop.itemId) && string.IsNullOrEmpty(prop.requiredItemId) &&
                prop.stageLinks.Length == 0 && highlight != null && highlight.includeAdultRoom && highlight.session == prop.session &&
                Mathf.Abs(highlight.widthPixels - 1.25f) < .00001f, "Invalid adult-only furniture/outline binding: " + PathOf(value.transform), failures);
        }
        var localizers = find(ArtRoot).GetComponentsInChildren<ChildhoodRoomChinese>(true);
        Check(localizers.Length == 1 && PathOf(localizers[0].transform) == ArtRoot + "/AnimatedFurniture" && localizers[0].includeAdultRoomFont &&
            !localizers[0].includeStudentStage && localizers[0].roomRoot == find(ArtRoot) && localizers[0].adultHud != null &&
            localizers[0].adultHud.session == localizers[0].session, "Adult font-only localizer scope changed", failures);
        Check(all.SelectMany(t => t.GetComponents<BookProjectionSource>()).Count() == 2, "Wrong book-source count", failures);
        Check(all.SelectMany(t => t.GetComponents<AdultSuitcasePickup>()).Count() == 1, "Wrong room suitcase count", failures);
        Check(all.SelectMany(t => t.GetComponents<AdultWorkSuitcase>()).Count() == 1, "Wrong 2D suitcase count", failures);
        ValidateRetainedBed(find, failures);
        Check(Hash("ArtSource/SharedRoom/Templates/MirrorOfLife_RoomTemplate.blend") == "52d008545f2f9633fc2a80e4646858c7401cbe47549df72b1c48e95733363114", "Original shared template source was modified", failures);
        string label = requireSaved ? "Saved" : "Current";
        Directory.CreateDirectory(EvidenceRoot);
        File.WriteAllText(EvidenceRoot + "/TemplateCore_" + label + ".json", after.ToString(Formatting.Indented));
        var report = new JObject { ["success"] = failures.Count == 0, ["saved"] = !(bool)after["dirty"],
            ["baselineSha256"] = Hash(EvidenceRoot + "/Core_Baseline.json"), ["layoutSha256"] = Hash(layoutPath),
            ["reviewedSourceHashes"] = JObject.FromObject(ReviewedSourceHashes), ["originalRecordCount"] = oldObjects.Count,
            ["reviewedChangedRecords"] = changes, ["newArtObjectCount"] = newPaths.Count, ["failures"] = failures };
        report["reviewedTemplatePolicy"] = reviewedTemplatePolicy.DeepClone();
        report["roomCameraDerivedPose"] = new JObject { ["path"] = cmRoomPath,
            ["liveState"] = cmIsOriginal ? "OriginalSavedPose" : cmIsDerived ? "ExactFollowDerivedPose" : "UnexpectedPose",
            ["derivedWorldPosition"] = PoseVector(cmDerived), ["savedTransformMatchesOriginalYaml"] = cmDiskUnchanged };
        File.WriteAllText(EvidenceRoot + "/TemplateProtection_" + label + ".json", report.ToString(Formatting.Indented));
        if (failures.Count != 0) throw new InvalidOperationException("Template room protection failed; read UnityPreparation/TemplateProtection_" + label + ".json.");
        return report.ToString(Formatting.Indented);
    }
    static string PathOf(Transform value)
    {
        var names = new List<string>();
        for (var t = value; t != null; t = t.parent)
        {
            var siblings = t.parent == null ? t.gameObject.scene.GetRootGameObjects().Select(g => g.transform).ToArray() : t.parent.Cast<Transform>().ToArray();
            var same = siblings.Where(s => s.name == t.name).ToArray();
            names.Add(t.name + (same.Length > 1 ? "[" + Array.IndexOf(same, t) + "]" : ""));
        }
        names.Reverse(); return string.Join("/", names.ToArray());
    }

}
}
#endif


