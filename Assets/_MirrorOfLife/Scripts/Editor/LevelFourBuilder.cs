using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    /// <summary>Creates an isolated elder greybox from the shared room systems; never rewrites an existing level.</summary>
    public static class LevelFourBuilder
    {
        private const string Root = FoundationBuilder.Root;
        public const string ScenePath = Root + "/Scenes/Prototype/Level04.unity";
        private const string SourceScene = Root + "/Scenes/Prototype/Level03.unity";
        private const string DataFolder = Root + "/Data/Level04";
        private const string ArtFolder = Root + "/Art/Materials/Level04";
        public const float StartX = 360f, PlaneZ = 40f;
        // The drawing defines order and shape; the user requested Level02/03-sized terrain.
        // Keep a uniform XY scale, shared 2 m depth and full-sized actor clearance.
        public const float PixelX = .05f, PixelY = .05f;
        public const float GroundDepth = 1.65f, PassageClearance = 1.92f, PassageRoofThickness = 1.2f;
        public const float FinalRoofThickness = 2.4f, ShortProjectionLength = 5f, LongProjectionLength = 6.25f;
        public const float UpperLength = (1054 - 3) * PixelX, LowerStartX = StartX + UpperLength;
        public const float LowerY = 0f, LowerLength = (1028 - 90) * PixelX, RouteEndX = LowerStartX + LowerLength;
        public const string ProjectionPuzzleId = "elder_projection";
        private static readonly string[] Materials = { "Terrain", "Ramp", "Ink", "Paper", "Memory", "HiddenRoute", "Door" };
        private static readonly string[] Ramps = { "Upper_FirstAscent", "Upper_FirstDescent", "Upper_SecondAscent",
            "Upper_FinalAscent" };

        [MenuItem("Mirror of Life/Correct Level 04 From Reference")]
        public static void CorrectExistingLayout()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved Level04 in Edit mode before correcting its layout.");
            var session = Components<GameSession>(scene).Single();
            var world = scene.GetRootGameObjects().Single(o => o.name == "_MirrorWorld").transform;
            var previous = world.Find("Level04_Elder");
            if (previous == null) throw new InvalidOperationException("Expected Level04 route is missing.");
            string backup = "Documentation/Verification/ElderScale_20261020";
            Directory.CreateDirectory(backup);
            // Keep an immutable recovery copy, including the meshes that are updated in place.
            if (!File.Exists(backup + "/Level04_Before.unity.txt")) File.Copy(ScenePath, backup + "/Level04_Before.unity.txt");
            foreach (var path in Directory.GetFiles(DataFolder, "Mesh_*.asset"))
                if (!File.Exists(backup + "/" + Path.GetFileName(path) + ".txt"))
                    File.Copy(path, backup + "/" + Path.GetFileName(path) + ".txt");
            var palette = Materials.ToDictionary(n => n, n => AssetDatabase.LoadAssetAtPath<Material>(ArtFolder + "/M_Level04_" + n + ".mat"));
            if (palette.Any(p => p.Value == null)) throw new InvalidOperationException("Level04 palette is incomplete.");
            Undo.RegisterFullObjectHierarchyUndo(previous.gameObject, "Correct Level04 drawing layout");
            Object.DestroyImmediate(previous.gameObject);
            var route = Point("Level04_Elder", world, new Vector3(StartX, 0, PlaneZ));
            var upper = Point("01_UpperRoute", route, Vector3.zero);
            var lower = Point("02_LowerRoute", route, new Vector3(UpperLength, 0, 0));
            BuildTerrain(route, upper, lower, palette);
            BuildHiddenPassages(session, upper, lower, palette);
            ConfigureMouse(session, lower, palette);
            ConfigureProjectionLengths(session);
            BuildDoor(session, lower, palette);
            BuildCheckpoints(session, route, upper, lower, palette);
            BuildGoals(session, upper, lower, palette);
            session.sideInteractor.targets = route.GetComponentsInChildren<SideInteractable>(true);
            session.presentation.minimumFollowY = 3.2f;
            session.presentation.levelMinX = StartX;
            session.presentation.levelMaxX = RouteEndX;
            Physics.SyncTransforms();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save corrected Level04.");
            Selection.activeGameObject = route.gameObject;
            Debug.Log("Level04 uses Level02/03-sized terrain, full actor clearance and a horizontal drawing wrap. Projection sizes follow the new gaps.");
        }

        [MenuItem("Mirror of Life/Create Elder Level 04")]
        public static void Build()
        {
            Preflight();
            EnsureFolder(DataFolder); EnsureFolder(ArtFolder);
            if (!AssetDatabase.CopyAsset(SourceScene, ScenePath))
                throw new InvalidOperationException("Could not copy the shared Level03 systems into Level04.");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var instance in root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject)
                    .Where(PrefabUtility.IsAnyPrefabInstanceRoot).ToArray())
                    if (PrefabUtility.IsAnyPrefabInstanceRoot(instance))
                        PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            var session = Components<GameSession>(scene).Single();
            var world = scene.GetRootGameObjects().Single(o => o.name == "_MirrorWorld").transform;
            var room = scene.GetRootGameObjects().Single(o => o.name == "_Room3D").transform;
            ValidateTemplate(session);
            CloneTuning(session);
            RemovePreviousStage(scene, world, room, session);

            var palette = new Dictionary<string, Material>
            {
                ["Terrain"] = MaterialAsset("Terrain", new Color(.76f, .73f, .94f)),
                ["Ramp"] = MaterialAsset("Ramp", new Color(.25f, .52f, .91f)),
                ["Ink"] = MaterialAsset("Ink", new Color(.12f, .17f, .25f)),
                ["Paper"] = MaterialAsset("Paper", new Color(.94f, .91f, .79f)),
                ["Memory"] = MaterialAsset("Memory", new Color(.94f, .72f, .25f)),
                ["HiddenRoute"] = MaterialAsset("HiddenRoute", new Color(.97f, .73f, .44f)),
                ["Door"] = MaterialAsset("Door", new Color(.98f, .27f, .32f))
            };
            var route = Point("Level04_Elder", world, new Vector3(StartX, 0, PlaneZ));
            var upper = Point("01_UpperRoute", route, Vector3.zero);
            var lower = Point("02_LowerRoute", route, new Vector3(LowerStartX - StartX, LowerY, 0));
            BuildTerrain(route, upper, lower, palette);
            BuildHiddenPassages(session, upper, lower, palette);
            ConfigureMouse(session, lower, palette);
            BuildDoor(session, lower, palette);
            BuildRoom(session, room, palette);
            BuildCheckpoints(session, route, upper, lower, palette);
            BuildGoals(session, upper, lower, palette);
            ConfigurePresentation(scene, session, room);
            session.sideInteractor.targets = route.GetComponentsInChildren<SideInteractable>(true);
            session.checkpoints.links = Array.Empty<WorldLink>();
            Physics.SyncTransforms();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save Level04.");
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath)) scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Selection.activeGameObject = route.gameObject;
            Debug.Log("Level04 elder greybox created with independent tuning/materials, inherited inventory, real room projection blocks, "
                + "walking support, four book-revealed passages, a mouse ramp, a bat-operated door, and a continuous upper-to-lower route. "
                + "The copied father visual is a temporary gameplay placeholder. Previous scenes and shared assets were preserved.");
        }

        private static void Preflight()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Stop Play and wait for compilation before creating Level04.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scenes first. Level04 creation never discards unsaved changes.");
            RequireUnused(ScenePath);
            RequireUnused(DataFolder + "/GameTuning_Level04.asset");
            for (int i = 0; i < 4; i++) RequireUnused(DataFolder + "/Age_" + (LifeAge)i + "_Level04.asset");
            foreach (string name in Materials) RequireUnused(ArtFolder + "/M_Level04_" + name + ".mat");
            foreach (string name in Ramps) RequireUnused(DataFolder + "/Mesh_" + name + ".asset");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScene) == null)
                throw new InvalidOperationException("Level03 is required as the shared room, camera and actor template.");
            if (Shader.Find("Universal Render Pipeline/Unlit") == null)
                throw new InvalidOperationException("The project URP unlit shader is unavailable.");
        }

        private static void ValidateTemplate(GameSession session)
        {
            if (session == null || session.tuning == null || session.tuning.ages == null ||
                session.tuning.ages.Length != 4 || session.tuning.ages.Any(a => a == null) ||
                session.side == null || session.sideInteractor == null || session.room == null || session.checkpoints == null ||
                session.checkpoints.interactor == null || session.projection == null || session.projection.platformPrefab == null ||
                session.sideCamera == null || session.roomCamera == null || session.mirrorCamera == null || session.presentation == null)
                throw new InvalidOperationException("The copied scene is missing a required shared gameplay system.");
        }

        private static void CloneTuning(GameSession session)
        {
            var tuning = Object.Instantiate(session.tuning); tuning.name = "GameTuning_Level04";
            tuning.ages = new AgeProfile[4];
            for (int i = 0; i < 4; i++)
            {
                var profile = Object.Instantiate(session.tuning.ages[i]);
                profile.name = "Age_" + (LifeAge)i + "_Level04";
                AssetDatabase.CreateAsset(profile, DataFolder + "/" + profile.name + ".asset");
                tuning.ages[i] = profile;
            }
            var elder = tuning.ages[(int)LifeAge.Elder];
            elder.maxJumps = 0; elder.needsCaneForUphill = true; elder.limitHighFalls = true;
            // User-approved on 2026-10-20: preserve the reference's slopes and natural passage drops.
            elder.safeDrop = 2.1f; elder.maxSlope = 46f; elder.moveSpeed = 2.5f;
            tuning.outOfBoundsY = -16f; tuning.showDiagnostics = false;
            AssetDatabase.CreateAsset(tuning, DataFolder + "/GameTuning_Level04.asset");
            session.tuning = tuning; session.startingAge = LifeAge.Elder;
            // These are direct-entry test defaults. GameSession never applies them to transferred progress.
            session.initialInventory = new[] { "baseball_bat", "lighter", "mouse" };
            EditorUtility.SetDirty(elder); EditorUtility.SetDirty(tuning);
        }

        private static void RemovePreviousStage(Scene scene, Transform world, Transform room, GameSession session)
        {
            foreach (Transform child in world.Cast<Transform>().ToArray())
                if (!session.side.transform.IsChildOf(child)) Object.DestroyImmediate(child.gameObject);
            foreach (var prop in room.GetComponentsInChildren<LabInteractable>(true).ToArray())
            {
                if (prop == null) continue;
                if (prop.kind == InteractionKind.Mirror)
                { prop.displayName = "Enter Elder Level 04"; prop.ageMask = 15; prop.stageLinks = Array.Empty<WorldLink>(); }
                else Object.DestroyImmediate(prop.gameObject);
            }
            foreach (Transform child in room.Cast<Transform>().ToArray())
                if (child.name == "AdultSupplies" || child.name == "BookPlacementDesk" ||
                    child.name.StartsWith("BookProjector_", StringComparison.Ordinal)) Object.DestroyImmediate(child.gameObject);
            foreach (var item in Components<StudentConsoleController>(scene)) item.enabled = false;
            foreach (var item in Components<SuitcaseController>(scene)) item.enabled = false;
            foreach (var item in Components<WeightInventoryController>(scene)) item.enabled = false;
            foreach (var item in Components<AdultSuitcaseController>(scene)) item.enabled = false;
            foreach (var item in Components<BatController>(scene)) item.enabled = false;
            foreach (var item in Components<BubbleController>(scene)) item.enabled = false;
            foreach (var item in Components<SideClock>(scene)) item.enabled = false;
            foreach (var item in Components<LabDiagnostics>(scene)) item.enabled = false;
            foreach (var item in Components<ConsoleHud>(scene)) item.gameObject.SetActive(false);
            session.studentConsole = null; session.suitcase = null; session.weights = null;
            session.adultSuitcase = null; session.bubbles = null; session.side.bubbles = null;
            session.sideInteractor.targets = Array.Empty<SideInteractable>();
            session.checkpoints.links = Array.Empty<WorldLink>();
            session.projection.blocks = Array.Empty<CarryableBlock>();
            session.projection.platforms = Array.Empty<ProjectedPlatform>();
            session.projection.source = null; session.projection.preview = null;
            session.projection.confirmedPlatformsUseGravity = true; session.projection.gravityOnlyInSide = false;
            var grid = session.checkpoints.interactor.gridPlacement;
            if (grid != null) grid.enabled = false;
            session.checkpoints.interactor.gridPlacement = null;
        }

        private static void BuildTerrain(Transform route, Transform upper, Transform lower, Dictionary<string, Material> p)
        {
            TraceRect("Upper_Base", upper, 3, 889, 135, 168, 3, 135, p["Terrain"]);
            TraceRect("Upper_FirstPlateau", upper, 88, 187, 99, 135, 3, 135, p["Terrain"]);
            Ramp("Upper_FirstAscent", upper, U(51), U(88), 0, H(36), 0, p["Ramp"]);
            Ramp("Upper_FirstDescent", upper, U(187), U(224), H(36), 0, 0, p["Ramp"]);
            Ramp("Upper_SecondAscent", upper, U(546), U(582), 0, H(36), 0, p["Ramp"]);
            TraceRect("Upper_SecondPlateau", upper, 582, 611, 99, 135, 3, 135, p["Terrain"]);
            // Preserve the low floor under the staggered third passage, and its vertical right edge.
            TraceRect("Upper_ThirdPassageBase", upper, 611, 662, 123, 135, 3, 135, p["Terrain"]);
            Ramp("Upper_FinalAscent", upper, U(760), U(797), 0, H(36), 0, p["Ramp"]);
            TraceRect("Upper_HandoverPlateau", upper, 797, 889, 99, 135, 3, 135, p["Terrain"]);
            TraceRect("Upper_Island", upper, 961, 1054, 99, 168, 3, 135, p["Terrain"]);
            TraceRect("Lower_EntryTower_Base", lower, 90, 154, 361, 449, 90, 384, p["Terrain"]);
            TraceRect("Lower_LowIsland_Left", lower, 245, 281, 384, 449, 90, 384, p["Terrain"]);
            TraceRect("Lower_LowIsland_Right", lower, 346, 400, 384, 449, 90, 384, p["Terrain"]);
            TraceRect("Lower_RampIsland", lower, 456, 610, 331, 449, 90, 384, p["Terrain"]);
            TraceRect("Lower_FinalGround", lower, 667, 1028, 384, 449, 90, 384, p["Terrain"]);
            Solid("Lower_DoorRoof", lower, new Vector3(L(716), H(58) + FinalRoofThickness * .5f, 0),
                new Vector3(H(98), FinalRoofThickness, 2), p["Terrain"]);
            // The row break has no geometry. Lower x=90 meets upper x=1054, with aligned baselines.
            Label("ElderIntro", upper, new Vector3(.8f, 6f, -1.1f), "ELDER YEARS", .035f, p["Paper"].color);
            Label("UpperProjectionHint", upper, new Vector3(U(880), -5f, -1.1f), "PROJECT A PLATFORM", .032f, p["Paper"].color);
            Label("LowerProjectionHint", lower, new Vector3(L(140), -6.5f, -1.1f), "PROJECT PLATFORMS / CROSS THE OPEN GAPS", .03f, p["Paper"].color);
            Label("MouseRampHint", lower, new Vector3(L(442), H(53) + 2.2f, -1.1f), "MOUSE / DRAG THE SLOPE", .032f, p["Paper"].color);
        }

        private static void BuildHiddenPassages(GameSession session, Transform upper, Transform lower, Dictionary<string, Material> p)
        {
            HiddenPassage("Upper_HiddenPassage_01", upper, session, 3, 135,
                new Rect(374, 82, 51, 29), new[] { new Rect(374, 111, 51, 24) }, p);
            HiddenPassage("Upper_HiddenPassage_02", upper, session, 3, 135,
                new Rect(493, 82, 50, 29), new[] { new Rect(493, 111, 50, 24) }, p);
            HiddenPassage("Upper_HiddenPassage_03", upper, session, 3, 135,
                // Preserve the stepped footprint, with actor clearance independent of drawing scale.
                new Rect(627, 82, 40, 17), new[] { new Rect(611, 99, 16, 24), new Rect(627, 99, 35, 24) }, p);
            HiddenPassage("Lower_HiddenPassage_04", lower, session, 90, 384,
                // Clearance is measured from the incoming upper island, above the lower passage floor.
                new Rect(90, 294, 64, 30), new[] { new Rect(90, 324, 64, 37) }, p);
        }

        private static void HiddenPassage(string name, Transform parent, GameSession session,
            float origin, float baseline, Rect roof, Rect[] orange, Dictionary<string, Material> p)
        {
            var root = Point(name, parent, Vector3.zero);
            float walkFloor = (baseline - orange.Max(a => a.yMax)) * PixelY;
            float entryFloor = name == "Lower_HiddenPassage_04" ? H(36) : walkFloor;
            float underside = entryFloor + PassageClearance;
            Solid("PurpleRoof", root, new Vector3(((roof.xMin + roof.xMax) * .5f - origin) * PixelX,
                underside + PassageRoofThickness * .5f, 0), new Vector3(roof.width * PixelX, PassageRoofThickness, 2), p["Terrain"]);
            var blockers = new List<GameObject>();
            foreach (Rect area in orange)
            {
                string id = "UnreadPassageBlocker_" + blockers.Count;
                float floorY = (baseline - area.yMax) * PixelY;
                Solid(id, root, new Vector3(((area.xMin + area.xMax) * .5f - origin) * PixelX,
                    (floorY + underside) * .5f, 0), new Vector3(area.width * PixelX, underside - floorY, 2), p["Terrain"]);
                blockers.Add(root.Find(id).gameObject);
            }
            var revealed = Point("RevealedRoute", root, Vector3.zero);
            float left = orange.Min(a => a.xMin), right = orange.Max(a => a.xMax), floor = orange.Max(a => a.yMax);
            Visual("RevealedWalkway", revealed, new Vector3(((left + right) * .5f - origin) * PixelX,
                (baseline - floor) * PixelY - .012f, -1.01f), new Vector3((right - left) * PixelX, .025f, .025f), p["HiddenRoute"]);
            revealed.gameObject.SetActive(false);
            var hidden = root.gameObject.AddComponent<ElderHiddenRoute>();
            hidden.session = session; hidden.requiredClueId = "elder_book_clue";
            hidden.routeId = "elder_open_" + name;
            hidden.routeRoot = revealed.gameObject; hidden.closedBlockers = blockers.ToArray();
        }
        private static void ConfigureMouse(GameSession session, Transform lower, Dictionary<string, Material> p)
        {
            var mouse = session.GetComponent<AdultMouseController>();
            if (mouse == null) mouse = session.gameObject.AddComponent<AdultMouseController>();
            mouse.enabled = true; mouse.session = session; mouse.itemId = "mouse"; mouse.allowedAgeMask = 8;
            session.adultMouse = mouse;
            // Only the movable object is sized to the illustrated gap; the two island edges remain exact.
            float angle = Mathf.Atan2(53f, 56f) * Mathf.Rad2Deg;
            const float thickness = .12f;
            float radians = angle * Mathf.Deg2Rad;
            float length = Mathf.Sqrt(56 * 56 + 53 * 53) * PixelX;
            float halfHeight = (length * Mathf.Sin(radians) + thickness * Mathf.Cos(radians)) * .5f;
            var root = Point("MouseRamp_LowerGap", lower, new Vector3(L(490), H(53) + halfHeight + .04f, 0));
            root.localRotation = Quaternion.Euler(0, 0, angle);
            var shape = root.gameObject.AddComponent<BoxCollider>(); shape.size = new Vector3(length, thickness, 2);
            var body = root.gameObject.AddComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeAll; body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Visual("SlopingSurface", root, Vector3.zero, shape.size, p["Ramp"]);
            var target = root.gameObject.AddComponent<AdultDraggableBlock>(); target.session = session; target.solid = shape;
            target.outlineColor = new Color(.15f, .42f, .92f); target.slotTolerance = .7f; target.snapToSlots = false;
            target.placementSlots = Array.Empty<Transform>();
            var areaObject = Point("MouseRamp_MovementArea", lower, new Vector3(L(450), 5, 0));
            var area = areaObject.gameObject.AddComponent<BoxCollider>(); area.size = new Vector3(15, 12, 3);
            area.isTrigger = true; area.enabled = false; target.movementBounds = area;            mouse.targets = new[] { target };
        }

        private static void BuildDoor(GameSession session, Transform lower, Dictionary<string, Material> p)
        {
            var bat = session.GetComponent<BatController>();
            if (bat == null) bat = session.gameObject.AddComponent<BatController>();
            bat.enabled = true; bat.session = session; bat.itemId = "baseball_bat"; bat.allowedAgeMask = 8; bat.range = 8f;
            var doorObject = Solid("ElderFinalDoor", lower, new Vector3(L(760), H(29), 0), new Vector3(.3f, H(62), 2), p["Door"]);
            var door = doorObject.AddComponent<LockedDoor>(); door.session = session;
            door.solidCollider = doorObject.GetComponent<Collider>(); door.closedVisuals = new[] { doorObject.GetComponent<Renderer>() };
            // The diagram's diamond is drawn on the front face, not buried inside the roof volume.
            var switchRoot = Point("ElderDoorDiamond", lower, new Vector3(L(741), H(58) + FinalRoofThickness - .05f, -1.3f));
            var collider = switchRoot.gameObject.AddComponent<BoxCollider>(); collider.size = new Vector3(.8f, .8f, .4f);
            var diamond = Visual("Diamond", switchRoot, Vector3.zero, new Vector3(.64f, .64f, .35f), p["Door"]);
            diamond.transform.localRotation = Quaternion.Euler(0, 0, 45);
            var target = switchRoot.gameObject.AddComponent<HitSwitch>(); target.session = session; target.ageMask = 8;
            target.targetCollider = collider; target.visual = diamond.GetComponent<Renderer>(); target.doors = new[] { door };
            target.interactionPoint = switchRoot; target.interactionRadius = 1.5f;
            Label("DoorHint", lower, new Vector3(L(667), H(58) + FinalRoofThickness + 1.6f, -1.1f), "E / USE THE BAT TO REACH THE DIAMOND", .029f, p["Paper"].color);
        }

        private static void BuildRoom(GameSession session, Transform room, Dictionary<string, Material> p)
        {
            var supplies = Point("ElderSupplies", room, Vector3.zero);
            var support = RoomProp("InheritedBat_WalkingSupport", supplies, session, new Vector3(4.75f, 1.65f, 1.85f),
                new Vector3(.17f, .75f, .17f), p["Memory"]);
            support.kind = InteractionKind.Cane; support.displayName = "Use the inherited baseball bat as walking support";
            support.itemId = "baseball_bat"; support.gameObject.AddComponent<ElderCaneController>().session = session;
            var clue = RoomProp("BookAnnotations", supplies, session, new Vector3(5.7f, 1.47f, 1.85f),
                new Vector3(.8f, .10f, .6f), p["Paper"]);
            clue.kind = InteractionKind.Inspect; clue.displayName = "Read the annotations";
            var bookClue = clue.gameObject.AddComponent<ElderBookClue>(); bookClue.session = session;
            bookClue.clueId = "elder_book_clue"; bookClue.displayName = "The folded page";
            bookClue.clueText = "The orange markings reveal four passages through the old walls. Long shadows bridge the real gaps; tilt them gently, because walking support cannot soften a large fall.";
            var sources = new List<CarryableBlock>();
            sources.Add(ProjectionBlock("ProjectionBlock_Long", "elder_long_block", session, supplies,
                new Vector3(-5.45f, 1.48f, 1.8f), ShortProjectionLength, p["Paper"]));
            sources.Add(ProjectionBlock("ProjectionBlock_Longer", "elder_longer_block", session, supplies,
                new Vector3(-3.9f, 1.48f, 1.8f), LongProjectionLength, p["Memory"]));
            Solid("ElderProjectionDesk", supplies, new Vector3(-4.7f, .69f, 1.8f), new Vector3(3.1f, 1.38f, 1.1f), p["Ink"]);
            session.projection.blocks = sources.ToArray();
            RoomLabel("ProjectionInstructions", supplies, new Vector3(-6f, 2.25f, 2.1f),
                "LONG BLOCKS / REAL MIRROR SHADOWS\nE / TAKE    CLICK / PLACE\nAIM / POSITION    Q Z / ROTATE", p["Paper"].color);
            RoomLabel("ElderSuppliesLabel", supplies, new Vector3(4.3f, 2.5f, 2.1f),
                "THE BAT / WALKING SUPPORT\nTHE BOOK / ANNOTATIONS", p["Paper"].color);
        }

        private static CarryableBlock ProjectionBlock(string name, string id, GameSession session, Transform parent,
            Vector3 position, float projectedLength, Material material)
        {
            var prop = RoomProp(name, parent, session, position, new Vector3(.8f, .12f, .45f), material);
            prop.kind = InteractionKind.Move; prop.displayName = "Pick up the long projection block";
            prop.homePosition = prop.transform.position;
            var body = prop.gameObject.AddComponent<Rigidbody>(); body.mass = .5f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var block = prop.gameObject.AddComponent<CarryableBlock>(); block.blockId = id; block.puzzleId = ProjectionPuzzleId;
            var source = prop.gameObject.AddComponent<BookProjectionSource>();
            source.worldUnitsPerSourceUnit = 2.962963f;
            source.projectionScale = new Vector3(projectedLength / (.8f * source.worldUnitsPerSourceUnit),
                .18f / (.12f * source.worldUnitsPerSourceUnit), .7f);
            source.previewOrthographicSize = 10f; source.storeInMirror = true;
            return block;
        }

        private static void ConfigureProjectionLengths(GameSession session)
        {
            foreach (var block in session.projection.blocks)
            {
                if (block == null) continue;
                float length;
                if (block.blockId == "elder_long_block") length = ShortProjectionLength;
                else if (block.blockId == "elder_longer_block") length = LongProjectionLength;
                else continue;
                var source = block.GetComponent<BookProjectionSource>();
                var collider = block.GetComponent<BoxCollider>();
                if (source == null || collider == null) throw new InvalidOperationException("Missing elder projection source: " + block.name);
                var scale = source.projectionScale;
                scale.x = length / (collider.size.x * block.transform.lossyScale.x * source.worldUnitsPerSourceUnit);
                source.projectionScale = scale;
                EditorUtility.SetDirty(source);
            }
        }

        private static void BuildCheckpoints(GameSession session, Transform route, Transform upper, Transform lower, Dictionary<string, Material> p)
        {
            var spawn = Point("ElderSpawn", upper, new Vector3(1f, .06f, 0));
            session.checkpoints.stageSpawns = new[] { spawn, spawn, spawn, spawn };
            session.side.transform.position = spawn.position;
            Checkpoint("Start", upper, session, 1f, 0, p["Memory"]);
            Checkpoint("AfterFirstSlope", upper, session, U(300), 0, p["Memory"]);
            Checkpoint("BeforeHandover", upper, session, U(720), 0, p["Memory"]);
            Checkpoint("UpperBridge", upper, session, U(865), H(36), p["Memory"]);
            Checkpoint("LowerStart", lower, session, L(118), H(23), p["Memory"]);
            Checkpoint("LowerLowIsland", lower, session, L(260), 0, p["Memory"]);
            Checkpoint("BeforeMouseRamp", lower, session, L(380), 0, p["Memory"]);
            Checkpoint("AfterMouseRamp", lower, session, L(570), H(53), p["Memory"]);
            Checkpoint("FinalGround", lower, session, L(820), 0, p["Memory"]);
            var connector = Point("LowerSectionEntry", route,
                new Vector3(UpperLength + .5f, H(23), 0)).gameObject.AddComponent<LevelConnector>();
            connector.session = session; connector.ageMask = 8; connector.sectionId = "elder_lower_route";
            connector.entryMessage = "The route continues. Use the book to discover the marked passages.";            var sensor = connector.GetComponent<BoxCollider>(); sensor.isTrigger = true;
            sensor.center = Vector3.up; sensor.size = new Vector3(1, 2, 2);
        }

        private static void BuildGoals(GameSession session, Transform upper, Transform lower, Dictionary<string, Material> p)
        {
            var handoverRoot = Point("LighterHandover", upper, new Vector3(U(845), H(36), 0));
            var handover = handoverRoot.gameObject.AddComponent<ElderLighterHandover>();
            handover.session = session; handover.puzzleId = "elder_lighter_handover"; handover.interactionRadius = 2.2f;
            handover.interactionPoint = Point("InteractionPoint", handoverRoot, Vector3.up * .8f);
            handover.completedMessage = "The lighter is handed over. Continue across the gap along the route.";
            Visual("MemoryPedestal", handoverRoot, new Vector3(.15f, .55f, .85f), new Vector3(.55f, 1.1f, .5f), p["Memory"]);
            Label("LighterLabel", handoverRoot, new Vector3(-1.8f, 3f, -1.1f), "E / HAND OVER THE LIGHTER", .032f, p["Paper"].color);
            var goalRoot = Point("ElderChapterEnd", lower, new Vector3(L(995), 0, 0));
            var goal = goalRoot.gameObject.AddComponent<ElderLevelGoal>(); goal.session = session;
            goal.goalId = "elder_level_04"; goal.requiredPuzzleIds = new[] { "elder_lighter_handover", "elder_book_clue" };
            goal.interactionRadius = 2.2f; goal.interactionPoint = Point("InteractionPoint", goalRoot, Vector3.up * .8f);
            Visual("EndMarker", goalRoot, new Vector3(.2f, .65f, .85f), new Vector3(.8f, 1.3f, .5f), p["Paper"]);
            Label("EndLabel", goalRoot, new Vector3(-1.8f, 3.3f, -1.1f), "END\nE / COMPLETE THE ELDER CHAPTER", .034f, p["Paper"].color);
        }

        private static void ConfigurePresentation(Scene scene, GameSession session, Transform room)
        {
            foreach (var hud in Components<LabHud>(scene)) hud.enabled = false;
            foreach (var hud in Components<StudentTestHud>(scene)) hud.enabled = false;
            var previous = Components<AdultStageHud>(scene).Single(); previous.enabled = false;
            var elder = previous.gameObject.AddComponent<ElderStageHud>();
            elder.session = session; elder.roomInteractor = session.checkpoints.interactor; elder.sideInteractor = session.sideInteractor;
            elder.title = previous.title; elder.controls = previous.controls; elder.prompt = previous.prompt; elder.status = previous.status;
            elder.message = previous.message; elder.menu = previous.menu; elder.ageLine = previous.ageLine; elder.roomTitle = previous.roomTitle;
            if (elder.title != null) elder.title.text = elder.sceneLabel + "\nMIRROR OF LIFE";
            if (elder.menu != null) elder.menu.gameObject.SetActive(false);
            var presentation = session.presentation; presentation.useLevelBounds = true;
            presentation.minimumFollowY = 3.2f;
            presentation.levelMinX = StartX; presentation.levelMaxX = RouteEndX;
            for (int i = 0; i < presentation.ageDressing.Length; i++)
                if (presentation.ageDressing[i] != null) presentation.ageDressing[i].SetActive(i == (int)LifeAge.Elder);
            var position = new Vector3(StartX + 6, 3.2f, PlaneZ - 20);
            session.sideCamera.transform.SetPositionAndRotation(position, Quaternion.identity);
            session.mirrorCamera.transform.SetPositionAndRotation(position, Quaternion.identity);
            var rig = presentation.cameraRig;
            if (rig != null && rig.sideFollowTarget != null && rig.sideVirtualCamera != null)
            {
                rig.sideFollowTarget.position = position + Vector3.forward * 20;
                rig.sideVirtualCamera.transform.position = position; rig.sideVirtualCamera.PreviousStateIsValid = false;
            }
            SetLabel(room, "DeskLabel", "");
            SetLabel(room, "StateLabel", "");
            SetLabel(room, "MirrorLabel", "THE MIRROR / LEVEL 04 [ E ]");
            if (elder.roomTitle != null) elder.roomTitle.text = elder.sceneLabel;
        }

        private static void Checkpoint(string id, Transform parent, GameSession session, float x, float y, Material material)
        {
            var root = Point("Checkpoint_" + id, parent, new Vector3(x, y, 0));
            var point = root.gameObject.AddComponent<CheckpointPoint>(); point.session = session; point.ageMask = 8;
            point.useCurrentPuzzle = false; point.puzzleId = ProjectionPuzzleId;
            point.respawnPoint = Point("SafePosition", root, Vector3.up * .06f);
            var box = root.GetComponent<BoxCollider>(); box.isTrigger = true; box.center = Vector3.up * .85f;
            box.size = new Vector3(.8f, 1.9f, 2);
            var marker = Visual("Marker", root, new Vector3(0, .025f, 0), new Vector3(.08f, .05f, 2), material);
            point.indicators = new[] { marker.GetComponent<Renderer>() };
        }

        private static LabInteractable RoomProp(string name, Transform parent, GameSession session, Vector3 position, Vector3 size, Material material)
        {
            var root = Point(name, parent, position);
            var collider = root.gameObject.AddComponent<BoxCollider>(); collider.size = size;
            var visual = Visual("Body", root, Vector3.zero, size, material);
            var prop = root.gameObject.AddComponent<LabInteractable>(); prop.session = session; prop.ageMask = 8;
            prop.visual = visual.GetComponent<Renderer>(); prop.stageLinks = Array.Empty<WorldLink>();
            return prop;
        }
        private static void TraceRect(string id, Transform parent, float left, float right, float top, float bottom,
            float origin, float baseline, Material material, bool solid = true)
        {
            float topY = (baseline - top) * PixelY;
            // The purple fill below the baseline is a foundation, not an extra obstacle height.
            float bottomY = bottom > baseline ? -GroundDepth : (baseline - bottom) * PixelY;
            Vector3 position = new Vector3(((left + right) * .5f - origin) * PixelX, (topY + bottomY) * .5f, 0);
            Vector3 size = new Vector3((right - left) * PixelX, topY - bottomY, 2);
            if (solid) Solid(id, parent, position, size, material); else Visual(id, parent, position, size, material);
        }
        private static void Ramp(string name, Transform parent, float left, float right, float leftTop, float rightTop, float bottom, Material material)
        {

            var root = Point(name, parent, Vector3.zero);
            var mesh = new Mesh { name = "Mesh_" + name };
            mesh.vertices = new[] {
                new Vector3(left,bottom,-1), new Vector3(right,bottom,-1), new Vector3(right,rightTop,-1), new Vector3(left,leftTop,-1),
                new Vector3(left,bottom,1), new Vector3(right,bottom,1), new Vector3(right,rightTop,1), new Vector3(left,leftTop,1) };
            mesh.triangles = new[] { 0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,1,2,6,1,6,5,2,3,7,2,7,6,3,0,4,3,4,7 };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string path = DataFolder + "/Mesh_" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) AssetDatabase.CreateAsset(mesh, path);
            else
            {
                existing.Clear(); existing.vertices = mesh.vertices; existing.triangles = mesh.triangles;
                existing.RecalculateNormals(); existing.RecalculateBounds(); existing.UploadMeshData(false);
                Object.DestroyImmediate(mesh); mesh = existing; EditorUtility.SetDirty(mesh);
            }
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.gameObject.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            var collider = root.gameObject.AddComponent<MeshCollider>(); collider.sharedMesh = mesh; collider.convex = true;
        }
        private static float U(float pixel) { return (pixel - 3) * PixelX; }
        private static float L(float pixel) { return (pixel - 90) * PixelX; }
        private static float H(float pixel) { return pixel * PixelY; }
        private static T[] Components<T>(Scene scene) where T : Component
        { return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray(); }
        private static Transform Point(string name, Transform parent, Vector3 position)
        { var value = new GameObject(name).transform; value.SetParent(parent, false); value.localPosition = position; return value; }
        private static GameObject Visual(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var value = GameObject.CreatePrimitive(PrimitiveType.Cube); value.name = name;
            value.transform.SetParent(parent, false); value.transform.localPosition = position; value.transform.localScale = size;
            Object.DestroyImmediate(value.GetComponent<Collider>());
            var renderer = value.GetComponent<Renderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; return value;
        }
        private static GameObject Solid(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        { var value = Visual(name, parent, position, size, material); value.AddComponent<BoxCollider>(); return value; }
        private static void Label(string name, Transform parent, Vector3 position, string text, float size, Color color)
        {
            var root = Point(name, parent, position); int layer = LayerMask.NameToLayer("MirrorWorldText"); root.gameObject.layer = layer < 0 ? 2 : layer;
            var label = root.gameObject.AddComponent<TextMesh>(); label.text = text; label.fontSize = 64;
            label.characterSize = size; label.anchor = TextAnchor.UpperLeft; label.color = color;
            root.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        private static void RoomLabel(string name, Transform parent, Vector3 position, string text, Color color)
        {
            Label(name, parent, position, text, .022f, color);
            var label = parent.Find(name); label.gameObject.layer = 0; label.localRotation = Quaternion.identity;
        }
        private static void SetLabel(Transform room, string name, string text)
        { var value = room.GetComponentsInChildren<TextMesh>(true).FirstOrDefault(t => t.name == name); if (value != null) value.text = text; }
        private static Material MaterialAsset(string name, Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_Level04_" + name };
            material.SetColor("_BaseColor", color); AssetDatabase.CreateAsset(material, ArtFolder + "/" + material.name + ".mat"); return material;
        }
        private static void RequireUnused(string path)
        { if (AssetDatabase.LoadMainAssetAtPath(path) != null || File.Exists(path)) throw new InvalidOperationException("Refusing to overwrite existing asset: " + path); }
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/'); string parent = path.Substring(0, slash);
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}


