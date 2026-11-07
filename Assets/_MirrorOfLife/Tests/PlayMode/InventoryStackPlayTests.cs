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
    public sealed class InventoryStackPlayTests
    {
        private GameSession session;
        private InventoryHud hud;
        private GameObject fixture;
        private Keyboard keyboard;
        private Mouse mouse;
        private const float PlaneZ = 120;

        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level02"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            session.transition.enabled = false;
            hud = Object.FindFirstObjectByType<InventoryHud>(); Assert.IsNotNull(hud);
            fixture = new GameObject("InventoryStack_Fixture");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(fixture.transform); floor.transform.position = new Vector3(2000, -.5f, PlaneZ);
            floor.transform.localScale = new Vector3(30, 1, 6);
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.onBeforeUpdate += ClearInput;
            InputSystem.onAfterUpdate += SelectInput;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= ClearInput; InputSystem.onAfterUpdate -= SelectInput;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (session != null && session.weights != null) session.weights.CancelHolding();
            if (fixture != null) Object.Destroy(fixture);
            StageTransfer.Clear();
            yield return null;
        }

        private void ClearInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            if (mouse != null) InputSystem.QueueStateEvent(mouse, new MouseState());
        }
        private void SelectInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) keyboard.MakeCurrent(); if (mouse != null) mouse.MakeCurrent();
        }
        private void CollectWeights()
        {
            session.CompleteTransition(WorldMode.Room);
            foreach (var id in session.weights.itemIds)
            {
                var pickup = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                    .Single(value => value.itemId == id);
                Assert.IsTrue(pickup.Interact(session.checkpoints.interactor));
                pickup.Interact(session.checkpoints.interactor);
                Assert.AreEqual(1, session.State.OwnedItems.Count(value => value == id));
                Assert.IsFalse(pickup.GetComponent<Collider>().enabled);
            }
            session.CompleteTransition(WorldMode.Side);
            session.side.Teleport(new Vector3(2000, .06f, PlaneZ)); Physics.SyncTransforms();
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, .01f);
            Assert.IsTrue(session.side.Grounded);
            hud.Refresh();
        }

        [UnityTest] public IEnumerator ThreeRoomPickupsUseOneSlotWithQuantityAndDistinctTypesKeepSeparateSlots()
        {
            CollectWeights();
            Assert.AreEqual(3, session.State.OwnedItems.Count);
            Assert.AreEqual(1, hud.DisplayedItemCount); Assert.AreEqual("student_weight", hud.DisplayedItemId(0));
            Assert.AreEqual("×3", hud.QuantityText("student_weight"));
            foreach (var id in session.weights.itemIds)
            { Assert.IsTrue(hud.IsDisplaying(id)); Assert.AreEqual(3, hud.DisplayedQuantity(id)); }
            Assert.IsFalse(hud.NeedsInventoryRefresh, "Three identities in one slot must not trigger perpetual refresh.");
            session.State.Acquire("lighter"); session.State.Acquire("baseball_bat");
            Assert.IsTrue(hud.NeedsInventoryRefresh); hud.Refresh();
            Assert.AreEqual(3, hud.DisplayedItemCount);
            Assert.AreEqual("×1", hud.QuantityText("lighter")); Assert.AreEqual("×1", hud.QuantityText("baseball_bat"));
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(1, hud.GetComponentsInChildren<InventoryItemIcon>()
                .Count(value => value.ItemId == "student_weight_1"));
            session.CompleteTransition(WorldMode.Room); hud.Refresh(); Assert.IsFalse(hud.IsVisible);
            session.CompleteTransition(WorldMode.Side); hud.Refresh(); Assert.IsTrue(hud.IsVisible);
            Assert.AreEqual("×3", hud.QuantityText("student_weight"));
            yield return null;
        }

        [UnityTest] public IEnumerator SharedSlotTracksPlacedAndHeldCountsWithoutLosingTheOtherInstances()
        {
            CollectWeights(); var owner = session.weights;
            Assert.IsTrue(owner.TryDeploy()); var first = owner.HeldWeight;
            hud.Refresh(); Assert.AreEqual("PLACING 1/3", hud.PlacementText("student_weight"));
            Assert.AreEqual(2, owner.AvailableCount); Assert.AreEqual("×3", hud.QuantityText("student_weight"));
            Assert.IsTrue(owner.TryMoveHeld(Vector2.right * 1.2f)); Assert.IsTrue(owner.TryPlace());
            for (int i = 0; i < 120; i++) owner.Tick(.01f);
            yield return null;
            hud.Refresh(); Assert.AreEqual("PLACED 1/3", hud.PlacementText("student_weight"));
            var icon = hud.GetComponentsInChildren<InventoryItemIcon>().Single(value => value.ItemId == "student_weight_1");
            Assert.AreEqual(hud.iconColor.a, icon.color.a, .001f, "Remaining available instances keep the group usable.");
            Assert.IsTrue(owner.TryDeploy()); Assert.AreNotEqual(first.ItemId, owner.HeldWeight.ItemId);
            hud.Refresh(); Assert.AreEqual("PLACED 1/3\nPLACING 1", hud.PlacementText("student_weight"));
            Assert.AreEqual(1, owner.AvailableCount);
            owner.CancelHolding(); yield return null;
            Assert.IsTrue(owner.TryRecall(first)); hud.Refresh();
            Assert.AreEqual(3, owner.AvailableCount); Assert.AreEqual(0, owner.DeployedCount);
            Assert.AreEqual("", hud.PlacementText("student_weight")); Assert.AreEqual("×3", hud.QuantityText("student_weight"));
            Assert.AreEqual(3, session.State.OwnedItems.Distinct().Count());
        }

        [UnityTest] public IEnumerator RealStageTransferAndBossInteractionKeepStackQuantityAndTheUniqueLighter()
        {
            CollectWeights();
            foreach (var id in new[] { "game_console", "baseball_bat", "lighter", "suitcase" }) session.State.Acquire(id);
            var goal = Object.FindFirstObjectByType<StudentLevelGoal>();
            Assert.AreEqual("Level03", goal.nextSceneName);
            session.side.Teleport(goal.InteractionPosition + Vector3.left * 1.2f + Vector3.down * .8f);
            Assert.IsTrue(goal.TryInteract(session), "The student exit must accept the inherited inventory: " + session.Message);
            float deadline = Time.realtimeSinceStartup + 15;
            while (SceneManager.GetActiveScene().name != "Level03" && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual("Level03", SceneManager.GetActiveScene().name); yield return null;
            while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(StageSceneTransition.Active, "Wait for the arrival iris before interacting with the boss.");
            session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            hud = Object.FindFirstObjectByType<InventoryHud>(); hud.Refresh();
            Assert.IsTrue(session.ReceivedStageTransfer); Assert.AreEqual("×3", hud.QuantityText("student_weight"));
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("game_console"));
            Assert.IsFalse(hud.IsDisplaying("game_console"));
            Assert.IsFalse(session.State.Acquire("student_weight_1"));
            Assert.IsNotNull(session.adultSuitcase);
            Assert.IsTrue(session.adultSuitcase.RequiresRoomPacking, "The saved adult level uses the physical packing workflow.");
            Assert.IsTrue(session.State.CanUse("suitcase"), "The inherited identity is retained across the scene handoff.");
            Assert.IsFalse(session.adultSuitcase.IsCollected);
            Assert.IsFalse(hud.IsDisplaying("suitcase"), "An inherited case stays hidden until its room packing animation completes.");
            Assert.IsFalse(session.adultSuitcase.TryDeploy(), "Inherited ownership must not bypass room packing.");
            var boss = Object.FindFirstObjectByType<AdultBossInteraction>();
            session.side.Teleport(boss.InteractionPosition + Vector3.left * 1.2f + Vector3.down * .8f);
            Assert.IsTrue(boss.TryInteract(session), "The inherited lighter must satisfy the boss interaction: " + session.Message); hud.Refresh();
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter")); Assert.IsTrue(hud.IsDisplaying("lighter"));
            Assert.IsFalse(session.State.Acquire("lighter")); Assert.AreEqual("×3", hud.QuantityText("student_weight"));
            Assert.IsTrue(hud.IsDisplaying("baseball_bat"));
            Assert.IsFalse(hud.IsDisplaying("suitcase"), "The boss interaction must not implicitly pack the suitcase.");

            // Exercise the existing room workflow before expecting the new adult case slot.
            // These helpers use production pickup, floor placement, animation and commit APIs.
            yield return AdultSuitcaseTestFlow.OpenRoomCase(session);
            hud.Refresh();
            Assert.IsFalse(hud.IsDisplaying("suitcase"), "Opening the empty case is not enough to add it to the HUD.");
            var documents = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None).Single(value =>
                value.kind == InteractionKind.Acquire && value.itemId == "work_documents");
            Assert.IsTrue(documents.Interact(session.checkpoints.interactor), "Collect the real room documents before packing.");
            hud.Refresh();
            Assert.IsTrue(hud.IsDisplaying("work_documents"), "Unpacked documents remain a separate inventory item.");
            Assert.IsFalse(hud.IsDisplaying("suitcase"));
            yield return AdultSuitcaseTestFlow.PackOpenCase(session, false);
            session.CompleteTransition(WorldMode.Side); hud.Refresh();
            Assert.IsTrue(session.adultSuitcase.IsCollected);
            Assert.IsTrue(hud.IsDisplaying("suitcase"), "The case appears after packing and lid closure complete.");
            Assert.IsFalse(hud.IsDisplaying("work_documents"), "Packed documents are represented by the single case slot.");
            Assert.AreEqual("×1", hud.QuantityText("suitcase"));
            Assert.AreEqual("×3", hud.QuantityText("student_weight"));
            Assert.IsTrue(hud.IsDisplaying("lighter"));
            Assert.AreEqual(session.State.OwnedItems.Count, session.State.OwnedItems.Distinct().Count());
        }
    }
}
