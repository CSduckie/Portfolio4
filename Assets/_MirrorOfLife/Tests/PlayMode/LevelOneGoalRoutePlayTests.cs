using System;
using System.Collections;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // STAGED DIAGNOSTIC: copy into the PlayMode test assembly only when the editor is free.
    // The first test isolates the authored Door_B obstacle. It does not prove the whole route.
    // The second test deliberately teleports only to isolate NPC inventory semantics.
    public sealed class LevelOneGoalRoutePlayTests
    {
        private GameSession session;
        private LevelOneController level;
        private RoomInteractor user;
        private MirrorGridPlacement grid;
        private LevelSwitch switchB;
        private LockedDoor doorB;
        private Keyboard keyboard;
        private Key[] requestedKeys = new Key[0];
        private int inputFrames, initialRespawns;
        private bool observingRoute, timeLimitChanged;
        private float priorMaximumDeltaTime, largestObservedLandingDrop;
        private readonly StringBuilder journal = new StringBuilder();

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null; yield return null;
            session = UnityEngine.Object.FindFirstObjectByType<GameSession>();
            level = UnityEngine.Object.FindFirstObjectByType<LevelOneController>();
            Assert.IsNotNull(session); Assert.IsNotNull(level);
            user = session.checkpoints.interactor; grid = user.gridPlacement;
            Assert.IsNotNull(grid); Assert.IsTrue(grid.isActiveAndEnabled);
            Assert.IsTrue(session.projection.confirmedPlatformsUseGravity);
            switchB = level.transform.Find("Section_02/Switch_B").GetComponent<LevelSwitch>();
            doorB = level.transform.Find("Section_02/Door_B").GetComponent<LockedDoor>();
            Assert.IsFalse(switchB.IsOn); Assert.IsFalse(doorB.IsOpen);
            Assert.AreEqual(3f, session.bubbles.tuning.lifetimeSeconds, .001f);
            Assert.AreEqual(4f, session.bubbles.tuning.useCooldown, .001f);
            Assert.AreEqual(1f, session.bubbles.tuning.riseSpeed, .001f);
            Assert.AreEqual(3.2f, session.bubbles.tuning.horizontalSpeed, .001f);
            Assert.AreEqual(1.5f, session.Profile.safeDrop, .001f);
            Assert.AreEqual(0, session.Profile.AllowedJumps);
            // Preserve production cameras, gravity, terrain, items and bubble parameters.
            // Bound the render simulation step so frame stalls cannot skip the narrow door top.
            priorMaximumDeltaTime = Time.maximumDeltaTime;
            Time.maximumDeltaTime = .02f; timeLimitChanged = true;
            session.room.enabled = false; session.side.enabled = false;
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.onBeforeUpdate += PushInput;
            InputSystem.onAfterUpdate += SelectKeyboard;
            requestedKeys = new Key[0]; journal.Clear(); observingRoute = false;
            var wand = UnityEngine.Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(p => p.kind == InteractionKind.Acquire && p.itemId == "bubble_wand");
            Assert.IsTrue(wand.Interact(user), "Acquire the real room inventory item through its interaction.");
            Assert.IsTrue(session.State.CanUse("bubble_wand"));
            yield return Frames(2);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput;
            InputSystem.onAfterUpdate -= SelectKeyboard;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (timeLimitChanged) Time.maximumDeltaTime = priorMaximumDeltaTime;
            timeLimitChanged = false;
            if (session != null)
            {
                if (session.IsTransitioning) session.transition.enabled = false;
                session.bubbles.ClearBubble();
            }
            if (user != null) user.CancelPlacement();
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
            { keyboard.MakeCurrent(); inputFrames++; }
        }
        private IEnumerator Frames(int count)
        {
            int target = inputFrames + count; float deadline = Time.realtimeSinceStartup + 10f;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline)
            { yield return null; Observe(); }
            Assert.GreaterOrEqual(inputFrames, target);
        }
        private IEnumerator Press(Key key)
        {
            requestedKeys = new[] { key }; yield return Frames(2);
            requestedKeys = new Key[0]; yield return Frames(1);
        }
        private void Observe()
        {
            if (!observingRoute) return;
            largestObservedLandingDrop = Mathf.Max(largestObservedLandingDrop, session.side.LastLandingDrop);
            Assert.AreEqual(initialRespawns, session.checkpoints.RespawnCount,
                "The bypass must survive the real fall limit; " + session.side.transform.position);
            Assert.IsFalse(switchB.IsOn); Assert.IsFalse(doorB.IsOpen);
        }
        private IEnumerator WaitFor(Func<bool> ready, string reason)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!ready() && Time.realtimeSinceStartup < deadline) { yield return null; Observe(); }
            Assert.IsTrue(ready(), reason + "; feet=" + session.side.transform.position);
        }
        private void Snapshot(string stage)
        {
            journal.AppendLine(stage + ": feet=" + session.side.transform.position +
                ", grounded=" + session.side.Grounded + ", support=" +
                (session.side.SupportCollider != null ? session.side.SupportCollider.name : "none") +
                ", bubble=" + session.bubbles.IsCarrying + ", cooldown=" + session.bubbles.CooldownRemaining +
                ", landingDrop=" + session.side.LastLandingDrop + ", respawns=" + session.checkpoints.RespawnCount);
        }
        private IEnumerator WalkTo(float x)
        {
            bool right = x > session.side.transform.position.x;
            requestedKeys = new[] { right ? Key.D : Key.A };
            yield return WaitFor(() => right ? session.side.transform.position.x >= x : session.side.transform.position.x <= x,
                "The real A/D input must reach x=" + x);
            requestedKeys = new Key[0]; yield return Frames(2);
        }
        private void FaceMirror()
        {
            var surface = session.projection.mirrorSurface;
            session.room.AdoptViewPose(surface.position - surface.forward * 3f,
                Quaternion.LookRotation(surface.forward, Vector3.up));
            session.presentation.SyncMirrorView(); Physics.SyncTransforms();
        }
        private IEnumerator ConfirmRightHandSquare()
        {
            var square = session.projection.blocks.First(b => b.GetComponent<BoxCollider>() != null);
            FaceMirror(); Assert.IsTrue(user.PickUp(square.GetComponent<LabInteractable>()));
            Assert.IsTrue(user.BeginPlacement());
            yield return WaitFor(() => grid.IsReady, "The production placement entrance must finish.");
            var target = new Vector2Int(245, 1); int guard = 0;
            while (grid.Cell != target && guard++ < 100)
            {
                var direction = grid.Cell.x != target.x ? new Vector2Int(target.x > grid.Cell.x ? 1 : -1, 0)
                    : new Vector2Int(0, target.y > grid.Cell.y ? 1 : -1);
                Assert.IsTrue(grid.TryMove(direction), "Cell must fit the actual mirror grid: " + grid.WorldRect);
            }
            Assert.AreEqual(target, grid.Cell); Assert.IsTrue(grid.CanConfirm());
            Assert.IsTrue(user.ConfirmPlacement()); Assert.IsTrue(square.IsStoredInMirror);
            var gravity = session.projection.GetGravity(square.blockId, LifeAge.Child);
            Assert.IsNotNull(gravity); Assert.IsTrue(gravity.Platform.solid.enabled);
            yield return WaitFor(() => gravity.IsSettled, "Flush square gravity: expired="+gravity.IsExpired+", snapshot="+gravity.Platform.HasSnapshot+", bounds="+gravity.Platform.solid.bounds);
            Bounds bounds = gravity.Platform.solid.bounds;
            Assert.AreEqual(245f, bounds.min.x, .02f); Assert.AreEqual(246f, bounds.max.x, .02f);
            Assert.AreEqual(1f, bounds.min.y, .02f); Assert.AreEqual(2f, bounds.max.y, .02f);
            Assert.IsFalse(user.IsHolding); Assert.IsFalse(grid.IsActive);
        }

        [UnityTest] public IEnumerator BubbleDoorTopAndConfirmedSquareCanReachDoorRightWithoutSwitchOrRespawn()
        {
            Physics.SyncTransforms();
            var leaf = doorB.solidCollider;
            var floor = level.transform.Find("Section_02/DoorPlatform").GetComponent<Collider>();
            Assert.AreEqual(244f, leaf.bounds.center.x, .001f);
            Assert.AreEqual(3f, leaf.bounds.max.y, .001f);
            Assert.AreEqual(242f, floor.bounds.min.x, .001f); Assert.AreEqual(246f, floor.bounds.max.x, .001f);
            // This teleport sets only the isolated obstacle's departure, never bypasses its collision.
            session.side.Teleport(new Vector3(242.95f, 1.06f, floor.bounds.center.z));
            yield return ConfirmRightHandSquare();
            FaceMirror(); session.EnterSide();
            yield return WaitFor(() => !session.IsTransitioning, "Mirror entry must commit normally.");
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            session.side.enabled = true; yield return Frames(3);
            Assert.IsTrue(session.side.Grounded);
            initialRespawns = session.checkpoints.RespawnCount; observingRoute = true;
            try
            {
                Snapshot("before F"); yield return Press(Key.F);
                Assert.IsTrue(session.bubbles.IsCarrying);
                yield return WaitFor(() => session.bubbles.IsCarrying &&
                    session.bubbles.tuning.lifetimeSeconds - session.bubbles.ActiveBubble.RemainingSeconds >= 2.1f,
                    "The authored bubble must survive the initial 2.1 second rise.");
                Snapshot("after rise"); yield return WalkTo(244f);
                Assert.IsTrue(session.bubbles.IsCarrying); Assert.Less(session.side.transform.position.x, leaf.bounds.max.x);
                Snapshot("above closed door"); yield return Press(Key.Space);
                Assert.IsFalse(session.bubbles.IsCarrying);
                yield return WaitFor(() => session.side.Grounded, "After Space the child must land on the closed door top.");
                yield return Frames(6); // Ground probing becomes true before the capsule finishes its final few centimetres.
                Assert.AreSame(leaf, session.side.SupportCollider);
                Assert.AreEqual(leaf.bounds.max.y, session.side.transform.position.y, .08f);
                Snapshot("door top"); yield return WalkTo(245.5f);
                yield return WaitFor(() => session.side.Grounded, "The child must land on the real square.");
                yield return Frames(6);
                Assert.AreEqual(2f, session.side.transform.position.y, .08f);
                Snapshot("square top"); yield return WalkTo(245.9f);
                Assert.Less(session.side.transform.position.x, floor.bounds.max.x,
                    "x >= 246 is a void, not ground on which to claim a successful bypass.");
                // Descend LEFT into the exposed strip which is still to the RIGHT of Door_B.
                // Walking right from the square's edge would enter the first bubble gap.
                yield return WalkTo(244.55f);
                yield return WaitFor(() => session.side.Grounded && session.side.transform.position.y < 1.1f,
                    "The final descent must land safely on the original door platform.");
                yield return Frames(4);
                Assert.AreSame(floor, session.side.SupportCollider);
                Assert.Greater(session.side.transform.position.x, leaf.bounds.max.x + .25f);
                Assert.AreEqual(1f, session.side.transform.position.y, .08f);
                Assert.AreEqual(0, session.side.Air.JumpsUsed);
                Assert.LessOrEqual(largestObservedLandingDrop, session.Profile.safeDrop);
                Observe(); Snapshot("stable original ground right of still-closed door");
            }
            finally
            {
                requestedKeys = new Key[0];
                TestContext.WriteLine("[Door_B isolated bypass diagnostic]\n" + journal);
            }
        }

        [UnityTest] public IEnumerator NpcKeepsWandWhileRequiredSwitchesAreClosed_InteractionIsolationOnly()
        {
            FaceMirror(); session.EnterSide();
            yield return WaitFor(() => !session.IsTransitioning, "Normal mirror entry must finish.");
            var npc = level.GetComponentInChildren<LevelGoal>();
            Assert.IsTrue(npc.requiredSwitches.All(s => !s.IsOn));
            var controller = session.side.GetComponent<CharacterController>();
            // Explicitly NOT route evidence: isolate the real E/NPC interaction at its authored location.
            session.side.Teleport(npc.InteractionPosition - Vector3.up * controller.center.y * session.side.transform.lossyScale.y
                + Vector3.left * .8f);
            yield return Frames(2);
            Assert.AreSame(npc, session.sideInteractor.RefreshTarget()); yield return Press(Key.E);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("bubble_wand"));
            Assert.IsFalse(npc.RequirementsMet(session)); Assert.IsFalse(npc.IsComplete);
            Assert.IsTrue(session.State.CanUse("bubble_wand"));
            StringAssert.Contains("Open both linked doors",session.Message);
            session.checkpoints.ResetCurrentPuzzle();
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("bubble_wand"));
            TestContext.WriteLine("NPC isolation only: E preserves the wand while switch requirements remain false. " +
                "The NPC teleport does not establish natural reachability or a complete-route softlock.");
        }
    }
}
