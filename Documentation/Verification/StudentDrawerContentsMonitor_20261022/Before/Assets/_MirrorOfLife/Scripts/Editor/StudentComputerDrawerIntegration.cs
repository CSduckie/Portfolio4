using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    /// <summary>Imports only the two student computer drawers. Does not rebuild room materials or pickups.</summary>
    public static class StudentComputerDrawerIntegration
    {
        public const string Package = "Assets/_MirrorOfLife/Art/StudentRoom/AnimatedDrawers";
        public const string ManifestPath = "Assets/_MirrorOfLife/Art/StudentRoom/Drawer_Animations.json";
        const string Art = "Assets/_MirrorOfLife/Art/StudentRoom";
        public const string PrefabFolder = "Assets/_MirrorOfLife/Prefabs/Rooms/Student/AnimatedDrawers";
        public const string ContainerName = "AnimatedDrawers";
        const string UndoLabel = "Install independent student computer drawers";
        const string Parameter = "IsOpen";
        const float Tolerance = .0001f;

        [Serializable] public sealed class Manifest
        {
            public int schemaVersion;
            public DrawerSpec[] drawers;
        }

        [Serializable] public sealed class DrawerSpec
        {
            public string id, displayName, model, motionPath, openTake, closeTake;
            public Vector3 positionUnity;
            public Quaternion rotationUnity = Quaternion.identity;
            public Vector3 scaleUnity = Vector3.one;
            public Vector3 travelUnity;
            public StudentRoomModelIntegration.BoundsSpec closedBoundsUnity;
            public DrawerObject[] objects;
            public float durationSeconds = .625f;
        }

        [Serializable] public sealed class DrawerObject
        {
            public string sourceName, exportName, exportPath, collider;
        }

        [Serializable] public sealed class DrawerReport
        {
            public string id, prefab, controller;
            public string[] clips;
            public int meshCount, colliders, interactionAgeMask;
            public Vector3 closedPosition, openOffset;
            public float durationSeconds;
        }

        public static string Integrate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating, "Use idle Edit Mode after compilation/import.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.IsValid() && scene.isLoaded && scene.path == StudentRoomModelIntegration.ScenePath && !scene.isDirty,
                "Save and review formal Level02 before drawer integration. This method never saves or switches scenes.");
            Require(File.Exists(ManifestPath), "Missing reviewed drawer manifest: " + ManifestPath);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            Require(manifest != null && manifest.schemaVersion == 1 && manifest.drawers != null && manifest.drawers.Length == 2,
                "Expected schemaVersion 1 and exactly two drawers.");
            Require(manifest.drawers.Select(d => d.id).OrderBy(x => x).SequenceEqual(new[] { "Drawer_Lower", "Drawer_Upper" }),
                "Only Drawer_Upper and Drawer_Lower are authorized.");
            foreach (var spec in manifest.drawers) ValidateSpec(spec);
            var roots = scene.GetRootGameObjects();
            var room = roots.Single(r => r.name == "_Room3D").transform;
            var mirrorWorld = roots.Single(r => r.name == "_MirrorWorld").transform;
            var art = room.Find(StudentRoomModelIntegration.RoomRootName);
            Require(art != null && Identity(art), "Missing identity student art container.");
            var session = roots.SelectMany(r => r.GetComponentsInChildren<GameSession>(true)).Single();
            Require(session.room != null && session.transition != null && session.projection != null && session.presentation != null,
                "Missing current gameplay bindings.");
            var ids = new[] { "game_console", "lighter", "baseball_bat", "suitcase", "student_weight_1", "student_weight_2", "student_weight_3" };
            var pickups = ids.Select(id => room.GetComponentsInChildren<LabInteractable>(true)
                .Single(p => p.kind == InteractionKind.Acquire && p.itemId == id).transform).ToArray();
            var protectedRoots = pickups.Concat(new[] { mirrorWorld, session.room.transform, session.transition.mirrorSurface.parent }).ToArray();
            var snapshots = protectedRoots.Select(Snapshot).ToArray();
            string cameraBefore = CameraSnapshot(scene);
            var gameplay = new Object[] { session, session.transition, session.projection, session.presentation };
            var gameplayBefore = gameplay.Select(o => EditorJsonUtility.ToJson(o)).ToArray();
            var materials = ExistingMaterials();
            var materialBefore = materials.Values.Distinct().ToDictionary(m => m, m => EditorJsonUtility.ToJson(m));

            EnsureFolder(Package + "/Animations"); EnsureFolder(Package + "/Controllers"); EnsureFolder(PrefabFolder);
            var prefabs = new Dictionary<string, GameObject>();
            var reports = new List<DrawerReport>();
            foreach (var spec in manifest.drawers)
            {
                string modelPath = Art + "/" + spec.model;
                PrepareModel(modelPath, materials);
                var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
                var openSource = FindTake(clips, spec.openTake);
                var closeSource = FindTake(clips, spec.closeTake);
                var open = Extract(openSource, spec, "Open");
                var close = Extract(closeSource, spec, "Close");
                var importedMotion = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath).transform.Find(spec.motionPath);
                Require(importedMotion != null && importedMotion.parent != null, "Missing imported Motion hierarchy.");
                ValidateEndpoints(open, close, spec, importedMotion.parent);
                var closed = Pose(open, 0, spec.id + "_Closed");
                var opened = Pose(open, open.length, spec.id + "_Opened");
                var controller = BuildController(spec.id, open, close, closed, opened);
                DrawerReport report;
                prefabs.Add(spec.id, BuildPrefab(spec, modelPath, controller, closed, room.gameObject.layer, out report));
                report.clips = new[] { open, close, closed, opened }.Select(AssetDatabase.GetAssetPath).ToArray();
                reports.Add(report);
            }

            Undo.IncrementCurrentGroup(); int undoGroup = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName(UndoLabel);
            try
            {
                var old = art.Find(ContainerName);
                if (old != null)
                {
                    Require(old.childCount == 2 && old.Cast<Transform>().All(t => manifest.drawers.Any(d => d.id == t.name) &&
                        PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == PrefabPath(t.name)),
                        "Existing AnimatedDrawers contains unrecognized content; refusing replacement.");
                    Undo.DestroyObjectImmediate(old.gameObject);
                }
                var container = new GameObject(ContainerName);
                Undo.RegisterCreatedObjectUndo(container, UndoLabel);
                container.transform.SetParent(art, false);
                foreach (var spec in manifest.drawers)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[spec.id], container.transform);
                    Undo.RegisterCreatedObjectUndo(go, UndoLabel);
                    go.name = spec.id;
                    go.transform.localPosition = spec.positionUnity;
                    go.transform.localRotation = spec.rotationUnity;
                    go.transform.localScale = spec.scaleUnity;
                    var prop = go.GetComponentInChildren<LabInteractable>(true);
                    Undo.RecordObject(prop, UndoLabel); prop.session = session;
                    prop.homePosition = prop.transform.position; prop.placedPosition = prop.homePosition;
                    EditorUtility.SetDirty(prop); PrefabUtility.RecordPrefabInstancePropertyModifications(prop);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                    var furniture = prop.GetComponent<AnimatedRoomFurniture>();
                    Require(furniture.IsConfigured && furniture.interactionAgeMask == 2 && prop.ageMask == 2,
                        "Missing independent student E binding: " + spec.id);
                    var renderers = go.GetComponentsInChildren<Renderer>(true);
                    var actualBounds = renderers[0].bounds;
                    foreach (var renderer in renderers.Skip(1)) actualBounds.Encapsulate(renderer.bounds);
                    Require(Vector3.Distance(actualBounds.min, spec.closedBoundsUnity.minimumUnity) < .0005f &&
                        Vector3.Distance(actualBounds.max, spec.closedBoundsUnity.maximumUnity) < .0005f,
                        "Closed drawer renderer bounds differ from source: " + spec.id);
                }
                Physics.SyncTransforms();
                for (int i = 0; i < protectedRoots.Length; i++) Require(snapshots[i] == Snapshot(protectedRoots[i]),
                    "Protected pickup/2D/player/mirror changed: " + protectedRoots[i].name);
                Require(cameraBefore == CameraSnapshot(scene), "Camera settings changed.");
                for (int i = 0; i < gameplay.Length; i++) Require(gameplayBefore[i] == EditorJsonUtility.ToJson(gameplay[i]), "Gameplay binding changed.");
                Require(materialBefore.All(kv => kv.Value == EditorJsonUtility.ToJson(kv.Key)), "Existing material changed.");
                EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(undoGroup);
            }
            catch { Undo.RevertAllDownToGroup(undoGroup); throw; }
            return JsonUtility.ToJson(new Result { success = true, sceneSaved = false, pickupsUnchanged = 7,
                drawers = reports.ToArray() }, true);
        }

        [Serializable] sealed class Result { public bool success, sceneSaved; public int pickupsUnchanged; public DrawerReport[] drawers; }

        static void ValidateSpec(DrawerSpec spec)
        {
            Require(spec != null && !string.IsNullOrEmpty(spec.model) && spec.model.StartsWith("Models/", StringComparison.Ordinal) &&
                spec.model.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) && !spec.model.Contains(".."), "Invalid dedicated drawer model path.");
            Require(!string.IsNullOrEmpty(spec.openTake) && !string.IsNullOrEmpty(spec.closeTake) && spec.openTake != spec.closeTake,
                "Specify independent Open and Close FBX takes.");
            Require(!string.IsNullOrEmpty(spec.motionPath) && spec.motionPath.Split('/').Last() == "Motion", "Specify the imported Motion path.");
            Require(Vector3.Distance(spec.scaleUnity, Vector3.one) < Tolerance && Quaternion.Angle(spec.rotationUnity, Quaternion.identity) < .001f,
                "This exporter contract requires unit, identity drawer wrappers.");
            Require(Vector3.Distance(spec.travelUnity, new Vector3(.32f, 0, 0)) < Tolerance && Mathf.Abs(spec.durationSeconds - .625f) < Tolerance,
                "Expected +X 0.32m, 15/24-second drawer motion.");
            Require(spec.closedBoundsUnity != null && spec.objects != null && spec.objects.Length == 10 &&
                spec.objects.Select(o => o.exportPath).Distinct().Count() == 10 &&
                spec.objects.All(o => o.collider == "none" || o.collider == "mesh") && spec.objects.Count(o => o.collider == "mesh") == 5,
                "Expected ten declared drawer meshes, with only the five drawer panels collidable.");
            float height = spec.id == "Drawer_Upper" ? .384f : .184f;
            Require(Vector3.Distance(spec.positionUnity, new Vector3(-4.091f, height, -.36f)) < Tolerance,
                "Unexpected closed drawer placement; review the source manifest before changing this guard.");
        }

        static Dictionary<string, Material> ExistingMaterials()
        {
            var result = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_MirrorOfLife/Art/StudentRoom/Materials" }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                Require(material != null && !result.ContainsKey(material.name), "Duplicate/missing existing drawer material.");
                result.Add(material.name, material);
            }
            return result;
        }

        static void PrepareModel(string path, Dictionary<string, Material> materials)
        {
            Require(File.Exists(path), "Missing dedicated model: " + path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            Require(importer != null, "Missing FBX importer: " + path);
            importer.preserveHierarchy = true; importer.bakeAxisConversion = true;
            importer.isReadable = true; importer.optimizeGameObjects = false;
            importer.globalScale = 1; importer.useFileScale = true; importer.useFileUnits = true;
            importer.importAnimation = true; importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.resampleCurves = true; importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.addCollider = false; importer.importCameras = false; importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var material in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
            {
                Material existing;
                Require(materials.TryGetValue(material.name, out existing), "Unreviewed material name: " + material.name);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), material.name), existing);
            }
            importer.SaveAndReimport();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(model != null && model.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m => m != null && materials.Values.Contains(m))),
                "Every drawer material must reference an existing unchanged student material.");
        }

        static AnimationClip FindTake(AnimationClip[] clips, string take)
        {
            var matches = clips.Where(c => c.name == take || c.name.EndsWith("|" + take, StringComparison.Ordinal)).ToArray();
            Require(matches.Length == 1, "Expected one take " + take + "; imported: " + string.Join(", ", clips.Select(c => c.name).ToArray()));
            return matches[0];
        }

        static AnimationClip Extract(AnimationClip source, DrawerSpec spec, string suffix)
        {
            Require(Mathf.Abs(source.length - spec.durationSeconds) < .002f, "Unexpected take duration: " + source.name);
            var clip = new AnimationClip { name = spec.id + "_" + suffix, frameRate = source.frameRate, legacy = false };
            int curves = 0;
            foreach (var binding in AnimationUtility.GetCurveBindings(source))
            {
                if (binding.type != typeof(Transform) || binding.path.Split('/').Last() != "Motion") continue;
                var target = binding; target.path = "Motion";
                var curve = AnimationUtility.GetEditorCurve(source, binding);
                AnimationUtility.SetEditorCurve(clip, target, new AnimationCurve(curve.keys) { preWrapMode = WrapMode.ClampForever, postWrapMode = WrapMode.ClampForever });
                curves++;
            }
            Require(curves >= 3, "No independent Motion translation curves: " + source.name);
            clip.EnsureQuaternionContinuity(); NonLoop(clip);
            return SaveClip(clip);
        }

        static AnimationClip SaveClip(AnimationClip clip)
        {
            string path = Package + "/Animations/" + clip.name + ".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null) AssetDatabase.CreateAsset(clip, path);
            else { EditorUtility.CopySerialized(clip, existing); Object.DestroyImmediate(clip); clip = existing; }
            EditorUtility.SetDirty(clip); AssetDatabase.SaveAssetIfDirty(clip); return clip;
        }

        static void NonLoop(AnimationClip clip)
        {
            clip.wrapMode = WrapMode.ClampForever;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false; settings.loopBlend = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }

        static float Value(AnimationClip clip, string property, float time)
        {
            var binding = EditorCurveBinding.FloatCurve("Motion", typeof(Transform), property);
            var curve = AnimationUtility.GetEditorCurve(clip, binding);
            Require(curve != null, "Missing curve " + clip.name + ": " + property); return curve.Evaluate(time);
        }

        static void ValidateEndpoints(AnimationClip open, AnimationClip close, DrawerSpec spec, Transform importedAssetRoot)
        {
            var openBindings = AnimationUtility.GetCurveBindings(open);
            var closeBindings = AnimationUtility.GetCurveBindings(close);
            Require(openBindings.Length == closeBindings.Length, "Open/Close curve counts differ.");
            foreach (var binding in openBindings)
            {
                var a = AnimationUtility.GetEditorCurve(open, binding);
                var b = AnimationUtility.GetEditorCurve(close, binding);
                Require(b != null && Mathf.Abs(a.Evaluate(0) - b.Evaluate(close.length)) < Tolerance &&
                    Mathf.Abs(a.Evaluate(open.length) - b.Evaluate(0)) < Tolerance, "Open/Close endpoints disagree: " + binding.propertyName);
            }
            var localStart = Vector3.zero; var localEnd = Vector3.zero;
            for (int axis = 0; axis < 3; axis++)
            {
                string property = "m_LocalPosition." + "xyz"[axis];
                localStart[axis] = Value(open, property, 0); localEnd[axis] = Value(open, property, open.length);
            }
            Require(localStart.sqrMagnitude < Tolerance * Tolerance &&
                Vector3.Distance(importedAssetRoot.TransformVector(localEnd - localStart), spec.travelUnity) < Tolerance,
                "Motion must animate from local zero to the declared world-space travel, preserving FBX axis conversion.");
        }

        static AnimationClip Pose(AnimationClip source, float time, string name)
        {
            var clip = new AnimationClip { name = name, frameRate = source.frameRate, legacy = false };
            foreach (var binding in AnimationUtility.GetCurveBindings(source))
            {
                float value = AnimationUtility.GetEditorCurve(source, binding).Evaluate(time);
                AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0, 1f / source.frameRate, value));
            }
            clip.EnsureQuaternionContinuity(); NonLoop(clip); return SaveClip(clip);
        }

        static AnimatorController BuildController(string id, AnimationClip open, AnimationClip close, AnimationClip closed, AnimationClip opened)
        {
            string path = Package + "/Controllers/" + id + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path) ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            Require(controller.layers.Length == 1, "Unexpected existing drawer controller layers.");
            var machine = controller.layers[0].stateMachine;
            foreach (var t in machine.anyStateTransitions) machine.RemoveAnyStateTransition(t);
            foreach (var t in machine.entryTransitions) machine.RemoveEntryTransition(t);
            foreach (var state in machine.states) machine.RemoveState(state.state);
            foreach (var sub in machine.stateMachines) machine.RemoveStateMachine(sub.stateMachine);
            controller.parameters = Array.Empty<AnimatorControllerParameter>(); controller.AddParameter(Parameter, AnimatorControllerParameterType.Bool);
            var a = machine.AddState("Closed"); a.motion = closed; a.writeDefaultValues = false;
            var b = machine.AddState("Opening"); b.motion = open; b.writeDefaultValues = false;
            var c = machine.AddState("OpenIdle"); c.motion = opened; c.writeDefaultValues = false;
            var d = machine.AddState("Closing"); d.motion = close; d.writeDefaultValues = false;
            machine.defaultState = a;
            Transition(a, b, false, true); Transition(b, c, true, null);
            Transition(c, d, false, false); Transition(d, a, true, null);
            EditorUtility.SetDirty(controller); AssetDatabase.SaveAssetIfDirty(controller); return controller;
        }

        static void Transition(AnimatorState from, AnimatorState to, bool atEnd, bool? value)
        {
            var transition = from.AddTransition(to); transition.hasExitTime = atEnd; transition.exitTime = 1;
            transition.hasFixedDuration = true; transition.duration = 0; transition.offset = 0; transition.canTransitionToSelf = false;
            transition.interruptionSource = TransitionInterruptionSource.None;
            if (value.HasValue) transition.AddCondition(value.Value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, Parameter);
        }

        static GameObject BuildPrefab(DrawerSpec spec, string modelPath, AnimatorController controller, AnimationClip closed, int layer, out DrawerReport report)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var sourceMotion = model.transform.Find(spec.motionPath);
            Require(sourceMotion != null && sourceMotion.name == "Motion", "Missing imported path: " + spec.motionPath);
            Require(sourceMotion.parent != null && sourceMotion.parent.name == "AssetRoot" &&
                sourceMotion.parent.position.sqrMagnitude < Tolerance * Tolerance, "Missing zero-origin imported AssetRoot.");
            Require(model.GetComponentsInChildren<MeshFilter>(true).Length == sourceMotion.GetComponentsInChildren<MeshFilter>(true).Length,
                "Dedicated FBX contains static geometry outside Motion.");
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var wrapper = new GameObject(spec.id); SceneManager.MoveGameObjectToScene(wrapper, preview);
                // Flatten only the inert FBX file wrapper; retain the effective imported axis/scale matrix.
                var sourceAssetRoot = sourceMotion.parent;
                var assetRoot = Object.Instantiate(sourceAssetRoot.gameObject, wrapper.transform); assetRoot.name = "AssetRoot";
                assetRoot.transform.localPosition = sourceAssetRoot.position;
                assetRoot.transform.localRotation = sourceAssetRoot.rotation;
                assetRoot.transform.localScale = sourceAssetRoot.lossyScale;
                for (int element = 0; element < 16; element++) Require(
                    Mathf.Abs(assetRoot.transform.localToWorldMatrix[element] - sourceAssetRoot.localToWorldMatrix[element]) < Tolerance,
                    "Cannot preserve imported AssetRoot matrix without shear; inspect FBX hierarchy.");
                var motion = assetRoot.transform.Find("Motion").gameObject;
                foreach (var animator in assetRoot.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(animator);
                closed.SampleAnimation(assetRoot, 0);
                Require(motion.GetComponentsInChildren<MonoBehaviour>(true).Length == 0, "Imported FBX unexpectedly contains runtime behaviours.");
                var meshes = motion.GetComponentsInChildren<MeshFilter>(true);
                Require(meshes.Length > 0, "Empty drawer model.");
                foreach (var transform in wrapper.GetComponentsInChildren<Transform>(true))
                { transform.gameObject.layer = layer; GameObjectUtility.SetStaticEditorFlags(transform.gameObject, 0); }
                foreach (var renderer in motion.GetComponentsInChildren<Renderer>(true)) renderer.renderingLayerMask |= 4u;
                Require(meshes.Length == spec.objects.Length, "Imported mesh count differs from source manifest.");
                foreach (var mesh in meshes)
                {
                    Require(mesh.sharedMesh != null, "Missing drawer mesh.");
                    foreach (var oldCollider in mesh.GetComponents<Collider>()) Object.DestroyImmediate(oldCollider);
                    string exportedPath = "AssetRoot/" + AnimationUtility.CalculateTransformPath(mesh.transform, assetRoot.transform);
                    var declaration = spec.objects.SingleOrDefault(o => o.exportPath == exportedPath);
                    Require(declaration != null, "Imported mesh is absent from reviewed manifest: " + exportedPath);
                    if (declaration.collider == "mesh")
                    {
                        var collider = mesh.gameObject.AddComponent<MeshCollider>();
                        collider.sharedMesh = mesh.sharedMesh; collider.convex = false; collider.isTrigger = false;
                    }
                }
                var animatorRoot = assetRoot.AddComponent<Animator>(); animatorRoot.runtimeAnimatorController = controller;
                animatorRoot.applyRootMotion = false; animatorRoot.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var prop = motion.AddComponent<LabInteractable>(); prop.kind = InteractionKind.Open;
                prop.displayName = string.IsNullOrEmpty(spec.displayName) ? (spec.id == "Drawer_Upper" ? "电脑柜上层抽屉" : "电脑柜下层抽屉") : spec.displayName;
                prop.description = "按 E 打开或关闭" + prop.displayName + "。";
                prop.ageMask = 2; prop.stageLinks = Array.Empty<WorldLink>(); prop.itemId = ""; prop.requiredItemId = "";
                prop.visual = motion.GetComponentsInChildren<Renderer>(true).Single(r => r.name.Contains("DrawerFront_"));
                var furniture = motion.AddComponent<AnimatedRoomFurniture>(); furniture.animator = animatorRoot;
                furniture.openParameter = Parameter; furniture.displayName = prop.displayName; furniture.interactionAgeMask = 2;
                furniture.doorRole = ChildhoodCabinetDoor.None; furniture.pairedDoor = null; furniture.cabinetRoot = null;
                var prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, PrefabPath(spec.id));
                Require(prefab != null, "Cannot save independent drawer prefab.");
                report = new DrawerReport { id = spec.id, prefab = PrefabPath(spec.id), controller = AssetDatabase.GetAssetPath(controller),
                    meshCount = meshes.Length, colliders = spec.objects.Count(o => o.collider == "mesh"), interactionAgeMask = 2, closedPosition = spec.positionUnity,
                    openOffset = spec.travelUnity, durationSeconds = spec.durationSeconds };
                return prefab;
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        static string PrefabPath(string id) { return PrefabFolder + "/PF_Student_" + id + ".prefab"; }
        static bool Identity(Transform t) { return t.position.sqrMagnitude < Tolerance * Tolerance && Quaternion.Angle(t.rotation, Quaternion.identity) < .001f && Vector3.Distance(t.lossyScale, Vector3.one) < Tolerance; }
        static string Snapshot(Transform root)
        {
            return (string)typeof(StudentRoomModelIntegration).GetMethod("SnapshotHierarchy", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { root });
        }
        static string CameraSnapshot(Scene scene)
        {
            return (string)typeof(StudentRoomModelIntegration).GetMethod("CameraSnapshot", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { scene });
        }
        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/'); string parent = path.Substring(0, slash);
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
        static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    }
}
