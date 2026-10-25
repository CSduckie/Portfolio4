using System;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    /// <summary>Adds the M2 construction console to the existing sandbox without rebuilding it.</summary>
    public static class StudentConsoleSceneBuilder
    {
        private const string Root = FoundationBuilder.Root;
        private const string MaterialFolder = Root + "/Art/Materials/Level2Test";
        private const string ConsolePrefab = Root + "/Prefabs/Items/PF_GameConsole.prefab";
        private const string ZonePrefab = Root + "/Prefabs/Items/PF_ConsoleUseZone.prefab";

        [MenuItem("Mirror of Life/Add Student Console to Level2Test")]
        public static void Upgrade()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before adding the console.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != LevelTwoTestBuilder.ScenePath)
                throw new InvalidOperationException("Open Level2Test before adding the student console.");
            var session = Components<GameSession>(scene).Single();
            var hud = Components<StudentTestHud>(scene).Single();
            var world = scene.GetRootGameObjects().Single(go => go.name == "_MirrorWorld").transform;
            var room = scene.GetRootGameObjects().Single(go => go.name == "_Room3D").transform;
            EnsureFolder(MaterialFolder);
            EnsureFolder(Root + "/Prefabs/Items");
            var body = Material("M_ConsoleBody", new Color(.16f, .19f, .28f));
            var screen = Material("M_ConsoleScreen", new Color(.28f, .81f, .71f));
            var detail = Material("M_ConsoleDetail", new Color(.85f, .91f, .94f));
            var gridMaterial = Material("M_ConsoleGrid", new Color(.14f, .25f, .31f));
            var frameMaterial = Material("M_ConsoleFrame", new Color(.31f, .57f, .63f));
            var pieces = new[]
            {
                Material("M_Piece_I", new Color(.27f, .81f, .90f)),
                Material("M_Piece_O", new Color(.98f, .80f, .29f)),
                Material("M_Piece_T", new Color(.67f, .43f, .90f)),
                Material("M_Piece_S", new Color(.33f, .82f, .49f)),
                Material("M_Piece_Z", new Color(.94f, .34f, .39f)),
                Material("M_Piece_J", new Color(.30f, .49f, .92f)),
                Material("M_Piece_L", new Color(.98f, .60f, .28f))
            };

            var prefab = CreateConsolePrefab(body, screen, detail);
            var pickup = room.Find("GameConsole");
            if (pickup == null)
            {
                pickup = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, room)).transform;
                pickup.name = "GameConsole";
                pickup.position = new Vector3(6, 1.51f, 1.9f);
                var prop = pickup.GetComponent<LabInteractable>();
                prop.session = session;
                prop.homePosition = pickup.position;
                PrefabUtility.RecordPrefabInstancePropertyModifications(prop);
                PrefabUtility.RecordPrefabInstancePropertyModifications(pickup);
            }

            var fixtures = world.Find("StudentConsoleTest");
            if (fixtures == null) fixtures = Point("StudentConsoleTest", world, Vector3.zero);
            var boardTransform = fixtures.Find("ConstructionBoard");
            bool newBoard = boardTransform == null;
            if (newBoard) boardTransform = Point("ConstructionBoard", fixtures, new Vector3(207, 0, 40));
            var board = boardTransform.GetComponent<TetrominoBoard>();
            if (board == null) board = boardTransform.gameObject.AddComponent<TetrominoBoard>();
            board.protectedPlayer = session.side;
            if (newBoard)
            {
                board.columns = 10;
                board.rows = 12;
                board.cellSize = .7f;
                board.depth = .8f;
                board.fallInterval = .4f;
                board.pieceMaterials = pieces;
                board.obstacleMask = Physics.DefaultRaycastLayers;
                BuildBoardFrame(board, gridMaterial, frameMaterial);
            }

            var zoneTransform = fixtures.Find("ConsoleUseZone");
            if (zoneTransform == null)
            {
                var zoneAsset = CreateZonePrefab();
                zoneTransform = ((GameObject)PrefabUtility.InstantiatePrefab(zoneAsset, fixtures)).transform;
                zoneTransform.name = "ConsoleUseZone";
                zoneTransform.position = new Vector3(201, 0, 40);
                var volume = zoneTransform.GetComponent<BoxCollider>();
                volume.center = new Vector3(0, 1.45f, 0);
                volume.size = new Vector3(4, 3, 3);
                var useZone = zoneTransform.GetComponent<ConsoleUseZone>();
                useZone.useVolume = volume;
                useZone.session = session;
                useZone.board = board;
                PrefabUtility.RecordPrefabInstancePropertyModifications(zoneTransform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(volume);
                PrefabUtility.RecordPrefabInstancePropertyModifications(useZone);
            }
            var configuredZone = zoneTransform.GetComponent<ConsoleUseZone>();
            if (configuredZone.areaMarker == null)
            {
                var marker = Cube("UseAreaMarker", zoneTransform, new Vector3(0, .012f, 0), new Vector3(4, .024f, 3), screen);
                UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
                configuredZone.areaMarker = marker.transform;
                configuredZone.UpdateAreaMarker();
                PrefabUtility.RecordPrefabInstancePropertyModifications(configuredZone);
            }
            if (zoneTransform.Find("UseAreaLabel") == null)
                Label("UseAreaLabel", zoneTransform, new Vector3(-1.9f, 2.4f, -1.1f), "GAME CONSOLE / USE AREA\nSTAND HERE + F", .055f);

            var controller = session.GetComponent<StudentConsoleController>();
            if (controller == null) controller = session.gameObject.AddComponent<StudentConsoleController>();
            controller.session = session;
            controller.zones = Components<ConsoleUseZone>(scene);
            session.studentConsole = controller;
            var consoleHud = hud.GetComponentInChildren<ConsoleHud>(true);
            if (consoleHud == null)
            {
                var go = new GameObject("ConsoleHud", typeof(RectTransform), typeof(CanvasGroup));
                go.transform.SetParent(hud.transform, false);
                consoleHud = go.AddComponent<ConsoleHud>();
            }
            consoleHud.session = session;

            // A plain continuous extension keeps this a feature fixture rather than a designed route.
            var floor = world.Find("Level02_StudentTest/FlatTestFloor");
            if (floor != null && floor.localScale.x < 46)
            {
                floor.localPosition = new Vector3(23, -.5f, 0);
                floor.localScale = new Vector3(46, 1, 2);
            }
            session.presentation.levelMaxX = Mathf.Max(session.presentation.levelMaxX, 226);
            SetLabel(room, "StateLabel", "GAME CONSOLE\nE PICK UP / F USE IN MARKED AREA");
            SetLabel(room, "DeskLabel", "STUDENT / LEVEL 2 TEST\nJUMP TWICE + CONSOLE CONSTRUCTION");
            EditorUtility.SetDirty(session);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Level2Test.");
            Selection.activeGameObject = zoneTransform.gameObject;
            Debug.Log("Student console added to Level2Test. Edit ConsoleUseZone's BoxCollider or Scene handles to configure its area.");
        }

        private static T[] Components<T>(Scene scene) where T : Component
        {
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        }

        private static GameObject CreateConsolePrefab(Material body, Material screen, Material detail)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(ConsolePrefab);
            if (existing != null) return existing;
            var go = new GameObject("PF_GameConsole", typeof(BoxCollider), typeof(LabInteractable));
            var solid = go.GetComponent<BoxCollider>();
            solid.size = new Vector3(1.2f, .4f, .8f);
            var shell = Cube("Body", go.transform, Vector3.zero, new Vector3(1.2f, .4f, .8f), body);
            Cube("Screen", go.transform, new Vector3(0, .21f, 0), new Vector3(.56f, .03f, .53f), screen);
            Cube("Pad_Horizontal", go.transform, new Vector3(-.44f, .22f, 0), new Vector3(.2f, .035f, .065f), detail);
            Cube("Pad_Vertical", go.transform, new Vector3(-.44f, .22f, 0), new Vector3(.065f, .035f, .2f), detail);
            Cube("Button_A", go.transform, new Vector3(.41f, .22f, .1f), new Vector3(.09f, .035f, .09f), detail);
            Cube("Button_B", go.transform, new Vector3(.49f, .22f, -.08f), new Vector3(.09f, .035f, .09f), detail);
            foreach (var collider in go.GetComponentsInChildren<Collider>())
                if (collider != solid) UnityEngine.Object.DestroyImmediate(collider);
            var prop = go.GetComponent<LabInteractable>();
            prop.kind = InteractionKind.Acquire;
            prop.itemId = "game_console";
            prop.displayName = "Pick up game console";
            prop.description = "Use the console inside the marked mirror-world area.";
            prop.ageMask = 2;
            prop.stageLinks = Array.Empty<WorldLink>();
            prop.visual = shell.GetComponent<Renderer>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, ConsolePrefab);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateZonePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(ZonePrefab);
            if (existing != null) return existing;
            var go = new GameObject("PF_ConsoleUseZone", typeof(BoxCollider), typeof(ConsoleUseZone));
            var volume = go.GetComponent<BoxCollider>();
            volume.isTrigger = true;
            volume.center = new Vector3(0, 1.45f, 0);
            volume.size = new Vector3(4, 3, 3);
            go.GetComponent<ConsoleUseZone>().useVolume = volume;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, ZonePrefab);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void BuildBoardFrame(TetrominoBoard board, Material grid, Material frame)
        {
            float width = board.columns * board.cellSize;
            float height = board.rows * board.cellSize;
            var root = Point("GridFrame", board.transform, Vector3.zero);
            for (int column = 0; column <= board.columns; column++)
                Line("Column_" + column, root, new Vector3(column * board.cellSize, 0, .6f),
                    new Vector3(column * board.cellSize, height, .6f), .012f, grid);
            for (int row = 0; row <= board.rows; row++)
                Line("Row_" + row, root, new Vector3(0, row * board.cellSize, .6f),
                    new Vector3(width, row * board.cellSize, .6f), .012f, grid);
            Line("Left", root, new Vector3(0, 0, .6f), new Vector3(0, height, .6f), .055f, frame);
            Line("Right", root, new Vector3(width, 0, .6f), new Vector3(width, height, .6f), .055f, frame);
            Line("Bottom", root, new Vector3(0, 0, .6f), new Vector3(width, 0, .6f), .055f, frame);
            Line("Top", root, new Vector3(0, height, .6f), new Vector3(width, height, .6f), .055f, frame);
            Label("BoardLabel", root, new Vector3(width * .5f, height + .6f, .6f), "TETROMINO / BUILD MODE", .055f);
            root.Find("BoardLabel").GetComponent<TextMesh>().anchor = TextAnchor.MiddleCenter;
        }

        private static void Line(string name, Transform parent, Vector3 from, Vector3 to, float width, Material material)
        {
            var go = new GameObject(name, typeof(LineRenderer));
            go.transform.SetParent(parent, false);
            var line = go.GetComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.widthMultiplier = width;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
        }

        private static Material Material(string name, Color color)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.name = name;
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int separator = path.LastIndexOf('/');
            string parent = path.Substring(0, separator);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(separator + 1));
        }

        private static Transform Point(string name, Transform parent, Vector3 localPosition)
        {
            var transform = new GameObject(name).transform;
            transform.SetParent(parent, false);
            transform.localPosition = localPosition;
            return transform;
        }

        private static GameObject Cube(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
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
            label.color = new Color(.82f, .94f, .94f);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void SetLabel(Transform root, string name, string text)
        {
            var target = root.Find(name);
            if (target != null && target.TryGetComponent<TextMesh>(out var label)) label.text = text;
        }
    }

    [CustomEditor(typeof(ConsoleUseZone))]
    public sealed class ConsoleUseZoneEditor : UnityEditor.Editor
    {
        private readonly BoxBoundsHandle bounds = new BoxBoundsHandle();

        private void OnSceneGUI()
        {
            var zone = (ConsoleUseZone)target;
            var volume = zone.useVolume != null ? zone.useVolume : zone.GetComponent<BoxCollider>();
            if (volume == null) return;
            using (new Handles.DrawingScope(new Color(.3f, .9f, .82f), volume.transform.localToWorldMatrix))
            {
                bounds.center = volume.center;
                bounds.size = volume.size;
                EditorGUI.BeginChangeCheck();
                bounds.DrawHandle();
                if (!EditorGUI.EndChangeCheck()) return;
                Undo.RecordObject(volume, "Resize console use area");
                volume.center = bounds.center;
                volume.size = bounds.size;
                if (zone.areaMarker != null) Undo.RecordObject(zone.areaMarker, "Resize console area marker");
                zone.UpdateAreaMarker();
                EditorUtility.SetDirty(volume);
                PrefabUtility.RecordPrefabInstancePropertyModifications(volume);
            }
        }
    }
}
