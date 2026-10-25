using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    public static partial class LevelThreeBuilder
    {
        public const float AdultLowerStart = 76f;
        public const float AdultRouteEnd = AdultLowerStart + 72f;
        private static GameSession adultSession;
        private static Transform adultRoute, adultUpper, adultLower;
        private static Material adultTerrain, adultBlue, adultRed, adultGlass, adultInk, adultWhite, adultBook;
        private static readonly List<AdultDraggableBlock> adultMouseBlocks = new List<AdultDraggableBlock>();

        [MenuItem("Mirror of Life/Upgrade Adult Level 03 Route")]
        public static void Upgrade()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Stop Play and wait for compilation before upgrading Level03.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scenes first. Level03 never discards unsaved work.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                throw new InvalidOperationException("Create the isolated Level03 scaffold before upgrading its route.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            adultSession = Components<GameSession>(scene).Single();
            var world = scene.GetRootGameObjects().Single(o => o.name == "_MirrorWorld").transform;
            var room = scene.GetRootGameObjects().Single(o => o.name == "_Room3D").transform;
            var old = world.Find("Level03_Adult");
            if (old != null && old.Find("01_UpperRoute") != null)
                throw new InvalidOperationException("The authored adult route already exists. Upgrade refuses to replace it.");
            if (!AssetDatabase.GetAssetPath(adultSession.tuning).StartsWith(DataFolder + "/", StringComparison.Ordinal))
                throw new InvalidOperationException("Level03 must use its independent tuning asset before it can be upgraded.");

            EnsureFolder(ArtFolder);
            adultTerrain = LoadAdultMaterial("Terrain", new Color(.63f, .61f, .80f));
            adultBlue = LoadAdultMaterial("WorkSuitcase", new Color(.14f, .32f, .72f));
            adultRed = LoadAdultMaterial("Door", new Color(1f, .28f, .32f));
            adultGlass = LoadAdultMaterial("Glass", new Color(.42f, .83f, .97f));
            adultInk = LoadAdultMaterial("Ink", new Color(.08f, .13f, .22f));
            adultWhite = LoadAdultMaterial("White", new Color(.91f, .96f, 1f));
            adultBook = LoadAdultMaterial("BookShadow", new Color(.29f, .43f, .65f));
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            adultMouseBlocks.Clear();
            adultRoute = Point("Level03_Adult", world, new Vector3(StartX, 0, PlaneZ));
            adultUpper = Point("01_UpperRoute", adultRoute, Vector3.zero);
            adultLower = Point("02_LowerRoute", adultRoute, new Vector3(AdultLowerStart, 0, 0));

            adultSession.startingAge = LifeAge.Adult;
            adultSession.initialInventory = new[] { "game_console", "baseball_bat", "lighter", "suitcase" };
            var profile = adultSession.tuning.ages[(int)LifeAge.Adult];
            profile.maxJumps = 1; profile.jumpHeight = 1.4f; profile.maxSlope = 35f;
            adultSession.tuning.outOfBoundsY = -8f;
            EditorUtility.SetDirty(profile); EditorUtility.SetDirty(adultSession.tuning);
            var luggage = adultSession.GetComponent<AdultSuitcaseController>();
            if (luggage == null) luggage = adultSession.gameObject.AddComponent<AdultSuitcaseController>();
            luggage.session = adultSession; luggage.maxHoldDistance = 6f;
            adultSession.adultSuitcase = luggage;
            var mouse = adultSession.GetComponent<AdultMouseController>();
            if (mouse == null) mouse = adultSession.gameObject.AddComponent<AdultMouseController>();
            mouse.session = adultSession; mouse.itemId = "mouse";
            adultSession.adultMouse = mouse;
            var bat = adultSession.GetComponent<BatController>();
            if (bat == null) bat = adultSession.gameObject.AddComponent<BatController>();
            bat.session = adultSession; bat.enabled = true; bat.allowedAgeMask = 4; bat.range = 8f;

            BuildAdultTerrain();
            BuildAdultUpperMechanisms();
            var boss = BuildAdultLowerMechanisms();
            BuildAdultInventorySuitcase(luggage);
            BuildAdultRoom(room);
            BuildAdultBooks(room);
            BuildAdultCheckpoints();
            BuildAdultGoal(boss);
            mouse.targets = adultMouseBlocks.ToArray();
            adultSession.sideInteractor.targets = adultRoute.GetComponentsInChildren<SideInteractable>(true);
            adultSession.checkpoints.links = Array.Empty<WorldLink>();
            ConfigureAdultRouteCamera();
            SetLabel(room, "DeskLabel", "WORK / MOUSE / BOOK");
            SetLabel(room, "StateLabel", "ADULT / LEVEL 03");
            SetLabel(room, "MirrorLabel", "THE MIRROR / LEVEL 03 [ E ]");
            foreach (var hud in Components<AdultStageHud>(scene))
            { hud.sceneLabel = "ADULT / LEVEL 03"; EditorUtility.SetDirty(hud); }

            Physics.SyncTransforms();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save the adult route.");
            Selection.activeGameObject = adultRoute.gameObject;
            Debug.Log("Level03 authored route saved: two connected drawing sections, five momentary pressure gates, "
                + "breakable glass, three mouse blocks, two book projections, work luggage and the boss fire exchange. Earlier scenes are unchanged.");
        }

        private static void BuildAdultTerrain()
        {
            foreach (var rectangle in LevelThreeLayoutData.Upper)
            {
                // These thin supports are the drawn glass openings, not permanent lavender walls.
                if (rectangle.id == "Upper_Arch_Left" || rectangle.id == "Upper_Arch_Right") continue;
                if (rectangle.id == "Upper_LongRoof_Right")
                    TraceTerrain(adultUpper, new LevelThreeLayoutData.TerrainRect(rectangle.id, rectangle.left,
                        rectangle.right, rectangle.top, 54), LevelThreeLayoutData.UpperBaseline);
                else TraceTerrain(adultUpper, rectangle, LevelThreeLayoutData.UpperBaseline);
            }
            foreach (var rectangle in LevelThreeLayoutData.Lower)
            {
                if (rectangle.id == "Lower_ArchRoof")
                    TraceTerrain(adultLower, new LevelThreeLayoutData.TerrainRect(rectangle.id, rectangle.left,
                        rectangle.right, rectangle.top, 159), LevelThreeLayoutData.LowerBaseline);
                else TraceTerrain(adultLower, rectangle, LevelThreeLayoutData.LowerBaseline);
            }
            // The image's 1.9 m first step gets a single-jump approach; later high rises use the tools.
            AdultFloor(adultUpper, "FirstStep_Approach", 6.4f, 7.6f, .95f);
            AdultFloor(adultUpper, "MouseStair_LowBase", 65.1f, 66.55f, 1f);
            AdultFloor(adultUpper, "MouseStair_HighBase", 66.55f, 66.9f, 2.6f);
            AdultFloor(adultLower, "LowerFirstStep_Approach", 5.2f, 6.4f, .65f);
            var connection = Point("03_SectionConnection", adultRoute, Vector3.zero);
            AdultFloor(connection, "Descent_01", 70.5f, 72f, 2.8f);
            AdultFloor(connection, "Descent_02", 72f, 74f, 1.4f);
            AdultFloor(connection, "Descent_03", 74f, AdultLowerStart, 0f);
            AdultFloor(adultLower, "ArrivalFloor", 68.8f, 72f, .5f);
            Solid("LeftBoundary", adultRoute, new Vector3(-.3f, 5, 0), new Vector3(.6f, 13, 2), adultTerrain);
            Solid("RightBoundary", adultRoute, new Vector3(AdultRouteEnd + .3f, 5, 0), new Vector3(.6f, 13, 2), adultTerrain);
            AdultLabel("Intro", adultUpper, new Vector3(1f, 6.3f, 1),
                "ADULT YEARS\nONE JUMP / TOOLS CHANGE THE ROUTE", .04f);
            AdultLabel("LowerEntry", adultLower, new Vector3(0f, 2.8f, 1), "THE WAY THROUGH WORK", .038f);
        }

        private static void BuildAdultUpperMechanisms()
        {
            PressureGate("A", adultUpper, 20.9f, 0f, 5f, 16f, 0f);
            PressureGate("B", adultUpper, 30.7f, 0f, 6.3f, 29.7f, 0f);
            PressureGate("C", adultUpper, 57.3f, 0f, 5f, 55.6f, 0f);
            PressureGate("D", adultUpper, 69.7f, 3.7f, 4.5f, 68.2f, 3.7f);
            GlassPanel("UpperArch_LeftGlass", adultUpper, new Vector3(28.2f, 1f, 0), new Vector3(.12f, 2f, 2));
            GlassPanel("UpperArch_RightGlass", adultUpper, new Vector3(31.45f, 1f, 0), new Vector3(.12f, 2f, 2));
            GlassPanel("UpperGallery_Glass01", adultUpper, new Vector3(34.95f, 1f, 0), new Vector3(.12f, 2f, 2));
            GlassPanel("UpperGallery_Glass02", adultUpper, new Vector3(36.3f, 1f, 0), new Vector3(.12f, 2f, 2));
            GlassPanel("UpperGallery_Glass03", adultUpper, new Vector3(37.7f, 1f, 0), new Vector3(.12f, 2f, 2));

            MouseBlock("MouseBlock_01", adultUpper, new Vector3(47.25f, .56f, 0), new Vector3(2.7f, 1.1f, 2),
                new[] { new Vector3(50.25f, -.55f, 0) });
            MouseBlock("MouseBlock_02", adultUpper, new Vector3(62.25f, .61f, 0), new Vector3(.95f, 1.2f, 2),
                new[] { new Vector3(66f, 1.61f, 0) });
            AdultLabel("Mouse01Hint", adultUpper, new Vector3(44f, 5.2f, 1), "MOUSE / PLACE ANYWHERE CLEAR\nSHIFT / NO SNAP", .032f);
            AdultLabel("Mouse02Hint", adultUpper, new Vector3(60f, 5.8f, 1), "MOUSE / PLACE ANYWHERE CLEAR\nSHIFT / NO SNAP", .032f);
        }

        private static AdultBossInteraction BuildAdultLowerMechanisms()
        {
            PressureGate("E", adultLower, 34.2f, 4.9f, 4.5f, 33.2f, 4.9f);
            GlassPanel("LowerArch_LeftGlass", adultLower, new Vector3(38.55f, 3.45f, 0), new Vector3(.12f, 1.9f, 2));
            GlassPanel("LowerArch_RightGlass", adultLower, new Vector3(43.65f, 3.45f, 0), new Vector3(.12f, 1.9f, 2));
            MouseBlock("MouseBlock_03", adultLower, new Vector3(3.25f, 3.86f, 0), new Vector3(1.4f, 1.1f, 2),
                new[] { new Vector3(13f, -.54f, 0) });

            var root = Point("Boss_BorrowsFire", adultLower, new Vector3(17.3f, .8f, 0));
            var boss = root.gameObject.AddComponent<AdultBossInteraction>();
            boss.session = adultSession; boss.itemId = "lighter"; boss.puzzleId = "adult_boss_fire";
            boss.interactionRadius = 2.2f;
            boss.interactionPoint = Point("InteractionPoint", root, Vector3.up * .9f);
            var body = Solid("BossBody", root, new Vector3(0, 1.05f, 0), new Vector3(.65f, 2.1f, 1.8f), adultInk);
            var head = Visual("BossHead", root, new Vector3(0, 2.35f, 0), new Vector3(.52f, .5f, .52f), adultWhite);
            boss.blockerColliders = new[] { body.GetComponent<Collider>() };
            boss.blockingVisuals = new[] { body.GetComponent<Renderer>(), head.GetComponent<Renderer>() };
            boss.stepAsidePoint = Point("StepAsidePosition", adultLower, new Vector3(18f, .8f, .95f));
            AdultLabel("BossLabel", adultLower, new Vector3(14.3f, 4.7f, 1), "BOSS / BORROW A LIGHT\nE / HELP THE BOSS", .038f);
            return boss;
        }

        private static void BuildAdultRoom(Transform room)
        {
            var supplies = Point("AdultSupplies", room, Vector3.zero);
            RoomPickup("MousePickup", "mouse", "Pick up the computer mouse", supplies,
                new Vector3(4.9f, 1.5f, 1.9f), new Vector3(.35f, .16f, .48f), adultInk);
            RoomPickup("BookPickup", "book", "Pick up the book", supplies,
                new Vector3(6f, 1.46f, 1.9f), new Vector3(.75f, .12f, .55f), adultBook);
            var documents = RoomPickup("WorkDocuments", "work_documents", "Pack work files into the suitcase", supplies,
                new Vector3(7f, 1.47f, 1.9f), new Vector3(.65f, .08f, .48f), adultWhite);
            documents.requiredItemId = "suitcase";
            var suitcase = room.GetComponentsInChildren<LabInteractable>(true)
                .FirstOrDefault(p => p.name == "SuitcasePickup");
            if (suitcase == null)
                suitcase = RoomPickup("SuitcasePickup", "suitcase", "Pick up the work suitcase", supplies,
                    new Vector3(7f, .45f, .9f), new Vector3(.75f, .9f, .3f), adultBlue);
            ConfigureAdultSuitcasePickup(suitcase, adultSession.adultSuitcase);
            AdultLabel("SuppliesHint", supplies, new Vector3(4.5f, 2.2f, 2.05f),
                "MOUSE / BOOK / WORK FILES\nSUITCASE ON THE FLOOR / E TO PICK UP", .025f);
        }

        private static void BuildAdultBooks(Transform room)
        {
            AdultBookSceneMigration.Configure(adultSession, room);
            AdultLabel("ClimbShadowHint", adultLower, new Vector3(22.2f, 7f, 1),
                "BOOK SHADOW / PLACE FROM THE ROOM\nQ Z / ROLL TO FORM A CLIMB", .034f);
            AdultLabel("IslandShadowHint", adultLower, new Vector3(42.3f, 6.6f, 1),
                "BOOK SHADOW / PLACE FROM THE ROOM\nRIGHT PANEL / PREVIEW THE BRIDGE", .034f);
        }
        private static void BuildAdultCheckpoints()
        {
            var spawn = Point("AdultSpawn", adultRoute, new Vector3(2f, .06f, 0));
            adultSession.checkpoints.stageSpawns = new[] { spawn, spawn, spawn, spawn };
            adultSession.side.transform.position = spawn.position;
            AdultCheckpoint("Start", 2f, 0f);
            AdultCheckpoint("AfterStep", 12.5f, 0f);
            AdultCheckpoint("AfterGateA", 22.8f, 0f);
            AdultCheckpoint("BeforeGallery", 33.2f, 0f);
            AdultCheckpoint("BeforeMouse", 43.2f, 0f);
            AdultCheckpoint("BeforeMouseStair", 58.8f, 0f);
            AdultCheckpoint("LowerStart", AdultLowerStart + .9f, 0f);
            AdultCheckpoint("BossApproach", AdultLowerStart + 15.2f, .8f);
            AdultCheckpoint("BeforeBookClimb", AdultLowerStart + 24f, .8f);
            AdultCheckpoint("AfterBookClimb", AdultLowerStart + 32.1f, 4.9f);
            AdultCheckpoint("BeforeIslands", AdultLowerStart + 42.8f, 2.5f);
            AdultCheckpoint("Arrival", AdultLowerStart + 70f, .5f);
        }

        private static void BuildAdultGoal(AdultBossInteraction boss)
        {
            var root = Point("AdultArrival", adultLower, new Vector3(70.5f, .5f, 0));
            var goal = root.gameObject.AddComponent<AdultLevelGoal>();
            goal.session = adultSession; goal.goalId = "adult_level_03"; goal.boss = boss;
            goal.requiredPuzzleIds = new[] { "adult_boss_fire" }; goal.advanceToElder = true;
            goal.elderSpawn = Point("ElderArrival", adultLower, new Vector3(69.8f, .56f, 0));
            adultSession.checkpoints.stageSpawns[(int)LifeAge.Elder] = goal.elderSpawn;
            goal.interactionRadius = 2f; goal.interactionPoint = Point("InteractionPoint", root, Vector3.up * .8f);
            Solid("ArrivalDesk", root, new Vector3(.4f, .4f, .6f), new Vector3(.7f, .8f, .6f), adultInk);
            AdultLabel("EndLabel", root, new Vector3(-2.6f, 3.5f, 1), "ADULT CHAPTER / ARRIVAL\nE / COMPLETE", .04f);
        }

        private static void PressureGate(string id, Transform parent, float doorX, float floor, float height,
            float plateX, float plateFloor)
        {
            var root = Point("Gate_" + id, parent, Vector3.zero);
            var doorObject = Solid("Door_" + id, root, new Vector3(doorX, floor + height * .5f, 0), new Vector3(.3f, height, 2), adultRed);
            var door = doorObject.AddComponent<LockedDoor>(); door.session = adultSession;
            door.solidCollider = doorObject.GetComponent<Collider>(); door.closedVisuals = new[] { doorObject.GetComponent<Renderer>() };
            var plateObject = Point("Pressure_" + id, root, new Vector3(plateX, plateFloor, 0)).gameObject;
            var plate = plateObject.AddComponent<WeightedPressurePlate>(); plate.session = adultSession;
            plate.sensor = plateObject.GetComponent<BoxCollider>(); plate.sensor.isTrigger = true;
            plate.sensor.center = new Vector3(0, .10f, 0); plate.sensor.size = new Vector3(1.2f, .20f, 1.9f);
            plate.latch = false; plate.allowPlayer = false; plate.requiredMass = 2.5f; plate.doors = new[] { door };
            var pad = Visual("DarkRedButton", plateObject.transform, new Vector3(0, .035f, 0), new Vector3(1.05f, .07f, 1.7f), adultRed);
            plate.indicators = new[] { pad.GetComponent<Renderer>() };
            AdultLabel("GateHint", root, new Vector3(plateX - 1.8f, plateFloor + 2.55f, 1),
                "GATE " + id + " / PLACE YOUR SUITCASE ON BUTTON\nV / TAKE OUT OR RECALL AFTER CROSSING", .028f);
        }

        private static void BuildAdultInventorySuitcase(AdultSuitcaseController owner)
        {
            // The drawn horizontal luggage stays low enough to walk/jump past under the 2 m arch.
            var bagRoot = Point("WorkSuitcase_Inventory", adultRoute, Vector3.zero);
            var solid = bagRoot.gameObject.AddComponent<BoxCollider>(); solid.size = new Vector3(1.4f, .25f, 1.2f);
            var weight = bagRoot.gameObject.AddComponent<StudentWeight>(); weight.mass = .1f; weight.weightColliders = new Collider[] { solid };
            var bag = bagRoot.gameObject.AddComponent<AdultWorkSuitcase>();
            bag.session = adultSession; bag.solid = solid; bag.weight = weight; bag.owner = owner;
            bag.filledMass = 3f; bag.documentsItemId = "work_documents"; bag.interactionRadius = 2f;
            Visual("BlueShell", bagRoot, Vector3.zero, solid.size, adultBlue);
            Visual("Handle", bagRoot, new Vector3(0, .17f, 0), new Vector3(.45f, .1f, .12f), adultInk);
            owner.inventorySuitcase = bag;
            bagRoot.gameObject.SetActive(false);
        }

        private static void ConfigureAdultSuitcasePickup(LabInteractable prop, AdultSuitcaseController owner)
        {
            prop.gameObject.SetActive(true);
            prop.ageMask = 4; prop.session = owner.session;
            prop.displayName = "Pick up the work suitcase";
            var pickup = prop.GetComponent<AdultSuitcasePickup>();
            if (pickup == null) pickup = prop.gameObject.AddComponent<AdultSuitcasePickup>();
            pickup.session = owner.session; pickup.owner = owner;
            foreach (var renderer in prop.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
            foreach (var collider in prop.GetComponents<Collider>()) collider.enabled = true;
        }

        private static void GlassPanel(string id, Transform parent, Vector3 position, Vector3 size)
        {
            var root = Point(id, parent, position);
            var collider = root.gameObject.AddComponent<BoxCollider>(); collider.size = size;
            var visual = Visual("GlassPane", root, Vector3.zero, size, adultGlass);
            var glass = root.gameObject.AddComponent<AdultBreakableGlass>();
            glass.session = adultSession; glass.puzzleId = "adult_glass_" + id;
            glass.solidColliders = new Collider[] { collider }; glass.closedVisuals = new[] { visual.GetComponent<Renderer>() };
            glass.interactionRadius = 2f; glass.interactionPoint = root;
            AdultLabel("GlassHint", root, new Vector3(-.65f, size.y * .5f + .4f, 1), "E / BAT + GLASS", .022f);
        }

        private static void MouseBlock(string id, Transform parent, Vector3 position, Vector3 size, Vector3[] slots)
        {
            var root = Point(id, parent, position);
            var collider = root.gameObject.AddComponent<BoxCollider>(); collider.size = size;
            Visual("MovableBody", root, Vector3.zero, size, adultBook);
            var target = root.gameObject.AddComponent<AdultDraggableBlock>(); target.session = adultSession; target.solid = collider;
            target.placementSlots = slots.Select((p, i) => Point(id + "_Slot_" + i, parent, p)).ToArray();
            target.snapToSlots = slots.Length > 0; target.slotTolerance = .45f;
            adultMouseBlocks.Add(target);
            // Dashed outlines identify mouse-controlled blocks without creating extra solid walls.
            for (int edge = 0; edge < 4; edge++)
            {
                int count = edge < 2 ? 5 : 4;
                for (int i = 0; i < count; i++)
                {
                    float t = (i + .5f) / count;
                    Vector3 p = edge < 2
                        ? new Vector3(Mathf.Lerp(-size.x * .5f, size.x * .5f, t), (edge == 0 ? -1 : 1) * size.y * .5f, -size.z * .5f - .015f)
                        : new Vector3((edge == 2 ? -1 : 1) * size.x * .5f, Mathf.Lerp(-size.y * .5f, size.y * .5f, t), -size.z * .5f - .015f);
                    Visual("Dash_" + edge + "_" + i, root, p,
                        edge < 2 ? new Vector3(size.x / count * .55f, .035f, .025f) : new Vector3(.035f, size.y / count * .55f, .025f), adultGlass);
                }
            }
        }

        private static LabInteractable RoomPickup(string name, string itemId, string label, Transform parent,
            Vector3 position, Vector3 size, Material material)
        {
            var root = Point(name, parent, position);
            var collider = root.gameObject.AddComponent<BoxCollider>(); collider.size = size;
            var visual = Visual("Body", root, Vector3.zero, size, material);
            var item = root.gameObject.AddComponent<LabInteractable>(); item.session = adultSession;
            item.kind = InteractionKind.Acquire; item.itemId = itemId; item.displayName = label; item.ageMask = 4;
            item.stageLinks = Array.Empty<WorldLink>(); item.visual = visual.GetComponent<Renderer>();
            return item;
        }

        private static void AdultCheckpoint(string id, float x, float floor)
        {
            var root = Point("Checkpoint_" + id, adultRoute, new Vector3(x, floor, 0));
            var cp = root.gameObject.AddComponent<CheckpointPoint>(); cp.session = adultSession;
            cp.ageMask = 4; cp.useCurrentPuzzle = false; cp.puzzleId = "adult_" + id;
            cp.respawnPoint = Point("SafePosition", root, Vector3.up * .06f);
            var box = root.GetComponent<BoxCollider>(); box.isTrigger = true; box.center = Vector3.up * .85f;
            box.size = new Vector3(.8f, 1.9f, 2);
            var visual = Visual("Marker", root, new Vector3(0, .025f, 0), new Vector3(.08f, .05f, 2), adultWhite);
            cp.indicators = new[] { visual.GetComponent<Renderer>() };
        }

        private static void ConfigureAdultRouteCamera()
        {
            adultSession.presentation.useLevelBounds = true;
            adultSession.presentation.levelMinX = StartX; adultSession.presentation.levelMaxX = StartX + AdultRouteEnd;
            var position = new Vector3(StartX + 6f, 3.2f, PlaneZ - 20f);
            adultSession.sideCamera.transform.SetPositionAndRotation(position, Quaternion.identity);
            adultSession.mirrorCamera.transform.SetPositionAndRotation(position, Quaternion.identity);
            var rig = adultSession.presentation.cameraRig;
            if (rig != null && rig.sideFollowTarget != null && rig.sideVirtualCamera != null)
            {
                rig.sideFollowTarget.position = position + Vector3.forward * 20;
                rig.sideVirtualCamera.transform.position = position; rig.sideVirtualCamera.PreviousStateIsValid = false;
            }
        }

        private static void TraceTerrain(Transform parent, LevelThreeLayoutData.TerrainRect rectangle, float baseline)
        {
            float scale = LevelThreeLayoutData.Scale;
            Solid(rectangle.id, parent, new Vector3(((rectangle.left + rectangle.right) * .5f - 16f) * scale,
                (baseline - (rectangle.top + rectangle.bottom) * .5f) * scale, 0),
                new Vector3((rectangle.right - rectangle.left) * scale, (rectangle.bottom - rectangle.top) * scale, 2), adultTerrain);
        }
        private static void AdultFloor(Transform parent, string id, float left, float right, float top)
        { Solid(id, parent, new Vector3((left + right) * .5f, (top - 2f) * .5f, 0), new Vector3(right - left, top + 2f, 2), adultTerrain); }
        private static GameObject Solid(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var go = Visual(name, parent, position, size, material);
            var collider = go.AddComponent<BoxCollider>(); collider.size = Vector3.one;
            return go;
        }
        private static GameObject Visual(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
            go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var renderer = go.GetComponent<Renderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            return go;
        }
        private static void AdultLabel(string name, Transform parent, Vector3 position, string text, float size)
        { Label(name, parent, position, text, size); }
        private static Material LoadAdultMaterial(string name, Color color)
        {
            string path = ArtFolder + "/M_Level03_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_Level03_" + name };
            material.SetColor("_BaseColor", color); AssetDatabase.CreateAsset(material, path); return material;
        }
    }
}
