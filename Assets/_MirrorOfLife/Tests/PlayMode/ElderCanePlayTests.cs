using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class ElderCanePlayTests
    {
        private GameSession session;
        private RoomInteractor user;
        private GameObject fixture;
        private ElderCaneController cane;
        private LabInteractable prop;
        private Scene otherScene;
        private readonly Vector3 feet = new Vector3(1400, .06f, 40);

        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.sideInteractor.enabled = false;
            user = session.checkpoints.interactor; user.enabled = false;
            session.CompleteTransition(WorldMode.Room);
            fixture = new GameObject("ElderCane_Fixture");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(fixture.transform);
            floor.transform.position = feet + new Vector3(0, -.56f, 0);
            floor.transform.localScale = new Vector3(20, 1, 4);
            var station = new GameObject("InheritedBatWalkingSupport");
            station.transform.SetParent(fixture.transform);
            prop = station.AddComponent<LabInteractable>();
            prop.session = session; prop.kind = InteractionKind.Cane; prop.ageMask = 8;
            cane = station.AddComponent<ElderCaneController>(); cane.session = session;
            session.checkpoints.SetCheckpoint(feet, "elder_cane_fixture");
            session.side.Teleport(feet); Physics.SyncTransforms();
            yield return null;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            StageTransfer.Clear();
            if (session != null)
            {
                typeof(GameSession).GetProperty(nameof(GameSession.MenuOpen)).SetValue(session, false);
                typeof(GameSession).GetProperty(nameof(GameSession.IsChangingScene)).SetValue(session, false);
                if (session.transition != null)
                    typeof(MirrorTransition).GetProperty(nameof(MirrorTransition.IsActive)).SetValue(session.transition, false);
            }
            if (fixture != null) Object.Destroy(fixture);
            if (otherScene.IsValid() && otherScene.isLoaded) yield return SceneManager.UnloadSceneAsync(otherScene);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }

        private void BecomeElder()
        {
            while (session.State.Age < LifeAge.Elder)
                Assert.IsTrue(session.State.TryGrow(session.State.Age, "elder_cane_" + session.State.Age));
            session.side.ApplyProfile();
        }
        private void Equip()
        {
            BecomeElder();
            if (!session.State.CanUse(ElderCaneController.BatItemId))
                Assert.IsTrue(session.State.Acquire(ElderCaneController.BatItemId));
            Assert.IsTrue(prop.Interact(user));
            Assert.IsTrue(cane.IsEquipped);
        }

        [UnityTest] public IEnumerator OnlyAnElderWithTheInheritedBatCanToggleWithoutReceivingANewItem()
        {
            Assert.IsTrue(session.State.Acquire(ElderCaneController.BatItemId));
            Assert.IsFalse(cane.TryToggle(user), "Owning the bat does not allow a student to use elder support.");
            BecomeElder();
            Assert.IsTrue(session.State.ReturnToWorld(ElderCaneController.BatItemId));
            Assert.IsFalse(prop.Interact(user));
            Assert.IsFalse(session.State.CaneEquipped);
            Assert.AreEqual(ItemStatus.Available, session.State.Item("cane"));
            StringAssert.DoesNotContain("E /", prop.Prompt, "An unavailable inherited tool must not advertise an actionable interaction.");

            Assert.IsTrue(session.State.Acquire(ElderCaneController.BatItemId));
            int count = session.State.OwnedItems.Count;
            Assert.IsTrue(prop.Interact(user)); Assert.IsTrue(cane.IsEquipped);
            Assert.IsTrue(prop.Interact(user)); Assert.IsFalse(cane.IsEquipped);
            Assert.IsTrue(prop.Interact(user)); Assert.IsTrue(cane.IsEquipped);
            Assert.AreEqual(count, session.State.OwnedItems.Count);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(ElderCaneController.BatItemId));
            Assert.AreEqual(ItemStatus.Available, session.State.Item("cane"));
            yield return null;
        }

        [UnityTest] public IEnumerator RoomPauseMirrorAndSceneLocksRejectEquipmentChanges()
        {
            Equip();
            typeof(GameSession).GetProperty(nameof(GameSession.MenuOpen)).SetValue(session, true);
            Assert.IsFalse(prop.Interact(user)); Assert.IsTrue(cane.IsEquipped);
            typeof(GameSession).GetProperty(nameof(GameSession.MenuOpen)).SetValue(session, false);
            typeof(GameSession).GetProperty(nameof(GameSession.IsChangingScene)).SetValue(session, true);
            Assert.IsFalse(prop.Interact(user)); Assert.IsTrue(cane.IsEquipped);
            typeof(GameSession).GetProperty(nameof(GameSession.IsChangingScene)).SetValue(session, false);
            Assert.IsNotNull(session.transition);
            typeof(MirrorTransition).GetProperty(nameof(MirrorTransition.IsActive)).SetValue(session.transition, true);
            Assert.IsFalse(prop.Interact(user)); Assert.IsTrue(cane.IsEquipped);
            typeof(MirrorTransition).GetProperty(nameof(MirrorTransition.IsActive)).SetValue(session.transition, false);
            session.CompleteTransition(WorldMode.Side);
            Assert.IsFalse(prop.Interact(user)); Assert.IsTrue(cane.IsEquipped);
            session.CompleteTransition(WorldMode.Room);
            Assert.IsTrue(prop.Interact(user)); Assert.IsFalse(cane.IsEquipped);
            yield return null;
        }

        [UnityTest] public IEnumerator DifferentScenesUsersAndDisabledComponentsCannotUseTheBat()
        {
            Equip();
            Assert.IsFalse(cane.TryToggle(null));
            var foreignObject = new GameObject("UnboundRoomUser");
            foreignObject.transform.SetParent(fixture.transform);
            var foreignUser = foreignObject.AddComponent<RoomInteractor>(); foreignUser.enabled = false;
            Assert.IsFalse(cane.TryToggle(foreignUser));
            cane.enabled = false;
            Assert.IsFalse(prop.Interact(user)); Assert.IsTrue(cane.IsEquipped);
            cane.enabled = true;
            var scene = fixture.scene;
            otherScene = SceneManager.CreateScene("ElderCane_ForeignScene");
            SceneManager.MoveGameObjectToScene(fixture, otherScene);
            Assert.IsFalse(prop.Interact(user));
            Assert.IsTrue(session.State.CaneEquipped, "A mismatched room reference cannot alter the original session.");
            SceneManager.MoveGameObjectToScene(fixture, scene);
            Assert.IsTrue(prop.Interact(user)); Assert.IsFalse(cane.IsEquipped);
            yield return null;
        }

        [UnityTest] public IEnumerator LosingBatOwnershipClearsManagedSupportAndReacquiringDoesNotAutoEquip()
        {
            Equip();
            Assert.IsTrue(session.State.ReturnToWorld(ElderCaneController.BatItemId));
            session.Notify();
            Assert.IsFalse(session.State.CaneEquipped);
            Assert.IsFalse(cane.IsEquipped);
            Assert.IsTrue(session.State.Acquire(ElderCaneController.BatItemId));
            session.Notify(); Assert.IsFalse(cane.IsEquipped);
            Assert.IsTrue(prop.Interact(user)); Assert.IsTrue(cane.IsEquipped);
            Assert.IsTrue(session.State.Deliver(ElderCaneController.BatItemId));
            // Inventory APIs can be used without Notify; the controller also reconciles before movement each frame.
            yield return null;
            Assert.IsFalse(session.State.CaneEquipped);
            Assert.IsFalse(prop.Interact(user));
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item(ElderCaneController.BatItemId));
            Assert.AreEqual(ItemStatus.Available, session.State.Item("cane"));
        }

        [UnityTest] public IEnumerator RoomSwitchResetAndCheckpointReturnKeepTheEquippedBat()
        {
            Equip();
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(cane.IsEquipped);
            session.checkpoints.ResetCurrentPuzzle(); Assert.IsTrue(cane.IsEquipped);
            int before = session.checkpoints.RespawnCount;
            session.checkpoints.Respawn("Cane equipment preservation test");
            Assert.AreEqual(before + 1, session.checkpoints.RespawnCount);
            Assert.IsTrue(cane.IsEquipped);
            session.CompleteTransition(WorldMode.Room); Assert.IsTrue(cane.IsEquipped);
            Assert.IsTrue(prop.Interact(user)); Assert.IsFalse(cane.IsEquipped);
            session.CompleteTransition(WorldMode.Side); Assert.IsFalse(cane.IsEquipped);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(ElderCaneController.BatItemId));
            yield return null;
        }

        [UnityTest] public IEnumerator EquippedBatAllowsConfiguredSlopesButStillForbidsJumpsAndUnsafeFalls()
        {
            BecomeElder();
            float originalDrop = session.Profile.safeDrop, originalSlope = session.Profile.maxSlope;
            Assert.IsFalse(session.side.CanAscend(15));
            Equip();
            Assert.IsTrue(session.side.CanAscend(15));
            Assert.IsFalse(session.side.CanAscend(originalSlope + 1));
            Assert.AreEqual(0, session.Profile.AllowedJumps);
            Assert.IsTrue(session.Profile.HasFallLimit);
            Assert.AreEqual(originalDrop, session.Profile.safeDrop);
            Assert.AreEqual(originalSlope, session.Profile.maxSlope);
            session.CompleteTransition(WorldMode.Side);
            for (int i = 0; i < 20; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded);
            Assert.IsFalse(session.side.TryJump());
            int before = session.checkpoints.RespawnCount;
            session.side.Teleport(feet + Vector3.up * (originalDrop + .6f));
            for (int i = 0; i < 200 && session.checkpoints.RespawnCount == before; i++)
                session.side.Tick(0, false, .02f);
            Assert.AreEqual(before + 1, session.checkpoints.RespawnCount, "The equipped bat cannot remove the elder fall limit.");
            Assert.IsTrue(cane.IsEquipped);
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
            yield return null;
        }

        [UnityTest] public IEnumerator LegacyLabCaneRemainsIndependentOfTheNewBatInteraction()
        {
            BecomeElder();
            var legacyObject = new GameObject("LegacyLaboratoryCane");
            legacyObject.transform.SetParent(fixture.transform);
            var legacy = legacyObject.AddComponent<LabInteractable>();
            legacy.session = session; legacy.kind = InteractionKind.Cane; legacy.ageMask = 8;
            Assert.IsTrue(legacy.Interact(user)); Assert.IsTrue(session.State.CaneEquipped);
            cane.RefreshFromState();
            Assert.IsTrue(session.State.CaneEquipped, "An unused bat component must not clear another source's equipment.");
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("cane"));
            Assert.AreEqual(ItemStatus.Available, session.State.Item(ElderCaneController.BatItemId));
            Assert.IsTrue(legacy.Interact(user)); Assert.IsFalse(session.State.CaneEquipped);
            yield return null;
        }
    }
}
