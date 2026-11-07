using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultSuitcasePlayTests
    {
        private GameSession session;
        private AdultSuitcaseController owner;
        private AdultWorkSuitcase bag;
        private WeightedPressurePlate plate;
        private LockedDoor door;
        private GameObject fixture;
        private Vector3 origin;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = false; session.sideInteractor.enabled = false;
            Assert.IsTrue(session.State.TryGrow(LifeAge.Student, "adult_suitcase_fixture"));
            session.CompleteTransition(WorldMode.Side); session.side.Teleport(new Vector3(1600, 0, 80));
            origin = SideInteractor.InteractionOrigin(session); fixture = new GameObject("AdultSuitcaseFixture");
            owner = session.gameObject.AddComponent<AdultSuitcaseController>(); owner.session = session; session.adultSuitcase = owner;
            Cube("Floor", new Vector3(2, -1, 0), new Vector3(12, .2f, 3));
            bag = Cube("WorkSuitcase", Vector3.right * 1.5f, new Vector3(.8f, 1, 1)).AddComponent<AdultWorkSuitcase>();
            bag.session = session; bag.owner = owner;
            door = Cube("PressureDoor", new Vector3(8, 0, 0), new Vector3(.2f, 2, 1)).AddComponent<LockedDoor>(); door.session = session;
            var pad = Cube("LivePressurePad", new Vector3(1.5f, -.83f, 0), new Vector3(.9f, .14f, 1.1f));
            plate = pad.AddComponent<WeightedPressurePlate>(); plate.session = session; plate.latch = false;
            plate.allowPlayer = false; plate.requiredMass = 2.5f; plate.doors = new[] { door };
            Physics.SyncTransforms();
        }
        [UnityTearDown] public IEnumerator Cleanup()
        { if (fixture != null) Object.Destroy(fixture); yield return null; }
        private GameObject Cube(string name, Vector3 offset, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(fixture.transform);
            go.transform.position = origin + offset; go.transform.localScale = size; return go;
        }
        private void Fill() { session.State.Acquire("suitcase"); session.State.Acquire("work_documents"); bag.RefreshMass(); }
        private void Settle()
        {
            for (int i = 0; i < 150; i++) { bag.TickGravity(.02f); plate.Evaluate(); }
            Assert.IsTrue(bag.IsSettled); Physics.SyncTransforms();
        }
        [UnityTest] public IEnumerator EmptyCaseDoesNotWeighDownPlateUntilBothInventoryItemsAreOwned()
        {
            bag.RefreshMass(); Settle(); Assert.IsFalse(bag.IsFilled); Assert.IsFalse(bag.weight.ContributesWeight);
            Assert.IsFalse(plate.IsPressed); Assert.IsFalse(door.IsOpen); Assert.IsFalse(owner.TryLift(bag));
            session.State.Acquire("suitcase"); bag.RefreshMass(); plate.Evaluate();
            Assert.IsFalse(plate.IsPressed); Assert.AreEqual(0, bag.weight.EffectiveMass);
            session.State.Acquire("work_documents"); bag.RefreshMass(); plate.Evaluate();
            Assert.IsTrue(bag.IsFilled); Assert.IsTrue(plate.IsPressed); Assert.IsTrue(door.IsOpen);
            Assert.AreEqual(bag.filledMass, plate.DetectedMass, .001f); yield return null;
        }
        [UnityTest] public IEnumerator PlacedFilledCaseFallsOntoButtonAndLiftingReleasesDoor()
        {
            Fill(); Settle(); Assert.IsTrue(owner.TryLift(bag));
            Assert.IsTrue(owner.TryMoveTo(bag.transform.position + Vector3.up * 2));
            Assert.IsFalse(bag.weight.ContributesWeight); plate.Evaluate(); Assert.IsFalse(door.IsOpen);
            float before = bag.transform.position.y; Assert.IsTrue(owner.TryPlace());
            bag.TickGravity(.05f); Assert.Less(bag.transform.position.y, before);
            Settle(); Assert.IsTrue(plate.IsPressed); Assert.IsTrue(door.IsOpen); Assert.IsFalse(plate.IsLatched);
            Assert.IsTrue(owner.TryLift(bag)); plate.Evaluate();
            Assert.IsFalse(plate.IsPressed); Assert.IsFalse(door.IsOpen, "This adult button must release rather than latch.");
            Assert.IsTrue(owner.BlocksPlayerInput); Assert.IsFalse(session.SideInputActive);
            yield return null;
        }
        [UnityTest] public IEnumerator CancelRestoresTheOriginalSolidAndRoomModeCannotPlaceIt()
        {
            Fill(); Settle(); Vector3 home = bag.transform.position;
            Assert.IsTrue(owner.TryLift(bag)); Assert.IsTrue(owner.TryMoveTo(home + new Vector3(.5f, 1, 0)));
            Assert.IsTrue(bag.solid.isTrigger); owner.CancelHolding(); Physics.SyncTransforms();
            Assert.AreEqual(home, bag.transform.position); Assert.IsFalse(bag.IsHeld); Assert.IsFalse(bag.solid.isTrigger);
            Assert.IsFalse(owner.BlocksPlayerInput); Assert.IsTrue(bag.weight.ContributesWeight);
            Assert.IsTrue(owner.TryLift(bag)); session.State.Mode = WorldMode.Room;
            Assert.IsFalse(owner.TryMoveTo(home + Vector3.up)); Assert.IsFalse(owner.TryPlace());
            owner.CancelHolding(); Assert.AreEqual(home, bag.transform.position); yield return null;
        }
        [UnityTest] public IEnumerator CaseCannotSweepThroughWallOrOverlapPlayerEvenWhenTerrainMaskExcludesPlayer()
        {
            Fill(); Settle(); Assert.IsTrue(owner.TryLift(bag));
            Vector3 before = bag.transform.position;
            Cube("Wall", new Vector3(2.7f, 0, 0), new Vector3(.1f, 3, 2)); Physics.SyncTransforms();
            Assert.IsFalse(owner.TryMoveTo(new Vector3(origin.x + 4, before.y, before.z)), "A clear endpoint across a wall is still blocked.");
            Assert.AreEqual(before, bag.transform.position);
            owner.collisionMask = 0;
            Assert.IsFalse(owner.TryMoveTo(origin), "Player exclusion from the terrain mask cannot permit overlap.");
            Assert.AreEqual(before, bag.transform.position); owner.CancelHolding();
            session.side.Teleport(new Vector3(bag.transform.position.x, bag.solid.bounds.max.y + .04f, origin.z));
            Assert.IsFalse(owner.TryLift(bag), "Jay must step off his supporting suitcase before lifting it.");
            yield return null;
        }
        [UnityTest] public IEnumerator PlayerCanCrossExcludedCaseWhileItHoldsThePressurePlate()
        {
            var actor = session.side.GetComponent<CharacterController>();
            bag.gameObject.layer = LayerMask.NameToLayer("SidePuzzleItem");
            bag.solid.excludeLayers = 1 << actor.gameObject.layer;
            actor.excludeLayers |= 1 << bag.gameObject.layer;
            Fill(); Settle();
            Assert.IsTrue(owner.TryLift(bag));
            Assert.IsTrue(owner.TryMoveTo(origin), "The case can pass through its holder.");
            Vector3 abovePlate = plate.transform.position + Vector3.up * 3f;
            Assert.IsTrue(owner.TryMoveTo(abovePlate));
            session.side.Teleport(new Vector3(abovePlate.x, session.side.transform.position.y, abovePlate.z));
            Assert.IsTrue(owner.TryPlace()); Settle();
            Assert.AreNotSame(actor, bag.SupportCollider, "The case must fall through the player onto the floor.");
            Assert.IsTrue(plate.IsPressed); Assert.IsTrue(door.IsOpen);

            Vector3 floorStart = new Vector3(abovePlate.x - 1.5f, bag.solid.bounds.min.y + .03f, abovePlate.z);
            session.side.Teleport(floorStart);
            for (int step = 0; step < 80 && session.side.transform.position.x < abovePlate.x + 1.4f; step++)
            {
                session.side.Tick(1f, false, .02f);
                Assert.AreNotSame(bag.solid, session.side.SupportCollider);
                Assert.Less(session.side.transform.position.y, floorStart.y + .08f);
            }
            Assert.Greater(session.side.transform.position.x, abovePlate.x + 1f);
            plate.Evaluate(); Assert.IsTrue(plate.IsPressed); Assert.IsTrue(door.IsOpen);
            yield return null;
        }
        [UnityTest] public IEnumerator CancellationDoesNotRestoreASolidInsideAPlayerTeleportedIntoItsSource()
        {
            Fill(); Settle(); Vector3 source = bag.transform.position;
            Assert.IsTrue(owner.TryLift(bag)); Assert.IsTrue(owner.TryMoveTo(source + new Vector3(1.5f, 1.5f, 0)));
            Vector3 safeHeldPose = bag.transform.position;
            var actor = session.side.GetComponent<CharacterController>();
            session.side.Teleport(source - actor.center);
            owner.CancelHolding(); Physics.SyncTransforms();
            Assert.IsFalse(bag.IsHeld); Assert.AreEqual(safeHeldPose, bag.transform.position);
            Assert.IsFalse(bag.solid.bounds.Intersects(actor.bounds), "A forced teleport must not make cancellation trap Jay in the restored case.");
            yield return null;
        }
    }
}
