using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Evidence-only Level02 audit. Reuses the tested Drawer Capture_Common serialization scheme.
    // Does not edit, dirty, save, load, or enter Play Mode. No runtime testing framework is installed.
    public static class StudentTownVerification
    {
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity";
        public const string Evidence = "Documentation/Verification/StudentTownLevel02_20261023";
        public const string LevelPath = "_MirrorWorld/Level02_Student";
        public const string ArtPath = "_MirrorWorld/_StudentTown_Level02";
        const string BaselineFile = Evidence + "/Before/Protection_Baseline.json";
        static readonly string[] VisualFields = { "m_Enabled", "m_Materials", "m_CastShadows", "m_ReceiveShadows" };
        static readonly HashSet<Type> NewTypes = new HashSet<Type> {
            typeof(Transform), typeof(MeshFilter), typeof(MeshRenderer), typeof(SpriteRenderer), typeof(TextMesh),
            typeof(ChildTownParallaxLayer), typeof(ChildTownCloudDrift)
        };

        static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        static string Absolute(string path) { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", path)); }
        static bool Under(string path, string root) { return path == root || path.StartsWith(root + "/", StringComparison.Ordinal); }
        static string Hash(string path)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(Absolute(path)))).Replace("-", "").ToLowerInvariant();
        }
        static Scene Current()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating,
                "Require idle Edit Mode; root owns Unity.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.IsValid() && scene.isLoaded && scene.path == ScenePath, "Require formal Level02.");
            return scene;
        }
        static string PathOf(Transform transform)
        {
            // Keep existing duplicate-name handling from the previous student-room audits.
            var names = new List<string>();
            for (var t = transform; t != null; t = t.parent)
            {
                var siblings = t.parent == null ? t.gameObject.scene.GetRootGameObjects().Select(g => g.transform).ToArray() : t.parent.Cast<Transform>().ToArray();
                var same = siblings.Where(s => s.name == t.name).ToArray();
                names.Add(t.name + (same.Length > 1 ? "[" + Array.IndexOf(same, t) + "]" : ""));
            }
            names.Reverse(); return string.Join("/", names.ToArray());
        }
        static string Key(Component value) { return PathOf(value.transform) + "::" + value.GetType().FullName + "[" + Array.IndexOf(value.GetComponents(value.GetType()), value) + "]"; }
        static string Reference(Object value)
        {
            if (value == null) return "null";
            string path = AssetDatabase.GetAssetPath(value);
            if (!string.IsNullOrEmpty(path))
            {
                string guid; long id;
                return AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value, out guid, out id) ? "asset:" + path + "#" + guid + ":" + id : "asset:" + path + "#" + value.name;
            }
            var component = value as Component; if (component != null) return "scene:" + Key(component);
            var go = value as GameObject; if (go != null) return "scene:" + PathOf(go.transform) + "::GameObject";
            return "object:" + value.GetType().FullName + ":" + value.name;
        }
        static JObject CaptureObject(Object value)
        {
            var raw = JObject.Parse(EditorJsonUtility.ToJson(value));
            foreach (var property in raw.Descendants().OfType<JProperty>().Where(p => p.Name == "instanceID").ToArray()) property.Value = 0;
            var refs = new JObject(); var so = new SerializedObject(value); var it = so.GetIterator();
            while (it.Next(true)) if (it.propertyType == SerializedPropertyType.ObjectReference) refs[it.propertyPath] = Reference(it.objectReferenceValue);
            return new JObject { ["type"] = value.GetType().FullName, ["raw"] = raw, ["refs"] = refs };
        }
        static JObject Pose(Transform value)
        {
            // Match the saved baseline's parsed numeric types; keep exact JSON equality, with no tolerance.
            return JObject.Parse(JObject.FromObject(new { localPosition = new[] { value.localPosition.x, value.localPosition.y, value.localPosition.z },
                localRotation = new[] { value.localRotation.x, value.localRotation.y, value.localRotation.z, value.localRotation.w },
                localScale = new[] { value.localScale.x, value.localScale.y, value.localScale.z },
                position = new[] { value.position.x, value.position.y, value.position.z },
                rotation = new[] { value.rotation.x, value.rotation.y, value.rotation.z, value.rotation.w },
                scale = new[] { value.lossyScale.x, value.lossyScale.y, value.lossyScale.z } }).ToString(Newtonsoft.Json.Formatting.None));
        }
        static JObject FileHashes(Scene scene)
        {
            var paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in AssetDatabase.GetDependencies(scene.path, true)) if (path.StartsWith("Assets/", StringComparison.Ordinal) && path != ScenePath) paths.Add(path);
            foreach (string root in new[] { "Assets/_MirrorOfLife/Scripts/Runtime", "Assets/_MirrorOfLife/Data", "Assets/_MirrorOfLife/Scenes", "ProjectSettings" })
                if (Directory.Exists(Absolute(root))) foreach (string file in Directory.GetFiles(Absolute(root), "*", SearchOption.AllDirectories))
                {
                    string path = file.Substring(Absolute("").TrimEnd(Path.DirectorySeparatorChar).Length + 1).Replace('\\', '/');
                    if (path != ScenePath) paths.Add(path);
                }
            foreach (string path in paths.ToArray()) if (File.Exists(Absolute(path + ".meta"))) paths.Add(path + ".meta");
            var hashes = new JObject();
            foreach (string path in paths.OrderBy(p => p, StringComparer.Ordinal)) if (File.Exists(Absolute(path))) hashes[path] = Hash(path);
            return hashes;
        }
        static JObject Capture(Scene scene, bool baseline)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            Require(all.Any(t => PathOf(t) == LevelPath) && all.Any(t => PathOf(t) == "_Room3D"), "Original room and student route are required.");
            var objects = new JObject(); var poses = new JObject(); var renderers = new JArray();
            foreach (var transform in all)
            {
                string path = PathOf(transform);
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) == 0, "Missing script: " + path);
                objects[path + "::GameObject"] = CaptureObject(transform.gameObject); poses[path] = Pose(transform);
                foreach (var component in transform.GetComponents<Component>())
                {
                    Require(component != null, "Missing component: " + path);
                    objects[Key(component)] = CaptureObject(component);
                    if (component is Renderer && Under(path, LevelPath)) renderers.Add(Key(component));
                }
            }
            var getter = typeof(RenderSettings).GetMethod("GetRenderSettings", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Require(getter != null, "RenderSettings accessor is missing.");
            var nativeSettings = getter.Invoke(null, null) as Object; Require(nativeSettings != null, "RenderSettings is missing.");
            string saved = File.ReadAllText(Absolute(ScenePath)).Replace("\r\n", "\n");
            string settings = string.Join("\n", Regex.Matches(saved, @"^--- !u!(104|157) &[^\n]+\n[\s\S]*?(?=^--- !u!|\z)", RegexOptions.Multiline).Cast<Match>().Select(m => m.Value.TrimEnd()));
            var session = all.SelectMany(t => t.GetComponents<GameSession>()).Single();
            Require(session.sideCamera != null, "Missing existing sideCamera.");
            var result = new JObject { ["schema"] = 1, ["scene"] = scene.path, ["utc"] = DateTime.UtcNow.ToString("O"), ["dirty"] = scene.isDirty,
                ["objects"] = objects, ["poses"] = poses, ["rendererVisualExceptions"] = renderers,
                ["renderSettings"] = CaptureObject(nativeSettings), ["savedRenderAndLightmapSettings"] = settings,
                ["sideCameraTransform"] = Reference(session.sideCamera.transform), ["allowedArtRoot"] = ArtPath,
                ["liveLayoutSha256"] = Hash(Evidence + "/Before/LiveLayout.json") };
            if (baseline) result["protectedFiles"] = FileHashes(scene);
            return result;
        }
        static string ObjectPath(string key) { return key.Split(new[] { "::" }, StringSplitOptions.None)[0]; }
        static JObject Normalize(JToken token, bool rendererVisuals, HashSet<string> newPaths)
        {
            var result = (JObject)token.DeepClone(); var raw = (JObject)result["raw"]; var refs = (JObject)result["refs"];
            if (rendererVisuals)
                foreach (string field in VisualFields)
                {
                    // EditorJsonUtility wraps Unity 6 built-ins in e.g. {"MeshRenderer": {...}}.
                    foreach (var property in raw.Descendants().OfType<JProperty>().Where(p => p.Name == field).ToArray()) property.Remove();
                    foreach (var property in refs.Properties().Where(p => p.Name == field || p.Name.StartsWith(field + ".", StringComparison.Ordinal)).ToArray()) property.Remove();
                }
            if ((string)result["type"] == typeof(Transform).FullName && newPaths.Count > 0)
            {
                var children = refs.Properties().Where(p => p.Name.StartsWith("m_Children.Array.data[", StringComparison.Ordinal)).ToArray();
                var keep = children.Where(p => !newPaths.Contains(ObjectPath(((string)p.Value).Replace("scene:", "")))).Select(p => p.Value.DeepClone()).ToArray();
                foreach (var property in children) property.Remove();
                for (int i = 0; i < keep.Length; i++) refs["m_Children.Array.data[" + i + "]"] = keep[i];
                // Preserve count/order of all original children; remove only authorized new art children.
                foreach (var property in raw.Descendants().OfType<JProperty>().Where(p => p.Name == "m_Children").ToArray())
                    property.Value = new JArray(keep.Select(p => new JObject { ["instanceID"] = 0 }));
            }
            return result;
        }
        static string Write(string path, JObject value, bool createNew)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Absolute(path)));
            string json = value.ToString(Newtonsoft.Json.Formatting.Indented);
            using (var stream = new FileStream(Absolute(path), createNew ? FileMode.CreateNew : FileMode.Create, FileAccess.Write, FileShare.Read))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(json);
            return json;
        }
        public static string CaptureBaseline()
        {
            var scene = Current(); Require(!scene.isDirty, "Save the reviewed original Level02 before baseline capture.");
            Require(!File.Exists(Absolute(BaselineFile)), "Baseline already exists; do not overwrite it.");
            Require(!scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Any(t => Under(PathOf(t), ArtPath)), "Capture before adding town art.");
            var value = Capture(scene, true); Write(BaselineFile, value, true);
            return new JObject { ["success"] = true, ["baseline"] = BaselineFile, ["objectsAndComponents"] = ((JObject)value["objects"]).Count, ["protectedFiles"] = ((JObject)value["protectedFiles"]).Count }.ToString();
        }
        public static string ValidateCurrent(bool requireSaved = false)
        {
            var scene = Current(); if (requireSaved) Require(!scene.isDirty, "Final check requires saved Level02.");
            var before = JObject.Parse(File.ReadAllText(Absolute(BaselineFile))); var after = Capture(scene, false);
            Require((int)before["schema"] == 1 && (string)before["scene"] == ScenePath && (string)before["allowedArtRoot"] == ArtPath, "Baseline mismatch.");
            var oldObjects = (JObject)before["objects"]; var newObjects = (JObject)after["objects"];
            var newPaths = new HashSet<string>(((JObject)after["poses"]).Properties().Where(p => before["poses"][p.Name] == null).Select(p => p.Name), StringComparer.Ordinal);
            var allowedRenderers = new HashSet<string>(before["rendererVisualExceptions"].Values<string>(), StringComparer.Ordinal);
            var failures = new JArray(); var visualChanges = new JArray(); var checks = new JObject();
            foreach (var item in oldObjects.Properties())
            {
                var current = newObjects[item.Name];
                if (current == null) { failures.Add("Original object/component missing: " + item.Name); continue; }
                bool visual = allowedRenderers.Contains(item.Name);
                if (!JToken.DeepEquals(Normalize(item.Value, visual, newPaths), Normalize(current, visual, newPaths))) failures.Add("Protected original serialization changed: " + item.Name);
                else if (visual && !JToken.DeepEquals(item.Value, current)) visualChanges.Add(item.Name);
            }
            foreach (var item in ((JObject)before["poses"]).Properties())
                if (!JToken.DeepEquals(item.Value, after["poses"][item.Name])) failures.Add("Original world/local pose changed: " + item.Name);
            checks["allOriginalObjectsTransformsAndNonVisualFieldsUnchanged"] = failures.Count == 0;
            Func<JProperty, bool> exact = p => JToken.DeepEquals(p.Value, newObjects[p.Name]);
            checks["room3DEveryComponentUnchanged"] = oldObjects.Properties().Where(p => Under(ObjectPath(p.Name), "_Room3D")).All(exact);
            checks["originalColliderComponentsUnchanged"] = oldObjects.Properties().Where(p => ((string)p.Value["type"]).Contains("Collider") || (string)p.Value["type"] == typeof(CharacterController).FullName).All(exact);
            checks["originalCamerasCinemachineAndURPUnchanged"] = oldObjects.Properties().Where(p => (string)p.Value["type"] == typeof(Camera).FullName || ((string)p.Value["type"]).StartsWith("Unity.Cinemachine.", StringComparison.Ordinal) || ((string)p.Value["type"]).Contains("AdditionalCameraData")).All(exact);
            checks["allOriginalGameplayChineseAndTransitionComponentsUnchanged"] = oldObjects.Properties().Where(p => ((string)p.Value["type"]).StartsWith("MirrorOfLife.", StringComparison.Ordinal) || (string)p.Value["type"] == typeof(TextMesh).FullName).All(exact);
            int artFailures = failures.Count;
            foreach (var item in newObjects.Properties().Where(p => oldObjects[p.Name] == null))
                if (!newPaths.Contains(ObjectPath(item.Name)) || !Under(ObjectPath(item.Name), ArtPath)) failures.Add("Added component on old/out-of-scope object: " + item.Name);
            var art = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => newPaths.Contains(PathOf(t))).ToArray();
            if (art.Length == 0) failures.Add("No new town art found.");
            foreach (var transform in art)
            {
                string path = PathOf(transform);
                if (!Under(path, ArtPath)) failures.Add("New object outside allowed art root: " + path);
                foreach (var component in transform.GetComponents<Component>())
                {
                    if (component == null || !NewTypes.Contains(component.GetType())) { failures.Add("Forbidden new component: " + path + " / " + (component == null ? "missing" : component.GetType().FullName)); continue; }
                    var renderer = component as Renderer;
                    if (renderer != null && (renderer.shadowCastingMode != ShadowCastingMode.Off || renderer.receiveShadows)) failures.Add("New art casts/receives shadows: " + Key(renderer));
                    var parallax = component as ChildTownParallaxLayer;
                    if (parallax != null && Reference(parallax.cameraTransform) != (string)before["sideCameraTransform"]) failures.Add("Parallax is not bound to existing sideCamera: " + Key(parallax));
                }
            }
            checks["newArtOnlyAndNoColliderLightCameraShadowOrUnexpectedScript"] = artFailures == failures.Count;
            foreach (string section in new[] { "renderSettings", "savedRenderAndLightmapSettings", "sideCameraTransform", "liveLayoutSha256" })
            {
                bool equal = JToken.DeepEquals(before[section], after[section]); checks[section + "Unchanged"] = equal;
                if (!equal) failures.Add("Protected section changed: " + section);
            }
            var changedFiles = new JArray();
            foreach (var item in ((JObject)before["protectedFiles"]).Properties())
                if (!File.Exists(Absolute(item.Name)) || Hash(item.Name) != (string)item.Value) changedFiles.Add(item.Name);
            checks["existingDependenciesMaterialsRuntimeChineseDataScenesAndProjectSettingsUnchanged"] = changedFiles.Count == 0;
            foreach (string path in changedFiles.Values<string>()) failures.Add("Protected asset changed: " + path);
            // Comparing every original MonoBehaviour/ref above protects gameplay, mirror, Chinese text,
            // closedVisuals, checkpoint refs, inventory IDs, transfer configuration and camera bindings.
            string suffix = requireSaved ? "Saved" : "Current";
            Write(Evidence + "/Protection_" + suffix + "Snapshot.json", after, false);
            var report = new JObject { ["success"] = failures.Count == 0, ["scene"] = scene.path, ["saved"] = !scene.isDirty,
                ["utc"] = DateTime.UtcNow.ToString("O"), ["checks"] = checks, ["permittedRendererChanges"] = visualChanges,
                ["newArtObjectCount"] = art.Length, ["changedProtectedFiles"] = changedFiles, ["failures"] = failures };
            string json = Write(Evidence + "/Protection_" + suffix + "Report.json", report, false);
            Require(failures.Count == 0, "Student town protection failed. Inspect Protection_" + suffix + "Report.json before saving.");
            return json;
        }
    }
}
