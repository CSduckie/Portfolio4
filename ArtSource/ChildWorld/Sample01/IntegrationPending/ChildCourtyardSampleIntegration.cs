using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Explicit, scoped migration. Never rebuilds the level or replaces gameplay objects.
    public static class ChildCourtyardSampleIntegration
    {
        public const string Art = "Assets/_MirrorOfLife/Art/ChildCourtyardSample";
        public const string Model = Art + "/Models/MOL_Child_Courtyard_Sample01.fbx";
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity";
        public const string Evidence = "Documentation/Verification/ChildCourtyardSample_20261022";
        const string RootName = "_ChildCourtyard_Sample01";
        static readonly Vector3 Origin = new Vector3(199, 0, 40);
        static readonly string[] CoreNames = { "Middle_01", "Notch_01", "Middle_02", "Notch_02", "Step_04", "Middle_03", "SwitchApproach", "HighPlatform", "HighPlatformOverhang", "Door_A", "Switch_A" };

        [Serializable] public class Palette { public string name; public Color colorSrgb, colorLinear; }
        [Serializable] public class Extents { public Vector3 min, max; }
        [Serializable] public class Node { public string sourceName, exportName, collection; public string[] materials; public Extents sourceUnityBounds; }
        [Serializable] public class Manifest { public int schemaVersion; public Node[] objects; public Palette[] materialPalette; }
        [Serializable] public class Check { public string name; public float errorMeters; public bool pass; }
        [Serializable] public class Report
        {
            public bool success, collisionPreserved, roomPreserved, gameplayBindingsPreserved, sceneSaved;
            public int importedNodes, coreMeshes, decorativeMeshes, doorRenderers, colliderCount;
            public Check[] boundsChecks;
        }
        [Serializable] class ColliderRow { public string path, data; public Vector3 position, scale; public Quaternion rotation; }
        [Serializable] class ColliderSnapshot { public ColliderRow[] rows; }

        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static string Absolute(string path) { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", path)); }
        static Manifest ReadManifest() { return JsonUtility.FromJson<Manifest>(File.ReadAllText(Absolute(Art + "/manifest.json"))); }
        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
        static string FullPath(Transform t) { return t.parent == null ? t.name : FullPath(t.parent) + "/" + t.name; }
        static string CollisionSnapshot(GameObject root)
        {
            return JsonUtility.ToJson(new ColliderSnapshot { rows = root.GetComponentsInChildren<Collider>(true)
                .OrderBy(c => FullPath(c.transform)).ThenBy(c => c.GetType().Name)
                .Select(c => new ColliderRow { path = FullPath(c.transform), data = EditorJsonUtility.ToJson(c),
                    position = c.transform.position, rotation = c.transform.rotation, scale = c.transform.lossyScale }).ToArray() });
        }
        static string HierarchySnapshot(GameObject root)
        {
            return string.Join("\n", root.GetComponentsInChildren<Transform>(true).SelectMany(t =>
                t.GetComponents<Component>().Where(c => c != null).Select(c => FullPath(t) + "|" + c.GetType().FullName + "|" + EditorJsonUtility.ToJson(c))));
        }
        static void Configure(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public static string PrepareAssets()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling, "Editor must be idle in Edit Mode.");
            var manifest = ReadManifest();
            Require(manifest.schemaVersion == 1 && manifest.objects.Length == 88, "Unexpected sample manifest.");
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            Require(shader != null, "Project URP Unlit shader is required.");
            EnsureFolder(Art + "/Materials"); EnsureFolder(Art + "/Meshes");
            var materials = new Dictionary<string, Material>();
            foreach (var item in manifest.materialPalette)
            {
                string path = Art + "/Materials/" + item.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
                material.shader = shader; material.SetColor("_BaseColor", item.colorSrgb);
                material.SetFloat("_Cull", 2); material.SetFloat("_Surface", 0); material.enableInstancing = true;
                EditorUtility.SetDirty(material); materials.Add(item.name, material);
            }
            var importer = AssetImporter.GetAtPath(Model) as ModelImporter;
            Require(importer != null, "Import sample FBX first.");
            importer.globalScale = 1; importer.useFileScale = true; importer.bakeAxisConversion = false;
            importer.importAnimation = false; importer.importCameras = false; importer.importLights = false;
            importer.addCollider = false; importer.isReadable = true; importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            foreach (var item in materials) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), item.Key), item.Value);
            importer.SaveAndReimport(); AssetDatabase.SaveAssets();
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var temp = Object.Instantiate(asset); temp.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                // Unity FBX import maps this export to (-x,z,-y); a 180-degree Y
                // correction restores the sample's measured (x,z,y) convention.
                temp.transform.SetPositionAndRotation(Origin, Quaternion.Euler(0, 180, 0));
                var checks = CheckImportedNodes(temp, manifest);
                Require(checks.All(c => c.pass), "FBX coordinate conversion failed; no scene changes applied.");
                Directory.CreateDirectory(Absolute(Evidence));
                var report = new Report { success = true, importedNodes = checks.Length, boundsChecks = checks };
                File.WriteAllText(Absolute(Evidence + "/Import_Validation.json"), JsonUtility.ToJson(report, true));
                return JsonUtility.ToJson(report);
            }
            finally { Object.DestroyImmediate(temp); }
        }

        static Check[] CheckImportedNodes(GameObject root, Manifest manifest)
        {
            var filters = root.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name);
            Require(filters.Count == manifest.objects.Length, "Imported mesh count differs from Blender manifest.");
            return manifest.objects.Select(n => {
                Require(filters.ContainsKey(n.exportName), "Missing exported node " + n.exportName);
                Bounds actual = WorldBounds(filters[n.exportName]);
                var expected = new Bounds(); expected.SetMinMax(n.sourceUnityBounds.min + Origin, n.sourceUnityBounds.max + Origin);
                float error = Mathf.Max((actual.min - expected.min).magnitude, (actual.max - expected.max).magnitude);
                return new Check { name = n.sourceName, errorMeters = error, pass = error < .0002f };
            }).ToArray();
        }
        static Bounds WorldBounds(MeshFilter filter)
        {
            var points = filter.sharedMesh.vertices;
            var bounds = new Bounds(filter.transform.TransformPoint(points[0]), Vector3.zero);
            foreach (var point in points) bounds.Encapsulate(filter.transform.TransformPoint(point));
            return bounds;
        }
        static Mesh BakeMesh(MeshFilter source, Transform target, string name)
        {
            var mesh = Object.Instantiate(source.sharedMesh); mesh.name = name;
            Matrix4x4 matrix = target.worldToLocalMatrix * source.transform.localToWorldMatrix;
            mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
            Matrix4x4 normalMatrix = matrix.inverse.transpose;
            mesh.normals = mesh.normals.Select(n => normalMatrix.MultiplyVector(n).normalized).ToArray();
            if (matrix.determinant < 0)
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    var triangles = mesh.GetTriangles(i);
                    for (int j = 0; j < triangles.Length; j += 3) { int index = triangles[j]; triangles[j] = triangles[j + 2]; triangles[j + 2] = index; }
                    mesh.SetTriangles(triangles, i);
                }
            mesh.RecalculateBounds();
            string path = Art + "/Meshes/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); return existing;
        }

        public static string Integrate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling, "Editor must be idle in Edit Mode.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.path == ScenePath, "Open the existing Level1TestScene; this command never changes scenes.");
            Require(!scene.isDirty, "Save current work before integrating the sample.");
            var mirror = scene.GetRootGameObjects().Single(x => x.name == "_MirrorWorld");
            var room = scene.GetRootGameObjects().Single(x => x.name == "_Room3D");
            Require(!mirror.GetComponentsInChildren<Transform>(true).Any(t => t.name == RootName), "Sample already integrated; inspect before applying again.");
            var section = mirror.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Section_01");
            var targets = CoreNames.ToDictionary(n => n, n => section.Cast<Transform>().Single(t => t.name == n));
            var session = Object.FindFirstObjectByType<GameSession>();
            string collisionBefore = CollisionSnapshot(mirror), roomBefore = HierarchySnapshot(room);
            string gameplayBefore = EditorJsonUtility.ToJson(session) + EditorJsonUtility.ToJson(session.projection) + EditorJsonUtility.ToJson(session.side) + EditorJsonUtility.ToJson(session.presentation);
            var manifest = ReadManifest();
            var temp = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
            temp.hideFlags = HideFlags.HideAndDontSave;
            temp.transform.SetPositionAndRotation(Origin, Quaternion.Euler(0, 180, 0));
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Integrate childhood courtyard sample");
            EditorApplication.LockReloadAssemblies();
            try
            {
                var importedChecks = CheckImportedNodes(temp, manifest);
                Require(importedChecks.All(c => c.pass), "Imported artwork must match Blender bounds before any scene replacement.");
                var sources = temp.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name);
                foreach (string name in CoreNames)
                {
                    var source = sources[manifest.objects.Single(n => n.sourceName == "CH01_" + name).exportName];
                    var collider = targets[name].GetComponent<Collider>();
                    Require(collider != null && collider.enabled, "Expected enabled original collider on " + name);
                    var bounds = WorldBounds(source);
                    Require((bounds.min - collider.bounds.min).magnitude < .0002f && (bounds.max - collider.bounds.max).magnitude < .0002f,
                        "Current level dimensions changed since the Blender sample: " + name);
                }
                Directory.CreateDirectory(Absolute(Evidence));
                string backup = Absolute(Evidence + "/Level1TestScene_Before.unity.txt");
                if (File.Exists(backup)) Require(File.ReadAllText(backup) == File.ReadAllText(Absolute(ScenePath)), "Existing backup differs from the saved scene; preserve it before retrying.");
                else File.Copy(Absolute(ScenePath), backup);
                File.WriteAllText(Absolute(Evidence + "/Colliders_Before.json"), collisionBefore);
                File.WriteAllText(Absolute(Evidence + "/Room_Before.txt"), roomBefore);
                var artRoot = new GameObject(RootName); Undo.RegisterCreatedObjectUndo(artRoot, "Create courtyard sample");
                artRoot.transform.SetParent(mirror.transform, false); artRoot.transform.position = Origin;
                var door = targets["Door_A"].GetComponent<LockedDoor>();
                var levelSwitch = targets["Switch_A"].GetComponent<LevelSwitch>();
                var doorVisuals = new List<Renderer>(); var groups = new Dictionary<string, Transform>();
                GameObject offMark = null, onMark = null; int decorCount = 0;
                foreach (var node in manifest.objects)
                {
                    if (node.sourceName == "CH01_Switch_A_Activated_Preview") continue;
                    var source = sources[node.exportName];
                    string coreName = CoreNames.FirstOrDefault(n => node.sourceName == "CH01_" + n);
                    Transform target; MeshFilter filter; MeshRenderer renderer;
                    if (coreName != null)
                    {
                        target = targets[coreName]; filter = target.GetComponent<MeshFilter>(); renderer = target.GetComponent<MeshRenderer>();
                        Undo.RecordObject(filter, "Replace visible terrain mesh"); Undo.RecordObject(renderer, "Replace sample material");
                    }
                    else
                    {
                        Transform parent;
                        if (node.sourceName.StartsWith("CH01_Gate_Inlay") || node.sourceName.StartsWith("CH01_Gate_Central_Bar") || node.sourceName.StartsWith("CH01_Gate_Leaf_Edge")) parent = door.transform;
                        else if (node.sourceName == "CH01_Switch_One" || node.sourceName == "CH01_Activated_Check") parent = levelSwitch.transform;
                        else
                        {
                            if (!groups.TryGetValue(node.collection, out parent))
                            {
                                var container = new GameObject(node.collection); Undo.RegisterCreatedObjectUndo(container, "Create sample group");
                                container.transform.SetParent(artRoot.transform, false); parent = container.transform; groups.Add(node.collection, parent);
                            }
                        }
                        var go = new GameObject(node.sourceName); Undo.RegisterCreatedObjectUndo(go, "Create sample detail");
                        go.transform.SetParent(parent, false); target = go.transform;
                        filter = Undo.AddComponent<MeshFilter>(go); renderer = Undo.AddComponent<MeshRenderer>(go); decorCount++;
                        if (node.sourceName == "CH01_Switch_One") offMark = go;
                        if (node.sourceName == "CH01_Activated_Check") onMark = go;
                    }
                    filter.sharedMesh = BakeMesh(source, target, node.sourceName);
                    renderer.sharedMaterials = source.GetComponent<Renderer>().sharedMaterials;
                    Require(renderer.sharedMaterials.All(m => m != null && m.shader.name == "Universal Render Pipeline/Unlit"), "Missing sample material on " + node.sourceName);
                    renderer.enabled = true; Configure(renderer);
                    if (coreName == "Door_A" || (coreName == null && target.parent == door.transform)) doorVisuals.Add(renderer);
                    EditorUtility.SetDirty(filter); EditorUtility.SetDirty(renderer);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                Require(offMark != null && onMark != null, "Both switch state symbols are required.");
                Undo.RecordObject(door, "Bind imported door leaf"); door.closedVisuals = doorVisuals.ToArray();
                Undo.RecordObject(levelSwitch, "Bind imported switch appearance");
                levelSwitch.visual = levelSwitch.GetComponent<Renderer>();
                levelSwitch.offColor = manifest.materialPalette.Single(p => p.name == "CH01_Coral").colorSrgb;
                levelSwitch.onColor = manifest.materialPalette.Single(p => p.name == "CH01_Gold").colorSrgb;
                var visual = Undo.AddComponent<ChildCourtyardSwitchVisual>(levelSwitch.gameObject);
                visual.source = levelSwitch; visual.offMark = offMark; visual.onMark = onMark; visual.RefreshVisual();
                EditorUtility.SetDirty(door); EditorUtility.SetDirty(levelSwitch); EditorUtility.SetDirty(visual);
                PrefabUtility.RecordPrefabInstancePropertyModifications(door);
                PrefabUtility.RecordPrefabInstancePropertyModifications(levelSwitch);
                PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
                // The Blender sky is a World color, so it is absent from FBX mesh materials.
                Color sky = new Color(174f / 255f, 203f / 255f, 210f / 255f, 1f);
                foreach (var camera in new[] { session.sideCamera, session.mirrorCamera })
                { Undo.RecordObject(camera, "Apply childhood courtyard sky"); camera.backgroundColor = sky; EditorUtility.SetDirty(camera); PrefabUtility.RecordPrefabInstancePropertyModifications(camera); }
                string collisionAfter = CollisionSnapshot(mirror);
                bool roomPreserved = roomBefore == HierarchySnapshot(room);
                bool gameplayPreserved = gameplayBefore == EditorJsonUtility.ToJson(session) + EditorJsonUtility.ToJson(session.projection) + EditorJsonUtility.ToJson(session.side) + EditorJsonUtility.ToJson(session.presentation);
                File.WriteAllText(Absolute(Evidence + "/Protection_Check.txt"), "collision=" + (collisionBefore == collisionAfter) + " room=" + roomPreserved + " gameplay=" + gameplayPreserved);
                Require(collisionBefore == collisionAfter && roomPreserved && gameplayPreserved, "Protected physics/room/gameplay bindings changed.");
                var finalChecks = CoreNames.Select(n => {
                    var bounds = WorldBounds(targets[n].GetComponent<MeshFilter>()); var collider = targets[n].GetComponent<Collider>();
                    float error = Mathf.Max((bounds.min - collider.bounds.min).magnitude, (bounds.max - collider.bounds.max).magnitude);
                    return new Check { name = n, errorMeters = error, pass = error < .0002f };
                }).ToArray();
                Require(finalChecks.All(c => c.pass), "Visible mesh bounds no longer match original collision.");
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
                var report = new Report { success = true, collisionPreserved = true, roomPreserved = roomPreserved,
                    gameplayBindingsPreserved = gameplayPreserved, importedNodes = manifest.objects.Length, coreMeshes = CoreNames.Length,
                    decorativeMeshes = decorCount, doorRenderers = doorVisuals.Count, colliderCount = mirror.GetComponentsInChildren<Collider>(true).Length,
                    boundsChecks = finalChecks, sceneSaved = EditorSceneManager.SaveScene(scene) };
                File.WriteAllText(Absolute(Evidence + "/Integration_Report.json"), JsonUtility.ToJson(report, true));
                File.WriteAllText(Absolute(Evidence + "/Colliders_After.json"), collisionAfter);
                Undo.CollapseUndoOperations(group);
                return JsonUtility.ToJson(report);
            }
            catch (Exception error)
            {
                File.WriteAllText(Absolute(Evidence + "/Integration_LastAttempt.txt"), error.ToString());
                Undo.RevertAllDownToGroup(group); throw;
            }
            finally { Object.DestroyImmediate(temp); EditorApplication.UnlockReloadAssemblies(); }
        }
    }
}
