using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    /// <summary>Copies the shared room and camera infrastructure into a self-contained student sandbox.</summary>
    public static class LevelTwoTestBuilder
    {
        private const string Root = FoundationBuilder.Root;
        private const string SourceScene = Root + "/Scenes/Prototype/Level1TestScene.unity";
        public const string ScenePath = Root + "/Scenes/Prototype/Level2Test.unity";
        private const string DataFolder = Root + "/Data/Level2Test";
        private const float StartX = 180f;
        private const float EndX = 208f;
        private const float PlaneZ = 40f;

        [MenuItem("Mirror of Life/Create Student Level2Test Scene")]
        public static void Build()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before creating Level2Test.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save the open scenes before creating Level2Test.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                throw new InvalidOperationException("Level2Test already exists. The builder never overwrites an existing scene.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScene) == null)
                throw new InvalidOperationException("Level1TestScene is required as the shared room/camera template.");
            if (AssetDatabase.IsValidFolder(DataFolder))
                throw new InvalidOperationException("Level2Test data already exists. Inspect those assets before creating another sandbox.");

            if (!AssetDatabase.CopyAsset(SourceScene, ScenePath))
                throw new InvalidOperationException("Could not create the Level2Test scene copy.");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var session = Components<GameSession>(scene).Single();
            var legacyHud = Components<LabHud>(scene).Single();
            if (session.tuning == null || session.tuning.ages == null || session.tuning.ages.Length != 4 ||
                session.tuning.ages.Any(profile => profile == null) || session.side == null ||
                session.room == null || session.projection == null || session.transition == null ||
                session.presentation == null || session.checkpoints == null)
                throw new InvalidOperationException("The source scene is missing shared gameplay references.");

            // All subsequent edits are scene-local. Unpacking the copy prevents child deletion or
            // reference cleanup from mutating any of the M1 prefab assets.
            var prefabRoots = Components<Transform>(scene)
                .Where(t => PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                .Select(t => t.gameObject).ToArray();
            foreach (var instance in prefabRoots)
                if (instance != null && PrefabUtility.IsPartOfPrefabInstance(instance))
                    PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            CloneTuning(session);
            session.startingAge = LifeAge.Student;
            var world = scene.GetRootGameObjects().Single(go => go.name == "_MirrorWorld").transform;
            var room = scene.GetRootGameObjects().Single(go => go.name == "_Room3D").transform;
            StripChildGameplay(scene, session, world, room);
            Transform sandbox = BuildMovementFixtures(session, world);
            ConfigureCameras(session);
            ConfigureHud(session, legacyHud, room);
            ConfigureRoomLabels(room);

            // Existing age dressing is harmless room furniture; show only the student set in edit mode.
            for (int i = 0; i < session.presentation.ageDressing.Length; i++)
                session.presentation.ageDressing[i].SetActive(i == (int)LifeAge.Student);
            EditorUtility.SetDirty(session.tuning);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Level2Test was created but could not be saved.");
            var buildScenes = EditorBuildSettings.scenes.ToList();
            if (!buildScenes.Any(entry => entry.path == ScenePath))
                buildScenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = buildScenes.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = sandbox.gameObject;
            Debug.Log("Level2Test created: student start, two jump fixtures, checkpoint, shared room and mirror transition. No story route.");
        }

        private static T[] Components<T>(Scene scene) where T : Component
        {
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        }

        private static void CloneTuning(GameSession session)
        {
            AssetDatabase.CreateFolder(Root + "/Data", "Level2Test");
            var original = session.tuning;
            var tuning = UnityEngine.Object.Instantiate(original);
            tuning.name = "GameTuning_Level2Test";
            tuning.ages = new AgeProfile[original.ages.Length];
            for (int i = 0; i < original.ages.Length; i++)
            {
                var profile = UnityEngine.Object.Instantiate(original.ages[i]);
                profile.name = "Age_" + (LifeAge)i + "_Level2Test";
                AssetDatabase.CreateAsset(profile, DataFolder + "/" + profile.name + ".asset");
                tuning.ages[i] = profile;
            }
            tuning.pauseSideWorldInRoom = true;
            tuning.showDiagnostics = false;
            AssetDatabase.CreateAsset(tuning, DataFolder + "/" + tuning.name + ".asset");
            session.tuning = tuning;
        }

        private static void StripChildGameplay(Scene scene, GameSession session, Transform world, Transform room)
        {
            session.checkpoints.links = Array.Empty<WorldLink>();
            session.checkpoints.stageSpawns = Array.Empty<Transform>();
            session.projection.source = null;
            session.projection.preview = null;
            session.projection.blocks = Array.Empty<CarryableBlock>();
            session.projection.platforms = Array.Empty<ProjectedPlatform>();
            foreach (Transform child in world.Cast<Transform>().ToArray())
                if (child.name == "_LegacyAcceptance" || child.name == "Level01_Child" ||
                    child.name == "ProjectionPlatforms" || child.name.StartsWith("Stage_"))
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            RemoveChild(room, "_LegacyInteractions");
            RemoveChild(room, "Level01Items");
            RemoveChild(room, "PlacementSocket");

            foreach (var prop in Components<LabInteractable>(scene))
            {
                if (prop.kind != InteractionKind.Mirror)
                    UnityEngine.Object.DestroyImmediate(prop.gameObject);
                else
                {
                    prop.stageLinks = Array.Empty<WorldLink>();
                    prop.ageMask = 15;
                    prop.displayName = "Enter student test";
                }
            }
            foreach (var platform in Components<ProjectedPlatform>(scene))
                UnityEngine.Object.DestroyImmediate(platform.gameObject);
            foreach (var bubble in Components<BubbleController>(scene))
                UnityEngine.Object.DestroyImmediate(bubble);
            session.bubbles = null;
            session.side.bubbles = null;
            foreach (var diagnostic in Components<LabDiagnostics>(scene))
                UnityEngine.Object.DestroyImmediate(diagnostic);

            var interactor = session.checkpoints.interactor;
            if (interactor.preview != null) UnityEngine.Object.DestroyImmediate(interactor.preview.gameObject);
            interactor.preview = null;
            interactor.previewRenderer = null;
            interactor.gridPlacement = null;
            foreach (var grid in Components<MirrorGridPlacement>(scene))
                UnityEngine.Object.DestroyImmediate(grid);
            if (session.sideInteractor != null) session.sideInteractor.targets = Array.Empty<SideInteractable>();
        }

        private static Transform BuildMovementFixtures(GameSession session, Transform world)
        {
            var sandbox = new GameObject("Level02_StudentTest").transform;
            sandbox.SetParent(world, false);
            sandbox.position = new Vector3(StartX, 0, PlaneZ);
            var terrain = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Level01/M_Level01_Terrain.mat");
            var accent = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Level01/M_Level01_Amber.mat");
            Cube("FlatTestFloor", sandbox, new Vector3(14, -.5f, 0), new Vector3(28, 1, 2), terrain);
            Cube("JumpPad_One", sandbox, new Vector3(9, .65f, 0), new Vector3(2, 1.3f, 2), terrain);
            Cube("JumpPad_Two", sandbox, new Vector3(14, 1.4f, 0), new Vector3(2, 2.8f, 2), terrain);
            Label("JumpLabel", sandbox, new Vector3(8, 2.1f, -1.1f), "JUMP\nSPACE", .06f);
            Label("DoubleJumpLabel", sandbox, new Vector3(13, 3.65f, -1.1f), "DOUBLE JUMP\nSPACE, SPACE", .06f);
            Label("TestLabel", sandbox, new Vector3(1, 4.8f, 1), "STUDENT / FUNCTION TEST", .075f);

            Transform spawn = Point("StudentSpawn", sandbox, new Vector3(2, .06f, 0));
            session.checkpoints.stageSpawns = new[] { spawn, spawn, spawn, spawn };
            session.side.transform.position = spawn.position;
            var checkpoint = Point("TestCheckpoint", sandbox, new Vector3(21, .06f, 0));
            var marker = checkpoint.gameObject.AddComponent<CheckpointPoint>();
            marker.session = session;
            marker.ageMask = 2;
            marker.useCurrentPuzzle = false;
            marker.puzzleId = "student_test";
            marker.respawnPoint = Point("SafePosition", checkpoint, Vector3.zero);
            var volume = marker.GetComponent<BoxCollider>();
            volume.isTrigger = true;
            volume.center = new Vector3(0, .8f, 0);
            volume.size = new Vector3(1.4f, 2, 2);
            var strip = Cube("CheckpointStrip", checkpoint, new Vector3(0, -.04f, 0), new Vector3(.2f, .025f, 2), accent);
            UnityEngine.Object.DestroyImmediate(strip.GetComponent<Collider>());
            marker.indicators = new[] { strip.GetComponent<Renderer>() };
            Label("CheckpointLabel", checkpoint, new Vector3(-1, 1.6f, -1.1f), "CHECKPOINT\nBACKSPACE / RETURN", .05f);

            foreach (var clock in world.GetComponentsInChildren<SideClock>(true))
            {
                clock.transform.position = new Vector3(204, 3, PlaneZ);
                var solid = clock.GetComponent<Collider>();
                if (solid != null) UnityEngine.Object.DestroyImmediate(solid);
            }
            return sandbox;
        }

        private static void ConfigureCameras(GameSession session)
        {
            session.presentation.useLevelBounds = true;
            session.presentation.levelMinX = StartX;
            session.presentation.levelMaxX = EndX;
            var position = new Vector3(StartX + 6, 3.2f, PlaneZ - 20);
            session.sideCamera.transform.position = position;
            session.mirrorCamera.transform.position = position;
            var rig = session.presentation.cameraRig;
            if (rig != null && rig.sideFollowTarget != null)
            {
                rig.sideFollowTarget.position = new Vector3(StartX + 6, 3.2f, PlaneZ);
                if (rig.sideVirtualCamera != null)
                {
                    rig.sideVirtualCamera.transform.position = position;
                    rig.sideVirtualCamera.PreviousStateIsValid = false;
                }
            }
        }

        private static void ConfigureHud(GameSession session, LabHud legacy, Transform room)
        {
            legacy.enabled = false;
            legacy.showPlacementPreview = false;
            var hud = legacy.gameObject.AddComponent<StudentTestHud>();
            hud.session = session;
            hud.interactor = session.checkpoints.interactor;
            hud.sideInteractor = session.sideInteractor;
            hud.clock = legacy.clock;
            hud.title = legacy.title;
            hud.controls = legacy.controls;
            hud.prompt = legacy.prompt;
            hud.status = legacy.status;
            hud.message = legacy.message;
            hud.menu = legacy.menu;
            hud.ageLine = legacy.ageLine;
            hud.roomTitle = session.presentation.roomTitle;
            session.presentation.roomTitle = null;
            hud.title.fontSize = 23;
            hud.title.text = "STUDENT / LEVEL 2 TEST\nMIRROR OF LIFE";
            hud.controls.rectTransform.sizeDelta = new Vector2(286, 220);
            var backing = legacy.transform.Find("ControlsBacking");
            if (backing != null) backing.GetComponent<RectTransform>().sizeDelta = new Vector2(320, 246);
            hud.status.text = "M2 / STUDENT FUNCTION TEST";
            hud.controls.text = "THE ROOM\nWASD  Move\nMOUSE  Look\nE  Enter mirror\nESC  Pause";
            hud.prompt.text = "Face the mirror and press E to begin the student test.";
            hud.message.text = "";
            hud.menu.gameObject.SetActive(false);
            foreach (var inventory in legacy.GetComponentsInChildren<InventoryHud>(true)) inventory.session = session;
            if (hud.roomTitle != null) hud.roomTitle.text = "STUDENT / LEVEL 2 TEST";
        }

        private static void ConfigureRoomLabels(Transform room)
        {
            SetLabel(room, "DeskLabel", "STUDENT / MOVEMENT TEST\nENTER THE MIRROR");
            SetLabel(room, "StateLabel", "LEVEL 2 TEST\nFUNCTION SANDBOX");
            SetLabel(room, "MirrorLabel", "THE MIRROR / STUDENT TEST [ E ]");
        }

        private static void SetLabel(Transform root, string name, string text)
        {
            var label = root.GetComponentsInChildren<TextMesh>(true).FirstOrDefault(value => value.name == name);
            if (label != null) label.text = text;
        }

        private static void RemoveChild(Transform root, string name)
        {
            var child = root.Find(name);
            if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject);
        }

        private static Transform Point(string name, Transform parent, Vector3 localPosition)
        {
            var result = new GameObject(name).transform;
            result.SetParent(parent, false);
            result.localPosition = localPosition;
            return result;
        }

        private static GameObject Cube(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            if (material != null) renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private static void Label(string name, Transform parent, Vector3 position, string text, float size)
        {
            var go = Point(name, parent, position).gameObject;
            int layer = LayerMask.NameToLayer("MirrorWorldText");
            go.layer = layer >= 0 ? layer : 2;
            var label = go.AddComponent<TextMesh>();
            label.text = text;
            label.characterSize = size;
            label.fontSize = 64;
            label.anchor = TextAnchor.UpperLeft;
            label.color = new Color(.9f, .95f, 1f);
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
