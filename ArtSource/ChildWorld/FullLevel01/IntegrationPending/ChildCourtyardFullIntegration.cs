using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Installs Blender artwork onto the existing childhood gameplay objects.
    // All path fields in the manifest are relative to Level01_Child.
    public static class ChildCourtyardFullIntegration
    {
        public const string Art = "Assets/_MirrorOfLife/Art/ChildCourtyardFull";
        public const string Model = Art + "/Models/MOL_Child_Courtyard_Full01.fbx";
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity";
        public const string Evidence = "Documentation/Verification/ChildCourtyardFull_20261022";
        const string RootName = "_ChildCourtyard_Full01";
        const string OldRootName = "_ChildCourtyard_Sample01";
        const float Tolerance = .0002f;
        static readonly Vector3 Origin = new Vector3(199, 0, 40);
        static readonly string[] DoorPaths = { "Section_01/Door_A", "Section_02/Door_B" };
        static readonly string[] SwitchPaths = { "Section_01/Switch_A", "Section_02/Switch_B" };
        static readonly string[] CheckpointPaths = { "Checkpoint_Upper", "Checkpoint_BubbleIslands", "Checkpoint_FinalStair" };
        static readonly string[] TerrainPaths = {
            "Section_01/Start", "Section_01/Step_01", "Section_01/Low_01", "Section_01/Step_02", "Section_01/Step_03",
            "Section_01/Middle_01", "Section_01/Notch_01", "Section_01/Middle_02", "Section_01/Notch_02", "Section_01/Step_04",
            "Section_01/Middle_03", "Section_01/SwitchApproach", "Section_01/HighPlatform", "Section_01/DescentStep", "Section_01/DescentBase",
            "Section_01/Low_02", "Section_01/FinalStep", "Section_01/End", "Section_01/HighPlatformOverhang",
            "ContinuousConnector/WalkThrough", "Section_02/Start", "Section_02/DoorPlatform", "Section_02/BubbleIsland_01",
            "Section_02/BubbleIsland_02", "Section_02/WallApproach", "Section_02/HighWall", "Section_02/WallExit", "Section_02/StairApproach",
            "Section_02/StairBase", "Section_02/StairSupport_01", "Section_02/StairSupport_02", "Section_02/SchoolPlatform", "Section_02/SwitchPerch"
        };

        [Serializable] public class Palette { public string name; public Color colorSrgb, colorLinear; }
        [Serializable] public class Extents { public Vector3 min, max; }
        [Serializable] public class Node
        {
            public string sourceName, exportName, collection, targetPath, attachmentPath, doorGroup, switchMark, checkpointGroup, role;
            public string[] materials;
            public Extents sourceUnityBounds;
        }
        [Serializable] public class Manifest { public int schemaVersion; public Node[] objects; public Palette[] materialPalette; }
        [Serializable] public class Check { public string name, rule; public float errorMeters; public bool pass; }
        [Serializable] public class Report
        {
            public bool success, sceneSaved, savedSceneVerified, collisionPreserved, roomPreserved, gameplayBindingsPreserved;
            public int importedNodes, installedMeshes, coreMeshes, terrainMeshes, decorativeMeshes, doorRenderers, switchVisuals, checkpointIndicators, colliderCount;
            public Check[] boundsChecks;
        }
        [Serializable] class Baseline { public string collision, room, gameplay; }
        [Serializable] class ColliderRow { public string path, data; public Vector3 position, scale; public Quaternion rotation; }
        [Serializable] class ColliderSnapshot { public ColliderRow[] rows; }

        sealed class Context
        {
            public Scene scene;
            public GameObject mirror, room;
            public Transform level;
            public GameSession session;
        }

        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static string Absolute(string path) { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", path)); }
        static bool PreviewOnly(Node node) { return node.role == "preview_only"; }
        static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            path = path.Replace('\\', '/').Trim('/');
            const string prefix = "_MirrorWorld/Level01_Child/";
            if (path.StartsWith(prefix, StringComparison.Ordinal)) path = path.Substring(prefix.Length);
            else if (path.StartsWith("Level01_Child/", StringComparison.Ordinal)) path = path.Substring("Level01_Child/".Length);
            Require(path.Length > 0 && !path.Split('/').Any(p => p == "." || p == ".."), "Invalid target path: " + path);
            return path;
        }
        static IEnumerable<string> ExpectedCorePaths()
        {
            return TerrainPaths.Concat(DoorPaths).Concat(SwitchPaths).Concat(new[] { "LeftBoundary", "RightBoundary", "Section_02/SchoolNPC" })
                .Concat(CheckpointPaths.Select(p => p + "/Strip"));
        }
        static Manifest ReadManifest()
        {
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Absolute(Art + "/manifest.json")));
            Require(manifest != null && manifest.schemaVersion == 1 && manifest.objects != null && manifest.materialPalette != null, "Unsupported full courtyard manifest.");
            Require(manifest.objects.Length > 43, "The full courtyard manifest must include all cores and decorative meshes.");
            foreach (var node in manifest.objects)
            {
                Require(node != null && !string.IsNullOrEmpty(node.sourceName) && !string.IsNullOrEmpty(node.exportName) && node.sourceUnityBounds != null, "Incomplete mesh record.");
                Require(node.sourceName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !node.sourceName.Contains('/'), "Unsafe mesh asset name: " + node.sourceName);
                node.targetPath = NormalizePath(node.targetPath); node.attachmentPath = NormalizePath(node.attachmentPath);
                node.doorGroup = NormalizePath(node.doorGroup); node.checkpointGroup = NormalizePath(node.checkpointGroup);
                Require(string.IsNullOrEmpty(node.switchMark) || node.switchMark == "off" || node.switchMark == "on", "Unknown switch mark: " + node.switchMark);
                Require(string.IsNullOrEmpty(node.switchMark) || SwitchPaths.Contains(node.attachmentPath), "Switch marks require their switch attachmentPath.");
                Require(string.IsNullOrEmpty(node.doorGroup) || DoorPaths.Contains(node.doorGroup), "Invalid doorGroup.");
                Require(string.IsNullOrEmpty(node.checkpointGroup) || CheckpointPaths.Contains(node.checkpointGroup), "Invalid checkpointGroup.");
                Require(!PreviewOnly(node) || string.IsNullOrEmpty(node.targetPath), "Preview meshes cannot replace a gameplay core.");
            }
            Require(manifest.objects.Select(n => n.sourceName).Distinct().Count() == manifest.objects.Length, "Duplicate source mesh name.");
            Require(manifest.objects.Select(n => n.exportName).Distinct().Count() == manifest.objects.Length, "Duplicate FBX node name.");
            var corePaths = manifest.objects.Where(n => !string.IsNullOrEmpty(n.targetPath)).Select(n => n.targetPath).ToArray();
            Require(corePaths.Distinct().Count() == corePaths.Length && new HashSet<string>(corePaths).SetEquals(ExpectedCorePaths()), "Expected exactly 43 bound cores: 33 terrain, two doors, two switches, two boundaries, three strips, one NPC.");
            Require(manifest.objects.Single(n => n.targetPath == "Section_02/SchoolNPC").role == "goal_visual", "SchoolNPC must declare role goal_visual.");
            foreach (string path in SwitchPaths)
                foreach (string mark in new[] { "off", "on" })
                    Require(manifest.objects.Count(n => n.attachmentPath == path && n.switchMark == mark) == 1, "Expected one " + mark + " mark for " + path);
            foreach (string path in CheckpointPaths) Require(manifest.objects.Any(n => n.checkpointGroup == path), "Missing checkpoint indicator: " + path);
            return manifest;
        }
        static void Idle()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling, "Editor must be idle in Edit Mode.");
        }
        static Context ReadContext(Scene scene)
        {
            Require(scene.IsValid() && scene.isLoaded, "Scene is not loaded.");
            var roots = scene.GetRootGameObjects();
            var context = new Context { scene = scene, mirror = roots.Single(r => r.name == "_MirrorWorld"), room = roots.Single(r => r.name == "_Room3D") };
            context.level = context.mirror.transform.Find("Level01_Child");
            Require(context.level != null, "Original Level01_Child root is missing.");
            context.session = roots.SelectMany(r => r.GetComponentsInChildren<GameSession>(true)).Single();
            return context;
        }
        static Transform Resolve(Context context, string path)
        {
            var target = context.level.Find(NormalizePath(path));
            Require(target != null, "Missing original gameplay object: " + path); return target;
        }
        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
        static string FullPath(Transform t) { return t.parent == null ? t.name : FullPath(t.parent) + "/" + t.name; }
        static string Escape(string value) { return value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n"); }
        static string StableReference(Object value)
        {
            if (value == null) return "null";
            var go = value as GameObject;
            if (go != null && !EditorUtility.IsPersistent(go)) return "scene:" + FullPath(go.transform);
            var component = value as Component;
            if (component != null && !EditorUtility.IsPersistent(component)) return "component:" + FullPath(component.transform) + ":" + component.GetType().FullName + ":" + Array.IndexOf(component.GetComponents(component.GetType()), component);
            string guid; long localId;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value, out guid, out localId)) return "asset:" + guid + ":" + localId;
            return "object:" + value.GetType().FullName + ":" + value.name;
        }
        static string StableJson(Object value, params string[] ignoredPresentationFields)
        {
            string json = EditorJsonUtility.ToJson(value);
            // These explicitly authorized fields contain only a color, object reference, or reference array.
            foreach (string field in ignoredPresentationFields)
                json = Regex.Replace(json, "\\\"" + Regex.Escape(field) + "\\\"\\s*:\\s*(\\[[^\\]]*\\]|\\{[^{}]*\\})", "\"" + field + "\":\"presentation\"");
            return Regex.Replace(json, "\\\"instanceID\\\"\\s*:\\s*(-?[0-9]+)", match => {
                int id = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                return "\"reference\":\"" + Escape(StableReference(id == 0 ? null : EditorUtility.InstanceIDToObject(id))) + "\"";
            });
        }
        static string CollisionSnapshot(GameObject root)
        {
            return JsonUtility.ToJson(new ColliderSnapshot { rows = root.GetComponentsInChildren<Collider>(true)
                .OrderBy(c => FullPath(c.transform), StringComparer.Ordinal).ThenBy(c => c.GetType().FullName, StringComparer.Ordinal)
                .Select(c => new ColliderRow { path = FullPath(c.transform), data = StableJson(c), position = c.transform.position,
                    rotation = c.transform.rotation, scale = c.transform.lossyScale }).ToArray() });
        }
        static string HierarchySnapshot(GameObject root)
        {
            return string.Join("\n", root.GetComponentsInChildren<Transform>(true).OrderBy(FullPath, StringComparer.Ordinal).SelectMany(t =>
                t.GetComponents<Component>().Where(c => c != null).Select(c => FullPath(t) + "|" + c.GetType().FullName + "|" + StableJson(c))));
        }
        static string GameplaySnapshot(Context context)
        {
            var session = context.session;
            var components = new List<Component> { session, session.projection, session.side, session.presentation, session.checkpoints };
            components.AddRange(context.level.GetComponentsInChildren<MonoBehaviour>(true).Where(c => !(c is ChildCourtyardSwitchVisual)));
            return string.Join("\n", components.Where(c => c != null).Distinct().OrderBy(c => FullPath(c.transform) + "|" + c.GetType().FullName, StringComparer.Ordinal).Select(c => {
                string[] omitted = c is LockedDoor ? new[] { "closedVisuals" } : c is LevelSwitch ? new[] { "visual", "offColor", "onColor" }
                    : c is CheckpointPoint ? new[] { "indicators", "inactiveColor", "activeColor" } : Array.Empty<string>();
                return FullPath(c.transform) + "|" + c.GetType().FullName + "|" + StableJson(c, omitted);
            }));
        }
        static Baseline Capture(Context context)
        {
            return new Baseline { collision = CollisionSnapshot(context.mirror), room = HierarchySnapshot(context.room), gameplay = GameplaySnapshot(context) };
        }
        static void Record(Object value)
        {
            EditorUtility.SetDirty(value);
            if (PrefabUtility.IsPartOfPrefabInstance(value)) PrefabUtility.RecordPrefabInstancePropertyModifications(value);
        }
        static void Configure(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        static Bounds WorldBounds(MeshFilter filter)
        {
            Require(filter != null && filter.sharedMesh != null && filter.sharedMesh.vertexCount > 0, "MeshFilter must contain readable geometry.");
            var vertices = filter.sharedMesh.vertices;
            var bounds = new Bounds(filter.transform.TransformPoint(vertices[0]), Vector3.zero);
            foreach (var vertex in vertices) bounds.Encapsulate(filter.transform.TransformPoint(vertex));
            return bounds;
        }
        static Bounds CollisionBounds(Collider collider)
        {
            Require(collider != null, "A measured core requires its original collider.");
            var box = collider as BoxCollider;
            Require(box != null, "Only the original measured BoxColliders are supported.");
            // Collider.bounds is empty when disabled, including all three checkpoint strips.
            var bounds = new Bounds(box.transform.TransformPoint(box.center), Vector3.zero);
            Vector3 half = box.size * .5f;
            for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) for (int z = -1; z <= 1; z += 2)
                bounds.Encapsulate(box.transform.TransformPoint(box.center + Vector3.Scale(half, new Vector3(x, y, z))));
            return bounds;
        }
        static float BoundsError(Bounds actual, Bounds expected)
        { return Mathf.Max((actual.min - expected.min).magnitude, (actual.max - expected.max).magnitude); }
        static float OutsideError(Bounds actual, Bounds container)
        {
            float error = 0;
            for (int i = 0; i < 3; i++) error = Mathf.Max(error, container.min[i] - actual.min[i], actual.max[i] - container.max[i]);
            return error;
        }
        static Check CoreCheck(Node node, Bounds artwork, Collider collider)
        {
            Bounds physical = CollisionBounds(collider);
            float error = node.role == "goal_visual" ? OutsideError(artwork, physical) : BoundsError(artwork, physical);
            return new Check { name = node.targetPath, rule = node.role == "goal_visual" ? "contained_in_original_collider" : "exact_original_collider", errorMeters = error, pass = error < Tolerance };
        }
        static Check[] CheckImported(GameObject root, Manifest manifest)
        {
            var filters = root.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name);
            Require(filters.Count == manifest.objects.Length, "FBX mesh count differs from manifest.");
            return manifest.objects.Select(node => {
                Require(filters.ContainsKey(node.exportName), "Missing FBX node " + node.exportName);
                var expected = new Bounds(); expected.SetMinMax(node.sourceUnityBounds.min + Origin, node.sourceUnityBounds.max + Origin);
                float error = BoundsError(WorldBounds(filters[node.exportName]), expected);
                return new Check { name = node.sourceName, rule = "blender_world_bounds", errorMeters = error, pass = error < Tolerance };
            }).ToArray();
        }
        static GameObject TemporaryModel()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            Require(asset != null, "Import the full FBX before preparing assets.");
            var temp = Object.Instantiate(asset); temp.hideFlags = HideFlags.HideAndDontSave;
            // Same Blender export convention as the validated sample: imported (-x,z,-y).
            temp.transform.SetPositionAndRotation(Origin, Quaternion.Euler(0, 180, 0)); return temp;
        }
        static void CheckMaterials(Renderer renderer)
        {
            Require(renderer != null && renderer.sharedMaterials.Length > 0 && renderer.sharedMaterials.All(m => m != null &&
                m.shader != null && m.shader.name == "Universal Render Pipeline/Unlit" && AssetDatabase.GetAssetPath(m).StartsWith(Art + "/Materials/", StringComparison.Ordinal)), "Missing full courtyard Unlit material on " + (renderer == null ? "null" : renderer.name));
        }
        static Color PaletteColor(Manifest manifest, string name) { return manifest.materialPalette.Single(p => p.name == name).colorSrgb; }
        public static string PrepareAssets()
        {
            Idle(); var manifest = ReadManifest();
            var shader = Shader.Find("Universal Render Pipeline/Unlit"); Require(shader != null, "URP Unlit is required.");
            EnsureFolder(Art + "/Materials"); EnsureFolder(Art + "/Meshes");
            var materials = new Dictionary<string, Material>();
            foreach (var entry in manifest.materialPalette)
            {
                Require(!string.IsNullOrEmpty(entry.name) && entry.name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0, "Invalid palette name.");
                string path = Art + "/Materials/" + entry.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
                material.shader = shader; material.SetColor("_BaseColor", entry.colorSrgb);
                material.SetFloat("_Cull", 2); material.SetFloat("_Surface", 0); material.enableInstancing = true;
                EditorUtility.SetDirty(material); materials.Add(entry.name, material);
            }
            var importer = AssetImporter.GetAtPath(Model) as ModelImporter; Require(importer != null, "Full FBX importer is missing.");
            importer.globalScale = 1; importer.useFileScale = true; importer.bakeAxisConversion = false;
            importer.importAnimation = false; importer.importCameras = false; importer.importLights = false;
            importer.addCollider = false; importer.isReadable = true; importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            foreach (var entry in materials) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), entry.Key), entry.Value);
            importer.SaveAndReimport(); AssetDatabase.SaveAssets();
            var temp = TemporaryModel();
            try
            {
                var checks = CheckImported(temp, manifest); Require(checks.All(c => c.pass), "Full FBX coordinate conversion failed before scene replacement.");
                foreach (var renderer in temp.GetComponentsInChildren<Renderer>(true)) CheckMaterials(renderer);
                var report = new Report { success = true, importedNodes = checks.Length, boundsChecks = checks };
                Directory.CreateDirectory(Absolute(Evidence));
                File.WriteAllText(Absolute(Evidence + "/Import_Validation.json"), JsonUtility.ToJson(report, true));
                return JsonUtility.ToJson(report);
            }
            finally { Object.DestroyImmediate(temp); }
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
                    for (int j = 0; j < triangles.Length; j += 3) { int first = triangles[j]; triangles[j] = triangles[j + 2]; triangles[j + 2] = first; }
                    mesh.SetTriangles(triangles, i);
                }
            mesh.RecalculateBounds(); string path = Art + "/Meshes/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); return existing;
        }
        static void RemoveOldSample(Context context)
        {
            var oldRoot = context.mirror.transform.Find(OldRootName);
            if (oldRoot != null)
            {
                Require(oldRoot.GetComponentsInChildren<Collider>(true).Length == 0 && oldRoot.GetComponentsInChildren<MonoBehaviour>(true).Length == 0,
                    "Old sample art root unexpectedly contains gameplay components; refusing to remove it.");
                Undo.DestroyObjectImmediate(oldRoot.gameObject);
            }
            foreach (string path in new[] { "Section_01/Door_A", "Section_01/Switch_A" })
            {
                var original = Resolve(context, path);
                foreach (var door in original.GetComponents<LockedDoor>()) Undo.RecordObject(door, "Preserve previous door artwork binding");
                foreach (var source in original.GetComponents<LevelSwitch>()) Undo.RecordObject(source, "Preserve previous switch artwork binding");
                foreach (var visual in original.GetComponents<ChildCourtyardSwitchVisual>()) Undo.RecordObject(visual, "Rebind existing switch artwork");
                foreach (var detail in original.Cast<Transform>().Where(t => t.name.StartsWith("CH01", StringComparison.Ordinal)).ToArray())
                {
                    Require(detail.GetComponentsInChildren<Collider>(true).Length == 0 && detail.GetComponentsInChildren<MonoBehaviour>(true).Length == 0,
                        "Old attached art unexpectedly contains gameplay components: " + FullPath(detail));
                    Undo.DestroyObjectImmediate(detail.gameObject);
                }
            }
        }
        static Renderer InstalledRenderer(Context context, Transform artRoot, Node node)
        {
            Transform target = !string.IsNullOrEmpty(node.targetPath) ? Resolve(context, node.targetPath)
                : !string.IsNullOrEmpty(node.attachmentPath) ? Resolve(context, node.attachmentPath).Find(node.sourceName)
                : artRoot.Find(node.collection + "/" + node.sourceName);
            Require(target != null, "Missing installed artwork: " + node.sourceName);
            var renderer = target.GetComponent<Renderer>(); Require(renderer != null, "Missing installed renderer: " + node.sourceName); return renderer;
        }
        static Report AuditInstalled(Context context, Manifest manifest, Baseline baseline)
        {
            var root = context.mirror.transform.Find(RootName); Require(root != null, "Full courtyard root is missing.");
            Require(context.mirror.transform.Find(OldRootName) == null, "Superseded sample art root remains.");
            var after = Capture(context);
            var report = new Report { collisionPreserved = after.collision == baseline.collision, roomPreserved = after.room == baseline.room,
                gameplayBindingsPreserved = after.gameplay == baseline.gameplay, importedNodes = manifest.objects.Length,
                colliderCount = context.mirror.GetComponentsInChildren<Collider>(true).Length, terrainMeshes = TerrainPaths.Length };
            Require(report.collisionPreserved && report.roomPreserved && report.gameplayBindingsPreserved, "Original collision, room or gameplay bindings changed.");
            var imported = AssetDatabase.LoadAssetAtPath<GameObject>(Model).GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name);
            var checks = new List<Check>();
            foreach (var node in manifest.objects.Where(n => !PreviewOnly(n)))
            {
                var renderer = InstalledRenderer(context, root, node); var filter = renderer.GetComponent<MeshFilter>();
                CheckMaterials(renderer);
                Require(AssetDatabase.GetAssetPath(filter.sharedMesh) == Art + "/Meshes/" + node.sourceName + ".asset", "Mesh override did not persist: " + node.sourceName);
                Require(renderer.sharedMaterials.SequenceEqual(imported[node.exportName].GetComponent<Renderer>().sharedMaterials), "Material slot order changed: " + node.sourceName);
                Require(renderer.shadowCastingMode == ShadowCastingMode.Off && !renderer.receiveShadows, "Artwork shadow settings did not persist.");
                var expected = new Bounds(); expected.SetMinMax(node.sourceUnityBounds.min + Origin, node.sourceUnityBounds.max + Origin);
                float error = BoundsError(WorldBounds(filter), expected);
                checks.Add(new Check { name = node.sourceName, rule = "saved_blender_world_bounds", errorMeters = error, pass = error < Tolerance });
                report.installedMeshes++;
                if (!string.IsNullOrEmpty(node.targetPath))
                { checks.Add(CoreCheck(node, WorldBounds(filter), Resolve(context, node.targetPath).GetComponent<Collider>())); report.coreMeshes++; }
                else { Require(renderer.GetComponentsInChildren<Collider>(true).Length == 0, "Decoration contains collision."); report.decorativeMeshes++; }
            }
            foreach (string path in DoorPaths)
            {
                var door = Resolve(context, path).GetComponent<LockedDoor>();
                var expected = manifest.objects.Where(n => !PreviewOnly(n) && (n.doorGroup == path || n.targetPath == path))
                    .Select(n => InstalledRenderer(context, root, n)).Distinct().ToArray();
                Require(door.closedVisuals != null && door.closedVisuals.Length == expected.Length && new HashSet<Renderer>(door.closedVisuals).SetEquals(expected), "Door leaf renderer bindings did not persist: " + path);
                Require(door.closedVisuals.All(r => r != null && r.enabled == !door.startOpen), "Door initial visible state differs from its initial collider state.");
                report.doorRenderers += expected.Length;
            }
            foreach (string path in SwitchPaths)
            {
                var source = Resolve(context, path).GetComponent<LevelSwitch>(); var visuals = source.GetComponents<ChildCourtyardSwitchVisual>();
                Require(visuals.Length == 1 && visuals[0].source == source && source.visual == source.GetComponent<Renderer>(), "Switch appearance binding failed: " + path);
                var off = manifest.objects.Single(n => n.attachmentPath == path && n.switchMark == "off");
                var on = manifest.objects.Single(n => n.attachmentPath == path && n.switchMark == "on");
                Require(visuals[0].offMark == InstalledRenderer(context, root, off).gameObject && visuals[0].onMark == InstalledRenderer(context, root, on).gameObject, "Switch symbols did not persist.");
                Require(visuals[0].offMark.activeSelf != source.IsOn && visuals[0].onMark.activeSelf == source.IsOn, "Switch symbol states are inconsistent.");
                Require(source.offColor == PaletteColor(manifest, "CH01_Coral") && source.onColor == PaletteColor(manifest, "CH01_Gold"), "Switch palette did not persist.");
                report.switchVisuals++;
            }
            foreach (string path in CheckpointPaths)
            {
                var checkpoint = Resolve(context, path).GetComponent<CheckpointPoint>();
                var expected = manifest.objects.Where(n => !PreviewOnly(n) && n.checkpointGroup == path).Select(n => InstalledRenderer(context, root, n)).ToArray();
                Require(checkpoint.indicators.Length == expected.Length && new HashSet<Renderer>(checkpoint.indicators).SetEquals(expected), "Checkpoint lamp bindings did not persist: " + path);
                Require(checkpoint.inactiveColor == PaletteColor(manifest, "CH01_Gold") && checkpoint.activeColor == PaletteColor(manifest, "CH01_TealLight"), "Checkpoint lamp palette did not persist.");
                report.checkpointIndicators += expected.Length;
            }
            Require(checks.All(c => c.pass), "Installed artwork does not preserve measured geometry.");
            report.boundsChecks = checks.ToArray(); report.success = true; return report;
        }
        public static string Integrate()
        {
            Idle(); var scene = SceneManager.GetActiveScene(); Require(scene.path == ScenePath && !scene.isDirty, "Save current Level1TestScene work before this explicit migration.");
            var context = ReadContext(scene); Require(context.mirror.transform.Find(RootName) == null, "Full artwork already installed; inspect it instead of applying twice.");
            var manifest = ReadManifest(); var baseline = Capture(context); var temp = TemporaryModel();
            Undo.IncrementCurrentGroup(); int undoGroup = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Integrate full childhood courtyard");
            EditorApplication.LockReloadAssemblies(); bool savedByThisAttempt = false;
            try
            {
                Require(CheckImported(temp, manifest).All(c => c.pass), "FBX conversion must pass before replacing scene visuals.");
                var sources = temp.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name);
                foreach (var node in manifest.objects)
                {
                    CheckMaterials(sources[node.exportName].GetComponent<Renderer>());
                    if (!string.IsNullOrEmpty(node.targetPath))
                    {
                        var target = Resolve(context, node.targetPath);
                        Require(target.GetComponent<MeshFilter>() != null && target.GetComponent<MeshRenderer>() != null, "Core has no original mesh components: " + node.targetPath);
                        Require(CoreCheck(node, WorldBounds(sources[node.exportName]), target.GetComponent<Collider>()).pass, "Level geometry changed since Blender export: " + node.targetPath);
                    }
                    if (!string.IsNullOrEmpty(node.attachmentPath)) Resolve(context, node.attachmentPath);
                }
                Directory.CreateDirectory(Absolute(Evidence)); string backup = Absolute(Evidence + "/Level1TestScene_Before.unity.txt");
                if (File.Exists(backup)) Require(File.ReadAllText(backup) == File.ReadAllText(Absolute(ScenePath)), "Existing migration backup belongs to a different saved scene.");
                else File.Copy(Absolute(ScenePath), backup);
                File.WriteAllText(Absolute(Evidence + "/Protected_Baseline.json"), JsonUtility.ToJson(baseline, true));
                RemoveOldSample(context);
                var root = new GameObject(RootName); Undo.RegisterCreatedObjectUndo(root, "Create full courtyard art root");
                root.transform.SetParent(context.mirror.transform, false); root.transform.position = Origin;
                var groups = new Dictionary<string, Transform>(); var renderers = new Dictionary<string, Renderer>();
                foreach (var node in manifest.objects.Where(n => !PreviewOnly(n)))
                {
                    Transform target; MeshFilter filter; MeshRenderer renderer;
                    if (!string.IsNullOrEmpty(node.targetPath))
                    {
                        target = Resolve(context, node.targetPath); filter = target.GetComponent<MeshFilter>(); renderer = target.GetComponent<MeshRenderer>();
                        Undo.RecordObject(filter, "Replace original visible mesh"); Undo.RecordObject(renderer, "Replace original visible materials");
                    }
                    else
                    {
                        Transform parent;
                        if (!string.IsNullOrEmpty(node.attachmentPath)) parent = Resolve(context, node.attachmentPath);
                        else
                        {
                            Require(!string.IsNullOrEmpty(node.collection) && !node.collection.Contains('/'), "Decorative mesh requires a simple collection name.");
                            if (!groups.TryGetValue(node.collection, out parent))
                            {
                                var group = new GameObject(node.collection); Undo.RegisterCreatedObjectUndo(group, "Create courtyard art group");
                                group.transform.SetParent(root.transform, false); parent = group.transform; groups.Add(node.collection, parent);
                            }
                        }
                        Require(parent.Find(node.sourceName) == null, "Existing object would collide with artwork name: " + node.sourceName);
                        var detail = new GameObject(node.sourceName); Undo.RegisterCreatedObjectUndo(detail, "Create courtyard detail");
                        detail.transform.SetParent(parent, false); target = detail.transform;
                        filter = Undo.AddComponent<MeshFilter>(detail); renderer = Undo.AddComponent<MeshRenderer>(detail);
                    }
                    filter.sharedMesh = BakeMesh(sources[node.exportName], target, node.sourceName);
                    renderer.sharedMaterials = sources[node.exportName].GetComponent<Renderer>().sharedMaterials;
                    renderer.enabled = true; Configure(renderer); Record(filter); Record(renderer); renderers.Add(node.sourceName, renderer);
                }
                foreach (string path in DoorPaths)
                {
                    var door = Resolve(context, path).GetComponent<LockedDoor>(); Require(door != null, "Missing original LockedDoor.");
                    Undo.RecordObject(door, "Bind full courtyard door leaf");
                    door.closedVisuals = manifest.objects.Where(n => !PreviewOnly(n) && (n.doorGroup == path || n.targetPath == path)).Select(n => renderers[n.sourceName]).Distinct().ToArray();
                    foreach (var renderer in door.closedVisuals) { renderer.enabled = !door.startOpen; Record(renderer); }
                    Record(door);
                }
                foreach (string path in SwitchPaths)
                {
                    var source = Resolve(context, path).GetComponent<LevelSwitch>(); Require(source != null, "Missing original LevelSwitch.");
                    Undo.RecordObject(source, "Bind full courtyard switch appearance"); source.visual = source.GetComponent<Renderer>();
                    source.offColor = PaletteColor(manifest, "CH01_Coral"); source.onColor = PaletteColor(manifest, "CH01_Gold");
                    var existing = source.GetComponents<ChildCourtyardSwitchVisual>(); Require(existing.Length <= 1, "Duplicate switch appearance components.");
                    var visual = existing.Length == 1 ? existing[0] : Undo.AddComponent<ChildCourtyardSwitchVisual>(source.gameObject);
                    Undo.RecordObject(visual, "Bind switch symbols"); visual.source = source;
                    visual.offMark = renderers[manifest.objects.Single(n => n.attachmentPath == path && n.switchMark == "off").sourceName].gameObject;
                    visual.onMark = renderers[manifest.objects.Single(n => n.attachmentPath == path && n.switchMark == "on").sourceName].gameObject;
                    visual.RefreshVisual(); Record(source); Record(visual); Record(visual.offMark); Record(visual.onMark);
                }
                foreach (string path in CheckpointPaths)
                {
                    var checkpoint = Resolve(context, path).GetComponent<CheckpointPoint>(); Require(checkpoint != null, "Missing original checkpoint.");
                    Undo.RecordObject(checkpoint, "Bind courtyard checkpoint lamp");
                    checkpoint.indicators = manifest.objects.Where(n => !PreviewOnly(n) && n.checkpointGroup == path).Select(n => renderers[n.sourceName]).ToArray();
                    checkpoint.inactiveColor = PaletteColor(manifest, "CH01_Gold"); checkpoint.activeColor = PaletteColor(manifest, "CH01_TealLight"); Record(checkpoint);
                }
                var sky = new Color(174f / 255f, 203f / 255f, 210f / 255f, 1);
                foreach (var camera in new[] { context.session.sideCamera, context.session.mirrorCamera })
                { Undo.RecordObject(camera, "Apply courtyard sky"); camera.backgroundColor = sky; Record(camera); }
                var report = AuditInstalled(context, manifest, baseline);
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "Unity failed to save the integrated scene."); savedByThisAttempt = true;
                report.sceneSaved = true;
                var saved = ValidateSavedInternal(manifest, baseline); Require(saved.success, "Saved scene validation failed.");
                report.savedSceneVerified = true;
                File.WriteAllText(Absolute(Evidence + "/Integration_Report.json"), JsonUtility.ToJson(report, true));
                Undo.CollapseUndoOperations(undoGroup); return JsonUtility.ToJson(report);
            }
            catch (Exception error)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                if (savedByThisAttempt) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
                Directory.CreateDirectory(Absolute(Evidence)); File.WriteAllText(Absolute(Evidence + "/Integration_LastAttempt.txt"), error.ToString()); throw;
            }
            finally { Object.DestroyImmediate(temp); EditorApplication.UnlockReloadAssemblies(); }
        }
        static Report ValidateSavedInternal(Manifest manifest, Baseline baseline)
        {
            // A separate preview scene proves persisted overrides without closing or reloading the user's scene.
            Scene preview = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var report = AuditInstalled(ReadContext(preview), manifest, baseline);
                report.sceneSaved = true; report.savedSceneVerified = true;
                File.WriteAllText(Absolute(Evidence + "/Saved_Scene_Validation.json"), JsonUtility.ToJson(report, true)); return report;
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        public static string ValidateSaved()
        {
            Idle(); var manifest = ReadManifest();
            string path = Absolute(Evidence + "/Protected_Baseline.json"); Require(File.Exists(path), "Integration baseline is missing.");
            var baseline = JsonUtility.FromJson<Baseline>(File.ReadAllText(path));
            return JsonUtility.ToJson(ValidateSavedInternal(manifest, baseline));
        }
    }
}
