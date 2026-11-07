using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class ProjectionInventoryPlayTests
    {
        private GameSession session;
        private GameObject fixture;
        private RoomInteractor user;

        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.sideInteractor.enabled = false;
            user = session.checkpoints.interactor;
            user.enabled = false;
            session.CompleteTransition(WorldMode.Room);
            while (session.State.Age < LifeAge.Elder)
                Assert.IsTrue(session.State.TryGrow(session.State.Age, "projection_pickup_" + session.State.Age));
            fixture = new GameObject("ProjectionPickup_Fixture");
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            StageTransfer.Clear();
            if (fixture != null) Object.Destroy(fixture);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            yield return null;
        }

        [UnityTest] public IEnumerator PhysicalCaneCollectsOnceDisappearsAndSurvivesMirrorAndReset()
        {
            session.State.ReturnToWorld(ElderCaneController.BatItemId);
            var root = GameObject.CreatePrimitive(PrimitiveType.Cube);
            root.transform.SetParent(fixture.transform);
            var prop = root.AddComponent<LabInteractable>();
            prop.session = session; prop.kind = InteractionKind.Cane; prop.ageMask = 8;
            prop.visual = root.GetComponent<Renderer>();
            var cane = root.AddComponent<ElderCaneController>();
            cane.session = session; cane.collectOnInteract = true;
            var child = GameObject.CreatePrimitive(PrimitiveType.Cube);
            child.transform.SetParent(root.transform);
            yield return null;

            Assert.IsTrue(prop.visual.enabled);
            Assert.IsFalse(session.State.CaneEquipped);
            Assert.IsTrue(prop.Interact(user));
            Assert.IsTrue(session.State.CanUse(ElderCaneController.BatItemId));
            Assert.IsTrue(cane.IsEquipped);
            Assert.IsFalse(prop.Interact(user), "A collected, hidden cane cannot toggle off or duplicate its item.");
            AssertHidden(root);

            session.CompleteTransition(WorldMode.Side);
            session.checkpoints.ResetCurrentPuzzle();
            session.CompleteTransition(WorldMode.Room);
            Assert.IsTrue(cane.IsEquipped);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(ElderCaneController.BatItemId));
            AssertHidden(root);

            Assert.IsTrue(session.State.Deliver(ElderCaneController.BatItemId));
            session.Notify();
            Assert.IsFalse(prop.Interact(user));
            AssertHidden(root);
        }

        [UnityTest] public IEnumerator AcquiredMouseDisablesItsChildCollidersAndCanReturnToWorld()
        {
            session.State.ReturnToWorld("mouse");
            var root = new GameObject("MousePickup"); root.transform.SetParent(fixture.transform);
            var prop = root.AddComponent<LabInteractable>();
            prop.session = session; prop.kind = InteractionKind.Acquire; prop.itemId = "mouse"; prop.ageMask = 8;
            root.AddComponent<BoxCollider>();
            var child = GameObject.CreatePrimitive(PrimitiveType.Cube); child.transform.SetParent(root.transform);
            var spare = child.AddComponent<SphereCollider>(); spare.enabled = false;
            prop.visual = child.GetComponent<Renderer>();
            yield return null;

            Assert.IsTrue(prop.Interact(user));
            Assert.IsTrue(session.State.CanUse("mouse"));
            AssertHidden(root);
            session.CompleteTransition(WorldMode.Side);
            session.CompleteTransition(WorldMode.Room);
            AssertHidden(root);
            Assert.IsTrue(session.State.ReturnToWorld("mouse")); session.Notify();
            Assert.IsTrue(root.GetComponent<Collider>().enabled);
            Assert.IsTrue(child.GetComponent<BoxCollider>().enabled);
            Assert.IsTrue(prop.visual.enabled);
            Assert.IsFalse(spare.enabled, "An intentionally disabled collider must not become a new obstacle.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ArrivalRuleOnlyReturnsOwnedItemsAndPreservesDeliveredStoryProgress(bool returnOwned)
        {
            var original = new SessionState(LifeAge.Elder) { CaneEquipped = true, Mode = WorldMode.Side };
            original.Acquire("baseball_bat"); original.Acquire("mouse");
            original.Acquire("lighter"); original.Deliver("lighter");
            original.CompletedPuzzles.Add("adult_boss"); original.GrowthNodes.Add("adult_complete");
            var incoming = original.Clone();
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            typeof(StageTransfer).GetField("destination", flags).SetValue(null, fixture.scene.name);
            typeof(StageTransfer).GetField("pending", flags).SetValue(null, incoming);

            var receiverObject = new GameObject("ArrivalPolicyReceiver");
            receiverObject.SetActive(false); receiverObject.transform.SetParent(fixture.transform);
            var receiver = receiverObject.AddComponent<GameSession>(); receiver.enabled = false;
            receiver.initialInventory = new[] { "fresh_default_must_not_apply" };
            receiver.returnOwnedItemsToRoomOnArrival = returnOwned;
            receiverObject.SetActive(true);

            Assert.IsTrue(receiver.ReceivedStageTransfer);
            Assert.AreEqual(returnOwned ? 0 : 2, receiver.State.OwnedItems.Count);
            Assert.AreEqual(returnOwned ? ItemStatus.Available : ItemStatus.Owned, receiver.State.Item("mouse"));
            Assert.AreEqual(ItemStatus.Delivered, receiver.State.Item("lighter"));
            Assert.AreEqual(ItemStatus.Available, receiver.State.Item("fresh_default_must_not_apply"));
            Assert.AreEqual(!returnOwned, receiver.State.CaneEquipped);
            Assert.IsTrue(receiver.State.CompletedPuzzles.Contains("adult_boss"));
            Assert.IsTrue(receiver.State.GrowthNodes.Contains("adult_complete"));
            Assert.AreEqual(WorldMode.Side, receiver.State.Mode);
            Assert.AreEqual(2, original.OwnedItems.Count, "The source snapshot must remain unchanged.");
            Assert.IsFalse(StageTransfer.HasPending);
        }

        private static void AssertHidden(GameObject root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true)) Assert.IsFalse(renderer.enabled);
            foreach (var collider in root.GetComponentsInChildren<Collider>(true)) Assert.IsFalse(collider.enabled);
        }
    }
}
