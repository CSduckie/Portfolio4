using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Tests
{
    // Authored Level03 component diagnostics. Placement/occupancy probes below explicitly
    // relocate actors or one existing block; these are not continuous route traversal evidence.
    // The pressure-plate test deploys the single case through its actual production workflow.
    public sealed class AdultHingedDoorPlayTests
    {
        GameSession session;
        LockedDoor door;
        LockedDoorHinge hinge;
        WeightedPressurePlate plate;
        CharacterController actor;
        const float Z = 40f, Step = .01f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            foreach (var p in Object.FindObjectsByType<WeightedPressurePlate>(FindObjectsSortMode.None)) p.enabled = false;
            plate = Object.FindObjectsByType<WeightedPressurePlate>(FindObjectsSortMode.None).Single(p => p.name == "Pressure_A");
            door = plate.doors.Single(); hinge = door.hingeMotion; Assert.IsNotNull(hinge);
            actor = session.side.GetComponent<CharacterController>(); Assert.IsNotNull(actor);
            session.CompleteTransition(WorldMode.Side);
            Stand(door.transform.position.x - 3f);
            string reason; Assert.IsTrue(hinge.ValidateConfiguration(out reason), reason);
            Assert.AreEqual(.55f, hinge.openDuration, .00001f); Assert.AreEqual(.55f, hinge.closeDuration, .00001f);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (session != null) session.CancelAdultOperations();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true; yield return null;
        }
        void Stand(float x)
        {
            session.side.Teleport(new Vector3(x, .06f, Z)); Physics.SyncTransforms();
            for (int i = 0; i < 120 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded, "The diagnostic requires the authored ground at " + x);
        }
        IEnumerator PackCase()
        {
            yield return AdultSuitcaseTestFlow.CollectAndPack(session);
            session.CompleteTransition(WorldMode.Side); Stand(door.transform.position.x - 3f);
        }
        IEnumerator Partial(bool opening)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while ((opening ? hinge.OpenFraction < .3f : hinge.OpenFraction > .7f) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(hinge.OpenFraction, Is.InRange(.3f, .7f), "A real LateUpdate must produce an intermediate hinge pose.");
        }
        [Serializable] sealed class CaptureEvidence
        {
            public string name, mode;
            public int frame;
            public float time, openFraction;
            public bool doorRequestedOpen, platePressed, barrierEnabled, suitcaseActive;
        }
        IEnumerator Capture(string name)
        {
            // Stabilize UI first; leave two subsequent frames before any recall or state change.
            // No WaitForEndOfFrame: it may stall editor tests when the Game view lacks focus.
            yield return null;
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                "Documentation/Verification/AdultOfficeHingedDoors_20261027/Play/Captures");
            Directory.CreateDirectory(folder);
            try
            {
                var evidence = new CaptureEvidence {
                    name = name, mode = session.State.Mode.ToString(), frame = Time.frameCount,
                    time = Time.time, openFraction = hinge.OpenFraction, doorRequestedOpen = door.IsOpen,
                    platePressed = plate.IsPressed, barrierEnabled = door.solidCollider.enabled,
                    suitcaseActive = session.adultSuitcase.inventorySuitcase.gameObject.activeInHierarchy
                };
                File.WriteAllText(Path.Combine(folder, name + ".json"), JsonUtility.ToJson(evidence, true));
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            }
            catch (Exception e) { TestContext.WriteLine("Screenshot unavailable: " + e.Message); }
            yield return null; yield return null;
        }
        void VisibleAndUpright()
        {
            Assert.IsTrue(door.closedVisuals.All(v => v != null && v.enabled));
            Assert.Greater(Vector3.Dot(hinge.pivot.up, Vector3.up), .9999f);
            Assert.AreEqual(1.85f, hinge.leaf.GetComponent<Renderer>().bounds.size.y, .005f,
                "The visual must not inherit the old gate's nonuniform scale.");
        }

        [UnityTest] public IEnumerator RealPressureCaseProducesClosedHalfOpenAndFullyOpenPoses()
        {
            yield return PackCase();
            var owner = session.adultSuitcase; var bag = owner.inventorySuitcase;
            Stand(plate.transform.position.x - 1.2f); yield return Capture("GateA_Closed");
            Assert.IsTrue(door.solidCollider.enabled); VisibleAndUpright();
            Assert.IsTrue(owner.TryDeploy());
            Assert.IsTrue(owner.TryMoveTo(new Vector3(plate.transform.position.x, bag.transform.position.y, Z)));
            Assert.IsTrue(owner.TryMoveTo(new Vector3(plate.transform.position.x, .4f, Z)));
            Assert.IsTrue(owner.TryPlace());
            for (int i = 0; i < 100; i++) bag.TickGravity(Step);
            Assert.IsTrue(bag.IsSettled); plate.enabled = true; plate.Evaluate();
            Assert.IsTrue(plate.IsPressed); Assert.AreEqual(3f, plate.DetectedMass, .01f); Assert.IsTrue(door.IsOpen);
            Assert.IsTrue(door.solidCollider.enabled, "The request must not release the barrier before its animation.");
            yield return Partial(true); VisibleAndUpright(); yield return Capture("GateA_HalfOpen");
            Assert.IsTrue(door.solidCollider.enabled);
            yield return AdultDoorTestFlow.WaitOpen(door); VisibleAndUpright(); yield return Capture("GateA_FullyOpen");
            Assert.IsTrue(owner.TryRecall()); plate.Evaluate();
            yield return AdultDoorTestFlow.WaitClosed(door); VisibleAndUpright();
            Assert.AreSame(bag, owner.inventorySuitcase); Assert.IsFalse(owner.HasDeployed);
        }

        [UnityTest] public IEnumerator ClosedDoorContactNeverUnlocksAndOpeningContactKeepsBarrier()
        {
            var box = (BoxCollider)door.solidCollider;
            float half = box.bounds.extents.x;
            // Touch only the .02m safety margin, not the actual collider interior.
            Stand(box.bounds.center.x - half - actor.bounds.extents.x - .005f);
            float furthestAllowedX = box.bounds.min.x - actor.bounds.extents.x + actor.skinWidth + .005f;
            // One simulated second of the real CharacterController motor, with a real
            // frame between steps so the hinge LateUpdate cannot hide a transient unlock.
            for (int i = 0; i < 100; i++)
            {
                session.side.Tick(1f, false, Step); yield return null;
                Assert.LessOrEqual(session.side.transform.position.x, furthestAllowedX,
                    "Walking into an unpressed locked gate must not cross its original physical barrier.");
                Assert.IsFalse(door.IsOpen, "Contact must not create an open request at frame " + i);
                Assert.AreEqual(0f, hinge.OpenFraction, .00001f);
                Assert.IsTrue(door.solidCollider.enabled, "The locked gate must remain physical at frame " + i);
            }
            Assert.IsFalse(door.IsOpen); Assert.AreEqual(0, hinge.OpenFraction);
            Assert.IsTrue(door.solidCollider.enabled, "A closed door must not become unlocked from proximity.");
            Assert.IsTrue(door.TrySetOpen(true, session)); yield return null;
            Assert.IsTrue(door.solidCollider.enabled, "Opening contact cannot remove the barrier early.");
            Assert.Less(hinge.OpenFraction, 1f);
            Stand(door.transform.position.x - 3f); yield return AdultDoorTestFlow.WaitOpen(door);
        }

        [UnityTest] public IEnumerator ReversalIsContinuousAndRoomPausePreservesIntermediatePose()
        {
            Assert.IsTrue(door.TrySetOpen(true, session)); yield return Partial(true);
            float before = hinge.OpenFraction; Quaternion pose = hinge.pivot.rotation;
            Assert.IsTrue(door.TrySetOpen(false, session));
            Assert.AreEqual(before, hinge.OpenFraction); Assert.AreEqual(pose, hinge.pivot.rotation);
            yield return null; Assert.Less(hinge.OpenFraction, before);
            before = hinge.OpenFraction; pose = hinge.pivot.rotation;
            Assert.IsTrue(door.TrySetOpen(true, session));
            Assert.AreEqual(before, hinge.OpenFraction); Assert.AreEqual(pose, hinge.pivot.rotation);
            for (int i = 0; i < 3; i++) Assert.IsTrue(door.TrySetOpen(true, session));
            Assert.AreEqual(before, hinge.OpenFraction, "Repeated identical requests cannot restart motion.");
            session.CompleteTransition(WorldMode.Room);
            yield return new WaitForSecondsRealtime(.15f);
            Assert.AreEqual(before, hinge.OpenFraction); Assert.AreEqual(pose, hinge.pivot.rotation);
            session.CompleteTransition(WorldMode.Side); yield return AdultDoorTestFlow.WaitOpen(door);
            Assert.IsTrue(door.TrySetOpen(false, session)); yield return AdultDoorTestFlow.WaitClosed(door);
        }

        [UnityTest] public IEnumerator LatePlayerInSwingOutsideClosedGateAbortsClosureAndRecovers()
        {
            Assert.IsTrue(door.TrySetOpen(true, session)); yield return AdultDoorTestFlow.WaitOpen(door);
            Assert.IsTrue(door.TrySetOpen(false, session)); yield return Partial(false);
            float before = hinge.OpenFraction;
            Stand(door.transform.position.x + .65f);
            Assert.IsFalse(door.solidCollider.bounds.Intersects(actor.bounds), "This actor must occupy the swing, not the old thin barrier.");
            Assert.IsTrue(hinge.SweptWorldBounds.Intersects(actor.bounds));
            yield return null;
            Assert.IsTrue(door.IsOpen, "Late occupancy must cancel a closing request without waiting for a new plate edge.");
            Assert.IsTrue(hinge.IsSafetyBlocked); Assert.IsFalse(door.solidCollider.enabled);
            Assert.AreEqual(before, hinge.OpenFraction, .00001f, "Blocked reversal must preserve the current safe angle.");
            Stand(door.transform.position.x + 2f); yield return AdultDoorTestFlow.WaitOpen(door);
            Assert.IsTrue(door.TrySetOpen(false, session)); yield return AdultDoorTestFlow.WaitClosed(door);
        }

        [UnityTest] public IEnumerator RealMouseBlockOutsideGateStillReservesTheHingeSweep()
        {
            Assert.IsTrue(door.TrySetOpen(true, session)); yield return AdultDoorTestFlow.WaitOpen(door);
            var block = session.adultMouse.targets[0]; Assert.IsNotNull(block);
            Vector3 original = block.transform.position;
            // Explicit occupancy diagnostic: relocate the existing solid source, without granting or confirming a drag.
            block.transform.position = new Vector3(door.transform.position.x + .8f + block.solid.bounds.extents.x, .6f, Z);
            Physics.SyncTransforms();
            Assert.IsTrue(hinge.SweptWorldBounds.Intersects(block.solid.bounds));
            Assert.IsFalse(door.CanSetOpen(false, session), "Checking only the thin original gate would miss this real block.");
            Assert.IsFalse(door.TrySetOpen(false, session)); Assert.IsTrue(door.IsOpen);
            block.transform.position = original; Physics.SyncTransforms();
            Assert.IsTrue(door.TrySetOpen(false, session)); yield return AdultDoorTestFlow.WaitClosed(door);
        }

        [UnityTest] public IEnumerator ARealLiftReservationKeepsTheSwingClearUntilCancelled()
        {
            yield return PackCase(); Stand(door.transform.position.x + 2.2f);
            Assert.IsTrue(door.TrySetOpen(true, session)); yield return AdultDoorTestFlow.WaitOpen(door);
            var owner = session.adultSuitcase; var bag = owner.inventorySuitcase;
            Assert.IsTrue(owner.TryDeploy());
            Assert.IsTrue(owner.TryMoveTo(new Vector3(door.transform.position.x + 1.15f, bag.transform.position.y, Z)));
            Assert.IsTrue(owner.TryMoveTo(new Vector3(door.transform.position.x + 1.15f, .4f, Z)));
            Assert.IsTrue(owner.TryPlace()); for (int i = 0; i < 100; i++) bag.TickGravity(Step);
            Assert.IsTrue(bag.IsSettled); yield return null;
            Assert.IsFalse(door.CanSetOpen(false, session), "The case initially occupies the swing.");
            Assert.IsTrue(owner.TryLift(bag));
            // First lift above the nearby actor, then move horizontally. A diagonal sweep
            // from the floor would correctly collide with Jay and invalidate this fixture.
            Assert.IsTrue(owner.TryMoveTo(new Vector3(door.transform.position.x + 1.15f, 3f, Z)));
            Assert.IsTrue(owner.TryMoveTo(new Vector3(door.transform.position.x + 2.4f, 3f, Z)));
            Assert.IsFalse(hinge.SweptWorldBounds.Intersects(bag.solid.bounds), "The held trigger must be clear so the original reservation is the only blocker.");
            Assert.IsFalse(door.CanSetOpen(false, session), "Moving the held preview must not erase its real source reservation.");
            owner.CancelHolding(); yield return null;
            Assert.IsTrue(owner.TryRecall()); yield return null;
            Assert.IsTrue(door.TrySetOpen(false, session)); yield return AdultDoorTestFlow.WaitClosed(door);
        }
    }
}
