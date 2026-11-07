using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Focused saved-scene input regressions. Room stations are isolated test setup,
    // not route traversal; all pickup/place/pack/cancel/pause actions use real input Updates.
    public sealed class AdultSuitcasePackingPlayTests
    {
        private GameSession session;
        private AdultSuitcaseController owner;
        private AdultSuitcasePickup pickup;
        private LabInteractable caseProp, documents;
        private RoomInteractor user;
        private CharacterController actor;
        private InventoryHud hud;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] requestedKeys = new Key[0];
        private ushort mouseButtons;
        private int inputFrames;
        private readonly List<AdultSuitcasePickup.PackingPhase> observed = new List<AdultSuitcasePickup.PackingPhase>();
        private readonly List<GameObject> cancellationBlockers = new List<GameObject>();
        private Vector3 home;
        private Quaternion homeRotation;
        private float eyeHeight;
        private AdultCaseLongEdgeEvidence longEdgeEvidence;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            Assert.AreEqual(LifeAge.Adult, session.State.Age);
            owner = session.adultSuitcase; Assert.IsNotNull(owner);
            pickup = owner.roomPickup; Assert.IsNotNull(pickup);
            string reason; Assert.IsTrue(pickup.ValidateConfiguration(out reason), reason);
            Assert.IsTrue(pickup.enablePackingWorkflow);
            user = session.checkpoints.interactor; actor = session.room.GetComponent<CharacterController>();
            caseProp = pickup.GetComponent<LabInteractable>(); home = pickup.transform.position; homeRotation = pickup.transform.rotation;
            documents = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None).Single(p =>
                p.gameObject.scene == session.gameObject.scene && p.itemId == owner.documentsItemId);
            hud = Object.FindObjectsByType<InventoryHud>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(p =>
                p.gameObject.scene == session.gameObject.scene);
            // Input router, action map, pickup animation Update and controller remain enabled.
            session.side.enabled = false; session.room.enabled = false;
            user.enabled = true; session.enabled = true; owner.enabled = true;
            eyeHeight = session.room.view.position.y - session.room.transform.position.y;
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.onBeforeUpdate += PushInput; InputSystem.onAfterUpdate += SelectInput;
            Stand(new Vector2(3.25f, 2.3f)); Aim(caseProp.GetComponent<Collider>().bounds.center);
            yield return InputFrames(2);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput; InputSystem.onAfterUpdate -= SelectInput;
            if (session != null) session.CancelAdultOperations();
            foreach (var blocker in cancellationBlockers) if (blocker != null) Object.Destroy(blocker);
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (longEdgeEvidence != null) { longEdgeEvidence.Finish(); longEdgeEvidence = null; }
            yield return null;
        }
        private void Stand(Vector2 position)
        {
            // Test fixture only: use a measured clear room station and verify actual floor support.
            actor.enabled = false;
            session.room.transform.position = new Vector3(position.x, .065f, position.y);
            actor.enabled = true; Physics.SyncTransforms(); actor.Move(Vector3.down * .12f);
            Assert.IsTrue(actor.isGrounded, "Room test station must have real support.");
        }
        private void Aim(Vector3 target)
        {
            Vector3 eye = session.room.transform.position + Vector3.up * eyeHeight;
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(target - eye, Vector3.up));
        }
        private void AimDirection(Vector3 direction)
        {
            Vector3 eye = session.room.transform.position + Vector3.up * eyeHeight;
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(direction, Vector3.up));
        }
        private void AssertRay(LabInteractable expected)
        {
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(user.view.transform.position, user.view.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(expected, hit.collider.GetComponentInParent<LabInteractable>(), "The real E ray must hit the intended pickup.");
        }
        private void AssertUnavailable()
        {
            Assert.IsFalse(owner.IsCollected); Assert.IsFalse(pickup.IsPacked);
            Assert.IsFalse(owner.inventorySuitcase.gameObject.activeInHierarchy);
            hud.Refresh(); Assert.IsFalse(hud.IsDisplaying(owner.suitcaseItemId));
        }
        private IEnumerator PickUpWithE()
        {
            Aim(caseProp.GetComponent<Collider>().bounds.center); AssertRay(caseProp);
            yield return Press(Key.E);
            Assert.IsTrue(pickup.IsHeld); Assert.IsTrue(user.IsCarryingRoomSuitcase);
            Assert.IsNull(user.HeldProp); Assert.IsFalse(caseProp.GetComponent<Collider>().enabled);
            AssertUnavailable();
        }
        private IEnumerator OpenWithLeftClick()
        {
            yield return PickUpWithE();
            AimDirection(Vector3.back);
            yield return Click();
            yield return WaitPhase(AdultSuitcasePickup.PackingPhase.Open, pickup.openSeconds + 4f);
            Assert.IsTrue(observed.Contains(AdultSuitcasePickup.PackingPhase.Opening));
            AssertUnavailable(); Assert.IsFalse(user.IsCarryingRoomSuitcase);
        }
        private IEnumerator TakeDocumentsWithE()
        {
            Stand(new Vector2(2f, 2.65f)); Aim(documents.GetComponent<Collider>().bounds.center); AssertRay(documents);
            yield return Press(Key.E);
            Assert.IsTrue(session.State.CanUse(owner.documentsItemId));
            Assert.IsFalse(documents.GetComponent<Collider>().enabled);
            hud.Refresh(); Assert.IsTrue(hud.IsDisplaying(owner.documentsItemId));
            Stand(new Vector2(3.25f, 2.3f)); Aim(caseProp.GetComponent<Collider>().bounds.center); AssertRay(caseProp);
        }
        private IEnumerator StartPackingWithE()
        {
            Aim(caseProp.GetComponent<Collider>().bounds.center); AssertRay(caseProp);
            yield return Press(Key.E);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Packing, pickup.Phase);
            AssertUnavailable();
        }

        [UnityTest] public IEnumerator InheritedCaseIsHiddenAndCannotDeployBeforePhysicalPacking()
        {
            Assert.IsTrue(session.State.CanUse(owner.suitcaseItemId), "The actual saved scene starts with inherited ownership.");
            AssertUnavailable(); Assert.IsFalse(owner.TryCollectFromRoom());
            session.CompleteTransition(WorldMode.Side);
            hud.Refresh(); Assert.IsTrue(hud.IsVisible); Assert.IsFalse(hud.IsDisplaying(owner.suitcaseItemId));
            yield return Press(Key.V); AssertUnavailable(); Assert.IsNull(owner.Held);
            session.CompleteTransition(WorldMode.Room);
        }
        [UnityTest] public IEnumerator EmptyOpenCaseRequiresDocumentsAndCannotBeCollectedByTheLegacyApi()
        {
            yield return OpenWithLeftClick();
            Aim(caseProp.GetComponent<Collider>().bounds.center); AssertRay(caseProp);
            yield return Press(Key.E);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Open, pickup.Phase);
            Assert.IsFalse(session.State.CanUse(owner.documentsItemId));
            Assert.IsFalse(owner.TryCollectFromRoom()); AssertUnavailable();
            StringAssert.Contains("文件", pickup.Prompt);
        }
        [UnityTest] public IEnumerator RealEAndLeftClickAnimateFilesThenCloseBeforeUnlockingExactlyOneCase()
        {
            longEdgeEvidence = new AdultCaseLongEdgeEvidence(session);
            yield return longEdgeEvidence.Capture("Closed", session.roomCamera);
            yield return OpenWithLeftClick();
            Aim(pickup.packingTarget.position); yield return InputFrames(2);
            yield return longEdgeEvidence.Capture("Open", session.roomCamera);
            yield return TakeDocumentsWithE(); yield return StartPackingWithE();
            yield return longEdgeEvidence.Capture("DocumentsFlight", session.roomCamera);
            bool closingCaptured = false;
            float deadline = Time.realtimeSinceStartup + pickup.packSeconds + pickup.closeSeconds + 6f;
            while (!owner.IsCollected && Time.realtimeSinceStartup < deadline)
            {
                AssertUnavailable(); SamplePhase();
                if (!closingCaptured && pickup.Phase == AdultSuitcasePickup.PackingPhase.Closing)
                { closingCaptured = true; yield return longEdgeEvidence.Capture("Closing", session.roomCamera); }
                else yield return null;
            }
            SamplePhase(); Assert.IsTrue(owner.IsCollected); Assert.IsTrue(pickup.IsPacked);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Collected, pickup.Phase);
            Assert.Less(observed.IndexOf(AdultSuitcasePickup.PackingPhase.Packing), observed.IndexOf(AdultSuitcasePickup.PackingPhase.Closing));
            Assert.Less(observed.IndexOf(AdultSuitcasePickup.PackingPhase.Closing), observed.IndexOf(AdultSuitcasePickup.PackingPhase.Collected));
            Assert.IsTrue(observed.Contains(AdultSuitcasePickup.PackingPhase.Closing));
            Assert.IsFalse(caseProp.GetComponent<Collider>().enabled);
            Assert.IsTrue(session.State.CanUse(owner.documentsItemId));
            Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == owner.suitcaseItemId));
            hud.Refresh(); Assert.IsTrue(hud.IsDisplaying(owner.suitcaseItemId)); Assert.IsFalse(hud.IsDisplaying(owner.documentsItemId));
            yield return Press(Key.E); yield return Click();
            Assert.IsFalse(pickup.TryCollect(user));
            Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == owner.suitcaseItemId));
            session.CompleteTransition(WorldMode.Side);
            yield return Press(Key.V);
            Assert.IsTrue(owner.HasDeployed); Assert.AreSame(owner.inventorySuitcase, owner.Held);
            Assert.IsTrue(owner.inventorySuitcase.IsFilled);
            yield return longEdgeEvidence.Capture("2D", session.sideCamera);
            longEdgeEvidence.AssertEvidenceRequested();
        }
        [UnityTest] public IEnumerator CancelPauseResetAndWorldSwitchCannotCommitAnIncompleteCase()
        {
            yield return PickUpWithE(); yield return Press(Key.C);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.WorldClosed, pickup.Phase);
            Assert.Less(Vector3.Distance(home, pickup.transform.position), .001f); AssertUnavailable();
            yield return OpenWithLeftClick(); yield return TakeDocumentsWithE(); yield return StartPackingWithE();
            yield return Press(Key.C);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Open, pickup.Phase); AssertUnavailable();
            Assert.IsTrue(session.State.CanUse(owner.documentsItemId));
            yield return StartPackingWithE(); yield return Press(Key.Escape);
            Assert.IsTrue(session.MenuOpen);
            var pausedPhase = pickup.Phase; Quaternion lid = pickup.lidPivot.localRotation;
            var flight = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Single(t => t.name == "WorkDocuments_Packing_Runtime");
            Vector3 flightPosition = flight.position;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.AreEqual(pausedPhase, pickup.Phase); AssertUnavailable();
            Assert.Less(Quaternion.Angle(lid, pickup.lidPivot.localRotation), .001f);
            Assert.Less(Vector3.Distance(flightPosition, flight.position), .001f);
            yield return Press(Key.Escape); Assert.IsFalse(session.MenuOpen);
            yield return Press(Key.C); Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Open, pickup.Phase); AssertUnavailable();
            yield return StartPackingWithE(); yield return Press(Key.R);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Open, pickup.Phase); AssertUnavailable();
            Assert.IsTrue(session.State.CanUse(owner.documentsItemId));
            yield return StartPackingWithE();
            // Test the real world-handoff production entry, without claiming mirror-animation traversal here.
            session.CompleteTransition(WorldMode.Side);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Open, pickup.Phase); AssertUnavailable();
            yield return Press(Key.V); AssertUnavailable();
            session.CompleteTransition(WorldMode.Room);
            Assert.IsTrue(session.State.CanUse(owner.documentsItemId));
        }
        [UnityTest] public IEnumerator WallAndExistingBedRejectFloorPlacementWithoutLosingTheHeldCase()
        {
            yield return PickUpWithE();
            // Static rev8 wall x=4.90875 and bed footprint x[-4.545,-2.015], z[2.09066,5.79066].
            // These are pre-existing room solids, not an artificial blocker or edited test collider.
            Stand(new Vector2(4.3f, 0)); AimDirection(Vector3.right);
            Vector3 heldLocal = pickup.transform.localPosition;
            yield return Click(); Assert.IsTrue(pickup.IsHeld); AssertUnavailable();
            Assert.Less(Vector3.Distance(heldLocal, pickup.transform.localPosition), .001f);
            Stand(new Vector2(-3.28f, 1.55f)); AimDirection(Vector3.forward);
            heldLocal = pickup.transform.localPosition;
            yield return Click(); Assert.IsTrue(pickup.IsHeld); AssertUnavailable();
            Assert.Less(Vector3.Distance(heldLocal, pickup.transform.localPosition), .001f);
            Assert.AreSame(user.view.transform, pickup.transform.parent);
        }

        [UnityTest] public IEnumerator HomeOccupiedByJayRecoversNearbyForCancelResetAndWorldHandoff()
        {
            for (int action = 0; action < 3; action++)
            {
                yield return PickUpWithE();
                // Fixture: after taking the case, Jay can occupy the now-empty authored home.
                Stand(new Vector2(home.x, home.z));
                if (action == 0) yield return Press(Key.C);
                else if (action == 1) yield return Press(Key.R);
                else session.CompleteTransition(WorldMode.Side);
                AssertUnavailable(); Assert.IsFalse(pickup.WaitingForClearHome, "This measured home has nearby clear floor.");
                Assert.AreEqual(AdultSuitcasePickup.PackingPhase.WorldClosed, pickup.Phase);
                Assert.IsFalse(pickup.OwnsRoomInput); Assert.IsTrue(caseProp.GetComponent<Collider>().enabled);
                Assert.Greater(Vector2.Distance(new Vector2(home.x, home.z),
                    new Vector2(pickup.transform.position.x, pickup.transform.position.z)), .05f);
                Assert.LessOrEqual(Vector2.Distance(new Vector2(home.x, home.z),
                    new Vector2(pickup.transform.position.x, pickup.transform.position.z)), Mathf.Clamp(pickup.cancelSearchRadius, .25f, 2f) + .002f);
                AssertNoCaseOverlap(actor);
                if (session.State.Mode != WorldMode.Room) session.CompleteTransition(WorldMode.Room);
                yield return InputFrames(2);
            }
        }
        [UnityTest] public IEnumerator MovableHomeObstructionUsesClearGroundWithoutChangingOwnership()
        {
            yield return PickUpWithE();
            // HomeSafety_CandidateProbe.json: south r=.75 is clear from spawn; the original station blocked it.
            // Keep this fixture about movable furniture; Jay-occupied cancellation is tested separately.
            Stand(new Vector2(-2.73675f, -.45f));
            var shape = pickup.GetComponent<BoxCollider>();
            // Synthetic movable furniture fixture, not a change to saved scene geometry.
            var blocker = AddCancellationBlocker(home + homeRotation * shape.center,
                shape.size + Vector3.one * .08f, homeRotation);
            yield return Press(Key.C);
            AssertUnavailable(); Assert.IsFalse(pickup.WaitingForClearHome);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.WorldClosed, pickup.Phase);
            Assert.IsTrue(shape.enabled); AssertNoCaseOverlap(blocker); AssertNoCaseOverlap(actor);
            Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == owner.suitcaseItemId));
        }
        [UnityTest] public IEnumerator FullyBlockedHomeDefersCollisionAndRecoversWithoutInputLockOrItemGrant()
        {
            yield return PickUpWithE();
            Stand(new Vector2(-2.73675f, -.45f));
            float extent = Mathf.Clamp(pickup.cancelSearchRadius, .25f, 2f) * 2f + 4f;
            // Deliberately occupy every bounded candidate while keeping Jay outside this test volume.
            var blocker = AddCancellationBlocker(new Vector3(home.x, 2f, home.z), new Vector3(extent, 4f, extent), Quaternion.identity);
            yield return Press(Key.C);
            Assert.IsTrue(pickup.WaitingForClearHome); AssertUnavailable();
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.WorldClosed, pickup.Phase);
            Assert.IsFalse(caseProp.GetComponent<Collider>().enabled); Assert.IsFalse(pickup.caseVisual.gameObject.activeSelf);
            Assert.IsFalse(pickup.IsHeld); Assert.IsFalse(pickup.OwnsRoomInput); Assert.IsFalse(user.BlocksRoomMovement);
            Assert.IsFalse(owner.BlocksPlayerInput); Assert.IsTrue(session.RoomInputActive);
            Vector3 playerBefore = session.room.transform.position;
            session.room.enabled = true;
            try { yield return Press(Key.W); }
            finally { if (session != null) session.room.enabled = false; }
            Assert.Greater(Vector3.Distance(playerBefore, session.room.transform.position), .002f,
                "Deferred recovery must still permit real room movement input.");
            session.Notify(); Assert.IsFalse(caseProp.GetComponent<Collider>().enabled, "Inventory refresh must not reactivate an occupied home.");
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(pickup.WaitingForClearHome); AssertUnavailable();
            session.CompleteTransition(WorldMode.Room);
            blocker.gameObject.SetActive(false); Physics.SyncTransforms();
            float deadline = Time.realtimeSinceStartup + 3f;
            while (pickup.WaitingForClearHome && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(pickup.WaitingForClearHome); AssertUnavailable();
            Assert.IsTrue(caseProp.GetComponent<Collider>().enabled); Assert.IsTrue(pickup.caseVisual.gameObject.activeSelf);
            Assert.IsFalse(caseProp.IsHeld); Assert.Less(Vector3.Distance(home, pickup.transform.position), .001f);
            AssertNoCaseOverlap(actor);
        }
        private BoxCollider AddCancellationBlocker(Vector3 position, Vector3 size, Quaternion rotation)
        {
            var value = new GameObject("PackingCancellation_TestBlocker", typeof(BoxCollider)); cancellationBlockers.Add(value);
            value.transform.SetPositionAndRotation(position, rotation);
            var box = value.GetComponent<BoxCollider>(); box.size = size; Physics.SyncTransforms(); return box;
        }
        private void AssertNoCaseOverlap(Collider excluded)
        {
            var box = pickup.GetComponent<BoxCollider>(); var scale = box.transform.lossyScale;
            Vector3 half = Vector3.Scale(box.size * .5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            Physics.SyncTransforms();
            Assert.That(Physics.OverlapBox(box.transform.TransformPoint(box.center), half, box.transform.rotation,
                Physics.AllLayers, QueryTriggerInteraction.Ignore), Has.No.Member(excluded), "Restored full-size case overlaps an existing solid.");
        }

        private IEnumerator WaitPhase(AdultSuitcasePickup.PackingPhase target, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (pickup.Phase != target && Time.realtimeSinceStartup < deadline)
            { SamplePhase(); yield return null; }
            SamplePhase(); Assert.AreEqual(target, pickup.Phase);
        }
        private void SamplePhase()
        {
            if (longEdgeEvidence != null) longEdgeEvidence.Sample();
            if (pickup != null && (observed.Count == 0 || observed[observed.Count - 1] != pickup.Phase)) observed.Add(pickup.Phase);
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
            int target = inputFrames + count; float deadline = Time.realtimeSinceStartup + 8f;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) { SamplePhase(); yield return null; }
            SamplePhase(); Assert.GreaterOrEqual(inputFrames, target, "Real input updates did not advance.");
        }
        private IEnumerator Press(params Key[] keys)
        {
            requestedKeys = keys; yield return InputFrames(2);
            requestedKeys = new Key[0]; yield return InputFrames(2);
        }
        private IEnumerator Click()
        {
            mouseButtons = 1; yield return InputFrames(2);
            mouseButtons = 0; yield return InputFrames(2);
        }
    }
}
