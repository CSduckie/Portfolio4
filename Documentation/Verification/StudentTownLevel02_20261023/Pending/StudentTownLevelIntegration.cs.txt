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
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Incremental artwork only. Does not rebuild the authored student route or room.
    public static class StudentTownLevelIntegration
    {
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity";
        public const string Art = "Assets/_MirrorOfLife/Art/StudentTown";
        public const string Prefabs = "Assets/_MirrorOfLife/Prefabs/Levels/Level02/StudentTown";
        public const string Output = "Documentation/Verification/StudentTownLevel02_20261023";
        const string RootName = "_StudentTown_Level02", Kit = "Assets/Synty/PolygonTown/Prefabs/";
        static Transform root, level, world;
        static GameSession session;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static readonly HashSet<Renderer> mutableRenderers = new HashSet<Renderer>();
        static readonly List<string> sources = new List<string>();
        static readonly Color Cream = new Color(.96f, .89f, .72f), Teal = new Color(.15f, .30f, .32f);
        sealed class RendererState { public Renderer value; public bool enabled; public Material[] materials; }
        static void Record(Object value) { EditorUtility.SetDirty(value); if (PrefabUtility.IsPartOfPrefabInstance(value)) PrefabUtility.RecordPrefabInstancePropertyModifications(value); }
        static void Folder(string path) { if (AssetDatabase.IsValidFolder(path)) return; int i = path.LastIndexOf('/'); Folder(path.Substring(0, i)); AssetDatabase.CreateFolder(path.Substring(0, i), path.Substring(i + 1)); }
        static string PathOf(Transform t) { return t.parent ? PathOf(t.parent) + "/" + t.name : t.name; }
        static Transform Require(Transform parent, string path) { var t = parent.Find(path); if (!t) throw new InvalidOperationException("Missing authored object: " + path); return t; }
        static bool Ours(Transform t) { while (t) { if (t.name.StartsWith(RootName, StringComparison.Ordinal)) return true; t = t.parent; } return false; }
        static Transform NewGroup(string name, Transform parent) { var go = new GameObject(name); go.layer = level.gameObject.layer; go.transform.SetParent(parent, false); return go.transform; }
        static Bounds BoundsOf(GameObject go) { var rs = go.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToArray(); if (rs.Length == 0) throw new InvalidOperationException("No visible mesh: " + go.name); var b = rs[0].bounds; foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds); return b; }

        static Material Material(string name, Color color, float haze = 0)
        {
            string path = Art + "/Materials/M_StudentTown_" + name + ".mat";
            var value = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!value) { value = new Material(Shader.Find("MirrorOfLife/ChildTownPalette")); AssetDatabase.CreateAsset(value, path); }
            value.SetTexture("_BaseMap", null); value.SetColor("_BaseColor", color); value.SetFloat("_Haze", haze); value.SetFloat("_WorldBrick", 0); Record(value); return value;
        }
        static Material Palette(Material source, float haze)
        {
            if (!source) throw new InvalidOperationException("Native asset has a missing material.");
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
            string name = source.name.Replace('/', '_') + "_" + (guid.Length > 8 ? guid.Substring(0, 8) : guid) + "_H" + Mathf.RoundToInt(haze * 100);
            Material value; if (cache.TryGetValue(name, out value)) return value;
            string path = Art + "/Materials/M_StudentTown_" + name + ".mat";
            value = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!value) { value = new Material(Shader.Find("MirrorOfLife/ChildTownPalette")); AssetDatabase.CreateAsset(value, path); }
            string prop = source.HasProperty("_Albedo_Map") ? "_Albedo_Map" : source.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
            value.SetTexture("_BaseMap", source.HasProperty(prop) ? source.GetTexture(prop) : null);
            if (source.HasProperty(prop)) { value.SetTextureScale("_BaseMap", source.GetTextureScale(prop)); value.SetTextureOffset("_BaseMap", source.GetTextureOffset(prop)); }
            bool brick = source.name == "Generic_Brick";
            value.SetColor("_BaseColor", brick ? new Color(1.25f, 1.22f, 1.16f) : source.name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 ? new Color(.55f, .75f, .80f) : Color.white);
            value.SetFloat("_WorldBrick", brick ? 1 : 0); value.SetFloat("_Haze", haze); Record(value); cache[name] = value; return value;
        }
        static void ConfigureRenderer(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        static GameObject Native(string asset, string name, Transform parent, float haze)
        {
            string path = asset.StartsWith("Assets/", StringComparison.Ordinal) ? asset : Kit + asset + ".prefab";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (!source) throw new InvalidOperationException("Missing native prefab: " + path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source); PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name; go.transform.SetParent(parent, false);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = level.gameObject.layer;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true)) if (c) Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterials = r.sharedMaterials.Select(m => Palette(m, haze)).ToArray(); ConfigureRenderer(r); }
            sources.Add(path); return go;
        }
        // Height fitted uniformly, then only depth compressed to remain inside the existing far plane.
        static GameObject Place(string asset, string name, Transform parent, float x, float floor, float z, float height, float angle = 180, float haze = .04f)
        {
            var go = Native(asset, name, parent, haze); go.transform.rotation = Quaternion.Euler(0, angle, 0);
            var b = BoundsOf(go); go.transform.localScale *= height / Mathf.Max(.001f, b.size.y); b = BoundsOf(go);
            float depthLimit = haze >= .3f ? .65f : Mathf.Min(4f, 54.7f - z);
            if (b.size.z > depthLimit) { var v = Quaternion.Inverse(go.transform.rotation) * new Vector3(1, 1, depthLimit / b.size.z); go.transform.localScale = Vector3.Scale(go.transform.localScale, new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z))); }
            b = BoundsOf(go); go.transform.position += new Vector3(x - b.center.x, floor - b.min.y, z - b.min.z); return go;
        }
        static GameObject Fit(string asset, string name, Transform parent, Bounds target)
        {
            var go = Native(asset, name, parent, 0); var b = BoundsOf(go);
            go.transform.localScale = new Vector3(target.size.x / b.size.x, target.size.y / b.size.y, target.size.z / b.size.z);
            b = BoundsOf(go); go.transform.position += target.center - b.center; return go;
        }
        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.layer = level.gameObject.layer;
            Object.DestroyImmediate(go.GetComponent<Collider>()); go.transform.SetParent(parent, false); go.transform.position = position; go.transform.localScale = size;
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = material; ConfigureRenderer(r); return go;
        }
        static void Sign(string name, string text, Transform parent, float x, float y, float z, float width, float fontSize = .055f)
        {
            float height = text.Contains("\n") ? .78f : .48f;
            Box(name + "_Board", parent, new Vector3(x, y, z), new Vector3(width, height, .055f), Material("SignTeal", Teal));
            Box(name + "_Trim", parent, new Vector3(x, y - height / 2 + .018f, z - .033f), new Vector3(width, .036f, .025f), Material("SignCream", Cream));
            var t = NewGroup(name + "_Chinese", parent); t.position = new Vector3(x, y, z - .042f);
            var label = t.gameObject.AddComponent<TextMesh>(); label.text = text; label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.fontSize = 64;
            // Existing ChildhoodRoomChinese owns the actual Chinese font at runtime.
            label.characterSize = Mathf.Min(fontSize, (width - .30f) / (6.4f * Mathf.Max(1, text.Split('\n').Max(line => line.Length))));
            label.color = Cream; var renderer = label.GetComponent<Renderer>(); renderer.sharedMaterial = label.font.material; ConfigureRenderer(renderer);
        }
        static bool StaticTerrain(BoxCollider c)
        {
            if (!c || c.isTrigger || !c.enabled || !c.gameObject.activeInHierarchy) return false;
            var p = c.transform.parent; string n = c.name;
            return (p == level.Find("01_UpperDrawingRoute") && n.StartsWith("Upper_", StringComparison.Ordinal)) ||
                (p == level.Find("02_LowerDrawingRoute") && n.StartsWith("Lower_", StringComparison.Ordinal)) ||
                (p == level.Find("RouteConnection") && n.StartsWith("Descent_", StringComparison.Ordinal)) || (p == level && n == "AdultArrivalFloor");
        }
        static void Terrain(BoxCollider[] solids)
        {
            var group = NewGroup("00_Terrain", root);
            var coping = Material("WarmCoping", new Color(.87f, .81f, .67f));
            var road = Material("Pavement", new Color(.40f, .44f, .45f));
            var marking = Material("PavementMarking", Cream);
            foreach (var collider in solids)
            {
                var b = collider.bounds; string id = collider.name; var original = collider.GetComponent<Renderer>(); if (original) { original.enabled = false; Record(original); }
                // Keep the exact solid silhouette, including detached blocks and the 1.62m underpasses.
                Box(id + "_Body", group, b.center, b.size, Material("StoneBody", new Color(.62f, .56f, .45f)));
                float bottom = b.min.y < -.9f ? -10f : b.min.y;
                for (float x = b.min.x; x < b.max.x - .001f; x += 2.5f)
                {
                    float w = Mathf.Min(2.5f, b.max.x - x), h = b.max.y - bottom - .11f;
                    if (h > .001f) Fit("Assets/Synty/PolygonGeneric/Prefabs/Base/SM_Bld_Base_Wall_01.prefab", id + "_Brick_" + Mathf.RoundToInt((x-b.min.x)*100), group,
                        new Bounds(new Vector3(x + w / 2, bottom + h / 2, b.min.z - .035f), new Vector3(w, h, .09f)));
                }
                Box(id + "_Coping", group, new Vector3(b.center.x, b.max.y - .055f, b.min.z - .045f), new Vector3(b.size.x, .11f, .12f), coping);
                Box(id + "_Street", group, new Vector3(b.center.x, b.max.y - .018f, 42), new Vector3(b.size.x, .035f, 3.9f), road);
                // The road/coping always stop at each actual terrain edge, never bridge an opening.
                for (float x = b.min.x + .45f; x < b.max.x - .4f; x += 2f)
                    Box(id + "_Dash_" + Mathf.RoundToInt(x*100), group, new Vector3(x, b.max.y + .003f, 42), new Vector3(Mathf.Min(.6f, b.max.x - x - .1f), .008f, .08f), marking);
                if (b.min.y > .3f)
                {
                    Box(id + "_Underside", group, new Vector3(b.center.x, b.min.y + .035f, b.min.z - .065f), new Vector3(b.size.x, .07f, .10f), Material("BridgeIron", new Color(.22f, .30f, .31f)));
                }
            }
        }
        static void Mechanics()
        {
            var group = NewGroup("06_Wayfinding", root);
            foreach (var label in level.GetComponentsInChildren<TextMesh>(true)) { var r = label.GetComponent<Renderer>(); if (r) { r.enabled = false; Record(r); } }
            foreach (string n in new[] { "LeftBoundary", "RightBoundary" }) { var r = Require(level, n).GetComponent<Renderer>(); if (r) { r.enabled = false; Record(r); } }
            foreach (var door in level.GetComponentsInChildren<LockedDoor>(true)) foreach (var r in door.closedVisuals) if (r) { r.sharedMaterial = Material("GateBurgundy", new Color(.49f, .22f, .23f)); Record(r); }
            foreach (var balance in level.GetComponentsInChildren<BalancePlatform>(true))
                foreach (var surface in new[] { balance.leftSurface, balance.rightSurface }) { var r = surface.GetComponent<Renderer>(); if (r) { r.sharedMaterial = Material("BalanceGold", new Color(.80f, .56f, .24f)); Record(r); } }
            // The existing pad, switch, grass, wind and checkpoint renderers retain runtime color ownership.
            var counter = Require(level, "WorkArrival/Counter").GetComponent<Renderer>(); counter.sharedMaterial = Material("ReceptionWood", new Color(.45f, .32f, .23f)); Record(counter);
            var person = Require(level, "WorkArrival/Person").GetComponent<Renderer>(); person.enabled = false; Record(person);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ChildTownTeacher.MeshPath);
            var character = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Characters/SM_Chr_ShopKeeper_01.prefab");
            if (!mesh || !character) throw new InvalidOperationException("Existing baked shopkeeper/teacher reference missing.");
            var skin = character.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Character_ShopKeeper_01");
            var npc = NewGroup("OfficeReceptionist", group); npc.position = new Vector3(296.4f, 0, 40.7f); npc.rotation = Quaternion.Euler(0, 180, 0);
            npc.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var nr = npc.gameObject.AddComponent<MeshRenderer>(); nr.sharedMaterials = Enumerable.Repeat(Palette(skin.sharedMaterial, 0), mesh.subMeshCount).ToArray(); ConfigureRenderer(nr);
            Sign("Start", "学生时代 · 向前出发", group, 183.1f, 3.15f, 42.6f, 5.2f);
            Sign("Weight", "放下重物 · 开启闸门", group, 201.4f, 1.75f, 42.6f, 4.8f);
            Sign("Balance", "天平 · 重量改变高度", group, 218.8f, 4.4f, 42.6f, 5.1f);
            Sign("Wind", "点燃草丛 · 借风上升", group, 228.2f, 6.15f, 42.6f, 5.0f);
            Sign("Luggage", "行李箱 · 展开搭桥", group, 246.0f, 4.25f, 42.6f, 4.8f);
            Sign("Console", "游戏机 · 搭出阶梯", group, 265.8f, 7.15f, 42.6f, 5.0f);
            Sign("Bat", "棒球棍 · 远击开关", group, 286.0f, 4.6f, 42.6f, 4.7f);
            Sign("Arrival", "E · 报到 / 交还游戏机", group, 296.0f, 2.65f, 42.6f, 5.2f);
        }

        static Dictionary<int, string> Protect(Scene scene)
        {
            var result = new Dictionary<int, string>();
            foreach (var go in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => !Ours(t)).Select(t => t.gameObject))
            {
                result[go.GetInstanceID()] = EditorJsonUtility.ToJson(go);
                foreach (var c in go.GetComponents<Component>())
                {
                    if (!c) throw new InvalidOperationException("Missing script at " + PathOf(go.transform));
                    var json = JObject.Parse(EditorJsonUtility.ToJson(c));
                    var body = json.Count == 1 && json.Properties().First().Value is JObject ? (JObject)json.Properties().First().Value : json;
                    if (c == world) body.Remove("m_Children");
                    var renderer = c as Renderer;
                    if (renderer && mutableRenderers.Contains(renderer)) { body.Remove("m_Enabled"); body.Remove("m_Materials"); }
                    result[c.GetInstanceID()] = json.ToString(Formatting.None);
                }
            }
            return result;
        }
        static void ValidateProtection(Dictionary<int, string> before, Scene scene)
        {
            var after = Protect(scene); var changed = before.Where(p => !after.ContainsKey(p.Key) || after[p.Key] != p.Value).Select(p => p.Key).ToArray();
            if (changed.Length > 0 || after.Count != before.Count) throw new InvalidOperationException("Protected original scene objects changed: " + string.Join(",", changed.Take(12).Select(i => i.ToString()).ToArray()));
        }
        static void SaveGroups()
        {
            foreach (Transform group in root)
            {
                string path = Prefabs + "/PF_StudentTown_" + group.name + ".prefab";
                var saved = PrefabUtility.SaveAsPrefabAssetAndConnect(group.gameObject, path, InteractionMode.AutomatedAction);
                if (!saved) throw new InvalidOperationException("Prefab save failed: " + path);
            }
            // External scene camera references are deliberately scene overrides, never asset references.
            foreach (var p in root.GetComponentsInChildren<ChildTownParallaxLayer>(true)) { p.cameraTransform = session.sideCamera.transform; Record(p); }
        }
        public static string Build() { return Apply(); }
        public static string Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || scene.isDirty) throw new InvalidOperationException("Saved Level02 in idle Edit Mode is required.");
            session = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameSession>(true)).Single();
            world = scene.GetRootGameObjects().Single(g => g.name == "_MirrorWorld").transform; level = Require(world, "Level02_Student");
            if (world.Find(RootName)) throw new InvalidOperationException("Student town is already installed. Edit its scene prefab instances instead of rebuilding reviewed artwork.");
            var localizer = session.GetComponent<ChildhoodRoomChinese>();
            if (!localizer || !localizer.includeStudentStage || localizer.studentWorldRoot != world) throw new InvalidOperationException("Existing student Chinese presentation must cover MirrorWorld.");
            if (!Shader.Find("MirrorOfLife/ChildTownPalette")) throw new InvalidOperationException("ChildTownPalette shader missing.");
            if (Mathf.Abs(session.sideCamera.orthographicSize - 5.6f) > .01f || session.sideCamera.farClipPlane < 35) throw new InvalidOperationException("Unexpected camera lens; review artwork depth before building.");
            var solids = level.GetComponentsInChildren<BoxCollider>(true).Where(StaticTerrain).ToArray();
            if (solids.Length != 29) throw new InvalidOperationException("Expected 29 authored terrain segments; actual=" + solids.Length);
            mutableRenderers.Clear(); cache.Clear(); sources.Clear();
            foreach (var c in solids) { var r = c.GetComponent<Renderer>(); if (r) mutableRenderers.Add(r); }
            foreach (var t in level.GetComponentsInChildren<TextMesh>(true)) mutableRenderers.Add(t.GetComponent<Renderer>());
            foreach (var d in level.GetComponentsInChildren<LockedDoor>(true)) foreach (var r in d.closedVisuals) if (r) mutableRenderers.Add(r);
            foreach (var b in level.GetComponentsInChildren<BalancePlatform>(true)) { mutableRenderers.Add(b.leftSurface.GetComponent<Renderer>()); mutableRenderers.Add(b.rightSurface.GetComponent<Renderer>()); }
            foreach (string path in new[] { "LeftBoundary", "RightBoundary", "WorkArrival/Counter", "WorkArrival/Person" }) mutableRenderers.Add(Require(level, path).GetComponent<Renderer>());
            mutableRenderers.Remove(null);
            var rollback = mutableRenderers.Select(r => new RendererState { value = r, enabled = r.enabled, materials = r.sharedMaterials }).ToArray();
            var before = Protect(scene); Directory.CreateDirectory(Output + "/Before");
            if (!File.Exists(Output + "/Before/Level02_ArtInstall.unity.txt")) File.Copy(scene.path, Output + "/Before/Level02_ArtInstall.unity.txt");
            Folder(Art + "/Materials"); Folder(Prefabs);
            var old = world.Find(RootName); bool oldActive = old && old.gameObject.activeSelf;
            root = NewGroup(RootName + "__Building", world);
            try
            {
                if (old) old.gameObject.SetActive(false);
                Terrain(solids); BuildStudentStreetScenery(); Mechanics();
                if (root.GetComponentsInChildren<Collider>(true).Length != 0 || root.GetComponentsInChildren<Light>(true).Length != 0) throw new InvalidOperationException("Artwork must not add colliders or lights.");
                if (root.GetComponentsInChildren<Renderer>(true).Any(r => r.shadowCastingMode != ShadowCastingMode.Off || r.receiveShadows)) throw new InvalidOperationException("2D artwork must not cast/receive shadows.");
                ValidateProtection(before, scene); SaveGroups(); ValidateProtection(before, scene);
                if (old) Object.DestroyImmediate(old.gameObject); root.name = RootName; ValidateProtection(before, scene);
                var verifier = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("MirrorOfLife.Editor.StudentTownVerification")).FirstOrDefault(t => t != null);
                if (verifier == null) throw new InvalidOperationException("Install/capture StudentTownVerification before applying artwork.");
                try { verifier.GetMethod("ValidateCurrent").Invoke(null, new object[] { false }); }
                catch (System.Reflection.TargetInvocationException e) { throw e.InnerException ?? e; }
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Level02 save failed.");
                File.WriteAllLines(Output + "/NativeSources.txt", sources.Distinct().OrderBy(p => p).ToArray());
                var audit = new { scene = ScenePath, protectedObjectAndComponentCount = before.Count, terrainSegments = solids.Length, artRenderers = root.GetComponentsInChildren<Renderer>(true).Length,
                    originalRendererFieldsAllowed = new[] { "m_Enabled", "m_Materials" }, rendererAllowlist = mutableRenderers.Select(r => PathOf(r.transform)).OrderBy(p => p).ToArray(), collidersAdded = 0, lightsAdded = 0, originalSceneProtectionPassed = true };
                File.WriteAllText(Output + "/ArtInstallAudit.json", JsonConvert.SerializeObject(audit, Formatting.Indented)); return "Saved student town: " + JsonConvert.SerializeObject(audit);
            }
            catch
            {
                foreach (var state in rollback) if (state.value) { state.value.enabled = state.enabled; state.value.sharedMaterials = state.materials; Record(state.value); }
                if (root) Object.DestroyImmediate(root.gameObject); if (old) old.gameObject.SetActive(oldActive); throw;
            }
        }

        public static string Capture(string name, float x, float y, float size = 5.6f, int width = 1920, int height = 1080)
        {
            var scene = SceneManager.GetActiveScene(); if (scene.path != ScenePath) throw new InvalidOperationException("Level02 required.");
            var owner = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameSession>(true)).Single();
            var artRoot = scene.GetRootGameObjects().Single(g => g.name == "_MirrorWorld").transform.Find(RootName); if (!artRoot) throw new InvalidOperationException("Student town is not installed.");
            var text = artRoot.GetComponentsInChildren<TextMesh>(true); var fonts = text.Select(t => t.font).ToArray(); var mats = text.Select(t => t.GetComponent<Renderer>().sharedMaterial).ToArray();
            var layers = artRoot.GetComponentsInChildren<ChildTownParallaxLayer>(true); var poses = layers.Select(p => p.transform.position).ToArray();
            Font font = null; GameObject go = null; RenderTexture rt = null; Texture2D image = null; var previous = RenderTexture.active;
            try
            {
                var installed = Font.GetOSInstalledFontNames(); string fontName = new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "Noto Sans CJK SC", "Noto Sans SC" }.FirstOrDefault(n => installed.Contains(n));
                if (fontName != null) { font = Font.CreateDynamicFontFromOSFont(fontName, 64); foreach (var t in text) { t.font = font; t.GetComponent<Renderer>().sharedMaterial = font.material; font.RequestCharactersInTexture(t.text, t.fontSize); } }
                foreach (var p in layers) { var delta = new Vector3(x, y, 20) - p.referenceCameraPosition; p.transform.position = p.referenceWorldPosition + new Vector3(delta.x*p.followFactor.x, delta.y*p.followFactor.y, 0); }
                go = new GameObject("__StudentTownCapture") { hideFlags = HideFlags.HideAndDontSave }; var camera = go.AddComponent<Camera>(); camera.CopyFrom(owner.sideCamera); camera.enabled = false;
                camera.transform.SetPositionAndRotation(new Vector3(x,y,20), Quaternion.identity); camera.orthographic = true; camera.orthographicSize = size; camera.aspect = (float)width/height;
                var data = camera.GetUniversalAdditionalCameraData(); data.SetRenderer(1); data.renderShadows = false; data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None;
                rt = new RenderTexture(width,height,24,RenderTextureFormat.ARGB32); rt.Create();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt; image = new Texture2D(width,height,TextureFormat.RGB24,false); image.ReadPixels(new Rect(0,0,width,height),0,0); image.Apply();
                Directory.CreateDirectory(Output + "/Screenshots"); string path = Output + "/Screenshots/" + name + ".png"; File.WriteAllBytes(path,image.EncodeToPNG()); return Path.GetFullPath(path);
            }
            finally
            {
                for (int i=0;i<text.Length;i++) if (text[i]) { text[i].font = fonts[i]; text[i].GetComponent<Renderer>().sharedMaterial = mats[i]; }
                for (int i=0;i<layers.Length;i++) if (layers[i]) layers[i].transform.position = poses[i];
                RenderTexture.active = previous; if (image) Object.DestroyImmediate(image); if (rt) { rt.Release(); Object.DestroyImmediate(rt); } if (go) Object.DestroyImmediate(go); if (font) Object.DestroyImmediate(font);
            }
        }
        public static string CaptureAll()
        {
            Capture("01_Residential",188,3.2f); Capture("02_CampusShops",207,3.2f); Capture("03_ParkBalance",225,4.1f);
            Capture("04_Travel",247,3.2f); Capture("05_Console",265.8f,4.1f); Capture("06_Office",293,3.7f);
            return Capture("00_WholeRoute",242,3.8f,8,8400,1080);
        }

// Paste inside StudentTownLevelIntegration. Pure visual scenery: no gameplay bindings,
// scene settings, camera settings or source-prefab changes. Helpers supplied by host:
// Place(asset,name,parent,x,floor,frontZ,height,angle,haze), Box, Material, Sign, NewGroup.
// Positions verified against StudentWardrobeChinese_20261023/Before/Unity_FinalSnapshot.json.

static Bounds SceneryBounds(GameObject go)
{
    var renderers = go.GetComponentsInChildren<Renderer>(true);
    if (renderers.Length == 0) throw new InvalidOperationException("Scenery has no renderers: " + go.name);
    var b = renderers[0].bounds;
    for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
    return b;
}

static void CompressSceneryDepth(GameObject go, float frontZ, float maximumDepth)
{
    // All authored yaw angles below are cardinal. Compress the local depth axis only,
    // preserving the X/Y silhouette; never grow a shallow native model in depth.
    var b = SceneryBounds(go);
    if (b.size.z > maximumDepth)
    {
        var axis = go.transform.InverseTransformDirection(Vector3.forward);
        var scale = go.transform.localScale;
        float factor = maximumDepth / b.size.z;
        if (Mathf.Abs(axis.x) > Mathf.Abs(axis.z)) scale.x *= factor;
        else scale.z *= factor;
        go.transform.localScale = scale;
    }
    b = SceneryBounds(go);
    go.transform.position += Vector3.forward * (frontZ - b.min.z);
}

static Transform SceneryLayer(string name, Transform parent, float followX, float followY)
{
    var group = NewGroup(name, parent);
    var parallax = group.gameObject.AddComponent<ChildTownParallaxLayer>();
    parallax.cameraTransform = session.sideCamera.transform;
    parallax.followFactor = new Vector2(followX, followY);
    parallax.referenceCameraPosition = session.sideCamera.transform.position;
    parallax.referenceWorldPosition = group.position;
    return group;
}

static GameObject GroundedSceneryBuilding(string asset, string name, Transform group,
    float x, float floor, float frontZ, float height, float angle, float haze, bool distant)
{
    // Native house presets contain a grey foundation skirt. Sink it behind a matching
    // ground plane in the SAME parallax group so it cannot separate while scrolling.
    bool house = asset.Contains("House_Preset");
    float burial = house ? height * .105f : .025f;
    var go = Place(asset, name, group, x, floor - burial, frontZ, height, angle, haze);
    CompressSceneryDepth(go, frontZ, distant ? .62f : 2.4f);
    var b = SceneryBounds(go);
    float widthLimit = name == "CampusBookshop" ? 7.2f : name == "StudentCafe" ? 5.6f :
        name == "StudentWorkshop" ? 8.4f : name == "CareerCenter" ? 9f : 12f;
    if (!distant && b.size.x > widthLimit)
    {
        var scale = go.transform.localScale;
        scale.x *= widthLimit / b.size.x;
        go.transform.localScale = scale;
        b = SceneryBounds(go);
        go.transform.position += new Vector3(x - b.center.x, 0, 0);
        b = SceneryBounds(go);
    }
    float groundFront = frontZ - .035f;
    Box(name + "_Ground", group, new Vector3(b.center.x, floor - 4f, groundFront),
        new Vector3(b.size.x + .22f, 8f, .04f),
        Material("SceneryGround_" + Mathf.RoundToInt(haze * 100), new Color(.49f, .60f, .43f), haze));
    return go;
}

static void BuildStudentBackground()
{
    var background = NewGroup("06_BackgroundParallax", root);
    var sky = SceneryLayer("01_Sky", background, 1f, 1f);
    var hills = SceneryLayer("02_DistantHills", background, .85f, .12f);
    var far = SceneryLayer("03_FarNeighborhood", background, .60f, .10f);
    var near = SceneryLayer("04_BackStreet", background, .32f, .05f);
    var clouds = SceneryLayer("05_Clouds", background, .92f, .25f);

    Box("StudentSky", sky, new Vector3(242, 11, 54.8f), new Vector3(360, 90, .08f),
        Material("StudentSky", new Color(.57f, .79f, .87f)));
    Box("FarNeighborhoodGround", far, new Vector3(240, -6.7f, 52.35f),
        new Vector3(300, 12, .04f), Material("FarGround", new Color(.51f, .62f, .46f), .53f));
    Box("BackStreetGround", near, new Vector3(240, -6.6f, 50.75f),
        new Vector3(300, 12, .04f), Material("BackStreetGround", new Color(.48f, .61f, .43f), .36f));

    for (int i = 0; i < 7; i++)
    {
        var hill = Place("Generic/SM_Generic_Mountains_Soft_01", "SoftHill_" + i, hills,
            135 + i * 30f, -2.7f, 53.8f, 7.2f + (i % 3) * 1.15f, 180, .62f);
        CompressSceneryDepth(hill, 53.8f, .65f);
    }
    string[] houses = {
        "Buildings/Presets/SM_Bld_House_Preset_05",
        "Buildings/Presets/SM_Bld_House_Preset_09",
        "Buildings/SM_Bld_Shop_03",
        "Buildings/Presets/SM_Bld_House_Preset_10",
        "Buildings/Presets/SM_Bld_House_Preset_01",
        "Buildings/Presets/SM_Bld_House_Preset_Garage_01",
        "Buildings/SM_Bld_GardenShed_01",
        "Buildings/SM_Bld_Shop_01"
    };
    float[] angles = { 90, 0, 180, 180, 90, 90, 180, 180 };
    for (int i = 0; i < 18; i++)
    {
        int kind = (i * 3 + 1) % houses.Length;
        float height = kind == 5 || kind == 6 ? 1.65f : kind == 1 || kind == 3 ? 3.15f : 2.35f;
        GroundedSceneryBuilding(houses[kind], "FarBuilding_" + i, far,
            135 + i * 10.6f, -.7f, 52.4f, height, angles[kind], .53f, true);
    }
    for (int i = 0; i < 17; i++)
    {
        int kind = (i * 5 + 4) % houses.Length;
        float height = kind == 5 || kind == 6 ? 2f : kind == 1 || kind == 3 ? 3.85f : 3.1f;
        GroundedSceneryBuilding(houses[kind], "BackStreetBuilding_" + i, near,
            144 + i * 11.9f, -.6f, 50.8f, height, angles[kind], .36f, true);
    }
    for (int i = 0; i < 15; i++)
    {
        var cloud = Place("Generic/SM_Generic_Cloud_0" + (i % 3 + 1), "StudentCloud_" + i, clouds,
            138 + i * 13.4f, 7.4f + (i % 3) * .72f, 53.5f, .58f + (i % 3) * .12f, 180, .15f);
        CompressSceneryDepth(cloud, 53.5f, .35f);
        var drift = cloud.AddComponent<ChildTownCloudDrift>();
        drift.speed = -(.18f + (i % 4) * .04f);
        drift.useLocalSpace = true;
        // Parent origin need not be world zero: convert authoring extents to local X.
        drift.minX = clouds.InverseTransformPoint(new Vector3(124, 0, 0)).x;
        drift.maxX = clouds.InverseTransformPoint(new Vector3(348, 0, 0)).x;
    }
}

static void BuildStudentStreetScenery()
{
    var homes = NewGroup("01_ResidentialStreet", root);
    var campus = NewGroup("02_CampusBookshops", root);
    var park = NewGroup("03_ParkAndWindGardens", root);
    var travel = NewGroup("04_TravelAndStudentWorkshop", root);
    var office = NewGroup("05_WorkArrival", root);

    GroundedSceneryBuilding("Buildings/Presets/SM_Bld_House_Preset_01", "StudentHome", homes,
        182.8f, 0, 45.6f, 4.2f, 180, .05f, false);
    GroundedSceneryBuilding("Buildings/Presets/SM_Bld_House_Preset_10", "StudentResidence", homes,
        192.1f, 0, 46.5f, 5.15f, 180, .10f, false);
    Place("Props/SM_Prop_LetterBox_01", "HomeLetterbox", homes, 185.1f, 0, 43.7f, .86f);
    Place("Environment/SM_Env_Tree_01", "HomeGardenTree", homes, 188.1f, 1.56f, 46.4f, 3.25f, 180, .08f);
    Place("Props/SM_Prop_PotPlant_02", "ResidencePlant", homes, 194.2f, 0, 43.9f, .64f);
    Place("Props/SM_Prop_Streetlamp_01", "ResidentialLamp", homes, 198.8f, 0, 44.1f, 3.2f);

    GroundedSceneryBuilding("Buildings/SM_Bld_Shop_01", "CampusBookshop", campus,
        202.7f, 0, 45.5f, 3.8f, 180, .035f, false);
    Sign("BookshopSign", "校园书店", campus, 202.7f, 2.95f, 45.42f, 3.6f, .055f);
    GroundedSceneryBuilding("Buildings/SM_Bld_Shop_03", "StudentCafe", campus,
        209.2f, 0, 46.1f, 4.25f, 180, .07f, false);
    Sign("CafeSign", "课间咖啡", campus, 209.2f, 3.25f, 46.02f, 3.6f, .055f);
    Place("Props/SM_Prop_BikeStand_01", "CampusBikeStand", campus, 207.1f, 0, 43.9f, .68f);
    Place("Props/SM_Prop_Outdoor_Table_01", "CafeTable", campus, 211.1f, 0, 44.3f, .78f);
    Place("Props/SM_Prop_Chair_03", "CafeChair", campus, 210.2f, 0, 44.25f, .82f);
    Place("Props/SM_Prop_PotPlant_01", "BookshopPlant", campus, 203.9f, 0, 43.65f, .68f);

    // Keep the two moving balance silhouettes, floating pressure perch and both
    // grass/updraft volumes clear. Park trees are recessed, soft and off their axes.
    Place("Props/SM_Prop_ParkBench_01", "ParkEntryBench", park, 215.6f, 0, 44.5f, .76f);
    Place("Environment/SM_Env_Tree_Tall_01", "ParkEntryTree", park, 216f, 0, 47.6f, 4.8f, 180, .24f);
    Place("Environment/SM_Env_Tree_02", "WindGardenTreeA", park, 224.3f, 0, 47.5f, 3.55f, 180, .25f);
    Place("Environment/SM_Env_Tree_Tall_02", "WindGardenTreeB", park, 232.5f, 0, 47.7f, 4.0f, 180, .28f);
    Place("Props/SM_Prop_ParkBench_01", "GardenExitBench", park, 240.4f, 3f, 44.8f, .72f);
    Place("Props/SM_Prop_Streetlamp_02", "GardenExitLamp", park, 242.8f, 0, 44.6f, 2.8f);
    Sign("GardenName", "校园花园", park, 224.2f, 1.6f, 45.0f, 2.7f, .045f);
    Box("GardenNamePost", park, new Vector3(224.2f, .65f, 45.04f), new Vector3(.09f, 1.3f, .10f),
        Material("ParkSignPost", new Color(.32f, .38f, .32f)));

    // The suitcase opening [247.30,250.72] and stair board [264.34,267.34] receive
    // no false foreground bridge, canopy or decorative obstacle.
    Place("Props/SM_Prop_Sign_BusStop_01", "CampusBusStop", travel, 253.35f, 0, 44.2f, 2.15f);
    Place("Props/SM_Prop_ParkBench_01", "BusStopBench", travel, 255.15f, 0, 44.1f, .78f);
    GroundedSceneryBuilding("Buildings/SM_Bld_Shop_02", "StudentWorkshop", travel,
        257.0f, 0, 46.3f, 4.7f, 180, .11f, false);
    Sign("WorkshopSign", "创作工坊", travel, 257f, 3.35f, 46.22f, 3.9f, .055f);
    Place("Environment/SM_Env_Tree_Tall_01", "WorkshopTree", travel, 260.1f, 2.7f, 47.5f, 3.0f, 180, .23f);
    Place("Props/SM_Prop_PotPlant_03", "WorkshopTerracePlant", travel, 268.5f, 4.56f, 44.6f, .62f);
    Place("Props/SM_Prop_Streetlamp_01", "WorkshopTerraceLamp", travel, 269.8f, 4.56f, 45.6f, 2.7f, 180, .13f);
    Place("Environment/SM_Env_Tree_02", "OfficeApproachTree", travel, 276f, 3.24f, 47.4f, 3.0f, 180, .24f);

    // Main office facade is behind the goal. Underpass clearances and the physical
    // counter/person remain owned by gameplay; this method adds neither actors nor gates.
    GroundedSceneryBuilding("Buildings/SM_Bld_Shop_01", "CareerCenter", office,
        296.1f, 0, 46.2f, 5.2f, 180, .07f, false);
    Sign("CareerCenterSign", "职业发展中心", office, 296.1f, 4.1f, 46.12f, 5.0f, .055f);
    Place("Props/SM_Prop_Streetlamp_02", "ArrivalLamp", office, 293.5f, 0, 44.2f, 3.0f);
    Place("Props/SM_Prop_PotPlant_03", "OfficeDoorPlanter", office, 297.8f, 0, 44.1f, .95f);
    Place("Props/SM_Prop_ParkBench_01", "ArrivalBench", office, 301f, 0, 44.6f, .8f);
    Place("Environment/SM_Env_Tree_Tall_02", "ArrivalTree", office, 302.1f, 0, 47.2f, 4.4f, 180, .15f);
    BuildStudentBackground();
}

    }
}
