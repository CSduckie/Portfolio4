using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Adult-only incremental integration. Does not open or save the active scene.
    // Draft remains outside Assets until the single Editor owner reviews/installs it.
    public static class AdultRoomModelIntegration
    {
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
        public const string Art = "Assets/_MirrorOfLife/Art/AdultRoom";
        public const string RoomRootName = "_AdultRoom_Model";
        public const string StaticPrefab = "Assets/_MirrorOfLife/Prefabs/Rooms/Adult/PF_AdultRoom_Static.prefab";
        const string PickupFolder = "Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals";
        const string UndoLabel = "Integrate adult room visuals";
        const string Receipt = "Documentation/Verification/AdultRoom_20261023/Prepared_AdultAssets.json";
        const string FreezePath = "Documentation/Verification/AdultTemplate_20261023/Export_Freeze.json";
        const string FreezeHash = "9F13776D95E408C09732EDDD7C12023CE9031BA32C434CA2E8B07B589285B9CC";
        const string OwnershipFolder = "Documentation/Verification/AdultRoom_20261023/Pending/Integration/Revision2AssetBackup";
        const string OwnershipHash = "88B403EDB1C2FF9F5FEFA7B697CBC4BBD63B607C155C411F148BE974006B60C5";
        static readonly string[] Ids = { "mouse", "work_documents", "suitcase" };
        static readonly string[] PickupPaths = { "AdultSupplies/MousePickup", "AdultSupplies/WorkDocuments", "StudentSupplies/SuitcasePickup" };
        static readonly string[] BookRoots = { "BookProjector_Climb", "BookProjector_Islands" };
        public static readonly string[] RetireSolidPaths = {
            "Wall_Back", "Wall_Left", "Wall_Right", "Wall_Front", "Desk_LinkedObjects", "Desk_State", "AgeAccent",
            "FloorGuide_0", "FloorGuide_1", "FloorGuide_2", "FloorGuide_3", "FloorGuide_4",
            "Dressing_Adult/MemoryBlock_0", "Dressing_Adult/MemoryBlock_1", "Dressing_Adult/MemoryBlock_2", "Dressing_Adult/MemoryBlock_3",
            "FloorMirror/MirrorFrame", "FloorMirror/Foot_Left", "FloorMirror/Foot_Right", "FloorMirror/BaseRail" };
        public static readonly string[] RetireRendererPaths = {
            "Floor", "AgeTitle", "DeskLabel", "StateLabel", "AdultSupplies/SuppliesHint",
            "BookProjector_Climb_Instruction", "BookProjector_Islands_Instruction", "FloorMirror/MirrorLabel" };

        [Serializable] public sealed class BoundsSpec { public Vector3 minimumUnity, maximumUnity, centerUnity, sizeUnity; }
        [Serializable] public sealed class ModelObject {
            public string sourceName, exportName, exportPath, type, collider;
            public bool defaultVisible;
            public BoundsSpec boundsUnity;
        }
        [Serializable] public sealed class PickupSpec {
            public string itemId, rootPath, model, sourceRoot;
            public Vector3 positionUnity, scaleUnity;
            public Quaternion rotationUnity;
            public BoundsSpec localBoundsUnity;
        }
        [Serializable] public sealed class Relocation {
            public string rootPath, support, rotationPolicy;
            public Vector3 oldPositionUnity, positionUnity;
            public bool updateHomePosition;
        }
        [Serializable] public sealed class Layout {
            public int schemaVersion, revision;
            public string targetScene, sourceBlend, unit, staticModel, materialsManifest, animationManifest, bookPolicy, optionalRoofSourceName, layoutRevision;
            public bool roofDefaultVisible;
            public string[] excludedExportPaths, previewOnlySourceNames;
            public ModelObject[] objects;
            public PickupSpec[] pickups;
            public Relocation[] relocations;
            public PlayerStart playerStartProposal;
            public Interior roomInteriorBoundsUnity;
            public TemplateInheritance templateInheritance;
            public MirrorSpec mirrorIntegration;
        }
        [Serializable] public sealed class PlayerStart { public string root, cameraPolicy; public Vector3 oldPositionUnity, positionUnity; }
        [Serializable] public sealed class Interior { public float xMin, xMax, zMin, zMax, floorY, ceilingY; }
        [Serializable] public sealed class TemplateInheritance { public int retainedRoomMeshes, exportedRoomMeshes; public bool mirrorSurfacePreviewOnly, preserveMeshUvModifiersMaterials; }
        [Serializable] public sealed class MirrorSpec { public string preserveRoot, replacementFrameSourceRoot; public Vector3 rootPositionUnity, rootScaleUnity, surfaceCenterUnity; public float width, height; public bool preserveFunctionalSurfaceAndReferences; public string[] disableOldVisualAndColliderNames; }
        [Serializable] sealed class MaterialEnvelope { public MaterialSpec[] materials; }
        [Serializable] sealed class MaterialSpec {
            public string name;
            public float[] baseColorLinear, baseColorSrgb, diffuseColorLinear, emissionColorLinear;
            public float emissionStrength, metallic, roughness, alpha = 1f, transmission;
            public string[] images;
        }
        [Serializable] sealed class AnimationEnvelope { public int schemaVersion, interactionAgeMask; public string initialState; public Part[] parts; }
        [Serializable] sealed class Part { public string id, model, openTake, closeTake, motionPath; }
        [Serializable] sealed class PreparationReceipt { public string deliveryFingerprint; public int materials, models, colliders; }
        [Serializable] sealed class Freeze { public int revision, fileCount; public string layoutRevision; public FreezeFile[] files; }
        [Serializable] sealed class FreezeFile { public string path, sha256; }
        [Serializable] sealed class Ownership { public OwnedFile[] files; }
        [Serializable] sealed class OwnedFile { public string path, sha256, guid; }
        sealed class RebuildBackup {
            public readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> guids = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> untouched = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly HashSet<string> newAssets = new HashSet<string>(StringComparer.Ordinal);
            public readonly List<string> reimport = new List<string>();
        }
        sealed class Delivery { public Layout layout; public MaterialEnvelope materials; public AnimationEnvelope animations; public string fingerprint; }
        sealed class Guard {
            public readonly Dictionary<Object, JObject> before = new Dictionary<Object, JObject>();
            public readonly Dictionary<Object, HashSet<string>> permitted = new Dictionary<Object, HashSet<string>>();
            public void Allow(Object value, params string[] fields) {
                Require(value != null, "Missing allow-listed object.");
                HashSet<string> set;
                if (!permitted.TryGetValue(value, out set)) { set = new HashSet<string>(); permitted.Add(value, set); }
                foreach (string field in fields) set.Add(field);
            }
            JObject Read(Object value) {
                JObject json = JObject.Parse(EditorJsonUtility.ToJson(value));
                HashSet<string> fields;
                if (permitted.TryGetValue(value, out fields)) {
                    // Unity 6 EditorJsonUtility uses a native type envelope (including
                    // MonoBehaviour for LabInteractable). Strip only direct approved
                    // fields inside that exact envelope, never recursively by name.
                    string envelope = value is MonoBehaviour ? "MonoBehaviour" : value.GetType().Name;
                    JObject body = json[envelope] as JObject ?? json;
                    foreach (string field in fields) body.Remove(field);
                }
                // Both snapshots always enter through JSON text, so Single/Double
                // JValue differences cannot create spurious float mismatches.
                return json;
            }
            public void Capture(Scene scene) {
                foreach (Transform t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))) {
                    before.Add(t.gameObject, Read(t.gameObject));
                    foreach (Component c in t.GetComponents<Component>()) { Require(c != null, "Existing missing script: " + t.name); before.Add(c, Read(c)); }
                }
            }
            public void Validate() {
                foreach (var pair in before) Require(pair.Key != null && JToken.DeepEquals(pair.Value, Read(pair.Key)),
                    "Unexpected existing serialized object change: " + (pair.Key != null ? pair.Key.name + "/" + pair.Key.GetType().Name : "deleted object"));
            }
        }

        // PREIMPORT: file/schema/live-scene checks only. Does not require imported FBX assets.
        public static string Preflight()
        {
            Scene scene = RequireCleanInitialScene();
            Delivery delivery = ReadDelivery();
            ValidateInitialScene(scene, delivery.layout);
            return "Adult pre-import checks passed. Files are delivered; no scene/importer/assets were changed. " +
                "Static colliders=" + delivery.layout.objects.Count(o => o.defaultVisible && o.collider != "none") +
                "; materials=" + delivery.materials.materials.Length + "; fingerprint=" + delivery.fingerprint;
        }

        // PREPARATION: one controlled rebuild from the immutable revision-2 asset baseline.
        // Existing GUIDs are retained; no directory cleanup or broad SaveAssets call.
        public static string PrepareAssets()
        {
            Scene scene = RequireCleanInitialScene();
            Delivery delivery = ReadDelivery();
            ValidateInitialScene(scene, delivery.layout);
            RebuildBackup backup = CaptureRebuildBackup(delivery);
            try {
                Dictionary<string, Material> materials = PrepareMaterials(delivery.materials.materials);
                PrepareModel(delivery.layout.staticModel, false, materials);
                foreach (PickupSpec pickup in delivery.layout.pickups) PrepareModel(pickup.model, false, materials);
                foreach (Part part in delivery.animations.parts) PrepareModel(part.model, true, materials);
                BuildStaticPrefab(delivery.layout, Room(scene).gameObject.layer);
                foreach (PickupSpec pickup in delivery.layout.pickups) BuildPickupPrefab(pickup, Room(scene).gameObject.layer);
                Require(ReadDelivery().fingerprint == delivery.fingerprint, "Delivery changed during asset preparation; do not integrate.");
                Require(!scene.isDirty, "Asset preparation unexpectedly dirtied the scene.");
                ValidateRebuildOwnership(backup);
                var receipt = new PreparationReceipt { deliveryFingerprint = delivery.fingerprint,
                    materials = materials.Count, models = 8, colliders = 90 };
                File.WriteAllText(Absolute(Receipt), JsonUtility.ToJson(receipt, true));
                return "Template revision 3 prepared: 57 dedicated materials (40 updated, 17 new), 8 FBX, 1 static prefab with 90 colliders, " +
                    "3 pure visual pickup prefabs. Original generated GUIDs and 10 unused older materials retained. Scene unchanged.";
            } catch { RestoreRebuildBackup(backup); throw; }
        }

        public static Dictionary<string, Material> LoadMaterials()
        {
            var specs = ReadJson<MaterialEnvelope>(Art + "/Materials.json").materials;
            Require(specs != null && specs.Length == 57, "Missing template adult materials manifest.");
            var result = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (var spec in specs) {
                var material = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Materials/" + spec.name + ".mat");
                Require(material != null && material.name == spec.name, "Missing prepared adult material: " + spec.name);
                result.Add(spec.name, material);
            }
            return result;
        }

        // POSTIMPORT: independently check generated artifacts without changing the scene.
        public static string ValidatePreparedAssets()
        {
            RequireIdle(); Delivery delivery = ReadDelivery();
            Require(File.Exists(Absolute(Receipt)), "Run PrepareAssets first.");
            Require(ReadJson<PreparationReceipt>(Receipt).deliveryFingerprint == delivery.fingerprint,
                "Prepared assets belong to a different delivery; prepare the fixed final export first.");
            var materials = LoadMaterials();
            foreach (string model in new[] { delivery.layout.staticModel }.Concat(delivery.layout.pickups.Select(p => p.model)).Concat(delivery.animations.parts.Select(p => p.model))) {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(model));
                Require(asset != null, "Missing imported model: " + model); ValidateRemap(asset, materials);
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StaticPrefab);
            Require(prefab != null && prefab.GetComponentsInChildren<Collider>(true).Length == 90,
                "Missing prepared static prefab or collider count mismatch.");
            foreach (PickupSpec pickup in delivery.layout.pickups) {
                var visual = AssetDatabase.LoadAssetAtPath<GameObject>(PickupPrefabPath(pickup.itemId));
                Require(visual != null, "Missing pickup prefab: " + pickup.itemId);
                ValidatePureVisual(visual);
                CheckBounds(GeometryBounds(visual.GetComponentsInChildren<MeshFilter>(true), visual.transform.worldToLocalMatrix),
                    pickup.localBoundsUnity, .003f, pickup.itemId);
            }
            return "Adult post-import checks passed; scene unchanged.";
        }

        // SCENE: first integration only, refuses dirty scenes and duplicate roots. Never saves.
        // Caller next invokes AdultRoomFurnitureIntegration.RebuildAndAttach(adultRoot, LoadMaterials()).
        public static string IntegrateStatic()
        {
            Scene scene = RequireCleanInitialScene(); Delivery delivery = ReadDelivery();
            ValidateInitialScene(scene, delivery.layout); ValidatePreparedAssets();
            Transform room = Room(scene); var materials = LoadMaterials();
            Guard guard = PrepareGuard(scene, room, delivery.layout);
            var mirror = room.Find("FloorMirror/Enter the mirror");
            Mesh[] bookMeshes = BookRoots.Select(p => room.Find(p + "/Book").GetComponent<MeshFilter>().sharedMesh).ToArray();
            Vector3[][] bookVertices = bookMeshes.Select(m => m.vertices).ToArray();
            int undoGroup;
            Undo.IncrementCurrentGroup(); undoGroup = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName(UndoLabel);
            try {
                var containerObject = new GameObject(RoomRootName);
                Undo.RegisterCreatedObjectUndo(containerObject, UndoLabel);
                SceneManager.MoveGameObjectToScene(containerObject, scene);
                Undo.SetTransformParent(containerObject.transform, room, UndoLabel);
                containerObject.layer = room.gameObject.layer;
                containerObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                containerObject.transform.localScale = Vector3.one;
                Transform art = containerObject.transform;
                Transform staticRoom = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(StaticPrefab), art, "StaticRoom");
                foreach (PickupSpec pickup in delivery.layout.pickups) ReplacePickup(room, pickup);
                foreach (Relocation move in delivery.layout.relocations.Where(r => r.updateHomePosition)) {
                    Transform target = FindRoomPath(room, move.rootPath); Record(target); target.position = move.positionUnity; Dirty(target);
                    var prop = target.GetComponent<LabInteractable>(); Record(prop); prop.homePosition = target.position; Dirty(prop);
                }
                Transform player = room.Find(delivery.layout.playerStartProposal.root);
                Record(player); player.position = delivery.layout.playerStartProposal.positionUnity; Dirty(player);
                for (int i = 0; i < BookRoots.Length; i++) {
                    Renderer renderer = room.Find(BookRoots[i] + "/Book").GetComponent<Renderer>();
                    Record(renderer); renderer.sharedMaterials = new[] { materials[i == 0 ? "ADULT_ProjectionBook_Climb" : "ADULT_ProjectionBook_Islands"] }; Dirty(renderer);
                }
                // The original Floor collision top is Y=0. New floor boards are visual-only.
                foreach (string path in RetireSolidPaths) {
                    Transform node = Required(room.Find(path), path); DisableRenderer(node);
                    Collider collider = Required(node.GetComponent<Collider>(), path + " collider"); Record(collider); collider.enabled = false; Dirty(collider);
                }
                foreach (string path in RetireRendererPaths) DisableRenderer(Required(room.Find(path), path));
                Physics.SyncTransforms();
                ValidateSceneResult(room, staticRoom, delivery.layout);
                for (int i = 0; i < BookRoots.Length; i++) {
                    var filter = room.Find(BookRoots[i] + "/Book").GetComponent<MeshFilter>();
                    Require(filter.sharedMesh == bookMeshes[i] && bookVertices[i].SequenceEqual(filter.sharedMesh.vertices), "Book vertices changed.");
                }
                Require(mirror == room.Find("FloorMirror/Enter the mirror"), "Mirror surface identity changed.");
                guard.Validate();
                Require(ReadDelivery().fingerprint == delivery.fingerprint, "Delivery changed during scene integration.");
                EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(undoGroup);
                return "Adult static integration completed without scene save. Original objects/components protected; " +
                    "3 pickup visuals replaced, 2 book materials changed, 5 original roots/home positions and player parent moved from revision 3 manifest, " +
                    "90 new static colliders, original Floor retained, 4 old mirror decorations retired. Furniture and Play acceptance remain separate.";
            }
            catch { Undo.RevertAllDownToGroup(undoGroup); throw; }
        }

        static Delivery ReadDelivery()
        {
            var layout = ReadJson<Layout>(Art + "/Room_Layout.json");
            Require(layout != null && layout.schemaVersion == 1 && layout.revision == 3 && layout.layoutRevision == "template-inherited-room" &&
                layout.targetScene == ScenePath && layout.unit == "meter" &&
                layout.staticModel == "Models/AdultRoom_Static.fbx" && layout.materialsManifest == "Materials.json" &&
                layout.animationManifest == "Furniture_Animations.json" && layout.bookPolicy == "material-only-preserve-original-mesh",
                "Unexpected adult delivery schema/paths/policy.");
            Require(layout.objects != null && layout.objects.Length == 936 && layout.objects.All(o => o != null) && layout.objects.Count(o => o.type == "MESH") == 910 &&
                layout.objects.Select(o => o.exportPath).Distinct().Count() == layout.objects.Length &&
                layout.objects.Select(o => o.sourceName).Distinct().Count() == layout.objects.Length,
                "Missing or duplicate static object paths.");
            Require(layout.excludedExportPaths != null && layout.previewOnlySourceNames != null, "Missing explicit preview exclusions.");
            foreach (var spec in layout.objects) {
                SafeRelative(spec.exportPath); Require(spec.type == "EMPTY" || spec.type == "MESH", "Unsupported static type.");
                Require(spec.collider == "none" || spec.collider == "mesh" || spec.collider == "box", "Unknown collider policy.");
                Require(!layout.previewOnlySourceNames.Contains(spec.sourceName), "Preview was baked into static model: " + spec.sourceName);
                if (spec.type == "MESH") Require(spec.boundsUnity != null, "Missing mesh bounds: " + spec.sourceName);
                else Require(spec.collider == "none", "Unexpected collider on an EMPTY.");
            }
            Require(layout.objects.Count(o => o.defaultVisible && o.collider != "none") == 90, "Expected 90 delivered static colliders.");
            ValidateTemplateContract(layout);
            Require(layout.roofDefaultVisible && layout.objects.Any(o => o.sourceName == layout.optionalRoofSourceName && o.defaultVisible && o.collider == "mesh"),
                "Delivered roof must be visible and solid.");
            Require(layout.pickups != null && layout.pickups.Length == 3 && Ids.All(id => layout.pickups.Count(p => p.itemId == id) == 1),
                "Expected exactly mouse, work_documents and suitcase visuals.");
            foreach (var pickup in layout.pickups) {
                int index = Array.IndexOf(Ids, pickup.itemId);
                Require(pickup.rootPath == "_Room3D/" + PickupPaths[index] && pickup.model == "Models/Pickup_" + pickup.itemId + ".fbx" &&
                    pickup.sourceRoot == "AssetRoot" && pickup.localBoundsUnity != null && Near(pickup.scaleUnity, Vector3.one) &&
                    Quaternion.Angle(pickup.rotationUnity, Quaternion.identity) < .001f, "Unexpected pickup root/transform: " + pickup.itemId);
            }
            string[] roots = PickupPaths.Concat(BookRoots).Select(p => "_Room3D/" + p).ToArray();
            Require(layout.relocations != null && layout.relocations.Length == 5 && roots.All(p => layout.relocations.Count(r => r.rootPath == p) == 1) &&
                layout.relocations.All(r => r.updateHomePosition), "Revision 3 requires five exact roots with all five home positions updated.");
            foreach (var relocation in layout.relocations) {
                Require(Finite(relocation.oldPositionUnity) && Finite(relocation.positionUnity), "Invalid relocation coordinates.");
                Require(relocation.rotationPolicy == "preserve-original-root-rotation-and-scale", "Preserve original functional root rotation/scale.");
                string expectedSupport = relocation.rootPath.EndsWith("/SuitcasePickup", StringComparison.Ordinal) ? "floor" :
                    relocation.rootPath.Contains("/BookProjector_") ? "reading_desk" : "work_desk";
                Require(relocation.support == expectedSupport, "Unexpected declared support: " + relocation.rootPath);
            }
            foreach (var pickup in layout.pickups) Require(Near(pickup.positionUnity,
                layout.relocations.Single(r => r.rootPath == pickup.rootPath).positionUnity), "Pickup and relocation manifest disagree.");
            JObject raw = JObject.Parse(File.ReadAllText(Absolute(Art + "/Room_Layout.json")));
            Require((string)raw["bookMaterials"]?["_Room3D/BookProjector_Climb/Book"] == "ADULT_ProjectionBook_Climb" &&
                (string)raw["bookMaterials"]?["_Room3D/BookProjector_Islands/Book"] == "ADULT_ProjectionBook_Islands", "Wrong book material mapping.");
            var materials = ReadJson<MaterialEnvelope>(Art + "/Materials.json");
            Require(materials.materials != null && materials.materials.Length == 57 &&
                materials.materials.Select(m => m.name).Distinct().Count() == 57, "Expected 57 unique adult material entries.");
            foreach (var material in materials.materials) {
                Require(!string.IsNullOrWhiteSpace(material.name) && material.name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
                    !material.name.Contains("/") && !material.name.Contains("\\"), "Unsafe material asset name.");
                Require(material.images == null || material.images.Length == 0, "Textured delivery needs a reviewed texture adapter.");
            }
            var animations = ReadJson<AnimationEnvelope>(Art + "/Furniture_Animations.json");
            Require(animations.schemaVersion == 1 && animations.interactionAgeMask == 4 && animations.initialState == "closed" &&
                animations.parts != null && animations.parts.Length == 4 && animations.parts.Select(p => p.model).Distinct().Count() == 4,
                "Expected four adult furniture FBX parts.");
            string[] files = new[] { Art + "/Room_Layout.json", Art + "/Materials.json", Art + "/Furniture_Animations.json" }
                .Concat(new[] { layout.staticModel }.Concat(layout.pickups.Select(p => p.model)).Concat(animations.parts.Select(p => p.model)).Select(ModelPath)).ToArray();
            foreach (string file in files) Require(File.Exists(Absolute(file)), "Missing delivery file: " + file);
            ValidateFrozenDelivery(files);
            string fingerprint = string.Join("\n", files.OrderBy(p => p, StringComparer.Ordinal).Select(p => p + ":" + Hash(Absolute(p))));
            return new Delivery { layout = layout, materials = materials, animations = animations, fingerprint = fingerprint };
        }

        static void ValidateInitialScene(Scene scene, Layout layout)
        {
            Transform room = Room(scene);
            Require(Identity(room) && room.Find(RoomRootName) == null, "Room must have identity transform and no existing adult model integration.");
            GameSession session = Unique<GameSession>(scene);
            Require((int)session.startingAge == 2 && session.room != null && session.room.transform.parent == room &&
                session.projection != null && session.transition != null && session.presentation != null, "Missing current Adult bindings.");
            Require(session.room.transform.name == layout.playerStartProposal.root && Near(session.room.transform.position,
                layout.playerStartProposal.oldPositionUnity), "Player is not at the original graybox start; never stack revisions.");
            Transform mirrorRoot = Required(room.Find("FloorMirror"), "FloorMirror");
            Transform mirror = Required(mirrorRoot.Find("Enter the mirror"), "live mirror surface");
            Require(Near(mirrorRoot.localPosition, new Vector3(0, 0, 8.4f)) && Near(mirrorRoot.localScale, new Vector3(1.4f, 1, 1)) &&
                Near(mirror.localPosition, new Vector3(0, 2, 0)) && Near(mirror.localScale, new Vector3(4.8f, 3.7f, .12f)) &&
                session.projection.mirrorSurface == mirror && session.transition.mirrorSurface == mirror &&
                session.presentation.mirrorSurfaceRenderer == mirror.GetComponent<Renderer>(), "Original mirror aperture/bindings changed.");
            foreach (Relocation move in layout.relocations) {
                Transform target = FindRoomPath(room, move.rootPath);
                Require(Near(target.position, move.oldPositionUnity) && Near(target.localScale, Vector3.one) &&
                    Quaternion.Angle(target.rotation, Quaternion.identity) < .001f && target.gameObject.activeInHierarchy,
                    "Unexpected pre-integration root pose: " + move.rootPath);
                Require(target.GetComponent<LabInteractable>() != null && target.GetComponent<LabInteractable>().session == session,
                    "Original interactable/session missing: " + move.rootPath);
            }
            for (int i = 0; i < Ids.Length; i++) {
                var target = Required(room.Find(PickupPaths[i]), PickupPaths[i]); var prop = target.GetComponent<LabInteractable>();
                Require(prop.kind == InteractionKind.Acquire && prop.itemId == Ids[i] && prop.ageMask == 4 &&
                    prop.requiredItemId == (Ids[i] == "work_documents" ? "suitcase" : "") && target.Find("AdultVisual") == null &&
                    room.GetComponentsInChildren<LabInteractable>(true).Count(p => p.itemId == Ids[i] && p.kind == InteractionKind.Acquire) == 1,
                    "Duplicate or changed pickup behavior: " + Ids[i]);
                Require(target.GetComponentsInChildren<Collider>(true).Length == 1 && target.GetComponent<BoxCollider>() != null, "Keep single root pickup BoxCollider.");
                foreach (var child in OldVisuals(target, Ids[i])) Require(child.GetComponents<Component>().All(c => c is Transform || c is MeshFilter || c is MeshRenderer),
                    "Legacy visual unexpectedly contains behavior: " + child.name);
            }
            var suitcase = room.Find(PickupPaths[2]).GetComponent<AdultSuitcasePickup>();
            Require(suitcase != null && suitcase.owner == session.adultSuitcase && suitcase.session == session, "Keep original suitcase owner/session.");
            for (int i = 0; i < BookRoots.Length; i++) {
                Transform root = Required(room.Find(BookRoots[i]), BookRoots[i]); Transform book = Required(root.Find("Book"), "Book");
                Require(root.GetComponent<BookProjectionSource>() != null && root.GetComponent<CarryableBlock>() != null &&
                    root.GetComponent<CarryableBlock>().blockId == (i == 0 ? "adult_book_climb" : "adult_book_islands") &&
                    root.GetComponentsInChildren<MeshFilter>(true).Length == 1 &&
                    Near(book.localPosition, new Vector3(i == 0 ? 0 : -.222f, 0, 0)) &&
                    Near(book.localScale, new Vector3(.525f, .084f, .385f)), "Keep original book geometry/offset: " + BookRoots[i]);
            }
            foreach (string path in RetireSolidPaths.Concat(RetireRendererPaths)) {
                Transform target = Required(room.Find(path), path);
                Require(target.GetComponent<Renderer>() != null && target.GetComponentsInChildren<MonoBehaviour>(true).Length == 0,
                    "Retirement target contains gameplay or lacks renderer: " + path);
            }
            Require(room.Find("Floor").GetComponent<BoxCollider>().enabled, "Original floor must remain enabled.");
        }

        static Dictionary<string, Material> PrepareMaterials(MaterialSpec[] specs)
        {
            Shader shader = Required(Shader.Find("Universal Render Pipeline/Lit"), "URP Lit"); EnsureFolder(Art + "/Materials");
            var result = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (MaterialSpec spec in specs) {
                string path = Art + "/Materials/" + spec.name + ".mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) { Require(!File.Exists(Absolute(path)), "Unexpected resource occupies " + path); material = new Material(shader) { name = spec.name }; AssetDatabase.CreateAsset(material, path); }
                material.shader = shader;
                Color color = spec.baseColorSrgb != null ? ColorOf(spec.baseColorSrgb) : ColorOf(spec.baseColorLinear ?? spec.diffuseColorLinear).gamma;
                bool transparent = spec.transmission > .5f || spec.alpha < .999f;
                color.a = spec.transmission > .5f ? Mathf.Clamp(1 - spec.transmission, .10f, .30f) : Mathf.Clamp01(spec.alpha);
                material.shaderKeywords = Array.Empty<string>(); bool matte = spec.metallic < .1f && !transparent;
                SetFloat(material, "_SpecularHighlights", matte ? 0 : 1); if (matte) material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                SetColor(material, "_BaseColor", color); SetColor(material, "_Color", color);
                Color emission = spec.emissionColorLinear != null && spec.emissionColorLinear.Length >= 3 ?
                    ColorOf(spec.emissionColorLinear) * Mathf.Max(0, spec.emissionStrength) : Color.black;
                emission.a = 1; SetColor(material, "_EmissionColor", emission);
                if (emission.r > 0 || emission.g > 0 || emission.b > 0) material.EnableKeyword("_EMISSION");
                SetFloat(material, "_Metallic", Mathf.Clamp01(spec.metallic)); SetFloat(material, "_Smoothness", 1 - Mathf.Clamp01(spec.roughness));
                SetFloat(material, "_Surface", transparent ? 1 : 0); SetFloat(material, "_Blend", 0); SetFloat(material, "_AlphaClip", 0);
                SetFloat(material, "_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
                SetFloat(material, "_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                SetFloat(material, "_SrcBlendAlpha", (float)BlendMode.One); SetFloat(material, "_DstBlendAlpha", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                SetFloat(material, "_ZWrite", transparent ? 0 : 1); SetFloat(material, "_Cull", (float)(transparent ? CullMode.Off : CullMode.Back));
                if (transparent) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque"); material.renderQueue = (int)(transparent ? RenderQueue.Transparent : RenderQueue.Geometry);
                material.SetShaderPassEnabled("ShadowCaster", !transparent); material.SetShaderPassEnabled("DepthOnly", !transparent); material.SetShaderPassEnabled("DepthNormals", !transparent);
                material.enableInstancing = true; material.doubleSidedGI = transparent; material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material); result.Add(spec.name, material);
            }
            return result;
        }

        static void PrepareModel(string relative, bool animated, Dictionary<string, Material> materials)
        {
            string path = ModelPath(relative); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = Required(AssetImporter.GetAtPath(path) as ModelImporter, path + " ModelImporter");
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.preserveHierarchy = true; importer.bakeAxisConversion = true; importer.isReadable = true; importer.optimizeGameObjects = false;
            importer.globalScale = 1; importer.useFileScale = true; importer.useFileUnits = true;
            importer.addCollider = false; importer.importCameras = false; importer.importLights = false;
            importer.importAnimation = animated; importer.animationType = animated ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            GameObject asset = Required(AssetDatabase.LoadAssetAtPath<GameObject>(path), "Imported model " + path);
            string[] names = asset.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name)
                .Concat(AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name)).Distinct().ToArray();
            foreach (string name in names) { Require(materials.ContainsKey(name), "Missing adult material metadata: " + name + " / " + relative); importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), materials[name]); }
            importer.SaveAndReimport(); asset = Required(AssetDatabase.LoadAssetAtPath<GameObject>(path), "Reimported model");
            Require(asset.GetComponentsInChildren<Collider>(true).Length == 0 && asset.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                asset.GetComponentsInChildren<MonoBehaviour>(true).Length == 0, "Unexpected physics/behaviors in FBX.");
            if (animated) Require(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Count(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)) >= 2,
                "Moving FBX did not preserve its open/close takes: " + relative);
            ValidateRemap(asset, materials);
        }

        static void BuildStaticPrefab(Layout layout, int layer)
        {
            EnsureFolder("Assets/_MirrorOfLife/Prefabs/Rooms/Adult"); Scene preview = EditorSceneManager.NewPreviewScene();
            try {
                var wrapper = new GameObject("AdultRoom_Static"); SceneManager.MoveGameObjectToScene(wrapper, preview);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(layout.staticModel)), wrapper.transform); model.name = "Model";
                foreach (Transform t in wrapper.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                var paths = new HashSet<string>(layout.objects.Select(o => o.exportPath));
                foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
                    Require(paths.Contains(AnimationUtility.CalculateTransformPath(filter.transform, model.transform)), "Undeclared exported mesh: " + filter.name);
                foreach (var spec in layout.objects) {
                    Transform node = Required(model.transform.Find(spec.exportPath), "Exact static export path " + spec.exportPath);
                    node.gameObject.SetActive(spec.defaultVisible && !layout.excludedExportPaths.Contains(spec.exportPath));
                    if (spec.type != "MESH") continue;
                    var filter = Required(node.GetComponent<MeshFilter>(), spec.exportPath + " mesh");
                    CheckBounds(GeometryBounds(new[] { filter }, wrapper.transform.worldToLocalMatrix), spec.boundsUnity, .004f, spec.sourceName);
                    if (!node.gameObject.activeInHierarchy || spec.collider == "none") continue;
                    if (spec.collider == "mesh") { var c = node.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = filter.sharedMesh; c.convex = false; }
                    else { var c = node.gameObject.AddComponent<BoxCollider>(); c.center = filter.sharedMesh.bounds.center; c.size = filter.sharedMesh.bounds.size; }
                }
                Require(wrapper.GetComponentsInChildren<Collider>(true).Length == 90, "Static collider count must be 90.");
                Require(wrapper.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 && wrapper.GetComponentsInChildren<Rigidbody>(true).Length == 0,
                    "Static prefab contains gameplay/rigidbody.");
                Require(PrefabUtility.SaveAsPrefabAsset(wrapper, StaticPrefab) != null, "Could not save adult static prefab.");
            } finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        static void BuildPickupPrefab(PickupSpec spec, int layer)
        {
            EnsureFolder(PickupFolder); Scene preview = EditorSceneManager.NewPreviewScene();
            try {
                var wrapper = new GameObject("AdultVisual_" + spec.itemId); SceneManager.MoveGameObjectToScene(wrapper, preview);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(spec.model)), wrapper.transform); model.name = "Model";
                Require(model.transform.Find(spec.sourceRoot) != null, "Missing pickup sourceRoot.");
                foreach (Transform t in wrapper.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                ValidatePureVisual(wrapper); CheckBounds(GeometryBounds(wrapper.GetComponentsInChildren<MeshFilter>(true), wrapper.transform.worldToLocalMatrix), spec.localBoundsUnity, .003f, spec.itemId);
                Require(PrefabUtility.SaveAsPrefabAsset(wrapper, PickupPrefabPath(spec.itemId)) != null, "Could not save pickup visual prefab.");
            } finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        static void ReplacePickup(Transform room, PickupSpec spec)
        {
            Transform root = FindRoomPath(room, spec.rootPath); var prop = root.GetComponent<LabInteractable>();
            foreach (Transform old in OldVisuals(root, spec.itemId)) {
                var filter = Required(old.GetComponent<MeshFilter>(), old.name + " mesh"); Record(filter); filter.sharedMesh = null; Dirty(filter);
                var renderer = Required(old.GetComponent<Renderer>(), old.name + " renderer"); Record(renderer); renderer.sharedMaterials = Array.Empty<Material>(); renderer.enabled = false; Dirty(renderer);
            }
            Transform visual = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PickupPrefabPath(spec.itemId)), root, "AdultVisual");
            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true); Require(renderers.Length > 0, "Missing visual renderers.");
            Record(prop); prop.visual = renderers.OrderByDescending(r => r.bounds.size.sqrMagnitude).First(); Dirty(prop);
        }
        static Guard PrepareGuard(Scene scene, Transform room, Layout layout)
        {
            var guard = new Guard(); guard.Allow(room, "m_Children");
            guard.Allow(room.Find(layout.playerStartProposal.root), "m_LocalPosition");
            foreach (var move in layout.relocations.Where(r => r.updateHomePosition)) {
                Transform root = FindRoomPath(room, move.rootPath); guard.Allow(root, "m_LocalPosition"); guard.Allow(root.GetComponent<LabInteractable>(), "homePosition");
            }
            foreach (var pickup in layout.pickups) {
                Transform root = FindRoomPath(room, pickup.rootPath); guard.Allow(root, "m_Children"); guard.Allow(root.GetComponent<LabInteractable>(), "visual");
                foreach (var old in OldVisuals(root, pickup.itemId)) { guard.Allow(old.GetComponent<MeshFilter>(), "m_Mesh"); guard.Allow(old.GetComponent<Renderer>(), "m_Materials", "m_Enabled"); }
            }
            foreach (string path in RetireSolidPaths) { guard.Allow(room.Find(path).GetComponent<Collider>(), "m_Enabled"); guard.Allow(room.Find(path).GetComponent<Renderer>(), "m_Enabled"); }
            foreach (string path in RetireRendererPaths) guard.Allow(room.Find(path).GetComponent<Renderer>(), "m_Enabled");
            foreach (string path in BookRoots) guard.Allow(room.Find(path + "/Book").GetComponent<Renderer>(), "m_Materials");
            guard.Capture(scene); return guard;
        }
        static void ValidateSceneResult(Transform room, Transform staticRoom, Layout layout)
        {
            Require(staticRoom.GetComponentsInChildren<Collider>(true).Length == 90, "Static collision count changed.");
            var floor = room.Find("Floor").GetComponent<BoxCollider>(); Require(floor.enabled && Mathf.Abs(floor.bounds.max.y) < .002f, "Original floor collider must retain top Y=0.");
            foreach (var move in layout.relocations) {
                Transform target = FindRoomPath(room, move.rootPath); Require(Near(target.position, move.positionUnity), "Relocation failed: " + move.rootPath);
                if (move.updateHomePosition) Require(Near(target.GetComponent<LabInteractable>().homePosition, move.positionUnity), "Home position mismatch.");
            }
            foreach (var pickup in layout.pickups) {
                Transform root = FindRoomPath(room, pickup.rootPath); Transform visual = Required(root.Find("AdultVisual"), "AdultVisual");
                ValidatePureVisual(visual.gameObject); Require(root.GetComponentsInChildren<Collider>(true).Length == 1, "Pickup acquired child collider.");
                Require(root.GetComponent<LabInteractable>().visual.transform.IsChildOf(visual), "Visual binding escaped original root.");
            }
            foreach (string path in RetireSolidPaths) Require(!room.Find(path).GetComponent<Collider>().enabled && !room.Find(path).GetComponent<Renderer>().enabled, "Legacy solid remains: " + path);
            foreach (string path in RetireRendererPaths) Require(!room.Find(path).GetComponent<Renderer>().enabled, "Legacy renderer remains: " + path);
            ValidateSpawn(room, staticRoom, layout);
            // Query only the new static colliders; unchanged prop colliders can legitimately sit above their desks.
            foreach (var move in layout.relocations.Where(r => r.updateHomePosition)) {
                Transform target = FindRoomPath(room, move.rootPath); Vector3 probe = target.position + Vector3.up * .2f;
                if (move.support == "floor") {
                    RaycastHit floorHit;
                    Require(floor.Raycast(new Ray(probe, Vector3.down), out floorHit, 1f) && Mathf.Abs(floorHit.point.y) < .002f,
                        "Moved suitcase must remain over the original floor collider.");
                    PickupSpec pickup = layout.pickups.Single(p => p.rootPath == move.rootPath);
                    float visualBottom = target.TransformPoint(pickup.localBoundsUnity.minimumUnity).y;
                    Require(Mathf.Abs(visualBottom - floorHit.point.y) < .003f, "Moved suitcase visual is not grounded.");
                    continue;
                }
                RaycastHit[] hits = Physics.RaycastAll(probe, Vector3.down, 1.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Where(h => h.transform.IsChildOf(staticRoom)).OrderBy(h => h.distance).ToArray();
                Require(hits.Length > 0 && hits[0].point.y < target.position.y && target.position.y - hits[0].point.y < .15f,
                    "New furniture does not support original moved item: " + move.rootPath);
            }
        }

        static void ValidateTemplateContract(Layout layout)
        {
            var inherited = layout.templateInheritance;
            Require(inherited != null && inherited.retainedRoomMeshes == 94 && inherited.exportedRoomMeshes == 93 &&
                inherited.mirrorSurfacePreviewOnly && inherited.preserveMeshUvModifiersMaterials,
                "Template mesh/UV/modifier/material preservation contract is missing.");
            var spawn = layout.playerStartProposal;
            Require(spawn != null && spawn.root == "Explorer_Room" && Near(spawn.oldPositionUnity, new Vector3(0, .05f, -2.25f)) &&
                Near(spawn.positionUnity, new Vector3(0, .05f, 1)), "Unexpected reviewed template player start.");
            var bounds = layout.roomInteriorBoundsUnity;
            Require(bounds != null && Mathf.Abs(bounds.floorY) < .00001f && Mathf.Abs(bounds.xMin + 6.56625f) < .0001f &&
                Mathf.Abs(bounds.xMax - 5.66625f) < .0001f && Mathf.Abs(bounds.zMin + 1.172f) < .0001f &&
                Mathf.Abs(bounds.zMax - 8.6455f) < .0001f, "Unscaled template room bounds changed.");
            var mirror = layout.mirrorIntegration;
            string[] decorative = { "MirrorFrame", "Foot_Left", "Foot_Right", "BaseRail" };
            Require(mirror != null && mirror.preserveRoot == "_Room3D/FloorMirror" && mirror.preserveFunctionalSurfaceAndReferences &&
                Near(mirror.rootPositionUnity, new Vector3(0, 0, 8.4f)) && Near(mirror.rootScaleUnity, new Vector3(1.4f, 1, 1)) &&
                Near(mirror.surfaceCenterUnity, new Vector3(0, 2, 8.4f)) && Mathf.Abs(mirror.width - 6.72f) < .0001f && Mathf.Abs(mirror.height - 3.7f) < .0001f &&
                mirror.disableOldVisualAndColliderNames != null && mirror.disableOldVisualAndColliderNames.Length == 4 &&
                decorative.All(n => mirror.disableOldVisualAndColliderNames.Contains(n)) && mirror.replacementFrameSourceRoot == "Mirror_WallMount",
                "Template must replace only the four old mirror decorations.");
            foreach (string name in new[] { "Floor_OakPlanks", "Floor_Substrate", "Floor_Fascia" }) {
                var floor = layout.objects.Single(o => o.sourceName == name);
                Require(floor.collider == "none" && floor.defaultVisible, "Keep original Floor collider; template floor is visual-only.");
            }
            Require(Mathf.Abs(layout.objects.Single(o => o.sourceName == "Floor_OakPlanks").boundsUnity.maximumUnity.y) < .0001f &&
                Mathf.Abs(layout.objects.Single(o => o.sourceName == "Bed_Main").boundsUnity.sizeUnity.z - 3.7f) < .001f &&
                !layout.objects.Any(o => o.sourceName == "Mirror_Surface" || o.sourceName == "Presentation_Ground"),
                "Finished floor, retained 3.7m bed or preview exclusion changed.");
        }

        static void ValidateFrozenDelivery(string[] expectedAssets)
        {
            Require(File.Exists(Absolute(FreezePath)) && Hash(Absolute(FreezePath)) == FreezeHash, "Frozen revision-3 export receipt changed.");
            var frozen = ReadJson<Freeze>(FreezePath);
            Require(frozen.revision == 3 && frozen.layoutRevision == "template-inherited-room" && frozen.fileCount == 11 &&
                frozen.files != null && frozen.files.Length == 11, "Unexpected frozen delivery receipt.");
            string source = Path.GetFullPath(Absolute("ArtSource/SharedRoom/Adult/UnityExport")) + Path.DirectorySeparatorChar;
            var targets = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in frozen.files) {
                string original = Path.GetFullPath(file.path);
                Require(original.StartsWith(source, StringComparison.OrdinalIgnoreCase), "Frozen source escaped its export folder.");
                string relative = original.Substring(source.Length).Replace('\\', '/'); SafeRelative(relative);
                string target = Art + "/" + relative;
                Require(expectedAssets.Contains(target) && targets.Add(target) && File.Exists(original) && File.Exists(Absolute(target)) &&
                    Hash(original).Equals(file.sha256, StringComparison.OrdinalIgnoreCase) &&
                    Hash(Absolute(target)).Equals(file.sha256, StringComparison.OrdinalIgnoreCase), "Missing/mixed frozen delivery bytes: " + target);
            }
            Require(targets.Count == expectedAssets.Length && targets.Count == 11, "Frozen file list does not match actual imported delivery.");
        }

        static RebuildBackup CaptureRebuildBackup(Delivery delivery)
        {
            string manifestPath = OwnershipFolder + "/Backup_Manifest.json";
            Require(File.Exists(Absolute(manifestPath)) && Hash(Absolute(manifestPath)) == OwnershipHash, "Immutable revision-2 ownership manifest changed.");
            var records = ReadJson<Ownership>(manifestPath).files.ToDictionary(f => f.path, f => f, StringComparer.Ordinal);
            string[] generated = delivery.materials.materials.Select(m => Art + "/Materials/" + m.name + ".mat")
                .Concat(new[] { StaticPrefab }).Concat(Ids.Select(PickupPrefabPath)).ToArray();
            Require(generated.Length == 61 && generated.Distinct().Count() == 61, "Expected 57 materials and 4 static/pickup prefabs.");
            var result = new RebuildBackup();
            foreach (string path in generated) {
                OwnedFile old;
                if (records.TryGetValue(path, out old)) {
                    foreach (string file in new[] { path, path + ".meta" }) {
                        OwnedFile expected; Require(records.TryGetValue(file, out expected) && File.Exists(Absolute(file)) &&
                            File.Exists(Absolute(OwnershipFolder + "/" + file)) && Hash(Absolute(file)) == expected.sha256 &&
                            Hash(Absolute(OwnershipFolder + "/" + file)) == expected.sha256,
                            "Controlled generated asset changed since revision-2 backup: " + file);
                        result.files.Add(file, File.ReadAllBytes(Absolute(file)));
                    }
                    string guid = AssetDatabase.AssetPathToGUID(path);
                    Require(guid == records[path + ".meta"].guid, "Controlled generated GUID changed: " + path);
                    Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                    Require(path.EndsWith(".mat", StringComparison.Ordinal) ? asset is Material : asset is GameObject,
                        "Controlled generated resource type changed: " + path);
                    Require(AssetDatabase.LoadAllAssetsAtPath(path).Where(o => o != null).All(o => !EditorUtility.IsDirty(o)),
                        "Controlled resource has unsaved in-memory edits: " + path);
                    result.guids.Add(path, guid); result.reimport.Add(path);
                } else {
                    Require(path.StartsWith(Art + "/Materials/", StringComparison.Ordinal) && !File.Exists(Absolute(path)) &&
                        !File.Exists(Absolute(path + ".meta")) && AssetDatabase.LoadMainAssetAtPath(path) == null,
                        "New template material path is already occupied or unowned: " + path);
                    result.newAssets.Add(path);
                }
            }
            Require(result.guids.Count == 44 && result.newAssets.Count == 17, "Expected 40 existing materials, 4 prefabs, and 17 new template materials.");
            string[] models = new[] { delivery.layout.staticModel }.Concat(delivery.layout.pickups.Select(p => p.model))
                .Concat(delivery.animations.parts.Select(p => p.model)).Select(ModelPath).ToArray();
            foreach (string model in models) {
                OwnedFile oldMeta;
                Require(records.TryGetValue(model + ".meta", out oldMeta) && File.Exists(Absolute(model + ".meta")) &&
                    AssetDatabase.AssetPathToGUID(model) == oldMeta.guid, "Controlled model GUID was lost: " + model);
                Require(AssetDatabase.LoadAllAssetsAtPath(model).Where(o => o != null).All(o => !EditorUtility.IsDirty(o)),
                    "Model has unsaved imported edits: " + model);
                // Auto-import may have updated importer serialization after root's
                // frozen-file copy; capture that exact current state, retain its GUID.
                result.files.Add(model + ".meta", File.ReadAllBytes(Absolute(model + ".meta")));
                result.guids.Add(model, oldMeta.guid); result.reimport.Add(model);
            }
            var excluded = new HashSet<string>(result.files.Keys, StringComparer.Ordinal);
            foreach (string model in models) excluded.Add(model);
            foreach (string json in new[] { "Room_Layout.json", "Materials.json", "Furniture_Animations.json" }) {
                excluded.Add(Art + "/" + json); excluded.Add(Art + "/" + json + ".meta");
            }
            excluded.Add(Receipt);
            // Includes ten unused old materials and all 25 furniture outputs; this
            // tool must not modify the separate furniture agent's rebuild baseline.
            foreach (var record in records.Values.Where(r => !excluded.Contains(r.path))) {
                Require(File.Exists(Absolute(record.path)) && Hash(Absolute(record.path)) == record.sha256,
                    "Untargeted owned asset changed before static preparation: " + record.path);
                result.untouched.Add(record.path, record.sha256);
            }
            for (int i = 0; i < SceneManager.sceneCount; i++) {
                Scene scene = SceneManager.GetSceneAt(i); if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
                foreach (Transform t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)))
                    Require(!generated.Contains(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)),
                        "Restore graybox scene before rebuilding existing generated prefabs.");
            }
            return result;
        }
        static void ValidateRebuildOwnership(RebuildBackup backup)
        {
            Require(backup.guids.All(p => AssetDatabase.AssetPathToGUID(p.Key) == p.Value), "Rebuild changed an existing asset GUID.");
            Require(backup.files.Where(p => p.Key.EndsWith(".meta", StringComparison.Ordinal) && !p.Key.Contains("/Models/"))
                .All(p => File.ReadAllBytes(Absolute(p.Key)).SequenceEqual(p.Value)), "Rebuild changed generated asset metadata.");
            Require(backup.untouched.All(p => File.Exists(Absolute(p.Key)) && Hash(Absolute(p.Key)) == p.Value),
                "Static preparation modified an untargeted owned asset.");
        }
        static void RestoreRebuildBackup(RebuildBackup backup)
        {
            // Only the exact seventeen paths proved absent at entry may be removed.
            foreach (string path in backup.newAssets)
                if (AssetDatabase.LoadMainAssetAtPath(path) != null || File.Exists(Absolute(path))) AssetDatabase.DeleteAsset(path);
            AssetDatabase.StartAssetEditing();
            try { foreach (var pair in backup.files) File.WriteAllBytes(Absolute(pair.Key), pair.Value); }
            finally { AssetDatabase.StopAssetEditing(); }
            foreach (string path in backup.reimport) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            Require(backup.files.All(p => File.ReadAllBytes(Absolute(p.Key)).SequenceEqual(p.Value)), "Controlled rollback did not restore original bytes.");
            ValidateRebuildOwnership(backup);
        }

        static void ValidateSpawn(Transform room, Transform staticRoom, Layout layout)
        {
            Transform player = Required(room.Find(layout.playerStartProposal.root), "original room player");
            var controller = Required(player.GetComponent<CharacterController>(), "original CharacterController");
            Require(Near(player.position, layout.playerStartProposal.positionUnity) && Near(player.lossyScale, Vector3.one), "Reviewed spawn translation failed.");
            var limits = layout.roomInteriorBoundsUnity;
            Require(player.position.x - controller.radius > limits.xMin && player.position.x + controller.radius < limits.xMax &&
                player.position.z - controller.radius > limits.zMin && player.position.z + controller.radius < limits.zMax,
                "Player capsule lies outside the template interior.");
            Vector3 center = player.TransformPoint(controller.center);
            float halfSegment = Mathf.Max(0, controller.height * .5f - controller.radius);
            Collider[] overlaps = Physics.OverlapCapsule(center - player.up * halfSegment, center + player.up * halfSegment,
                controller.radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Require(overlaps.All(c => c == controller || c.transform == player || c.transform.IsChildOf(player)),
                "Reviewed spawn capsule intersects room collision: " + string.Join(", ", overlaps.Where(c => c != controller).Select(c => c.name)));
            RaycastHit ground;
            Require(room.Find("Floor").GetComponent<BoxCollider>().Raycast(new Ray(player.position + Vector3.up * .2f, Vector3.down), out ground, 1f) &&
                Mathf.Abs(ground.point.y) < .002f, "Spawn is not above the preserved original floor.");
            Transform surface = room.Find("FloorMirror/Enter the mirror");
            RaycastHit[] mirrorHits = Physics.RaycastAll(surface.position + Vector3.back * .5f, Vector3.forward, 1f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
            Require(mirrorHits.Length > 0 && mirrorHits[0].transform == surface, "New wall-mounted frame obstructs the original mirror center.");
        }

        static IEnumerable<Transform> OldVisuals(Transform root, string id) { return (id == "suitcase" ? new[] { "Shell", "Handle" } : new[] { "Body" }).Select(p => Required(root.Find(p), root.name + "/" + p)); }
        static void DisableRenderer(Transform node) { var renderer = Required(node.GetComponent<Renderer>(), node.name + " renderer"); Record(renderer); renderer.enabled = false; Dirty(renderer); }
        static void ValidatePureVisual(GameObject value) { Require(value.GetComponentsInChildren<Component>(true).All(c => c != null && (c is Transform || c is MeshFilter || c is MeshRenderer)), "Visual-only pickup contains unexpected components."); }
        static void ValidateRemap(GameObject asset, Dictionary<string, Material> materials) { foreach (var renderer in asset.GetComponentsInChildren<Renderer>(true)) foreach (var material in renderer.sharedMaterials) Require(material != null && materials.ContainsKey(material.name) && materials[material.name] == material, "Adult material remap failed: " + renderer.name); }
        static Bounds GeometryBounds(IEnumerable<MeshFilter> filters, Matrix4x4 toTarget) {
            bool first = true; var bounds = new Bounds();
            foreach (var filter in filters) { Require(filter != null && filter.sharedMesh != null && filter.sharedMesh.isReadable, "Readable mesh required."); Matrix4x4 matrix = toTarget * filter.transform.localToWorldMatrix;
                foreach (var vertex in filter.sharedMesh.vertices) { Vector3 point = matrix.MultiplyPoint3x4(vertex); if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point); } }
            Require(!first, "Empty geometry."); return bounds;
        }
        static void CheckBounds(Bounds actual, BoundsSpec expected, float epsilon, string name) { Require(expected != null && Vector3.Distance(actual.min, expected.minimumUnity) <= epsilon && Vector3.Distance(actual.max, expected.maximumUnity) <= epsilon, "Geometry/axis mismatch: " + name + " actual=" + actual); }
        static Scene RequireCleanInitialScene() { RequireIdle(); Scene scene = SceneManager.GetActiveScene(); Require(scene.IsValid() && scene.isLoaded && scene.path == ScenePath && SceneManager.sceneCount == 1, "Open formal Level03 alone; never switch scenes automatically."); Require(!scene.isDirty, "Existing unsaved changes must be reviewed/saved before this first integration."); Require(Room(scene).Find(RoomRootName) == null, "Adult integration already exists; use incremental edits, not this first-install method."); return scene; }
        static void RequireIdle() { Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating, "Use settled Edit Mode after imports/compile."); }
        static Transform Room(Scene scene) { return scene.GetRootGameObjects().Single(g => g.name == "_Room3D").transform; }
        static Transform FindRoomPath(Transform room, string path) { Require(path != null && path.StartsWith("_Room3D/", StringComparison.Ordinal), "Unexpected room path."); return Required(room.Find(path.Substring(8)), path); }
        static T Unique<T>(Scene scene) where T : Component { return scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).Single(); }
        static T Required<T>(T value, string name) where T : Object { Require(value != null, "Missing " + name); return value; }
        static bool Identity(Transform t) { return Near(t.position, Vector3.zero) && Near(t.lossyScale, Vector3.one) && Quaternion.Angle(t.rotation, Quaternion.identity) < .001f; }
        static bool Near(Vector3 a, Vector3 b) { return Vector3.Distance(a, b) < .0001f; }
        static bool Finite(Vector3 p) { return !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) && !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z); }
        static Transform Instantiate(GameObject prefab, Transform parent, string name) { Require(prefab != null, "Missing prepared prefab."); var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent); Undo.RegisterCreatedObjectUndo(go, UndoLabel); go.name = name; go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); go.transform.localScale = Vector3.one; Dirty(go); Dirty(go.transform); return go.transform; }
        static void Record(Object value) { Undo.RecordObject(value, UndoLabel); }
        static void Dirty(Object value) { EditorUtility.SetDirty(value); if (PrefabUtility.IsPartOfPrefabInstance(value)) PrefabUtility.RecordPrefabInstancePropertyModifications(value); }
        static void EnsureFolder(string path) { if (AssetDatabase.IsValidFolder(path)) return; string parent = Path.GetDirectoryName(path).Replace('\\', '/'); EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path)); }
        static T ReadJson<T>(string path) { Require(File.Exists(Absolute(path)), "Missing " + path); return JsonUtility.FromJson<T>(File.ReadAllText(Absolute(path))); }
        static string ModelPath(string relative) { SafeRelative(relative); Require(relative.StartsWith("Models/", StringComparison.Ordinal) && relative.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase), "Model must stay in adult Models."); return Art + "/" + relative; }
        static void SafeRelative(string path) { Require(!string.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path) && !path.Contains("\\") && path.Split('/').All(p => p.Length > 0 && p != "." && p != ".."), "Unsafe relative path."); }
        static string PickupPrefabPath(string id) { Require(Ids.Contains(id), "Unknown pickup ID."); return PickupFolder + "/PF_AdultVisual_" + id + ".prefab"; }
        static Color ColorOf(float[] color) { Require(color != null && color.Length >= 3, "Missing material color."); return new Color(color[0], color[1], color[2], color.Length > 3 ? color[3] : 1); }
        static void SetFloat(Material m, string key, float value) { if (m.HasProperty(key)) m.SetFloat(key, value); }
        static void SetColor(Material m, string key, Color value) { if (m.HasProperty(key)) m.SetColor(key, value); }
        static string Absolute(string path) { return Path.Combine(Directory.GetParent(Application.dataPath).FullName, path); }
        static string Hash(string path) { using (var sha = SHA256.Create()) using (var file = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
