using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class ElderProgressPlayTests
    {
        private GameSession session;
        private GameObject fixture;
        private Vector3 feet;
        private Vector3 Origin { get { return SideInteractor.InteractionOrigin(session); } }

        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.sideInteractor.enabled = session.checkpoints.interactor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            fixture = new GameObject("ElderProgress_Fixture");
            feet = new Vector3(1400, .06f, 60);
            var floor = ObjectAt("SafeFixtureFloor", new Vector3(feet.x, -.1f, feet.z), true);
            floor.transform.localScale = new Vector3(40, .2f, 4);
            session.side.Teleport(feet);
            session.checkpoints.SetCheckpoint(feet, "elder_progress_fixture");
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            StageTransfer.Clear();
            if (session != null)
            {
                typeof(GameSession).GetProperty(nameof(GameSession.MenuOpen)).SetValue(session, false);
                session.CancelAdultOperations();
            }
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }

        private GameObject ObjectAt(string name, Vector3 position, bool solid = false)
        {
            var value = solid ? GameObject.CreatePrimitive(PrimitiveType.Cube) : new GameObject(name);
            value.name = name;
            value.transform.SetParent(fixture.transform);
            value.transform.position = position;
            return value;
        }

        private void BecomeAdult()
        {
            Assert.IsTrue(session.State.TryGrow(LifeAge.Student, "elder_fixture_adult"));
            session.side.ApplyProfile();
        }

        private void BecomeElder()
        {
            if (session.State.Age == LifeAge.Student) BecomeAdult();
            Assert.IsTrue(session.State.TryGrow(LifeAge.Adult, "elder_fixture_elder"));
            session.side.ApplyProfile();
        }

        private ElderLighterHandover Handover()
        {
            var value = ObjectAt("ElderLighterHandover", Origin + Vector3.right).AddComponent<ElderLighterHandover>();
            value.session = session;
            return value;
        }

        private void AssertLighterDelivered(ElderLighterHandover handover)
        {
            Assert.IsTrue(handover.IsComplete);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("lighter"));
            Assert.IsFalse(session.State.CanUse("lighter"));
            Assert.IsFalse(session.State.Acquire("lighter"), "A permanent elder hand-in cannot be reacquired.");
            CollectionAssert.DoesNotContain(session.State.OwnedItems, "lighter");
        }

        [UnityTest] public IEnumerator ElderHandoverConsumesLighterOnceAcrossResetRespawnAndRoomReturn()
        {
            BecomeElder();
            var handover = Handover();
            Assert.IsFalse(handover.TryInteract(session), "The handover requires the inherited lighter.");
            Assert.IsTrue(session.State.Acquire("lighter"));
            Assert.IsTrue(session.State.Acquire("baseball_bat"));
            Assert.IsTrue(handover.TryInteract(session));
            AssertLighterDelivered(handover);
            Assert.IsFalse(handover.CanInteract(session));
            Assert.IsFalse(handover.TryInteract(session));

            session.checkpoints.ResetCurrentPuzzle();
            AssertLighterDelivered(handover);
            int respawns = session.checkpoints.RespawnCount;
            session.checkpoints.Respawn("Elder handover persistence test");
            Assert.AreEqual(respawns + 1, session.checkpoints.RespawnCount);
            AssertLighterDelivered(handover);

            session.CompleteTransition(WorldMode.Room);
            AssertLighterDelivered(handover);
            session.CompleteTransition(WorldMode.Side);
            AssertLighterDelivered(handover);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("baseball_bat"), "The hand-in affects only the lighter.");
            Assert.IsFalse(handover.TryInteract(session));
            yield return null;
        }

        [UnityTest] public IEnumerator ElderHandoverRejectsWrongAgeRemoteRoomAndPauseWithoutConsumingLighter()
        {
            BecomeAdult();
            var handover = Handover();
            session.State.Acquire("lighter");
            Assert.IsFalse(handover.TryInteract(session), "The adult stage must keep its lighter.");
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            BecomeElder();

            handover.transform.position = Origin + Vector3.right * 10;
            Assert.IsFalse(handover.TryInteract(session));
            handover.transform.position = Origin + Vector3.right;
            session.CompleteTransition(WorldMode.Room);
            Assert.IsFalse(handover.TryInteract(session));
            session.CompleteTransition(WorldMode.Side);
            typeof(GameSession).GetProperty(nameof(GameSession.MenuOpen)).SetValue(session, true);
            Assert.IsFalse(handover.TryInteract(session));
            Assert.IsFalse(handover.IsComplete);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            typeof(GameSession).GetProperty(nameof(GameSession.MenuOpen)).SetValue(session, false);

            Assert.IsTrue(handover.TryInteract(session), "The same valid nearby interaction succeeds after unpausing.");
            AssertLighterDelivered(handover);
            yield return null;
        }

        [UnityTest] public IEnumerator ElderGoalRequiresEveryPuzzleAndCompletesOnceWithoutFurtherGrowth()
        {
            BecomeElder();
            var handover = Handover();
            var goal = ObjectAt("ElderGoal", Origin + Vector3.right).AddComponent<ElderLevelGoal>();
            goal.session = session;
            goal.requiredPuzzleIds = new[] { handover.puzzleId, "elder_hidden_route_fixture" };
            Assert.IsFalse(goal.RequirementsMet(session));
            Assert.IsFalse(goal.TryInteract(session));
            Assert.IsFalse(goal.IsComplete);
            session.State.Acquire("lighter");
            Assert.IsTrue(handover.TryInteract(session));
            Assert.IsFalse(goal.TryInteract(session), "The lighter alone does not bypass the remaining route requirement.");
            session.State.CompletedPuzzles.Add("elder_hidden_route_fixture");
            int growthCount = session.State.GrowthNodes.Count;
            int completedCount = session.State.CompletedPuzzles.Count;
            Assert.IsTrue(goal.RequirementsMet(session));
            Assert.IsTrue(goal.TryInteract(session));
            Assert.IsTrue(goal.IsComplete);
            Assert.AreEqual(LifeAge.Elder, session.State.Age);
            Assert.AreEqual(growthCount, session.State.GrowthNodes.Count);
            Assert.AreEqual(completedCount + 1, session.State.CompletedPuzzles.Count);
            Assert.IsFalse(goal.TryInteract(session));
            session.checkpoints.ResetCurrentPuzzle();
            Assert.IsTrue(goal.IsComplete);
            Assert.IsFalse(goal.TryInteract(session));
            Assert.AreEqual(completedCount + 1, session.State.CompletedPuzzles.Count);
            AssertLighterDelivered(handover);
            yield return null;
        }

        [UnityTest] public IEnumerator InvalidElderSceneCannotCommitAdultGoalGrowthInventoryOrCompletion()
        {
            BecomeAdult();
            var boss = ObjectAt("AdultBoss", Origin + Vector3.right).AddComponent<AdultBossInteraction>();
            boss.session = session;
            session.State.Acquire("lighter");
            Assert.IsTrue(boss.TryInteract(session));
            var goal = ObjectAt("AdultGoal", Origin + Vector3.right).AddComponent<AdultLevelGoal>();
            goal.session = session; goal.boss = boss;
            goal.advanceToElder = true;
            goal.nextSceneName = "__ElderSceneThatIsNotInBuildSettings__";
            goal.elderSpawn = ObjectAt("UnusedSameSceneArrival", feet + Vector3.right * 10).transform;
            var state = session.State;
            var before = state.Clone();
            Vector3 position = session.side.transform.position;

            Assert.IsFalse(StageTransfer.CanLoad(goal.nextSceneName));
            Assert.IsFalse(goal.RequirementsMet(session));
            Assert.IsFalse(goal.TryInteract(session));
            Assert.AreSame(state, session.State);
            Assert.AreEqual(LifeAge.Adult, session.State.Age);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            CollectionAssert.AreEqual(before.OwnedItems, session.State.OwnedItems);
            CollectionAssert.AreEquivalent(before.CompletedPuzzles, session.State.CompletedPuzzles);
            CollectionAssert.AreEquivalent(before.GrowthNodes, session.State.GrowthNodes);
            Assert.IsFalse(goal.IsComplete);
            Assert.IsFalse(session.State.GrowthNodes.Contains(goal.growthNodeId));
            Assert.IsFalse(session.IsChangingScene);
            Assert.IsFalse(StageTransfer.HasPending);
            Assert.IsNull(StageSceneTransition.Active);
            Assert.AreEqual(position, session.side.transform.position);
            Assert.AreEqual("Level2Test", SceneManager.GetActiveScene().name);
            yield return null;
        }

        [UnityTest] public IEnumerator MouseNeedsExplicitElderPermissionAndOwnedMouseWhileStillRejectingStudents()
        {
            var mouse = session.gameObject.AddComponent<AdultMouseController>();
            mouse.session = session; session.adultMouse = mouse;
            int defaultMask = mouse.allowedAgeMask;
            var block = ObjectAt("ElderDraggableRamp", Origin + Vector3.right * 4, true).AddComponent<AdultDraggableBlock>();
            block.session = session; block.showOutline = false; block.gravity = 0;
            mouse.targets = new[] { block };
            Assert.IsTrue(session.State.Acquire("mouse"));
            mouse.allowedAgeMask = 8;
            Assert.IsFalse(mouse.TryBeginDrag(block), "Explicit elder permission must not allow student input.");
            BecomeElder();
            mouse.allowedAgeMask = defaultMask;
            Assert.AreEqual(4, defaultMask);
            Assert.IsFalse(mouse.TryBeginDrag(block), "Existing adult scenes must not silently authorize elder dragging.");
            mouse.allowedAgeMask = 8;
            Assert.IsTrue(session.State.ReturnToWorld("mouse"));
            Assert.IsFalse(mouse.TryBeginDrag(block), "The elder still needs the inherited mouse item.");
            Assert.IsTrue(session.State.Acquire("mouse"));

            Vector3 source = block.transform.position;
            Vector3 destination = source + Vector3.right * 2;
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(destination, false));
            Assert.AreEqual(source, block.transform.position);
            Assert.IsTrue(mouse.TryRelease());
            Assert.Less(Vector3.Distance(destination, block.transform.position), .001f);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("mouse"));
            Assert.AreEqual(LifeAge.Elder, session.State.Age);
            yield return null;
        }
    }
}
