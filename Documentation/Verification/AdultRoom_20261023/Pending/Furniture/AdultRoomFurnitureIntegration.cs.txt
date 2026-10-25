using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Explicit Adult-only integration. The caller imports/remaps the four source FBXs first.
    // This class does not switch/save scenes, relocate gameplay props or change source importers.
    public static class AdultRoomFurnitureIntegration
    {
        public const string Art = "Assets/_MirrorOfLife/Art/AdultRoom";
        public const string ManifestPath = Art + "/Furniture_Animations.json";
        public const string Generated = Art + "/AnimatedFurniture";
        public const string Prefabs = "Assets/_MirrorOfLife/Prefabs/Rooms/Adult/AnimatedFurniture";
        public const string ContainerName = "AnimatedFurniture";
        const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
        const string AssemblyPath = Prefabs + "/PF_Adult_AnimatedFurniture.prefab";
        const string ShaderPath = "Assets/_MirrorOfLife/Art/ChildhoodRoom/Shaders/ChildhoodInteractionOutline.shader";
        const string OwnershipFolder = "Documentation/Verification/AdultRoom_20261023/Pending/Integration/Revision2AssetBackup";
        const string OwnershipManifest = OwnershipFolder + "/Backup_Manifest.json";
        const string OwnershipManifestSha256 = "88B403EDB1C2FF9F5FEFA7B697CBC4BBD63B607C155C411F148BE974006B60C5";
        const string ExportFreezePath = "Documentation/Verification/AdultTemplate_20261023/Export_Freeze.json";
        const string ExportFreezeSha256 = "9F13776D95E408C09732EDDD7C12023CE9031BA32C434CA2E8B07B589285B9CC";
        const string Parameter = "IsOpen", UndoName = "Attach adult furniture";
        const float Tolerance = .001f;
        static readonly string[] Ids = { "Adult_Archive_Door_Left", "Adult_Archive_Door_Right", "Adult_WorkDesk_Drawer_Lower", "Adult_WorkDesk_Drawer_Upper" };

        [Serializable] public sealed class Manifest
        { public int schemaVersion, frameRate, interactionAgeMask; public string initialState; public Part[] parts; public Pair[] pairs; }
        [Serializable] public sealed class Pair { public string pairId; public string[] members; }
        [Serializable] public sealed class Pose
        { public Vector3 positionUnity; public Quaternion rotationUnity; public Vector3 scaleUnity; }
        [Serializable] public sealed class BoundsSpec
        { public Vector3 minimumUnity, maximumUnity; }
        [Serializable] public sealed class MeshSpec
        { public string sourceName, exportPath, type, collider; }
        [Serializable] public sealed class Part
        {
            public string id, model, sourceRoot, motionPath, openTake, closeTake, initialState, kind, pairId, pairSide, labelZh;
            public int interactionAgeMask;
            public int[] openFrames, closeFrames, exportedClipFramesZeroBased;
            public float durationSeconds;
            public Pose closedTransformUnity, openedTransformUnity;
            public BoundsSpec closedBoundsUnity;
            public MeshSpec[] objects;
        }
        [Serializable] public sealed class EndpointReport
        {
            public string id;
            public int meshCount, colliderCount;
            public Vector3 closedPosition, openedPosition, closedBoundsMin, closedBoundsMax;
            public float rotationDegrees, durationSeconds;
            public bool sourceEndpointsValidated, unrelatedTransformsPreserved;
        }
        [Serializable] sealed class Report
        {
            public bool success, sceneSaved, rebuiltExistingAssets, ownedGuidsPreserved;
            public string manifestSha256, assemblyPrefab;
            public string[] partPrefabs;
            public EndpointReport[] parts;
            public int independentDrawers, pairedDoors, interactionAgeMask;
        }
        sealed class Plan
        {
            public Part spec;
            public GameObject wrapper;
            public Transform assetRoot, motion;
            public AnimationClip open, close, closed, opened;
            public EndpointReport report;
        }
        [Serializable] sealed class OwnershipRecord { public string path, sha256, guid; }
        [Serializable] sealed class OwnershipRecords { public OwnershipRecord[] files; }
        [Serializable] sealed class FreezeRecord { public int revision, fileCount; public string layoutRevision; public OwnershipRecord[] files; }
        [Serializable] sealed class MaterialNames { public MaterialName[] materials; }
        [Serializable] sealed class MaterialName { public string name; }
        sealed class OwnedBackup
        {
            public readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> guids = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> metaHashes = new Dictionary<string, string>(StringComparer.Ordinal);
        }
        sealed class TransformPose
        {
            public Transform target;
            public Vector3 position, scale;
            public Quaternion rotation;
            public static TransformPose Read(Transform t)
            { return new TransformPose { target = t, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }; }
            public bool Same()
            { return target != null && Vector3.Distance(position, target.localPosition) < .00001f && Quaternion.Angle(rotation, target.localRotation) < .001f && Vector3.Distance(scale, target.localScale) < .00001f; }
            public void Restore() { if (target != null) { target.SetLocalPositionAndRotation(position, rotation); target.localScale = scale; } }
        }

        public static string BuildAndAttach(Transform adultRoomRoot, Dictionary<string, Material> materials)
        { return BuildAndAttachInternal(adultRoomRoot, materials, false); }

        // Explicit revision-2 rebuild only. This cannot overwrite unreviewed files or expand the owned inventory.
        public static string RebuildAndAttach(Transform adultRoomRoot, Dictionary<string, Material> materials)
        { return BuildAndAttachInternal(adultRoomRoot, materials, true); }

        static string BuildAndAttachInternal(Transform adultRoomRoot, Dictionary<string, Material> materials, bool rebuildOwnedRevision2)
        {
            var scene = ValidateScene(adultRoomRoot);
            Require(adultRoomRoot.Find(ContainerName) == null, "Adult furniture already exists; do not overwrite a reviewed installation.");
            Require(materials != null && materials.Count > 0 && materials.All(p => p.Value != null && p.Key == p.Value.name &&
                AssetDatabase.GetAssetPath(p.Value).StartsWith(Art + "/Materials/", StringComparison.Ordinal)), "Expected the prepared AdultRoom material dictionary.");
            ValidateFrozenInputs(materials);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            Require(shader != null, "Missing existing white-outline shader.");
            var manifest = ReadManifest();
            string manifestHash = Hash(ManifestPath);
            var sourceHashes = manifest.parts.Select(p => Art + "/" + p.model).Concat(new[] { ManifestPath, Art + "/Materials.json", ExportFreezePath })
                .ToDictionary(p => p, Hash);
            var allPaths = manifest.parts.SelectMany(p => new[] { PartPrefabPath(p.id), ControllerPath(p.id),
                ClipPath(p.id, "Open"), ClipPath(p.id, "Close"), ClipPath(p.id, "ClosedPose"), ClipPath(p.id, "OpenPose") }).Concat(new[] { AssemblyPath }).ToArray();
            OwnedBackup ownedBackup = null;
            if (rebuildOwnedRevision2) ownedBackup = CaptureOwnedBackup(allPaths);
            else Require(allPaths.All(p => !File.Exists(p) && !File.Exists(p + ".meta") && AssetDatabase.LoadMainAssetAtPath(p) == null),
                "Generated adult furniture assets already exist. Use the explicit reviewed RebuildAndAttach flow; creation never overwrites.");
            var session = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameSession>(true)).Single();
            Require(session.startingAge == LifeAge.Adult, "Formal Level03 must start in Adult stage.");
            var adultHud = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<AdultStageHud>(true)).Single(h => h.session == session);
            var before = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true))
                .Where(c => c != null && c != adultRoomRoot).ToDictionary(c => c, EditorJsonUtility.ToJson);
            var rootPose = TransformPose.Read(adultRoomRoot);
            var materialBefore = materials.Values.Distinct().ToDictionary(m => m, EditorJsonUtility.ToJson);
            var created = new List<string>();
            var plans = new List<Plan>();
            var preview = EditorSceneManager.NewPreviewScene();
            int undoGroup = -1;
            bool assetWritesStarted = false;
            try
            {
                // All four sources, curves, geometry and physical endpoints pass before any asset/scene write.
                foreach (var spec in manifest.parts)
                    plans.Add(PreparePart(spec, materials, preview, adultRoomRoot.gameObject.layer));
                Require(sourceHashes.All(p => Hash(p.Key) == p.Value), "Source files changed during preflight.");
                if (ownedBackup != null)
                {
                    Require(ownedBackup.files.All(p => File.Exists(p.Key) && File.ReadAllBytes(p.Key).SequenceEqual(p.Value)),
                        "An owned furniture asset changed during source preflight; refusing overwrite.");
                    ValidateOwnedGuids(ownedBackup);
                }
                foreach (var path in new[] { Generated + "/Animations", Generated + "/Controllers", Prefabs }) Folder(path);
                foreach (var plan in plans)
                {
                    assetWritesStarted = true;
                    plan.open = SaveClip(plan.open, ClipPath(plan.spec.id, "Open"), created);
                    plan.close = SaveClip(plan.close, ClipPath(plan.spec.id, "Close"), created);
                    plan.closed = SaveClip(plan.closed, ClipPath(plan.spec.id, "ClosedPose"), created);
                    plan.opened = SaveClip(plan.opened, ClipPath(plan.spec.id, "OpenPose"), created);
                    var controller = BuildController(plan, created);
                    ConfigurePart(plan, controller, shader);
                    var saved = PrefabUtility.SaveAsPrefabAsset(plan.wrapper, PartPrefabPath(plan.spec.id));
                    Require(saved != null, "Cannot save part prefab: " + plan.spec.id);
                    if (!rebuildOwnedRevision2) created.Add(PartPrefabPath(plan.spec.id));
                }
                var assembly = new GameObject(ContainerName);
                SceneManager.MoveGameObjectToScene(assembly, preview);
                var archive = NewChild("Adult_ArchivePair", assembly.transform);
                var drawers = NewChild("Adult_WorkDeskDrawers", assembly.transform);
                var assembled = new Dictionary<string, AnimatedRoomFurniture>();
                foreach (var plan in plans)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PartPrefabPath(plan.spec.id));
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, string.IsNullOrEmpty(plan.spec.pairId) ? drawers : archive);
                    instance.name = plan.spec.id;
                    assembled.Add(plan.spec.id, instance.transform.Find("AssetRoot/Motion").GetComponent<AnimatedRoomFurniture>());
                }
                BindPair(assembled[Ids[0]], assembled[Ids[1]], archive);
                var assemblyPrefab = PrefabUtility.SaveAsPrefabAsset(assembly, AssemblyPath);
                Require(assemblyPrefab != null, "Cannot save adult furniture assembly.");
                if (!rebuildOwnedRevision2) created.Add(AssemblyPath);

                Undo.IncrementCurrentGroup(); undoGroup = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName(UndoName);
                var installed = (GameObject)PrefabUtility.InstantiatePrefab(assemblyPrefab, adultRoomRoot);
                Undo.RegisterCreatedObjectUndo(installed, UndoName);
                installed.name = ContainerName;
                installed.transform.localPosition = Vector3.zero; installed.transform.localRotation = Quaternion.identity; installed.transform.localScale = Vector3.one;
                foreach (var furniture in installed.GetComponentsInChildren<AnimatedRoomFurniture>(true))
                {
                    var prop = furniture.GetComponent<LabInteractable>();
                    Undo.RecordObject(prop, UndoName); prop.session = session; prop.homePosition = prop.transform.position; prop.placedPosition = prop.homePosition; Record(prop);
                    var highlight = furniture.GetComponent<ChildhoodRoomHighlight>();
                    Undo.RecordObject(highlight, UndoName); highlight.session = session; Record(highlight);
                    Require(furniture.IsConfigured && prop.ageMask == 4 && furniture.interactionAgeMask == 4, "Adult interaction binding incomplete.");
                }
                var localizer = Undo.AddComponent<ChildhoodRoomChinese>(installed);
                localizer.session = session; localizer.roomRoot = adultRoomRoot;
                localizer.includeAdultRoomFont = true; localizer.adultHud = adultHud;
                localizer.includeStudentStage = false; localizer.studentWorldRoot = null; Record(localizer);
                ValidateInstalledReferences(installed.transform, session);
                foreach (var spec in manifest.parts)
                {
                    var partRoot = installed.transform.Find((string.IsNullOrEmpty(spec.pairId) ? "Adult_WorkDeskDrawers/" : "Adult_ArchivePair/") + spec.id);
                    Require(partRoot != null && MatrixNear(partRoot.localToWorldMatrix, PoseMatrix(spec.closedTransformUnity), Tolerance), "Installed world mounting changed: " + spec.id);
                    var bounds = TrueBounds(partRoot);
                    Require(Vector3.Distance(bounds.min, spec.closedBoundsUnity.minimumUnity) < Tolerance && Vector3.Distance(bounds.max, spec.closedBoundsUnity.maximumUnity) < Tolerance,
                        "Installed closed geometry differs from source: " + spec.id);
                }
                Require(rootPose.Same() && before.All(p => p.Key != null && EditorJsonUtility.ToJson(p.Key) == p.Value), "An existing scene component changed during furniture integration.");
                Require(materialBefore.All(p => EditorJsonUtility.ToJson(p.Key) == p.Value), "Prepared material changed during furniture integration.");
                Require(sourceHashes.All(p => Hash(p.Key) == p.Value), "Source model/manifest changed during furniture integration.");
                if (ownedBackup != null) ValidateOwnedGuids(ownedBackup);
                Physics.SyncTransforms(); EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(undoGroup);
                return JsonUtility.ToJson(new Report { success = true, sceneSaved = false, manifestSha256 = manifestHash,
                    assemblyPrefab = AssemblyPath, partPrefabs = plans.Select(p => PartPrefabPath(p.spec.id)).ToArray(),
                    parts = plans.Select(p => p.report).ToArray(), independentDrawers = 2, pairedDoors = 2, interactionAgeMask = 4,
                    rebuiltExistingAssets = rebuildOwnedRevision2, ownedGuidsPreserved = ownedBackup != null }, true);
            }
            catch
            {
                if (undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
                if (preview.IsValid()) { EditorSceneManager.ClosePreviewScene(preview); preview = default(Scene); }
                if (assetWritesStarted && ownedBackup != null) RestoreOwnedBackup(ownedBackup);
                // Only assets newly created by this invocation are eligible for cleanup.
                foreach (string path in created.AsEnumerable().Reverse())
                    if (allPaths.Contains(path)) AssetDatabase.DeleteAsset(path);
                throw;
            }
            finally
            {
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                foreach (var clip in plans.SelectMany(p => new[] { p.open, p.close, p.closed, p.opened }).Where(c => c != null && !EditorUtility.IsPersistent(c)))
                    Object.DestroyImmediate(clip);
            }
        }

        static Scene ValidateScene(Transform root)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating, "Use idle Edit Mode.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.IsValid() && scene.isLoaded && scene.path == ScenePath && root != null && root.gameObject.scene == scene &&
                root.name == "_AdultRoom_Model" && root.parent != null && root.parent.name == "_Room3D" && root.parent.parent == null,
                "Expected formal Level03 / _Room3D/_AdultRoom_Model.");
            Require(root.position.sqrMagnitude < .000001f && Quaternion.Angle(root.rotation, Quaternion.identity) < .001f &&
                Vector3.Distance(root.lossyScale, Vector3.one) < .00001f, "Adult art root must preserve identity world coordinates.");
            return scene;
        }

        static Manifest ReadManifest()
        {
            Require(File.Exists(ManifestPath), "Missing final adult furniture manifest.");
            var m = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            Require(m != null && m.schemaVersion == 1 && m.frameRate == 24 && m.interactionAgeMask == 4 && m.initialState == "closed" &&
                m.parts != null && m.parts.Length == 4 && m.parts.All(p => p != null) && m.parts.Select(p => p.id).OrderBy(s => s).SequenceEqual(Ids.OrderBy(s => s)),
                "Expected the four reviewed adult moving parts and adult/closed/24fps contract.");
            Require(m.pairs != null && m.pairs.Length == 1 && m.pairs[0].pairId == "Adult_ArchivePair" && m.pairs[0].members != null &&
                m.pairs[0].members.OrderBy(s => s).SequenceEqual(Ids.Take(2).OrderBy(s => s)), "Unexpected paired-door inventory.");
            foreach (var p in m.parts)
            {
                bool door = p.id == Ids[0] || p.id == Ids[1];
                Require(p.model == "Models/" + p.id + ".fbx" && p.sourceRoot == "AssetRoot" && p.motionPath == "AssetRoot/Motion" &&
                    p.openTake == p.id + "_Open" && p.closeTake == p.id + "_Close" && p.interactionAgeMask == 4 && p.initialState == "closed" &&
                    !string.IsNullOrWhiteSpace(p.labelZh) && Mathf.Abs(p.durationSeconds - .625f) < .00001f && Frames(p.openFrames) && Frames(p.closeFrames) && Frames(p.exportedClipFramesZeroBased),
                    "Invalid explicit model/take/frame contract: " + p.id);
                Require(p.kind == (door ? "rotation" : "translation") && p.pairId == (door ? "Adult_ArchivePair" : "") &&
                    p.pairSide == (p.id == Ids[0] ? "left" : p.id == Ids[1] ? "right" : ""), "Invalid independence/pair contract: " + p.id);
                Require(ValidPose(p.closedTransformUnity) && ValidPose(p.openedTransformUnity) && p.closedBoundsUnity != null &&
                    Finite(p.closedBoundsUnity.minimumUnity) && Finite(p.closedBoundsUnity.maximumUnity), "Missing/faulty world endpoints: " + p.id);
                Require(p.objects != null && p.objects.Length > 0 && p.objects.All(o => o != null && o.type == "MESH" &&
                    !string.IsNullOrEmpty(o.sourceName) && o.sourceName.StartsWith(p.id + "_", StringComparison.Ordinal) && SafeRelative(o.exportPath) && o.exportPath.StartsWith("AssetRoot/Motion/", StringComparison.Ordinal) &&
                    (o.collider == "none" || o.collider == "mesh")) && p.objects.Select(o => o.exportPath).Distinct().Count() == p.objects.Length &&
                    p.objects.Select(o => o.sourceName).Distinct().Count() == p.objects.Length &&
                    p.objects.Count(o => o.collider == "mesh") == (door ? 1 : 5), "Invalid mesh/collider declaration: " + p.id);
                Require(p.objects.Any(o => o.sourceName == p.id + (door ? "_Panel" : "_Front") && o.collider == "mesh"), "Missing explicit front collider.");
            }
            return m;
        }

        static Plan PreparePart(Part spec, Dictionary<string, Material> materials, Scene preview, int layer)
        {
            string path = Art + "/" + spec.model;
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            Require(importer != null && importer.importAnimation && importer.isReadable && importer.preserveHierarchy && !importer.optimizeGameObjects &&
                importer.animationType == ModelImporterAnimationType.Generic, "Prepare/remap the adult animated FBX first: " + path);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(model != null, "Missing imported adult model.");
            var sourceMotion = model.transform.Find(spec.motionPath);
            Require(sourceMotion != null && sourceMotion.parent.name == "AssetRoot" && sourceMotion.parent.position.sqrMagnitude < .000001f &&
                model.GetComponentsInChildren<MeshFilter>(true).Length == spec.objects.Length &&
                sourceMotion.GetComponentsInChildren<MeshFilter>(true).Length == spec.objects.Length,
                "Imported moving hierarchy does not match the declared dedicated FBX: " + spec.id);
            Require(model.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.Length > 0 && r.sharedMaterials.All(mat => mat != null && materials.ContainsKey(mat.name) && materials[mat.name] == mat)),
                "All part materials must be explicitly remapped to prepared adult materials.");
            var takes = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
            var open = Extract(FindTake(takes, spec.openTake), spec, "Open");
            var close = Extract(FindTake(takes, spec.closeTake), spec, "Close");
            var plan = new Plan { spec = spec, open = open, close = close,
                closed = Hold(open, 0, spec.id + "_ClosedPose"), opened = Hold(open, open.length, spec.id + "_OpenPose") };
            plan.wrapper = new GameObject(spec.id); SceneManager.MoveGameObjectToScene(plan.wrapper, preview);
            var importedRoot = sourceMotion.parent;
            plan.assetRoot = Object.Instantiate(importedRoot.gameObject, plan.wrapper.transform).transform; plan.assetRoot.name = "AssetRoot";
            plan.assetRoot.localPosition = importedRoot.position; plan.assetRoot.localRotation = importedRoot.rotation; plan.assetRoot.localScale = importedRoot.lossyScale;
            Require(MatrixNear(plan.assetRoot.localToWorldMatrix, importedRoot.localToWorldMatrix, .0001f), "Cannot retain FBX effective basis without shear.");
            foreach (var a in plan.assetRoot.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            Require(plan.assetRoot.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 && plan.assetRoot.GetComponentsInChildren<Collider>(true).Length == 0,
                "Source FBX must not import gameplay scripts or automatic colliders.");
            plan.motion = plan.assetRoot.Find("Motion");
            foreach (var t in plan.wrapper.GetComponentsInChildren<Transform>(true))
            { t.gameObject.layer = layer; GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); }
            foreach (var mesh in plan.motion.GetComponentsInChildren<MeshFilter>(true))
            {
                string exportedPath = "AssetRoot/" + AnimationUtility.CalculateTransformPath(mesh.transform, plan.assetRoot);
                var declaration = spec.objects.SingleOrDefault(o => o.exportPath == exportedPath);
                Require(declaration != null && mesh.sharedMesh != null && mesh.sharedMesh.isReadable, "Undeclared/unreadable mesh: " + exportedPath);
                var renderer = mesh.GetComponent<Renderer>(); Require(renderer != null, "Missing renderer."); renderer.renderingLayerMask |= 4u;
                if (declaration.collider == "mesh")
                { var collider = mesh.gameObject.AddComponent<MeshCollider>(); collider.sharedMesh = mesh.sharedMesh; collider.convex = false; collider.isTrigger = false; }
            }
            SetWorldPose(plan.wrapper.transform, spec.closedTransformUnity);
            plan.closed.SampleAnimation(plan.assetRoot.gameObject, 0);
            plan.report = ValidateEndpoints(plan.wrapper, plan.assetRoot, spec, plan.open, plan.close);
            return plan;
        }

        static AnimationClip FindTake(AnimationClip[] clips, string take)
        {
            var matches = clips.Where(c => c.name == take || c.name.EndsWith("|" + take, StringComparison.Ordinal)).ToArray();
            Require(matches.Length == 1, "Expected one actual imported take " + take + "; found " + string.Join(", ", clips.Select(c => c.name).ToArray()));
            return matches[0];
        }
        static AnimationClip Extract(AnimationClip source, Part spec, string suffix)
        {
            Require(!source.legacy && Mathf.Abs(source.length - spec.durationSeconds) < .002f && Mathf.Abs(source.frameRate - 24) < .01f,
                "Actual FBX take must be 0..15 at 24fps (not source NLA 33..48): " + source.name);
            Require(AnimationUtility.GetAnimationEvents(source).Length == 0 && AnimationUtility.GetObjectReferenceCurveBindings(source).Length == 0, "Unexpected animation events/object curves.");
            var clip = new AnimationClip { name = spec.id + "_" + suffix, frameRate = source.frameRate, legacy = false };
            int retained = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(source))
            {
                var curve = AnimationUtility.GetEditorCurve(source, b);
                Require(b.type == typeof(Transform) && curve != null && curve.keys.All(k => Finite(k.time) && Finite(k.value)), "Non-transform or invalid animation curve.");
                if (b.path.Split('/').Last() != "Motion")
                {
                    Require(curve.keys.All(k => Mathf.Abs(k.value - curve.keys[0].value) < .00001f), "Take animates outside its own Motion: " + b.path);
                    continue;
                }
                Require(b.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal) || b.propertyName.StartsWith("m_LocalRotation.", StringComparison.Ordinal) ||
                    b.propertyName.StartsWith("m_LocalScale.", StringComparison.Ordinal) || b.propertyName.StartsWith("localEulerAnglesRaw.", StringComparison.Ordinal), "Unexpected animated property.");
                var target = b; target.path = "Motion";
                AnimationUtility.SetEditorCurve(clip, target, new AnimationCurve(curve.keys) { preWrapMode = WrapMode.ClampForever, postWrapMode = WrapMode.ClampForever }); retained++;
            }
            Require(retained >= 3, "No independent Motion curves in imported take.");
            clip.EnsureQuaternionContinuity(); NonLoop(clip); return clip;
        }
        static AnimationClip Hold(AnimationClip source, float time, string name)
        {
            var clip = new AnimationClip { name = name, frameRate = source.frameRate, legacy = false };
            foreach (var b in AnimationUtility.GetCurveBindings(source))
                AnimationUtility.SetEditorCurve(clip, b, AnimationCurve.Constant(0, 1f / source.frameRate, AnimationUtility.GetEditorCurve(source, b).Evaluate(time)));
            clip.EnsureQuaternionContinuity(); NonLoop(clip); return clip;
        }
        static void NonLoop(AnimationClip clip)
        {
            clip.wrapMode = WrapMode.ClampForever;
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = false; settings.loopBlend = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }

        // Runs only on a temporary copy; always restores the full hierarchy pose.
        // Remove the constant imported rest basis for comparisons, never modify that basis.
        public static EndpointReport ValidateEndpoints(GameObject wrapper, Transform assetRoot, Part spec, AnimationClip open, AnimationClip close)
        {
            Require(wrapper != null && assetRoot != null && spec != null && open != null && close != null, "Missing endpoint validation inputs.");
            var motion = assetRoot.Find("Motion"); Require(motion != null, "Missing Motion.");
            var original = wrapper.GetComponentsInChildren<Transform>(true).Select(TransformPose.Read).ToArray();
            try
            {
                open.SampleAnimation(assetRoot.gameObject, 0);
                var restBasis = wrapper.transform.worldToLocalMatrix * motion.localToWorldMatrix;
                Require(Mathf.Abs(restBasis.determinant) > .000001f, "Singular imported rest basis.");
                var unrelated = wrapper.GetComponentsInChildren<Transform>(true).Where(t => t != motion).Select(TransformPose.Read).ToArray();
                var closedMatrix = PoseMatrix(spec.closedTransformUnity); var openMatrix = PoseMatrix(spec.openedTransformUnity);
                var firstBounds = TrueBounds(motion);
                Require(Vector3.Distance(firstBounds.min, spec.closedBoundsUnity.minimumUnity) < Tolerance && Vector3.Distance(firstBounds.max, spec.closedBoundsUnity.maximumUnity) < Tolerance,
                    "Actual closed vertices do not match final source bounds: " + spec.id);
                var tests = new[] { open, open, close, close };
                var times = new[] { 0f, open.length, 0f, close.length };
                var expected = new[] { closedMatrix, openMatrix, openMatrix, closedMatrix };
                for (int i = 0; i < tests.Length; i++)
                {
                    tests[i].SampleAnimation(assetRoot.gameObject, times[i]);
                    var logicalWorld = motion.localToWorldMatrix * restBasis.inverse;
                    Require(MatrixNear(logicalWorld, expected[i], Tolerance), "Imported world endpoint disagrees with final manifest (FBX basis retained): " + spec.id + " sample " + i);
                    Require(unrelated.All(p => p.Same()), "Animation modifies a sibling/ancestor transform: " + spec.id);
                }
                return new EndpointReport { id = spec.id, meshCount = spec.objects.Length, colliderCount = spec.objects.Count(o => o.collider == "mesh"),
                    closedPosition = spec.closedTransformUnity.positionUnity, openedPosition = spec.openedTransformUnity.positionUnity,
                    closedBoundsMin = firstBounds.min, closedBoundsMax = firstBounds.max,
                    rotationDegrees = Quaternion.Angle(spec.closedTransformUnity.rotationUnity, spec.openedTransformUnity.rotationUnity), durationSeconds = open.length,
                    sourceEndpointsValidated = true, unrelatedTransformsPreserved = true };
            }
            finally { foreach (var p in original) p.Restore(); }
        }

        static void ConfigurePart(Plan plan, AnimatorController controller, Shader shader)
        {
            var a = plan.assetRoot.gameObject.AddComponent<Animator>(); a.runtimeAnimatorController = controller; a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var prop = plan.motion.gameObject.AddComponent<LabInteractable>(); prop.kind = InteractionKind.Open;
            prop.ageMask = 4; prop.displayName = plan.spec.labelZh; prop.description = "按 E 打开或关闭" + plan.spec.labelZh + "。";
            prop.itemId = ""; prop.requiredItemId = ""; prop.stageLinks = Array.Empty<WorldLink>();
            string front = plan.spec.id + (plan.spec.kind == "rotation" ? "_Panel" : "_Front");
            var frontSpec = plan.spec.objects.Single(o => o.sourceName == front);
            prop.visual = plan.wrapper.transform.Find(frontSpec.exportPath).GetComponent<Renderer>();
            var furniture = plan.motion.gameObject.AddComponent<AnimatedRoomFurniture>(); furniture.animator = a; furniture.openParameter = Parameter;
            furniture.displayName = plan.spec.labelZh; furniture.interactionAgeMask = 4; furniture.doorRole = ChildhoodCabinetDoor.None;
            var highlight = plan.motion.gameObject.AddComponent<ChildhoodRoomHighlight>(); highlight.outlineShader = shader; highlight.widthPixels = 1.25f;
            // Contents remain visible and move with the drawer; they are not part of its outline.
            highlight.excludedRenderers = plan.spec.objects.Where(o => IsDrawerContent(plan.spec, o.sourceName))
                .Select(o => plan.wrapper.transform.Find(o.exportPath).GetComponent<Renderer>()).ToArray();
            highlight.includeAdultRoom = true;
            plan.closed.SampleAnimation(plan.assetRoot.gameObject, 0);
        }
        static bool IsDrawerContent(Part part, string name)
        {
            if (part.kind != "translation") return false;
            var suffix = name.Substring(part.id.Length);
            return new[] { "_ArchiveFolder_", "_ArchiveTag_", "_ClipBox", "_Notepad", "_Organizer", "_Pen_" }.Any(s => suffix.StartsWith(s, StringComparison.Ordinal));
        }
        static void BindPair(AnimatedRoomFurniture left, AnimatedRoomFurniture right, Transform cabinet)
        {
            left.pairedDoor = right; right.pairedDoor = left; left.cabinetRoot = right.cabinetRoot = cabinet;
            left.doorRole = ChildhoodCabinetDoor.WardrobeLeft; right.doorRole = ChildhoodCabinetDoor.WardrobeRight; Record(left); Record(right);
        }
        static void ValidateInstalledReferences(Transform root, GameSession session)
        {
            var all = root.GetComponentsInChildren<AnimatedRoomFurniture>(true);
            Require(all.Length == 4 && root.GetComponentsInChildren<LabInteractable>(true).Length == 4 && root.GetComponentsInChildren<Animator>(true).Length == 4 &&
                root.GetComponentsInChildren<Collider>(true).Length == 12, "Unexpected installed furniture/interaction/collider inventory.");
            var left = root.Find("Adult_ArchivePair/" + Ids[0] + "/AssetRoot/Motion").GetComponent<AnimatedRoomFurniture>();
            var right = root.Find("Adult_ArchivePair/" + Ids[1] + "/AssetRoot/Motion").GetComponent<AnimatedRoomFurniture>();
            Require(left.pairedDoor == right && right.pairedDoor == left && left.animator != right.animator && left.cabinetRoot == right.cabinetRoot && left.cabinetRoot == root.Find("Adult_ArchivePair"), "Pair references did not survive prefab assembly.");
            Require(all.All(f => f.GetComponent<LabInteractable>().session == session && f.GetComponent<ChildhoodRoomHighlight>().session == session && f.IsConfigured), "Missing scene-owned session/controller binding.");
            Require(all.Where(f => f != left && f != right).All(f => f.pairedDoor == null && f.cabinetRoot == null && f.doorRole == ChildhoodCabinetDoor.None), "A drawer was linked to another moving part.");
        }
        static AnimatorController BuildController(Plan plan, List<string> created)
        {
            string path = ControllerPath(plan.spec.id);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller != null)
            {
                // Retain the original controller/state/transition subassets and their file IDs.
                ValidateExistingController(controller, plan.spec.id);
                var states = controller.layers[0].stateMachine.states.ToDictionary(s => s.state.name, s => s.state);
                states["Closed"].motion = plan.closed; states["Opening"].motion = plan.open;
                states["OpenIdle"].motion = plan.opened; states["Closing"].motion = plan.close;
                foreach (var state in states.Values) { state.writeDefaultValues = false; EditorUtility.SetDirty(state); }
                EditorUtility.SetDirty(controller); AssetDatabase.SaveAssetIfDirty(controller); return controller;
            }
            controller = AnimatorController.CreateAnimatorControllerAtPath(path); created.Add(path);
            controller.AddParameter(Parameter, AnimatorControllerParameterType.Bool);
            var machine = controller.layers[0].stateMachine;
            var closed = machine.AddState("Closed"); closed.motion = plan.closed; closed.writeDefaultValues = false;
            var opening = machine.AddState("Opening"); opening.motion = plan.open; opening.writeDefaultValues = false;
            var opened = machine.AddState("OpenIdle"); opened.motion = plan.opened; opened.writeDefaultValues = false;
            var closing = machine.AddState("Closing"); closing.motion = plan.close; closing.writeDefaultValues = false;
            machine.defaultState = closed;
            Transition(closed, opening, false, true); Transition(opening, opened, true, null);
            Transition(opened, closing, false, false); Transition(closing, closed, true, null);
            EditorUtility.SetDirty(controller); AssetDatabase.SaveAssetIfDirty(controller); return controller;
        }
        static void Transition(AnimatorState from, AnimatorState to, bool atEnd, bool? value)
        {
            var t = from.AddTransition(to); t.hasExitTime = atEnd; t.exitTime = 1; t.hasFixedDuration = true; t.duration = 0; t.offset = 0;
            t.canTransitionToSelf = false; t.interruptionSource = TransitionInterruptionSource.None;
            if (value.HasValue) t.AddCondition(value.Value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, Parameter);
        }
        static Bounds TrueBounds(Transform root)
        {
            bool found = false; var bounds = new Bounds();
            foreach (var mesh in root.GetComponentsInChildren<MeshFilter>(true))
                foreach (var vertex in mesh.sharedMesh.vertices)
                { var world = mesh.transform.TransformPoint(vertex); if (!found) { bounds = new Bounds(world, Vector3.zero); found = true; } else bounds.Encapsulate(world); }
            Require(found, "No actual mesh vertices."); return bounds;
        }
        static bool ValidPose(Pose p)
        { return p != null && Finite(p.positionUnity) && Finite(p.scaleUnity) && p.scaleUnity.x > 0 && p.scaleUnity.y > 0 && p.scaleUnity.z > 0 &&
            Finite(p.rotationUnity.x) && Finite(p.rotationUnity.y) && Finite(p.rotationUnity.z) && Finite(p.rotationUnity.w) && Mathf.Abs(Quaternion.Dot(p.rotationUnity, p.rotationUnity) - 1) < .001f; }
        static bool Finite(float v) { return !float.IsNaN(v) && !float.IsInfinity(v); }
        static bool Finite(Vector3 v) { return Finite(v.x) && Finite(v.y) && Finite(v.z); }
        static bool Frames(int[] frames) { return frames != null && frames.SequenceEqual(new[] { 0, 15 }); }
        static bool SafeRelative(string p) { return !string.IsNullOrEmpty(p) && !Path.IsPathRooted(p) && !p.Contains("\\") && p.Split('/').All(s => s != "" && s != "." && s != ".."); }
        static bool MatrixNear(Matrix4x4 a, Matrix4x4 b, float epsilon)
        { for (int i = 0; i < 16; i++) if (!Finite(a[i]) || !Finite(b[i]) || Mathf.Abs(a[i] - b[i]) > epsilon) return false; return true; }
        static Matrix4x4 PoseMatrix(Pose p) { return Matrix4x4.TRS(p.positionUnity, p.rotationUnity, p.scaleUnity); }
        static void SetWorldPose(Transform t, Pose p) { t.SetPositionAndRotation(p.positionUnity, p.rotationUnity); t.localScale = p.scaleUnity; }
        static string PartPrefabPath(string id) { return Prefabs + "/PF_" + id + ".prefab"; }
        static string ControllerPath(string id) { return Generated + "/Controllers/" + id + ".controller"; }
        static string ClipPath(string id, string suffix) { return Generated + "/Animations/" + id + "_" + suffix + ".anim"; }
        static AnimationClip SaveClip(AnimationClip clip, string path, List<string> created)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(clip, existing); Object.DestroyImmediate(clip);
                EditorUtility.SetDirty(existing); AssetDatabase.SaveAssetIfDirty(existing); return existing;
            }
            AssetDatabase.CreateAsset(clip, path); created.Add(path); AssetDatabase.SaveAssetIfDirty(clip); return clip;
        }
        static OwnedBackup CaptureOwnedBackup(string[] requestedPaths)
        {
            var exact = Ids.SelectMany(id => new[] { PartPrefabPath(id), ControllerPath(id), ClipPath(id, "Open"), ClipPath(id, "Close"),
                ClipPath(id, "ClosedPose"), ClipPath(id, "OpenPose") }).Concat(new[] { AssemblyPath }).ToArray();
            Require(exact.Length == 25 && requestedPaths.Length == 25 && requestedPaths.Distinct().Count() == 25 &&
                exact.OrderBy(p => p).SequenceEqual(requestedPaths.OrderBy(p => p)), "Rebuild is restricted to the original 25 generated furniture assets.");
            Require(File.Exists(OwnershipManifest) && Hash(OwnershipManifest) == OwnershipManifestSha256,
                "The immutable revision-2 ownership manifest is missing or changed.");
            var manifest = JsonUtility.FromJson<OwnershipRecords>(File.ReadAllText(OwnershipManifest));
            Require(manifest != null && manifest.files != null && manifest.files.All(f => f != null && !string.IsNullOrEmpty(f.path)) &&
                manifest.files.Select(f => f.path).Distinct().Count() == manifest.files.Length, "Invalid ownership manifest.");
            var records = manifest.files.ToDictionary(f => f.path, f => f, StringComparer.Ordinal);
            var result = new OwnedBackup();
            foreach (string path in exact)
            {
                foreach (string file in new[] { path, path + ".meta" })
                {
                    OwnershipRecord record;
                    Require(records.TryGetValue(file, out record) && !string.IsNullOrEmpty(record.sha256) && File.Exists(file) &&
                        File.Exists(OwnershipFolder + "/" + file), "Owned asset or original backup missing: " + file);
                    Require(Hash(OwnershipFolder + "/" + file) == record.sha256 && Hash(file) == record.sha256,
                        "Existing asset has changed since the reviewed revision-2 backup; refusing overwrite: " + file);
                    result.files.Add(file, File.ReadAllBytes(file));
                }
                var meta = records[path + ".meta"];
                string guid = AssetDatabase.AssetPathToGUID(path);
                Require(!string.IsNullOrEmpty(meta.guid) && guid == meta.guid, "Owned asset GUID differs: " + path);
                Object loaded = AssetDatabase.LoadMainAssetAtPath(path);
                Require(path.EndsWith(".anim", StringComparison.Ordinal) ? loaded is AnimationClip :
                    path.EndsWith(".controller", StringComparison.Ordinal) ? loaded is AnimatorController : loaded is GameObject,
                    "Owned asset type differs: " + path);
                Require(AssetDatabase.LoadAllAssetsAtPath(path).Where(a => a != null).All(a => !EditorUtility.IsDirty(a)),
                    "Owned asset has unsaved in-memory edits; refusing rebuild: " + path);
                result.guids.Add(path, guid); result.metaHashes.Add(path + ".meta", meta.sha256);
                if (loaded is AnimatorController) ValidateExistingController((AnimatorController)loaded, Path.GetFileNameWithoutExtension(path));
            }
            // Updating prefab assets must not silently modify another live scene's instance.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var loadedScene = SceneManager.GetSceneAt(i);
                if (!loadedScene.isLoaded || EditorSceneManager.IsPreviewScene(loadedScene)) continue;
                foreach (var transform in loadedScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)))
                    Require(!exact.Contains(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(transform.gameObject)),
                        "A controlled furniture prefab is still instantiated in a live scene. Restore the original scene before rebuilding assets.");
            }
            return result;
        }
        static void ValidateFrozenInputs(Dictionary<string, Material> materials)
        {
            Require(File.Exists(ExportFreezePath) && Hash(ExportFreezePath) == ExportFreezeSha256,
                "Use the reviewed immutable revision-3 export freeze.");
            var freeze = JsonUtility.FromJson<FreezeRecord>(File.ReadAllText(ExportFreezePath));
            Require(freeze != null && freeze.revision == 3 && freeze.layoutRevision == "template-inherited-room" && freeze.fileCount == 11 &&
                freeze.files != null && freeze.files.Length == 11 && freeze.files.All(f => f != null && !string.IsNullOrEmpty(f.path) && !string.IsNullOrEmpty(f.sha256)) &&
                freeze.files.Select(f => f.path).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 11, "Invalid frozen export inventory.");
            string sourceFolder = Path.GetFullPath("ArtSource/SharedRoom/Adult/UnityExport").Replace('\\', '/');
            foreach (string relative in Ids.Select(id => "Models/" + id + ".fbx").Concat(new[] { "Furniture_Animations.json", "Materials.json" }))
            {
                string source = sourceFolder + "/" + relative;
                var matches = freeze.files.Where(f => string.Equals(f.path.Replace('\\', '/'), source, StringComparison.OrdinalIgnoreCase)).ToArray();
                string target = Art + "/" + relative;
                Require(matches.Length == 1 && File.Exists(source) && File.Exists(target) &&
                    string.Equals(Hash(source), matches[0].sha256, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(Hash(target), matches[0].sha256, StringComparison.OrdinalIgnoreCase),
                    "Furniture source/target is not the frozen revision-3 file: " + relative);
            }
            var names = JsonUtility.FromJson<MaterialNames>(File.ReadAllText(Art + "/Materials.json"));
            Require(names != null && names.materials != null && names.materials.Length == 57 && names.materials.All(m => m != null && !string.IsNullOrEmpty(m.name)) &&
                names.materials.Select(m => m.name).Distinct(StringComparer.Ordinal).Count() == 57 && materials.Count == 57 &&
                names.materials.Select(m => m.name).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(materials.Keys.OrderBy(n => n, StringComparer.Ordinal)),
                "Use all 57 exact frozen material names. Do not require an ADULT_ prefix or normalize template names.");
        }
        static void ValidateExistingController(AnimatorController controller, string id)
        {
            Require(controller != null && controller.layers.Length == 1 && controller.parameters.Length == 1 &&
                controller.parameters[0].name == Parameter && controller.parameters[0].type == AnimatorControllerParameterType.Bool && !controller.parameters[0].defaultBool,
                "Unexpected existing adult controller parameter/layer contract: " + id);
            var machine = controller.layers[0].stateMachine;
            var states = machine.states.Select(s => s.state).ToArray();
            Require(machine.stateMachines.Length == 0 && machine.anyStateTransitions.Length == 0 && machine.entryTransitions.Length == 0 && states.Length == 4 &&
                states.Select(s => s.name).OrderBy(n => n).SequenceEqual(new[] { "Closed", "Closing", "OpenIdle", "Opening" }) && machine.defaultState != null && machine.defaultState.name == "Closed",
                "Unexpected existing adult controller graph: " + id);
            string[] from = { "Closed", "Opening", "OpenIdle", "Closing" }, to = { "Opening", "OpenIdle", "Closing", "Closed" };
            string[] clips = { "ClosedPose", "Open", "OpenPose", "Close" };
            for (int i = 0; i < from.Length; i++)
            {
                var state = states.Single(s => s.name == from[i]);
                Require(state.transitions.Length == 1 && AssetDatabase.GetAssetPath(state.motion) == ClipPath(id, clips[i]), "Existing state/clip binding differs: " + id);
                var t = state.transitions[0]; bool terminal = i == 1 || i == 3;
                Require(t.destinationState != null && t.destinationState.name == to[i] && !t.isExit && t.hasExitTime == terminal &&
                    Mathf.Abs(t.exitTime - 1) < .00001f && t.hasFixedDuration && Mathf.Abs(t.duration) < .00001f && Mathf.Abs(t.offset) < .00001f &&
                    !t.canTransitionToSelf && t.interruptionSource == TransitionInterruptionSource.None && t.conditions.Length == (terminal ? 0 : 1),
                    "Existing transition behavior differs: " + id);
                if (!terminal) Require(t.conditions[0].parameter == Parameter && t.conditions[0].mode == (i == 0 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot),
                    "Existing transition condition differs: " + id);
            }
        }
        static void ValidateOwnedGuids(OwnedBackup backup)
        {
            Require(backup.guids.All(p => AssetDatabase.AssetPathToGUID(p.Key) == p.Value) && backup.metaHashes.All(p => File.Exists(p.Key) && Hash(p.Key) == p.Value),
                "An original furniture GUID or .meta changed during the controlled rebuild.");
        }
        static void RestoreOwnedBackup(OwnedBackup backup)
        {
            // Exact 50 files only. No directory removal, no source/model/material edits.
            AssetDatabase.StartAssetEditing();
            try { foreach (var file in backup.files) File.WriteAllBytes(file.Key, file.Value); }
            finally { AssetDatabase.StopAssetEditing(); }
            foreach (var path in backup.guids.Keys) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            Require(backup.files.All(p => File.ReadAllBytes(p.Key).SequenceEqual(p.Value)), "Owned furniture rollback did not restore the original bytes.");
            ValidateOwnedGuids(backup);
        }
        static Transform NewChild(string name, Transform parent) { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }
        static void Record(Object o) { EditorUtility.SetDirty(o); if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o); }
        static void Folder(string path) { if (AssetDatabase.IsValidFolder(path)) return; string parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path)); }
        static string Hash(string path) { using (var sha = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""); }
        static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    }
}
