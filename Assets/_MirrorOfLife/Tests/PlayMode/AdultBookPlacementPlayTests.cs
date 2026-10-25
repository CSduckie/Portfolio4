using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Test poses are set on the physical source book. No test configures, moves,
    // or fabricates the published projection mesh or its collider.
    public static class AdultBookTestFlow
    {
        internal const float PlaneZ = 40f;
        internal const float ClimbAngle = 34f, IslandAngle = 0f, IslandReuseAngle = 34f;
        internal const float ClimbLength = 5.88f, IslandLength = 10.976f;
        internal static Vector2 ClimbCenter
        {
            get
            {
                float angle = ClimbAngle * Mathf.Deg2Rad;
                return new Vector2(256f + 30.1f - Mathf.Cos(angle) * ClimbLength * .5f,
                    4.2f - Mathf.Sin(angle) * ClimbLength * .5f - Mathf.Cos(angle) * .049f);
            }
        }
        internal static readonly Vector2 IslandCenter = new Vector2(256f + 43.9f + IslandLength * .5f, 3.35f);
        internal static Vector2 IslandReuseCenter
        {
            get
            {
                float angle = IslandReuseAngle * Mathf.Deg2Rad;
                // Its left top corner begins at local (56, 2). Island02 supplies
                // the actual support after gravity; the first island stays clear
                // around Jay while this same physical source is placed again.
                return new Vector2(256f + 56f + Mathf.Cos(angle) * IslandLength * .5f + Mathf.Sin(angle) * .049f,
                    2f + Mathf.Sin(angle) * IslandLength * .5f - Mathf.Cos(angle) * .049f);
            }
        }

        internal static CarryableBlock Book(GameSession session, string name)
        {
            var result = session.projection.blocks.SingleOrDefault(b => b != null && b.name == name);
            Assert.IsNotNull(result, "Missing physical projection source: " + name);
            Assert.IsNotNull(result.GetComponent<BookProjectionSource>());
            Assert.AreEqual(InteractionKind.Move, result.GetComponent<LabInteractable>().kind);
            return result;
        }
        // Focused interaction fixtures use authored indoor standing points from
        // Approach_Points_Rev4.json, verified by actual Unity collider rays.
        // This deliberately does not search for an unobstructed direction or claim walking coverage.
        internal static Vector3 AuthoredRoomApproach(LabInteractable prop)
        {
            Assert.IsNotNull(prop);
            Assert.AreEqual("Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity", prop.gameObject.scene.path,
                "These authored approach coordinates are only valid for the formal Level03 room.");
            Assert.AreEqual("_Room3D", prop.transform.root.name);
            switch (prop.name)
            {
                case "BookProjector_Climb": return new Vector3(-6f, .05f, .6f);
                case "BookProjector_Islands": return new Vector3(-4.4f, .05f, .6f);
                case "MousePickup": return new Vector3(-4.3f, .05f, 5.3f);
                case "WorkDocuments": return new Vector3(-2.4f, .05f, 7.6f);
                case "SuitcasePickup": return new Vector3(-2.8f, .05f, 7f);
                default:
                    Assert.Fail("No reviewed indoor approach exists for " + prop.name);
                    return Vector3.zero;
            }
        }

        internal static Vector2 Center(IList<Vector2> hull)
        {
            Assert.IsNotNull(hull); Assert.GreaterOrEqual(hull.Count, 3);
            Vector2 min = hull[0], max = hull[0];
            foreach (var point in hull) { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
            return (min + max) * .5f;
        }
        public static Vector3 RoomPosition(GameSession session, Vector2 desiredCenter, float mirrorDistance = 1.5f)
        {
            var mirror = session.projection.mirrorSurface; var camera = session.sideCamera;
            Vector3 viewport = camera.WorldToViewportPoint(new Vector3(desiredCenter.x, desiredCenter.y, PlaneZ));
            Rect crop = MirrorTransition.FitView(mirror.lossyScale.x / mirror.lossyScale.y, camera.aspect);
            Vector3 local = new Vector3((viewport.x - crop.x) / crop.width - .5f,
                (viewport.y - crop.y) / crop.height - .5f, 0);
            Assert.That(local.x, Is.InRange(-.499f, .499f), "Book center is outside the current mirror composition: " + desiredCenter);
            Assert.That(local.y, Is.InRange(-.499f, .499f), "Book height is outside the current mirror composition: " + desiredCenter);
            return mirror.TransformPoint(local) - mirror.forward * mirrorDistance;
        }
        public static List<Vector2> SetSourcePose(GameSession session, CarryableBlock book, Vector2 center, float angle)
        {
            Assert.IsTrue(session.checkpoints.interactor.IsPlacing);
            book.transform.SetPositionAndRotation(RoomPosition(session, center, book.GetComponent<BookProjectionSource>().placementMirrorDistance),
                session.projection.mirrorSurface.rotation * Quaternion.Euler(0, 0, angle));
            Physics.SyncTransforms();
            List<Vector2> hull;
            Assert.IsTrue(session.projection.TryGetProjectedHull(book.GetComponent<LabInteractable>(), out hull),
                "The actual room book did not produce a hull: " + book.name);
            Assert.Less(Vector2.Distance(center, Center(hull)), .005f, "The inverse projection did not place the physical source at the requested route center.");
            return hull;
        }
        internal static void AimRoomView(GameSession session, Vector3 eye, Quaternion rotation)
        {
            // Drive the authored view target as well as the output camera; the
            // enabled Cinemachine rig must retain the same real interaction ray.
            session.room.view.SetPositionAndRotation(eye, rotation);
            var rig = session.presentation.cameraRig;
            if (rig != null && rig.isActiveAndEnabled && rig.IsConfigured) rig.SyncRoomView(true);
            else session.checkpoints.interactor.view.transform.SetPositionAndRotation(eye, rotation);
            Physics.SyncTransforms();
        }
        internal static void AssertHullMatches(IList<Vector2> expected, IList<Vector2> actual, float tolerance = .003f)
        {
            Assert.AreEqual(expected.Count, actual.Count);
            foreach (var point in expected)
                Assert.IsTrue(actual.Any(candidate => Vector2.Distance(point, candidate) < tolerance),
                    "Published hull lost source vertex " + point);
        }
        internal static IEnumerator PlaceForRoute(GameSession session, CarryableBlock book, Vector2 center, float angle)
        {
            bool wasStored = book.IsStoredInMirror;
            var previous = session.projection.GetPlatform(book.blockId, session.State.Age);
            session.CompleteTransition(WorldMode.Room);
            if (wasStored)
            {
                Assert.IsFalse(book.IsStoredInMirror, "The reused physical source must eject when returning to the room.");
                Assert.IsNotNull(previous); Assert.IsFalse(previous.HasSnapshot,
                    "The first shadow must clear before the same book can be placed again.");
            }
            var user = session.checkpoints.interactor;
            Assert.IsFalse(user.enabled, "Route fixtures use the public workflow without an input Update replacing the calibrated pose.");
            Assert.IsTrue(book.GetComponent<LabInteractable>().Interact(user));
            Assert.IsTrue(session.State.CanUse("book")); Assert.AreSame(book.GetComponent<LabInteractable>(), user.HeldProp);
            Assert.IsTrue(user.BeginPlacement());
            yield return null; yield return null;
            session.presentation.SyncMirrorView();
            Assert.GreaterOrEqual(session.sideCamera.orthographicSize, book.GetComponent<BookProjectionSource>().previewOrthographicSize - .01f);
            var hull = SetSourcePose(session, book, center, angle);
            string reason;
            Assert.IsTrue(ProjectedPlacementValidator.CanPlace(session, book.GetComponent<LabInteractable>(), hull, out reason),
                "Authored route book placement blocked: " + book.name + ": " + reason);
            Assert.IsTrue(user.ConfirmPlacement(), "Real free-placement confirmation rejected " + book.name + ": " + session.Message);
            Assert.IsTrue(book.IsStoredInMirror); Assert.IsTrue(book.IsSuspended);
            var motion = session.projection.GetGravity(book.blockId, LifeAge.Adult);
            Assert.IsNotNull(motion); AssertHullMatches(hull, motion.WorldHull);
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(motion.Platform.HasSnapshot); Assert.IsTrue(motion.Platform.solid.enabled);
            Assert.AreSame(motion.Platform.meshFilter.sharedMesh, motion.Platform.solid.sharedMesh);
            for (int i = 0; i < 200 && !motion.IsSettled; i++) session.projection.TickGravity(.01f);
            Assert.IsTrue(motion.IsSettled, "The authored short-book placement must settle on real terrain before traversal.");
        }
    }

    public sealed class AdultBookPlacementPlayTests
    {
        private GameSession session;
        private RoomInteractor user;
        private CarryableBlock book;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] keys = new Key[0];
        private ushort buttons;
        private int inputFrames;
        private Vector2 desiredCenter;
        private bool aimPlacement;
        private Vector2 scroll;
        private Vector2 observedScroll;
        private Vector3 placementEyeOffset;
        private Vector3? placementRayOverride;
        private Vector3 placementEye, placementActorPosition;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            user = session.checkpoints.interactor;
            session.side.enabled = session.room.enabled = false; session.sideInteractor.enabled = false;
            session.side.Teleport(new Vector3(200f, .06f, AdultBookTestFlow.PlaneZ));
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, .01f);
            Assert.IsTrue(session.side.Grounded);
            session.CompleteTransition(WorldMode.Room);
            Assert.IsTrue(user.enabled); Assert.IsTrue(session.presentation.enabled);
            Assert.IsTrue(user.gridPlacement == null || !user.gridPlacement.isActiveAndEnabled);
            book = AdultBookTestFlow.Book(session, "BookProjector_Climb");
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            keys = new Key[0]; buttons = 0; inputFrames = 0; aimPlacement = false;
            scroll = observedScroll = Vector2.zero;
            placementEyeOffset = Vector3.zero; placementRayOverride = null;
            InputSystem.onBeforeUpdate += PushInput; InputSystem.onAfterUpdate += SelectInput;
            yield return Frames(2);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput; InputSystem.onAfterUpdate -= SelectInput;
            if (user != null) user.CancelPlacement();
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }
        private void PushInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            InputSystem.QueueStateEvent(mouse, new MouseState { buttons = buttons, scroll = scroll });
            if (aimPlacement && user.IsPlacing)
            {
                Vector3 position = AdultBookTestFlow.RoomPosition(session, desiredCenter,
                    book.GetComponent<BookProjectionSource>().placementMirrorDistance);
                // Ordinary aim only rotates a fixed camera. One dedicated test
                // offsets the camera to probe plane invariance, never the actor.
                // Actual WASD locking is covered by the RoomMotor input tests.
                var mirror = session.projection.mirrorSurface;
                Vector3 eye = placementEye + placementEyeOffset;
                AdultBookTestFlow.AimRoomView(session, eye,
                    Quaternion.LookRotation(placementRayOverride ?? position - eye, mirror.up));
            }
        }
        private void SelectInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            keyboard.MakeCurrent(); mouse.MakeCurrent(); observedScroll = mouse.scroll.ReadValue(); inputFrames++;
        }
        private IEnumerator Frames(int count)
        {
            int target = inputFrames + count; float deadline = Time.realtimeSinceStartup + 30f;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "Book input timeout: actual=" + inputFrames + ", target=" + target + ", render=" + Time.frameCount);
            yield return null;
        }
        private IEnumerator Press(Key key)
        { keys = new[] { key }; yield return Frames(2); keys = new Key[0]; yield return Frames(2); }
        private IEnumerator Click()
        { buttons = 1; yield return Frames(2); buttons = 0; yield return Frames(2); }
        private IEnumerator CaptureFixedPlanePreview()
        {
            yield return Frames(2);
            string path = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../Documentation/Verification/Shadow49_Preview_20261016.png"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            float deadline = Time.realtimeSinceStartup + 30f;
            while ((!File.Exists(path) || new FileInfo(path).Length == 0) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsTrue(File.Exists(path) && new FileInfo(path).Length > 0,
                "The actual book placement preview screenshot was not written: " + path);
            TestContext.WriteLine("Fixed-depth book preview: " + path);
        }
        private void AssertFixedBookPlane(string stage)
        {
            var mirror = session.projection.mirrorSurface;
            Vector3 position = book.transform.position;
            Assert.IsFalse(float.IsNaN(position.x) || float.IsNaN(position.y) || float.IsNaN(position.z) ||
                float.IsInfinity(position.x) || float.IsInfinity(position.y) || float.IsInfinity(position.z), stage);
            Assert.AreEqual(book.GetComponent<BookProjectionSource>().placementMirrorDistance,
                -Vector3.Dot(position - mirror.position, mirror.forward), .001f,
                stage + ": physical book centre left its fixed mirror plane at " + position);
        }
        private void AssertAimedBookPosition(string stage)
        {
            AssertFixedBookPlane(stage);
            Assert.Less(Vector3.Distance(placementActorPosition, session.room.transform.position), .001f,
                stage + ": the placement fixture must not reposition the room actor.");
            Vector3 expected = AdultBookTestFlow.RoomPosition(session, desiredCenter,
                book.GetComponent<BookProjectionSource>().placementMirrorDistance);
            Assert.Less(Vector3.Distance(expected, book.transform.position), .005f,
                stage + ": the real input Update did not follow the current camera ray across the plane.");
        }
        private void AimAtPhysicalBook()
        {
            var solid = book.GetComponent<Collider>(); Assert.IsTrue(solid.enabled);
            Vector3 target = solid.bounds.center;
            var actor = session.room.GetComponent<CharacterController>();
            float eyeHeight = Mathf.Max(1.2f, session.room.view.position.y - session.room.transform.position.y);
            actor.enabled = false;
            session.room.transform.SetPositionAndRotation(AdultBookTestFlow.AuthoredRoomApproach(book.GetComponent<LabInteractable>()), Quaternion.identity);
            actor.enabled = true; Physics.SyncTransforms(); actor.Move(Vector3.down * .15f);
            Assert.IsTrue(actor.isGrounded, "Physical book approach requires real room flooring.");
            Vector3 eye = session.room.transform.position + Vector3.up * eyeHeight;
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(target - eye));
            Physics.SyncTransforms(); RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(user.view.transform.position, user.view.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(book.GetComponent<LabInteractable>(), hit.collider.GetComponentInParent<LabInteractable>(),
                "Physical book is occluded by " + hit.collider.name);
        }
        private IEnumerator BeginWithRealInput()
        {
            AimAtPhysicalBook(); yield return Frames(2); yield return Press(Key.E);
            Assert.AreSame(book.GetComponent<LabInteractable>(), user.HeldProp, "The actual E press must collect the visible book. " + session.Message);
            Assert.AreEqual(CarryableBlockState.Held, book.State); Assert.IsTrue(session.State.CanUse("book"));
            // This isolated fixture sets its approach before placement starts;
            // the continuous-route test reaches the same aisle by real walking.
            Assert.IsFalse(user.IsPlacing); Assert.IsFalse(user.BlocksRoomMovement);
            var mirror = session.projection.mirrorSurface;
            Vector3 approach = mirror.position - mirror.forward * 4f; approach.y = .06f;
            var actor = session.room.GetComponent<CharacterController>(); actor.enabled = false;
            session.room.transform.position = approach; actor.enabled = true; Physics.SyncTransforms();
            actor.Move(Vector3.down * .15f); Assert.IsTrue(actor.isGrounded);
            placementActorPosition = session.room.transform.position;
            placementEye = placementActorPosition + Vector3.up * 1.6f;
            placementEyeOffset = Vector3.zero; placementRayOverride = null;
            AdultBookTestFlow.AimRoomView(session, placementEye, Quaternion.LookRotation(mirror.position - placementEye, mirror.up));
            yield return Click();
            Assert.IsTrue(user.IsPlacing); Assert.AreEqual(CarryableBlockState.Placing, book.State);
            Assert.IsTrue(user.BlocksRoomMovement);
            Assert.GreaterOrEqual(session.sideCamera.orthographicSize, 12.49f);
            var panel = Object.FindFirstObjectByType<PlacementMirrorPreview>(); Assert.IsNotNull(panel);
            Assert.IsTrue(panel.IsVisible, "Free book placement must show the live right-side mirror feed.");
            desiredCenter = new Vector2(session.sideCamera.transform.position.x, 10f); aimPlacement = true;
            yield return Frames(3);
        }
        [UnityTest] public IEnumerator RealScrollCameraTranslationAndFourWayAimKeepTheBookAtFixedDepth()
        {
            yield return BeginWithRealInput(); AssertAimedBookPosition("Initial placement");
            Vector3 initial = book.transform.position;
            float initialDistance = user.PlacementDistance;
            foreach (float direction in new[] { 1f, -1f })
            {
                scroll = new Vector2(0, direction * 360f); yield return Frames(3);
                Assert.Greater(observedScroll.y * direction, 0f, "The virtual mouse must deliver a real signed wheel event.");
                Assert.AreEqual(initialDistance, user.PlacementDistance, .001f,
                    "Book placement must ignore the ordinary block wheel-distance control.");
                AssertAimedBookPosition("Wheel " + direction);
                Assert.Less(Vector3.Distance(initial, book.transform.position), .005f);
                scroll = Vector2.zero; yield return Frames(2);
            }
            var mirror = session.projection.mirrorSurface;
            // Front/back and lateral camera translations must not drag the plane
            // along with the camera; changing eye height must not freeze vertical aim.
            foreach (Vector3 offset in new[] { mirror.forward * .7f, -mirror.forward * .7f,
                mirror.right * .4f, mirror.up * .35f })
            {
                placementEyeOffset = offset; yield return Frames(3);
                AssertAimedBookPosition("Camera offset " + offset);
                Assert.Less(Vector3.Distance(initial, book.transform.position), .005f);
            }
            placementEyeOffset = Vector3.zero;
            Vector2 baseCenter = desiredCenter;
            foreach (Vector2 offset in new[] { Vector2.right * 2f, Vector2.left * 2f,
                Vector2.up * 2f, Vector2.down * 2f })
            {
                desiredCenter = baseCenter + offset; yield return Frames(3);
                AssertAimedBookPosition("Planar aim " + offset);
                Assert.Greater(Vector3.Distance(initial, book.transform.position), .1f,
                    "Both horizontal and vertical aiming must move the physical source.");
            }
            aimPlacement = false; yield return Press(Key.C); Assert.IsFalse(user.IsHolding);
        }
        [UnityTest] public IEnumerator RealThreeAxisRotationAndCancelThenReenterPreserveFixedDepth()
        {
            int sourceCount = Object.FindObjectsByType<BookProjectionSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            yield return BeginWithRealInput();
            Vector3 fixedCenter = book.transform.position;
            var rotateKeys = new[] { Key.Q, Key.T, Key.F };
            var localAxes = new[] { Vector3.forward, Vector3.right, Vector3.up };
            for (int i = 0; i < rotateKeys.Length; i++)
            {
                Quaternion before = book.transform.localRotation;
                yield return Press(rotateKeys[i]);
                Quaternion delta = Quaternion.Inverse(before) * book.transform.localRotation;
                float degrees; Vector3 axis; delta.ToAngleAxis(out degrees, out axis);
                Assert.Greater(Quaternion.Angle(before, book.transform.localRotation), .1f,
                    "Real " + rotateKeys[i] + " input must still rotate the source.");
                Assert.Greater(Mathf.Abs(Vector3.Dot(axis.normalized, localAxes[i])), .98f,
                    "The depth lock must retain each original local rotation axis: " + rotateKeys[i]);
                AssertAimedBookPosition("Rotate " + rotateKeys[i]);
                Assert.Less(Vector3.Distance(fixedCenter, book.transform.position), .005f);
            }
            yield return CaptureFixedPlanePreview();
            var original = book;
            aimPlacement = false; yield return Press(Key.C);
            Assert.IsFalse(user.IsHolding); Assert.AreEqual(CarryableBlockState.Dynamic, book.State);
            Assert.IsNull(session.projection.GetGravity(book.blockId, LifeAge.Adult));
            yield return BeginWithRealInput();
            Assert.AreSame(original.GetComponent<LabInteractable>(), user.HeldProp);
            AssertAimedBookPosition("Second real pickup and placement");
            Assert.AreEqual(sourceCount, Object.FindObjectsByType<BookProjectionSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            aimPlacement = false; yield return Press(Key.C); Assert.IsFalse(user.IsHolding);
        }
        [UnityTest] public IEnumerator ParallelAndBackwardCameraRaysKeepTheLastValidBookPlacement()
        {
            yield return BeginWithRealInput();
            Vector3 previous = book.transform.position;
            var mirror = session.projection.mirrorSurface;
            foreach (Vector3 direction in new[] { mirror.right, -mirror.forward })
            {
                placementRayOverride = direction; yield return Frames(3);
                Assert.IsFalse(user.UpdatePlacementPose(), "An invalid camera ray must report that no new book pose was placed.");
                AssertFixedBookPlane("Invalid ray " + direction);
                Assert.Less(Vector3.Distance(previous, book.transform.position), .005f,
                    "A parallel or backward ray must keep the last valid physical source pose.");
            }
            placementRayOverride = null; desiredCenter += Vector2.up;
            yield return Frames(3); AssertAimedBookPosition("Aim restored after invalid ray");
            aimPlacement = false; yield return Press(Key.C); Assert.IsFalse(user.IsHolding);
        }
        [UnityTest] public IEnumerator RealPickupPlacementRotationAndConfirmationPublishTheSameBookHull()
        {
            int sources = session.projection.blocks.Count(b => b != null && b.GetComponent<BookProjectionSource>() != null);
            yield return BeginWithRealInput();
            Quaternion before = book.transform.rotation;
            yield return Press(Key.Q);
            Assert.Greater(Quaternion.Angle(before, book.transform.rotation), .1f, "Real Q input must rotate the held source mesh.");
            List<Vector2> hull;
            Assert.IsTrue(session.projection.TryGetProjectedHull(book.GetComponent<LabInteractable>(), out hull));
            Assert.IsTrue(session.projection.UpdatePreview());
            AdultBookTestFlow.AssertHullMatches(hull, session.projection.GetCandidateHull(book.blockId));
            string reason;
            Assert.IsTrue(ProjectedPlacementValidator.CanPlace(session, book.GetComponent<LabInteractable>(), hull, out reason), reason);
            yield return Click(); aimPlacement = false;
            Assert.IsFalse(user.IsHolding); Assert.IsTrue(book.IsStoredInMirror, session.Message);
            Assert.IsTrue(book.GetComponentsInChildren<Renderer>(true).All(r => !r.enabled));
            Assert.IsTrue(book.GetComponentsInChildren<Collider>(true).All(c => !c.enabled));
            var motion = session.projection.GetGravity(book.blockId, LifeAge.Adult); Assert.IsNotNull(motion);
            AdultBookTestFlow.AssertHullMatches(hull, motion.WorldHull);
            Vector3 captured = motion.transform.position;
            yield return Frames(3);
            Assert.AreEqual(captured, motion.transform.position, "Book projections freeze while still in the room.");
            session.CompleteTransition(WorldMode.Side);
            Assert.AreSame(motion.Platform.meshFilter.sharedMesh, motion.Platform.solid.sharedMesh);
            Assert.AreEqual(sources, session.projection.blocks.Count(b => b != null && b.GetComponent<BookProjectionSource>() != null));
        }
        [UnityTest] public IEnumerator RealCancelReturnsThePhysicalSourceAndARealSecondPickupDoesNotDuplicateIt()
        {
            int count = Object.FindObjectsByType<BookProjectionSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            var original = book; yield return BeginWithRealInput(); yield return Press(Key.Q);
            aimPlacement = false; yield return Press(Key.C);
            Assert.IsFalse(user.IsHolding); Assert.IsFalse(book.IsStoredInMirror);
            Assert.AreEqual(CarryableBlockState.Dynamic, book.State);
            Assert.IsTrue(book.GetComponentsInChildren<Renderer>(true).All(r => r.enabled));
            Assert.IsTrue(book.GetComponentsInChildren<Collider>(true).All(c => c.enabled));
            Assert.IsNull(session.projection.GetGravity(book.blockId, LifeAge.Adult));
            // It may settle a few millimetres on its real desk after cancellation.
            Assert.Less(Vector2.Distance(new Vector2(book.HomePosition.x, book.HomePosition.z),
                new Vector2(book.transform.position.x, book.transform.position.z)), .02f);
            AimAtPhysicalBook(); yield return Frames(2); yield return Press(Key.E);
            Assert.AreSame(original.GetComponent<LabInteractable>(), user.HeldProp);
            Assert.AreEqual(count, Object.FindObjectsByType<BookProjectionSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
        }
        [UnityTest] public IEnumerator RealConfirmAcceptsStaticTerrainOverlapAndEntryKeepsTheEmbeddedBookStable()
        {
            yield return BeginWithRealInput();
            // The user's Door_B extends below the floor to Y=-1.695. This fixed
            // floor location keeps the 5.88 m hull left of both doors, so only
            // static terrain overlaps it, with no player or mechanism exemption.
            desiredCenter = new Vector2(196f, -.25f);
            yield return Frames(3);
            List<Vector2> hull;
            Assert.IsTrue(session.projection.TryGetProjectedHull(book.GetComponent<LabInteractable>(), out hull));
            Assert.IsTrue(book.CanOccupyCurrentPose(), "This test isolates 2D overlap from 3D room collision.");
            string reason;
            Assert.IsTrue(ProjectedPlacementValidator.CanPlace(session, book.GetComponent<LabInteractable>(), hull, out reason), reason);
            yield return Click(); aimPlacement = false;
            Assert.IsTrue(book.IsStoredInMirror, session.Message); Assert.IsFalse(user.IsHolding);
            var motion = session.projection.GetGravity(book.blockId, LifeAge.Adult); Assert.IsNotNull(motion);
            var terrain = Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None)
                .Single(value => value.name == "Upper_Base_Left");
            Vector3 normal; float penetration;
            Assert.IsTrue(Physics.ComputePenetration(motion.Platform.solid, motion.transform.position, motion.transform.rotation,
                terrain, terrain.transform.position, terrain.transform.rotation, out normal, out penetration),
                "The confirmed shape must actually intersect the authored static floor.");
            Assert.Greater(penetration, .003f);
            Vector3 committed = motion.transform.position;
            int respawns = session.checkpoints.RespawnCount;
            session.EnterSide(); Assert.IsTrue(session.IsTransitioning, "PrepareEntry rejected an allowed terrain-overlapping book: " + session.Message);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (session.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning); Assert.AreEqual(WorldMode.Side, session.State.Mode);
            for (int i = 0; i < 200; i++) session.projection.TickGravity(.01f);
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
            Assert.IsTrue(motion.Platform.HasSnapshot); Assert.IsTrue(motion.Platform.solid.enabled);
            Assert.IsTrue(motion.IsSettled); Assert.IsFalse(motion.IsExpired);
            Assert.Less(Vector3.Distance(committed, motion.transform.position), .001f,
                "An allowed embedded book must remain at its confirmed pose, not sink through the terrain.");
        }
        [UnityTest] public IEnumerator RealConfirmStillRejectsJayWhenStaticTerrainOverlapIsAllowed()
        {
            yield return BeginWithRealInput();
            var actor = session.side.GetComponent<CharacterController>();
            desiredCenter = new Vector2(actor.bounds.center.x, actor.bounds.center.y);
            yield return Frames(3);
            List<Vector2> hull;
            Assert.IsTrue(session.projection.TryGetProjectedHull(book.GetComponent<LabInteractable>(), out hull));
            Assert.IsTrue(book.CanOccupyCurrentPose(), "The room source must remain clear while its 2D hull overlaps Jay.");
            string reason;
            Assert.IsFalse(ProjectedPlacementValidator.CanPlace(session, book.GetComponent<LabInteractable>(), hull, out reason));
            StringAssert.Contains("Jay", reason);
            yield return Click();
            Assert.IsTrue(user.IsPlacing); Assert.IsTrue(user.BlocksRoomMovement);
            Assert.IsFalse(book.IsStoredInMirror); Assert.IsNull(session.projection.GetGravity(book.blockId, LifeAge.Adult));
            aimPlacement = false; yield return Press(Key.C); Assert.IsFalse(user.IsHolding);
        }
        [UnityTest] public IEnumerator RoomReturnClearsTheProjectionEjectsTheBookAndAllowsTheSameSourceToBePickedUpAgain()
        {
            yield return BeginWithRealInput(); yield return Click(); aimPlacement = false;
            Assert.IsTrue(book.IsStoredInMirror, session.Message);
            var motion = session.projection.GetGravity(book.blockId, LifeAge.Adult); Assert.IsNotNull(motion);
            session.CompleteTransition(WorldMode.Side); session.projection.TickGravity(.1f);
            Assert.Less(motion.transform.position.y, 10f, "A confirmed airborne book must begin falling after entering 2D.");
            session.CompleteTransition(WorldMode.Room);
            Assert.IsFalse(motion.Platform.HasSnapshot); Assert.IsFalse(motion.Platform.solid.enabled);
            Assert.IsFalse(book.IsStoredInMirror); Assert.AreEqual(CarryableBlockState.Dynamic, book.State);
            Assert.IsFalse(book.Body.isKinematic); Assert.IsTrue(book.Body.useGravity);
            Assert.IsTrue(book.GetComponentsInChildren<Renderer>(true).All(r => r.enabled));
            Assert.IsTrue(book.GetComponentsInChildren<Collider>(true).All(c => c.enabled));
            Assert.IsTrue(book.CanOccupyCurrentPose(), "Mirror ejection must not embed the restored source in room solids.");
            var original = book;
            Assert.IsTrue(book.GetComponent<LabInteractable>().Interact(user));
            Assert.AreSame(original.GetComponent<LabInteractable>(), user.HeldProp);
            Assert.AreEqual(2, Object.FindObjectsByType<BookProjectionSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            yield return Frames(2);
        }
        [UnityTest] public IEnumerator ASecondBookCannotOverlapTheFirstProjectionAndCancellingItKeepsTheFirstStored()
        {
            yield return BeginWithRealInput(); yield return Click(); aimPlacement = false;
            var first = book; Assert.IsTrue(first.IsStoredInMirror, session.Message);
            var motion = session.projection.GetGravity(first.blockId, LifeAge.Adult); Assert.IsNotNull(motion);
            Vector2[] captured = motion.WorldHull;
            book = AdultBookTestFlow.Book(session, "BookProjector_Islands");
            yield return BeginWithRealInput();
            desiredCenter = AdultBookTestFlow.Center(captured); yield return Frames(3);
            List<Vector2> hull;
            Assert.IsTrue(session.projection.TryGetProjectedHull(book.GetComponent<LabInteractable>(), out hull));
            Assert.IsTrue(book.CanOccupyCurrentPose(), "The stored source must not retain an invisible room collider.");
            string reason;
            Assert.IsFalse(ProjectedPlacementValidator.CanPlace(session, book.GetComponent<LabInteractable>(), hull, out reason));
            StringAssert.Contains("another placed block", reason);
            yield return Click(); Assert.IsTrue(user.IsPlacing); Assert.IsTrue(first.IsStoredInMirror);
            aimPlacement = false; yield return Press(Key.C);
            Assert.IsFalse(user.IsHolding); Assert.IsFalse(book.IsStoredInMirror);
            Assert.IsTrue(first.IsStoredInMirror); Assert.IsTrue(motion.Platform.HasSnapshot);
            Assert.IsTrue(motion.Platform.solid.enabled);
            AdultBookTestFlow.AssertHullMatches(captured, motion.WorldHull);
            Assert.IsNull(session.projection.GetGravity(book.blockId, LifeAge.Adult));
        }
    }
}
