using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Install/run only through the Editor owner. This operation never saves a scene.
    // The FBX is the CLOSED, UPRIGHT export. flatRotation belongs to the runtime
    // pickup root, not to its 3D visual child; applying both would rotate twice.
    public static class AdultSuitcaseConnectedIntegration
    {
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
        public const string ModelPath = "Assets/_MirrorOfLife/Art/AdultRoom/Models/SuitcaseConnected/Pickup_suitcase.fbx";
        public const string Materials3D = "Assets/_MirrorOfLife/Art/AdultRoom/Materials";
        public const string Materials2D = "Assets/_MirrorOfLife/Art/AdultRoom/SuitcasePacking/Materials2D";
        public const string Prefabs = "Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals/SuitcaseConnected";
        public const string Prefab3D = Prefabs + "/PF_AdultSuitcasePacking_Visual3D.prefab";
        public const string Prefab2D = Prefabs + "/PF_AdultSuitcasePacking_Visual2D.prefab";
        public const string ReceiptPath = "Documentation/Verification/AdultCaseConnected_20261027/Build/SuitcaseConnectedIntegration.json";
        public const string ImportReceiptPath = "Documentation/Verification/AdultCaseConnected_20261027/Build/PreparedImport.json";
        const string PickupPath = "_Room3D/StudentSupplies/SuitcasePickup";
        const string DocumentsPath = "_Room3D/AdultSupplies/WorkDocuments";
        const string New2DName = "AdultPackingVisual";

        sealed class Record
        {
            public Object target;
            public string key, path, type;
            public int index;
            public string[] allowed;
            public JObject raw, refs;
        }

        // Stage 1: import only. Inspect the Unity basis before passing a measured
        // closed-to-open local rotation delta to Build. No scene or prefab mutations.
        public static string PrepareImport(string sourceFbx)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating,
                "Use settled Edit Mode.");
            string source = Path.GetFullPath(sourceFbx);
            Require(File.Exists(source) && string.Equals(Path.GetExtension(source), ".fbx", StringComparison.OrdinalIgnoreCase), "Source FBX missing.");
            Require(!string.Equals(source, Path.GetFullPath(ModelPath), StringComparison.OrdinalIgnoreCase), "Use the independent frozen export.");
            Require(!File.Exists(ModelPath) && !File.Exists(ImportReceiptPath), "Prepared import already exists; inspect it instead of overwriting.");
            var protectedMaterials = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Materials3D, Materials2D }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Require(!EditorUtility.IsDirty(AssetDatabase.LoadMainAssetAtPath(path)), "Existing material has unsaved changes: " + path);
                if (!protectedMaterials.ContainsKey(path)) {
                    protectedMaterials.Add(path, Hash(path)); protectedMaterials.Add(path + ".meta", Hash(path + ".meta"));
                }
            }
            EnsureFolder(Path.GetDirectoryName(ModelPath).Replace('\\', '/'));
            File.Copy(source, ModelPath, false);
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var importer = Need(AssetImporter.GetAtPath(ModelPath) as ModelImporter, "ModelImporter");
            importer.globalScale = 1; importer.useFileScale = true; importer.useFileUnits = true;
            importer.bakeAxisConversion = true; importer.preserveHierarchy = true; importer.isReadable = true;
            importer.addCollider = false; importer.importAnimation = false; importer.animationType = ModelImporterAnimationType.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.SaveAndReimport();
            var materialMap = RemapExistingMaterials(importer);
            ValidateModel(Need(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), "Prepared model"));
            AssertAssetsUnchanged(protectedMaterials);
            var receipt = new { sourceFbx = source, sourceSha256 = Hash(source), importedFbx = ModelPath,
                importedSha256 = Hash(ModelPath), importerMetaSha256 = Hash(ModelPath + ".meta"), materialRemaps = materialMap,
                preservedMaterials = protectedMaterials, sceneModified = false, prefabsCreated = 0 };
            Directory.CreateDirectory(Path.GetDirectoryName(ImportReceiptPath));
            File.WriteAllText(ImportReceiptPath, JsonConvert.SerializeObject(receipt, Formatting.Indented));
            return "Imported only: " + ModelPath + "; SHA256=" + Hash(ModelPath) +
                ". Inspect actual Unity hinge basis before Build. Receipt: " + ImportReceiptPath;
        }

        // Stage 2: create the two independent visual prefabs and replace only the two
        // approved scene visual trees and allowed bindings. Does not save the scene.
        public static string Build(string sourceFbx, Quaternion flatRotation, Vector3 lidDeltaEuler, Vector3 handleOffset)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating,
                "Use settled Edit Mode.");
            Scene scene = SceneManager.GetActiveScene();
            Require(scene.path == ScenePath && SceneManager.sceneCount == 1 && !scene.isDirty, "Open clean formal Level03 alone.");
            const float documentScale = .70f;
            Require(!AssetDatabase.LoadMainAssetAtPath(Prefab3D) && !AssetDatabase.LoadMainAssetAtPath(Prefab2D),
                "Connected prefabs already exist; do not overwrite or retry an unreviewed partial build.");
            Require(Finite(flatRotation) && Finite(lidDeltaEuler) && Finite(handleOffset) && handleOffset.sqrMagnitude > .000001f && documentScale >= .05f && documentScale <= 1,
                "Invalid caller-supplied pose/scale.");
            float qLength = Mathf.Sqrt(flatRotation.x * flatRotation.x + flatRotation.y * flatRotation.y + flatRotation.z * flatRotation.z + flatRotation.w * flatRotation.w);
            Require(qLength > .99f && qLength < 1.01f, "flatRotation must be a normalized Quaternion.");
            string source = Path.GetFullPath(sourceFbx);
            Require(File.Exists(source) && string.Equals(Path.GetExtension(source), ".fbx", StringComparison.OrdinalIgnoreCase), "Source FBX missing.");
            Require(!string.Equals(source, Path.GetFullPath(ModelPath), StringComparison.OrdinalIgnoreCase), "Source must be the independent authoring export.");
            Require(File.Exists(ModelPath) && File.Exists(ImportReceiptPath), "Run PrepareImport and inspect the real imported hinge basis first.");
            JObject prepared = JObject.Parse(File.ReadAllText(ImportReceiptPath));
            Require(Hash(source) == Hash(ModelPath) && (string)prepared["importedSha256"] == Hash(ModelPath) &&
                (string)prepared["sourceSha256"] == Hash(source) && (string)prepared["importerMetaSha256"] == Hash(ModelPath + ".meta"),
                "Prepared source or importer changed since inspection.");
            AssertAssetsUnchanged(prepared["preservedMaterials"].ToObject<Dictionary<string, string>>());

            Transform pickupRoot = Node(scene, PickupPath), docsRoot = Node(scene, DocumentsPath);
            var pickup = Need(pickupRoot.GetComponent<AdultSuitcasePickup>(), "AdultSuitcasePickup");
            var lab = Need(pickupRoot.GetComponent<LabInteractable>(), "Suitcase LabInteractable");
            var docs = Need(docsRoot.GetComponent<LabInteractable>(), "WorkDocuments LabInteractable");
            var owner = Need(pickup.owner, "Existing suitcase owner");
            var bag = Need(owner.inventorySuitcase, "Existing inventory suitcase");
            var floor = Need(Node(scene, "_Room3D/Floor").GetComponent<Collider>(), "Original floor Collider");
            var box3D = Need(pickup.GetComponent<BoxCollider>(), "Original pickup BoxCollider");
            var box2D = Need(bag.GetComponent<BoxCollider>(), "Original inventory BoxCollider");
            Transform oldVisual = Need(pickupRoot.Find("AdultVisual"), "Original AdultVisual");
            Transform docsVisual = Need(docsRoot.Find("AdultVisual"), "Documents AdultVisual");
            Transform old2D = Need(bag.transform.Find(New2DName), "Installed 2D packing visual");
            Require(pickup.session != null && owner.session == pickup.session && lab.session == pickup.session && docs.session == pickup.session,
                "Existing session links disagree.");
            Require(owner.gameObject.scene == scene && bag.gameObject.scene == scene && !floor.isTrigger && floor.enabled,
                "Owner, inventory or floor is invalid.");
            Require(docs.kind == InteractionKind.Acquire && docs.itemId == owner.documentsItemId && docsVisual.GetComponentsInChildren<MeshFilter>(true).Length > 0,
                "Expected the existing independent work-documents pickup.");
            Require(bag.solid == box2D && Near(box2D.size, new Vector3(1.4f, .25f, 1.2f)), "Inventory collision dimensions changed; review before fitting.");
            Require(pickup.enablePackingWorkflow && owner.roomPickup == pickup && pickup.caseVisual == oldVisual &&
                pickup.documentsVisual == docsVisual && pickup.placementFloor == floor && Mathf.Abs(pickup.packedDocumentScale - documentScale) < .00001f,
                "Require the existing installed packing workflow and its .70 document scale.");
            string existingReason; Require(pickup.ValidateConfiguration(out existingReason), existingReason);
            Require(old2D.localPosition.sqrMagnitude < .000001f && Quaternion.Angle(old2D.localRotation, Quaternion.identity) < .01f && Near(old2D.localScale, Vector3.one),
                "Existing 2D visual wrapper is not identity.");
            Require(oldVisual.localPosition.sqrMagnitude < .000001f && Quaternion.Angle(oldVisual.localRotation, Quaternion.identity) < .01f && Near(oldVisual.localScale, Vector3.one),
                "Original AdultVisual wrapper is not identity; adapt the source basis explicitly.");
            ValidatePureVisual(oldVisual.gameObject, true); ValidatePureVisual(old2D.gameObject, true);
            var shell = Need(bag.transform.Find("BlueShell"), "Inventory BlueShell");
            var handle = Need(bag.transform.Find("Handle"), "Inventory Handle");
            var legacyFilters = new[] { Need(shell.GetComponent<MeshFilter>(), "BlueShell MF"), Need(handle.GetComponent<MeshFilter>(), "Handle MF") };
            var legacyRenderers = legacyFilters.Select(f => Need(f.GetComponent<MeshRenderer>(), "Legacy MR")).ToArray();
            Require(lab.visual != null && lab.visual.transform.IsChildOf(oldVisual), "Unexpected old pickup visual reference.");

            // Guard all outside references before deleting the obsolete visual subtree.
            AssertNoExternalVisualReferences(scene, oldVisual, pickup, lab);
            AssertNoExternalVisualReferences(scene, old2D, null, null);
            string legacyModel = "Assets/_MirrorOfLife/Art/AdultRoom/Models/SuitcasePacking/Pickup_suitcase.fbx";
            string oldSourceHash = Hash(legacyModel);
            var protectedAssets = CaptureExistingAssets(oldVisual, old2D, legacyModel);
            JObject oldTree = Tree(oldVisual), old2DTree = Tree(old2D);
            Bounds old3DBounds = MeshBounds(oldVisual);
            var protectedBefore = new JObject {
                ["pickupTransform"] = State(pickupRoot), ["pickupCollider"] = State(box3D),
                ["inventoryTransform"] = State(bag.transform), ["inventoryCollider"] = State(box2D),
                ["inventoryGameObject"] = State(bag.gameObject), ["floorCollider"] = State(floor),
                ["documentsTransform"] = State(docsRoot), ["documentsVisual"] = Tree(docsVisual)
            };

            // Use the inspected FBX. Build never reimports it or changes its basis.
            Require(AssetDatabase.IsValidFolder(Materials2D), "Existing independent Unlit materials are missing."); EnsureFolder(Prefabs);
            var importer = Need(AssetImporter.GetAtPath(ModelPath) as ModelImporter, "Prepared ModelImporter");
            var materialMap = prepared["materialRemaps"];
            GameObject model = Need(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), "Imported model");
            ValidateModel(model);
            Require(importer.globalScale == 1 && importer.useFileScale && importer.useFileUnits && importer.bakeAxisConversion && importer.preserveHierarchy &&
                importer.isReadable && !importer.addCollider && !importer.importAnimation && importer.animationType == ModelImporterAnimationType.None,
                "Importer settings were not retained.");
            Bounds bounds3D, bounds2D;
            var materialClones = new List<object>();
            BuildVisualPrefabs(model, pickupRoot.gameObject.layer, bag.gameObject.layer, flatRotation, box2D.center, box2D.size,
                materialClones, out bounds3D, out bounds2D);
            Require(Vector3.Distance(bounds3D.min, old3DBounds.min) < .0001f && Mathf.Abs(bounds3D.max.x - old3DBounds.max.x + .006355f) < .0001f && Mathf.Abs(bounds3D.max.y - old3DBounds.max.y) < .0001f && Mathf.Abs(bounds3D.max.z - old3DBounds.max.z) < .0001f && new Bounds(box3D.center, box3D.size).Contains(bounds3D.min) && new Bounds(box3D.center, box3D.size).Contains(bounds3D.max),
                "Connected import differs from measured max-X shrink 6.355mm, or leaves original Collider envelope.");
            GameObject prefab3 = Need(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab3D), "3D prefab");
            GameObject prefab2 = Need(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab2D), "2D prefab");
            ValidateModel(prefab3); ValidateModel(prefab2);
            Require(Near(MeshBounds(prefab2.transform).center, box2D.center) && Near(MeshBounds(prefab2.transform).size, box2D.size), "Saved 2D prefab fitting drifted.");

            var records = new List<Record>();
            records.Add(Capture(pickupRoot, "m_Children")); records.Add(Capture(bag.transform, "m_Children"));
            records.Add(Capture(pickup, "caseVisual", "lidPivot", "packingTarget", "floorEulerOffset", "lidOpenEuler", "handleSlide", "retractedLocalOffset"));
            records.Add(Capture(owner)); records.Add(Capture(lab, "visual")); records.Add(Capture(docs));
            foreach (var f in legacyFilters) records.Add(Capture(f));
            foreach (var r in legacyRenderers) records.Add(Capture(r));
            AssertAssetsUnchanged(protectedAssets); int oldSibling = oldVisual.GetSiblingIndex(), old2DSibling = old2D.GetSiblingIndex();
            Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Integrate adult suitcase packing visuals");
            try
            {
                foreach (Record r in records) Undo.RegisterCompleteObjectUndo(r.target, "Bind adult suitcase packing");
                Undo.DestroyObjectImmediate(oldVisual.gameObject); Undo.DestroyObjectImmediate(old2D.gameObject);
                var v3 = (GameObject)PrefabUtility.InstantiatePrefab(prefab3, pickupRoot);
                Undo.RegisterCreatedObjectUndo(v3, "New 3D case visual"); v3.name = "AdultVisual";
                Identity(v3.transform); v3.transform.SetSiblingIndex(oldSibling);
                var v2 = (GameObject)PrefabUtility.InstantiatePrefab(prefab2, bag.transform);
                Undo.RegisterCreatedObjectUndo(v2, "New 2D case visual"); v2.name = New2DName; Identity(v2.transform); v2.transform.SetSiblingIndex(old2DSibling);
                pickup.caseVisual = v3.transform;
                pickup.lidPivot = Unique(v3.transform, "LidPivot");
                pickup.packingTarget = Unique(v3.transform, "ContentsTarget");
                // Documents, floor, timing, item IDs and .70 document scale remain unchanged.
                if (Quaternion.Angle(Quaternion.Euler(pickup.floorEulerOffset), flatRotation) >= .001f)
                    pickup.floorEulerOffset = flatRotation.eulerAngles;
                pickup.lidOpenEuler = lidDeltaEuler;
                pickup.handleSlide = Unique(v3.transform, "HandleSlide");
                pickup.retractedLocalOffset = handleOffset;

                lab.visual = Body(v3.transform);

                foreach (Record r in records) {
                    EditorUtility.SetDirty(r.target);
                    if (PrefabUtility.IsPartOfPrefabInstance(r.target)) PrefabUtility.RecordPrefabInstancePropertyModifications(r.target);
                }
                string reason; Require(pickup.ValidateConfiguration(out reason), "Runtime binding rejected: " + reason);
                Require(pickup.lidPivot.IsChildOf(pickup.caseVisual) && pickup.packingTarget.IsChildOf(pickup.caseVisual), "Hinge/target binding escaped new visual.");
                ValidateModel(v3); ValidateModel(v2);
                Require(v3.GetComponentsInChildren<MeshRenderer>(true).All(r => r.renderingLayerMask == 5), "3D lighting layers wrong.");
                Require(v2.GetComponentsInChildren<MeshRenderer>(true).All(r => r.shadowCastingMode == ShadowCastingMode.Off && !r.receiveShadows &&
                    r.sharedMaterials.All(m => m && m.shader.name == "Universal Render Pipeline/Unlit")), "2D render state wrong.");
                Require(Near(MeshBounds(v2.transform).center, box2D.center) && Near(MeshBounds(v2.transform).size, box2D.size), "Scene 2D bounds drifted.");
                var protectedAfter = new JObject {
                    ["pickupTransform"] = State(pickupRoot), ["pickupCollider"] = State(box3D),
                    ["inventoryTransform"] = State(bag.transform), ["inventoryCollider"] = State(box2D),
                    ["inventoryGameObject"] = State(bag.gameObject), ["floorCollider"] = State(floor),
                    ["documentsTransform"] = State(docsRoot), ["documentsVisual"] = Tree(docsVisual)
                };
                AssertPreserved(protectedBefore, protectedAfter); AssertAssetsUnchanged(protectedAssets);
                var changes = records.Select(ChangedRecord).ToArray();
                foreach (Record record in records) AssertAllowed(record);
                var receipt = new {
                    scene = scene.path, sceneSaved = false, sourceFbx = source, sourceSha256 = Hash(source),
                    importedFbx = ModelPath, importedSha256 = Hash(ModelPath), previousImportedSha256 = oldSourceHash,
                    prefab3D = Prefab3D, prefab2D = Prefab2D, materialRemaps = materialMap, materialClones2D = materialClones,
                    flatRotation = Q(flatRotation), floorEulerOffset = V(pickup.floorEulerOffset), lidDeltaEuler = V(lidDeltaEuler), handleOffset = V(handleOffset), documentScale,
                    originalBounds3D = B(old3DBounds), importedBounds3D = B(bounds3D), boundsTolerance3D = .0001f, expectedMaxXShrink = .006355f, fittedBounds2D = B(bounds2D),
                    sceneChanges = changes,
                    deletedRoots = new[] { new { path = PickupPath + "/AdultVisual", records = oldTree }, new { path = PathOf(bag.transform) + "/" + New2DName, records = old2DTree } },
                    createdRoots = new[] { new { path = PathOf(v3.transform), records = Tree(v3.transform) }, new { path = PathOf(v2.transform), records = Tree(v2.transform) } },
                    preservedBefore = protectedBefore, preservedAfter = protectedAfter,
                    rootTRSUnchanged = true, originalCollidersUnchanged = true, newColliders = 0, newRuntimeComponents = 0,
                    preservedAssets = protectedAssets, original3DFbxPreserved = "Assets/_MirrorOfLife/Art/AdultRoom/Models/Pickup_suitcase.fbx"
                };
                Directory.CreateDirectory(Path.GetDirectoryName(ReceiptPath));
                File.WriteAllText(ReceiptPath, JsonConvert.SerializeObject(receipt, Formatting.Indented));
                EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(undo);
                return "Connected visuals integrated; two independent new prefabs, old assets and functional roots protected. Scene UNSAVED. Receipt: " + ReceiptPath;
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
        }

        static object[] RemapExistingMaterials(ModelImporter importer)
        {
            var existing = AssetDatabase.FindAssets("t:Material", new[] { Materials3D })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).Select(p => AssetDatabase.LoadAssetAtPath<Material>(p)).Where(m => m).ToArray();
            var source = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Material>().ToArray();
            Require(source.Length > 0, "Imported source has no material identifiers.");
            var rows = new List<object>();
            foreach (var m in source) {
                Material[] matches = existing.Where(e => e.name == m.name).ToArray();
                Require(matches.Length == 1, "Expected one existing AdultRoom material named '" + m.name + "', got " + matches.Length + ". No approximate remapping.");
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), matches[0]);
                rows.Add(new { sourceName = m.name, destination = Ref(matches[0]) });
            }
            importer.SaveAndReimport();
            foreach (var r in AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath).GetComponentsInChildren<MeshRenderer>(true))
                Require(r.sharedMaterials.All(m => m && AssetDatabase.GetAssetPath(m).StartsWith(Materials3D + "/", StringComparison.Ordinal)), "FBX contains an unmapped material.");
            return rows.ToArray();
        }

        static void BuildVisualPrefabs(GameObject model, int roomLayer, int sideLayer, Quaternion flatRotation, Vector3 targetCenter, Vector3 targetSize,
            List<object> clones, out Bounds bounds3D, out Bounds bounds2D)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try {
                var root3 = new GameObject("AdultVisual"); SceneManager.MoveGameObjectToScene(root3, preview); root3.layer = roomLayer;
                CloneVisual(model.transform, root3.transform, roomLayer, false, null).name = "Model";
                ValidateModel(root3); bounds3D = MeshBounds(root3.transform);
                Need(PrefabUtility.SaveAsPrefabAsset(root3, Prefab3D), "Saved 3D visual prefab");
                var root2 = new GameObject(New2DName); SceneManager.MoveGameObjectToScene(root2, preview); root2.layer = sideLayer;
                var fit = new GameObject("Fit").transform; fit.SetParent(root2.transform, false); fit.gameObject.layer = sideLayer;
                var orientation = new GameObject("Orientation").transform; orientation.SetParent(fit, false); orientation.gameObject.layer = sideLayer;
                orientation.localRotation = Quaternion.Euler(0, 90, 0) * flatRotation;
                var mats = new Dictionary<Material, Material>();
                CloneVisual(model.transform, orientation, sideLayer, true, mats).name = "Model";
                Bounds b = MeshBounds(root2.transform);
                Require(b.size.x > .001f && b.size.y > .001f && b.size.z > .001f, "Degenerate source bounds.");
                Vector3 scale = new Vector3(targetSize.x / b.size.x, targetSize.y / b.size.y, targetSize.z / b.size.z);
                fit.localScale = scale; fit.localPosition = targetCenter - Vector3.Scale(b.center, scale);
                bounds2D = MeshBounds(root2.transform);
                Require(Near(bounds2D.center, targetCenter) && Near(bounds2D.size, targetSize), "2D bounds do not match original collision volume.");
                ValidateModel(root2);
                Need(PrefabUtility.SaveAsPrefabAsset(root2, Prefab2D), "Saved 2D visual prefab");
                foreach (var p in mats) clones.Add(new { source = Ref(p.Key), destination = Ref(p.Value), color = ColorValue(p.Value.GetColor("_BaseColor")) });
            } finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        static Transform CloneVisual(Transform source, Transform parent, int layer, bool unlit, Dictionary<Material, Material> mats)
        {
            var node = new GameObject(source.name); node.transform.SetParent(parent, false); node.layer = layer;
            node.transform.localPosition = source.localPosition; node.transform.localRotation = source.localRotation; node.transform.localScale = source.localScale;
            // Actual Unity document geometry has its paper-face normal on local +Y.
            // The imported target basis made flat * target * up point toward -X;
            // measured post-rotation Qx(-90) makes the paper face +Y and its long edge +Z.
            // Apply to both cloned visuals, preserving target position, scale and the FBX.
            if (source.name.IndexOf("ContentsTarget", StringComparison.Ordinal) >= 0)
                node.transform.localRotation *= Quaternion.Euler(-90f, 0f, 0f);
            node.SetActive(source.gameObject.activeSelf);
            var f = source.GetComponent<MeshFilter>();
            if (f) {
                node.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                var src = Need(source.GetComponent<MeshRenderer>(), "Source renderer");
                var r = node.AddComponent<MeshRenderer>();
                EditorUtility.CopySerialized(src, r);
                r.sharedMaterials = unlit ? src.sharedMaterials.Select(m => Unlit(m, mats)).ToArray() : src.sharedMaterials;
                r.enabled = true; r.renderingLayerMask = 5;
                r.shadowCastingMode = unlit ? ShadowCastingMode.Off : ShadowCastingMode.On; r.receiveShadows = !unlit;
                if (unlit) { r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; }
            }
            foreach (Transform child in source) CloneVisual(child, node.transform, layer, unlit, mats);
            return node.transform;
        }

        static Material Unlit(Material source, Dictionary<Material, Material> map)
        {
            Material result; if (map.TryGetValue(source, out result)) return result;
            string path = Materials2D + "/" + source.name + "_2D.mat";
            result = Need(AssetDatabase.LoadAssetAtPath<Material>(path), "Missing exact existing 2D material: " + path);
            Require(result.shader && result.shader.name == "Universal Render Pipeline/Unlit", "Existing 2D shader changed: " + path);
            Color color = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
            Require(result.HasProperty("_BaseColor") && ((Vector4)result.GetColor("_BaseColor") - (Vector4)color).sqrMagnitude < .0000001f,
                "Existing 2D material color is not an exact match; review a deliberate new material instead: " + path);
            string textureProp = source.HasProperty("_BaseMap") ? "_BaseMap" : source.HasProperty("_Albedo_Map") ? "_Albedo_Map" : source.HasProperty("_MainTex") ? "_MainTex" : null;
            if (textureProp != null) Require(result.GetTexture("_BaseMap") == source.GetTexture(textureProp) &&
                result.GetTextureScale("_BaseMap") == source.GetTextureScale(textureProp) && result.GetTextureOffset("_BaseMap") == source.GetTextureOffset(textureProp),
                "Existing 2D texture mapping changed: " + path);
            Require((result.FindPass("ShadowCaster") < 0 || !result.GetShaderPassEnabled("ShadowCaster")) && result.GetFloat("_Surface") == 0 && result.GetFloat("_ZWrite") == 1,
                "Existing opaque shadow-free 2D material state changed: " + path);
            // Deliberately read-only: reusing an exact existing Unlit material must not rewrite it.
            map.Add(source, result); return result;
        }

        static Dictionary<string, string> CaptureExistingAssets(Transform roomVisual, Transform sideVisual, string legacyModel)
        {
            var files = new HashSet<string>(StringComparer.Ordinal) { legacyModel,
                "Assets/_MirrorOfLife/Art/AdultRoom/Models/Pickup_suitcase.fbx",
                "Assets/_MirrorOfLife/Art/AdultRoom/SuitcasePacking/Suitcase_Packing.json",
                "Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals/SuitcasePacking/PF_AdultSuitcasePacking_Visual3D.prefab",
                "Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals/SuitcasePacking/PF_AdultSuitcasePacking_Visual2D.prefab" };
            foreach (var root in new[] { roomVisual, sideVisual })
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var material in renderer.sharedMaterials) files.Add(AssetDatabase.GetAssetPath(Need(material, "Existing material")));
            var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string file in files)
            {
                Require(!string.IsNullOrEmpty(file) && File.Exists(file) && File.Exists(file + ".meta"), "Existing protected asset missing: " + file);
                Require(!EditorUtility.IsDirty(AssetDatabase.LoadMainAssetAtPath(file)), "Existing asset has unsaved changes: " + file);
                hashes.Add(file, Hash(file)); hashes.Add(file + ".meta", Hash(file + ".meta"));
            }
            return hashes;
        }
        static void AssertAssetsUnchanged(Dictionary<string, string> hashes)
        {
            foreach (var entry in hashes) Require(File.Exists(entry.Key) && Hash(entry.Key) == entry.Value,
                "Protected existing asset changed: " + entry.Key);
        }
        static void ValidateModel(GameObject model)
        {
            ValidatePureVisual(model, true);
            MeshFilter[] filters = model.GetComponentsInChildren<MeshFilter>(true);
            Require(filters.Length == 8, "Expected exactly eight source meshes, found " + filters.Length);
            Require(model.GetComponentsInChildren<MeshRenderer>(true).Length == 8, "Expected eight MeshRenderers.");
            foreach (var f in filters) {
                Require(f.sharedMesh != null && f.sharedMesh.vertexCount > 0 && f.sharedMesh.isReadable, "Missing/unreadable mesh " + f.name);
                var r = Need(f.GetComponent<MeshRenderer>(), "Matched MeshRenderer");
                Require(r.sharedMaterials.Length == f.sharedMesh.subMeshCount && r.sharedMaterials.All(m => m), "Material/submesh mismatch " + f.name);
                Require(r.enabled && ActiveBelow(f.transform, model.transform), "Disabled source mesh " + f.name);
            }
            Transform pivot = Unique(model.transform, "LidPivot"), target = Unique(model.transform, "ContentsTarget");
            Require(pivot.GetComponentsInChildren<MeshFilter>(true).Length >= 1 && !target.IsChildOf(pivot), "Lid must contain its meshes; contents target must stay in the body.");
            Require(!Body(model.transform).transform.IsChildOf(pivot), "Body is incorrectly parented beneath the lid.");
        }
        static MeshRenderer Body(Transform root)
        {
            var hits = root.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "Suitcase_Body" || r.name.StartsWith("Suitcase_Body.", StringComparison.Ordinal)).ToArray();
            Require(hits.Length == 1, "Expected exactly one Suitcase_Body renderer (not BodyInterior)."); return hits[0];
        }
        static void ValidatePureVisual(GameObject root, bool requireMeshes)
        {
            foreach (var c in root.GetComponentsInChildren<Component>(true))
                Require(c != null && (c is Transform || c is MeshFilter || c is MeshRenderer), "Visual contains a nonvisual component: " + (c ? c.GetType().Name : "MissingScript"));
            if (requireMeshes) Require(root.GetComponentsInChildren<MeshFilter>(true).Length > 0, "Empty visual.");
        }
        static Transform Unique(Transform root, string token)
        {
            var matches = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.IndexOf(token, StringComparison.Ordinal) >= 0).ToArray();
            Require(matches.Length == 1, "Expected unique " + token + ", found " + matches.Length); return matches[0];
        }
        static Bounds MeshBounds(Transform root)
        {
            Bounds b = new Bounds(); bool first = true;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true)) {
                Require(f.sharedMesh && f.sharedMesh.isReadable, "Readable mesh required for exact aggregate bounds.");
                Matrix4x4 matrix = root.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (Vector3 v in f.sharedMesh.vertices) { Vector3 p = matrix.MultiplyPoint3x4(v); if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p); }
            }
            Require(!first, "No mesh geometry."); return b;
        }

        static void AssertNoExternalVisualReferences(Scene scene, Transform visual, AdultSuitcasePickup pickup, LabInteractable lab)
        {
            foreach (var component in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true))) {
                if (!component || component.transform.IsChildOf(visual) || component == visual || component is Transform) continue;
                var so = new SerializedObject(component); var p = so.GetIterator();
                while (p.Next(true)) if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue) {
                    var targetComponent = p.objectReferenceValue as Component; var targetObject = p.objectReferenceValue as GameObject;
                    Transform target = targetComponent ? targetComponent.transform : targetObject ? targetObject.transform : null;
                    if (!target || !(target == visual || target.IsChildOf(visual))) continue;
                    bool known = (component == lab && p.propertyPath == "visual") || (component == pickup && new[] { "caseVisual", "lidPivot", "packingTarget", "handleSlide" }.Contains(p.propertyPath));
                    Require(known, "Unexpected external visual reference would break: " + ComponentKey(component) + "." + p.propertyPath);
                }
            }
        }
        static Record Capture(Object o, params string[] fields)
        {
            var c = o as Component; return new Record { target = o, key = ComponentKey(o), path = c ? PathOf(c.transform) : PathOf(((GameObject)o).transform),
                type = o.GetType().FullName, index = c ? Array.IndexOf(c.GetComponents(c.GetType()), c) : 0, allowed = fields, raw = Raw(o), refs = Refs(o) };
        }
        static object ChangedRecord(Record r)
        {
            return new { recordKey = r.key, path = r.path, type = r.type, index = r.index, allowedFields = r.allowed,
                rawBefore = r.raw, rawAfter = Raw(r.target), refsBefore = r.refs, refsAfter = Refs(r.target) };
        }
        static void AssertAllowed(Record record)
        {
            JObject before = (JObject)record.raw.DeepClone(), after = Raw(record.target);
            JObject a = Payload(before), b = Payload(after);
            foreach (string f in record.allowed) { a.Remove(f); b.Remove(f); }
            Require(JToken.DeepEquals(before, after), "Unexpected serialized change: " + record.key);
        }
        static void AssertPreserved(JObject before, JObject after)
        {
            JObject a = (JObject)before.DeepClone(), b = (JObject)after.DeepClone();
            foreach (string key in new[] { "pickupTransform", "inventoryTransform" }) {
                Payload((JObject)a[key]["raw"]).Remove("m_Children"); Payload((JObject)b[key]["raw"]).Remove("m_Children");
                RemoveChildrenRefs((JObject)a[key]["refs"]); RemoveChildrenRefs((JObject)b[key]["refs"]);
            }
            Require(JToken.DeepEquals(a, b), "A protected transform, collider, document visual or inventory activation changed.");
        }
        static void RemoveChildrenRefs(JObject refs)
        { foreach (var p in refs.Properties().Where(p => p.Name.StartsWith("m_Children", StringComparison.Ordinal)).ToArray()) p.Remove(); }
        static JObject Payload(JObject raw)
        { return raw.Properties().Count() == 1 && raw.Properties().First().Value is JObject ? (JObject)raw.Properties().First().Value : raw; }
        static JObject Raw(Object o) { return JObject.Parse(EditorJsonUtility.ToJson(o)); }
        static JObject State(Object o) { return new JObject { ["raw"] = Raw(o), ["refs"] = Refs(o) }; }
        static JObject Tree(Transform root)
        {
            var tree = new JObject();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) {
                tree.Add(ComponentKey(t.gameObject), State(t.gameObject));
                foreach (var c in t.GetComponents<Component>()) { Require(c, "Missing script in tree."); tree.Add(ComponentKey(c), State(c)); }
            }
            return tree;
        }
        static JObject Refs(Object o)
        {
            var refs = new JObject(); var so = new SerializedObject(o); var p = so.GetIterator();
            while (p.Next(true)) if (p.propertyType == SerializedPropertyType.ObjectReference) refs[p.propertyPath] = Ref(p.objectReferenceValue);
            return refs;
        }
        static string Ref(Object o)
        {
            if (!o) return null;
            string guid; long id;
            if (EditorUtility.IsPersistent(o) && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out guid, out id))
                return "asset:" + AssetDatabase.GetAssetPath(o) + "#" + guid + ":" + id;
            var c = o as Component; var go = o as GameObject;
            if (c || go) return "scene:" + ComponentKey(o);
            return o.GetType().FullName + ":" + o.name;
        }
        static string ComponentKey(Object o)
        {
            var c = o as Component;
            return c ? PathOf(c.transform) + "::" + c.GetType().FullName + "[" + Array.IndexOf(c.GetComponents(c.GetType()), c) + "]"
                : PathOf(((GameObject)o).transform) + "::GameObject";
        }
        static Transform Node(Scene scene, string path)
        {
            string[] parts = path.Split('/'); Transform t = scene.GetRootGameObjects().Single(g => g.name == parts[0]).transform;
            for (int i = 1; i < parts.Length; i++) t = Need(t.Find(parts[i]), path); return t;
        }
        static string PathOf(Transform t) { return t.parent ? PathOf(t.parent) + "/" + t.name : t.name; }
        static bool ActiveBelow(Transform t, Transform root) { while (t) { if (!t.gameObject.activeSelf) return false; if (t == root) break; t = t.parent; } return true; }
        static void Identity(Transform t) { t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one; }
        static void EnsureFolder(string path)
        { if (AssetDatabase.IsValidFolder(path)) return; string parent = Path.GetDirectoryName(path).Replace('\\', '/'); EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path)); }
        static string Hash(string path) { using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }
        static T Need<T>(T value, string message) where T : Object { Require(value, message); return value; }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static bool Near(Vector3 a, Vector3 b) { return (a - b).sqrMagnitude < .0000001f; }
        static bool BoundsClose(Bounds a, Bounds b, float tolerance)
        {
            Vector3 lo = a.min - b.min, hi = a.max - b.max;
            return Mathf.Max(Mathf.Abs(lo.x), Mathf.Abs(lo.y), Mathf.Abs(lo.z), Mathf.Abs(hi.x), Mathf.Abs(hi.y), Mathf.Abs(hi.z)) <= tolerance;
        }
        static bool Finite(Vector3 v) { return Finite(v.x) && Finite(v.y) && Finite(v.z); }
        static bool Finite(Quaternion q) { return Finite(q.x) && Finite(q.y) && Finite(q.z) && Finite(q.w); }
        static bool Finite(float f) { return !float.IsNaN(f) && !float.IsInfinity(f); }
        static float[] V(Vector3 v) { return new[] { v.x, v.y, v.z }; }
        static float[] Q(Quaternion q) { return new[] { q.x, q.y, q.z, q.w }; }
        static float[] ColorValue(Color c) { return new[] { c.r, c.g, c.b, c.a }; }
        static object B(Bounds b) { return new { min = V(b.min), max = V(b.max), center = V(b.center), size = V(b.size) }; }
    }
}

