using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Read-only scene audit. The only writes are evidence files outside Assets.
    public static class ChildTownProtection
    {
        public const string ScenePath = ChildCourtyardFullIntegration.ScenePath;
        public const string Evidence = "Documentation/Verification/ChildTownLevel1_20261022";
        const string BeforeFile = Evidence + "/Protection_Before.json";
        const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;

        [Serializable] sealed class Snapshot
        {
            public int schemaVersion = 1;
            public string scenePath, capturedUtc;
            public string collision, room, gameplay, roomObjects, originalTransforms, cameras;
            public string renderSettings, savedSceneSettings, lightingSettings, lightingSettingsAsset;
            public string[] protectedPaths;
            public int colliderCount, cameraCount;
        }
        [Serializable] sealed class ObjectState
        {
            public string path, tag, staticFlags;
            public int layer;
            public bool activeSelf, activeInHierarchy;
            public Vector3 localPosition, localScale, worldPosition, worldScale;
            public Quaternion localRotation, worldRotation;
        }
        [Serializable] sealed class StateRows { public ObjectState[] rows; }
        [Serializable] sealed class PropertyRow { public string name, value; }
        [Serializable] sealed class PropertyRows { public PropertyRow[] rows; }
        [Serializable] sealed class Check { public string name, detail; public bool pass; }
        [Serializable] sealed class Report
        {
            public bool success, savedSceneVerified;
            public string scenePath, checkedUtc, error;
            public int colliderCount, cameraCount;
            public Check[] checks;
        }

        static string Absolute(string relative) { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", relative)); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static string FullPath(Transform value) { return value.parent == null ? value.name : FullPath(value.parent) + "/" + value.name; }
        static object Reuse(string method, params object[] args)
        {
            var found = typeof(ChildCourtyardFullIntegration).GetMethod(method, PrivateStatic);
            Require(found != null, "Courtyard protection helper is missing: " + method);
            try { return found.Invoke(null, args); }
            catch (TargetInvocationException exception) { throw new InvalidOperationException(method + ": " + exception.InnerException?.Message, exception.InnerException ?? exception); }
        }
        static string Field(object value, string name)
        {
            var field = value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Require(field != null, "Missing capture field: " + name);
            return (string)field.GetValue(value);
        }
        static string StableJson(Object value) { return (string)Reuse("StableJson", value, Array.Empty<string>()); }
        static string StableReference(Object value) { return (string)Reuse("StableReference", value); }
        static void Idle()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling,
                "Protection checks require idle Edit Mode.");
        }
        static Scene CurrentScene()
        {
            Idle();
            var scene = SceneManager.GetActiveScene();
            Require(scene.IsValid() && scene.isLoaded && scene.path == ScenePath,
                "The active scene must be " + ScenePath);
            return scene;
        }
        static GameObject Root(Scene scene, string name)
        {
            var matches = scene.GetRootGameObjects().Where(go => go.name == name).ToArray();
            Require(matches.Length == 1, "Expected exactly one scene root: " + name);
            return matches[0];
        }
        static Transform Find(Scene scene, string path)
        {
            int slash = path.IndexOf('/');
            var root = Root(scene, slash < 0 ? path : path.Substring(0, slash));
            var value = slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            Require(value != null, "Original protected object is missing: " + path);
            return value;
        }
        static ObjectState State(Transform value)
        {
            return new ObjectState { path = FullPath(value), tag = value.tag, layer = value.gameObject.layer,
                staticFlags = GameObjectUtility.GetStaticEditorFlags(value.gameObject).ToString(),
                activeSelf = value.gameObject.activeSelf, activeInHierarchy = value.gameObject.activeInHierarchy,
                localPosition = value.localPosition, localRotation = value.localRotation, localScale = value.localScale,
                worldPosition = value.position, worldRotation = value.rotation, worldScale = value.lossyScale };
        }
        static string States(IEnumerable<Transform> values)
        {
            return JsonUtility.ToJson(new StateRows { rows = values.Distinct().OrderBy(FullPath, StringComparer.Ordinal).Select(State).ToArray() });
        }
        static string[] ProtectedPaths(Scene scene)
        {
            var mirror = Root(scene, "_MirrorWorld");
            var level = mirror.transform.Find("Level01_Child");
            Require(level != null, "Level01_Child is missing.");
            var values = new HashSet<Transform>();
            var paths = (IEnumerable<string>)Reuse("ExpectedCorePaths");
            foreach (string path in paths)
            {
                var value = level.Find(path);
                Require(value != null, "Original core is missing: " + path);
                values.Add(value);
            }
            foreach (var collider in mirror.GetComponentsInChildren<Collider>(true)) values.Add(collider.transform);
            // Include gameplay containers so deactivation/layer changes cannot hide behind an unchanged Collider JSON.
            foreach (var value in values.ToArray())
                for (var parent = value.parent; parent != null; parent = parent.parent) values.Add(parent);
            foreach (var checkpoint in level.GetComponentsInChildren<CheckpointPoint>(true))
                if (checkpoint.respawnPoint != null) values.Add(checkpoint.respawnPoint);
            return values.Select(FullPath).OrderBy(path => path, StringComparer.Ordinal).ToArray();
        }
        static Camera[] Cameras(Scene scene)
        {
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Camera>(true))
                .OrderBy(camera => FullPath(camera.transform), StringComparer.Ordinal).ToArray();
        }
        static string CameraSnapshot(Scene scene)
        {
            var values = Cameras(scene);
            var rows = new List<string> { States(values.Select(camera => camera.transform)) };
            foreach (var camera in values)
            {
                rows.Add(FullPath(camera.transform) + "|Camera|" + StableJson(camera));
                foreach (var component in camera.GetComponents<Component>().Where(component => component != null &&
                    (component is AudioListener || component.GetType().FullName == "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData"))
                    .OrderBy(component => component.GetType().FullName, StringComparer.Ordinal))
                    rows.Add(FullPath(component.transform) + "|" + component.GetType().FullName + "|" + StableJson(component));
            }
            return string.Join("\n", rows);
        }
        static string PropertyValue(object value)
        {
            if (value == null) return "null";
            var unityObject = value as Object;
            if (value is Object) return StableReference(unityObject);
            if (value is float) return ((float)value).ToString("R", CultureInfo.InvariantCulture);
            if (value is double) return ((double)value).ToString("R", CultureInfo.InvariantCulture);
            var type = value.GetType();
            if (type.IsEnum || type.IsPrimitive || value is string) return Convert.ToString(value, CultureInfo.InvariantCulture);
            if (value is SphericalHarmonicsL2)
            {
                var probe = (SphericalHarmonicsL2)value;
                var coefficients = new List<string>();
                for (int channel = 0; channel < 3; channel++)
                    for (int index = 0; index < 9; index++) coefficients.Add(probe[channel, index].ToString("R", CultureInfo.InvariantCulture));
                return string.Join(",", coefficients);
            }
            return JsonUtility.ToJson(value);
        }
        static string CurrentRenderSettings()
        {
            // Reflection keeps this compatible with the installed Unity version without changing any setting.
            return JsonUtility.ToJson(new PropertyRows { rows = typeof(RenderSettings).GetProperties(BindingFlags.Public | BindingFlags.Static)
                // Unity 6's obsolete Cubemap getter throws when customReflectionTexture is null/non-cubemap.
                // The modern customReflectionTexture property below preserves the actual reference.
                .Where(property => property.CanRead && property.GetIndexParameters().Length == 0 && property.Name != "customReflection")
                .OrderBy(property => property.Name, StringComparer.Ordinal)
                .Select(property => new PropertyRow { name = property.Name, value = PropertyValue(property.GetValue(null, null)) }).ToArray() });
        }
        static string SavedSceneSettings()
        {
            string text = File.ReadAllText(Absolute(ScenePath)).Replace("\r\n", "\n");
            var chunks = Regex.Matches(text, @"^--- !u!(104|157) &[^\n]+\n[\s\S]*?(?=^--- !u!|\z)", RegexOptions.Multiline)
                .Cast<Match>().Select(match => match.Value.TrimEnd()).ToArray();
            Require(chunks.Length == 2, "Expected serialized RenderSettings and LightmapSettings in the saved scene.");
            return string.Join("\n", chunks);
        }
        static string LightingAssetData(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return "null";
            var asset = AssetDatabase.LoadAssetAtPath<LightingSettings>(assetPath);
            Require(asset != null, "Original LightingSettings asset is missing: " + assetPath);
            return StableJson(asset);
        }
        static Snapshot Capture(Scene scene, string[] protectedPaths, bool captureCurrentSettings)
        {
            object context = Reuse("ReadContext", scene);
            object legacy = Reuse("Capture", context);
            var mirror = Root(scene, "_MirrorWorld");
            var room = Root(scene, "_Room3D");
            var result = new Snapshot { scenePath = ScenePath, capturedUtc = DateTime.UtcNow.ToString("O"),
                collision = Field(legacy, "collision"), room = Field(legacy, "room"), gameplay = Field(legacy, "gameplay"),
                roomObjects = States(room.GetComponentsInChildren<Transform>(true)),
                protectedPaths = protectedPaths ?? ProtectedPaths(scene), cameras = CameraSnapshot(scene),
                savedSceneSettings = SavedSceneSettings(), colliderCount = mirror.GetComponentsInChildren<Collider>(true).Length,
                cameraCount = Cameras(scene).Length };
            result.originalTransforms = States(result.protectedPaths.Select(path => Find(scene, path)));
            if (captureCurrentSettings)
            {
                Require(scene == SceneManager.GetActiveScene(), "Live lighting capture requires the active scene.");
                result.renderSettings = CurrentRenderSettings();
                LightingSettings settings;
                result.lightingSettingsAsset = Lightmapping.TryGetLightingSettings(out settings) && settings != null ? AssetDatabase.GetAssetPath(settings) : "";
                Require(settings == null || !string.IsNullOrEmpty(result.lightingSettingsAsset), "Save the LightingSettings asset before capturing a baseline.");
                result.lightingSettings = settings == null ? "null" : StableJson(settings);
            }
            return result;
        }
        static Snapshot ReadBaseline()
        {
            Require(File.Exists(Absolute(BeforeFile)), "Run CaptureBaseline before changing the level.");
            var baseline = JsonUtility.FromJson<Snapshot>(File.ReadAllText(Absolute(BeforeFile)));
            Require(baseline != null && baseline.schemaVersion == 1 && baseline.scenePath == ScenePath && baseline.protectedPaths != null,
                "Invalid or incompatible town baseline.");
            return baseline;
        }
        static Check Equal(string name, string expected, string actual)
        {
            bool same = string.Equals(expected, actual, StringComparison.Ordinal);
            return new Check { name = name, pass = same, detail = same ? "unchanged" : "differs from protected baseline" };
        }
        static Report Compare(Snapshot before, Snapshot after, bool saved)
        {
            var checks = new List<Check> {
                Equal("mirrorColliders", before.collision, after.collision),
                Equal("roomComponents", before.room, after.room),
                Equal("roomObjectStates", before.roomObjects, after.roomObjects),
                Equal("gameplayExceptVisualBindings", before.gameplay, after.gameplay),
                Equal("originalTransformsAndObjectStates", before.originalTransforms, after.originalTransforms),
                Equal("camerasAndURP", before.cameras, after.cameras),
                Equal("savedRenderAndLightmapSettings", before.savedSceneSettings, after.savedSceneSettings),
                Equal("lightingSettingsAssetData", before.lightingSettings, LightingAssetData(before.lightingSettingsAsset)) };
            if (!saved)
            {
                checks.Add(Equal("liveRenderSettings", before.renderSettings, after.renderSettings));
                checks.Add(Equal("liveLightingSettingsReference", before.lightingSettingsAsset, after.lightingSettingsAsset));
                checks.Add(Equal("liveLightingSettingsData", before.lightingSettings, after.lightingSettings));
            }
            bool success = checks.All(check => check.pass);
            return new Report { success = success, savedSceneVerified = saved && success, scenePath = ScenePath,
                checkedUtc = DateTime.UtcNow.ToString("O"), colliderCount = after.colliderCount, cameraCount = after.cameraCount, checks = checks.ToArray() };
        }
        static void WriteNew(string path, string contents)
        {
            using (var stream = new FileStream(Absolute(path), FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(contents);
        }
        static string WriteReport(string file, Report report)
        {
            Directory.CreateDirectory(Absolute(Evidence));
            string json = JsonUtility.ToJson(report, true);
            File.WriteAllText(Absolute(Evidence + "/" + file), json, new UTF8Encoding(false));
            return json;
        }
        public static string CaptureBaseline()
        {
            var scene = CurrentScene();
            if (File.Exists(Absolute(BeforeFile)))
            {
                var existing = ReadBaseline();
                var report = Compare(existing, Capture(scene, existing.protectedPaths, true), false);
                Require(report.success, "Existing town baseline was retained, but protected scene state changed: " +
                    string.Join(", ", report.checks.Where(check => !check.pass).Select(check => check.name)));
                return JsonUtility.ToJson(report, true);
            }
            Require(!scene.isDirty, "Save Level1TestScene before capturing the town baseline; this helper never saves scenes.");
            string backupPath = Evidence + "/Before_Town.unity.txt";
            Require(!File.Exists(Absolute(backupPath)), "The original scene backup already exists and will not be overwritten.");
            var baseline = Capture(scene, null, true);
            Directory.CreateDirectory(Absolute(Evidence));
            WriteNew(backupPath, File.ReadAllText(Absolute(ScenePath)));
            WriteNew(BeforeFile, JsonUtility.ToJson(baseline, true));
            return JsonUtility.ToJson(new Report { success = true, scenePath = ScenePath, checkedUtc = baseline.capturedUtc,
                colliderCount = baseline.colliderCount, cameraCount = baseline.cameraCount,
                checks = new[] { new Check { name = "baselineCreated", pass = true, detail = BeforeFile + "; " + backupPath } } }, true);
        }
        public static string ValidateCurrent()
        {
            Report report;
            try
            {
                var scene = CurrentScene();
                var baseline = ReadBaseline();
                report = Compare(baseline, Capture(scene, baseline.protectedPaths, true), false);
            }
            catch (Exception exception)
            {
                WriteReport("Protection_After.json", new Report { success = false, scenePath = ScenePath,
                    checkedUtc = DateTime.UtcNow.ToString("O"), error = exception.Message, checks = Array.Empty<Check>() });
                throw new InvalidOperationException("Town protection could not validate the current scene: " + exception.Message, exception);
            }
            string json = WriteReport("Protection_After.json", report);
            Require(report.success, "Town protection failed; scene must not be saved. See Protection_After.json: " +
                string.Join(", ", report.checks.Where(check => !check.pass).Select(check => check.name)));
            return json;
        }
        public static string ValidateSaved()
        {
            Scene preview = default(Scene);
            try
            {
                Idle();
                var baseline = ReadBaseline();
                preview = EditorSceneManager.OpenPreviewScene(ScenePath);
                Require(preview.IsValid() && preview.isLoaded, "Could not open the saved scene for independent validation.");
                // Preview scenes do not become active. Read scene settings directly from their serialized scene file.
                return WriteReport("Protection_Saved.json", Compare(baseline, Capture(preview, baseline.protectedPaths, false), true));
            }
            catch (Exception exception)
            {
                return WriteReport("Protection_Saved.json", new Report { success = false, scenePath = ScenePath,
                    checkedUtc = DateTime.UtcNow.ToString("O"), error = exception.Message, checks = Array.Empty<Check>() });
            }
            finally { if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview); }
        }
    }
}
