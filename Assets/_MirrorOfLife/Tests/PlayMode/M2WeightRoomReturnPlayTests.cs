using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Tests
{
    // Real Level02 room sources and production Tab/E input, with only a clear side floor as a fixture.
    public sealed class M2WeightRoomReturnPlayTests
    {
        private const float PlaneZ = 120f;
        private const float Step = .02f;
        private GameSession session;
        private WeightInventoryController owner;
        private RoomInteractor user;
        private LabInteractable[] pickups;
        private int[] originalPickupIds;
        private GameObject fixture;
        private GameTuning originalTuning, testTuning;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] requestedKeys = Array.Empty<Key>();
        private int inputFrames;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level02");
            yield return null; yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            owner = session.weights; user = session.checkpoints.interactor;
            Assert.IsNotNull(owner); Assert.IsNotNull(owner.weightPrefab);
            Assert.AreEqual(3, owner.itemIds.Distinct().Count());
            pickups = owner.itemIds.Select(id => Object.FindObjectsByType<LabInteractable>(
                FindObjectsInactive.Include, FindObjectsSortMode.None).Single(value =>
                    value.gameObject.scene == session.gameObject.scene && value.itemId == id)).ToArray();
            originalPickupIds = pickups.Select(value => value.GetInstanceID()).ToArray();
            foreach (var pickup in pickups)
            {
                Assert.AreEqual(InteractionKind.Acquire, pickup.kind);
                var wrapper = pickup.GetComponent("StudentWeightRoomPickup");
                Assert.IsNotNull(wrapper, "Awake must register each original room pickup.");
                Assert.AreSame(pickup, ReadMember<LabInteractable>(wrapper, "Pickup"));
                Assert.AreSame(pickup.GetComponent<CarryableBlock>(), ReadMember<CarryableBlock>(wrapper, "Motion"));
                Assert.IsNotNull(Motion(pickup));
            }
            // Keep production GameSession/WeightInventoryController/input/transition enabled.
            // Disable automatic actors and camera follow for deterministic test placement/aim.
            session.room.enabled = false; session.side.enabled = false;
            user.enabled = false; session.sideInteractor.enabled = false;
            session.presentation.enabled = false;
            var rig = session.presentation.cameraRig;
            if (rig != null)
            {
                rig.enabled = false;
                if (rig.roomBrain != null) rig.roomBrain.enabled = false;
                if (rig.sideBrain != null) rig.sideBrain.enabled = false;
            }
            Assert.IsTrue(session.transition.isActiveAndEnabled);
            originalTuning = session.tuning; testTuning = Object.Instantiate(originalTuning);
            session.tuning = testTuning;
            testTuning.mirrorAlignSeconds = .2f;
            testTuning.mirrorRevealSeconds = .2f;
            testTuning.mirrorTravelSeconds = .7f;
            testTuning.pauseSideWorldInRoom = true;
            fixture = new GameObject("WeightRoomReturn_TestFixture");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "ClearSideFloor"; floor.transform.SetParent(fixture.transform);
            floor.transform.position = new Vector3(0, -.5f, PlaneZ);
            floor.transform.localScale = new Vector3(80, 1, 6);
            Physics.SyncTransforms();
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            requestedKeys = Array.Empty<Key>(); inputFrames = 0;
            InputSystem.onBeforeUpdate += PushInput;
            InputSystem.onAfterUpdate += SelectInput;
            yield return InputFrames(2);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput;
            InputSystem.onAfterUpdate -= SelectInput;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (session != null)
            {
                if (session.transition != null && session.transition.IsActive) session.transition.enabled = false;
                if (session.weights != null) session.weights.CancelHolding();
                session.tuning = originalTuning;
            }
            if (testTuning != null) Object.Destroy(testTuning);
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }

        private static T ReadMember<T>(Component component, string name) where T : class
        {
            Assert.IsNotNull(component);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
            var property = component.GetType().GetProperty(name, flags);
            var field = component.GetType().GetField(name, flags);
            Assert.IsTrue(property != null || field != null, component.GetType().Name + "." + name + " must be public.");
            return (property != null ? property.GetValue(component) : field.GetValue(component)) as T;
        }
        private CarryableBlock Motion(LabInteractable pickup)
        { return ReadMember<CarryableBlock>(pickup.GetComponent("StudentWeightRoomPickup"), "Motion"); }
        private void PushInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(requestedKeys));
            if (mouse != null) InputSystem.QueueStateEvent(mouse, new MouseState());
        }
        private void SelectInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) keyboard.MakeCurrent(); if (mouse != null) mouse.MakeCurrent();
            inputFrames++;
        }
        private IEnumerator InputFrames(int count)
        {
            int target = inputFrames + count; float deadline = Time.realtimeSinceStartup + 5;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "The real Dynamic input update must advance.");
        }
        private IEnumerator Press(params Key[] keys)
        {
            requestedKeys = keys; yield return InputFrames(3);
            foreach (var key in keys) Assert.IsTrue(keyboard[key].isPressed);
            requestedKeys = Array.Empty<Key>(); yield return InputFrames(2);
        }
        private void CollectDirect(int index)
        {
            var pickup = pickups[index];
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            Assert.IsTrue(pickup.Interact(user));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(pickup.itemId));
            Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == pickup.itemId));
            Assert.IsFalse(user.IsHolding, "E is inventory pickup, never room placement mode.");
            Assert.IsFalse(user.IsPlacing); AssertRoomHidden(pickup);
        }
        private IEnumerator CollectWithRealE(int index)
        {
            var pickup = pickups[index];
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            Assert.AreEqual(ItemStatus.Available, session.State.Item(pickup.itemId));
            user.enabled = true;
            // Aim the existing scene camera from directly above the original object.
            // This removes table/other-supply occlusion without moving the pickup.
            AimAt(pickup);
            requestedKeys = new[] { Key.E };
            float deadline = Time.realtimeSinceStartup + 2;
            while (!session.State.CanUse(pickup.itemId) && Time.realtimeSinceStartup < deadline)
            { AimAt(pickup); yield return null; }
            requestedKeys = Array.Empty<Key>(); yield return InputFrames(2);
            user.enabled = false;
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(pickup.itemId));
            Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == pickup.itemId));
            Assert.IsFalse(user.IsHolding); Assert.IsFalse(user.IsPlacing);
            AssertRoomHidden(pickup);
        }
        private void AimAt(LabInteractable pickup)
        {
            var solid = pickup.GetComponentsInChildren<Collider>(true)
                .First(value => value.enabled && !value.isTrigger);
            Vector3 target = solid.bounds.center;
            Vector3 eye = target + Vector3.up * .9f;
            user.view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.forward));
            Physics.SyncTransforms();
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(eye, user.view.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(pickup, hit.collider.GetComponentInParent<LabInteractable>(), "The real E ray must hit this original room weight.");
        }
        private void StandAt(float x, float y = .06f, float z = PlaneZ)
        {
            session.side.Teleport(new Vector3(x, y, z)); Physics.SyncTransforms();
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded);
        }
        private IEnumerator EnterSide()
        {
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            var mirror = session.transition.mirrorSurface;
            session.room.AdoptViewPose(mirror.position - mirror.forward * 3,
                Quaternion.LookRotation(mirror.forward, Vector3.up));
            session.roomCamera.transform.SetPositionAndRotation(session.room.view.position, session.room.view.rotation);
            Physics.SyncTransforms();
            session.EnterSide(); Assert.IsTrue(session.IsTransitioning);
            yield return WaitForCommit(WorldMode.Side);
        }
        private IEnumerator BeginTabReturn()
        {
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            Assert.IsFalse(session.IsTransitioning);
            requestedKeys = new[] { Key.Tab };
            float deadline = Time.realtimeSinceStartup + 3;
            while (!session.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            requestedKeys = Array.Empty<Key>();
            Assert.IsTrue(session.IsTransitioning, "The actual Tab input must start MirrorTransition.");
            Assert.AreEqual(WorldMode.Side, session.State.Mode, "Mode commits only after the animation finishes.");
            Assert.IsTrue(session.transition.SheetVisible);
        }
        private IEnumerator WaitForCommit(WorldMode mode)
        {
            float deadline = Time.realtimeSinceStartup + 6;
            while (session.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning); Assert.AreEqual(mode, session.State.Mode);
        }
        private PortableWeight DeployAt(float x, bool settle)
        {
            StandAt(x); Assert.IsTrue(owner.TryDeploy());
            var value = owner.HeldWeight; Assert.IsNotNull(value);
            // Move sideways before release, so Jay's head is not the falling support.
            Assert.IsTrue(owner.TryMoveHeld(Vector2.right * 1.5f));
            Assert.IsTrue(owner.TryPlace());
            if (settle)
            {
                for (int i = 0; i < 150 && !value.IsSettled; i++) owner.Tick(Step);
                Assert.IsTrue(value.IsSettled);
            }
            else
            {
                owner.Tick(.02f); Assert.IsFalse(value.IsSettled);
                Assert.Less(value.VerticalSpeed, 0);
            }
            return value;
        }
        private void AssertRoomHidden(LabInteractable pickup)
        {
            Assert.IsFalse(pickup.GetComponentsInChildren<Renderer>(true).Any(value => value.enabled && value.gameObject.activeInHierarchy));
            Assert.IsFalse(pickup.GetComponentsInChildren<Collider>(true).Any(value => value.enabled && value.gameObject.activeInHierarchy));
        }
        private void AssertEjected(LabInteractable pickup)
        {
            Assert.AreEqual(ItemStatus.Available, session.State.Item(pickup.itemId));
            Assert.IsFalse(session.State.OwnedItems.Contains(pickup.itemId));
            Assert.IsTrue(pickup.GetComponentsInChildren<Renderer>(true).Any(value => value.enabled && value.gameObject.activeInHierarchy));
            Assert.IsTrue(pickup.GetComponentsInChildren<Collider>(true).Any(value => value.enabled && !value.isTrigger && value.gameObject.activeInHierarchy));
            var motion = Motion(pickup);
            Assert.IsFalse(motion.IsStoredInMirror); Assert.AreEqual(CarryableBlockState.Dynamic, motion.State);
            Assert.IsTrue(motion.Body.useGravity); Assert.IsFalse(motion.Body.isKinematic);
            Assert.IsFalse(pickup.IsHeld); Assert.IsFalse(owner.IsDeployed(pickup.itemId));
        }
        private void AssertOriginalPickupIdentities()
        {
            var present = Object.FindObjectsByType<LabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(value => value.gameObject.scene == session.gameObject.scene && owner.itemIds.Contains(value.itemId)).ToArray();
            CollectionAssert.AreEquivalent(originalPickupIds, present.Select(value => value.GetInstanceID()).ToArray());
            foreach (var id in owner.itemIds)
                Assert.LessOrEqual(Object.FindObjectsByType<PortableWeight>(FindObjectsSortMode.None)
                    .Count(value => value.owner == owner && value.ItemId == id), 1);
        }
        private void MoveHeldTo(Vector2 target)
        {
            for (int i = 0; i < 400; i++)
            {
                Vector2 delta = target - (Vector2)owner.HeldWeight.transform.position;
                if (delta.sqrMagnitude < .000001f) break;
                Assert.IsTrue(owner.TryMoveHeld(Vector2.ClampMagnitude(delta, .04f)));
            }
            Assert.Less(Vector2.Distance(target, owner.HeldWeight.transform.position), .003f);
        }

        [UnityTest] public IEnumerator RealTabEjectsFallingAndSettledWeightsOnlyWhenTheRoomTransitionCommits()
        {
            CollectDirect(0); CollectDirect(1);
            yield return EnterSide();
            var settled = DeployAt(-8, true);
            var falling = DeployAt(8, false);
            Assert.AreEqual(2, owner.DeployedCount);
            yield return BeginTabReturn();
            Vector3 settledPose = settled.transform.position, fallingPose = falling.transform.position;
            float deadline = Time.realtimeSinceStartup + 4;
            while (session.IsTransitioning && session.transition.Progress < .4f && Time.realtimeSinceStartup < deadline)
            {
                Assert.AreEqual(WorldMode.Side, session.State.Mode);
                Assert.AreEqual(ItemStatus.Owned, session.State.Item(settled.ItemId));
                Assert.AreEqual(ItemStatus.Owned, session.State.Item(falling.ItemId));
                Assert.AreEqual(2, owner.DeployedCount);
                AssertRoomHidden(pickups[0]); AssertRoomHidden(pickups[1]);
                owner.Tick(.2f);
                Assert.Less(Vector3.Distance(settledPose, settled.transform.position), .001f);
                Assert.Less(Vector3.Distance(fallingPose, falling.transform.position), .001f);
                yield return null;
            }
            Assert.IsTrue(session.IsTransitioning, "The test must observe the middle of the actual return animation.");
            Assert.GreaterOrEqual(session.transition.Progress, .4f);
            yield return WaitForCommit(WorldMode.Room);
            AssertEjected(pickups[0]); AssertEjected(pickups[1]);
            Assert.AreEqual(0, owner.AvailableCount); Assert.AreEqual(0, owner.DeployedCount);
            Assert.IsTrue(settled == null || !settled.gameObject.activeInHierarchy);
            Assert.IsTrue(falling == null || !falling.gameObject.activeInHierarchy);
            var outward = -session.transition.mirrorSurface.forward;
            foreach (var pickup in pickups.Take(2))
            {
                Assert.Greater(Vector3.Dot(Motion(pickup).Body.linearVelocity, outward), .05f,
                    "The original room body must receive an outward ejection, not just reappear at its supply position.");
                Assert.Less(Vector3.Dot(pickup.transform.position - session.transition.mirrorSurface.position,
                    session.transition.mirrorSurface.forward), 0, "The body must be outside the room-facing mirror surface.");
            }
            AssertOriginalPickupIdentities();
        }

        [UnityTest] public IEnumerator TabReturnsConfirmedWeightButKeepsUnconfirmedAndUnusedInventoryOwned()
        {
            for (int i = 0; i < 3; i++) CollectDirect(i);
            yield return EnterSide();
            var placed = DeployAt(-8, true);
            StandAt(8); Assert.IsTrue(owner.TryDeploy()); var preview = owner.HeldWeight;
            Assert.AreEqual(owner.itemIds[1], preview.ItemId);
            Assert.AreEqual(1, owner.AvailableCount);
            yield return BeginTabReturn();
            Assert.IsFalse(owner.IsHolding);
            Assert.IsTrue(preview == null || !preview.gameObject.activeInHierarchy);
            Assert.AreEqual(1, owner.DeployedCount, "Only the confirmed weight waits for return commit.");
            Assert.AreEqual(2, owner.AvailableCount, "The unconfirmed B preview is cancelled into the inventory immediately.");
            foreach (var pickup in pickups) AssertRoomHidden(pickup);
            yield return WaitForCommit(WorldMode.Room);
            AssertEjected(pickups[0]); Assert.AreEqual(0, owner.DeployedCount);
            foreach (var pickup in pickups.Skip(1))
            {
                Assert.AreEqual(ItemStatus.Owned, session.State.Item(pickup.itemId));
                Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == pickup.itemId));
                AssertRoomHidden(pickup);
            }
            Assert.AreEqual(2, owner.AvailableCount);
            yield return Press(Key.B); Assert.IsFalse(owner.IsHolding, "B cannot deploy in the room.");
            yield return EnterSide(); StandAt(0);
            yield return Press(Key.B);
            Assert.IsNotNull(owner.HeldWeight); Assert.AreEqual(owner.itemIds[1], owner.HeldWeight.ItemId);
            Assert.AreNotEqual(placed.ItemId, owner.HeldWeight.ItemId);
            owner.CancelHolding(); AssertOriginalPickupIdentities();
        }

        [UnityTest] public IEnumerator ReturnedWeightRequiresRealEPickupBeforeBAndRepeatedRoundTripsNeverDuplicateIt()
        {
            yield return CollectWithRealE(0);
            for (int round = 0; round < 2; round++)
            {
                yield return EnterSide();
                var placed = DeployAt(round * 8, true); Assert.AreEqual(owner.itemIds[0], placed.ItemId);
                yield return BeginTabReturn(); yield return WaitForCommit(WorldMode.Room);
                AssertEjected(pickups[0]); Assert.AreEqual(0, owner.AvailableCount);
                yield return EnterSide(); StandAt(0);
                yield return Press(Key.B);
                Assert.IsFalse(owner.IsHolding); Assert.AreEqual(0, owner.DeployedCount);
                Assert.AreEqual(ItemStatus.Available, session.State.Item(owner.itemIds[0]));
                AssertOriginalPickupIdentities();
                yield return BeginTabReturn(); yield return WaitForCommit(WorldMode.Room);
                yield return CollectWithRealE(0);
                pickups[0].Interact(user); // Its return value is not the ownership contract.
                Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == owner.itemIds[0]));
                Assert.AreEqual(1, owner.AvailableCount); AssertOriginalPickupIdentities();
            }
        }

        [UnityTest] public IEnumerator RoomReturnUnloadsTheRealPressurePlateButItsPermanentlyOpenedDoorStaysOpen()
        {
            var plate = Object.FindObjectsByType<WeightedPressurePlate>(FindObjectsSortMode.None).Single(value => value.name == "Pressure_A");
            var door = Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None).Single(value => value.name == "Door_A");
            Assert.IsTrue(plate.latch); Assert.That(plate.doors, Does.Contain(door)); Assert.IsFalse(door.IsOpen);
            CollectDirect(0); yield return EnterSide();
            Vector3 center = plate.sensor.bounds.center;
            StandAt(center.x + 1.25f, plate.transform.position.y + .06f, center.z);
            Assert.IsTrue(owner.TryDeploy()); var placed = owner.HeldWeight;
            float height = plate.sensor.bounds.max.y + 2.5f;
            MoveHeldTo(new Vector2(placed.transform.position.x, height));
            MoveHeldTo(new Vector2(center.x, height)); Assert.IsTrue(owner.TryPlace());
            for (int i = 0; i < 300; i++) { owner.Tick(Step); plate.Evaluate(); }
            Assert.IsTrue(placed.IsSettled); Assert.IsTrue(plate.IsPressed); Assert.IsTrue(plate.IsLatched);
            Assert.IsTrue(door.IsOpen); Assert.IsFalse(door.solidCollider.enabled);
            yield return BeginTabReturn(); yield return WaitForCommit(WorldMode.Room);
            AssertEjected(pickups[0]); Assert.IsTrue(door.IsOpen);
            yield return EnterSide(); plate.Evaluate();
            Assert.IsFalse(plate.IsPressed); Assert.AreEqual(0f, plate.DetectedMass, .001f);
            Assert.IsTrue(plate.IsLatched); Assert.IsTrue(door.IsOpen); Assert.IsFalse(door.solidCollider.enabled);
            session.checkpoints.ResetCurrentPuzzle(); plate.Evaluate();
            Assert.IsTrue(plate.IsLatched); Assert.IsTrue(door.IsOpen);
            Assert.IsFalse(door.solidCollider.enabled, "Removing the load and retrying cannot undo a permanent opening.");
        }

        [UnityTest] public IEnumerator LostRoomWeightReturnsToInventoryWhenItsOriginalSupplyPositionIsBlocked()
        {
            CollectDirect(0); yield return EnterSide(); DeployAt(0, true);
            yield return BeginTabReturn(); yield return WaitForCommit(WorldMode.Room);
            AssertEjected(pickups[0]); var motion = Motion(pickups[0]);
            var obstruction = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstruction.name = "OccupiedWeightHome"; obstruction.transform.SetParent(fixture.transform);
            obstruction.transform.position = motion.HomePosition;
            obstruction.transform.localScale = Vector3.one;
            Vector3 lost = motion.HomePosition; lost.y = session.tuning.outOfBoundsY - 5;
            motion.Body.position = lost; motion.transform.position = lost;
            Physics.SyncTransforms();
            yield return InputFrames(2);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(pickups[0].itemId));
            Assert.AreEqual(1, owner.AvailableCount); Assert.AreEqual(0, owner.DeployedCount);
            AssertRoomHidden(pickups[0]);
            Assert.IsTrue(motion.Body.isKinematic); Assert.IsFalse(motion.Body.useGravity);
            Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == pickups[0].itemId));
            AssertOriginalPickupIdentities();
        }

        [UnityTest] public IEnumerator RepeatedRoomCommitDoesNotReemitOrDuplicateAnAlreadyReturnedRoomBody()
        {
            CollectDirect(0); yield return EnterSide(); DeployAt(0, false);
            yield return BeginTabReturn(); yield return WaitForCommit(WorldMode.Room);
            AssertEjected(pickups[0]); var motion = Motion(pickups[0]);
            Vector3 pose = motion.Body.position, velocity = motion.Body.linearVelocity;
            Quaternion rotation = motion.Body.rotation;
            var eject = owner.GetType().GetMethod("EjectPlacedWeights", BindingFlags.Instance | BindingFlags.Public,
                null, Type.EmptyTypes, null);
            Assert.IsNotNull(eject, "The public room commit hook must be callable without arguments.");
            // No intervening physics step: repeated commits must not add a second kick or move the source again.
            eject.Invoke(owner, null); eject.Invoke(owner, null);
            session.CompleteTransition(WorldMode.Room);
            Assert.Less(Vector3.Distance(pose, motion.Body.position), .001f);
            Assert.Less(Vector3.Distance(velocity, motion.Body.linearVelocity), .001f);
            Assert.Less(Quaternion.Angle(rotation, motion.Body.rotation), .001f);
            Assert.AreEqual(0, owner.AvailableCount); Assert.AreEqual(0, owner.DeployedCount);
            Assert.AreEqual(ItemStatus.Available, session.State.Item(pickups[0].itemId));
            AssertOriginalPickupIdentities();
        }
    }
}
