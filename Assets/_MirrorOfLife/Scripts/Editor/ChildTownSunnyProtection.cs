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
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    // Evidence-only audit for the explicitly authorized start extension; never edits a scene.
    public static class ChildTownSunnyProtection
    {
        public const string ScenePath = ChildTownProtection.ScenePath;
        public const string Evidence = "Documentation/Verification/ChildTownSunny_20261022";
        const string BeforeFile = Evidence + "/Protection_Before.json";
        const string BoundaryPath = "_MirrorWorld/Level01_Child/LeftBoundary";
        const string ExtensionPath = "_MirrorWorld/Level01_Child/StartExtension";
        const float Tolerance = .0002f;
        const string Number = @"-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?";
        static readonly Vector3 WallCenter = new Vector3(167.85f, 5f, 40f), WallSize = new Vector3(.3f, 20f, 6f);
        static readonly Vector3 FloorCenter = new Vector3(174f, -.5f, 40f), FloorSize = new Vector3(12f, 1f, 2f);

        [Serializable] sealed class Snapshot
        {
            public int schemaVersion = 1;
            public string scenePath, capturedUtc;
            public string collision, room, gameplay, roomObjects, originalTransforms, cameras;
            public string renderSettings, savedSceneSettings, lightingSettings, lightingSettingsAsset;
            public string[] protectedPaths;
            public int colliderCount, cameraCount;
            public Vector3 boundaryCenter, boundarySize, extensionCenter, extensionSize;
            public bool extensionPresent, boundarySolid, extensionSolid;
            public int extensionLayer;
            public float levelMinX;
        }
        [Serializable] sealed class ColliderRow
        {
            public string path, data;
            public Vector3 position, scale;
            public Quaternion rotation;
        }
        [Serializable] sealed class ColliderRows { public ColliderRow[] rows; }
        [Serializable] sealed class ObjectState
        {
            public string path, tag, staticFlags;
            public int layer;
            public bool activeSelf, activeInHierarchy;
            public Vector3 localPosition, localScale, worldPosition, worldScale;
            public Quaternion localRotation, worldRotation;
        }
        [Serializable] sealed class StateRows { public ObjectState[] rows; }
        [Serializable] sealed class Check { public string name, detail; public bool pass; }
        [Serializable] sealed class Report
        {
            public bool success, savedSceneVerified, beforeMutation;
            public string scenePath, checkedUtc, error;
            public int baselineColliderCount, colliderCount, cameraCount;
            public Check[] checks;
        }

        static string Absolute(string path) { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", path)); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static object Reuse(string name, params object[] args)
        {
            var method = typeof(ChildTownProtection).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
            Require(method != null, "Original town audit helper is missing: " + name);
            try { return method.Invoke(null, args); }
            catch (TargetInvocationException exception)
            { throw new InvalidOperationException(name + ": " + exception.InnerException?.Message, exception.InnerException ?? exception); }
        }
        static void Idle() { Reuse("Idle"); }
        static Scene CurrentScene() { return (Scene)Reuse("CurrentScene"); }
        static Transform Find(Scene scene, string path)
        {
            string[] parts = path.Split('/');
            var roots = scene.GetRootGameObjects().Where(value => value.name == parts[0]).ToArray();
            Require(roots.Length == 1, "Expected one original root: " + parts[0]);
            return parts.Length == 1 ? roots[0].transform : roots[0].transform.Find(string.Join("/", parts.Skip(1)));
        }
        static BoxCollider Box(Transform transform, string path)
        {
            Require(transform != null, "Original or required object is missing: " + path);
            var values = transform.GetComponents<Collider>();
            Require(values.Length == 1 && values[0] is BoxCollider, "Expected exactly one BoxCollider: " + path);
            return (BoxCollider)values[0];
        }
        static Bounds BoundsOf(BoxCollider box)
        {
            var bounds = new Bounds(box.transform.TransformPoint(box.center), Vector3.zero);
            Vector3 half = box.size * .5f;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        bounds.Encapsulate(box.transform.TransformPoint(box.center + Vector3.Scale(half, new Vector3(x, y, z))));
            return bounds;
        }
        static string PresentationLine(string gameplay)
        {
            var rows = gameplay.Split('\n').Where(row => row.Contains("|MirrorOfLife.LabPresentation|")).ToArray();
            Require(rows.Length == 1, "Expected exactly one protected LabPresentation.");
            return rows[0];
        }
        static float MinimumX(string gameplay)
        {
            var matches = Regex.Matches(PresentationLine(gameplay), "\"levelMinX\"\\s*:\\s*(" + Number + ")");
            Require(matches.Count == 1, "LabPresentation.levelMinX was not uniquely serialized.");
            return float.Parse(matches[0].Groups[1].Value, CultureInfo.InvariantCulture);
        }
        static string ControllerLine(string gameplay)
        {
            var rows = gameplay.Split('\n').Where(row => row.Contains("|MirrorOfLife.LevelOneController|")).ToArray();
            Require(rows.Length == 1, "Expected exactly one protected LevelOneController.");
            return rows[0];
        }
        static float ControllerMinimumX(string gameplay)
        {
            var matches = Regex.Matches(ControllerLine(gameplay), "\"cameraMinX\"\\s*:\\s*(" + Number + ")");
            Require(matches.Count == 1, "LevelOneController.cameraMinX was not uniquely serialized.");
            return float.Parse(matches[0].Groups[1].Value, CultureInfo.InvariantCulture);
        }
        static Snapshot Capture(Scene scene, string[] paths, bool currentSettings)
        {
            var value = Reuse("Capture", scene, paths, currentSettings);
            var result = JsonUtility.FromJson<Snapshot>(JsonUtility.ToJson(value));
            var boundary = Box(Find(scene, BoundaryPath), BoundaryPath);
            var bounds = BoundsOf(boundary);
            result.boundaryCenter = bounds.center; result.boundarySize = bounds.size;
            result.boundarySolid = boundary.enabled && !boundary.isTrigger && boundary.gameObject.activeInHierarchy;
            var extension = Find(scene, ExtensionPath);
            result.extensionPresent = extension != null;
            if (extension != null)
            {
                var box = Box(extension, ExtensionPath); bounds = BoundsOf(box);
                result.extensionCenter = bounds.center; result.extensionSize = bounds.size;
                result.extensionSolid = box.enabled && !box.isTrigger && box.gameObject.activeInHierarchy;
                result.extensionLayer = box.gameObject.layer;
            }
            result.levelMinX = MinimumX(result.gameplay);
            return result;
        }
        static bool ExceptionPath(string path) { return path == BoundaryPath || path == ExtensionPath; }
        static ColliderRows Colliders(string json)
        {
            var value = JsonUtility.FromJson<ColliderRows>(json);
            Require(value != null && value.rows != null, "Invalid collider snapshot."); return value;
        }
        static StateRows States(string json)
        {
            var value = JsonUtility.FromJson<StateRows>(json);
            Require(value != null && value.rows != null, "Invalid transform snapshot."); return value;
        }
        static string FilterCollision(string json)
        {
            var values = Colliders(json);
            values.rows = values.rows.Where(row => !ExceptionPath(row.path)).ToArray();
            return JsonUtility.ToJson(values);
        }
        static string FilterTransforms(string json)
        {
            var values = States(json);
            values.rows = values.rows.Where(row => !ExceptionPath(row.path)).ToArray();
            return JsonUtility.ToJson(values);
        }
        static string FilterGameplay(string gameplay)
        {
            string presentation = PresentationLine(gameplay);
            MinimumX(gameplay); // Require the permitted field to exist exactly once before normalizing it.
            string normalized = Regex.Replace(presentation, "\"levelMinX\"\\s*:\\s*" + Number, "\"levelMinX\":\"authorizedStartExtension\"");
            // Start() copies this controller value into the presentation; both must share the authorized bound.
            string controller = ControllerLine(gameplay);
            ControllerMinimumX(gameplay);
            string normalizedController = Regex.Replace(controller, "\"cameraMinX\"\\s*:\\s*" + Number, "\"cameraMinX\":\"authorizedStartExtension\"");
            return string.Join("\n", gameplay.Split('\n').Select(row => row == presentation ? normalized : row == controller ? normalizedController : row));
        }
        static string BoundaryMetadata(Snapshot snapshot)
        {
            var collider = Colliders(snapshot.collision).rows.Single(row => row.path == BoundaryPath);
            string data = Regex.Replace(collider.data, "\"m_(Size|Center)\"\\s*:\\s*\\{[^{}]*\\}", "\"$1\":\"authorizedBounds\"");
            var state = States(snapshot.originalTransforms).rows.Single(row => row.path == BoundaryPath);
            // The wall may move and resize, while layer, active state, trigger/material settings and rotation stay fixed.
            state.localPosition = state.worldPosition = Vector3.zero;
            state.localScale = state.worldScale = Vector3.one;
            return data + "\n" + JsonUtility.ToJson(state);
        }
        static Check CheckValue(string name, bool pass, string detail)
        { return new Check { name = name, pass = pass, detail = pass ? "unchanged / authorized" : detail }; }
        static Check Equal(string name, string before, string after)
        { return CheckValue(name, string.Equals(before, after, StringComparison.Ordinal), "differs from protected baseline"); }
        static bool Close(Vector3 a, Vector3 b) { return (a - b).sqrMagnitude <= Tolerance * Tolerance; }
        static bool MatchesBounds(Vector3 center, Vector3 size, Vector3 expectedCenter, Vector3 expectedSize)
        { return Close(center, expectedCenter) && Close(size, expectedSize); }
        static Report Compare(Snapshot before, Snapshot after, bool saved, bool beforeMutation)
        {
            var checks = new List<Check> {
                Equal("originalMirrorCollidersExceptAuthorizedWall", FilterCollision(before.collision), FilterCollision(after.collision)),
                Equal("wallNonGeometryProperties", BoundaryMetadata(before), BoundaryMetadata(after)),
                Equal("roomComponents", before.room, after.room), Equal("roomObjectStates", before.roomObjects, after.roomObjects),
                Equal("gameplayExceptVisualBindingsAndMinimumX", FilterGameplay(before.gameplay), FilterGameplay(after.gameplay)),
                Equal("originalTransformsExceptAuthorizedWall", FilterTransforms(before.originalTransforms), FilterTransforms(after.originalTransforms)),
                Equal("camerasAndURP", before.cameras, after.cameras),
                Equal("savedRenderAndLightmapSettings", before.savedSceneSettings, after.savedSceneSettings),
                Equal("lightingSettingsAssetData", before.lightingSettings, (string)Reuse("LightingAssetData", before.lightingSettingsAsset)) };
            if (!saved)
            {
                checks.Add(Equal("liveRenderSettings", before.renderSettings, after.renderSettings));
                checks.Add(Equal("liveLightingSettingsReference", before.lightingSettingsAsset, after.lightingSettingsAsset));
                checks.Add(Equal("liveLightingSettingsData", before.lightingSettings, after.lightingSettings));
            }
            bool finalWall = MatchesBounds(after.boundaryCenter, after.boundarySize, WallCenter, WallSize);
            bool originalWall = MatchesBounds(after.boundaryCenter, after.boundarySize, before.boundaryCenter, before.boundarySize);
            checks.Add(CheckValue("leftAirWallBounds", after.boundarySolid && (finalWall || (beforeMutation && originalWall)),
                "Air wall must be enabled/non-trigger at center (167.85,5,40), size (.3,20,6)."));
            bool extensionValid = after.extensionPresent && after.extensionSolid && after.extensionLayer == 0 &&
                MatchesBounds(after.extensionCenter, after.extensionSize, FloorCenter, FloorSize);
            checks.Add(CheckValue("startExtensionBounds", extensionValid || (beforeMutation && !after.extensionPresent),
                "StartExtension must be enabled/non-trigger, layer 0, bounds X168..180/Y-1..0/Z39..41."));
            int expectedCount = before.colliderCount + ((beforeMutation && !after.extensionPresent) ? 0 : 1);
            checks.Add(CheckValue("exactlyOneAuthorizedNewCollider", after.colliderCount == expectedCount,
                "Expected " + expectedCount + " colliders; found " + after.colliderCount + "."));
            checks.Add(CheckValue("authorizedLevelMinimumX", Mathf.Abs(after.levelMinX - 168f) <= Tolerance ||
                (beforeMutation && Mathf.Abs(after.levelMinX - before.levelMinX) <= Tolerance), "LabPresentation.levelMinX must be 168."));
            float controllerMinX = ControllerMinimumX(after.gameplay);
            checks.Add(CheckValue("authorizedControllerMinimumX", Mathf.Abs(controllerMinX - 168f) <= Tolerance ||
                (beforeMutation && Mathf.Abs(controllerMinX - ControllerMinimumX(before.gameplay)) <= Tolerance),
                "LevelOneController.cameraMinX must be 168 so Start() preserves the left extension camera bound."));
            bool success = checks.All(check => check.pass);
            return new Report { success = success, savedSceneVerified = saved && success, beforeMutation = beforeMutation,
                scenePath = ScenePath, checkedUtc = DateTime.UtcNow.ToString("O"), baselineColliderCount = before.colliderCount,
                colliderCount = after.colliderCount, cameraCount = after.cameraCount, checks = checks.ToArray() };
        }
        static Snapshot ReadBaseline()
        {
            Require(File.Exists(Absolute(BeforeFile)), "Capture the sunny revision baseline before changing the level.");
            var baseline = JsonUtility.FromJson<Snapshot>(File.ReadAllText(Absolute(BeforeFile)));
            Require(baseline != null && baseline.schemaVersion == 1 && baseline.scenePath == ScenePath &&
                baseline.protectedPaths != null && !baseline.extensionPresent && baseline.colliderCount > 0,
                "Invalid sunny revision baseline: it must precede StartExtension.");
            return baseline;
        }
        static string WriteReport(string filename, Report report)
        {
            Directory.CreateDirectory(Absolute(Evidence));
            string json = JsonUtility.ToJson(report, true);
            File.WriteAllText(Absolute(Evidence + "/" + filename), json, new UTF8Encoding(false)); return json;
        }
        static string CheckedReport(string filename, Report report)
        {
            string json = WriteReport(filename, report);
            Require(report.success, "Sunny level protection failed; see " + filename + ": " +
                string.Join(", ", report.checks.Where(check => !check.pass).Select(check => check.name)));
            return json;
        }
        static void RecordFailure(string filename, Exception exception)
        {
            WriteReport(filename, new Report { scenePath = ScenePath, checkedUtc = DateTime.UtcNow.ToString("O"),
                error = exception.Message, checks = Array.Empty<Check>() });
        }
        public static string CaptureBaseline()
        {
            var scene = CurrentScene();
            if (File.Exists(Absolute(BeforeFile)))
            {
                var existing = ReadBaseline();
                // Repeated art builds may start before or after the authorized extension was installed.
                return CheckedReport("Protection_Preflight.json", Compare(existing, Capture(scene, existing.protectedPaths, true), false, true));
            }
            Require(!scene.isDirty, "Save the current scene before creating this baseline; the audit does not save scenes.");
            string backup = Evidence + "/Before_Sunny.unity.txt";
            Require(!File.Exists(Absolute(backup)) || File.ReadAllBytes(Absolute(backup)).SequenceEqual(File.ReadAllBytes(Absolute(ScenePath))), "The existing sunny scene backup differs from the current saved scene and cannot be overwritten.");
            var snapshot = Capture(scene, null, true);
            Require(!snapshot.extensionPresent, "Capture the baseline before adding StartExtension.");
            Require(Mathf.Abs(snapshot.levelMinX - 180f) <= Tolerance, "The initial levelMinX must still be 180.");
            Require(Mathf.Abs(ControllerMinimumX(snapshot.gameplay) - 180f) <= Tolerance, "The initial LevelOneController.cameraMinX must still be 180.");
            Directory.CreateDirectory(Absolute(Evidence));
            if (!File.Exists(Absolute(backup))) File.Copy(Absolute(ScenePath), Absolute(backup), false);
            using (var stream = new FileStream(Absolute(BeforeFile), FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(JsonUtility.ToJson(snapshot, true));
            return JsonUtility.ToJson(new Report { success = true, beforeMutation = true, scenePath = ScenePath,
                checkedUtc = snapshot.capturedUtc, baselineColliderCount = snapshot.colliderCount, colliderCount = snapshot.colliderCount,
                cameraCount = snapshot.cameraCount, checks = new[] { CheckValue("baselineCreatedWithoutOverwrite", true, "") } }, true);
        }
        public static string ValidateCurrent()
        {
            Report report;
            try
            {
                var scene = CurrentScene(); var baseline = ReadBaseline();
                report = Compare(baseline, Capture(scene, baseline.protectedPaths, true), false, false);
            }
            catch (Exception exception) { RecordFailure("Protection_After.json", exception); throw; }
            return CheckedReport("Protection_After.json", report);
        }
        public static string ValidateSaved()
        {
            Scene preview = default(Scene); Report report;
            try
            {
                Idle(); var baseline = ReadBaseline();
                preview = EditorSceneManager.OpenPreviewScene(ScenePath);
                Require(preview.IsValid() && preview.isLoaded, "Could not open saved Level1TestScene for validation.");
                report = Compare(baseline, Capture(preview, baseline.protectedPaths, false), true, false);
            }
            catch (Exception exception) { RecordFailure("Protection_Saved.json", exception); throw; }
            finally { if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview); }
            return CheckedReport("Protection_Saved.json", report);
        }
    }
}
