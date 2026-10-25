using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class StageTransferPlayTests
    {
        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
        }
        [TearDown] public void Cleanup() { StageTransfer.Clear(); }

        [Test] public void SessionClonePreservesOwnedDeliveredAndCompletionWithoutAliasingOrDuplicateItems()
        {
            var original = new SessionState(LifeAge.Adult);
            original.Acquire("lighter"); original.Deliver("lighter"); original.Acquire("baseball_bat");
            original.CompletedPuzzles.Add("adult_glass"); original.GrowthNodes.Add("student_complete");
            var copy = original.Clone();
            Assert.AreEqual(ItemStatus.Delivered, copy.Item("lighter"));
            Assert.IsFalse(copy.Acquire("lighter")); Assert.IsFalse(copy.Acquire("baseball_bat"));
            Assert.AreEqual(1, copy.OwnedItems.Count);
            copy.Deliver("baseball_bat"); copy.CompletedPuzzles.Add("adult_boss");
            Assert.AreEqual(ItemStatus.Owned, original.Item("baseball_bat"));
            Assert.IsFalse(original.CompletedPuzzles.Contains("adult_boss"));
            Assert.IsTrue(copy.CompletedPuzzles.Contains("adult_glass")); Assert.IsTrue(copy.GrowthNodes.Contains("student_complete"));
        }

        [UnityTest] public IEnumerator InvalidSceneDestinationLeavesStudentAgeInventoryAndCompletionUntouched()
        {
            var session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            var value = new GameObject("InvalidDestinationGoal");
            var goal = value.AddComponent<StudentLevelGoal>(); goal.session = session;
            goal.advanceToAdult = true; goal.nextSceneName = "Missing_Adult_Scene_Test";
            session.State.Acquire(goal.itemId);
            Assert.IsFalse(goal.TryInteract(session));
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(goal.itemId));
            Assert.IsFalse(goal.IsComplete); Assert.IsFalse(StageTransfer.HasPending); Assert.IsFalse(session.IsChangingScene);
            Object.Destroy(value);
            yield return null;
        }

        [UnityTest] public IEnumerator StudentToAdultSceneHandoffPreservesMissingAndDeliveredItemsInsteadOfApplyingFreshDefaults()
        {
            var source = Object.FindFirstObjectByType<GameSession>();
            source.enabled = source.side.enabled = source.room.enabled = false;
            source.CompleteTransition(WorldMode.Side);
            source.State.Acquire("baseball_bat"); source.State.Acquire("lighter"); source.State.Deliver("lighter");
            source.State.Acquire("game_console"); source.State.CompletedPuzzles.Add("transfer_fixture");
            Assert.AreEqual(ItemStatus.Available, source.State.Item("suitcase"));
            var value = new GameObject("SceneTransferGoal");
            var goal = value.AddComponent<StudentLevelGoal>(); goal.session = source;
            goal.advanceToAdult = true; goal.nextSceneName = "Level03";
            Assert.IsTrue(StageTransfer.CanLoad(goal.nextSceneName), "Level03 must be enabled in build settings.");
            Assert.IsTrue(goal.TryInteract(source));
            Assert.IsTrue(source.IsChangingScene); Assert.IsFalse(source.SideInputActive);
            Assert.AreEqual(ItemStatus.Owned, source.State.Item("game_console"), "The outgoing model and state stay unchanged until the iris closes.");
            float deadline = Time.realtimeSinceStartup + 15;
            while (SceneManager.GetActiveScene().name != "Level03" && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual("Level03", SceneManager.GetActiveScene().name);
            yield return null;
            var destination = Object.FindFirstObjectByType<GameSession>();
            Assert.IsTrue(destination.ReceivedStageTransfer); Assert.IsFalse(StageTransfer.HasPending);
            Assert.AreEqual(LifeAge.Adult, destination.State.Age);
            Assert.AreEqual(WorldMode.Side, destination.State.Mode);
            Assert.AreEqual(ItemStatus.Owned, destination.State.Item("baseball_bat"));
            Assert.AreEqual(ItemStatus.Delivered, destination.State.Item("lighter"));
            Assert.AreEqual(ItemStatus.Delivered, destination.State.Item("game_console"));
            Assert.AreEqual(ItemStatus.Available, destination.State.Item("suitcase"), "Fresh-entry defaults must not replace missing transferred items.");
            Assert.IsTrue(destination.State.CompletedPuzzles.Contains("transfer_fixture"));
            Assert.IsTrue(destination.State.CompletedPuzzles.Contains("student_level_02"));
            Assert.IsTrue(destination.State.GrowthNodes.Contains("student_level_02_complete"));
            Assert.AreEqual(destination.State.OwnedItems.Count, destination.State.OwnedItems.Distinct().Count());
            while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(StageSceneTransition.Active);
        }

        [UnityTest] public IEnumerator MissingInheritedItemsBlockHandoffBeforeDeliveryAndOwningThemEnablesTheTransfer()
        {
            var source = Object.FindFirstObjectByType<GameSession>();
            source.enabled = source.side.enabled = source.room.enabled = false;
            source.CompleteTransition(WorldMode.Side);
            var value = new GameObject("InventoryGatedTransferGoal");
            var goal = value.AddComponent<StudentLevelGoal>(); goal.session = source;
            goal.advanceToAdult = true; goal.nextSceneName = "Level03";
            goal.requiredInventoryIds = new[] { "baseball_bat", "lighter", "suitcase" };
            source.State.Acquire("game_console");
            Assert.IsFalse(goal.RequirementsMet(source)); Assert.IsFalse(goal.TryInteract(source));
            StringAssert.Contains("baseball bat", goal.GetPrompt(source));
            StringAssert.Contains("lighter", source.Message);
            Assert.AreEqual(ItemStatus.Owned, source.State.Item("game_console"));
            Assert.AreEqual(LifeAge.Student, source.State.Age); Assert.IsFalse(goal.IsComplete);
            Assert.IsFalse(StageTransfer.HasPending); Assert.IsFalse(source.IsChangingScene);
            source.State.Acquire("baseball_bat"); source.State.Acquire("lighter");
            Assert.IsFalse(goal.TryInteract(source)); StringAssert.Contains("suitcase", goal.GetPrompt(source));
            Assert.AreEqual(ItemStatus.Owned, source.State.Item("game_console"));
            source.State.Acquire("suitcase");
            Assert.IsTrue(goal.RequirementsMet(source)); Assert.IsTrue(goal.TryInteract(source));
            float deadline = Time.realtimeSinceStartup + 15;
            while (SceneManager.GetActiveScene().name != "Level03" && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual("Level03", SceneManager.GetActiveScene().name);
            yield return null;
            var destination = Object.FindFirstObjectByType<GameSession>();
            Assert.IsTrue(destination.ReceivedStageTransfer);
            foreach (var id in new[] { "baseball_bat", "lighter", "suitcase" })
                Assert.AreEqual(ItemStatus.Owned, destination.State.Item(id));
            Assert.AreEqual(ItemStatus.Delivered, destination.State.Item("game_console"));
            while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(StageSceneTransition.Active);
        }

        [UnityTest] public IEnumerator FreshAdultSceneEntryReceivesConfiguredInheritanceExactlyOnce()
        {
            yield return SceneManager.LoadSceneAsync("Level03");
            yield return null;
            var session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsFalse(session.ReceivedStageTransfer);
            Assert.AreEqual(LifeAge.Adult, session.State.Age);
            foreach (var id in new[] { "lighter", "baseball_bat", "suitcase", "game_console" })
                Assert.AreEqual(ItemStatus.Owned, session.State.Item(id), "Direct entry inheritance: " + id);
            Assert.AreEqual(session.State.OwnedItems.Count, session.State.OwnedItems.Distinct().Count());
        }
    }
}
