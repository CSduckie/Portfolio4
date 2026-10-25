using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class StudentGoalPlayTests
    {
        private GameSession session;
        private GameObject fixture;
        private StudentLevelGoal goal;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.room.enabled = false;
            session.side.enabled = false;
            session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            fixture = new GameObject("StudentGoal_TestFixture");
            fixture.transform.position = session.side.transform.position + Vector3.up * .8f;
            goal = fixture.AddComponent<StudentLevelGoal>();
            goal.session = session;
            session.sideInteractor.targets = new SideInteractable[] { goal };
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }

        private Transform Destination(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(fixture.transform);
            go.transform.position = session.checkpoints.stageSpawns[(int)LifeAge.Student].position + Vector3.right * 3;
            return go.transform;
        }
        private LevelSwitch Switch(string name)
        {
            var target = new GameObject(name);
            target.transform.SetParent(fixture.transform);
            var doorObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            doorObject.transform.SetParent(fixture.transform);
            doorObject.transform.position = session.side.transform.position + Vector3.right * 8 + Vector3.up;
            var door = doorObject.AddComponent<LockedDoor>();
            door.session = session;
            var control = target.AddComponent<LevelSwitch>();
            control.session = session; control.ageMask = 2; control.doors = new[] { door };
            return control;
        }

        [UnityTest] public IEnumerator DeliveryNeedsOwnedConsoleAndAValidSideInteraction()
        {
            Assert.AreEqual(2, goal.ageMask);
            Assert.IsFalse(goal.advanceToAdult);
            Assert.IsFalse(session.sideInteractor.InteractNearest());
            Assert.IsFalse(goal.IsComplete);
            Assert.IsTrue(session.State.Acquire(goal.itemId));
            session.CompleteTransition(WorldMode.Room);
            Assert.IsFalse(goal.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(goal.itemId));
            session.CompleteTransition(WorldMode.Side);
            goal.enabled = false;
            Assert.IsFalse(session.sideInteractor.InteractNearest());
            goal.enabled = true;
            session.side.Teleport(fixture.transform.position + Vector3.right * 10);
            Assert.IsFalse(session.sideInteractor.InteractNearest());
            Assert.IsFalse(goal.IsComplete);
            yield return null;
        }

        [UnityTest] public IEnumerator HandInCompletesOnceRemovesConsoleAndSurvivesPuzzleReset()
        {
            Assert.IsTrue(session.State.Acquire(goal.itemId));
            Assert.IsTrue(goal.RequirementsMet(session));
            Assert.IsTrue(session.sideInteractor.InteractNearest());
            Assert.IsTrue(goal.IsComplete);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item(goal.itemId));
            Assert.IsFalse(session.State.CanUse(goal.itemId));
            Assert.IsFalse(session.State.Acquire(goal.itemId));
            Assert.IsFalse(goal.TryInteract(session));
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            Assert.IsEmpty(session.State.GrowthNodes);
            session.checkpoints.ResetCurrentPuzzle();
            Assert.IsTrue(goal.IsComplete);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item(goal.itemId));
            Assert.IsFalse(session.State.Acquire(goal.itemId));
            yield return null;
        }

        [UnityTest] public IEnumerator AllConfiguredSwitchesMustBeReadyBeforeConsoleIsConsumed()
        {
            var first = Switch("FirstSwitch");
            var second = Switch("SecondSwitch");
            goal.requiredSwitches = new[] { first, second };
            session.State.Acquire(goal.itemId);
            Assert.IsFalse(goal.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(goal.itemId));
            Assert.IsTrue(first.TryInteract(session));
            Assert.IsFalse(goal.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(goal.itemId));
            Assert.IsFalse(goal.IsComplete);
            Assert.IsTrue(second.TryInteract(session));
            Assert.IsTrue(goal.TryInteract(session));
            Assert.IsTrue(goal.IsComplete);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item(goal.itemId));
            yield return null;
        }

        [UnityTest] public IEnumerator AdultGrowthRejectsPlaceholderSpawnThenUsesOnlyTheExplicitAdultSlot()
        {
            session.State.Acquire(goal.itemId);
            goal.advanceToAdult = true;
            var spawns = session.checkpoints.stageSpawns;
            var original = (Transform[])spawns.Clone();
            spawns[(int)LifeAge.Adult] = spawns[(int)LifeAge.Student];
            Assert.IsFalse(goal.TryInteract(session), "A shared sandbox spawn must not send the player back to the start.");
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(goal.itemId));
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            Assert.IsFalse(goal.IsComplete);
            spawns[(int)LifeAge.Adult] = null;
            Assert.IsFalse(goal.TryInteract(session));
            goal.adultSpawn = Destination("ExplicitAdultSpawn");
            Assert.IsTrue(goal.TryInteract(session));
            Assert.AreEqual(LifeAge.Adult, session.State.Age);
            Assert.AreSame(goal.adultSpawn, spawns[(int)LifeAge.Adult]);
            Assert.Less(Vector3.Distance(goal.adultSpawn.position, session.side.transform.position), .001f);
            Assert.AreSame(original[(int)LifeAge.Child], spawns[(int)LifeAge.Child]);
            Assert.AreSame(original[(int)LifeAge.Student], spawns[(int)LifeAge.Student]);
            Assert.AreSame(original[(int)LifeAge.Elder], spawns[(int)LifeAge.Elder]);
            Assert.IsTrue(session.State.GrowthNodes.Contains(goal.growthNodeId));
            Assert.IsTrue(goal.IsComplete);
            Assert.IsFalse(goal.TryInteract(session));
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item(goal.itemId));
            yield return null;
        }

        [UnityTest] public IEnumerator ExistingDistinctAdultSpawnWorksWithoutAnOverride()
        {
            session.State.Acquire(goal.itemId);
            goal.advanceToAdult = true;
            var destination = Destination("ConfiguredAdultSpawn");
            session.checkpoints.stageSpawns[(int)LifeAge.Adult] = destination;
            Assert.IsNull(goal.adultSpawn);
            Assert.IsTrue(goal.TryInteract(session));
            Assert.AreEqual(LifeAge.Adult, session.State.Age);
            Assert.Less(Vector3.Distance(destination.position, session.side.transform.position), .001f);
            Assert.IsTrue(goal.IsComplete);
            yield return null;
        }

        [UnityTest] public IEnumerator MissingGrowthNodeRejectsDeliveryWithoutChangingAdultSpawn()
        {
            session.State.Acquire(goal.itemId);
            goal.advanceToAdult = true;
            goal.adultSpawn = Destination("UnusedAdultSpawn");
            goal.growthNodeId = "";
            var before = session.checkpoints.stageSpawns[(int)LifeAge.Adult];
            Assert.IsFalse(goal.TryInteract(session));
            Assert.AreSame(before, session.checkpoints.stageSpawns[(int)LifeAge.Adult]);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(goal.itemId));
            Assert.IsFalse(goal.IsComplete);
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            yield return null;
        }
    }
}
