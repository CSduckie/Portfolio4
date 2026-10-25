using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class StudentConsolePlayTests
    {
        private GameSession session;
        private StudentConsoleController console;
        private ConsoleUseZone zone;
        private TetrominoBoard board;
        private Keyboard keyboard;
        private Key[] requestedKeys = new Key[0];
        private int inputFrames;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.side.enabled = false;
            session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
            console = session.studentConsole;
            Assert.IsNotNull(console, "Level2Test must contain the student console controller.");
            Assert.IsNotEmpty(console.zones);
            zone = console.zones[0];
            Assert.IsNotNull(zone);
            Assert.IsNotNull(zone.useVolume);
            board = zone.board;
            Assert.IsNotNull(board);
            board.ResetBoard();
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.onBeforeUpdate += PushInput;
            InputSystem.onAfterUpdate += SelectKeyboard;
            yield return null;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            requestedKeys = new Key[0];
            InputSystem.onBeforeUpdate -= PushInput;
            InputSystem.onAfterUpdate -= SelectKeyboard;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (console != null) console.ForceExit();
            yield return null;
        }

        private void PushInput()
        {
            if (keyboard != null && InputState.currentUpdateType == InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(requestedKeys));
        }

        private void SelectKeyboard()
        {
            if (keyboard != null && InputState.currentUpdateType == InputUpdateType.Dynamic)
            {
                keyboard.MakeCurrent();
                inputFrames++;
            }
        }

        private IEnumerator Press(params Key[] keys)
        {
            requestedKeys = (Key[])keys.Clone();
            int target = inputFrames + 2;
            float deadline = Time.realtimeSinceStartup + 5f;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "The synthetic keyboard must receive its input frames.");
            requestedKeys = new Key[0];
            target = inputFrames + 2;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target);
        }

        private IEnumerator WaitForConsoleBlend()
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (console.IsBlending && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(console.IsBlending, "The console camera transition must finish.");
            yield return null;
        }

        private void StandInZone()
        {
            session.CompleteTransition(WorldMode.Side);
            Vector3 point = zone.useVolume.bounds.center;
            point.y = zone.transform.position.y + .06f;
            SettleAt(point);
            Assert.IsTrue(zone.Contains(session.side.transform.position));
        }

        private void SettleAt(Vector3 point)
        {
            session.side.Teleport(point);
            for (int i = 0; i < 120 && !session.side.Grounded; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded, "The console test requires supporting terrain.");
        }

        private void Acquire()
        {
            Assert.IsTrue(session.State.Acquire(console.itemId));
            session.Notify();
        }

        private Vector2Int[] Cells()
        {
            return (Vector2Int[])board.PreviewCells.Clone();
        }

        [UnityTest] public IEnumerator RoomPickupIsUniqueAndSurvivesMirrorSwitchingAndPuzzleReset()
        {
            var pickup = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(item => item.kind == InteractionKind.Acquire && item.itemId == console.itemId);
            Assert.AreEqual(2, pickup.ageMask);
            Assert.AreEqual(ItemStatus.Available, session.State.Item(console.itemId));
            Assert.IsTrue(pickup.Interact(session.checkpoints.interactor));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(console.itemId));
            pickup.Interact(session.checkpoints.interactor);
            Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == console.itemId),
                "Interacting twice must not add a duplicate console to inventory.");
            Assert.IsTrue(pickup.GetComponentsInChildren<Renderer>(true).All(renderer => !renderer.enabled));
            var solid = pickup.GetComponent<Collider>();
            Assert.IsTrue(solid == null || !solid.enabled);

            session.CompleteTransition(WorldMode.Side);
            session.checkpoints.ResetCurrentPuzzle();
            session.CompleteTransition(WorldMode.Room);
            session.CompleteTransition(WorldMode.Side);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(console.itemId));
            Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == console.itemId));
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            yield return null;
        }

        [UnityTest] public IEnumerator UseRequiresOwnedConsoleStudentAgeSideWorldGroundAndConfiguredZone()
        {
            StandInZone();
            Assert.IsFalse(console.TryBegin(), "A nearby use area cannot grant an unowned item.");
            Acquire();
            SettleAt(session.checkpoints.stageSpawns[(int)LifeAge.Student].position);
            Assert.IsFalse(zone.Contains(session.side.transform.position));
            Assert.IsFalse(console.TryBegin(zone), "An explicit zone must not bypass its volume check.");
            StandInZone();
            session.CompleteTransition(WorldMode.Room);
            Assert.IsFalse(console.TryBegin(zone));
            StandInZone();
            Assert.IsTrue(session.side.TryJump());
            Assert.IsFalse(console.TryBegin(zone), "Use cannot begin while the player is airborne.");
            StandInZone();
            Assert.IsTrue(console.TryBegin(zone));
            yield return WaitForConsoleBlend();
            Assert.IsTrue(console.IsOperating);
            console.ForceExit();

            Assert.IsTrue(session.Advance(LifeAge.Student, "console_age_gate_test"));
            StandInZone();
            Assert.IsFalse(console.TryBegin(zone));
            Assert.IsFalse(console.IsActive);
        }

        [UnityTest] public IEnumerator MovingResizingAndDisablingTheInspectorVolumeChangesWhereUseIsAllowed()
        {
            StandInZone();
            Acquire();
            BoxCollider volume = zone.useVolume;
            Vector3 feet = session.side.transform.position;
            volume.center += Vector3.right * 2f;
            volume.size = new Vector3(.8f, 3f, 2f);
            Physics.SyncTransforms();
            Assert.IsFalse(zone.Contains(feet));
            Assert.IsFalse(console.TryBegin(zone));
            SettleAt(new Vector3(volume.bounds.center.x, feet.y, volume.bounds.center.z));
            Assert.IsTrue(zone.Contains(session.side.transform.position));
            volume.enabled = false;
            Assert.IsFalse(console.TryBegin(zone));
            volume.enabled = true;
            Assert.IsTrue(console.TryBegin(zone));
            yield return WaitForConsoleBlend();
            Assert.AreSame(zone, console.ActiveZone);
        }

        private static readonly string[] HudChildNames = {
            "SelectedPiece", "State", "Controls", "PreviewCell_0", "PreviewCell_1", "PreviewCell_2", "PreviewCell_3"
        };

        private static System.Reflection.FieldInfo HudField(string name)
        { return typeof(ConsoleHud).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic); }

        private static void ForgetHudCaches(ConsoleHud hud)
        {
            foreach (var name in new[] { "visibility", "caption", "instruction", "feedback" }) HudField(name).SetValue(hud, null);
            HudField("cells").SetValue(hud, new UnityEngine.UI.Image[0]);
        }

        private static void AssertHudComplete(ConsoleHud hud)
        {
            Assert.AreSame(hud.GetComponent<CanvasGroup>(), HudField("visibility").GetValue(hud));
            Assert.AreEqual(7, hud.transform.childCount);
            foreach (var name in HudChildNames)
                Assert.AreEqual(1, hud.transform.Cast<Transform>().Count(child => child.name == name), name);
            foreach (var name in new[] { "caption", "instruction", "feedback" })
                Assert.IsTrue((UnityEngine.UI.Text)HudField(name).GetValue(hud) != null, name);
            var cells = (UnityEngine.UI.Image[])HudField("cells").GetValue(hud);
            Assert.AreEqual(4, cells.Length); Assert.IsTrue(cells.All(cell => cell != null));
            Assert.IsFalse(hud.GetComponent<CanvasGroup>().blocksRaycasts);
            Assert.IsFalse(hud.GetComponent<CanvasGroup>().interactable);
        }

        [UnityTest] public IEnumerator EmptyCellArrayRebuildsMissingRuntimeUiOnTheNextFrame()
        {
            var hud = Object.FindFirstObjectByType<ConsoleHud>(); Assert.IsNotNull(hud);
            hud.enabled = false;
            foreach (var name in HudChildNames) Object.Destroy(hud.transform.Find(name).gameObject);
            yield return null;
            Assert.AreEqual(0, hud.transform.childCount);
            ForgetHudCaches(hud);
            hud.enabled = true;
            yield return null; yield return null;
            AssertHudComplete(hud);
            Assert.AreEqual(0f, hud.GetComponent<CanvasGroup>().alpha, .001f);
            hud.Build(); hud.Build(); AssertHudComplete(hud);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest] public IEnumerator LostCachesAndDestroyedGraphicsReuseExistingNamedUiWithoutDuplicates()
        {
            var hud = Object.FindFirstObjectByType<ConsoleHud>(); Assert.IsNotNull(hud);
            var originalChildren = HudChildNames.Select(name => hud.transform.Find(name)).ToArray();
            ForgetHudCaches(hud);
            hud.Build(); hud.Build(); AssertHudComplete(hud);
            foreach (var child in originalChildren) Assert.AreSame(child, hud.transform.Find(child.name));
            hud.enabled = false;
            Object.Destroy(hud.transform.Find("SelectedPiece").GetComponent<UnityEngine.UI.Text>());
            Object.Destroy(hud.transform.Find("PreviewCell_2").GetComponent<UnityEngine.UI.Image>());
            yield return null;
            Assert.IsTrue((UnityEngine.UI.Text)HudField("caption").GetValue(hud) == null);
            hud.enabled = true;
            yield return null; yield return null;
            AssertHudComplete(hud);
            foreach (var child in originalChildren) Assert.AreSame(child, hud.transform.Find(child.name));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest] public IEnumerator RealFEntersBoardViewAndReturnsCameraWhileConsoleInputCannotMoveTheActor()
        {
            StandInZone();
            Acquire();
            yield return null;
            yield return null;
            Vector3 actorPosition = session.side.transform.position;
            Vector3 cameraPosition = session.sideCamera.transform.position;
            Quaternion cameraRotation = session.sideCamera.transform.rotation;
            float cameraSize = session.sideCamera.orthographicSize;
            board.fallInterval = 10f;
            var hud = Object.FindFirstObjectByType<ConsoleHud>();
            Assert.IsNotNull(hud, "The selected piece needs a visible bottom-centre preview.");
            Assert.AreEqual(0f, hud.GetComponent<CanvasGroup>().alpha, .001f);

            yield return Press(Key.F);
            yield return WaitForConsoleBlend();
            Assert.IsTrue(console.IsOperating);
            Assert.AreSame(board, console.Board);
            Assert.IsFalse(session.SideInputActive);
            Assert.Greater(Vector3.Distance(cameraPosition, session.sideCamera.transform.position), 1f);
            Assert.Greater(Vector3.Dot(session.sideCamera.transform.forward, board.transform.forward), .999f,
                "The operating camera must face the board squarely.");
            Vector3 boardOnScreen = session.sideCamera.WorldToViewportPoint(board.ViewCenter);
            Assert.AreEqual(.5f, boardOnScreen.x, .05f);
            Assert.AreEqual(.5f, boardOnScreen.y, .15f);
            Assert.AreEqual(1f, hud.GetComponent<CanvasGroup>().alpha, .001f);
            // Recover a missing visibility cache even when the other UI caches remain valid.
            HudField("visibility").SetValue(hud, null);
            yield return null; yield return null;
            AssertHudComplete(hud);
            Assert.AreEqual(1f, hud.GetComponent<CanvasGroup>().alpha, .001f);
            var hudRect = hud.GetComponent<RectTransform>();
            Assert.AreEqual(new Vector2(.5f, 0), hudRect.anchorMin);
            Assert.AreEqual(hudRect.anchorMin, hudRect.anchorMax);
            Assert.AreEqual(4, hud.GetComponentsInChildren<RectTransform>()
                .Count(rect => rect.name.StartsWith("PreviewCell_")));

            session.side.enabled = true;
            yield return Press(Key.D, Key.Space);
            yield return Press(Key.A, Key.W);
            yield return Press(Key.Tab, Key.E, Key.R, Key.Backspace);
            Assert.IsTrue(console.IsOperating);
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            Assert.IsFalse(session.IsTransitioning);
            Assert.Less(Vector3.Distance(actorPosition, session.side.transform.position), .002f);
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
            Assert.IsFalse(session.side.TryJump());

            session.side.enabled = false;
            yield return Press(Key.F);
            yield return WaitForConsoleBlend();
            Assert.IsFalse(console.IsActive);
            Assert.IsTrue(session.SideInputActive);
            Assert.Less(Vector3.Distance(actorPosition, session.side.transform.position), .002f);
            Assert.Less(Vector3.Distance(cameraPosition, session.sideCamera.transform.position), .025f);
            Assert.Less(Quaternion.Angle(cameraRotation, session.sideCamera.transform.rotation), .05f);
            Assert.AreEqual(cameraSize, session.sideCamera.orthographicSize, .01f);
            Assert.AreEqual(0f, hud.GetComponent<CanvasGroup>().alpha, .001f);
        }

        [UnityTest] public IEnumerator RealKeysCycleRotateMoveAndStartNormalDescentWithoutAnInstantDrop()
        {
            StandInZone();
            Acquire();
            board.fallInterval = 10f;
            Assert.IsTrue(console.TryBegin());
            yield return WaitForConsoleBlend();
            Vector2Int[] original = Cells();
            int firstType = board.SelectedIndex;
            yield return Press(Key.W);
            Assert.IsFalse(original.SequenceEqual(board.PreviewCells), "W must rotate the initial I piece.");
            yield return Press(Key.Q);
            Assert.AreNotEqual(firstType, board.SelectedIndex);
            for (int i = 0; i < 6; i++) yield return Press(Key.Q);
            Assert.AreEqual(firstType, board.SelectedIndex, "Cycling all seven pieces must wrap back to I.");
            int left = board.PreviewCells.Min(cell => cell.x);
            yield return Press(Key.D);
            Assert.AreEqual(left + 1, board.PreviewCells.Min(cell => cell.x));
            yield return Press(Key.A);
            Assert.AreEqual(left, board.PreviewCells.Min(cell => cell.x));

            Vector2Int[] beforeDrop = Cells();
            yield return Press(Key.Space);
            Assert.IsTrue(board.IsFalling);
            Assert.AreEqual(0, board.LockedCellCount, "Space starts timed falling; it must not hard drop.");
            CollectionAssert.AreEqual(beforeDrop, board.PreviewCells);
            int fallingType = board.SelectedIndex;
            yield return Press(Key.Q);
            Assert.AreEqual(fallingType, board.SelectedIndex, "A falling piece cannot be replaced by cycling.");
            board.Tick(board.fallInterval + .01f);
            Assert.IsTrue(board.IsFalling);
            Assert.AreEqual(0, board.LockedCellCount);
            Assert.AreEqual(beforeDrop.Min(cell => cell.y) - 1, board.PreviewCells.Min(cell => cell.y));
            yield return Press(Key.W);
            Assert.AreEqual(1, board.Rotation);
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
        }

        [UnityTest] public IEnumerator ConsoleEntryConsumesCompetingGlobalShortcutsAndSupportsAReboundUseKey()
        {
            StandInZone();
            Acquire();
            Vector3 actorPosition = session.side.transform.position;
            int respawns = session.checkpoints.RespawnCount;
            yield return Press(Key.F, Key.Tab, Key.Backspace);
            yield return WaitForConsoleBlend();
            Assert.IsTrue(console.IsOperating, "A valid console entry must claim its input frame before global shortcuts.");
            Assert.IsFalse(session.IsTransitioning);
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
            Assert.Less(Vector3.Distance(actorPosition, session.side.transform.position), .002f);

            yield return Press(Key.F);
            yield return WaitForConsoleBlend();
            Assert.IsFalse(console.IsActive);
            console.useKey = Key.Backspace;
            yield return Press(Key.Backspace);
            yield return WaitForConsoleBlend();
            Assert.IsTrue(console.IsOperating, "Rebinding Use must take priority over the matching global shortcut.");
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
            Assert.Less(Vector3.Distance(actorPosition, session.side.transform.position), .002f);
        }

        [UnityTest] public IEnumerator EscapePausesDescentAndAllConsoleControlsThenResumesTheSamePiece()
        {
            StandInZone();
            Acquire();
            board.fallInterval = .25f;
            Assert.IsTrue(console.TryBegin());
            yield return WaitForConsoleBlend();
            Assert.IsTrue(board.TryDrop());
            yield return Press(Key.Escape);
            Assert.IsTrue(session.MenuOpen);
            Vector2Int[] pausedCells = Cells();
            int pausedType = board.SelectedIndex;
            int pausedRotation = board.Rotation;
            yield return Press(Key.D, Key.W, Key.Q, Key.Space, Key.F);
            yield return new WaitForSecondsRealtime(.55f);
            Assert.IsTrue(console.IsActive);
            Assert.IsTrue(board.IsFalling);
            Assert.AreEqual(pausedType, board.SelectedIndex);
            Assert.AreEqual(pausedRotation, board.Rotation);
            CollectionAssert.AreEqual(pausedCells, board.PreviewCells);
            Assert.AreEqual(0, board.LockedCellCount);
            yield return Press(Key.Escape);
            Assert.IsFalse(session.MenuOpen);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.Less(board.PreviewCells.Min(cell => cell.y), pausedCells.Min(cell => cell.y));
        }

        [UnityTest] public IEnumerator ExitFreezesTheBoardAndReentryResumesWithoutDiscardingTheFallingPiece()
        {
            StandInZone();
            Acquire();
            board.fallInterval = .25f;
            Assert.IsTrue(console.TryBegin());
            yield return WaitForConsoleBlend();
            Assert.IsTrue(board.TryDrop());
            board.Tick(.3f);
            Vector2Int[] savedCells = Cells();
            int savedType = board.SelectedIndex;
            Assert.IsTrue(console.TryExit());
            yield return WaitForConsoleBlend();
            yield return new WaitForSecondsRealtime(.55f);
            Assert.IsFalse(console.IsActive);
            Assert.IsTrue(board.IsFalling);
            CollectionAssert.AreEqual(savedCells, board.PreviewCells);
            Assert.AreEqual(savedType, board.SelectedIndex);
            Assert.AreEqual(0, board.LockedCellCount);
            Assert.IsTrue(console.TryBegin(zone));
            Assert.AreSame(board, console.Board);
            yield return WaitForConsoleBlend();
            yield return new WaitForSecondsRealtime(.3f);
            Assert.AreEqual(savedType, board.SelectedIndex);
            Assert.Less(board.PreviewCells.Min(cell => cell.y), savedCells.Min(cell => cell.y));
        }

        [UnityTest] public IEnumerator LandedCellsRemainSolidPlatformsAfterLeavingTheConsole()
        {
            StandInZone();
            Acquire();
            Assert.IsTrue(console.TryBegin());
            yield return WaitForConsoleBlend();
            Assert.IsTrue(board.TryDrop());
            board.Tick(100f);
            Assert.IsFalse(board.IsFalling);
            Assert.AreEqual(4, board.LockedCellCount);
            var solids = board.GetComponentsInChildren<BoxCollider>()
                .Where(collider => collider.enabled && !collider.isTrigger).ToArray();
            Assert.AreEqual(4, solids.Length, "Each settled cell must have an actual supporting collider.");
            Assert.IsTrue(console.TryExit());
            yield return WaitForConsoleBlend();
            Physics.SyncTransforms();
            Bounds platform = solids[1].bounds;
            Vector3 above = platform.center;
            above.y = platform.max.y + 1.5f;
            SettleAt(above);
            Assert.GreaterOrEqual(session.side.transform.position.y, platform.max.y - .01f);
            Assert.Less(session.side.transform.position.y, platform.max.y + .15f);
            Assert.AreEqual(4, board.LockedCellCount, "Returning to the character must preserve settled platforms.");
            Assert.IsTrue(session.side.TryJump());
        }

        [UnityTest] public IEnumerator UseAreaOverlappingTheBoardCannotBuildBlocksThroughTheFrozenPlayer()
        {
            StandInZone();
            Acquire();
            // A designer may put the configurable use area underneath the construction board.
            // Jay is on Ignore Raycast, while this terrain mask intentionally includes Default only.
            board.obstacleMask = 1;
            Vector3 feet = board.CellToWorld(new Vector2Int(4, 0));
            feet.y = board.transform.position.y + .06f;
            BoxCollider volume = zone.useVolume;
            volume.center = volume.transform.InverseTransformPoint(feet + Vector3.up * 1.4f);
            volume.size = new Vector3(4f, 3f, 3f);
            Physics.SyncTransforms();
            SettleAt(feet);
            Assert.IsTrue(zone.Contains(session.side.transform.position));
            var actor = session.side.GetComponent<CharacterController>();
            Assert.AreEqual(0, board.obstacleMask.value & (1 << actor.gameObject.layer),
                "This regression must exercise player protection independently of the terrain mask.");
            Bounds actorBounds = actor.bounds;
            Assert.IsTrue(console.TryBegin(zone));
            yield return WaitForConsoleBlend();
            Assert.IsTrue(board.TryDrop());
            board.Tick(100f);
            Assert.AreEqual(4, board.LockedCellCount);
            var solids = board.GetComponentsInChildren<BoxCollider>()
                .Where(collider => collider.enabled && !collider.isTrigger).ToArray();
            Assert.AreEqual(4, solids.Length);
            foreach (var solid in solids)
                Assert.IsFalse(solid.bounds.Intersects(actorBounds),
                    "A falling piece must stop before any locked cell intersects the frozen player.");
            Assert.GreaterOrEqual(solids.Min(collider => collider.bounds.min.y), actorBounds.max.y - .003f);
            Assert.Less(Vector3.Distance(feet, session.side.transform.position), .08f);
        }
    }
}
