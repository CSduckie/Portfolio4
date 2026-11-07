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
    // Exercise the saved Level03 pickup and the one reusable scene instance.
    public sealed class AdultSuitcaseInventoryPlayTests
    {
        private GameSession session;
        private AdultSuitcaseController owner;
        private AdultWorkSuitcase bag;
        private AdultSuitcasePickup pickup;
        private LabInteractable pickupProp, documents;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] requestedKeys = new Key[0];
        private ushort mouseButtons;
        private int inputFrames;
        private const float PlaneZ = 40f, Step = .01f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = false; session.sideInteractor.enabled = false;
            owner = session.adultSuitcase; Assert.IsNotNull(owner);
            bag = owner.inventorySuitcase; Assert.IsNotNull(bag);
            pickup = Object.FindFirstObjectByType<AdultSuitcasePickup>(); Assert.IsNotNull(pickup);
            pickupProp = pickup.GetComponent<LabInteractable>(); Assert.IsNotNull(pickupProp);
            documents = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.kind == InteractionKind.Acquire && value.itemId == "work_documents");
            session.CompleteTransition(WorldMode.Side);
            StandAt(194.8f);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput; InputSystem.onAfterUpdate -= SelectInput;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (owner != null) owner.CancelHolding();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }
        private void StandAt(float x, float floor = 0)
        {
            session.side.Teleport(new Vector3(x, floor + .06f, PlaneZ));
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded);
        }
        private void CollectSuitcase()
        {
            session.CompleteTransition(WorldMode.Room);
            Assert.IsTrue(pickupProp.GetComponent<Collider>().enabled);
            Assert.IsTrue(pickupProp.Interact(session.checkpoints.interactor));
            Assert.IsTrue(pickup.IsCollected); Assert.IsTrue(owner.IsCollected);
            Assert.IsFalse(pickupProp.GetComponent<Collider>().enabled);
            Assert.IsFalse(session.checkpoints.interactor.IsHolding,
                "Inventory pickup must not enter the room's carried projection-block state.");
        }
        private void CollectDocuments()
        {
            session.CompleteTransition(WorldMode.Room);
            Assert.IsTrue(documents.GetComponent<Collider>().enabled);
            Assert.IsTrue(documents.Interact(session.checkpoints.interactor));
            Assert.IsTrue(session.State.CanUse("work_documents"));
            Assert.IsFalse(documents.GetComponent<Collider>().enabled);
        }
        private void CollectAndEnterSide()
        {
            CollectSuitcase(); CollectDocuments(); session.CompleteTransition(WorldMode.Side); StandAt(194.8f);
        }
        private void AssertOneStoredCase()
        {
            Assert.IsFalse(owner.HasDeployed); Assert.IsNull(owner.Held);
            Assert.IsFalse(bag.gameObject.activeInHierarchy); Assert.IsFalse(bag.weight.ContributesWeight);
            Assert.AreSame(bag, owner.inventorySuitcase);
            Assert.AreEqual(1, Object.FindObjectsByType<AdultWorkSuitcase>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            Assert.AreEqual(0, Object.FindObjectsByType<AdultWorkSuitcase>(FindObjectsSortMode.None).Length);
        }
        private WeightedPressurePlate PlaceOnFirstButton()
        {
            var plate = Object.FindObjectsByType<WeightedPressurePlate>(FindObjectsSortMode.None)
                .Single(value => value.name == "Pressure_A");
            StandAt(plate.transform.position.x - 1.2f);
            Assert.IsTrue(owner.TryDeploy()); Assert.AreSame(bag, owner.Held);
            Assert.IsTrue(owner.TryMoveTo(new Vector3(plate.transform.position.x, bag.transform.position.y, PlaneZ)));
            Assert.IsTrue(owner.TryMoveTo(new Vector3(plate.transform.position.x, .4f, PlaneZ)));
            Assert.IsTrue(owner.TryPlace());
            for (int i = 0; i < 80; i++) bag.TickGravity(Step);
            plate.Evaluate(); Assert.IsTrue(plate.IsPressed); Assert.IsTrue(plate.doors[0].IsOpen);
            return plate;
        }

        [UnityTest] public IEnumerator InheritedOwnershipAndPackedDocumentsDoNotBypassThePhysicalRoomPickup()
        {
            Assert.IsTrue(session.State.CanUse("suitcase"), "Level03 inherits the student's one suitcase.");
            AssertOneStoredCase(); Assert.IsFalse(owner.TryDeploy());
            Assert.IsFalse(pickupProp.Interact(session.checkpoints.interactor), "The pickup is a 3D room operation.");
            CollectDocuments(); session.CompleteTransition(WorldMode.Side);
            Assert.IsFalse(owner.TryDeploy(), "Owned suitcase plus files still require physically collecting the room case.");
            CollectSuitcase(); session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(owner.TryDeploy()); Assert.AreSame(bag, owner.Held);
            Assert.IsFalse(owner.TryDeploy()); Assert.IsFalse(bag.weight.ContributesWeight);
            owner.CancelHolding(); AssertOneStoredCase();
            yield return null;
        }

        [UnityTest] public IEnumerator RoomPickupIsSingleUseAndFilesAreRequiredBeforeDeploying()
        {
            CollectSuitcase(); Assert.IsFalse(pickupProp.Interact(session.checkpoints.interactor));
            Assert.AreEqual(1, session.State.OwnedItems.Count(value => value == "suitcase"));
            session.CompleteTransition(WorldMode.Side); Assert.IsFalse(owner.TryDeploy());
            AssertOneStoredCase(); CollectDocuments(); session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(owner.TryDeploy()); Assert.IsTrue(bag.IsFilled);
            Assert.IsTrue(bag.solid.isTrigger); Assert.IsFalse(bag.weight.ContributesWeight);
            owner.CancelHolding(); AssertOneStoredCase();
            yield return null;
        }

        [UnityTest] public IEnumerator FreshPreviewReturnsToInventoryOnCancelRoomReturnResetAndRespawn()
        {
            CollectAndEnterSide();
            for (int action = 0; action < 4; action++)
            {
                Assert.IsTrue(owner.TryDeploy()); Assert.AreSame(bag, owner.Held);
                if (action == 0) owner.CancelHolding();
                else if (action == 1) session.CompleteTransition(WorldMode.Room);
                else if (action == 2) session.checkpoints.ResetCurrentPuzzle();
                else session.checkpoints.Respawn("Adult inventory cancellation regression");
                AssertOneStoredCase(); Assert.IsTrue(owner.IsCollected);
                Assert.IsTrue(session.State.CanUse("suitcase")); Assert.IsTrue(session.State.CanUse("work_documents"));
                yield return null;
                session.CompleteTransition(WorldMode.Side); StandAt(194.8f);
            }
            Assert.IsTrue(owner.TryDeploy()); Assert.AreSame(bag, owner.Held);
        }

        [UnityTest] public IEnumerator PlacedCaseSurvivesRoomAndRespawnThenRecallsFromBeyondItsOpenDoor()
        {
            CollectAndEnterSide(); var plate = PlaceOnFirstButton(); yield return null;
            Vector3 placed = bag.transform.position;
            Assert.IsTrue(owner.TryLift(bag));
            Assert.IsTrue(owner.TryMoveTo(placed + Vector3.up));
            plate.Evaluate(); Assert.IsFalse(plate.IsPressed);
            owner.CancelHolding(); plate.Evaluate();
            Assert.Less(Vector3.Distance(placed, bag.transform.position), .001f);
            Assert.IsTrue(plate.IsPressed); Assert.IsTrue(owner.HasDeployed);
            yield return null;
            session.CompleteTransition(WorldMode.Room); Assert.IsTrue(owner.HasDeployed); Assert.IsNull(owner.Held);
            session.CompleteTransition(WorldMode.Side);
            int respawns = session.checkpoints.RespawnCount;
            session.checkpoints.Respawn("Preserve placed adult suitcase");
            Assert.AreEqual(respawns + 1, session.checkpoints.RespawnCount);
            Assert.IsTrue(owner.HasDeployed); Assert.Less(Vector3.Distance(placed, bag.transform.position), .001f);
            plate.Evaluate(); Assert.IsTrue(plate.IsPressed); Assert.IsTrue(plate.doors[0].IsOpen);
            StandAt(204f); // Clear ground beyond gate A and outside ordinary interaction reach.
            Assert.Greater(Vector3.Distance(session.side.transform.position, bag.transform.position), owner.maxHoldDistance);
            Assert.IsTrue(owner.TryRecall()); plate.Evaluate();
            AssertOneStoredCase(); Assert.IsFalse(plate.IsPressed); Assert.IsFalse(plate.doors[0].IsOpen);
            Assert.IsFalse(owner.TryRecall()); yield return null;
            // Jay fits beside this step, but the wider case's emergence path does not.
            StandAt(222.5f);
            Assert.IsFalse(owner.TryDeploy(), "Deployment must not emerge through the adjacent SmallStep terrain.");
            AssertOneStoredCase();
            StandAt(204f);
            Assert.IsTrue(owner.TryDeploy(), "The recalled case must deploy again on clear ground beyond gate A.");
            Assert.AreSame(bag, owner.Held);
        }

        [UnityTest] public IEnumerator ACaseForcedBelowTheWorldReturnsToTheSameInventoryInstance()
        {
            CollectAndEnterSide(); PlaceOnFirstButton(); yield return null;
            bag.transform.position = new Vector3(196, session.tuning.outOfBoundsY - 2f, PlaneZ);
            Physics.SyncTransforms(); bag.TickGravity(Step);
            AssertOneStoredCase(); Assert.IsTrue(owner.IsCollected); Assert.IsTrue(session.State.CanUse("suitcase"));
            yield return null;
            Assert.IsTrue(owner.TryDeploy()); Assert.AreSame(bag, owner.Held);
        }

        [UnityTest] public IEnumerator RealVDoesNotLeakIntoInteractConfirmOrResetShortcutsInTheSameFrame()
        {
            CollectAndEnterSide();
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            requestedKeys = new Key[0]; mouseButtons = 0; inputFrames = 0;
            InputSystem.onBeforeUpdate += PushInput; InputSystem.onAfterUpdate += SelectInput;
            session.enabled = true; session.sideInteractor.enabled = true;
            if (session.transition != null) session.transition.enabled = false;
            yield return InputFrames(2);
            mouseButtons = 1; yield return Press(Key.V, Key.E);
            Assert.IsTrue(owner.HasDeployed); Assert.AreSame(bag, owner.Held);
            Assert.IsTrue(bag.solid.isTrigger, "V plus the initial click must not confirm the newly deployed preview.");
            mouseButtons = 0; yield return InputFrames(2);
            yield return Press(Key.V); AssertOneStoredCase();
            yield return Press(Key.V); Assert.IsTrue(owner.HasDeployed);
            yield return Press(Key.V, Key.R); AssertOneStoredCase();
            yield return Press(Key.V, Key.Backspace); AssertOneStoredCase();
            yield return Press(Key.V, Key.Tab); Assert.AreEqual(WorldMode.Room, session.State.Mode); AssertOneStoredCase();
        }

        private void PushInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(requestedKeys));
            if (mouse != null) InputSystem.QueueStateEvent(mouse, new MouseState { buttons = mouseButtons });
        }
        private void SelectInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) keyboard.MakeCurrent(); if (mouse != null) mouse.MakeCurrent(); inputFrames++;
        }
        private IEnumerator InputFrames(int count)
        {
            int target = inputFrames + count; float deadline = Time.realtimeSinceStartup + 10;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "The real input update must advance.");
        }
        private IEnumerator Press(params Key[] keys)
        {
            requestedKeys = keys; yield return InputFrames(3);
            requestedKeys = new Key[0]; yield return InputFrames(2);
        }
    }
}
