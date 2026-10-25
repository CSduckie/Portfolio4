using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace MirrorOfLife.Editor
{
    public static partial class LevelTwoBuilder
    {
        static partial void BuildPuzzles(Transform room, Transform adultSpawn)
        {
            BuildRoomSupplies(room);
            var gates = Point("GatePuzzles", route, Vector3.zero);
            var a = Door(gates, "Door_A", 25.56f, 0, 3.8f);
            var b = Door(gates, "Door_B", 34.08f, 1.56f, 3.8f);
            var c = Door(gates, "Door_C", 50.94f, 2.88f, 7.5f);
            var d = Door(gates, "Door_D", LowerStart + 36.86f, 0, 1.62f);
            var f = Door(gates, "Door_F", LowerStart + 46.42f, 0, 1.62f);
            Plate(gates, "Pressure_A", 21.39f, 0, a);
            Plate(gates, "Pressure_B", 29.88f, 0, b);
            Plate(gates, "Pressure_C", 47.13f, 4.5f, c);
            Plate(gates, "Pressure_D", LowerStart + 34.08f, 0, d);
            var balanceA = Balance("Balance_01", 37.5f, 40.14f, 1.85f, 1.55f);
            var balanceB = Balance("Balance_02", 54.03f, 57.12f, 2.2f, 1.55f);
            Plate(balanceB.leftPan, "Pressure_OnBalance", 0, .08f, f);
            Label("FinalGateLink", balanceB.leftPan, new Vector3(-.6f, .8f, 1), "LINK / F", .035f);
            Label("FinalGateLabel", gates, new Vector3(LowerStart + 45.7f, 2.6f, 1), "GATE F", .035f);
            BuildBat(room, f);
            Grass("Grass_01", 48.7f, 0, 6.6f);
            Grass("Grass_02", 57.13f, 0, 6.7f);
            BuildConstructionBoard();
            var goalRoot = Point("WorkArrival", route, new Vector3(LowerStart + 51.7f, 0, 0));
            var goal = goalRoot.gameObject.AddComponent<StudentLevelGoal>();
            goal.session = session; goal.advanceToAdult = true; goal.adultSpawn = adultSpawn;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LevelThreeBuilder.ScenePath) != null)
            {
                goal.nextSceneName = "Level03";
                goal.requiredInventoryIds = new[] { "baseball_bat", "lighter", "suitcase" };
            }
            goal.displayName = "Start work / Return game console"; goal.interactionRadius = 2;
            goal.interactionPoint = Point("InteractionPoint", goalRoot, Vector3.up * .8f);
            Cube("Counter", goalRoot, new Vector3(.5f, .42f, 0), new Vector3(1.3f, .84f, .7f), blue);
            Cube("Person", goalRoot, new Vector3(.7f, 1.45f, .45f), new Vector3(.5f, 1.4f, .5f), amber, false);
            Label("WorkLabel", goalRoot, new Vector3(-1.8f, 3.0f, 1), "START WORK\nE / RETURN GAME CONSOLE", .042f);
            BuildSuitcase(room);
        }

        private static void BuildRoomSupplies(Transform room)
        {
            var supplies = Point("StudentSupplies", room, Vector3.zero);
            var lighter = Point("GameLighter", supplies, new Vector3(4.8f, 1.52f, 1.9f)).gameObject;
            var hit = lighter.AddComponent<BoxCollider>(); hit.size = new Vector3(.3f, .5f, .2f);
            Cube("Body", lighter.transform, Vector3.zero, new Vector3(.3f, .4f, .2f), amber, false);
            Cube("Cap", lighter.transform, new Vector3(0, .24f, 0), new Vector3(.3f, .12f, .2f), white, false);
            var item = lighter.AddComponent<LabInteractable>(); item.kind = InteractionKind.Acquire;
            item.itemId = "lighter"; item.ageMask = 2; item.session = session; item.displayName = "Pick up lighter";
            item.visual = lighter.GetComponentInChildren<Renderer>(); item.stageLinks = Array.Empty<WorldLink>();
            PrefabUtility.SaveAsPrefabAsset(lighter, PrefabFolder + "/PF_StudentLighter.prefab");
            BuildWeights(room);
        }

        private static LockedDoor Door(Transform parent, string name, float x, float floor, float height)
        {
            var go = Cube(name, parent, new Vector3(x, floor + height * .5f, 0), new Vector3(.36f, height, 2), red);
            var door = go.AddComponent<LockedDoor>(); door.session = session; door.solidCollider = go.GetComponent<Collider>();
            door.closedVisuals = new[] { go.GetComponent<Renderer>() };
            return door;
        }

        private static WeightedPressurePlate Plate(Transform parent, string name, float x, float floor, LockedDoor door)
        {
            var go = Point(name, parent, new Vector3(x, floor, 0)).gameObject;
            var plate = go.AddComponent<WeightedPressurePlate>(); plate.session = session;
            plate.sensor = go.GetComponent<BoxCollider>(); plate.sensor.isTrigger = true;
            plate.sensor.center = new Vector3(0, .16f, 0); plate.sensor.size = new Vector3(.85f, .32f, 1.8f);
            plate.latch = true; plate.allowPlayer = false; plate.requiredMass = 1;
            plate.doors = door != null ? new[] { door } : Array.Empty<LockedDoor>();
            var pad = Cube("RedPad", go.transform, new Vector3(0, .045f, 0), new Vector3(.72f, .09f, 1.4f), red);
            plate.indicators = new[] { pad.GetComponent<Renderer>() };
            return plate;
        }

        private static BalancePlatform Balance(string name, float leftX, float rightX, float baseHeight, float travel)
        {
            var root = Point(name, upper, Vector3.zero);
            var balance = root.gameObject.AddComponent<BalancePlatform>(); balance.session = session;
            balance.includePlayer = true; balance.playerMass = 1;
            balance.maximumTravel = travel; balance.travelSpeed = .8f; balance.supportTolerance = .2f;
            var left = Point("LeftPan", root, new Vector3(leftX, baseHeight, 0)).gameObject;
            var leftSolid = Cube("Surface", left.transform, Vector3.zero, new Vector3(1.35f, .16f, 2), amber);
            var right = Point("RightPan", root, new Vector3(rightX, baseHeight, 0)).gameObject;
            var rightSolid = Cube("Surface", right.transform, Vector3.zero, new Vector3(1.35f, .16f, 2), amber);
            balance.leftPan = left.transform; balance.rightPan = right.transform;
            balance.leftSurface = leftSolid.GetComponent<Collider>(); balance.rightSurface = rightSolid.GetComponent<Collider>();
            var line = Point("BalanceLine", root, Vector3.zero).gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true; line.positionCount = 2; line.widthMultiplier = .035f; line.sharedMaterial = white;
            line.SetPositions(new[] { left.transform.position, right.transform.position }); balance.jointLine = line;
            line.shadowCastingMode = ShadowCastingMode.Off;
            return balance;
        }

        private static BurnableGrass Grass(string name, float x, float y, float height)
        {
            var root = Point(name, upper, new Vector3(x, y, 0));
            var grass = root.gameObject.AddComponent<BurnableGrass>(); grass.session = session;
            grass.duration = 8; grass.liftSpeed = 6; grass.interactionRadius = 2; grass.reusable = true;
            var box = root.GetComponent<BoxCollider>(); box.center = new Vector3(0, height * .5f, 0);
            box.size = new Vector3(1.7f, height, 2); box.isTrigger = true; grass.updraftVolume = box;
            grass.interactionPoint = Point("InteractionPoint", root, Vector3.up * .5f);
            for (int i = 0; i < 5; i++)
            {
                var leaf = Cube("Leaf_" + i, root, new Vector3((i - 2) * .14f, .16f, 0), new Vector3(.14f, .45f, .7f), green, false);
                leaf.transform.localRotation = Quaternion.Euler(0, 0, (i - 2) * -15);
            }
            var effect = Point("UpdraftVisual", root, Vector3.zero);
            for (int i = 0; i < 7; i++)
            {
                float h = .6f + i * .72f;
                var l = Point("Wind_" + i, effect, new Vector3(0, h, -.2f)).gameObject.AddComponent<LineRenderer>();
                l.useWorldSpace = false; l.positionCount = 3; l.widthMultiplier = .04f; l.sharedMaterial = amber;
                l.SetPositions(new[] {new Vector3(-.27f, 0, 0),new Vector3(0,.22f,0),new Vector3(.27f,0,0)});
                l.shadowCastingMode = ShadowCastingMode.Off;
            }
            effect.gameObject.SetActive(false); grass.burningVisuals = new[] { effect.gameObject };
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabFolder + "/PF_" + name + ".prefab");
            return grass;
        }

        private static void BuildConstructionBoard()
        {
            var puzzle = Point("ConsoleStairPuzzle", lower, new Vector3(19.34f, 0, 0));
            var boardRoot = Point("ConstructionBoard", puzzle, new Vector3(1, 0, 0));
            var board = boardRoot.gameObject.AddComponent<TetrominoBoard>();
            board.columns = 5; board.rows = 11; board.cellSize = .6f; board.depth = 1.9f;
            board.fallInterval = .3f; board.clearFullRows = false; board.protectedPlayer = session.side;
            board.obstacleMask = Physics.DefaultRaycastLayers;
            var materials = new[] {
                new Color(.2f,.85f,.9f), new Color(1,.85f,.25f),new Color(.64f,.27f,.95f),
                new Color(.3f,.9f,.4f),new Color(1,.3f,.35f),new Color(.2f,.43f,.94f),new Color(1,.6f,.2f)};
            for (int i = 0; i < 7; i++) board.pieceMaterials[i] = Mat("Tetromino_" + i, materials[i]);
            var zoneAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Items/PF_ConsoleUseZone.prefab");
            var zone = ((GameObject)PrefabUtility.InstantiatePrefab(zoneAsset, puzzle)).GetComponent<ConsoleUseZone>();
            zone.name = "ConsoleUseZone"; zone.transform.localPosition = new Vector3(-.25f,0,0);
            zone.session = session; zone.board = board;
            zone.useVolume.center = new Vector3(0, 1.2f, 0); zone.useVolume.size = new Vector3(1.5f, 2.5f, 2);
            var mark = Cube("UseAreaMarker", zone.transform, Vector3.zero, Vector3.one, green, false);
            zone.areaMarker = mark.transform; zone.UpdateAreaMarker();
            Label("Hint", puzzle, new Vector3(-1.1f,5.5f,1), "F / GAME CONSOLE\nBUILD A CLIMBABLE STAIR", .04f);
            for (int i=0;i<=board.columns;i++)
            {
                var l = Point("GridColumn_"+i,boardRoot,Vector3.zero).gameObject.AddComponent<LineRenderer>();
                l.useWorldSpace=false;l.positionCount=2;l.widthMultiplier=.01f;l.sharedMaterial=dark;
                l.SetPositions(new[]{new Vector3(i*.6f,0,1.03f),new Vector3(i*.6f,6.6f,1.03f)});
            }
            PrefabUtility.SaveAsPrefabAsset(puzzle.gameObject, PrefabFolder + "/PF_ConsoleStairPuzzle.prefab");
        }
        static partial void BuildWeights(Transform room);
        static partial void BuildSuitcase(Transform room);
        static partial void BuildBat(Transform room, LockedDoor door);
    }
}

