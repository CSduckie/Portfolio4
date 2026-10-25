using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class ElderStageTransferPlayTests
    {
        private GameSession source;
        private float previousTimeScale;

        [UnitySetUp] public IEnumerator Setup()
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level03");
            yield return null;
            source = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(source);
            DisableInput(source);
            source.CompleteTransition(WorldMode.Side);
            Assert.AreEqual(LifeAge.Adult, source.State.Age);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            StageTransfer.Clear();
            Time.timeScale = previousTimeScale;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            yield return null;
        }

        private static void DisableInput(GameSession session)
        {
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.sideInteractor.enabled = session.checkpoints.interactor.enabled = false;
        }

        private AdultLevelGoal PrepareAuthoredExit()
        {
            var goal = Object.FindObjectsByType<AdultLevelGoal>(FindObjectsSortMode.None)
                .Single(value => value.name == "AdultArrival");
            Assert.AreEqual("Level04", goal.nextSceneName);
            Assert.IsTrue(goal.advanceToElder);
            CollectionAssert.AreEquivalent(new[] { "baseball_bat", "lighter", "mouse" }, goal.requiredInventoryIds);
            Assert.IsNotNull(goal.boss);
            source.State.CompletedPuzzles.Add(goal.boss.puzzleId);
            goal.boss.RefreshFromState();
            foreach (string id in goal.requiredPuzzleIds) source.State.CompletedPuzzles.Add(id);
            foreach (string id in goal.requiredInventoryIds) source.State.Acquire(id);

            // Exercise the real endpoint interaction from its authored support, without replaying the full adult route.
            Vector3 approach = goal.InteractionPosition + Vector3.left * 1.2f;
            Physics.SyncTransforms();
            RaycastHit ground;
            Assert.IsTrue(Physics.Raycast(approach + Vector3.up * 2, Vector3.down, out ground,
                20f, source.side.groundMask, QueryTriggerInteraction.Ignore), "The authored adult exit needs a nearby supporting floor.");
            source.side.Teleport(ground.point + Vector3.up * .06f);
            for (int i = 0; i < 150 && !source.side.Grounded; i++) source.side.Tick(0, false, .01f);
            Assert.IsTrue(source.side.Grounded);
            Assert.Less(Vector3.Distance(SideInteractor.InteractionOrigin(source), goal.InteractionPosition), goal.interactionRadius);
            return goal;
        }

        [UnityTest] public IEnumerator AuthoredAdultExitRequiresBatLighterAndMouseBeforeStartingElderTransfer()
        {
            var goal = PrepareAuthoredExit();
            foreach (string missing in goal.requiredInventoryIds)
            {
                Assert.IsTrue(source.State.ReturnToWorld(missing));
                Assert.IsFalse(goal.RequirementsMet(source), "The production exit must require " + missing);
                Assert.IsFalse(goal.TryInteract(source));
                Assert.AreEqual(LifeAge.Adult, source.State.Age);
                Assert.IsFalse(goal.IsComplete);
                Assert.IsFalse(source.State.GrowthNodes.Contains(goal.growthNodeId));
                Assert.IsFalse(source.IsChangingScene);
                Assert.IsFalse(StageTransfer.HasPending);
                Assert.IsNull(StageSceneTransition.Active);
                Assert.IsTrue(source.State.Acquire(missing));
            }
            Assert.IsTrue(goal.RequirementsMet(source), "Restoring every inherited tool makes the real exit ready.");
            yield return null;
        }

        [UnityTest] public IEnumerator AuthoredAdultExitTransfersIndependentSnapshotToSafeElderArrivalWithoutEarlyCommit()
        {
            var goal = PrepareAuthoredExit();
            Assert.IsTrue(StageTransfer.CanLoad("Level04"), "Level04 must be enabled in build settings.");
            source.State.Acquire("student_weight_1");
            source.State.Acquire("game_console");
            Assert.IsTrue(source.State.Deliver("game_console"));
            source.State.ReturnToWorld("suitcase");
            source.State.CompletedPuzzles.Add("elder_transfer_existing_progress");
            string goalId = goal.goalId, growthNodeId = goal.growthNodeId;
            var original = source.State;
            var expected = original.Clone();
            int adultSceneHandle = source.gameObject.scene.handle;

            Assert.IsTrue(goal.TryInteract(source));
            Assert.IsNotNull(StageSceneTransition.Active);
            Assert.AreSame(original, source.State);
            Assert.AreEqual(adultSceneHandle, SceneManager.GetActiveScene().handle);
            Assert.AreEqual(LifeAge.Adult, original.Age, "Closing keeps the visible adult's current state until loading under black.");
            Assert.IsFalse(original.CompletedPuzzles.Contains(goalId));
            Assert.IsFalse(original.GrowthNodes.Contains(growthNodeId));
            CollectionAssert.AreEqual(expected.OwnedItems, original.OwnedItems);
            Assert.AreEqual(ItemStatus.Owned, original.Item("lighter"));
            Assert.IsTrue(source.IsChangingScene);
            Assert.IsFalse(source.SideInputActive);
            Assert.IsFalse(goal.TryInteract(source), "Repeated exit input cannot enqueue a second transfer.");

            // Mutating the old state after dispatch must not alter the independently captured incoming inventory or progress.
            Assert.IsTrue(original.Deliver("mouse"));
            original.CompletedPuzzles.Add("elder_transfer_late_source_change");
            float deadline = Time.realtimeSinceStartup + 30f;
            while ((SceneManager.GetActiveScene().name != "Level04" || StageSceneTransition.Active != null) &&
                Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual("Level04", SceneManager.GetActiveScene().name);
            Assert.IsNull(StageSceneTransition.Active);
            yield return null;
            var destination = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(destination);
            DisableInput(destination);
            Assert.IsTrue(destination.HasStarted);
            Assert.IsTrue(destination.ReceivedStageTransfer);
            Assert.IsFalse(destination.IsChangingScene);
            Assert.IsFalse(StageTransfer.HasPending);
            Assert.AreNotSame(original, destination.State);
            Assert.AreEqual(LifeAge.Elder, destination.State.Age);
            Assert.AreEqual(WorldMode.Side, destination.State.Mode);
            Assert.IsTrue(destination.sideCamera.enabled);
            Assert.IsFalse(destination.roomCamera.enabled);
            CollectionAssert.AreEqual(expected.OwnedItems, destination.State.OwnedItems);
            foreach (string id in new[] { "baseball_bat", "lighter", "mouse", "student_weight_1" })
                Assert.AreEqual(ItemStatus.Owned, destination.State.Item(id), "Transferred inventory: " + id);
            Assert.AreEqual(ItemStatus.Delivered, destination.State.Item("game_console"));
            Assert.AreEqual(ItemStatus.Available, destination.State.Item("suitcase"), "Direct-entry defaults cannot replace transferred missing items.");
            Assert.IsTrue(destination.State.CompletedPuzzles.Contains(goalId));
            Assert.IsTrue(destination.State.GrowthNodes.Contains(growthNodeId));
            Assert.IsTrue(destination.State.CompletedPuzzles.Contains("elder_transfer_existing_progress"));
            Assert.IsFalse(destination.State.CompletedPuzzles.Contains("elder_transfer_late_source_change"));
            Assert.AreEqual(destination.State.OwnedItems.Count, destination.State.OwnedItems.Distinct().Count());
            Assert.AreEqual(LifeAge.Adult, original.Age);
            Assert.IsFalse(original.CompletedPuzzles.Contains(goalId));
            Assert.IsFalse(original.GrowthNodes.Contains(growthNodeId));

            Assert.AreSame(destination.tuning.ages[(int)LifeAge.Elder], destination.Profile);
            Assert.AreEqual(LifeAge.Elder, destination.Profile.age);
            Assert.AreEqual(0, destination.Profile.AllowedJumps);
            var arrival = destination.checkpoints.stageSpawns[(int)LifeAge.Elder];
            Assert.IsNotNull(arrival);
            int respawns = destination.checkpoints.RespawnCount;
            Assert.AreEqual(0, respawns, "The arriving actor must not fall back to another checkpoint.");
            for (int i = 0; i < 250 && !destination.side.Grounded; i++) destination.side.Tick(0, false, .01f);
            Assert.IsTrue(destination.side.Grounded, "The authored elder spawn must settle on solid support.");
            Assert.IsNotNull(destination.side.SupportCollider);
            Assert.AreEqual(arrival.position.x, destination.side.transform.position.x, .03f);
            Assert.AreEqual(arrival.position.z, destination.side.transform.position.z, .03f);
            Assert.Less(Mathf.Abs(arrival.position.y - destination.side.transform.position.y), .3f);
            Assert.AreEqual(respawns, destination.checkpoints.RespawnCount);
            Assert.IsFalse(destination.side.TryJump(), "The actual elder motor must reject jumping from safe ground.");
            Assert.AreEqual(0, destination.side.Air.JumpsUsed);

            destination.State.CompletedPuzzles.Add("elder_transfer_destination_only");
            Assert.IsFalse(original.CompletedPuzzles.Contains("elder_transfer_destination_only"));
            Assert.AreEqual(ItemStatus.Delivered, original.Item("mouse"));
            Assert.AreEqual(ItemStatus.Owned, destination.State.Item("mouse"));
        }
    }
}
