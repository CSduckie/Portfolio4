using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    // Incremental visual staging. All source geometry/UV comes from PolygonOffice.
    // No gameplay component, existing object, source material or global lighting is edited.
    public static class AdultOfficeRichnessBuilder
    {
        const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
        const string OwnerPath = "_MirrorWorld/_AdultOfficeSynty_Level03";
        const string DetailName = "13_OfficeRichness";
        const string Art = "Assets/_MirrorOfLife/Art/AdultOfficeSynty2D/Richness";
        const string Prefabs = "Assets/_MirrorOfLife/Prefabs/Levels/Level03/OfficeSynty/Richness";
        const string Catalog = "Documentation/Verification/AdultOfficeSynty_20261027/OfficeAssetCatalog.json";
        const string Receipt = "Documentation/Verification/AdultOfficeRichness_20261027/Build/OfficeRichnessAudit.json";
        static Transform owner, root, route;
        static int sequence;
        static readonly Dictionary<string, string> paths = new Dictionary<string, string>();
        static readonly Dictionary<string, GameObject> kits = new Dictionary<string, GameObject>();
        static readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();
        static readonly HashSet<Object> owned = new HashSet<Object>();
        static readonly List<object> placements = new List<object>();
        static readonly List<object> skippedOptional = new List<object>();
        static readonly List<Bounds> keepouts = new List<Bounds>();
        static readonly string[] Zones = { "01_Reception", "02_Meeting", "03_Workstations", "04_Records", "05_Connection", "06_Manager", "07_UpperRecords", "08_Atrium", "09_Departure" };
        static readonly string[] Sources = {
            "SM_Prop_CubicalWall_01",
            "SM_Prop_CubicalWall_01_Half",
            "SM_Prop_CubicalWall_Pillar_01",
            "SM_Prop_Desk_04",
            "SM_Prop_Computer_Setup_02",
            "SM_Prop_Chair_03",
            "SM_Prop_Paper_Pile_03",
            "SM_Prop_FolderTray_01",
            "SM_Prop_Folder_Holder_02",
            "SM_Prop_Cup_Pens_01",
            "SM_Prop_Cup_Red_01",
            "SM_Prop_Cup_Boss_01",
            "SM_Prop_Stapler_01",
            "SM_Prop_Coffee_Tray_01_Full",
            "SM_Prop_Plant_08",
            "SM_Prop_Poster_Stocks_01",
            "SM_Prop_Poster_01",
            "SM_Prop_Poster_03",
            "SM_Prop_CorkBoard_03",
            "SM_Bld_FeatureWall_Wood_01",
            "SM_Prop_Kitchen_Counter_01",
            "SM_Prop_Kitchen_Cabinet_01",
            "SM_Prop_CoffeeMachine_Dripper_01",
            "SM_Prop_Cup_01",
            "SM_Prop_Cabinets_02",
            "SM_Prop_PaperTray_01_Full_01",
            "SM_Prop_Shelf_Wall_03",
            "SM_Prop_Book_Group_05",
            "SM_Prop_Folder_PVC_01",
            "SM_Prop_PaperShredder_01",
            "SM_Prop_Sign_Kitchen_01"
        };
        public static string Build()
        {
            Need(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating, "Use settled Edit Mode.");
            Scene scene = SceneManager.GetActiveScene(); Need(scene.path == ScenePath && SceneManager.sceneCount == 1, "Open formal Level03 alone.");
            owner = Find(scene, OwnerPath); route = Find(scene, "_MirrorWorld/Level03_Adult");
            Need(owner.Find("11_OfficeDetails") && owner.Find("12_OfficeLifeDetails"), "Both accepted office-detail layers must be present.");
            if (owner.Find(DetailName)) return "13_OfficeRichness already exists. No objects or assets changed; review any further adjustment incrementally.";
            Need(!scene.isDirty, "Save reviewed scene changes before this incremental install.");
            Need(Quaternion.Angle(owner.rotation, Quaternion.identity) < .01f && Vector3.Distance(owner.lossyScale, Vector3.one) < .001f, "Unexpected art coordinate basis.");
            root = null; sequence = 0; paths.Clear(); kits.Clear(); materials.Clear(); owned.Clear(); placements.Clear(); skippedOptional.Clear(); keepouts.Clear();
            foreach (JObject item in JArray.Parse(File.ReadAllText(Catalog))) {
                string name = (string)item["name"]; Need(!paths.ContainsKey(name), "Ambiguous catalog name: " + name); paths.Add(name, (string)item["path"]);
            }
            foreach (string name in Sources) {
                string path; Need(paths.TryGetValue(name, out path), "Missing catalog entry " + name);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path); Need(asset, "Missing asset " + path);
                Need(asset.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh && Active(f.transform, asset.transform)), "No active static geometry " + name);
            }
            Need(Shader.Find("MirrorOfLife/ChildTownPalette"), "Existing no-shadow palette shader missing.");
            foreach (string zone in Zones) Need(owner.Find(zone), "Missing original zone " + zone);
            foreach (var door in route.GetComponentsInChildren<LockedDoor>(true)) AddKeepout(door.solidCollider);
            foreach (var plate in route.GetComponentsInChildren<WeightedPressurePlate>(true))
                foreach (var c in plate.GetComponentsInChildren<Collider>(true)) AddKeepout(c);
            var before = Snapshot(scene); var parentBefore = Record(owner);
            int oldDetails = owner.Find("11_OfficeDetails").GetComponentsInChildren<MeshRenderer>(true).Length;
            Folder(Art + "/Meshes"); Folder(Art + "/Materials"); Folder(Prefabs + "/Kit"); Folder(Prefabs + "/Zones");
            Scene preview = EditorSceneManager.NewPreviewScene(); bool attached = false;
            try {
                var staged = new GameObject(DetailName); SceneManager.MoveGameObjectToScene(staged, preview); root = staged.transform;
                root.position = owner.position;
                // Compile source-only kits and build the complete staged arrangement before scene mutation.
                foreach (string name in Sources) Kit(name);
                foreach (string zone in Zones) {
                    Transform g = Group(zone, root);
                    DressExisting(zone, owner.Find(zone), g);
                    if (zone == "02_Meeting") { MeetingGraphics(g); CoffeePoint(g, 202.55f, "01_UpperRoute/Upper_Base_Left"); }
                    if (zone == "03_Workstations") {
                        Cubicle(g, 223.35f, "01_UpperRoute/Upper_Base_Left", 0);
                        Cubicle(g, 233.45f, "01_UpperRoute/Upper_Base_Right", 1);
                    }
                    if (zone == "04_Records") FilingPoint(g, 240.60f, "01_UpperRoute/Upper_Base_Right");
                    if (zone == "06_Manager") {
                        Cubicle(g, 260.20f, "02_LowerRoute/Lower_StartGround", 1);
                        Cubicle(g, 271.40f, "02_LowerRoute/Lower_BossPlateau", 0);
                    }
                    // Existing Departure noticeboard/poster wall is already full.
                    // No new opaque panel or shelf is added there.
                }
                ValidateNew();
                Need(sequence >= 65 && sequence <= 200, "Unexpected richness-detail count " + sequence);
                foreach (Transform zone in root) {
                    GameObject prefab = PrefabUtility.SaveAsPrefabAsset(zone.gameObject, Prefabs + "/Zones/PF_OfficeRichness_" + zone.name + ".prefab");
                    Need(prefab, "Could not save zone prefab."); owned.Add(prefab);
                }
                var all = PrefabUtility.SaveAsPrefabAsset(root.gameObject, Prefabs + "/PF_OfficeRichness_All.prefab"); Need(all, "Could not save combined prefab."); owned.Add(all);
                SaveOwned();
                // Single append. Existing furniture, doors, route, controls and 3D remain byte-identical.
                SceneManager.MoveGameObjectToScene(root.gameObject, scene); root.SetParent(owner, true); attached = true;
                Need(root.localPosition.sqrMagnitude < .000001f && Quaternion.Angle(root.localRotation, Quaternion.identity) < .01f, "Unexpected new-root transform.");
                ValidateNew();
                var after = Snapshot(scene);
                Need(before.Count == after.Count && before.All(p => after.ContainsKey(p.Key) && after[p.Key] == p.Value), "An existing scene record changed.");
                Need(oldDetails == owner.Find("11_OfficeDetails").GetComponentsInChildren<MeshRenderer>(true).Length, "Old office details changed.");
                var receipt = new {
                    scene = scene.path, sceneSaved = false, newRoot = PathOf(root), parent = PathOf(owner), parentBefore, parentAfter = Record(owner),
                    originalObjectsUnchanged = true, protectedRecords = before.Count, preservedOfficeDetails = oldDetails, addedProps = sequence,
                    addedColliders = 0, addedScripts = 0, addedLights = 0, addedAnimators = 0,
                    createdRoots = new[] { new { path = PathOf(root), records = Tree(root) } },
                    sourceAssets = Sources.Select(n => new { name = n, path = paths[n] }).ToArray(),
                    assets = owned.Select(AssetDatabase.GetAssetPath).Distinct().OrderBy(p => p).ToArray(),
                    zones = root.Cast<Transform>().Select(t => new { name = t.name, props = t.GetComponentsInChildren<MeshRenderer>(true).Length }).ToArray(), placements, skippedOptional
                };
                Directory.CreateDirectory(Path.GetDirectoryName(Receipt)); File.WriteAllText(Receipt, JsonConvert.SerializeObject(receipt, Formatting.Indented));
                Undo.RegisterCreatedObjectUndo(root.gameObject, "Add office life details"); EditorSceneManager.MarkSceneDirty(scene);
                return "Added " + sequence + " source-asset office richness props. Existing 211 + 73 details unchanged. Scene UNSAVED. " + Receipt;
            }
            catch { if (attached && root) Object.DestroyImmediate(root.gameObject); throw; }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        // All additions stay under 13_OfficeRichness. Existing furniture is read-only.
        static void DressExisting(string zone, Transform existing, Transform g)
        {
            foreach (var r in existing.GetComponentsInChildren<MeshRenderer>(false)) {
                if (r.name.StartsWith("SM_Prop_Table_Conference_", StringComparison.Ordinal)) {
                    FreeOnTop("SM_Prop_Coffee_Tray_01_Full", g, r, .67f);
                    FreeOnTop("SM_Prop_Paper_Pile_03", g, r, .65f);
                    FreeOnTop("SM_Prop_Cup_Pens_01", g, r, .60f);
                    FreeOnTop("SM_Prop_Folder_Holder_02", g, r, .62f);
                }
                if (r.name == "SM_Prop_Desk_01" || r.name == "SM_Prop_Desk_05" || r.name == "SM_Prop_Desk_03") {
                    FreeOnTop("SM_Prop_Cup_Pens_01", g, r, .64f);
                    FreeOnTop("SM_Prop_Cup_Red_01", g, r, .62f);
                    FreeOnTop("SM_Prop_Folder_Holder_02", g, r, .65f);
                }
            }
        }
        static void Cubicle(Transform g, float x, string floorPath, int variant)
        {
            var f = Floor(floorPath); float y = f.bounds.max.y;
            var back = Ground("SM_Prop_CubicalWall_01", g, x, 49.10f, .90f, floorPath);
            for (int side = -1; side <= 1; side += 2) {
                var panel = Put("SM_Prop_CubicalWall_01_Half", g, x + side * .90f, y + .008f, 48.66f, .88f, 90, PathOf(f.transform), "half-height side divider, original route floor support");
                Footprint(panel, f);
                Ground("SM_Prop_CubicalWall_Pillar_01", g, x + side * .90f, 49.10f, .90f, floorPath);
            }
            var desk = Ground("SM_Prop_Desk_04", g, x, 48.20f, .80f, floorPath);
            Ground("SM_Prop_Chair_03", g, x + (variant == 0 ? .38f : -.38f), 47.25f, .78f, floorPath);
            OnTop("SM_Prop_Computer_Setup_02", g, desk, .54f, .64f, .64f);
            OnTop("SM_Prop_Paper_Pile_03", g, desk, .13f, .38f, .58f);
            OnTop("SM_Prop_Folder_Holder_02", g, desk, .16f, .79f, .58f);
            OnTop("SM_Prop_Cup_Pens_01", g, desk, .88f, .78f, .62f);
            OnTop("SM_Prop_Cup_Red_01", g, desk, .84f, .20f, .62f);
            Mount(variant == 0 ? "SM_Prop_Poster_01" : "SM_Prop_Poster_03", g, x - .49f, y + .98f, .31f, .38f, back);
        }
        static void MeetingGraphics(Transform g)
        {
            var boards = owner.Find("02_Meeting").GetComponentsInChildren<MeshRenderer>(false)
                .Where(r => r.name == "SM_Prop_Whiteboard_01").ToArray();
            Need(boards.Length > 0, "Accepted meeting whiteboard missing.");
            foreach (var board in boards) {
                Bounds b = board.bounds;
                // Original printed chart prefab supplies the actual graphics. No custom drawn chart.
                Mount("SM_Prop_Poster_Stocks_01", g, b.center.x, b.center.y, b.size.x * .80f, b.size.y * .72f, board);
            }
        }
        static void CoffeePoint(Transform g, float x, string floorPath)
        {
            var f = Floor(floorPath); float y = f.bounds.max.y;
            var back = Screen(g, x, y, 1.75f, 1.90f, f);
            var counter = Ground("SM_Prop_Kitchen_Counter_01", g, x - .37f, 48.12f, .74f, floorPath);
            var cabinet = Ground("SM_Prop_Kitchen_Cabinet_01", g, x + .37f, 48.12f, .74f, floorPath);
            OnTop("SM_Prop_CoffeeMachine_Dripper_01", g, counter, .50f, .67f, .58f);
            OnTop("SM_Prop_Coffee_Tray_01_Full", g, cabinet, .42f, .47f, .64f);
            OnTop("SM_Prop_Plant_08", g, cabinet, .77f, .76f, .55f);
            Mount("SM_Prop_Sign_Kitchen_01", g, x - .33f, y + 1.52f, .52f, .17f, back);
            Mount("SM_Prop_Poster_03", g, x + .38f, y + 1.42f, .38f, .49f, back);
        }
        static void FilingPoint(Transform g, float x, string floorPath)
        {
            var f = Floor(floorPath); float y = f.bounds.max.y;
            var back = Screen(g, x, y, 1.72f, 1.86f, f);
            var left = Ground("SM_Prop_Cabinets_02", g, x - .30f, 48.08f, .84f, floorPath);
            var right = Ground("SM_Prop_Cabinets_02", g, x + .30f, 48.08f, .84f, floorPath);
            OnTop("SM_Prop_PaperTray_01_Full_01", g, left, .5f, .48f, .65f);
            OnTop("SM_Prop_Folder_Holder_02", g, right, .32f, .52f, .64f);
            OnTop("SM_Prop_Folder_PVC_01", g, right, .70f, .52f, .64f);
            var shelf = Against("SM_Prop_Shelf_Wall_03", g, x, y + 1.02f, back.bounds.min.z - .012f, .88f, back, "mounted archive shelf with source brackets");
            OnTop("SM_Prop_Book_Group_05", g, shelf, .23f, .5f, .63f);
            OnTop("SM_Prop_Folder_PVC_01", g, shelf, .55f, .5f, .62f);
            OnTop("SM_Prop_Folder_PVC_01", g, shelf, .75f, .5f, .62f);
            Mount("SM_Prop_Poster_Stocks_01", g, x, y + 1.66f, .72f, .38f, back);
        }
        static Renderer FreeOnTop(string source, Transform parent, Renderer support, float scale)
        {
            // Try existing desktop free areas; reject unsupported corners of L-shaped desks
            // and space already used by the accepted 211 + 73 props. No forced placement.
            Bounds b = support.bounds;
            var candidates = new[] {
                new Vector2(.10f,.23f), new Vector2(.87f,.21f), new Vector2(.12f,.78f),
                new Vector2(.86f,.76f), new Vector2(.32f,.20f), new Vector2(.72f,.43f),
                new Vector2(.45f,.80f), new Vector2(.54f,.20f)
            };
            var size = Kit(source).GetComponent<MeshFilter>().sharedMesh.bounds.size * scale;
            foreach (Vector2 uv in candidates) {
                float x = Mathf.Lerp(b.min.x, b.max.x, uv.x), z = Mathf.Lerp(b.min.z, b.max.z, uv.y), y;
                try {
                    y = SurfaceY(support, x, z);
                    bool supported = true;
                    foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
                        if (Mathf.Abs(SurfaceY(support, x + sx * size.x * .43f, z + sz * size.z * .43f) - y) > .016f) supported = false;
                    if (!supported) continue;
                }
                catch (InvalidOperationException ex) { if (!ex.Message.StartsWith("No actual upper support face at ", StringComparison.Ordinal)) throw; continue; }
                var test = new Bounds(new Vector3(x, y + .004f + size.y * .5f, z), size);
                test.Expand(new Vector3(.018f,0,.018f));
                if (owner.GetComponentsInChildren<MeshRenderer>(false).Any(r => r != support && r.enabled && r.bounds.Intersects(test))) continue;
                if (root.GetComponentsInChildren<MeshRenderer>(false).Any(r => r.bounds.Intersects(test))) continue;
                return Put(source, parent, x, y + .004f, z, scale, 180, PathOf(support.transform), "verified empty desktop footprint, all contact corners have triangle support");
            }
            skippedOptional.Add(new { source, support = PathOf(support.transform), reason = "No free supported footprint; accepted desktop objects preserved." });
            return null;
        }

        static Renderer Put(string source, Transform parent, float x, float bottom, float z, float scale, float yaw, string anchor, string reason)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Kit(source), parent); go.name = "R" + (++sequence).ToString("D3") + "_" + source;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, yaw, 0)); go.transform.localScale = Vector3.one * scale;
            var r = go.GetComponent<MeshRenderer>(); Bounds b = r.bounds;
            go.transform.position = new Vector3(x - b.center.x, bottom - b.min.y, z - b.center.z);
            placements.Add(new { source, sourcePath = paths[source], path = FuturePath(go.transform), anchor, reason, position = V(go.transform.position), rotation = Q(go.transform.rotation), scale = V(go.transform.localScale) });
            return r;
        }
        static Renderer Ground(string source, Transform parent, float x, float z, float scale, string floorPath)
        {
            var support = Floor(floorPath); var r = Put(source, parent, x, support.bounds.max.y + .008f, z, scale, 180, PathOf(support.transform), "grounded to original terrain top");
            Footprint(r, support); return r;
        }
        static void Footprint(Renderer r, Collider floor)
        { Need(r.bounds.min.x >= floor.bounds.min.x + .02f && r.bounds.max.x <= floor.bounds.max.x - .02f, "Prop extends beyond its support: " + r.name); }
        static BoxCollider Floor(string relative)
        {
            var t = route.Find(relative); Need(t, "Missing original platform " + relative); var b = t.GetComponent<BoxCollider>();
            Need(b && b.enabled && !b.isTrigger && Quaternion.Angle(t.rotation, Quaternion.identity) < .01f, "Invalid original support " + relative); return b;
        }
        static Renderer OnTop(string source, Transform parent, Renderer support, float u, float v, float scale)
        {
            Bounds b = support.bounds;
            float x = Mathf.Lerp(b.min.x, b.max.x, u), z = Mathf.Lerp(b.min.z, b.max.z, v);
            float y = SurfaceY(support, x, z);
            var r = Put(source, parent, x, y + .004f, z, scale, 180,
                AnchorPath(support.transform), "fixed tabletop prop with full footprint and four-corner triangle support");
            Bounds p = r.bounds;
            Need(p.min.x >= b.min.x + .001f && p.max.x <= b.max.x - .001f &&
                 p.min.z >= b.min.z + .001f && p.max.z <= b.max.z - .001f,
                 "Fixed tabletop prop extends beyond support bounds: " + r.name + " on " + support.name);
            // Five samples: center was checked above; all four footprint corners must also
            // meet an actual upward-facing support triangle at approximately the same height.
            foreach (float px in new[] { p.min.x + .002f, p.max.x - .002f })
                foreach (float pz in new[] { p.min.z + .002f, p.max.z - .002f })
                    Need(Mathf.Abs(SurfaceY(support, px, pz) - y) <= .016f,
                        "Fixed tabletop prop corner lacks coplanar support: " + r.name);
            Bounds clearance = p;
            clearance.Expand(new Vector3(.008f, -.002f, .008f));
            foreach (var other in root.GetComponentsInChildren<MeshRenderer>(false)) {
                if (other == r || other == support) continue;
                Need(!other.bounds.Intersects(clearance),
                    "Fixed tabletop props overlap: " + r.name + " and " + other.name);
            }
            return r;
        }

        // Retained optional helper; no fixed layout relies on it. Irregular existing desks may have a real opening
        // at the requested point; omit that optional item rather than inventing support.
        static Renderer TryOnTop(string source, Transform parent, Renderer support, float u, float v, float scale)
        {
            Bounds b = support.bounds; float x = Mathf.Lerp(b.min.x, b.max.x, u), z = Mathf.Lerp(b.min.z, b.max.z, v);
            float y;
            try { y = SurfaceY(support, x, z); }
            catch (InvalidOperationException ex) {
                if (!ex.Message.StartsWith("No actual upper support face at ", StringComparison.Ordinal)) throw;
                skippedOptional.Add(new { source, sourcePath = paths[source], support = AnchorPath(support.transform), u, v, x, z, reason = ex.Message });
                return null;
            }
            return Put(source, parent, x, y + .004f, z, scale, 180, AnchorPath(support.transform), "optional desk item with exact triangle support");
        }
        static Renderer Screen(Transform parent, float x, float bottom, float width, float height, Collider support)
        {
            var r = Face("SM_Bld_FeatureWall_Wood_01", parent, x, bottom + height * .5f, 49.34f, width, height, PathOf(support.transform), "floor-supported timber service panel");
            Footprint(r, support); return r;
        }
        static Renderer Against(string source, Transform parent, float x, float bottom, float backZ, float scale, Renderer support, string reason)
        {
            float depth = Kit(source).GetComponent<MeshFilter>().sharedMesh.bounds.size.z * scale;
            var r = Put(source, parent, x, bottom, backZ - depth * .5f, scale, 180, AnchorPath(support.transform), reason);
            Need(r.bounds.min.x >= support.bounds.min.x - .015f && r.bounds.max.x <= support.bounds.max.x + .015f, "Wall shelf exceeds supporting panel."); return r;
        }
        static Renderer Mount(string source, Transform parent, float x, float y, float width, float height, Renderer support)
        { return Face(source, parent, x, y, support.bounds.min.z - .008f, width, height, AnchorPath(support.transform), "mounted on visible supporting panel"); }
        static Renderer Wall(string source, Transform parent, float x, float y, float width, float height, string zone)
        {
            var support = owner.Find(zone).GetComponentsInChildren<MeshRenderer>(false).Where(r => r.name.Contains("_UpperWall_") || r.name.Contains("_LowerWall_"))
                .Where(r => r.bounds.min.x <= x - width * .5f && r.bounds.max.x >= x + width * .5f && r.bounds.min.y <= y - height * .5f && r.bounds.max.y >= y + height * .5f)
                .OrderBy(r => r.bounds.min.z).FirstOrDefault();
            Need(support, "No opaque wall supports " + source + " at " + x + "," + y + ". Do not mount on a window.");
            return Mount(source, parent, x, y, width, height, support);
        }
        // backZ is the back surface: imported +Z-facing assets are turned toward the -Z game camera.
        static Renderer Face(string source, Transform parent, float x, float y, float backZ, float width, float height, string anchor, string reason)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Kit(source), parent); go.name = "R" + (++sequence).ToString("D3") + "_" + source;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 180, 0)); go.transform.localScale = Vector3.one;
            var r = go.GetComponent<MeshRenderer>(); Bounds b = r.bounds; Need(b.size.x > .001f && b.size.y > .001f, "Cannot face-fit " + source);
            float sx = width / b.size.x, sy = height / b.size.y; go.transform.localScale = new Vector3(sx, sy, Mathf.Min(sx, sy)); b = r.bounds;
            go.transform.position = new Vector3(x - b.center.x, y - b.center.y, backZ - b.max.z);
            placements.Add(new { source, sourcePath = paths[source], path = FuturePath(go.transform), anchor, reason, position = V(go.transform.position), rotation = Q(go.transform.rotation), scale = V(go.transform.localScale) }); return r;
        }
        static float SurfaceY(Renderer renderer, float x, float z)
        {
            var filter = renderer.GetComponent<MeshFilter>(); Need(filter && filter.sharedMesh && filter.sharedMesh.isReadable, "Readable support mesh required " + renderer.name);
            Mesh mesh = filter.sharedMesh; Vector3[] v = mesh.vertices; int[] t = mesh.triangles; float best = float.NegativeInfinity;
            for (int i = 0; i < t.Length; i += 3) {
                Vector3 a = filter.transform.TransformPoint(v[t[i]]), b = filter.transform.TransformPoint(v[t[i + 1]]), c = filter.transform.TransformPoint(v[t[i + 2]]);
                Vector3 normal = Vector3.Cross(b - a, c - a); if (normal.y <= .000001f || normal.normalized.y < .80f) continue;
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < .0000001f) continue;
                float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
                float w = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d; float k = 1 - u - w;
                if (u >= -.002f && w >= -.002f && k >= -.002f) best = Mathf.Max(best, u * a.y + w * b.y + k * c.y);
            }
            Need(!float.IsNegativeInfinity(best), "No actual upper support face at " + renderer.name + " x=" + x + " z=" + z); return best;
        }
        static GameObject Kit(string name)
        {
            GameObject value; if (kits.TryGetValue(name, out value)) return value;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(paths[name]); var combine = new List<CombineInstance>(); var slots = new List<Material>();
            foreach (var f in source.GetComponentsInChildren<MeshFilter>(true)) {
                var r = f.GetComponent<MeshRenderer>(); if (!r || !r.enabled || !f.sharedMesh || !Active(f.transform, source.transform)) continue;
                Material[] sourceSlots = r.sharedMaterials;
                bool repeatSingle = sourceSlots.Length == 1 && sourceSlots[0] != null;
                Need(repeatSingle || sourceSlots.Length >= f.sharedMesh.subMeshCount, "Source material-slot mismatch " + name);
                // Some stock cable meshes use one valid atlas material across two submeshes.
                // Preserve both submeshes/UVs and repeat only that explicit single source slot.
                for (int i = 0; i < f.sharedMesh.subMeshCount; i++) { combine.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = i, transform = source.transform.worldToLocalMatrix * f.transform.localToWorldMatrix }); slots.Add(Material(sourceSlots[repeatSingle ? 0 : i])); }
            }
            Need(combine.Count > 0, "No static source pieces " + name);
            var mesh = new Mesh { name = "Richness_" + name, indexFormat = IndexFormat.UInt32 }; mesh.CombineMeshes(combine.ToArray(), false, true); mesh.RecalculateBounds();
            string mp = Art + "/Meshes/" + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
            if (old) { EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); mesh = old; } else AssetDatabase.CreateAsset(mesh, mp); owned.Add(mesh);
            var temp = new GameObject(name); SceneManager.MoveGameObjectToScene(temp, root.gameObject.scene);
            try {
                temp.AddComponent<MeshFilter>().sharedMesh = mesh; var renderer = temp.AddComponent<MeshRenderer>(); renderer.sharedMaterials = slots.ToArray(); Configure(renderer);
                value = PrefabUtility.SaveAsPrefabAsset(temp, Prefabs + "/Kit/PF_Richness_" + name + ".prefab"); Need(value, "Could not save kit " + name);
                owned.Add(value); kits.Add(name, value); return value;
            } finally { Object.DestroyImmediate(temp); }
        }
        static Material Material(Material source)
        {
            Need(source, "Missing source material."); Material result; if (materials.TryGetValue(source, out result)) return result;
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source)); string p = Art + "/Materials/M_Richness_" + source.name + "_" + guid.Substring(0, 8) + ".mat";
            result = AssetDatabase.LoadAssetAtPath<Material>(p); if (!result) { result = new Material(Shader.Find("MirrorOfLife/ChildTownPalette")); AssetDatabase.CreateAsset(result, p); }
            result.shader = Shader.Find("MirrorOfLife/ChildTownPalette"); result.shaderKeywords = new string[0];
            string tex = new[] { "_Albedo_Map", "_BaseMap", "_MainTex" }.FirstOrDefault(n => source.HasProperty(n) && source.GetTexture(n));
            result.SetTexture("_BaseMap", tex == null ? null : source.GetTexture(tex));
            if (tex != null) { result.SetTextureScale("_BaseMap", source.GetTextureScale(tex)); result.SetTextureOffset("_BaseMap", source.GetTextureOffset(tex)); }
            Color color = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
            result.SetColor("_BaseColor", color * new Color(1f, .988f, .962f, 1f)); result.SetFloat("_Haze", .025f); result.SetFloat("_WorldBrick", 0);
            result.SetShaderPassEnabled("ShadowCaster", false); result.enableInstancing = true; EditorUtility.SetDirty(result); owned.Add(result); materials.Add(source, result); return result;
        }
        static void Configure(Renderer r)
        { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; }
        static void AddKeepout(Collider collider)
        { if (!collider) return; Bounds b = collider.bounds; b.Expand(new Vector3(.42f, .20f, 0)); keepouts.Add(b); }
        static void ValidateNew()
        {
            // New geometry must not intersect older furniture in 3D. Projected overlap
            // at a different depth is the intended layered composition.
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) {
                foreach (var old in owner.GetComponentsInChildren<MeshRenderer>(false)) {
                    if (!old.enabled || old.transform.IsChildOf(root)) continue;
                    // Floors/walls are existing support. Exact support contact has .004-.008 clearance.
                    Bounds a = r.bounds, b = old.bounds; a.Expand(-.012f); b.Expand(-.012f);
                    Need(!a.Intersects(b), "New detail intersects existing art: " + r.name + " vs " + PathOf(old.transform));
                }
            }
            foreach (var c in root.GetComponentsInChildren<Component>(true)) Need(c && (c is Transform || c is MeshFilter || c is MeshRenderer), "New details must be pure static visuals.");
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) {
                Need(r.bounds.min.z > 44 && r.bounds.max.z < 52, "Decoration outside reserved background depth: " + r.name);
                Need(r.shadowCastingMode == ShadowCastingMode.Off && !r.receiveShadows && r.sharedMaterials.All(m => m), "Invalid renderer " + r.name);
                foreach (Bounds k in keepouts) Need(!(r.bounds.min.x < k.max.x && r.bounds.max.x > k.min.x && r.bounds.min.y < k.max.y && r.bounds.max.y > k.min.y), "Decoration enters gate/plate screen-space clearance: " + r.name);
            }
        }
        static Dictionary<int, string> Snapshot(Scene scene)
        {
            var data = new Dictionary<int, string>();
            foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => !root || (t != root && !t.IsChildOf(root)))) {
                data.Add(t.gameObject.GetInstanceID(), EditorJsonUtility.ToJson(t.gameObject));
                foreach (var c in t.GetComponents<Component>()) { Need(c, "Missing existing component."); JObject raw = JObject.Parse(EditorJsonUtility.ToJson(c)); if (c == owner) Payload(raw).Remove("m_Children"); data.Add(c.GetInstanceID(), raw.ToString(Formatting.None)); }
            }
            return data;
        }
        static JObject Record(Object o)
        {
            JObject refs = new JObject(); var it = new SerializedObject(o).GetIterator();
            while (it.Next(true)) if (it.propertyType == SerializedPropertyType.ObjectReference) {
                Object target = it.objectReferenceValue; string value = "null";
                if (target) { string guid; long id; var c = target as Component; var go = target as GameObject;
                    if (EditorUtility.IsPersistent(target) && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out guid, out id)) value = "asset:" + AssetDatabase.GetAssetPath(target) + "#" + guid + ":" + id;
                    else if (c || go) value = "scene:" + Key(target); else value = target.GetType().FullName + ":" + target.name;
                }
                refs[it.propertyPath] = value;
            }
            return new JObject { ["raw"] = JObject.Parse(EditorJsonUtility.ToJson(o)), ["refs"] = refs };
        }
        static JObject Tree(Transform t)
        { var result = new JObject(); foreach (Transform child in t.GetComponentsInChildren<Transform>(true)) { result.Add(Key(child.gameObject), Record(child.gameObject)); foreach (var c in child.GetComponents<Component>()) result.Add(Key(c), Record(c)); } return result; }
        static string Key(Object o)
        { var c = o as Component; return c ? PathOf(c.transform) + "::" + c.GetType().FullName + "[" + Array.IndexOf(c.GetComponents(c.GetType()), c) + "]" : PathOf(((GameObject)o).transform) + "::GameObject"; }
        static JObject Payload(JObject raw) { return raw.Count == 1 && raw.Properties().First().Value is JObject ? (JObject)raw.Properties().First().Value : raw; }
        static string PathOf(Transform t)
        {
            string segment = t.name; if (t.parent) { var same = t.parent.Cast<Transform>().Where(c => c.name == t.name).ToArray(); if (same.Length > 1) segment += "[" + Array.IndexOf(same, t) + "]"; }
            return t.parent ? PathOf(t.parent) + "/" + segment : segment;
        }
        static string FuturePath(Transform t) { return OwnerPath + "/" + DetailName + "/" + AnimationUtility.CalculateTransformPath(t, root); }
        static string AnchorPath(Transform t) { return t == root || t.IsChildOf(root) ? FuturePath(t) : PathOf(t); }
        static Transform Find(Scene scene, string path) { string[] parts = path.Split('/'); Transform t = scene.GetRootGameObjects().Single(g => g.name == parts[0]).transform; for (int i = 1; i < parts.Length; i++) { t = t.Find(parts[i]); Need(t, "Missing " + path); } return t; }
        static Transform Group(string name, Transform parent) { var g = new GameObject(name); g.transform.SetParent(parent, false); return g.transform; }
        static bool Active(Transform t, Transform stop) { for (var p = t; p; p = p.parent) { if (!p.gameObject.activeSelf) return false; if (p == stop) break; } return true; }
        static void SaveOwned() { foreach (Object o in owned) { string p = AssetDatabase.GetAssetPath(o); Need(p.StartsWith(Art + "/", StringComparison.Ordinal) || p.StartsWith(Prefabs + "/", StringComparison.Ordinal), "Refusing non-task asset save."); AssetDatabase.SaveAssetIfDirty(o); } }
        static void Folder(string p) { if (AssetDatabase.IsValidFolder(p)) return; int slash = p.LastIndexOf('/'); Need(slash > 0, "Invalid asset folder."); Folder(p.Substring(0, slash)); AssetDatabase.CreateFolder(p.Substring(0, slash), p.Substring(slash + 1)); }
        static float[] V(Vector3 v) { return new[] { v.x, v.y, v.z }; }
        static float[] Q(Quaternion q) { return new[] { q.x, q.y, q.z, q.w }; }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
