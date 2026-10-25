using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    // Explicit diagnostics only: no startup hook, scene saving, pose writes or 2D world edits.
    public static class ChildhoodRoomImportVerification
    {
        private const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity";
        private const string ArtRoot = "Assets/_MirrorOfLife/Art/ChildhoodRoom";
        private const string RootName = "_ChildhoodRoom_Model";
        private const string ExpectedCaption = "你现在没做完作业，不可以玩。";
        private static readonly string[] PartIds = {
            "Child_BedsideTable_Drawer", "Child_GameCabinet_Drawer_00", "Child_GameCabinet_Drawer_01",
            "Child_Wardrobe_Door_L", "Child_Wardrobe_Door_R", "Child_Wardrobe_Drawer",
            "Child_Cabinet_Door_L", "Child_Cabinet_Door_R", "Child_BlockBox_Flap_Front",
            "Child_BlockBox_Flap_Back", "Child_BlockBox_Flap_Left", "Child_BlockBox_Flap_Right",
            "Child_BubbleBox_Flap_Front", "Child_BubbleBox_Flap_Back"
        };
        private static List<PoseSample> samples;
        private static int sampledSessionId;
        private static bool closeRequested;
        private static float phaseStarted;
        private static float waitSeconds;

        [Serializable] private sealed class Report
        {
            public string phase, scene, message;
            public bool success, playing, sceneDirty, roomInputActive, roofHidden, roofVisible, mirrorReferencesValid;
            public int furnitureCount, animatorCount, consoleCount, missingScripts, materialAssetCount, sceneMaterialCount;
            public int expectedMaterialCount = 66;
            public float recommendedWaitSeconds, elapsedSeconds;
            public string[] errors, details;
        }

        private sealed class PoseSample
        {
            public AnimatedRoomFurniture furniture;
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 scale;
            public string path;
        }

        private sealed class Context
        {
            public Scene scene;
            public Transform root;
            public GameSession session;
            public RoomInteractor user;
            public AnimatedRoomFurniture[] furniture;
            public ChildhoodGameConsole[] consoles;
        }

        public static string Inspect()
        {
            return Run("inspect", (r, errors, details) => {
                Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Inspect requires stable Edit Mode.");
                var c = GetContext(false);
                Fill(r, c);
                CheckFurniture(c, errors, details);
                var allObjects = c.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
                foreach (var t in allObjects)
                {
                    int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    r.missingScripts += count;
                    if (count > 0) errors.Add("Missing scripts: " + Path(t) + " (" + count + ")");
                }
                var roofs = c.root.GetComponentsInChildren<Transform>(true)
                    .Where(t => t.name == "Room_Roof_Optional" || t.name.StartsWith("Room_Roof_Optional.", StringComparison.Ordinal)).ToArray();
                r.roofHidden = roofs.Length == 1 && !roofs[0].gameObject.activeInHierarchy;
                r.roofVisible = roofs.Length == 1 && roofs[0].gameObject.activeInHierarchy;
                if (!r.roofVisible) errors.Add("Expected exactly one active complete roof; found " + roofs.Length + ".");
                var renderers = c.root.GetComponentsInChildren<Renderer>(true);
                foreach (var renderer in renderers)
                    if (renderer.sharedMaterials.Any(m => m == null)) errors.Add("Null material slot: " + Path(renderer.transform));
                var sceneMaterials = renderers.SelectMany(v => v.sharedMaterials).Where(m => m != null).Distinct().ToArray();
                var materialAssets = AssetDatabase.FindAssets("t:Material", new[] { ArtRoot })
                    .Select(AssetDatabase.GUIDToAssetPath).Distinct()
                    .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<Material>().Distinct().ToArray();
                r.sceneMaterialCount = sceneMaterials.Length;
                r.materialAssetCount = materialAssets.Length;
                if (materialAssets.Length != r.expectedMaterialCount)
                    errors.Add("Expected 66 imported material assets; found " + materialAssets.Length + ".");
                foreach (var material in materialAssets.Concat(sceneMaterials).Distinct())
                    if (material.shader == null || !material.shader.isSupported || material.shader.name == "Hidden/InternalErrorShader")
                        errors.Add("Invalid/unsupported material shader: " + material.name);
                r.mirrorReferencesValid = c.session.projection != null && c.session.transition != null &&
                    c.session.presentation != null && c.session.projection.mirrorSurface != null &&
                    c.session.projection.mirrorSurface == c.session.transition.mirrorSurface &&
                    c.session.presentation.mirrorSurfaceRenderer != null &&
                    c.session.presentation.mirrorSurfaceRenderer.transform == c.session.projection.mirrorSurface;
                if (!r.mirrorReferencesValid) errors.Add("Mirror projection/transition/presentation references disagree.");
                if (c.session.room == null || c.session.room.view == null || c.session.roomCamera == null ||
                    c.session.side == null || c.session.sideCamera == null || c.session.projection == null)
                    errors.Add("Required player/camera/projection references are missing.");
                CheckConsoles(c, errors);
                var subtitle = c.session.GetComponent<ChildhoodRoomSubtitle>();
                var chinese = c.session.GetComponent<ChildhoodRoomChinese>();
                if (subtitle == null || subtitle.session != c.session) errors.Add("Missing or incorrectly owned subtitle component.");
                if (chinese == null || chinese.session != c.session || chinese.roomRoot != c.root || chinese.hud == null || chinese.hud.session != c.session)
                    errors.Add("Chinese presentation bindings are incomplete.");
                r.message = "Read-only scene inspection; mirror-world baseline comparison remains external.";
            });
        }

        public static string BeginOpenTest()
        {
            return Run("begin_open", (r, errors, details) => {
                var c = GetContext(true);
                Fill(r, c);
                Require(samples == null, "A test is already active; finish closing it or exit Play Mode first.");
                CheckFurniture(c, errors, details);
                Require(errors.Count == 0, "Furniture binding validation failed; no interaction was triggered.");
                Require(c.furniture.All(f => !f.IsOpen), "All 14 parts must start closed; test does not force their poses.");
                samples = c.furniture.Select(f => new PoseSample {
                    furniture = f, position = f.transform.localPosition, rotation = f.transform.localRotation,
                    scale = f.transform.localScale, path = Path(f.transform)
                }).ToList();
                sampledSessionId = c.session.GetInstanceID();
                closeRequested = false;
                waitSeconds = Mathf.Max(1.5f, c.furniture.SelectMany(f => f.animator.runtimeAnimatorController.animationClips)
                    .Select(clip => clip.length).DefaultIfEmpty(1f).Max() + .5f);
                phaseStarted = Time.realtimeSinceStartup;
                foreach (var furniture in InteractionTargets())
                    if (!furniture.GetComponent<LabInteractable>().Interact(c.user))
                        errors.Add("Open interaction was rejected: " + Path(furniture.transform));
                foreach (var sample in samples)
                    if (!sample.furniture.IsOpen) errors.Add("Part did not receive the open target: " + sample.path);
                r.recommendedWaitSeconds = waitSeconds;
                r.message = "Wait the recommended real time, then call CaptureOpenAndClose(). Uses the same LabInteractable chain as E; no input injection or pose writes.";
            });
        }

        public static string CaptureOpenAndClose()
        {
            return Run("capture_open_and_close", (r, errors, details) => {
                var c = GetContext(true);
                Fill(r, c);
                RequireSamples(c, false);
                r.elapsedSeconds = Time.realtimeSinceStartup - phaseStarted;
                Require(r.elapsedSeconds >= waitSeconds, "Animation still settling; wait " + (waitSeconds - r.elapsedSeconds).ToString("F2") + " seconds.");
                foreach (var sample in samples)
                {
                    var f = sample.furniture;
                    Require(f != null, "A sampled furniture part was destroyed.");
                    float move = Vector3.Distance(f.transform.localPosition, sample.position);
                    float angle = Quaternion.Angle(f.transform.localRotation, sample.rotation);
                    details.Add(sample.path + ": IsOpen=" + f.IsOpen + ", moved=" + move.ToString("F5") + ", angle=" + angle.ToString("F3"));
                    if (!f.IsOpen || (move <= .0001f && angle <= .05f)) errors.Add("No verified open motion: " + sample.path);
                }
                // Capture every Motion before any close request changes its paired door's state.
                foreach (var f in InteractionTargets())
                    if ((f.IsOpen || (f.pairedDoor != null && f.pairedDoor.IsOpen)) &&
                        !f.GetComponent<LabInteractable>().Interact(c.user))
                        errors.Add("Close interaction rejected: " + Path(f.transform));
                foreach (var sample in samples)
                    if (sample.furniture.IsOpen) errors.Add("IsOpen stayed true after closing: " + sample.path);
                closeRequested = true;
                phaseStarted = Time.realtimeSinceStartup;
                r.recommendedWaitSeconds = waitSeconds;
                r.message = "Open poses captured and close interactions requested. Wait, then call FinishCloseTest().";
            });
        }

        public static string FinishCloseTest()
        {
            return Run("finish_close", (r, errors, details) => {
                var c = GetContext(true);
                Fill(r, c);
                RequireSamples(c, true);
                r.elapsedSeconds = Time.realtimeSinceStartup - phaseStarted;
                Require(r.elapsedSeconds >= waitSeconds, "Closing still settling; wait " + (waitSeconds - r.elapsedSeconds).ToString("F2") + " seconds.");
                foreach (var sample in samples)
                {
                    var f = sample.furniture;
                    Require(f != null, "A sampled furniture part was destroyed.");
                    float move = Vector3.Distance(f.transform.localPosition, sample.position);
                    float angle = Quaternion.Angle(f.transform.localRotation, sample.rotation);
                    float scale = Vector3.Distance(f.transform.localScale, sample.scale);
                    details.Add(sample.path + ": IsOpen=" + f.IsOpen + ", positionError=" + move.ToString("F6") + ", angleError=" + angle.ToString("F4"));
                    if (f.IsOpen || move > .0001f || angle > .05f || scale > .0001f)
                        errors.Add("Did not return to its initial closed local pose: " + sample.path);
                }
                samples = null;
                r.message = "Compared all 14 actual Motion transforms to captured starting poses. No scene was saved.";
            });
        }

        public static string ConsoleTest()
        {
            return Run("console", (r, errors, details) => {
                var c = GetContext(true);
                Fill(r, c);
                CheckConsoles(c, errors);
                Require(errors.Count == 0, "Console bindings failed; no interaction was triggered.");
                foreach (var console in c.consoles)
                {
                    string[] before = c.session.State.OwnedItems.ToArray();
                    var consoleStatus = c.session.State.Item("game_console");
                    var prop = console.GetComponent<LabInteractable>();
                    float oldDuration = console.messageSeconds;
                    bool accepted;
                    try
                    {
                        // Only this runtime duration is temporarily extended for the caller's screenshot.
                        console.messageSeconds = 15f;
                        accepted = prop.Interact(c.user);
                    }
                    finally { console.messageSeconds = oldDuration; }
                    var subtitle = console.subtitle;
                    string caption = subtitle != null && subtitle.Label != null ? subtitle.Label.text : "";
                    bool unchanged = before.SequenceEqual(c.session.State.OwnedItems) && consoleStatus == c.session.State.Item("game_console");
                    bool bottom = subtitle != null && subtitle.Label != null &&
                        Mathf.Approximately(subtitle.Label.rectTransform.anchorMin.y, 0f) &&
                        Mathf.Approximately(subtitle.Label.rectTransform.anchorMax.y, 0f);
                    details.Add(console.name + ": accepted=" + accepted + ", caption=" + caption + ", inventoryUnchanged=" + unchanged + ", bottomCaption=" + bottom);
                    if (!accepted || subtitle == null || !subtitle.IsVisible || caption != ExpectedCaption || !bottom)
                        errors.Add("Console did not display the exact bottom caption: " + console.name);
                    if (!unchanged) errors.Add("Console interaction changed inventory: " + console.name);
                }
                r.recommendedWaitSeconds = 0f;
                r.message = "Both console interactions checked. The final subtitle remains visible for 15 seconds for a screenshot; take it now.";
            });
        }

        private static Context GetContext(bool play)
        {
            if (play) Require(EditorApplication.isPlaying && !EditorApplication.isPaused, "This test requires active, unpaused Play Mode.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            Require(scene.IsValid() && scene.isLoaded && SceneManager.GetActiveScene() == scene, "Level1TestScene must be the active loaded scene.");
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var roots = all.Where(t => t.name == RootName).ToArray();
            Require(roots.Length == 1, "Expected exactly one " + RootName + ".");
            var sessions = all.Select(t => t.GetComponent<GameSession>()).Where(s => s != null).ToArray();
            Require(sessions.Length == 1, "Expected exactly one GameSession.");
            var users = all.Select(t => t.GetComponent<RoomInteractor>()).Where(u => u != null && u.session == sessions[0]).ToArray();
            Require(users.Length == 1, "Expected exactly one RoomInteractor for this session.");
            var c = new Context { scene = scene, root = roots[0], session = sessions[0], user = users[0] };
            c.furniture = c.root.GetComponentsInChildren<AnimatedRoomFurniture>(true).OrderBy(f => Path(f.transform)).ToArray();
            c.consoles = c.root.GetComponentsInChildren<ChildhoodGameConsole>(true).OrderBy(f => f.name).ToArray();
            if (play)
            {
                Require(c.session.HasStarted && c.session.State != null, "Wait for GameSession.Start before testing.");
                Require(c.session.State.Age == LifeAge.Child && c.session.RoomInputActive && !c.user.IsPlacing,
                    "RoomInputActive and child age are required; leave menus/mirror/transitions/placement naturally first. The test does not override guards.");
                Require(Time.timeScale > 0f, "Animation requires a positive Time.timeScale.");
                // Clear stale samples after a normal Play Mode restart, including disabled domain reload.
                if (samples != null && (sampledSessionId != c.session.GetInstanceID() || samples.Any(s => s.furniture == null))) samples = null;
            }
            return c;
        }

        private static void CheckFurniture(Context c, List<string> errors, List<string> details)
        {
            if (c.furniture.Length != 14) errors.Add("Expected 14 animated furniture interactions; found " + c.furniture.Length + ".");
            var seen = new List<string>();
            var animators = new HashSet<Animator>();
            foreach (var f in c.furniture)
            {
                string path = Path(f.transform);
                var lab = f.GetComponent<LabInteractable>();
                if (lab == null || lab.session != c.session || lab.kind != InteractionKind.Open || lab.ageMask != 1)
                    errors.Add("Invalid LabInteractable binding: " + path);
                if (!f.IsConfigured || f.animator == null || f.animator.transform.Find("Motion") != f.transform ||
                    f.animator.applyRootMotion || !animators.Add(f.animator))
                    errors.Add("Invalid or shared independent animator: " + path);
                if (!f.GetComponentsInChildren<Collider>(true).Any(col => col.enabled && !col.isTrigger && col.GetComponentInParent<LabInteractable>() == lab))
                    errors.Add("No enabled solid interaction collider: " + path);
                string id = null;
                for (Transform t = f.transform; t != null && t != c.root; t = t.parent)
                    if (PartIds.Contains(t.name)) { id = t.name; break; }
                if (id == null) errors.Add("Unknown furniture part: " + path); else seen.Add(id);
                details.Add(path + ": configured=" + f.IsConfigured);
            }
            foreach (string id in PartIds)
                if (seen.Count(v => v == id) != 1) errors.Add("Expected one binding for " + id + "; found " + seen.Count(v => v == id) + ".");
        }

        private static void CheckConsoles(Context c, List<string> errors)
        {
            if (c.consoles.Length != 2) errors.Add("Expected exactly two childhood console props.");
            foreach (string name in new[] { "Child_PS_Console", "Child_GBA_Handheld" })
                if (c.consoles.Count(v => WithoutExportSuffix(v.name) == name) != 1)
                    errors.Add("Expected one console named " + name + " (allowing one export .ddd suffix).");
            foreach (var console in c.consoles)
            {
                var lab = console.GetComponent<LabInteractable>();
                if (console.session != c.session || console.subtitle == null || console.subtitle.session != c.session ||
                    lab == null || lab.session != c.session || lab.kind != InteractionKind.Inspect || lab.ageMask != 1 || !string.IsNullOrEmpty(lab.itemId))
                    errors.Add("Invalid childhood console binding: " + Path(console.transform));
            }
        }

        private static void RequireSamples(Context c, bool closing)
        {
            Require(samples != null && samples.Count == 14 && sampledSessionId == c.session.GetInstanceID(), "Call BeginOpenTest() in this Play session first.");
            Require(closeRequested == closing, closing ? "Call CaptureOpenAndClose() first." : "Close has already been requested; call FinishCloseTest().");
        }

        private static IEnumerable<AnimatedRoomFurniture> InteractionTargets()
        {
            var visited = new HashSet<AnimatedRoomFurniture>();
            foreach (var sample in samples)
            {
                var furniture = sample.furniture;
                if (!visited.Add(furniture)) continue;
                var partner = furniture.pairedDoor;
                if (partner != null && partner.pairedDoor == furniture && samples.Any(s => s.furniture == partner))
                    visited.Add(partner);
                yield return furniture;
            }
        }

        private static string WithoutExportSuffix(string name)
        {
            int dot = name.Length - 4;
            if (dot > 0 && name[dot] == '.' &&
                name[dot + 1] >= '0' && name[dot + 1] <= '9' &&
                name[dot + 2] >= '0' && name[dot + 2] <= '9' &&
                name[dot + 3] >= '0' && name[dot + 3] <= '9')
                return name.Substring(0, dot);
            return name;
        }

        private static void Fill(Report r, Context c)
        {
            r.scene = c.scene.path; r.sceneDirty = c.scene.isDirty;
            r.roomInputActive = c.session.RoomInputActive;
            r.furnitureCount = c.furniture.Length; r.consoleCount = c.consoles.Length;
            r.animatorCount = c.root.GetComponentsInChildren<Animator>(true).Length;
        }

        private static string Run(string phase, Action<Report, List<string>, List<string>> action)
        {
            var report = new Report { phase = phase, playing = EditorApplication.isPlaying };
            var errors = new List<string>(); var details = new List<string>();
            try { action(report, errors, details); }
            catch (Exception e) { errors.Add(e.GetType().Name + ": " + e.Message); }
            report.success = errors.Count == 0; report.errors = errors.ToArray(); report.details = details.ToArray();
            return JsonUtility.ToJson(report, true);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static string Path(Transform t)
        {
            string path = t.name;
            while (t.parent != null) { t = t.parent; path = t.name + "/" + path; }
            return path;
        }
    }
}
