using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    /// <summary>Installs only the reviewed supply-cabinet drawer and binds the existing unique lighter.</summary>
    public static class StudentSupplyCabinetDrawerIntegration
    {
        const string Art = "Assets/_MirrorOfLife/Art/StudentRoom";
        public const string ManifestPath = Art + "/SupplyCabinet_Drawer.json";
        public const string ModelPath = Art + "/Models/Drawer_GameCabinet_Left.fbx";
        public const string PrefabPath = StudentComputerDrawerIntegration.PrefabFolder + "/PF_Student_Drawer_GameCabinet_Left.prefab";
        const string StaticPrefab = "Assets/_MirrorOfLife/Prefabs/Rooms/Student/PF_StudentRoom_Static.prefab";
        const string Id = "Drawer_GameCabinet_Left";
        const string Container = "AnimatedSupplyCabinet";
        const string OldDrawer = "AssetRoot/Child_GameCabinet_Root.001/Child_GameCabinet_Drawer_00.001";
        const string OldTray = "AssetRoot/StudentV2_CabinetContents.001/StudentV2_LighterTray.001";
        const string AnchorPath = "AssetRoot/Motion/PickupAnchor_Lighter";
        const string UndoLabel = "Install supply-cabinet lighter drawer";
        static readonly Vector3 ClosedPosition = new Vector3(-4.445534229f, .341479957f, -3.681225538f);
        static readonly Vector3 AnchorClosedPosition = new Vector3(-4.409999847f, .389511973f, -3.681225538f);
        static readonly Quaternion AnchorClosedRotation = new Quaternion(0, -.70710675f, 0, .70710681f);

        [Serializable] public sealed class Manifest
        {
            public int schemaVersion;
            public StudentComputerDrawerIntegration.DrawerSpec[] drawers;
            public AnchorSpec pickupAnchor;
            public string[] removedStaticExportPaths;
        }
        [Serializable] public sealed class AnchorSpec
        {
            public string exportPath;
            public Vector3 closedPositionUnity;
            public Quaternion closedRotationUnity = Quaternion.identity;
        }
        // The final source stores these extra fields on its one drawer. Keep the old helper's sealed DrawerSpec intact.
        [Serializable] sealed class ManifestExtras { public DrawerExtras[] drawers; }
        [Serializable] sealed class DrawerExtras
        {
            public AnchorSpec pickupAnchor;
            public string[] removedStaticExportPaths;
        }

        static Manifest ReadManifest(string json)
        {
            var manifest = JsonUtility.FromJson<Manifest>(json);
            var extras = JsonUtility.FromJson<ManifestExtras>(json);
            if (manifest != null && extras != null && extras.drawers != null && extras.drawers.Length == 1 && extras.drawers[0] != null)
            {
                // Nested fields are authoritative; top-level fields remain a compatibility fallback for reviewed early drafts.
                if (extras.drawers[0].pickupAnchor != null) manifest.pickupAnchor = extras.drawers[0].pickupAnchor;
                if (extras.drawers[0].removedStaticExportPaths != null) manifest.removedStaticExportPaths = extras.drawers[0].removedStaticExportPaths;
            }
            return manifest;
        }

        // This reuses the already-reviewed private import/clip/prefab builders; it never calls their whole-room entry point.
        static object Helper(string name, params object[] arguments)
        {
            var matches = typeof(StudentComputerDrawerIntegration).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                .Where(m => m.Name == name && m.GetParameters().Length == arguments.Length).ToArray();
            Require(matches.Length == 1, "Existing drawer helper signature changed; review before installing: " + name);
            try { return matches[0].Invoke(null, arguments); }
            catch (TargetInvocationException ex) { throw new InvalidOperationException("Drawer helper " + name + " failed.", ex.InnerException ?? ex); }
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static void RequireHash(string path, string expected)
        {
            Require(!string.IsNullOrEmpty(expected) && expected.Length == 64 && File.Exists(path), "Provide the final reviewed SHA256 and file: " + path);
            string actual;
            using (var algorithm = System.Security.Cryptography.SHA256.Create())
                actual = BitConverter.ToString(algorithm.ComputeHash(File.ReadAllBytes(path))).Replace("-", "");
            Require(string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase), "Reviewed file changed: " + path);
        }
        static string Snapshot(Transform root) { return (string)Helper("Snapshot", root); }
        static void Record(Object value)
        { EditorUtility.SetDirty(value); if (PrefabUtility.IsPartOfPrefabInstance(value)) PrefabUtility.RecordPrefabInstancePropertyModifications(value); }

        public static string Integrate(string reviewedManifestSha256, string reviewedModelSha256, bool resumeGeneratedAssets = false)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating,
                "Use idle Edit Mode after the reviewed static FBX and scripts finish importing.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.path == StudentRoomModelIntegration.ScenePath && !scene.isDirty, "Requires saved formal Level02. Never switches or saves scenes.");
            RequireHash(ManifestPath, reviewedManifestSha256); RequireHash(ModelPath, reviewedModelSha256);
            var manifest = ReadManifest(File.ReadAllText(ManifestPath));
            ValidateManifest(manifest);
            // BuildPrefab accepts meshes only. Retain the empty anchor in the FBX hierarchy, but not in its mesh declarations.
            // This is an in-memory adapter; the source manifest, FBX and all their reviewed SHA values remain unchanged.
            var spec = JsonUtility.FromJson<StudentComputerDrawerIntegration.DrawerSpec>(JsonUtility.ToJson(manifest.drawers[0]));
            spec.objects = spec.objects.Where(o => o.exportPath != AnchorPath).ToArray();
            spec.displayName = "储物柜左侧抽屉";
            Require(spec.objects.Length == 7 && spec.objects.Count(o => o.collider == "mesh") == 6,
                "Expected seven mesh declarations, retaining all six original panel/handle colliders.");
            var room = scene.GetRootGameObjects().Single(r => r.name == "_Room3D").transform;
            var art = room.Find(StudentRoomModelIntegration.RoomRootName);
            var session = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameSession>(true)).Single();
            Require(art != null && art.Find(Container) == null, "Supply drawer already exists in the scene. Never overwrite or duplicate it.");
            ValidateGeneratedAssetsForResume(resumeGeneratedAssets);
            var lighter = room.GetComponentsInChildren<LabInteractable>(true).Single(p => p.kind == InteractionKind.Acquire && p.itemId == "lighter");
            var lighterCollider = lighter.GetComponent<BoxCollider>();
            var originalParent = lighter.transform.parent;
            Require(lighter.session == session && lighter.ageMask == 2 && lighterCollider != null && lighter.GetComponent<DrawerContainedPickup>() == null &&
                originalParent == room.Find("StudentSupplies") && lighter.GetComponentsInChildren<Collider>(true).Length == 1 &&
                Vector3.Distance(lighter.transform.localScale, Vector3.one) < .0001f, "Expected the original, unique, unmodified lighter pickup.");
            int originalId = lighter.GetInstanceID(), colliderId = lighterCollider.GetInstanceID();
            string colliderBefore = EditorJsonUtility.ToJson(lighterCollider);
            var lighterVisual = lighter.transform.Find("StudentVisual");
            Require(lighterVisual != null, "Existing lighter visual is missing.");
            // The visual's parent/world pose changes deliberately; local geometry, renderer configuration and collider dimensions must not.
            var visualComponents = lighterVisual.GetComponentsInChildren<Component>(true).Where(c => c != null).ToArray();
            var visualBefore = visualComponents.ToDictionary(c => c, c => EditorJsonUtility.ToJson(c));
            var protectedRoots = room.GetComponentsInChildren<LabInteractable>(true)
                .Where(p => p.kind == InteractionKind.Acquire && p.itemId != "lighter").Select(p => p.transform)
                .Concat(new[] { art.Find("AnimatedDrawers"), session.room.transform, session.transition.mirrorSurface.parent,
                    scene.GetRootGameObjects().Single(r => r.name == "_MirrorWorld").transform }).ToArray();
            Require(protectedRoots.All(t => t != null), "Missing protected scene bindings.");
            var before = protectedRoots.Select(Snapshot).ToArray();
            string cameraBefore = (string)Helper("CameraSnapshot", scene);
            string sessionBefore = EditorJsonUtility.ToJson(session);
            var materials = (Dictionary<string, Material>)Helper("ExistingMaterials");
            var materialBefore = materials.Values.Distinct().ToDictionary(m => m, m => EditorJsonUtility.ToJson(m));

            // Static reimport must remove the source meshes first. Never mask them by disabling the entire cabinet.
            var staticModel = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/Models/StudentRoom_Static.fbx");
            Require(staticModel != null && staticModel.transform.Find(OldDrawer) == null && staticModel.transform.Find(OldTray) == null,
                "Reviewed static FBX still contains the old left drawer/tray. Import the reviewed source export first.");
            CleanExactStaticRemnants();
            Helper("EnsureFolder", StudentComputerDrawerIntegration.Package + "/Animations");
            Helper("EnsureFolder", StudentComputerDrawerIntegration.Package + "/Controllers");
            Helper("EnsureFolder", StudentComputerDrawerIntegration.PrefabFolder);
            Helper("PrepareModel", ModelPath, materials);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var importedMotion = model.transform.Find(spec.motionPath);
            var importedAnchor = model.transform.Find(AnchorPath);
            Require(importedMotion != null && importedAnchor != null && importedAnchor.parent == importedMotion &&
                importedAnchor.childCount == 0 && importedAnchor.GetComponents<Component>().Length == 1,
                "Imported drawer/anchor hierarchy is missing or the declared EMPTY anchor contains extra components/children.");
            var takes = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
            var open = (AnimationClip)Helper("Extract", Helper("FindTake", takes, spec.openTake), spec, "Open");
            var close = (AnimationClip)Helper("Extract", Helper("FindTake", takes, spec.closeTake), spec, "Close");
            Helper("ValidateEndpoints", open, close, spec, importedMotion.parent);
            var closed = (AnimationClip)Helper("Pose", open, 0f, Id + "_Closed");
            var opened = (AnimationClip)Helper("Pose", open, open.length, Id + "_Opened");
            var controller = Helper("BuildController", Id, open, close, closed, opened);
            object[] buildArguments = { spec, ModelPath, controller, closed, room.gameObject.layer, null };
            var prefab = (GameObject)Helper("BuildPrefab", buildArguments);
            Require(prefab != null && AssetDatabase.GetAssetPath(prefab) == PrefabPath, "Unexpected supply drawer prefab output.");
            Quaternion anchorImportedRotation;
            bool anchorBasisCompensated = NormalizeEmptyAnchorBasis(manifest.pickupAnchor, out anchorImportedRotation);
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

            Undo.IncrementCurrentGroup(); int undoGroup = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName(UndoLabel);
            try
            {
                var container = new GameObject(Container); Undo.RegisterCreatedObjectUndo(container, UndoLabel);
                container.transform.SetParent(art, false);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, container.transform);
                Undo.RegisterCreatedObjectUndo(instance, UndoLabel); instance.name = Id;
                instance.transform.localPosition = spec.positionUnity;
                instance.transform.localRotation = spec.rotationUnity;
                instance.transform.localScale = spec.scaleUnity;
                var motion = instance.transform.Find(spec.motionPath);
                var anchor = instance.transform.Find(AnchorPath);
                var furniture = motion.GetComponent<AnimatedRoomFurniture>();
                var drawerProp = motion.GetComponent<LabInteractable>();
                Require(anchor != null && Vector3.Distance(anchor.position, manifest.pickupAnchor.closedPositionUnity) < .0001f &&
                    Quaternion.Angle(anchor.rotation, manifest.pickupAnchor.closedRotationUnity) < .01f &&
                    Vector3.Distance(anchor.lossyScale, Vector3.one) < .0001f, "Imported anchor pose does not match the reviewed closed lighter pose.");
                int boundsVertexCount;
                var bounds = WorldMeshBounds(motion, out boundsVertexCount);
                Require(Vector3.Distance(bounds.min, spec.closedBoundsUnity.minimumUnity) < .0005f &&
                    Vector3.Distance(bounds.max, spec.closedBoundsUnity.maximumUnity) < .0005f,
                    "Installed closed drawer geometry differs from the reviewed source bounds.");
                Undo.RecordObject(drawerProp, UndoLabel); drawerProp.session = session;
                drawerProp.homePosition = motion.position; drawerProp.placedPosition = motion.position; Record(drawerProp); Record(instance.transform);
                Require(furniture.IsConfigured && furniture.interactionAgeMask == 2 && drawerProp.ageMask == 2 && furniture.pairedDoor == null,
                    "Expected independent Student E drawer interaction.");
                Undo.SetTransformParent(lighter.transform, anchor, UndoLabel);
                Undo.RecordObject(lighter.transform, UndoLabel); lighter.transform.localPosition = Vector3.zero;
                lighter.transform.localRotation = Quaternion.identity; lighter.transform.localScale = Vector3.one;
                Undo.RecordObject(lighter, UndoLabel); lighter.homePosition = anchor.position;
                var gate = Undo.AddComponent<DrawerContainedPickup>(lighter.gameObject);
                gate.drawer = furniture; gate.pickupAnchor = anchor; gate.collectedParent = originalParent;
                gate.storedLocalScale = Vector3.one; gate.openIdleStateName = "OpenIdle";
                Record(lighter.transform); Record(lighter); Record(gate);
                // Keep the serialized collider shape/enabled flag unchanged. Runtime Refresh + gate owns its accessibility.
                Require(gate.IsConfigured && gate.IsStored && !gate.IsDrawerAccessible, "Fresh drawer should be closed and pickup gated.");
                Require(lighter.GetInstanceID() == originalId && lighter.GetComponent<BoxCollider>().GetInstanceID() == colliderId &&
                    colliderBefore == EditorJsonUtility.ToJson(lighterCollider) && visualBefore.All(p => p.Value == EditorJsonUtility.ToJson(p.Key)),
                    "Original lighter identity, collider or local visual configuration changed.");
                Require(room.GetComponentsInChildren<LabInteractable>(true).Count(p => p.kind == InteractionKind.Acquire && p.itemId == "lighter") == 1,
                    "Duplicate lighter pickup detected.");
                for (int i = 0; i < protectedRoots.Length; i++) Require(before[i] == Snapshot(protectedRoots[i]), "Protected scene subtree changed: " + protectedRoots[i].name);
                Require(cameraBefore == (string)Helper("CameraSnapshot", scene) && sessionBefore == EditorJsonUtility.ToJson(session), "Camera/session changed.");
                Require(materialBefore.All(p => p.Value == EditorJsonUtility.ToJson(p.Key)), "An existing material changed.");
                AssertStaticClear(art.Find("StaticRoom"));
                EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(undoGroup);
                return JsonUtility.ToJson(new InstallReport { success = true, sceneSaved = false, drawer = Id, prefab = PrefabPath,
                    lighterInstanceId = originalId, lighterColliderInstanceId = colliderId, anchorClosedWorld = anchor.position,
                    takeNames = new[] { spec.openTake, spec.closeTake }, openOffset = spec.travelUnity, durationSeconds = spec.durationSeconds,
                    drawerMeshes = motion.GetComponentsInChildren<MeshFilter>(true).Length - lighter.GetComponentsInChildren<MeshFilter>(true).Length,
                    drawerPanelColliders = motion.GetComponentsInChildren<Collider>(true).Count(c => !c.transform.IsChildOf(lighter.transform)),
                    sourceObjectDeclarations = manifest.drawers[0].objects.Length, boundsVertexCount = boundsVertexCount,
                    boundsMinimumWorld = bounds.min, boundsMaximumWorld = bounds.max,
                    resumedGeneratedAssets = resumeGeneratedAssets, anchorBasisCompensated = anchorBasisCompensated,
                    anchorImportedRotation = anchorImportedRotation, anchorFinalRotation = anchor.rotation,
                    boundsPolicy = "Actual MeshFilter vertices transformed to world space; no Renderer.bounds union.",
                    manifestAdapterPolicy = "Exclude only the EMPTY pickup anchor from the mesh builder; retain its Transform and all six declared panel/handle colliders. Source files unchanged.",
                    anchorBasisPolicy = "Only the empty prefab anchor may remove the observed post-multiplied FBX Rx90 basis; position, scale, all meshes and source files remain unchanged.",
                    staticLeftDrawerRemoved = true, computerDrawersUnchanged = true }, true);
            }
            catch { Undo.RevertAllDownToGroup(undoGroup); throw; }
        }

        static void ValidateGeneratedAssetsForResume(bool resume)
        {
            var paths = new[] { PrefabPath, StudentComputerDrawerIntegration.Package + "/Controllers/" + Id + ".controller" }
                .Concat(new[] { "Open", "Close", "Closed", "Opened" }.Select(s => StudentComputerDrawerIntegration.Package + "/Animations/" + Id + "_" + s + ".anim")).ToArray();
            var assets = paths.Select(AssetDatabase.LoadMainAssetAtPath).ToArray();
            if (assets.All(a => a == null))
            {
                Require(paths.All(p => !File.Exists(p)), "Unimported generated files exist; finish importing before installation.");
                return;
            }
            Require(resume && assets.All(a => a != null), "Existing partial output requires explicit resumeGeneratedAssets=true and the complete reviewed six-asset set.");
            var prefab = assets[0] as GameObject;
            var controller = assets[1] as UnityEditor.Animations.AnimatorController;
            Require(prefab != null && prefab.name == Path.GetFileNameWithoutExtension(PrefabPath) && prefab.transform.Find(AnchorPath) != null &&
                prefab.GetComponentsInChildren<MeshFilter>(true).Length == 7 &&
                prefab.GetComponentsInChildren<MeshFilter>(true).All(f => f.sharedMesh != null && AssetDatabase.GetAssetPath(f.sharedMesh) == ModelPath) &&
                prefab.GetComponentsInChildren<DrawerContainedPickup>(true).Length == 0 &&
                controller != null && controller.layers.Length == 1,
                "Existing outputs are not the unbound drawer assets from this installation attempt.");
            for (int i = 2; i < assets.Length; i++)
            {
                var clip = assets[i] as AnimationClip;
                Require(clip != null && clip.name == Path.GetFileNameWithoutExtension(paths[i]) && AnimationUtility.GetAnimationEvents(clip).Length == 0 &&
                    AnimationUtility.GetCurveBindings(clip).All(b => b.type == typeof(Transform) && b.path == "Motion"),
                    "Unexpected generated clip contents; inspect before resuming: " + paths[i]);
            }
        }

        static bool NormalizeEmptyAnchorBasis(AnchorSpec spec, out Quaternion importedRotation)
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Require(root.transform.position.sqrMagnitude < .00000001f && Quaternion.Angle(root.transform.rotation, Quaternion.identity) < .001f &&
                    Vector3.Distance(root.transform.lossyScale, Vector3.one) < .0001f, "Generated drawer wrapper must remain identity for anchor basis normalization.");
                var anchor = root.transform.Find(AnchorPath);
                Require(anchor != null && anchor.childCount == 0 && anchor.GetComponents<Component>().Length == 1,
                    "Basis normalization is restricted to the EMPTY pickup anchor without children.");
                importedRotation = anchor.rotation;
                if (Quaternion.Angle(importedRotation, spec.closedRotationUnity) < .01f) return false;
                Require(Quaternion.Angle(importedRotation, spec.closedRotationUnity * Quaternion.Euler(90f, 0f, 0f)) < .01f,
                    "Unexpected FBX anchor basis; only the observed extra post-multiplied Rx90 may be normalized.");
                var position = anchor.position; var scale = anchor.localScale;
                anchor.rotation = spec.closedRotationUnity;
                Record(anchor);
                Require(Vector3.Distance(anchor.position, position) < .000001f && Vector3.Distance(anchor.localScale, scale) < .000001f &&
                    Quaternion.Angle(anchor.rotation, spec.closedRotationUnity) < .01f, "Anchor normalization changed more than the reviewed rotation.");
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return true;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void ValidateManifest(Manifest manifest)
        {
            Require(manifest != null && manifest.schemaVersion == 1 && manifest.drawers != null && manifest.drawers.Length == 1, "Expected a single reviewed supply drawer manifest.");
            var spec = manifest.drawers[0];
            Require(spec != null && spec.id == Id && spec.model == "Models/" + Id + ".fbx" && spec.motionPath == "AssetRoot/Motion" &&
                Vector3.Distance(spec.positionUnity, ClosedPosition) < .0001f && Quaternion.Angle(spec.rotationUnity, Quaternion.identity) < .001f &&
                Vector3.Distance(spec.scaleUnity, Vector3.one) < .0001f && Vector3.Distance(spec.travelUnity, Vector3.right * .32f) < .0001f &&
                Mathf.Abs(spec.durationSeconds - .625f) < .0001f, "Supply drawer identity/pose/travel/timing changed; review its source contract.");
            Require(spec.openTake == "StudentSupply_Drawer_Left_Open" && spec.closeTake == "StudentSupply_Drawer_Left_Close", "Expected the two confirmed source takes.");
            Require(spec.closedBoundsUnity != null && spec.objects != null && spec.objects.Length == 8 &&
                spec.objects.All(o => o != null && !string.IsNullOrEmpty(o.sourceName) && !string.IsNullOrEmpty(o.exportName) &&
                    o.exportPath == "AssetRoot/Motion/" + o.exportName && !o.exportName.Contains("/") && !o.exportName.Contains("\\") &&
                    (o.collider == "mesh" || o.collider == "none")) && spec.objects.Select(o => o.exportPath).Distinct().Count() == spec.objects.Length,
                "Expected eight unique panel/handle/tray/empty-anchor declarations under Motion.");
            var panels = new[] { "Child_GameCabinet_DrawerFront_00", "Child_GameCabinet_DrawerBack_00", "Child_GameCabinet_DrawerBase_00",
                "Child_GameCabinet_DrawerSide_00_-1", "Child_GameCabinet_DrawerSide_00_1", "Child_GameCabinet_DrawerPull_00" };
            Require(spec.objects.Count(o => o.collider == "mesh") == 6 && panels.All(n => spec.objects.Count(o => o.sourceName == n && o.exportName == n + ".001" && o.collider == "mesh") == 1) &&
                spec.objects.Count(o => o.sourceName == "StudentV2_LighterTray" && o.exportName == "StudentV2_LighterTray.001" && o.collider == "none") == 1 &&
                spec.objects.Count(o => o.sourceName == "StudentV9_PickupAnchor_Lighter" && o.exportPath == AnchorPath && o.collider == "none") == 1,
                "Keep the five original box panels plus handle collisions, a decorative tray and one EMPTY anchor; lighter must remain separate.");
            Require(manifest.pickupAnchor != null && manifest.pickupAnchor.exportPath == AnchorPath &&
                Vector3.Distance(manifest.pickupAnchor.closedPositionUnity, AnchorClosedPosition) < .0001f &&
                Quaternion.Angle(manifest.pickupAnchor.closedRotationUnity, AnchorClosedRotation) < .01f, "Unexpected lighter anchor contract.");
            Require(manifest.removedStaticExportPaths != null && manifest.removedStaticExportPaths.Contains(OldDrawer) && manifest.removedStaticExportPaths.Contains(OldTray) &&
                manifest.removedStaticExportPaths.All(p => p == OldDrawer || p.StartsWith(OldDrawer + "/", StringComparison.Ordinal) || p == OldTray),
                "Only the old left drawer branch and old upper-shelf tray may leave StaticRoom.");
        }
        static Bounds WorldMeshBounds(Transform root, out int vertexCount)
        {
            vertexCount = 0;
            var bounds = new Bounds();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                Require(mesh != null && mesh.isReadable, "Reviewed drawer mesh must be readable for exact vertex bounds: " + filter.name);
                var matrix = filter.transform.localToWorldMatrix;
                foreach (var vertex in mesh.vertices)
                {
                    var point = matrix.MultiplyPoint3x4(vertex);
                    if (vertexCount++ == 0) bounds = new Bounds(point, Vector3.zero);
                    else bounds.Encapsulate(point);
                }
            }
            Require(vertexCount > 0, "Drawer has no mesh vertices.");
            return bounds;
        }
        static void CleanExactStaticRemnants()
        {
            var root = PrefabUtility.LoadPrefabContents(StaticPrefab);
            try
            {
                bool changed = false;
                foreach (string path in new[] { "Model/" + OldDrawer, "Model/" + OldTray })
                {
                    var stale = root.transform.Find(path);
                    if (stale == null) continue;
                    Object.DestroyImmediate(stale.gameObject); changed = true;
                }
                AssertStaticClear(root.transform);
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, StaticPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        static void AssertStaticClear(Transform root)
        {
            Require(root != null && root.Find("Model/" + OldDrawer) == null && root.Find("Model/" + OldTray) == null, "Old static drawer/tray remains.");
            foreach (var collider in root.GetComponentsInChildren<Collider>(true))
            {
                Require(!collider.name.StartsWith("Child_GameCabinet_Drawer", StringComparison.Ordinal) || !collider.name.Contains("_00"), "Old left drawer collider remains: " + collider.name);
                var mesh = collider as MeshCollider;
                Require(mesh == null || mesh.sharedMesh != null, "Null-mesh static collider after reimport; inspect its prefab override: " + collider.name);
            }
            var cabinet = root.Find("Model/AssetRoot/Child_GameCabinet_Root.001");
            var body = cabinet != null ? cabinet.Find("Child_GameCabinet_Body.001") : null;
            var shelf = cabinet != null ? cabinet.Find("Child_GameCabinet_MidShelf.001") : null;
            var right = cabinet != null ? cabinet.Find("Child_GameCabinet_Drawer_01.001") : null;
            Require(body != null && body.GetComponent<Collider>() != null && body.GetComponent<Collider>().enabled &&
                shelf != null && shelf.GetComponent<Collider>() != null && shelf.GetComponent<Collider>().enabled &&
                right != null && right.GetComponentsInChildren<Collider>(true).Count(c => c.enabled) == 6,
                "Keep cabinet body, shelf and the original right drawer collisions intact.");
        }
        [Serializable] sealed class InstallReport
        {
            public bool success, sceneSaved, staticLeftDrawerRemoved, computerDrawersUnchanged, resumedGeneratedAssets, anchorBasisCompensated;
            public string drawer, prefab, boundsPolicy, manifestAdapterPolicy, anchorBasisPolicy;
            public string[] takeNames;
            public int lighterInstanceId, lighterColliderInstanceId, drawerMeshes, drawerPanelColliders, sourceObjectDeclarations, boundsVertexCount;
            public Vector3 anchorClosedWorld, openOffset, boundsMinimumWorld, boundsMaximumWorld;
            public Quaternion anchorImportedRotation, anchorFinalRotation;
            public float durationSeconds;
        }
    }
}
