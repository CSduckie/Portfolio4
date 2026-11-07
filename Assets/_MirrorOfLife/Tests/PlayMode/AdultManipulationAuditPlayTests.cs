using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultManipulationAuditPlayTests
    {
        private GameSession session;
        private const float LowerX = 256f, PlaneZ = 40f, Step = .01f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = false; session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (session != null) session.CancelAdultOperations();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }
        private T Named<T>(string name) where T : Component
        {
            var value = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .SingleOrDefault(item => item.name == name);
            Assert.IsNotNull(value, "Missing authored object: " + name); return value;
        }
        private void TakeRoomItem(string itemId)
        {
            session.CompleteTransition(WorldMode.Room);
            var prop = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.kind == InteractionKind.Acquire && value.itemId == itemId);
            Assert.IsTrue(prop.Interact(session.checkpoints.interactor)); Assert.IsTrue(session.State.CanUse(itemId));
        }
        private void Stand(float x, float floor)
        {
            session.side.Teleport(new Vector3(x, floor + .06f, PlaneZ));
            for (int i = 0; i < 120 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded, "No ground at " + session.side.transform.position);
        }
        private void WalkAndLand(float x, float floor)
        {
            int respawns = session.checkpoints.RespawnCount;
            for (int i = 0; i < 600 && Mathf.Abs(session.side.transform.position.x - x) > .04f; i++)
                session.side.Tick(Mathf.Sign(x - session.side.transform.position.x), false, Step);
            for (int i = 0; i < 200 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount, "Traversal must not hide a respawn.");
            Assert.AreEqual(x, session.side.transform.position.x, .12f, "Blocked at " + session.side.transform.position);
            Assert.IsTrue(session.side.Grounded); Assert.AreEqual(floor, session.side.transform.position.y, .16f);
        }
        private void AimAtRoomPropFromAuthoredApproach(LabInteractable prop)
        {
            var collider = prop.GetComponent<Collider>(); Assert.IsNotNull(collider); Assert.IsTrue(collider.enabled);
            Vector3 target = collider.bounds.center;
            var actor = session.room.GetComponent<CharacterController>();
            float eyeHeight = Mathf.Max(1.2f, session.room.view.position.y - session.room.transform.position.y);
            actor.enabled = false;
            session.room.transform.SetPositionAndRotation(AdultBookTestFlow.AuthoredRoomApproach(prop), Quaternion.identity);
            actor.enabled = true; Physics.SyncTransforms(); actor.Move(Vector3.down * .15f);
            Assert.IsTrue(actor.isGrounded, "The room approach must have a real walkable floor: " + prop.name);
            Vector3 eye = session.room.transform.position + Vector3.up * eyeHeight;
            var view = session.checkpoints.interactor.view;
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(target - eye));
            Physics.SyncTransforms();
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(view.transform.position, view.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                "No room-interaction ray hit for " + prop.name);
            Assert.AreSame(prop, hit.collider.GetComponentInParent<LabInteractable>(),
                prop.name + " is hidden from an ordinary room approach by " + hit.collider.name);
        }

        [UnityTest] public IEnumerator AuthoredRoomToolsAndBothPhysicalBooksAreReachableByTheInteractionRay()
        {
            session.CompleteTransition(WorldMode.Room);
            var suitcase = Object.FindFirstObjectByType<AdultSuitcasePickup>();
            var suitcaseProp = suitcase.GetComponent<LabInteractable>();
            AimAtRoomPropFromAuthoredApproach(suitcaseProp);
            yield return AdultSuitcaseTestFlow.OpenRoomCase(session);
            foreach (string name in new[] { "MousePickup", "WorkDocuments" })
            {
                var prop = Named<LabInteractable>(name); AimAtRoomPropFromAuthoredApproach(prop);
                Assert.IsTrue(prop.Interact(session.checkpoints.interactor));
                Assert.IsTrue(session.State.CanUse(prop.itemId));
            }
            yield return AdultSuitcaseTestFlow.PackOpenCase(session, false);
            foreach (string name in new[] { "BookProjector_Climb", "BookProjector_Islands" })
            {
                var prop = Named<LabInteractable>(name); AimAtRoomPropFromAuthoredApproach(prop);
                Assert.IsTrue(prop.Interact(session.checkpoints.interactor));
                var book = prop.GetComponent<CarryableBlock>(); Assert.IsNotNull(book);
                Assert.AreSame(prop, session.checkpoints.interactor.HeldProp);
                Assert.AreEqual(CarryableBlockState.Held, book.State); Assert.IsTrue(session.State.CanUse("book"));
                session.checkpoints.interactor.ReturnHeld();
                Assert.AreEqual(CarryableBlockState.Dynamic, book.State);
            }
            yield return null;
        }

        [UnityTest] public IEnumerator PlacedMouseBlockSupportsJayAndCancelledPreviewsSurviveRoomReturnAndRespawn()
        {
            TakeRoomItem("mouse"); session.CompleteTransition(WorldMode.Side); Stand(224f, 0);
            var mouse = session.adultMouse; var block = Named<AdultDraggableBlock>("MouseBlock_01");
            Assert.IsTrue(mouse.TryBeginDrag(block));
            mouse.UpdateDrag(new Vector3(230.25f, .56f, PlaneZ));
            Assert.IsTrue(mouse.UpdateDrag(new Vector3(230.25f, -.55f, PlaneZ)));
            Assert.IsTrue(mouse.TryRelease()); yield return null;
            Vector3 committed = block.transform.position;
            Stand(committed.x, block.solid.bounds.max.y);
            Assert.AreSame(block.solid, session.side.SupportCollider);
            Assert.IsFalse(mouse.TryBeginDrag(block), "A supporting block must not disappear from under Jay.");
            Stand(232f, 0); Assert.IsTrue(mouse.TryBeginDrag(block));
            mouse.UpdateDrag(committed + Vector3.up * 1.5f);
            Assert.AreEqual(committed, block.transform.position);
            session.CompleteTransition(WorldMode.Room);
            Assert.IsFalse(mouse.IsDragging); Assert.AreEqual(committed, block.transform.position);
            yield return null;
            session.CompleteTransition(WorldMode.Side); Stand(232f, 0);
            Assert.IsTrue(mouse.TryBeginDrag(block));
            mouse.UpdateDrag(committed + Vector3.up * 1.5f);
            session.checkpoints.Respawn("Mouse preview recovery audit");
            Assert.IsFalse(mouse.IsDragging); Assert.AreEqual(committed, block.transform.position);
            Assert.IsTrue(block.solid.enabled); Assert.IsFalse(block.solid.isTrigger);
        }

        [UnityTest] public IEnumerator ARealBookSupportsJayThenRoomReturnClearsItsHullAndEjectsItsSource()
        {
            var book = AdultBookTestFlow.Book(session, "BookProjector_Climb");
            Stand(LowerX + 20.05f, .8f);
            yield return AdultBookTestFlow.PlaceForRoute(session, book, AdultBookTestFlow.ClimbCenter, AdultBookTestFlow.ClimbAngle);
            var motion = session.projection.GetGravity(book.blockId, LifeAge.Adult);
            for (int i = 0; i < 100 && !motion.IsSettled; i++) session.projection.TickGravity(Step);
            Assert.IsTrue(motion.IsSettled);
            var solid = motion.Platform.solid; RaycastHit surface;
            float centerX = AdultBookTestFlow.ClimbCenter.x;
            Assert.IsTrue(solid.Raycast(new Ray(new Vector3(centerX, 12f, PlaneZ), Vector3.down), out surface, 20f));
            Stand(centerX, surface.point.y); Assert.AreSame(solid, session.side.SupportCollider);
            Assert.IsFalse(session.projection.CanRemoveBlock(book), "Direct removal must not take away Jay's current support.");
            // Returning to the room is explicitly allowed to clear every projection
            // and eject its physical source, just as it does for ordinary blocks.
            session.CompleteTransition(WorldMode.Room);
            Assert.IsFalse(motion.Platform.HasSnapshot); Assert.IsFalse(solid.enabled);
            Assert.IsFalse(book.IsStoredInMirror); Assert.AreEqual(CarryableBlockState.Dynamic, book.State);
            Assert.IsTrue(book.Body.useGravity); Assert.IsFalse(book.Body.isKinematic);
            Assert.IsTrue(book.GetComponentsInChildren<Renderer>(true).All(value => value.enabled));
            Assert.IsTrue(book.GetComponentsInChildren<Collider>(true).All(value => value.enabled));
            Assert.IsTrue(book.CanOccupyCurrentPose());
            Assert.IsTrue(book.GetComponent<LabInteractable>().Interact(session.checkpoints.interactor));
            Assert.AreSame(book.GetComponent<LabInteractable>(), session.checkpoints.interactor.HeldProp);
            session.checkpoints.interactor.ReturnHeld();
            yield return null;
        }

        [UnityTest] public IEnumerator TheTallLandingDescendsIntoTheLowerGlassGalleryWithoutAHiddenDeadEnd()
        {
            Stand(LowerX + 35f, 4.9f);
            var leftGlass = Named<AdultBreakableGlass>("LowerArch_LeftGlass");
            Assert.IsFalse(leftGlass.TryInteract(session),
                "The downward bat line crosses the high landing's solid edge and must not reach through it.");
            WalkAndLand(LowerX + 37.6f, 2.5f);
            Assert.IsTrue(leftGlass.TryInteract(session), "After descending, the first glass must be reachable from clear ground.");
            var rightGlass = Named<AdultBreakableGlass>("LowerArch_RightGlass");
            Assert.IsTrue(rightGlass.TryInteract(session), "The bat must reach the second glass below the gallery roof.");
            WalkAndLand(LowerX + 43.15f, 2.5f);
            Assert.IsTrue(leftGlass.IsBroken); Assert.IsTrue(rightGlass.IsBroken);
            yield return null;
        }
    }
}
