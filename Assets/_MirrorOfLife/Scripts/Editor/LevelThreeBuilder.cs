using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    /// <summary>Creates an isolated adult development scene without changing earlier scenes or assets.</summary>
    public static partial class LevelThreeBuilder
    {
        private const string Root = FoundationBuilder.Root;
        public const string ScenePath = Root + "/Scenes/Prototype/Level03.unity";
        private const string SourceScene = Root + "/Scenes/Prototype/Level02.unity";
        private const string DataFolder = Root + "/Data/Level03";
        private const string ArtFolder = Root + "/Art/Materials/Level03";
        private const float StartX = 180f, PlaneZ = 40f, DevelopmentLength = 20f;

        [MenuItem("Mirror of Life/Create Adult Level 03 Scaffold")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before building Level03.");
            if (EditorApplication.isCompiling)
                throw new InvalidOperationException("Wait for script compilation before building Level03.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scenes first. The adult builder never discards unsaved changes.");
            RequireUnused(ScenePath);
            RequireUnused(DataFolder + "/GameTuning_Level03.asset");
            for (int i = 0; i < 4; i++) RequireUnused(DataFolder + "/Age_" + (LifeAge)i + "_Level03.asset");
            RequireUnused(ArtFolder + "/M_Level03_Terrain.mat");
            RequireUnused(ArtFolder + "/M_Level03_Reference.mat");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScene) == null)
                throw new InvalidOperationException("Level02 is required as the shared room, camera and player template.");

            EnsureFolder(DataFolder); EnsureFolder(ArtFolder);
            if (!AssetDatabase.CopyAsset(SourceScene, ScenePath))
                throw new InvalidOperationException("Could not copy Level02 to the new Level03 scene.");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // Unpack only this new scene's instances, so structural cleanup never edits shared prefabs.
            foreach (var root in scene.GetRootGameObjects())
                foreach (var instance in root.GetComponentsInChildren<Transform>(true)
                    .Select(t => t.gameObject).Where(PrefabUtility.IsAnyPrefabInstanceRoot).ToArray())
                    if (PrefabUtility.IsAnyPrefabInstanceRoot(instance))
                        PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            var session = Components<GameSession>(scene).Single();
            var world = scene.GetRootGameObjects().Single(o => o.name == "_MirrorWorld").transform;
            var room = scene.GetRootGameObjects().Single(o => o.name == "_Room3D").transform;
            if (session.tuning == null || session.tuning.ages == null || session.tuning.ages.Length != 4
                || session.tuning.ages.Any(p => p == null) || session.checkpoints == null
                || session.side == null || session.room == null || session.sideCamera == null
                || session.roomCamera == null || session.mirrorCamera == null || session.presentation == null)
                throw new InvalidOperationException("The copied Level02 template is missing required shared systems.");

            CloneTuning(session);
            RemoveStudentRoute(scene, world, room, session);
            Material terrain = MaterialAsset("Terrain", new Color(.63f, .61f, .80f));
            Material reference = MaterialAsset("Reference", new Color(222f / 255f, 218f / 255f, 1f));
            var stage = Point("Level03_Adult", world, new Vector3(StartX, 0, PlaneZ));
            Cube("DevelopmentGround", stage, new Vector3(DevelopmentLength * .5f, -.75f, 0),
                new Vector3(DevelopmentLength, 1.5f, 2), terrain, true);
            Cube("LeftBoundary", stage, new Vector3(-.25f, 4, 0), new Vector3(.5f, 10, 2), terrain, true);
            Cube("RightBoundary", stage, new Vector3(DevelopmentLength + .25f, 4, 0), new Vector3(.5f, 10, 2), terrain, true);
            var spawn = Point("AdultSpawn", stage, new Vector3(2f, .06f, 0));
            session.checkpoints.stageSpawns = new[] { spawn, spawn, spawn, spawn };
            session.side.transform.position = spawn.position;
            BuildCheckpoint(stage, spawn, session);
            Label("DevelopmentNote", stage, new Vector3(1, 3.5f, 1),
                "ADULT / LEVEL 03\nDEVELOPMENT AREA", .045f);
            BuildDrawingReference(world, reference);
            ConfigurePresentation(scene, room, session);
            if (session.sideInteractor != null)
                session.sideInteractor.targets = stage.GetComponentsInChildren<SideInteractable>(true);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save the adult development scene.");
            // Existing build-scene order stays intact. The new scene is available for explicit opening.
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath)) scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Selection.activeGameObject = stage.gameObject;
            Debug.Log("Level03 adult scaffold created. Earlier scenes and shared assets were preserved. "
                + "DrawingReference_PendingLegend is inactive and contains terrain only; no route connection or symbol behaviour is assigned.");
        }

        private static void CloneTuning(GameSession session)
        {
            var tuning = UnityEngine.Object.Instantiate(session.tuning);
            tuning.name = "GameTuning_Level03";
            tuning.ages = new AgeProfile[4];
            for (int i = 0; i < 4; i++)
            {
                var profile = UnityEngine.Object.Instantiate(session.tuning.ages[i]);
                profile.name = "Age_" + (LifeAge)i + "_Level03";
                AssetDatabase.CreateAsset(profile, DataFolder + "/" + profile.name + ".asset");
                tuning.ages[i] = profile;
            }
            tuning.outOfBoundsY = -6f; tuning.showDiagnostics = false;
            AssetDatabase.CreateAsset(tuning, DataFolder + "/" + tuning.name + ".asset");
            session.tuning = tuning; session.startingAge = LifeAge.Adult;
        }

        private static void RemoveStudentRoute(Scene scene, Transform world, Transform room, GameSession session)
        {
            var old = world.Find("Level02_Student");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            session.checkpoints.links = session.checkpoints.links == null ? Array.Empty<WorldLink>()
                : session.checkpoints.links.Where(link => link != null).ToArray();
            if (session.sideInteractor != null) session.sideInteractor.targets = Array.Empty<SideInteractable>();
            foreach (var console in Components<StudentConsoleController>(scene))
            { console.zones = Array.Empty<ConsoleUseZone>(); console.enabled = false; }
            foreach (var suitcase in Components<SuitcaseController>(scene)) suitcase.enabled = false;
            foreach (var weights in Components<WeightInventoryController>(scene)) weights.enabled = false;
            foreach (var bat in Components<BatController>(scene)) bat.enabled = false;
            foreach (var clock in Components<SideClock>(scene)) clock.enabled = false;
            foreach (var consoleHud in Components<ConsoleHud>(scene)) consoleHud.gameObject.SetActive(false);
            session.studentConsole = null; session.suitcase = null; session.weights = null;
            foreach (var prop in room.GetComponentsInChildren<LabInteractable>(true))
            {
                if (prop.kind == InteractionKind.Mirror)
                { prop.displayName = "Enter Adult Level 03"; prop.stageLinks = Array.Empty<WorldLink>(); }
                else if (prop.GetComponent<CarryableBlock>() == null)
                    prop.gameObject.SetActive(false);
            }
            // Preserve carryable room blocks if present; remove only references to deleted student geometry.
            if (session.projection != null)
            {
                session.projection.blocks = room.GetComponentsInChildren<CarryableBlock>(true);
                session.projection.platforms = session.projection.platforms == null ? Array.Empty<ProjectedPlatform>()
                    : session.projection.platforms.Where(p => p != null).ToArray();
            }
        }

        private static void BuildCheckpoint(Transform stage, Transform spawn, GameSession session)
        {
            var checkpoint = Point("Checkpoint_AdultStart", stage, spawn.localPosition).gameObject.AddComponent<CheckpointPoint>();
            checkpoint.session = session; checkpoint.ageMask = 4; checkpoint.respawnPoint = spawn;
            checkpoint.useCurrentPuzzle = false; checkpoint.puzzleId = "adult_development_start";
            var sensor = checkpoint.GetComponent<BoxCollider>();
            sensor.isTrigger = true; sensor.center = Vector3.up * .85f; sensor.size = new Vector3(1, 2, 2);
        }

        private static void BuildDrawingReference(Transform world, Material material)
        {
            var reference = Point("DrawingReference_PendingLegend", world, new Vector3(StartX, 0, PlaneZ));
            BuildReferenceBand(Point("01_UpperDrawing", reference, Vector3.zero), LevelThreeLayoutData.Upper, material);
            BuildReferenceBand(Point("02_LowerDrawing", reference, Vector3.zero), LevelThreeLayoutData.Lower, material);
            // It remains inspectable in the hierarchy and cannot introduce unconfirmed collision or traversal.
            reference.gameObject.SetActive(false);
        }

        private static void BuildReferenceBand(Transform parent, LevelThreeLayoutData.TerrainRect[] rectangles, Material material)
        {
            foreach (var r in rectangles)
            {
                float scale = LevelThreeLayoutData.Scale;
                Cube(r.id, parent, new Vector3(((r.left + r.right) * .5f - 16f) * scale,
                    (LevelThreeLayoutData.UpperBaseline - (r.top + r.bottom) * .5f) * scale, 0),
                    new Vector3((r.right - r.left) * scale, (r.bottom - r.top) * scale, 2), material, false);
            }
        }

        private static void ConfigurePresentation(Scene scene, Transform room, GameSession session)
        {
            var presentation = session.presentation;
            presentation.useLevelBounds = true;
            presentation.levelMinX = StartX; presentation.levelMaxX = StartX + DevelopmentLength;
            for (int i = 0; i < presentation.ageDressing.Length; i++)
                if (presentation.ageDressing[i] != null) presentation.ageDressing[i].SetActive(i == (int)LifeAge.Adult);
            var cameraPosition = new Vector3(StartX + 6, 3.2f, PlaneZ - 20);
            session.sideCamera.transform.SetPositionAndRotation(cameraPosition, Quaternion.identity);
            session.mirrorCamera.transform.SetPositionAndRotation(cameraPosition, Quaternion.identity);
            var rig = presentation.cameraRig;
            if (rig != null && rig.sideFollowTarget != null && rig.sideVirtualCamera != null)
            {
                rig.sideFollowTarget.position = cameraPosition + Vector3.forward * 20;
                rig.sideVirtualCamera.transform.position = cameraPosition;
                rig.sideVirtualCamera.PreviousStateIsValid = false;
            }
            foreach (var legacy in Components<LabHud>(scene)) legacy.enabled = false;
            var student = Components<StudentTestHud>(scene).Single();
            student.enabled = false;
            var hud = student.gameObject.AddComponent<AdultStageHud>();
            hud.session = session; hud.roomInteractor = session.checkpoints.interactor; hud.sideInteractor = session.sideInteractor;
            hud.title = student.title; hud.controls = student.controls; hud.prompt = student.prompt; hud.status = student.status;
            hud.message = student.message; hud.menu = student.menu; hud.ageLine = student.ageLine; hud.roomTitle = student.roomTitle;
            if (hud.title != null) hud.title.text = hud.sceneLabel + "\nMIRROR OF LIFE";
            if (hud.menu != null) hud.menu.gameObject.SetActive(false);
            SetLabel(room, "DeskLabel", "ADULT / DEVELOPMENT");
            SetLabel(room, "StateLabel", "LEVEL 03 / ADULT YEARS");
            SetLabel(room, "MirrorLabel", "THE MIRROR / LEVEL 03 [ E ]");
            if (hud.roomTitle != null) hud.roomTitle.text = hud.sceneLabel;
        }

        private static T[] Components<T>(Scene scene) where T : Component
        { return scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<T>(true)).ToArray(); }
        private static Transform Point(string name, Transform parent, Vector3 position)
        { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = position; return t; }
        private static void Cube(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool solid)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
            go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = size;
            var renderer = go.GetComponent<Renderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            if (!solid) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        }
        private static void Label(string name, Transform parent, Vector3 position, string text, float size)
        {
            var go = Point(name, parent, position).gameObject;
            int layer = LayerMask.NameToLayer("MirrorWorldText"); go.layer = layer >= 0 ? layer : 2;
            var label = go.AddComponent<TextMesh>(); label.text = text; label.fontSize = 64;
            label.characterSize = size; label.anchor = TextAnchor.UpperLeft; label.color = Color.white;
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        private static void SetLabel(Transform room, string name, string text)
        {
            var label = room.GetComponentsInChildren<TextMesh>(true).FirstOrDefault(t => t.name == name);
            if (label != null) label.text = text;
        }
        private static Material MaterialAsset(string name, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) throw new InvalidOperationException("The shared URP unlit shader is unavailable.");
            var material = new Material(shader) { name = "M_Level03_" + name };
            material.SetColor("_BaseColor", color); AssetDatabase.CreateAsset(material, ArtFolder + "/" + material.name + ".mat");
            return material;
        }
        private static void RequireUnused(string path)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null || System.IO.File.Exists(path))
                throw new InvalidOperationException("Refusing to overwrite existing asset: " + path);
        }
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int index = path.LastIndexOf('/'); string parent = path.Substring(0, index);
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, path.Substring(index + 1));
        }
    }
}
