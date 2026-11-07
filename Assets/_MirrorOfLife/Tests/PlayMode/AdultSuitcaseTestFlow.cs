using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MirrorOfLife.Tests
{
    // Setup for isolated API/collision regressions, not a claim of continuous walking or real E input.
    // Uses the production pickup, floor-clearance, animation and commit paths; never grants flags/items.
    public static class AdultSuitcaseTestFlow
    {
        public static IEnumerator OpenRoomCase(GameSession session)
        {
            if (session.State.Mode != WorldMode.Room) session.CompleteTransition(WorldMode.Room);
            var owner = session.adultSuitcase; Assert.IsNotNull(owner);
            var pickup = owner.roomPickup; Assert.IsNotNull(pickup);
            Assert.IsTrue(pickup.enablePackingWorkflow);
            string reason; Assert.IsTrue(pickup.ValidateConfiguration(out reason), reason);
            var user = session.checkpoints.interactor;
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.WorldClosed, pickup.Phase);
            Assert.IsFalse(owner.IsCollected); Assert.IsFalse(owner.TryCollectFromRoom());
            Assert.IsTrue(pickup.GetComponent<LabInteractable>().Interact(user));
            Assert.IsTrue(pickup.IsHeld); Assert.IsFalse(owner.IsCollected);
            Assert.IsNull(user.HeldProp, "The case must not enter the book projection pipeline.");
            Assert.IsFalse(pickup.GetComponent<Collider>().enabled);
            Assert.IsFalse(owner.TryCollectFromRoom(), "The old API must not bypass physical packing.");
            // Only the camera aims at candidates. No actor teleport or fixture geometry edit is needed.
            bool placed = false;
            Vector3 eye = user.view.transform.position;
            foreach (float yaw in new[] { 90f, 0f, 180f, 270f, 45f, 135f, 225f, 315f })
            {
                AdultBookTestFlow.AimRoomView(session, eye, Quaternion.Euler(0, yaw, 0));
                if (pickup.TryPlaceOnFloor(user)) { placed = true; break; }
                Assert.IsTrue(pickup.IsHeld, "Rejected placement must keep the case in hand.");
            }
            Assert.IsTrue(placed, "No real floor candidate fits from this test's current room station.");
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Opening, pickup.Phase);
            Assert.IsFalse(owner.IsCollected); Assert.IsFalse(pickup.IsPacked);
            yield return WaitFor(pickup, AdultSuitcasePickup.PackingPhase.Open, pickup.openSeconds);
            Assert.IsFalse(owner.IsCollected); Assert.IsTrue(pickup.GetComponent<Collider>().enabled);
        }
        public static IEnumerator PackOpenCase(GameSession session, bool collectDocuments)
        {
            var owner = session.adultSuitcase; var pickup = owner.roomPickup;
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Open, pickup.Phase);
            if (collectDocuments && !session.State.CanUse(owner.documentsItemId))
            {
                var files = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None).Single(p =>
                    p.gameObject.scene == session.gameObject.scene && p.kind == InteractionKind.Acquire && p.itemId == owner.documentsItemId);
                Assert.IsTrue(files.Interact(session.checkpoints.interactor));
                Assert.IsTrue(session.State.CanUse(owner.documentsItemId));
            }
            Assert.IsTrue(session.State.CanUse(owner.documentsItemId));
            Assert.IsTrue(pickup.GetComponent<LabInteractable>().Interact(session.checkpoints.interactor));
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Packing, pickup.Phase);
            Assert.IsFalse(owner.IsCollected); Assert.IsFalse(pickup.IsPacked);
            float deadline = Time.realtimeSinceStartup + pickup.packSeconds + pickup.closeSeconds + 8f;
            bool observedClosing = false;
            while (!owner.IsCollected && Time.realtimeSinceStartup < deadline)
            {
                Assert.IsFalse(pickup.IsPacked, "No partial animation may grant the packed flag.");
                Assert.IsFalse(owner.inventorySuitcase.gameObject.activeInHierarchy);
                if (pickup.Phase == AdultSuitcasePickup.PackingPhase.Closing) observedClosing = true;
                yield return null;
            }
            Assert.IsTrue(observedClosing, "Packing must include the closing phase.");
            Assert.IsTrue(owner.IsCollected); Assert.IsTrue(pickup.IsPacked);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Collected, pickup.Phase);
            Assert.IsFalse(pickup.GetComponent<Collider>().enabled);
            Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == owner.suitcaseItemId));
            Assert.IsTrue(session.State.CanUse(owner.documentsItemId), "Packed files still supply the existing IsFilled mass contract.");
            Assert.IsFalse(pickup.GetComponent<LabInteractable>().Interact(session.checkpoints.interactor));
            Assert.IsNull(session.checkpoints.interactor.HeldProp);
            Assert.IsFalse(session.checkpoints.interactor.IsCarryingRoomSuitcase);
            yield return null;
        }
        public static IEnumerator CollectAndPack(GameSession session)
        {
            yield return OpenRoomCase(session);
            yield return PackOpenCase(session, true);
        }
        public static IEnumerator WaitFor(AdultSuitcasePickup pickup, AdultSuitcasePickup.PackingPhase phase, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + Mathf.Max(.05f, seconds) + 8f;
            while (pickup.Phase != phase && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(phase, pickup.Phase, "Physical suitcase animation did not reach its expected phase.");
            yield return null;
        }
    }
}
