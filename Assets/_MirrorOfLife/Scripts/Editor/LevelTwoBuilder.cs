using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    /// <summary>Creates the student route without altering the separate function-test scene.</summary>
    public static partial class LevelTwoBuilder
    {
        private const string Root = FoundationBuilder.Root;
        public const string ScenePath = Root + "/Scenes/Prototype/Level02.unity";
        private const string SourceScene = Root + "/Scenes/Prototype/Level2Test.unity";
        private const string DataFolder = Root + "/Data/Level02";
        private const string ArtFolder = Root + "/Art/Materials/Level02";
        private const string PrefabFolder = Root + "/Prefabs/Levels/Level02";
        public const float DrawingScale = .06f;
        public const float LowerStart = 64f;
        private const float StartX = 180f, PlaneZ = 40f, RouteEnd = 124f;
        private static Material terrain, red, pink, blue, green, amber, white, dark;
        private static GameSession session;
        private static Transform route, upper, lower;

        [MenuItem("Mirror of Life/Create Student Level 02")]
        public static void Build()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before building Level 02.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save the open scenes first. Level 02 never discards unsaved changes.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                throw new InvalidOperationException("Level02 already exists. Edit that scene; the builder will not overwrite it.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScene) == null)
                throw new InvalidOperationException("Level2Test is required as the shared room and camera template.");

            EnsureFolder(DataFolder); EnsureFolder(ArtFolder); EnsureFolder(PrefabFolder);
            if (!AssetDatabase.CopyAsset(SourceScene, ScenePath)) throw new InvalidOperationException("Could not copy the template scene.");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            session = Components<GameSession>(scene).Single();
            var world = scene.GetRootGameObjects().Single(o => o.name == "_MirrorWorld").transform;
            var room = scene.GetRootGameObjects().Single(o => o.name == "_Room3D").transform;
            session.checkpoints.stageSpawns = new Transform[4];
            session.studentConsole.zones = Array.Empty<ConsoleUseZone>();
            session.sideInteractor.targets = Array.Empty<SideInteractable>();
            RemoveChild(world, "Level02_StudentTest");
            RemoveChild(world, "StudentConsoleTest");
            foreach (var clock in Components<SideClock>(scene)) clock.gameObject.SetActive(false);
            CloneTuning();
            CreateMaterials();

            route = Point("Level02_Student", world, new Vector3(StartX, 0, PlaneZ));
            upper = Point("01_UpperDrawingRoute", route, Vector3.zero);
            lower = Point("02_LowerDrawingRoute", route, new Vector3(LowerStart, 0, 0));
            BuildTerrain(upper, LevelTwoLayoutData.UpperGround, LevelTwoLayoutData.UpperBaselineY);
            BuildTerrain(upper, LevelTwoLayoutData.UpperFloating, LevelTwoLayoutData.UpperBaselineY);
            BuildTerrain(lower, LevelTwoLayoutData.LowerGround, LevelTwoLayoutData.LowerBaselineY);
            BuildTerrain(lower, LevelTwoLayoutData.LowerOverhangs, LevelTwoLayoutData.LowerBaselineY);
            var connector = Point("RouteConnection", route, Vector3.zero);
            Floor(connector, "Descent_01", 59.82f, 61.1f, 3f);
            Floor(connector, "Descent_02", 61.1f, 62.4f, 1.5f);
            Floor(connector, "Descent_03", 62.4f, LowerStart, 0f);
            Floor(route, "AdultArrivalFloor", LowerStart + 53.7f, RouteEnd, 0);
            Cube("LeftBoundary", route, new Vector3(-.3f, 5, 0), new Vector3(.6f, 13, 2), terrain);
            Cube("RightBoundary", route, new Vector3(RouteEnd + .3f, 5, 0), new Vector3(.6f, 13, 2), terrain);

            var spawn = Point("StudentSpawn", route, new Vector3(1.5f, .06f, 0));
            var adultSpawn = Point("AdultArrival", route, new Vector3(121, .06f, 0));
            for (int i = 0; i < 4; i++) session.checkpoints.stageSpawns[i] = spawn;
            session.checkpoints.stageSpawns[(int)LifeAge.Adult] = adultSpawn;
            session.side.transform.position = spawn.position;

            BuildPuzzles(room, adultSpawn);
            BuildCheckpoints();
            ConfigurePresentation(scene, room);
            session.studentConsole.zones = route.GetComponentsInChildren<ConsoleUseZone>(true);
            session.sideInteractor.targets = route.GetComponentsInChildren<SideInteractable>(true);
            foreach (var prop in Components<LabInteractable>(scene))
                if (prop.kind == InteractionKind.Mirror) prop.displayName = "Enter Level 02";
            foreach (var component in Components<Component>(scene))
                if (component != null && PrefabUtility.IsPartOfPrefabInstance(component))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save Level02.");
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath)) scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Selection.activeGameObject = route.gameObject;
            Debug.Log("Level02 created from the supplied student route drawing. Level2Test is preserved.");
        }

        private static void CloneTuning()
        {
            var tuning = UnityEngine.Object.Instantiate(session.tuning);
            tuning.name = "GameTuning_Level02";
            tuning.ages = new AgeProfile[session.tuning.ages.Length];
            for (int i = 0; i < tuning.ages.Length; i++)
            {
                var profile = UnityEngine.Object.Instantiate(session.tuning.ages[i]);
                profile.name = "Age_" + (LifeAge)i + "_Level02";
                if (i == (int)LifeAge.Student) profile.maxSlope = 45f;
                AssetDatabase.CreateAsset(profile, DataFolder + "/" + profile.name + ".asset");
                tuning.ages[i] = profile;
            }
            tuning.outOfBoundsY = -6f;
            tuning.showDiagnostics = false;
            AssetDatabase.CreateAsset(tuning, DataFolder + "/" + tuning.name + ".asset");
            session.tuning = tuning;
            session.startingAge = LifeAge.Student;
        }

        private static void CreateMaterials()
        {
            terrain = Mat("Terrain", new Color(.63f, .61f, .80f));
            red = Mat("Door", new Color(1, .27f, .32f));
            pink = Mat("Weight", new Color(1, .64f, .72f));
            blue = Mat("Suitcase", new Color(.16f, .34f, .70f));
            green = Mat("Grass", new Color(.14f, .77f, .37f));
            amber = Mat("Amber", new Color(1, .69f, .18f));
            white = Mat("White", new Color(.91f, .96f, 1));
            dark = Mat("Dark", new Color(.09f, .13f, .20f));
        }

        private static void BuildTerrain(Transform parent, LevelTwoLayoutData.TerrainRect[] rectangles, float baseline)
        {
            foreach (var r in rectangles)
            {
                float width = (r.right - r.left) * DrawingScale;
                float height = (r.bottom - r.top) * DrawingScale;
                Cube(r.id, parent, new Vector3((r.left + r.right) * DrawingScale * .5f,
                    (baseline - (r.top + r.bottom) * .5f) * DrawingScale, 0), new Vector3(width, height, 2), terrain);
            }
        }

        private static void BuildCheckpoints()
        {
            Checkpoint("Start", 1.5f, 0);
            Checkpoint("AfterDoubleJump", 19.2f, 0);
            Checkpoint("BeforeBalance", 35.3f, 0);
            Checkpoint("BeforeWindOne", 44.5f, 0);
            Checkpoint("BeforeWindTwo", 54.2f, 0);
            Checkpoint("LowerRouteStart", LowerStart + .8f, 0);
            Checkpoint("AfterSuitcase", LowerStart + 9.2f, 0);
            Checkpoint("ConstructionStair", LowerStart + 19.2f, 0);
            Checkpoint("Underpass", LowerStart + 34.3f, 0);
            Checkpoint("BeforeFinalDoor", LowerStart + 44.1f, 0);
        }

        private static void Checkpoint(string id, float x, float y)
        {
            var go = Point("Checkpoint_" + id, route, new Vector3(x, y, 0)).gameObject;
            var cp = go.AddComponent<CheckpointPoint>(); cp.session = session; cp.ageMask = 2;
            cp.useCurrentPuzzle = false; cp.puzzleId = "student_" + id;
            cp.respawnPoint = Point("SafePosition", go.transform, new Vector3(0, .06f, 0));
            var box = go.GetComponent<BoxCollider>(); box.isTrigger = true;
            box.center = new Vector3(0, .9f, 0); box.size = new Vector3(.8f, 2, 2);
            var visual = Cube("Marker", go.transform, new Vector3(0, .022f, 0), new Vector3(.1f, .04f, 2), amber, false);
            cp.indicators = new[] { visual.GetComponent<Renderer>() };
        }

        private static void ConfigurePresentation(Scene scene, Transform room)
        {
            session.presentation.useLevelBounds = true;
            session.presentation.levelMinX = StartX;
            session.presentation.levelMaxX = StartX + RouteEnd;
            var cameraPosition = new Vector3(StartX + 6, 3.2f, PlaneZ - 20);
            session.sideCamera.transform.SetPositionAndRotation(cameraPosition, Quaternion.identity);
            session.mirrorCamera.transform.SetPositionAndRotation(cameraPosition, Quaternion.identity);
            var rig = session.presentation.cameraRig;
            if (rig != null)
            {
                rig.sideFollowTarget.position = cameraPosition + Vector3.forward * 20;
                rig.sideVirtualCamera.transform.position = cameraPosition;
                rig.sideVirtualCamera.PreviousStateIsValid = false;
            }
            var hud = Components<StudentTestHud>(scene).Single();
            hud.sceneTitle = "STUDENT / LEVEL 02";
            hud.roomTitleText = "STUDENT / LEVEL 02";
            hud.routeStatusLabel = "LEVEL 02 / STUDENT";
            hud.clock = null;
            SetLabel(room, "DeskLabel", "STUDENT / SUPPLY TABLE");
            SetLabel(room, "StateLabel", "LEVEL 02 / STUDENT YEARS");
            SetLabel(room, "MirrorLabel", "THE MIRROR / LEVEL 02 [ E ]");
            Label("RouteIntroduction", upper, new Vector3(1, 4, 1), "STUDENT YEARS\nSPACE / DOUBLE JUMP", .045f);
            Label("LowerRoute", lower, new Vector3(0, 4.7f, 1), "THE WAY TO WORK", .045f);
        }

        private static T[] Components<T>(Scene scene) where T : Component
        { return scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<T>(true)).ToArray(); }
        private static void RemoveChild(Transform parent, string name)
        { var child = parent.Find(name); if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject); }
        private static Transform Point(string name, Transform parent, Vector3 position)
        { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = position; return t; }
        private static void Floor(Transform parent, string name, float left, float right, float top)
        { Cube(name, parent, new Vector3((left + right) * .5f, (top - 1.5f) * .5f, 0), new Vector3(right - left, top + 1.5f, 2), terrain); }
        private static GameObject Cube(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool solid = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
            go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = size;
            var renderer = go.GetComponent<Renderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            if (!solid) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
        private static void Label(string name, Transform parent, Vector3 position, string text, float size)
        {
            var go = Point(name, parent, position).gameObject;
            int layer = LayerMask.NameToLayer("MirrorWorldText"); go.layer = layer >= 0 ? layer : 2;
            var label = go.AddComponent<TextMesh>(); label.text = text; label.fontSize = 64;
            label.characterSize = size; label.anchor = TextAnchor.UpperLeft; label.color = white.color;
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        private static Material Mat(string name, Color color)
        {
            string path = ArtFolder + "/M_Level02_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_Level02_" + name };
            material.SetColor("_BaseColor", color); AssetDatabase.CreateAsset(material, path); return material;
        }
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int index = path.LastIndexOf('/'); string parent = path.Substring(0, index);
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, path.Substring(index + 1));
        }
        private static void SetLabel(Transform parent, string name, string text)
        {
            var label = parent.GetComponentsInChildren<TextMesh>(true).FirstOrDefault(t => t.name == name);
            if (label != null) label.text = text;
        }
        static partial void BuildPuzzles(Transform room, Transform adultSpawn);
    }
}
