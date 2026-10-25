using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // An isolated collision regression, not a continuous route test. Teleports select
    // safe authored floors; the suitcase and book use their real production workflows.
    public sealed class AdultBookDoorSafetyPlayTests
    {
        private const float Step = .01f, PlaneZ = 40f;
        private GameSession session;
        private AdultSuitcaseController owner;
        private AdultWorkSuitcase bag;
        private WeightedPressurePlate plate;
        private LockedDoor door;
        private CarryableBlock book;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            owner = session.adultSuitcase; Assert.IsNotNull(owner);
            bag = owner.inventorySuitcase; Assert.IsNotNull(bag);
            plate = Object.FindObjectsByType<WeightedPressurePlate>(FindObjectsSortMode.None)
                .Single(value => value.name == "Pressure_E");
            door = plate.doors.Single(); Assert.AreEqual("Door_E", door.name);
            book = AdultBookTestFlow.Book(session, "BookProjector_Climb");

            session.CompleteTransition(WorldMode.Room);
            var pickup = Object.FindFirstObjectByType<AdultSuitcasePickup>(); Assert.IsNotNull(pickup);
            var suitcaseProp = pickup.GetComponent<LabInteractable>();
            Assert.IsTrue(suitcaseProp.GetComponent<Collider>().enabled);
            Assert.IsTrue(suitcaseProp.Interact(session.checkpoints.interactor));
            Assert.IsTrue(pickup.IsCollected);
            var documents = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.kind == InteractionKind.Acquire && value.itemId == "work_documents");
            Assert.IsTrue(documents.Interact(session.checkpoints.interactor));
            Assert.IsTrue(session.State.CanUse("work_documents"));
            session.CompleteTransition(WorldMode.Side);

            StandAt(plate.transform.position.x - 1.2f, 4.9f);
            Assert.IsTrue(owner.TryDeploy(), "The real inventory case must deploy beside E's button.");
            Assert.AreSame(bag, owner.Held);
            Assert.IsTrue(owner.TryMoveTo(new Vector3(plate.transform.position.x, bag.transform.position.y, PlaneZ)));
            Assert.IsTrue(owner.TryMoveTo(new Vector3(plate.transform.position.x, 5.3f, PlaneZ)));
            Assert.IsTrue(owner.TryPlace());
            for (int i = 0; i < 100; i++) bag.TickGravity(Step);
            plate.Evaluate();
            Assert.IsTrue(bag.IsSettled); Assert.IsTrue(plate.IsPressed); Assert.IsTrue(door.IsOpen);
            Assert.AreEqual(3f, plate.DetectedMass, .01f);
            yield return null;
            StandAt(256f + 43.15f, 2.5f);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (session != null)
            {
                session.checkpoints.interactor.ReturnHeld();
                session.CancelAdultOperations();
                session.CompleteTransition(WorldMode.Room);
            }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }

        private void StandAt(float x, float floor)
        {
            session.side.Teleport(new Vector3(x, floor + .06f, PlaneZ));
            Physics.SyncTransforms();
            int respawns = session.checkpoints.RespawnCount;
            for (int i = 0; i < 120 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
            Assert.IsTrue(session.side.Grounded, "Missing safe authored floor at " + x + ", " + floor);
        }

        private Bounds DoorClosedBounds()
        {
            var box = door.solidCollider as BoxCollider; Assert.IsNotNull(box);
            return new Bounds(box.transform.TransformPoint(box.center), Vector3.Scale(box.size, box.transform.lossyScale));
        }

        [UnityTest] public IEnumerator AConfirmedBookAcrossTheOpenDoorPreventsClosingUntilItsShadowClears()
        {
            // The player can leave the suitcase on E's button, return to the room,
            // and aim a horizontal book across the open doorway from safe ground.
            yield return AdultBookTestFlow.PlaceForRoute(session, book,
                new Vector2(door.transform.position.x, 7f), 0f);
            var motion = session.projection.GetGravity(book.blockId, LifeAge.Adult);
            Assert.IsNotNull(motion);
            for (int i = 0; i < 500 && !motion.IsSettled; i++) session.projection.TickGravity(Step);
            Assert.IsTrue(motion.IsSettled, "The actual book hull must settle before recalling the case.");
            Assert.IsTrue(book.IsStoredInMirror); Assert.IsTrue(motion.Platform.HasSnapshot);
            Assert.IsTrue(motion.Platform.solid.enabled);
            Assert.IsTrue(DoorClosedBounds().Intersects(motion.Platform.solid.bounds),
                "This regression must put the solid book shadow inside the closing leaf's authored volume.");
            Assert.IsFalse(DoorClosedBounds().Intersects(session.side.GetComponent<CharacterController>().bounds),
                "Jay must not be the reason the door waits.");
            Assert.IsTrue(door.IsOpen); Assert.IsFalse(door.solidCollider.enabled);

            Assert.IsTrue(owner.TryRecall(), "The button's same suitcase must recall through the public inventory operation.");
            Assert.IsFalse(bag.gameObject.activeInHierarchy);
            plate.Evaluate();
            Assert.IsFalse(plate.IsPressed); Assert.AreEqual(0f, plate.DetectedMass, .001f);
            Assert.IsTrue(door.IsOpen,
                "Releasing E's button must wait for the solid book shadow instead of closing the door through it.");
            Assert.IsFalse(door.solidCollider.enabled);
            for (int i = 0; i < 150; i++) { session.projection.TickGravity(Step); plate.Evaluate(); }
            Assert.IsTrue(motion.IsSettled, "Removing its suitcase support must let the book settle on the authored floor.");
            Assert.IsTrue(door.IsOpen); Assert.IsFalse(door.solidCollider.enabled);

            session.CompleteTransition(WorldMode.Room);
            Assert.IsFalse(motion.Platform.HasSnapshot); Assert.IsFalse(motion.Platform.solid.enabled);
            Assert.IsFalse(book.IsStoredInMirror);
            // Plates pause in the room and retry naturally once the side world resumes.
            session.CompleteTransition(WorldMode.Side); plate.Evaluate();
            Assert.IsFalse(door.IsOpen, "The released door must close once room return has cleared the book shadow.");
            Assert.IsTrue(door.solidCollider.enabled);
            Assert.AreSame(bag, owner.inventorySuitcase); Assert.IsTrue(session.State.CanUse("suitcase"));
        }

        [UnityTest] public IEnumerator AnUnconfirmedBookPreviewDoesNotReserveTheDoorOpening()
        {
            session.CompleteTransition(WorldMode.Room);
            var user = session.checkpoints.interactor;
            Assert.IsTrue(book.GetComponent<LabInteractable>().Interact(user));
            Assert.IsTrue(user.BeginPlacement());
            yield return null; yield return null;
            session.presentation.SyncMirrorView();
            AdultBookTestFlow.SetSourcePose(session, book, new Vector2(door.transform.position.x, 7f), 0f);
            Assert.IsTrue(session.projection.UpdatePreview());
            var preview = session.projection.GetPreview(book.blockId); Assert.IsNotNull(preview);
            Assert.IsFalse(preview.solid.enabled, "Only the non-solid positioning preview exists before confirmation.");
            Assert.IsNull(session.projection.GetGravity(book.blockId, LifeAge.Adult));
            Assert.IsTrue(DoorClosedBounds().Intersects(preview.GetComponent<Renderer>().bounds),
                "The preview must visibly cross the doorway for this exclusion to be meaningful.");
            Assert.IsTrue(door.CanSetOpen(false, session), "A non-solid book preview must not prevent closure.");

            user.ReturnHeld();
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(owner.TryRecall()); plate.Evaluate();
            Assert.IsFalse(door.IsOpen); Assert.IsTrue(door.solidCollider.enabled);
            Assert.IsFalse(book.IsStoredInMirror);
        }
    }
}
