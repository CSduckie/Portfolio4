using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultProgressPlayTests
    {
        private GameSession session;
        private GameObject fixture;
        private Vector3 origin;

        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.sideInteractor.enabled = session.checkpoints.interactor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(session.State.TryGrow(LifeAge.Student, "adult_progress_fixture"));
            session.side.Teleport(new Vector3(1400, 0, 40));
            origin = SideInteractor.InteractionOrigin(session);
            fixture = new GameObject("AdultProgress_Fixture");
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            StageTransfer.Clear();
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }
        private GameObject ObjectAt(string name, Vector3 position, bool solid = false)
        {
            var value = solid ? GameObject.CreatePrimitive(PrimitiveType.Cube) : new GameObject(name);
            value.name = name; value.transform.SetParent(fixture.transform); value.transform.position = position;
            return value;
        }
        private AdultBossInteraction Boss()
        {
            var boss = ObjectAt("Boss", origin + Vector3.right).AddComponent<AdultBossInteraction>();
            boss.session = session;
            var barrier = ObjectAt("BossBarrier", origin + Vector3.right * 3, true);
            boss.blockerColliders = new[] { barrier.GetComponent<Collider>() };
            boss.blockingVisuals = new[] { barrier.GetComponent<Renderer>() };
            boss.stepAsidePoint = ObjectAt("BossAside", origin + Vector3.left * 3).transform;
            return boss;
        }
        private AdultLevelGoal Goal(AdultBossInteraction boss)
        {
            var goal = ObjectAt("AdultGoal", origin + Vector3.right).AddComponent<AdultLevelGoal>();
            goal.session = session; goal.boss = boss;
            return goal;
        }

        private AdultCompanyEntrance CompanyEntrance(string name)
        {
            var entrance = ObjectAt(name, origin + Vector3.right).AddComponent<AdultCompanyEntrance>();
            entrance.session = session; entrance.puzzleId = name;
            var door = ObjectAt(name + "_Door", origin + Vector3.right * 6, true).AddComponent<LockedDoor>();
            door.session = session; entrance.doors = new[] { door };
            return entrance;
        }

        [UnityTest] public IEnumerator CompanyEntranceAcceptsFreshOrAlreadyDeliveredConsoleAndGrantsOnlyOneKey()
        {
            var entrance = CompanyEntrance("FreshCompanyEntry");
            Assert.IsFalse(entrance.TryInteract(session));
            session.State.Acquire("game_console");
            Assert.IsTrue(entrance.TryInteract(session));
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("game_console"));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("company_key"));
            Assert.IsTrue(entrance.doors[0].IsOpen); Assert.IsTrue(entrance.IsComplete);
            Assert.IsFalse(entrance.TryInteract(session));
            var transferredEntry = CompanyEntrance("TransferredCompanyEntry");
            Assert.IsTrue(transferredEntry.TryInteract(session), "The student stage may have already accepted the console.");
            Assert.IsTrue(transferredEntry.doors[0].IsOpen);
            Assert.AreEqual(1, session.State.OwnedItems.Count, "An existing company key cannot be duplicated.");
            Assert.AreEqual(ItemStatus.Available, session.State.Item("lighter"), "The company entry never grants a lighter.");
            entrance.doors[0].TrySetOpen(false, session); entrance.RefreshFromState();
            Assert.IsTrue(entrance.doors[0].IsOpen, "Restoring completion restores the permanent entrance.");
            yield return null;
        }

        [UnityTest] public IEnumerator MisconfiguredCompanyDoorDoesNotConsumeConsoleOrGrantAKey()
        {
            var entrance = CompanyEntrance("InvalidCompanyEntry");
            session.State.Acquire("game_console"); entrance.doors = new LockedDoor[] { null };
            Assert.IsFalse(entrance.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("game_console"));
            Assert.AreEqual(ItemStatus.Available, session.State.Item("company_key")); Assert.IsFalse(entrance.IsComplete);
            yield return null;
        }

        [UnityTest] public IEnumerator GlassRequiresBatAndClearReachThenRemainsBrokenWithoutConsumingTheBat()
        {
            var bat = session.gameObject.AddComponent<BatController>();
            bat.session = session; bat.allowedAgeMask = 4; bat.strikeKey = Key.None; bat.showStrike = false;
            var glass = ObjectAt("Glass", origin + Vector3.right * 4, true).AddComponent<AdultBreakableGlass>();
            glass.session = session;
            var wall = ObjectAt("Wall", origin + Vector3.right * 2, true).GetComponent<Collider>();
            Assert.IsFalse(glass.TryInteract(session));
            session.State.Acquire("baseball_bat");
            Assert.IsFalse(glass.TryInteract(session), "The bat cannot reach through a solid wall.");
            wall.isTrigger = true;
            session.sideInteractor.targets = new SideInteractable[] { glass };
            Assert.AreSame(glass, session.sideInteractor.RefreshTarget());
            Assert.IsTrue(session.sideInteractor.InteractNearest());
            Assert.IsTrue(glass.IsBroken); Assert.IsFalse(glass.solidColliders[0].enabled);
            Assert.IsFalse(glass.closedVisuals[0].enabled);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("baseball_bat"));
            glass.enabled = false; glass.solidColliders[0].enabled = true; glass.enabled = true;
            Assert.IsFalse(glass.solidColliders[0].enabled, "Restoring the component must read permanent completion.");
            session.checkpoints.ResetCurrentPuzzle();
            Assert.IsTrue(glass.IsBroken); Assert.IsFalse(glass.TryInteract(session));
            yield return null;
        }

        [UnityTest] public IEnumerator BossBorrowsLightOnceKeepsLighterAndRouteOpenAcrossResetAndRefresh()
        {
            var boss = Boss();
            Assert.IsFalse(boss.TryInteract(session));
            session.State.Acquire("lighter");
            Vector3 aside = boss.stepAsidePoint.position;
            Assert.IsTrue(boss.TryInteract(session));
            Assert.IsTrue(boss.IsComplete); Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            Assert.IsTrue(session.State.CanUse("lighter"), "The boss only borrows a light; the lighter remains usable.");
            Assert.IsFalse(boss.blockerColliders[0].enabled);
            Assert.IsTrue(boss.blockingVisuals[0].enabled, "The boss remains visible after stepping aside.");
            Assert.Less(Vector3.Distance(aside, boss.transform.position), .001f);
            boss.RefreshFromState(); session.Notify();
            Assert.Less(Vector3.Distance(aside, boss.transform.position), .001f, "Refresh must not accumulate movement.");
            boss.transform.position = origin + Vector3.right;
            Assert.IsFalse(boss.CanInteract(session), "Completion prevents another interaction even while the lighter is still owned.");
            Assert.IsFalse(boss.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            boss.RefreshFromState();
            session.checkpoints.ResetCurrentPuzzle();
            Assert.IsTrue(boss.IsComplete); Assert.IsFalse(boss.blockerColliders[0].enabled);
            Assert.IsFalse(boss.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"), "Reset must preserve the lighter for the elder stage.");
            Assert.Less(Vector3.Distance(aside, boss.transform.position), .001f);
            yield return null;
        }

        [UnityTest] public IEnumerator BossRejectsRemoteRoomAndWrongAgeInteractionWithoutConsumingInventory()
        {
            var boss = Boss(); session.State.Acquire("lighter");
            boss.transform.position = origin + Vector3.right * 10;
            Assert.IsFalse(boss.TryInteract(session));
            boss.transform.position = origin + Vector3.right;
            session.State.Mode = WorldMode.Room; Assert.IsFalse(boss.TryInteract(session));
            session.State.Mode = WorldMode.Side;
            Assert.IsTrue(session.State.TryGrow(LifeAge.Adult, "wrong_age_fixture"));
            Assert.IsFalse(boss.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter")); Assert.IsFalse(boss.IsComplete);
            yield return null;
        }

        [UnityTest] public IEnumerator AdultGoalRequiresBossAndConfiguredPuzzlesThenCompletesWithoutInventingAnElderLevel()
        {
            var boss = Boss(); var goal = Goal(boss); goal.requiredPuzzleIds = new[] { "glass_fixture" };
            Assert.IsFalse(goal.TryInteract(session));
            session.State.Acquire("lighter"); Assert.IsTrue(boss.TryInteract(session));
            Assert.IsFalse(goal.TryInteract(session));
            session.State.CompletedPuzzles.Add("glass_fixture");
            Assert.IsTrue(goal.TryInteract(session));
            Assert.IsTrue(goal.IsComplete); Assert.AreEqual(LifeAge.Adult, session.State.Age);
            Assert.IsFalse(session.State.GrowthNodes.Contains(goal.growthNodeId));
            Assert.IsFalse(goal.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            yield return null;
        }

        [UnityTest] public IEnumerator ElderHandoffRequiresExplicitSupportedClearEndpointAndKeepsTheLighter()
        {
            var boss = Boss(); var goal = Goal(boss);
            session.State.Acquire("lighter"); Assert.IsTrue(boss.TryInteract(session));
            goal.advanceToElder = true;
            Assert.IsFalse(goal.TryInteract(session));
            Vector3 feet = session.side.transform.position + Vector3.right * 10;
            goal.elderSpawn = ObjectAt("ElderArrival", feet).transform;
            Assert.IsFalse(goal.TryInteract(session), "An empty floating arrival is not a safe destination.");
            var floor = ObjectAt("ArrivalFloor", feet + Vector3.down * .1f, true);
            floor.transform.localScale = new Vector3(4, .2f, 4);
            var obstruction = ObjectAt("ArrivalBlocker", feet + Vector3.up * .8f, true);
            Assert.IsFalse(goal.TryInteract(session)); Assert.IsFalse(goal.IsComplete);
            obstruction.GetComponent<Collider>().enabled = false;
            Assert.IsTrue(goal.TryInteract(session));
            Assert.IsTrue(goal.IsComplete); Assert.AreEqual(LifeAge.Elder, session.State.Age);
            Assert.Less(Vector3.Distance(feet, session.side.transform.position), .001f);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            Assert.IsTrue(session.State.CanUse("lighter"), "The lighter is kept until the elder hand-in interaction.");
            yield return null;
        }
    }
}
