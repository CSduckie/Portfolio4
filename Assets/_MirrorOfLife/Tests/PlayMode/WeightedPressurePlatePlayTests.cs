using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class WeightedPressurePlatePlayTests
    {
        private GameSession session;
        private GameObject fixture;
        private WeightedPressurePlate plate;
        private StudentWeight weight;
        private LockedDoor firstDoor, secondDoor;
        private const float PlaneZ = 70f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.side.enabled = false;
            session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            fixture = new GameObject("PressurePlate_TestFixture");
            Cube("Floor", new Vector3(0, -.5f, PlaneZ), new Vector3(30, 1, 4));
            firstDoor = Door("DoorOne", 5);
            secondDoor = Door("DoorTwo", 8);
            var plateObject = new GameObject("PressurePlate", typeof(BoxCollider));
            plateObject.transform.SetParent(fixture.transform);
            plateObject.transform.position = new Vector3(0, 0, PlaneZ);
            var sensor = plateObject.GetComponent<BoxCollider>();
            sensor.center = new Vector3(0, .12f, 0);
            sensor.size = new Vector3(1.8f, .3f, 1.6f);
            var visual = Cube("PlateVisual", new Vector3(0, -.05f, PlaneZ), new Vector3(1.8f, .1f, 1.6f));
            visual.transform.SetParent(plateObject.transform, true);
            visual.GetComponent<Collider>().enabled = false;
            plate = plateObject.AddComponent<WeightedPressurePlate>();
            plate.session = session;
            plate.sensor = sensor;
            plate.doors = new[] { firstDoor, secondDoor };
            plate.indicators = new[] { visual.GetComponent<Renderer>() };
            weight = Weight("DesignatedWeight", new Vector3(-3, .5f, PlaneZ), 2f);
            plate.weight = weight;
            MovePlayer(-5);
            Physics.SyncTransforms();
            yield return null;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }

        private GameObject Cube(string name, Vector3 position, Vector3 size)
        {
            var result = GameObject.CreatePrimitive(PrimitiveType.Cube);
            result.name = name;
            result.transform.SetParent(fixture.transform);
            result.transform.position = position;
            result.transform.localScale = size;
            return result;
        }

        private LockedDoor Door(string name, float x)
        {
            var result = Cube(name, new Vector3(x, 1, PlaneZ), new Vector3(.3f, 2, 1));
            var door = result.AddComponent<LockedDoor>();
            door.session = session;
            return door;
        }

        private StudentWeight Weight(string name, Vector3 position, float mass)
        {
            var result = Cube(name, position, Vector3.one);
            var component = result.AddComponent<StudentWeight>();
            component.mass = mass;
            return component;
        }

        private void PutOnPlate(StudentWeight source)
        {
            source.transform.position = new Vector3(0, .5f, PlaneZ);
            Physics.SyncTransforms();
            plate.Evaluate();
        }

        private void RemoveWeight(StudentWeight source)
        {
            source.transform.position = new Vector3(-3, .5f, PlaneZ);
            Physics.SyncTransforms();
            plate.Evaluate();
        }

        private void MovePlayer(float x)
        {
            session.side.Teleport(new Vector3(x, .06f, PlaneZ));
            for (int i = 0; i < 60 && !session.side.Grounded; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded);
        }

        private void AssertColor(Color expected)
        {
            var properties = new MaterialPropertyBlock();
            plate.indicators[0].GetPropertyBlock(properties);
            Color actual = properties.GetColor("_BaseColor");
            for (int i = 0; i < 4; i++) Assert.AreEqual(expected[i], actual[i], .0001f);
        }

        [UnityTest] public IEnumerator DesignatedWeightWithoutRigidbodyLatchesDoorsAndRepeatedPressNeverTogglesThem()
        {
            Assert.IsNull(weight.GetComponent<Rigidbody>(), "Projected weights do not need their own physics body.");
            var unrelated = Cube("OrdinaryBox", new Vector3(0, .5f, PlaneZ), Vector3.one);
            plate.Evaluate();
            Assert.IsFalse(plate.IsPressed);
            Assert.IsFalse(firstDoor.IsOpen);
            unrelated.SetActive(false);
            PutOnPlate(weight);
            Assert.IsTrue(plate.IsPressed);
            Assert.IsTrue(plate.IsLatched);
            Assert.AreEqual(2f, plate.DetectedMass, .001f);
            Assert.IsTrue(firstDoor.IsOpen);
            Assert.IsTrue(secondDoor.IsOpen);
            Assert.IsFalse(firstDoor.solidCollider.enabled);
            AssertColor(plate.pressedColor);
            for (int i = 0; i < 5; i++) plate.Evaluate();
            RemoveWeight(weight);
            Assert.IsFalse(plate.IsPressed);
            Assert.IsTrue(plate.IsLatched);
            Assert.IsTrue(firstDoor.IsOpen);
            AssertColor(plate.pressedColor);
            session.checkpoints.Respawn("Pressure plate retry check");
            session.checkpoints.ResetCurrentPuzzle();
            Assert.IsTrue(plate.IsLatched, "Normal respawns must preserve an already-open permanent mechanism.");
            Assert.IsTrue(firstDoor.IsOpen);
            Assert.IsTrue(plate.TryReset());
            Assert.IsFalse(plate.IsLatched);
            Assert.IsFalse(firstDoor.IsOpen);
            Assert.IsFalse(secondDoor.IsOpen);
            AssertColor(plate.releasedColor);
            yield return null;
        }


        [UnityTest] public IEnumerator IdlePermanentPlatePreservesAnotherSwitchOpeningUntilExplicitReset()
        {
            Assert.IsTrue(plate.latch); Assert.IsFalse(plate.IsPressed);
            Assert.IsTrue(firstDoor.TrySetOpen(true, session));
            for (int i = 0; i < 10; i++) plate.Evaluate();
            Assert.IsTrue(firstDoor.IsOpen); Assert.IsFalse(secondDoor.IsOpen);
            Assert.IsFalse(plate.IsLatched, "Another switch must not falsely mark this plate as solved.");
            PutOnPlate(weight); RemoveWeight(weight);
            Assert.IsTrue(firstDoor.IsOpen); Assert.IsTrue(secondDoor.IsOpen);
            Assert.IsTrue(plate.TryReset());
            Assert.IsFalse(firstDoor.IsOpen); Assert.IsFalse(secondDoor.IsOpen);
            yield return null;
        }

        [UnityTest] public IEnumerator MultipleCollidersCountOnceAndUnspecifiedWeightsCanCombineTheirMass()
        {
            var extraCollider = Cube("AdditionalWeightCollider", weight.transform.position + Vector3.right * .1f, Vector3.one);
            extraCollider.transform.SetParent(weight.transform, true);
            weight.weightColliders = weight.GetComponentsInChildren<Collider>();
            var other = Weight("OtherWeight", new Vector3(.6f, .5f, PlaneZ), 3f);
            plate.requiredMass = 5;
            PutOnPlate(weight);
            Assert.AreEqual(2, plate.DetectedMass, .001f);
            Assert.IsFalse(plate.IsPressed, "Only the designated weight is eligible, regardless of its collider count.");
            plate.weight = null;
            plate.Evaluate();
            Assert.AreEqual(5, plate.DetectedMass, .001f);
            Assert.IsTrue(plate.IsPressed);
            Assert.IsTrue(firstDoor.IsOpen);
            Assert.IsTrue(other.ContributesWeight);
            yield return null;
        }

        [UnityTest] public IEnumerator HeldDisabledAndSideBrushingWeightsDoNotActivateThePlate()
        {
            weight.SetHeld(true);
            PutOnPlate(weight);
            Assert.IsFalse(plate.IsPressed);
            weight.SetHeld(false);
            foreach (var solid in weight.WeightColliders) solid.enabled = false;
            plate.Evaluate();
            Assert.IsFalse(plate.IsPressed);
            foreach (var solid in weight.WeightColliders) solid.enabled = true;
            // Its upper side intersects the sensor, but its bottom is far below the top surface.
            weight.transform.position = new Vector3(0, -.35f, PlaneZ);
            Physics.SyncTransforms();
            plate.Evaluate();
            Assert.IsFalse(plate.IsPressed);
            weight.gameObject.SetActive(false);
            plate.Evaluate();
            Assert.IsFalse(plate.IsPressed);
            Assert.IsFalse(firstDoor.IsOpen);
            yield return null;
        }

        [UnityTest] public IEnumerator PlayerIsOptionalAndReturningDoorsWaitUntilEveryOpeningIsSafe()
        {
            plate.latch = false;
            MovePlayer(0);
            plate.Evaluate();
            Assert.IsFalse(plate.IsPressed);
            plate.allowPlayer = true;
            plate.Evaluate();
            Assert.IsTrue(plate.IsPressed);
            Assert.IsFalse(plate.IsLatched);
            Assert.IsTrue(firstDoor.IsOpen);
            Assert.IsTrue(secondDoor.IsOpen);
            MovePlayer(5);
            plate.Evaluate();
            Assert.IsFalse(plate.IsPressed);
            Assert.IsTrue(firstDoor.IsOpen);
            Assert.IsTrue(secondDoor.IsOpen, "If one leaf cannot close, the linked group must remain open together.");
            Assert.IsFalse(plate.TryReset(), "An explicit retry cannot close a door through the player.");
            MovePlayer(-5);
            plate.Evaluate();
            Assert.IsFalse(firstDoor.IsOpen, "The released plate must retry safe closure on later frames.");
            Assert.IsFalse(secondDoor.IsOpen);
            Assert.IsTrue(firstDoor.solidCollider.enabled);
            yield return null;
        }

        [UnityTest] public IEnumerator SideWorldPauseFreezesDetectionAndDisabledSensorReleasesNonlatchedDoor()
        {
            plate.latch = false;
            session.State.Mode = WorldMode.Room;
            Assert.IsFalse(session.SideRunning);
            PutOnPlate(weight);
            Assert.IsFalse(plate.IsPressed);
            Assert.IsFalse(firstDoor.IsOpen);
            session.State.Mode = WorldMode.Side;
            plate.Evaluate();
            Assert.IsTrue(plate.IsPressed);
            Assert.IsTrue(firstDoor.IsOpen);
            session.State.Mode = WorldMode.Room;
            RemoveWeight(weight);
            Assert.IsTrue(plate.IsPressed, "Paused simulation must keep the previous sensor state.");
            Assert.IsTrue(firstDoor.IsOpen);
            session.State.Mode = WorldMode.Side;
            plate.Evaluate();
            Assert.IsFalse(plate.IsPressed);
            Assert.IsFalse(firstDoor.IsOpen);
            PutOnPlate(weight);
            Assert.IsTrue(firstDoor.IsOpen);
            plate.sensor.enabled = false;
            plate.Evaluate();
            Assert.IsFalse(plate.IsPressed);
            Assert.IsFalse(firstDoor.IsOpen);
            yield return null;
        }
    }
}
