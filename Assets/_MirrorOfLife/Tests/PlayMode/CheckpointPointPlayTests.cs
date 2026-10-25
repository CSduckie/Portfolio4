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
    public sealed class CheckpointPointPlayTests
    {
        private const string PrefabPath = "Assets/_MirrorOfLife/Prefabs/World/PF_Checkpoint.prefab";
        private const float PlaneZ = 70f;
        private const float Step = 0.02f;
        private GameSession session;
        private GameObject fixture;
        private GameTuning originalTuning;
        private GameTuning testTuning;
        private Keyboard keyboard;
        private Key[] requestedKeys = new Key[0];
        private int inputFrames;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.room.enabled = false;
            session.side.enabled = false;
            originalTuning = session.tuning;
            testTuning = Object.Instantiate(originalTuning);
            session.tuning = testTuning;
            fixture = new GameObject("CheckpointPoint_TestFixture");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "IsolatedFloor";
            floor.transform.SetParent(fixture.transform);
            floor.transform.position = new Vector3(3f, -0.5f, PlaneZ);
            floor.transform.localScale = new Vector3(24f, 1f, 6f);
            floor.GetComponent<Collider>().sharedMaterial = session.side.GetComponent<CharacterController>().sharedMaterial;
            session.side.Teleport(new Vector3(-6f, 0.06f, PlaneZ));
            Physics.SyncTransforms();
            yield return null;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput;
            InputSystem.onAfterUpdate -= SelectKeyboard;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            if (session != null)
            {
                if (session.transition != null && session.IsTransitioning) session.transition.enabled = false;
                session.tuning = originalTuning;
            }
            if (fixture != null) Object.Destroy(fixture);
            if (testTuning != null) Object.Destroy(testTuning);
            yield return null;
        }

        private CheckpointPoint Point(string name, float x)
        {
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(asset, "The reusable checkpoint prefab must exist before these tests run.");
            Assert.IsTrue(UnityEditor.EditorUtility.IsPersistent(asset));
            var template = asset.GetComponent<CheckpointPoint>();
            Assert.IsNotNull(template);
            Assert.IsNull(template.session, "A prefab dragged into another map must not retain a scene-session reference.");
            var instance = Object.Instantiate(asset, fixture.transform);
            instance.name = name;
            instance.transform.position = new Vector3(x, 0f, PlaneZ);
            var point = instance.GetComponent<CheckpointPoint>();
            Assert.IsNotNull(point.respawnPoint);
            Assert.AreEqual("RespawnPoint", point.respawnPoint.name);
            Assert.AreEqual(new Vector3(0f, 0.06f, 0f), point.respawnPoint.localPosition);
            Assert.IsTrue(point.requireGrounded);
            Assert.AreEqual(15, point.ageMask);
            var volume = point.GetComponent<BoxCollider>();
            Assert.IsNotNull(volume);
            Assert.IsTrue(volume.isTrigger, "The checkpoint volume must not obstruct platform movement.");
            Assert.IsTrue(instance.GetComponentsInChildren<Collider>(true).All(c => c == volume),
                "Placeholder checkpoint visuals must not add solids in the player's path.");
            Physics.SyncTransforms();
            return point;
#else
            throw new System.InvalidOperationException("Checkpoint prefab acceptance requires the Unity Editor.");
#endif
        }

        private void EnterSideImmediately()
        {
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(session.SideInputActive);
        }

        private void StandAt(Vector3 feet)
        {
            session.side.Teleport(feet);
            session.side.Tick(0f, false, Step);
            Assert.IsTrue(session.side.Grounded, "The isolated test floor must support Jay before checkpoint entry.");
        }

        private IEnumerator Observe()
        {
            // CheckpointPoint evaluates in LateUpdate rather than through a directly invoked test method.
            yield return null;
            yield return null;
        }

        private void AssertCheckpoint(CheckpointPoint point)
        {
            Assert.IsTrue(point.IsActivated);
            Assert.Less(Vector3.Distance(point.RespawnPosition, session.checkpoints.CurrentPosition), 0.0001f);
        }

        [UnityTest] public IEnumerator RealPrefabResolvesSessionAndUsesConfiguredSafeChildAndPuzzle()
        {
            var point = Point("CustomCheckpoint", 0f);
            point.respawnPoint.localPosition = new Vector3(0.35f, 0.06f, 0f);
            point.useCurrentPuzzle = false;
            point.puzzleId = "custom_map_puzzle";
            EnterSideImmediately();
            StandAt(new Vector3(0f, 0.06f, PlaneZ));
            yield return Observe();
            AssertCheckpoint(point);
            Assert.AreEqual(1, point.ActivationCount);
            Assert.AreEqual("custom_map_puzzle", session.checkpoints.CurrentPuzzle);
            StandAt(new Vector3(0.2f, 0.06f, PlaneZ));
            yield return Observe();
            Assert.AreEqual(1, point.ActivationCount, "Standing inside one volume must not repeatedly register it.");
            int respawns = session.checkpoints.RespawnCount;
            session.side.Teleport(new Vector3(8f, 2f, PlaneZ));
            session.checkpoints.Respawn("Checkpoint prefab acceptance");
            Assert.AreEqual(respawns + 1, session.checkpoints.RespawnCount);
            Assert.Less(Vector3.Distance(point.respawnPoint.position, session.side.transform.position), 0.0001f);
            yield return null;
        }

        [UnityTest] public IEnumerator LeavingAndReenteringEarlierPointMakesItLatestAgain()
        {
            var first = Point("Checkpoint_A", 0f);
            var second = Point("Checkpoint_B", 4f);
            EnterSideImmediately();
            StandAt(new Vector3(0f, 0.06f, PlaneZ));
            yield return Observe();
            AssertCheckpoint(first);
            StandAt(new Vector3(4f, 0.06f, PlaneZ));
            yield return Observe();
            AssertCheckpoint(second);
            Assert.AreEqual(1, first.ActivationCount);
            Assert.AreEqual(1, second.ActivationCount);
            StandAt(new Vector3(0f, 0.06f, PlaneZ));
            yield return Observe();
            AssertCheckpoint(first);
            Assert.AreEqual(2, first.ActivationCount, "A -> B -> A must restore A as the nearest visited checkpoint.");
            session.side.Teleport(new Vector3(8f, 2f, PlaneZ));
            session.checkpoints.Respawn("Return to the latest checkpoint");
            Assert.Less(Vector3.Distance(first.RespawnPosition, session.side.transform.position), 0.0001f);
            yield return null;
        }

        [UnityTest] public IEnumerator UnsafeElderFallReturnsToLatestPointWithoutUndoingProgress()
        {
            while (session.State.Age < LifeAge.Elder)
                Assert.IsTrue(session.Advance(session.State.Age, "checkpoint-growth-" + session.State.Age));
            Assert.IsTrue(session.State.Acquire("bubble_wand"));
            Assert.IsTrue(session.State.Deliver("bubble_wand"));
            session.State.CompletedPuzzles.Add("finished_before_checkpoint");
            var growth = session.State.GrowthNodes.ToArray();
            var door = Object.FindFirstObjectByType<LockedDoor>();
            Assert.IsNotNull(door);
            Assert.IsTrue(door.TrySetOpen(true, session));
            session.checkpoints.SetCheckpoint(new Vector3(-6f, 0.06f, PlaneZ), "unfinished_after_growth");
            var first = Point("ElderCheckpoint_A", 0f);
            var latest = Point("ElderCheckpoint_B", 4f);
            EnterSideImmediately();
            StandAt(new Vector3(0f, 0.06f, PlaneZ));
            yield return Observe();
            AssertCheckpoint(first);
            StandAt(new Vector3(4f, 0.06f, PlaneZ));
            yield return Observe();
            AssertCheckpoint(latest);
            Assert.AreEqual("unfinished_after_growth", session.checkpoints.CurrentPuzzle,
                "A default checkpoint must keep the map's current puzzle-reset scope.");
            int respawns = session.checkpoints.RespawnCount;
            session.side.Teleport(new Vector3(8f, session.Profile.safeDrop + 2.2f, PlaneZ));
            for (int i = 0; i < 200 && session.checkpoints.RespawnCount == respawns; i++)
                session.side.Tick(0f, false, Step);
            Assert.AreEqual(respawns + 1, session.checkpoints.RespawnCount);
            Assert.Greater(session.side.LastLandingDrop, session.Profile.safeDrop);
            Assert.Less(Vector3.Distance(latest.RespawnPosition, session.side.transform.position), 0.0001f);
            Assert.AreEqual(LifeAge.Elder, session.State.Age);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("bubble_wand"));
            CollectionAssert.AreEquivalent(growth, session.State.GrowthNodes);
            Assert.IsTrue(session.State.CompletedPuzzles.Contains("finished_before_checkpoint"));
            Assert.IsTrue(door.IsOpen, "Death must not close an already opened door.");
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

        private IEnumerator PressEscape()
        {
            requestedKeys = new[] { Key.Escape };
            int target = inputFrames + 2;
            float deadline = Time.realtimeSinceStartup + 5f;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target);
            requestedKeys = new Key[0];
            target = inputFrames + 2;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target);
        }

        private IEnumerator WaitForCrossing()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (session.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);
        }

        [UnityTest] public IEnumerator RoomMenuAndBothCrossingDirectionsCannotActivateCheckpoint()
        {
            var point = Point("InputGatedCheckpoint", 0f);
            StandAt(new Vector3(0f, 0.06f, PlaneZ));
            yield return Observe();
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            Assert.AreEqual(0, point.ActivationCount);
            testTuning.mirrorAlignSeconds = 0.4f;
            testTuning.mirrorTravelSeconds = 0.8f;
            testTuning.mirrorRevealSeconds = 0.2f;
            session.EnterSide();
            Assert.IsTrue(session.IsTransitioning);
            yield return null;
            Assert.AreEqual(0, point.ActivationCount, "An entering camera animation must not record a checkpoint.");
            StandAt(new Vector3(-6f, 0.06f, PlaneZ));
            yield return WaitForCrossing();
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            keyboard = InputSystem.AddDevice<Keyboard>();
            requestedKeys = new Key[0];
            inputFrames = 0;
            InputSystem.onBeforeUpdate += PushInput;
            InputSystem.onAfterUpdate += SelectKeyboard;
            yield return null;
            yield return PressEscape();
            Assert.IsTrue(session.MenuOpen);
            StandAt(new Vector3(0f, 0.06f, PlaneZ));
            yield return Observe();
            Assert.AreEqual(0, point.ActivationCount, "Opening the menu must freeze checkpoint detection.");
            StandAt(new Vector3(-6f, 0.06f, PlaneZ));
            yield return PressEscape();
            Assert.IsFalse(session.MenuOpen);
            session.EnterRoom();
            Assert.IsTrue(session.IsTransitioning);
            StandAt(new Vector3(0f, 0.06f, PlaneZ));
            yield return null;
            Assert.AreEqual(0, point.ActivationCount, "An exiting camera animation must not record a checkpoint.");
            StandAt(new Vector3(-6f, 0.06f, PlaneZ));
            yield return WaitForCrossing();
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            session.EnterSide();
            yield return WaitForCrossing();
            StandAt(new Vector3(0f, 0.06f, PlaneZ));
            yield return Observe();
            AssertCheckpoint(point);
            Assert.AreEqual(1, point.ActivationCount);
        }

        [UnityTest] public IEnumerator RotatedScaledPrefabUsesItsActualVolumeAndTransformedRespawn()
        {
            var point = Point("RotatedCheckpoint", 0f);
            point.requireGrounded = false;
            point.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            point.transform.localScale = new Vector3(2f, 1f, 0.35f);
            point.respawnPoint.localPosition = new Vector3(-0.25f, 0.06f, 0.15f);
            Physics.SyncTransforms();
            EnterSideImmediately();
            var volume = point.GetComponent<BoxCollider>();
            Bounds aabb = volume.bounds;
            var outside = new Vector3(aabb.max.x - 0.03f, 0.06f, aabb.max.z - 0.03f);
            Assert.IsTrue(aabb.Contains(outside), "The negative case deliberately lies inside the rotated volume's world AABB.");
            session.side.Teleport(outside);
            Assert.IsFalse(point.ContainsPlayer(session), "A rotated thin volume must reject the empty corners of its world AABB.");
            yield return Observe();
            Assert.AreEqual(0, point.ActivationCount);
            var inside = point.transform.TransformPoint(new Vector3(volume.center.x, 0.06f, volume.center.z));
            session.side.Teleport(inside);
            Assert.IsTrue(point.ContainsPlayer(session));
            yield return Observe();
            AssertCheckpoint(point);
            Assert.AreEqual(1, point.ActivationCount);
            Vector3 expected = point.transform.TransformPoint(new Vector3(-0.25f, 0.06f, 0.15f));
            Assert.Less(Vector3.Distance(expected, point.RespawnPosition), 0.0001f);
            session.checkpoints.Respawn("Scaled checkpoint acceptance");
            Assert.Less(Vector3.Distance(expected, session.side.transform.position), 0.0001f);
            yield return null;
        }

        [UnityTest] public IEnumerator GroundingBubbleAndAgeMaskPreventInvalidTouchThenAllowEligibleStudent()
        {
            var point = Point("EligibilityCheckpoint", 0f);
            EnterSideImmediately();
            session.side.Teleport(new Vector3(0f, 1f, PlaneZ));
            Assert.IsTrue(point.ContainsPlayer(session));
            Assert.IsFalse(session.side.Grounded);
            yield return Observe();
            Assert.AreEqual(0, point.ActivationCount, "Passing a marker in mid-air must not save an unsafe position by default.");
            StandAt(new Vector3(0f, 0.06f, PlaneZ));
            Assert.IsTrue(session.State.Acquire("bubble_wand"));
            Assert.IsTrue(session.bubbles.TryUse());
            Assert.IsTrue(session.bubbles.IsCarrying);
            Assert.IsTrue(point.requireGrounded);
            Assert.IsTrue(point.ContainsPlayer(session));
            yield return Observe();
            Assert.AreEqual(0, point.ActivationCount, "Default grounded checkpoints must reject bubble carriage.");
            session.bubbles.ClearBubble();
            point.requireGrounded = true;
            point.ageMask = 1 << (int)LifeAge.Student;
            StandAt(new Vector3(0f, 0.06f, PlaneZ));
            yield return Observe();
            Assert.AreEqual(0, point.ActivationCount, "A child must not activate a checkpoint restricted to students.");
            Assert.IsTrue(session.Advance(LifeAge.Child, "checkpoint-student"));
            StandAt(new Vector3(0f, 0.06f, PlaneZ));
            yield return Observe();
            AssertCheckpoint(point);
            Assert.AreEqual(1, point.ActivationCount);
            Assert.AreEqual(LifeAge.Student, session.State.Age);
        }
    }
}
