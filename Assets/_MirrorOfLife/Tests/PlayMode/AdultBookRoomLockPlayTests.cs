using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Unlike the projection calibration fixtures, these tests leave RoomMotor
    // enabled. After the one setup pose, only real keyboard/mouse events move
    // the actor, its view, and the held book.
    public sealed class AdultBookRoomLockPlayTests
    {
        private GameSession session;
        private RoomInteractor user;
        private CarryableBlock book;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] keys = new Key[0];
        private ushort buttons;
        private Vector3? aimTarget;
        private int inputFrames, lookFrames;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            user = session.checkpoints.interactor;
            book = AdultBookTestFlow.Book(session, "BookProjector_Climb");
            session.side.enabled = false;
            session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Room);
            Assert.IsTrue(session.room.enabled, "RoomMotor must process the actual movement and look actions.");
            Assert.IsTrue(user.enabled);
            Assert.IsTrue(user.gridPlacement == null || !user.gridPlacement.isActiveAndEnabled);
            Assert.Greater(session.tuning.mouseSensitivity, 0f);

            // The only actor pose assignment in this fixture: stand in the
            // clear aisle in front of the actual book and its authored desk.
            Vector3 target = book.GetComponent<Collider>().bounds.center;
            float eyeHeight = session.room.view.position.y - session.room.transform.position.y;
            session.room.AdoptViewPose(new Vector3(target.x, .06f + eyeHeight, target.z - 1.6f),
                Quaternion.identity, true);
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            keys = new Key[0]; buttons = 0; aimTarget = null;
            inputFrames = lookFrames = 0;
            InputSystem.onBeforeUpdate += PushInput;
            InputSystem.onAfterUpdate += SelectInput;
            yield return Frames(3);
            Assert.IsTrue(session.room.GetComponent<CharacterController>().isGrounded,
                "The real room controller must start on the authored floor.");
            Assert.IsTrue(session.RoomInputActive);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput;
            InputSystem.onAfterUpdate -= SelectInput;
            if (user != null) user.CancelPlacement();
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            yield return null;
        }

        private void PushInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            Vector2 delta = Vector2.zero;
            if (aimTarget.HasValue)
            {
                Vector3 desired = (aimTarget.Value - session.room.view.position).normalized;
                Vector3 current = session.room.view.forward;
                float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(current, Vector3.up),
                    Vector3.ProjectOnPlane(desired, Vector3.up), Vector3.up);
                float currentPitch = -Mathf.Asin(Mathf.Clamp(current.y, -1f, 1f)) * Mathf.Rad2Deg;
                float desiredPitch = -Mathf.Asin(Mathf.Clamp(desired.y, -1f, 1f)) * Mathf.Rad2Deg;
                delta = new Vector2(Mathf.Clamp(yaw, -20f, 20f),
                    Mathf.Clamp(currentPitch - desiredPitch, -20f, 20f)) / session.tuning.mouseSensitivity;
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            InputSystem.QueueStateEvent(mouse, new MouseState { buttons = buttons, delta = delta });
        }

        private void SelectInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            keyboard.MakeCurrent(); mouse.MakeCurrent();
            if (session.input.Look.sqrMagnitude > .001f) lookFrames++;
            inputFrames++;
        }

        private IEnumerator Frames(int count)
        {
            int target = inputFrames + count;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "The Input System stopped processing dynamic updates.");
            yield return null;
        }

        private IEnumerator Press(Key key)
        {
            keys = new[] { key }; yield return Frames(2);
            keys = new Key[0]; yield return Frames(2);
        }

        private IEnumerator Click()
        {
            buttons = 1; yield return Frames(2);
            buttons = 0; yield return Frames(2);
        }

        private IEnumerator AimAt(Vector3 target)
        {
            aimTarget = target;
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return Frames(2);
            while (Vector3.Angle(user.view.transform.forward, target - user.view.transform.position) > .1f &&
                Time.realtimeSinceStartup < deadline) yield return Frames(1);
            aimTarget = null;
            yield return Frames(2);
            Assert.Less(Vector3.Angle(user.view.transform.forward, target - user.view.transform.position), .15f,
                "Mouse.delta must aim the enabled RoomMotor and actual interaction camera at the target.");
        }

        private IEnumerator PickUpWithE()
        {
            yield return AimAt(book.GetComponent<Collider>().bounds.center);
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(user.view.transform.position, user.view.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(book.GetComponent<LabInteractable>(), hit.collider.GetComponentInParent<LabInteractable>(),
                "The real room interaction ray must reach the physical book, not its desk.");
            yield return Press(Key.E);
            Assert.AreSame(book.GetComponent<LabInteractable>(), user.HeldProp, session.Message);
            Assert.AreEqual(CarryableBlockState.Held, book.State);
            Assert.IsFalse(user.IsPlacing);
            Assert.IsFalse(user.BlocksRoomMovement, "Carrying a book must still permit room exploration.");
        }

        private static Vector2 Horizontal(Vector3 position) { return new Vector2(position.x, position.z); }

        private void AssertStationary(Vector3 before, string operation)
        {
            Assert.Less(Vector2.Distance(Horizontal(before), Horizontal(session.room.transform.position)), .002f,
                operation + " must not translate the room actor; gravity is still allowed to settle it vertically.");
            Assert.IsTrue(session.room.enabled);
            Assert.IsTrue(session.RoomInputActive, "A global input lock would incorrectly disable mouse look too.");
        }

        private void AssertBookPlane()
        {
            var mirror = session.projection.mirrorSurface;
            Assert.AreEqual(book.GetComponent<BookProjectionSource>().placementMirrorDistance,
                -Vector3.Dot(book.transform.position - mirror.position, mirror.forward), .001f);
        }

        private IEnumerator AssertCanWalk(Key key, string operation)
        {
            Assert.IsFalse(user.BlocksRoomMovement, operation);
            Vector2 before = Horizontal(session.room.transform.position);
            keys = new[] { key };
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Vector2.Distance(before, Horizontal(session.room.transform.position)) < .08f &&
                Time.realtimeSinceStartup < deadline) yield return null;
            Assert.Greater(session.input.Move.sqrMagnitude, .9f, "The real keyboard Move action must be nonzero.");
            keys = new Key[0];
            yield return Frames(2);
            Assert.Greater(Vector2.Distance(before, Horizontal(session.room.transform.position)), .06f, operation);
        }

        [UnityTest] public IEnumerator CarryingCanWalkButPlacementClickImmediatelyLocksAllWasdAndCancelRestoresWalking()
        {
            yield return PickUpWithE();
            yield return AssertCanWalk(Key.D, "Holding the book before placement must allow real WASD movement.");

            Vector3 before = session.room.transform.position;
            // RoomMotor executes before RoomInteractor. This shared input frame
            // catches a one-frame walk if the lock only checks IsPlacing.
            keys = new[] { Key.W }; buttons = 1;
            yield return Frames(2);
            Assert.IsTrue(user.IsPlacing);
            Assert.IsTrue(user.BlocksRoomMovement);
            AssertStationary(before, "W + the first placement click");
            buttons = 0; keys = new Key[0]; yield return Frames(2);
            foreach (Key key in new[] { Key.W, Key.A, Key.S, Key.D })
            {
                keys = new[] { key }; yield return Frames(3);
                Assert.Greater(session.input.Move.sqrMagnitude, .9f, key + " did not reach the real Move action.");
                AssertStationary(before, "Placed-book " + key);
                AssertBookPlane();
                keys = new Key[0]; yield return Frames(1);
            }
            yield return Press(Key.C);
            Assert.IsFalse(user.IsHolding);
            Assert.AreEqual(CarryableBlockState.Dynamic, book.State);
            Assert.IsNull(session.projection.GetGravity(book.blockId, LifeAge.Adult));
            yield return AssertCanWalk(Key.D, "C cancellation must restore actual WASD movement.");
        }

        [UnityTest] public IEnumerator PlacementLocksTranslationButRealMouseLookAndAllThreeRotationAxesRemainAvailable()
        {
            yield return PickUpWithE();
            yield return Click();
            Assert.IsTrue(user.IsPlacing);
            Vector3 before = session.room.transform.position;
            var mirror = session.projection.mirrorSurface;
            Vector3 center = mirror.position - mirror.forward * book.GetComponent<BookProjectionSource>().placementMirrorDistance;
            int initialLookFrames = lookFrames;
            yield return AimAt(center);
            AssertBookPlane();
            foreach (Vector3 offset in new[] { mirror.right * .3f, -mirror.right * .3f,
                mirror.up * .3f, -mirror.up * .3f })
            {
                Vector3 oldBookPosition = book.transform.position;
                yield return AimAt(center + offset);
                Assert.Greater(Vector3.Distance(oldBookPosition, book.transform.position), .1f,
                    "Actual mouse look must move the book across both axes of its fixed plane.");
                Assert.Less(Vector3.Distance(center + offset, book.transform.position), .025f);
                AssertStationary(before, "Mouse look while placing");
                AssertBookPlane();
            }
            Assert.Greater(lookFrames, initialLookFrames, "The real Look action must have received mouse motion.");
            var rotationKeys = new[] { Key.Q, Key.T, Key.F };
            var axes = new[] { Vector3.forward, Vector3.right, Vector3.up };
            Vector3 fixedBookCenter = book.transform.position;
            for (int i = 0; i < rotationKeys.Length; i++)
            {
                Quaternion rotation = book.transform.localRotation;
                yield return Press(rotationKeys[i]);
                Quaternion difference = Quaternion.Inverse(rotation) * book.transform.localRotation;
                float degrees; Vector3 axis;
                difference.ToAngleAxis(out degrees, out axis);
                Assert.Greater(Quaternion.Angle(rotation, book.transform.localRotation), .1f,
                    "The movement lock must preserve " + rotationKeys[i] + " rotation.");
                Assert.Greater(Mathf.Abs(Vector3.Dot(axis.normalized, axes[i])), .98f);
                Assert.Less(Vector3.Distance(fixedBookCenter, book.transform.position), .025f);
                AssertStationary(before, "Rotation " + rotationKeys[i]);
                AssertBookPlane();
            }
            yield return Press(Key.C);
            Assert.IsFalse(user.BlocksRoomMovement);
        }

        [UnityTest] public IEnumerator RealConfirmationPublishesAValidProjectionAndRestoresWasd()
        {
            yield return PickUpWithE();
            yield return Click();
            Assert.IsTrue(user.IsPlacing);
            yield return Frames(3);
            Vector3 before = session.room.transform.position;
            // Only derive an aiming target. Neither this helper nor this test
            // writes the source pose, actor pose, or the published 2D geometry.
            Vector3 target = AdultBookTestFlow.RoomPosition(session,
                new Vector2(session.sideCamera.transform.position.x, 10f),
                book.GetComponent<BookProjectionSource>().placementMirrorDistance);
            yield return AimAt(target);
            AssertStationary(before, "Aiming a legal confirmation");
            AssertBookPlane();
            Assert.IsTrue(book.CanOccupyCurrentPose(), "The real book pose must clear the room geometry.");
            List<Vector2> hull;
            Assert.IsTrue(session.projection.TryGetProjectedHull(book.GetComponent<LabInteractable>(), out hull));
            string reason;
            Assert.IsTrue(ProjectedPlacementValidator.CanPlace(session, book.GetComponent<LabInteractable>(), hull, out reason), reason);
            yield return Click();
            Assert.IsFalse(user.IsHolding, session.Message);
            Assert.IsFalse(user.BlocksRoomMovement);
            Assert.IsTrue(book.IsStoredInMirror, session.Message);
            var motion = session.projection.GetGravity(book.blockId, LifeAge.Adult);
            Assert.IsNotNull(motion);
            AdultBookTestFlow.AssertHullMatches(hull, motion.WorldHull, .025f);
            yield return AssertCanWalk(Key.S, "Successful confirmation must restore actual WASD movement.");
        }
    }
}
