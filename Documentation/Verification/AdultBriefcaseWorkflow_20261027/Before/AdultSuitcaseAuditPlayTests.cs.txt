using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultSuitcaseAuditPlayTests
    {
        private GameSession session;
        private AdultSuitcaseController owner;
        private AdultWorkSuitcase bag;
        private const float Step = .01f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            owner = session.adultSuitcase; bag = owner.inventorySuitcase;
            Assert.IsNotNull(bag);
            session.CompleteTransition(WorldMode.Room);
            var pickup = Object.FindFirstObjectByType<AdultSuitcasePickup>();
            Assert.IsTrue(pickup.GetComponent<LabInteractable>().Interact(session.checkpoints.interactor));
            var documents = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.kind == InteractionKind.Acquire && value.itemId == "work_documents");
            Assert.IsTrue(documents.Interact(session.checkpoints.interactor));
            session.CompleteTransition(WorldMode.Side);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (owner != null) owner.CancelHolding();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }

        private void StandAt(Vector3 floor)
        {
            session.side.Teleport(floor + Vector3.up * .06f);
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded);
        }

        [UnityTest] public IEnumerator DoorCannotCloseThroughTheSameSuitcaseRedeployedWhileJayHoldsItOpen()
        {
            var plate = Object.FindObjectsByType<WeightedPressurePlate>(FindObjectsSortMode.None)
                .Single(value => value.name == "Pressure_A");
            var door = plate.doors.Single();
            var doorBox = door.solidCollider as BoxCollider; Assert.IsNotNull(doorBox);
            Vector3 floor = plate.transform.position;
            StandAt(floor + Vector3.left * 1.2f);
            Assert.IsTrue(owner.TryDeploy());
            Assert.IsTrue(owner.TryMoveTo(new Vector3(floor.x, bag.transform.position.y, floor.z)));
            Assert.IsTrue(owner.TryMoveTo(floor + Vector3.up * .4f));
            Assert.IsTrue(owner.TryPlace());
            for (int i = 0; i < 100; i++) bag.TickGravity(Step);
            plate.Evaluate(); Assert.IsTrue(door.IsOpen);
            yield return null;

            // Jay can normally stop in the doorway and remotely recall the button's case.
            // The existing player closure guard intentionally leaves the door open.
            Vector3 doorwayFloor = new Vector3(door.transform.position.x, floor.y, floor.z);
            StandAt(doorwayFloor);
            Assert.IsTrue(owner.TryRecall()); plate.Evaluate(); Assert.IsTrue(door.IsOpen);
            yield return null;
            Assert.IsTrue(owner.TryDeploy());
            Assert.AreEqual(doorwayFloor.x, bag.transform.position.x, .001f,
                "Gate A has enough headroom for the ordinary overhead deployment.");
            Assert.IsTrue(owner.TryPlace());
            yield return null;
            Assert.IsFalse(owner.BlocksPlayerInput, "The place-confirmation frame must finish before Jay walks.");
            Assert.IsTrue(session.SideInputActive);
            for (int i = 0; i < 100; i++) bag.TickGravity(Step);
            Assert.IsTrue(bag.IsSettled, "The placed case rests on Jay before he walks out from underneath it.");

            // Run the real motor, gravity, and plate evaluation as Jay walks clear.
            // A disabled door's bounds are empty, so use its authored box for the precondition.
            var closedBounds = new Bounds(doorBox.transform.TransformPoint(doorBox.center),
                Vector3.Scale(doorBox.size, doorBox.transform.lossyScale));
            Assert.IsTrue(closedBounds.Intersects(bag.solid.bounds));
            for (int i = 0; i < 100; i++)
            {
                session.side.Tick(1, false, Step); bag.TickGravity(Step); plate.Evaluate();
                if (session.side.transform.position.x > doorwayFloor.x + 1.2f) break;
                yield return null;
            }
            Assert.Greater(session.side.transform.position.x, doorwayFloor.x + 1.2f,
                "Jay must actually leave the doorway before checking the suitcase closure guard. " +
                "InputActive=" + session.SideInputActive + ", held=" + (owner.Held != null) +
                ", doorOpen=" + door.IsOpen + ", suitcase=" + bag.transform.position +
                ", support=" + (bag.SupportCollider != null ? bag.SupportCollider.name : "none") +
                ", uphillBlocked=" + session.side.UphillBlocked);
            Assert.IsFalse(plate.IsPressed);
            Vector3 separation; float depth;
            bool intersects = door.solidCollider.enabled && bag.gameObject.activeInHierarchy && Physics.ComputePenetration(
                door.solidCollider, door.transform.position, door.transform.rotation,
                bag.solid, bag.transform.position, bag.transform.rotation, out separation, out depth);
            Assert.IsFalse(intersects,
                "Releasing the button must not activate the closing door inside the redeployed solid suitcase.");
            Assert.IsTrue(door.IsOpen, "The door must wait until the placed suitcase clears its opening.");
            Assert.AreSame(bag, owner.inventorySuitcase);
            Assert.IsTrue(owner.TryRecall());
            yield return null;
            plate.Evaluate();
            Assert.IsFalse(owner.HasDeployed); Assert.AreSame(bag, owner.inventorySuitcase);
            Assert.IsFalse(door.IsOpen, "Recalling the blocking suitcase must let the released plate close its door again.");
        }
    }
}
