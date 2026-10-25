using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    /// <summary>Explicit, screen-only binding after the reviewed static FBX has been reimported.</summary>
    public static class StudentMonitorMirrorFeedIntegration
    {
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity";
        public const string PrefabPath = "Assets/_MirrorOfLife/Prefabs/Rooms/Student/PF_StudentRoom_Static.prefab";
        public const string MaterialPath = "Assets/_MirrorOfLife/Art/StudentRoom/Materials/M_Student_MonitorMirrorFeed.mat";
        const string ShaderName = "MirrorOfLife/Mirror Feed Monitor";
        const string ScreenName = "StudentV7_Monitor_MirrorFeed";
        const string SceneStaticPath = "_StudentRoom_Model/StaticRoom";
        static readonly string[] OldPictureNames = {
            "StudentV2_Screen_Continue", "StudentV2_Screen_MountainBack", "StudentV2_Screen_Paused",
            "StudentV2_Screen_PixelCloud_0", "StudentV2_Screen_PixelCloud_1", "StudentV2_Screen_PixelCloud_2",
            "StudentV2_Screen_Platform", "StudentV2_Screen_Player", "StudentV2_Screen_Save"
        };

        // exportPath must come verbatim from the reviewed new Room_Layout manifest; no name-search fallback.
        // FBX geometry changes propagate through the existing nested model instance. Never rebuild StaticRoom.
        public static string Integrate(string exportPath)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating, "Use idle Edit Mode after source import.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.path == ScenePath && scene.isLoaded && !scene.isDirty,
                "Open the saved, clean formal Level02; this tool does not switch or save scenes.");
            Require(!string.IsNullOrEmpty(exportPath) && exportPath.StartsWith("AssetRoot/", StringComparison.Ordinal) &&
                !exportPath.Contains("..") && IsName(exportPath.Split('/').Last(), ScreenName), "Pass the reviewed exact screen exportPath.");
            var room = scene.GetRootGameObjects().Single(g => g.name == "_Room3D");
            var staticRoom = room.transform.Find(SceneStaticPath);
            Require(staticRoom != null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(staticRoom.gameObject) == PrefabPath,
                "Existing StaticRoom must remain the dedicated student prefab instance.");
            var session = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameSession>(true)).Single();
            Require(session.presentation != null && session.presentation.mirrorSurfaceRenderer != null &&
                session.mirrorCamera != null && session.mirrorCamera.targetTexture != null && session.sideCamera != null,
                "Current scene mirror source is not configured.");
            ValidateScreen(staticRoom, exportPath, true);
            var cameras = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true))
                .OrderBy(c => c.GetInstanceID()).ToArray();
            var cameraBefore = cameras.Select(c => EditorJsonUtility.ToJson(c)).ToArray();
            string presentationBefore = EditorJsonUtility.ToJson(session.presentation);
            string sessionBefore = EditorJsonUtility.ToJson(session);
            var shader = Shader.Find(ShaderName);
            Require(shader != null && !ShaderUtil.ShaderHasError(shader), "Import the reviewed, error-free monitor shader first.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Require(material == null || material.shader == shader, "Existing dedicated material has an unexpected shader; refusing overwrite.");

            // Save only a renderer material override and new component on the exact new screen.
            var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var screen = ValidateScreen(prefab.transform, exportPath, false);
                if (material == null)
                {
                    material = new Material(shader) { name = "M_Student_MonitorMirrorFeed" };
                    AssetDatabase.CreateAsset(material, MaterialPath);
                }
                screen.sharedMaterial = material;
                var backing = prefab.GetComponentsInChildren<MeshRenderer>(true)
                    .Single(r => IsName(r.name, "StudentV2_Monitor_Display"));
                screen.renderingLayerMask = backing.renderingLayerMask;
                screen.shadowCastingMode = ShadowCastingMode.Off;
                screen.receiveShadows = false;
                var feed = screen.GetComponent<MirrorFeedMonitor>();
                if (feed == null) feed = screen.gameObject.AddComponent<MirrorFeedMonitor>();
                feed.session = null;
                feed.screenAspect = .7975f / .435f;
                EditorUtility.SetDirty(screen); EditorUtility.SetDirty(feed);
                Require(PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath) != null, "Failed to save the targeted screen prefab override.");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            var instanceScreen = ValidateScreen(staticRoom, exportPath, true);
            var instanceFeed = instanceScreen.GetComponent<MirrorFeedMonitor>();
            Require(instanceFeed != null && instanceScreen.sharedMaterial == material,
                "Nested source update did not propagate; stop and review, do not rebuild the room.");
            Undo.RecordObject(instanceFeed, "Bind student monitor to existing mirror feed");
            instanceFeed.session = session;
            instanceFeed.Refresh();
            EditorUtility.SetDirty(instanceFeed);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instanceFeed);
            for (int i = 0; i < cameras.Length; i++)
                Require(cameraBefore[i] == EditorJsonUtility.ToJson(cameras[i]), "Existing camera changed.");
            Require(scene.GetRootGameObjects().Sum(g => g.GetComponentsInChildren<Camera>(true).Length) == cameras.Length,
                "Camera count changed.");
            Require(presentationBefore == EditorJsonUtility.ToJson(session.presentation) && sessionBefore == EditorJsonUtility.ToJson(session),
                "Original presentation or gameplay bindings changed.");
            EditorSceneManager.MarkSceneDirty(scene);
            return JsonUtility.ToJson(new Report { success = true, sceneSaved = false,
                screenPath = SceneStaticPath + "/Model/" + exportPath,
                material = MaterialPath, cameraCount = cameras.Length,
                sourceTexture = AssetDatabase.GetAssetPath(instanceFeed.SourceTexture),
                screenAspect = instanceFeed.screenAspect, imageAspect = instanceFeed.ImageAspect,
                sourceCrop = instanceFeed.SourceCrop, contentRect = instanceFeed.ContentRect }, true);
        }

        static MeshRenderer ValidateScreen(Transform root, string exportPath, bool checkWorld)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            Require(!all.Any(t => OldPictureNames.Any(n => IsName(t.name, n))), "Old nine screen decorations still exist after the reviewed FBX import.");
            var target = root.Find("Model/" + exportPath);
            Require(target != null && all.Count(t => IsName(t.name, ScreenName)) == 1, "Expected exactly one new screen at its reviewed path.");
            Require(target.childCount == 0 && target.GetComponents<Collider>().Length == 0,
                "The screen must be an independent plane without children or colliders.");
            var renderer = target.GetComponent<MeshRenderer>();
            var filter = target.GetComponent<MeshFilter>();
            Require(renderer != null && renderer.sharedMaterials.Length == 1 && filter != null && filter.sharedMesh != null,
                "Expected one screen renderer, mesh and material slot.");
            var mesh = filter.sharedMesh;
            Require(mesh.subMeshCount == 1 && mesh.uv.Length == mesh.vertexCount && mesh.vertexCount >= 4,
                "Screen requires a single submesh and UV0 for every vertex.");
            if (checkWorld)
            {
                var bounds = renderer.bounds;
                Require(Vector3.Distance(bounds.center, new Vector3(-4.6905f, 1.28075f, -.8499992f)) < .002f &&
                    Mathf.Abs(bounds.size.z - .7975f) < .002f && Mathf.Abs(bounds.size.y - .435f) < .002f && bounds.size.x < .002f,
                    "Screen bounds differ from the reviewed source contract.");
                var positions = mesh.vertices;
                var uv = mesh.uv;
                for (int i = 0; i < positions.Length; i++)
                {
                    Vector3 world = target.TransformPoint(positions[i]);
                    Vector2 expected = new Vector2((world.z - bounds.min.z) / bounds.size.z, (world.y - bounds.min.y) / bounds.size.y);
                    Require(Vector2.Distance(uv[i], expected) < .003f, "Screen UV0 must map Unity +Z to U and +Y to V without rotation or flip.");
                }
                var triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = target.TransformPoint(positions[triangles[i]]);
                    Vector3 b = target.TransformPoint(positions[triangles[i + 1]]);
                    Vector3 c = target.TransformPoint(positions[triangles[i + 2]]);
                    Require(Vector3.Dot(Vector3.Cross(b - a, c - a).normalized, Vector3.right) > .99f,
                        "Screen triangle winding must face the room (+X).");
                }
            }
            return renderer;
        }

        static bool IsName(string actual, string source) { return actual == source || actual.StartsWith(source + ".", StringComparison.Ordinal); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        [Serializable] sealed class Report
        {
            public bool success, sceneSaved;
            public string screenPath, material, sourceTexture;
            public int cameraCount;
            public float screenAspect, imageAspect;
            public Rect sourceCrop, contentRect;
        }
    }
}
