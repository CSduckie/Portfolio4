using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Incremental pass for the authored town; does not rebuild the room or town layout.
    public static class ChildTownPlayabilityRevision
    {
        public const string Output = "Documentation/Verification/ChildTownRevision_20261022";
        public const string BookPrefab = "Assets/_MirrorOfLife/Prefabs/World/PF_ChildBookGate.prefab";
        const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;
        static Transform level, town, revision;
        static void Record(Object value)
        {
            EditorUtility.SetDirty(value);
            if (PrefabUtility.IsPartOfPrefabInstance(value)) PrefabUtility.RecordPrefabInstancePropertyModifications(value);
        }
        static object Call(Type type, string method, params object[] args)
        {
            try { return type.GetMethod(method, Flags).Invoke(null, args); }
            catch (TargetInvocationException e) { throw e.InnerException ?? e; }
        }
        static object Art(string method, params object[] args) { return Call(typeof(ChildTownLevelIntegration), method, args); }
        static Material Mat(string name, Color color) { return (Material)Art("Solid", "Revision_" + name, color); }
        static Transform Require(Transform parent, string path)
        {
            var value = parent.Find(path);
            if (!value) throw new InvalidOperationException("Missing authored object: " + path);
            return value;
        }
        static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            if (rs.Length == 0) throw new InvalidOperationException("No renderers: " + go.name);
            var bounds = rs[0].bounds;
            foreach (var r in rs.Skip(1)) bounds.Encapsulate(r.bounds);
            return bounds;
        }
        static GameObject Cube(Transform parent, string name, Vector3 local, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.layer = level.gameObject.layer;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false); go.transform.localPosition = local; go.transform.localScale = size;
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }
        static void MoveX(Transform t, float x) { var p = t.position; p.x = x; t.position = p; Record(t); }
        static GameObject MakeBookPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(BookPrefab);
            if (existing) return existing;
            var root = new GameObject("PF_ChildBookGate"); root.layer = level.gameObject.layer;
            var cover = Mat("Book_Cover", new Color(.49f, .17f, .19f));
            var pages = Mat("Book_Pages", new Color(.94f, .87f, .67f));
            var gold = Mat("Book_Gold", new Color(.91f, .66f, .25f));
            // Upright book seen along its spine: matches the existing thin door silhouette.
            Cube(root.transform, "Pages", Vector3.zero, new Vector3(.16f, 1.84f, 1.10f), pages);
            Cube(root.transform, "Cover_Left", new Vector3(-.10f, 0, 0), new Vector3(.04f, 2, 1.2f), cover);
            Cube(root.transform, "Cover_Right", new Vector3(.10f, 0, 0), new Vector3(.04f, 2, 1.2f), cover);
            Cube(root.transform, "Spine", new Vector3(0, 0, -.585f), new Vector3(.24f, 2, .06f), cover);
            foreach (float y in new[] { -.82f, -.70f, .70f, .82f })
                Cube(root.transform, "Gold_Spine_Band", new Vector3(0, y, -.622f), new Vector3(.245f, .035f, .018f), gold);
            Cube(root.transform, "Spine_Title_Panel", new Vector3(0, .22f, -.621f), new Vector3(.145f, .30f, .016f), gold);
            Cube(root.transform, "Spine_Title_Inset", new Vector3(0, .22f, -.633f), new Vector3(.105f, .24f, .010f), cover);
            var emblem = Cube(root.transform, "Spine_Emblem", new Vector3(0, -.24f, -.623f), new Vector3(.065f, .065f, .016f), gold);
            emblem.transform.localRotation = Quaternion.Euler(0, 0, 45);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, BookPrefab);
            Object.DestroyImmediate(root); return prefab;
        }
        static void ReplaceGates()
        {
            var prefab = MakeBookPrefab();
            for (int i = 0; i < 2; i++)
            {
                string suffix = ((char)('A' + i)).ToString();
                var door = Require(level, "Section_0" + (i + 1) + "/Door_" + suffix).GetComponent<LockedDoor>();
                var old = Require(town, "Gate_" + suffix);
                // Keep the named root and its sibling index; only replace this gate's artwork.
                if (!old.Find("BookVisual"))
                {
                    foreach (Transform child in old.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
                    foreach (var r in old.GetComponents<Renderer>()) Object.DestroyImmediate(r);
                    foreach (var m in old.GetComponents<MeshFilter>()) Object.DestroyImmediate(m);
                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old);
                    visual.name = "BookVisual"; visual.transform.localPosition = Vector3.zero;
                    visual.transform.localRotation = Quaternion.identity; visual.transform.localScale = Vector3.one;
                    Record(visual); Record(visual.transform);
                }
                GameObject gate = old.gameObject;
                var b = door.solidCollider.bounds;
                gate.transform.position = new Vector3(b.center.x, b.center.y, 39.55f);
                gate.transform.rotation = Quaternion.identity; gate.transform.localScale = new Vector3(1, b.size.y / 2, 1);
                gate.SetActive(true); Record(gate); Record(gate.transform);
                foreach (var r in door.closedVisuals) if (r && !r.transform.IsChildOf(gate.transform)) { r.enabled = false; Record(r); }
                var edge = town.Find("Gate_Closed_Indicator_" + i); if (edge) { edge.gameObject.SetActive(false); Record(edge.gameObject); }
                door.closedVisuals = gate.GetComponentsInChildren<Renderer>(true); Record(door);
            }
        }
        static void MarketCheckpoint(GameSession session)
        {
            var t = level.Find("Checkpoint_TownMarket");
            if (!t)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_MirrorOfLife/Prefabs/World/PF_Checkpoint.prefab");
                if (!prefab) throw new InvalidOperationException("Checkpoint prefab missing");
                t = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, level)).transform; t.name = "Checkpoint_TownMarket";
            }
            t.position = new Vector3(233.1f, 0, 40); t.rotation = Quaternion.identity; t.localScale = Vector3.one;
            foreach (var child in t.GetComponentsInChildren<Transform>(true)) { child.gameObject.layer = level.gameObject.layer; Record(child.gameObject); }
            var point = t.GetComponent<CheckpointPoint>();
            point.session = session; point.ageMask = 1; point.useCurrentPuzzle = false; point.puzzleId = "level1_blocks"; point.requireGrounded = true;
            if (!point.respawnPoint) { var r = new GameObject("RespawnPoint"); r.transform.SetParent(t, false); point.respawnPoint = r.transform; }
            point.respawnPoint.position = new Vector3(233.1f, .06f, 40); Record(point.respawnPoint);
            var trigger = point.GetComponent<BoxCollider>(); trigger.enabled = true; trigger.isTrigger = true; trigger.center = new Vector3(0, .9f, 0); trigger.size = new Vector3(1.8f, 2, 1.4f); Record(trigger);
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { r.enabled = false; Record(r); }
            var marker = Cube(revision, "Checkpoint_TownMarket_Marker", new Vector3(233.1f, .1f, 38.88f), new Vector3(.28f, .12f, .08f), Mat("Checkpoint", new Color(.95f, .67f, .22f)));
            point.indicators = new[] { marker.GetComponent<Renderer>() }; point.inactiveColor = new Color(.95f, .67f, .22f); point.activeColor = new Color(.36f, .9f, .65f);
            Record(point); Record(t); Record(t.gameObject);
        }
        static void ExtendEnd(GameSession session)
        {
            var sunny = Require(town, "_SunnyPass");
            var school = Require(sunny, "LittleOakSchool_Blender");
            float shift = 286f - school.position.x;
            MoveX(school, 286f);
            foreach (string name in new[] { "School_GroundedFoundation", "School_LawnLip" })
            { var t = sunny.Find(name); if (t) MoveX(t, t.position.x + shift); }
            if (Mathf.Abs(shift) > .001f)
            {
                foreach (Transform t in town)
                    if (t.position.x >= 278 && t.position.x <= 285 &&
                        (t.name.StartsWith("PotPlant_") || t.name.StartsWith("Fence_") || t.name.StartsWith("Tree_"))) MoveX(t, t.position.x + shift);
                foreach (string name in new[] { "Bush_284.7", "Flowers_280.3", "Garden_Hedge_281", "School_Flag_Left", "School_Flag_Right" })
                { var t = sunny.Find(name); if (t) MoveX(t, t.position.x + shift); }
            }
            // SchoolPass deliberately put this fence just left of the old platform edge.
            // Address it explicitly rather than omitting it from the >=278 scenery range.
            foreach (Transform t in town)
                if (t.name == "Fence_White_Straight_01" && Mathf.Abs(t.position.y - 3f) < .02f &&
                    (Mathf.Abs(t.position.x - 277.35f) < .02f || Mathf.Abs(t.position.x - 283.35f) < .02f)) MoveX(t, 283.35f);
            MoveX(Require(level, "Section_02/SchoolNPC"), 289f);
            MoveX(Require(town, "Teacher_Synty_Static"), 289f);
            var hint = level.Find("Section_02/SchoolHint"); if (hint) MoveX(hint, 287.5f);
            foreach (Transform t in town) if (t.name == "Signboard_E / HAND IN WAND" || t.name == "Lettering_E / HAND IN WAND") MoveX(t, 288.8f);
            var platform = Require(level, "Section_02/SchoolPlatform");
            platform.position = new Vector3(285, 1, 40); platform.localScale = new Vector3(14, 4, 2); Record(platform);
            MoveX(Require(level, "RightBoundary"), 292.5f);
            var controller = level.GetComponent<LevelOneController>(); controller.cameraMaxX = 292; Record(controller);
            session.presentation.levelMaxX = 292; Record(session.presentation);
            var bounds = session.presentation.cameraRig.sideVirtualCamera.GetComponent<ChildTownCameraBounds>();
            bounds.horizontalBounds = new Vector2(168, 292); Record(bounds);
            // Append new terrain art; the existing meshes encode world vertices and must not be stretched.
            Art("Fit", "Environment/SM_Env_Concrete_Base_01", "EndExtension_Solid", new Bounds(new Vector3(288, 1, 40), new Vector3(8, 4, 2)), Quaternion.identity);
            Call(typeof(ChildTownSunnyPass), "Road", 284f, 292f, 3f, "EndExtension");
            Call(typeof(ChildTownSunnyPass), "FillBrickBelow", 284f, 292f, 3f, "EndExtension");
            Cube(revision, "EndExtension_WalkEdge", new Vector3(288, 2.965f, 38.962f), new Vector3(8, .07f, .035f), Mat("EndCurb", new Color(.93f, .87f, .71f)));
        }
        static void GroundBackground()
        {
            var root = Require(town, "_SunnyPass/_BackgroundParallax");
            for (int n = 0; n < 2; n++)
            {
                var layer = Require(root, n == 0 ? "02_FarNeighborhood" : "03_BackStreet");
                var ground = Require(layer, n == 0 ? "FarNeighborhoodGround" : "BackStreetGround");
                float top = ground.GetComponent<Renderer>().bounds.max.y;
                var houses = layer.Cast<Transform>().Where(t => t.name.StartsWith(n == 0 ? "Far_House_" : "Backstreet_House_")).ToArray();
                foreach (var house in houses)
                {
                    int index; if (!int.TryParse(house.name.Substring(house.name.LastIndexOf('_') + 1), out index)) continue;
                    int kind = n == 0 ? (index * 3 + 1) % 8 : index % 8;
                    bool hasTallSkirt = kind == 0 || kind == 1 || kind == 3 || kind == 4;
                    var b = BoundsOf(house.gameObject);
                    float floor = top - (hasTallSkirt ? b.size.y * .14f : .025f);
                    house.position += Vector3.up * (floor - b.min.y); Record(house);
                }
                // A foreground edge of the same parallax ground buries the native house skirts.
                // It is pure scenery behind gameplay Z40, never a collider across a playable pit.
                var p = ground.position; p.z = n == 0 ? 52.32f : 50.72f; ground.position = p; Record(ground);
            }
        }
        [MenuItem("Mirror Of Life/Art/Apply Child Town Playability Revision")]
        static void ApplyFromMenu() { Debug.Log(Apply()); }
        public static string Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "Level1TestScene") throw new InvalidOperationException("Level1TestScene required");
            var session = Object.FindFirstObjectByType<GameSession>();
            level = Require(session.side.transform.parent, "Level01_Child"); town = Require(level.parent, "_ChildTown_Level01");
            var old = town.Find("_PlayabilityRevision"); if (old) Object.DestroyImmediate(old.gameObject);
            revision = new GameObject("_PlayabilityRevision").transform; revision.SetParent(town, false);
            var type = typeof(ChildTownLevelIntegration);
            object oldRoot = type.GetField("root", Flags).GetValue(null), oldLevel = type.GetField("level", Flags).GetValue(null);
            try
            {
                type.GetField("root", Flags).SetValue(null, revision); type.GetField("level", Flags).SetValue(null, level);
                var vending = town.Find("VendingMachine_01"); if (vending) { vending.gameObject.SetActive(false); Record(vending.gameObject); }
                ReplaceGates(); MarketCheckpoint(session); ExtendEnd(session); GroundBackground();
                Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed");
                return "Saved Level1: book gates, Market checkpoint, school +6, end +8, grounded parallax.";
            }
            finally { type.GetField("root", Flags).SetValue(null, oldRoot); type.GetField("level", Flags).SetValue(null, oldLevel); }
        }
    }
}
