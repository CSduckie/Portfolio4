using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    /// <summary>Real Level1 blocks and input, with an isolated floor and the real room capsule.</summary>
    public sealed class RoomBlockDropPlayTests
    {
        private static readonly Vector3 Origin = new Vector3(1000f, 10f, 1000f);
        private GameSession session;
        private RoomInteractor user;
        private CarryableBlock square, triangle;
        private CarryableBlock[] blocks;
        private Dictionary<Collider, bool> colliderDefaults;
        private Dictionary<Renderer, bool> rendererDefaults;
        private GameObject fixture;
        private Camera aimCamera, originalView;
        private Keyboard keyboard, originalKeyboard;
        private Key[] requestedKeys = new Key[0];
        private int inputFrames;
        private bool originalRoomEnabled, originalSideEnabled, originalPresentationEnabled;
        private bool originalUserEnabled, originalGridEnabled;
        private Vector3 originalRoomPosition;
        private Quaternion originalRoomRotation;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null; yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            Assert.AreEqual(LifeAge.Child, session.State.Age);
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            user = session.checkpoints.interactor;
            Assert.IsNotNull(user);
            Assert.IsTrue(user.allowBlockDrop, "Only Level1TestScene should explicitly opt into nearby block dropping.");
            blocks = session.projection.blocks;
            Assert.AreEqual(5, blocks.Length, "Exercise the real five-block pool, rather than a synthetic source.");
            Assert.AreEqual(2, blocks.Count(b => b.blockId.StartsWith("cube_")));
            Assert.AreEqual(3, blocks.Count(b => b.blockId.StartsWith("ramp_")));
            square = blocks.First(b => b.blockId.StartsWith("cube_"));
            triangle = blocks.First(b => b.blockId.StartsWith("ramp_"));
            // Imported art can keep disabled legacy components alongside the active mesh shape.
            colliderDefaults = blocks.SelectMany(b => b.GetComponentsInChildren<Collider>(true))
                .ToDictionary(c => c, c => c.enabled);
            rendererDefaults = blocks.SelectMany(b => b.GetComponentsInChildren<Renderer>(true))
                .ToDictionary(r => r, r => r.enabled);
            originalRoomEnabled = session.room.enabled;
            originalSideEnabled = session.side.enabled;
            originalPresentationEnabled = session.presentation.enabled;
            originalUserEnabled = user.enabled;
            originalView = user.view;
            originalRoomPosition = session.room.transform.position;
            originalRoomRotation = session.room.transform.rotation;
            session.room.enabled = false; session.side.enabled = false; session.presentation.enabled = false;
            if (user.gridPlacement != null)
            {
                originalGridEnabled = user.gridPlacement.enabled;
                // Grid entry animation has separate tests. These verify ordinary room hand state.
                user.gridPlacement.enabled = false;
            }
            fixture = new GameObject("RoomBlockDrop_TestFixture");
            fixture.transform.position = Origin;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "IsolatedDropFloor";
            floor.transform.SetParent(fixture.transform, false);
            floor.transform.localPosition = Vector3.down * .5f;
            floor.transform.localScale = new Vector3(24f, 1f, 24f);
            var controller = session.room.GetComponent<CharacterController>();
            bool controllerEnabled = controller.enabled;
            controller.enabled = false;
            session.room.transform.SetPositionAndRotation(Origin + Vector3.up * .03f, Quaternion.identity);
            controller.enabled = controllerEnabled;
            var cameraObject = new GameObject("IsolatedAimCamera", typeof(Camera));
            cameraObject.transform.SetParent(fixture.transform, false);
            cameraObject.transform.localPosition = Vector3.up * 1.6f;
            aimCamera = cameraObject.GetComponent<Camera>(); aimCamera.enabled = false;
            user.view = aimCamera; user.enabled = true;
            for (int i = 0; i < blocks.Length; i++)
            {
                // ReturnHome changes the pose only; the serialized/cached home remains the real scene home.
                blocks[i].ReturnHome(Origin + new Vector3(-7f + i * 2f, .8f, 5f), blocks[i].HomeRotation);
            }
            originalKeyboard = Keyboard.current;
            keyboard = InputSystem.AddDevice<Keyboard>();
            requestedKeys = new Key[0]; inputFrames = 0;
            InputSystem.onBeforeUpdate += PushInput;
            InputSystem.onAfterUpdate += SelectKeyboard;
            Physics.SyncTransforms();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput;
            InputSystem.onAfterUpdate -= SelectKeyboard;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (originalKeyboard != null && originalKeyboard.added) originalKeyboard.MakeCurrent();
            if (session != null)
            {
                if (session.IsTransitioning) session.transition.enabled = false;
                session.State.Mode = WorldMode.Room;
                if (user != null)
                {
                    user.ReturnHeld();
                    user.view = originalView;
                    if (user.gridPlacement != null) user.gridPlacement.enabled = originalGridEnabled;
                    user.enabled = originalUserEnabled;
                }
                if (blocks != null) foreach (var block in blocks) if (block != null) block.ResetHome();
                var controller = session.room.GetComponent<CharacterController>();
                bool controllerEnabled = controller.enabled;
                controller.enabled = false;
                session.room.transform.SetPositionAndRotation(originalRoomPosition, originalRoomRotation);
                controller.enabled = controllerEnabled;
                session.room.enabled = originalRoomEnabled;
                session.side.enabled = originalSideEnabled;
                session.presentation.enabled = originalPresentationEnabled;
            }
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }

        private void PushInput()
        {
            if (keyboard != null && InputState.currentUpdateType == InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(requestedKeys));
        }
        private void SelectKeyboard()
        {
            if (keyboard != null && InputState.currentUpdateType == InputUpdateType.Dynamic)
            { keyboard.MakeCurrent(); inputFrames++; }
        }
        private IEnumerator Press(params Key[] keys)
        {
            requestedKeys = keys;
            int target = inputFrames + 2;
            float deadline = Time.realtimeSinceStartup + 5f;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "The real input loop must consume the requested keys.");
            requestedKeys = new Key[0]; target = inputFrames + 2;
            deadline = Time.realtimeSinceStartup + 5f;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target);
        }
        private IEnumerator AimAt(CarryableBlock block)
        {
            Physics.SyncTransforms();
            var hit = block.GetComponentsInChildren<Collider>().First(c => c.enabled && !c.isTrigger);
            aimCamera.transform.rotation = Quaternion.LookRotation(hit.bounds.center - aimCamera.transform.position, Vector3.up);
            yield return null; yield return null;
        }
        private IEnumerator PickUpWithE(CarryableBlock block, bool arrange = true)
        {
            if (arrange)
            {
                block.ReturnHome(Origin + new Vector3(0f, 1.05f, 1.4f), Quaternion.identity);
                block.Body.useGravity = false;
                block.Body.linearVelocity = Vector3.zero; block.Body.angularVelocity = Vector3.zero;
            }
            yield return AimAt(block);
            yield return Press(Key.E);
            Assert.AreSame(block.GetComponent<LabInteractable>(), user.HeldProp, "E must pick up the real aimed scene block.");
            Assert.AreEqual(CarryableBlockState.Held, block.State);
            Assert.IsTrue(block.Body.isKinematic);
            Assert.IsFalse(block.Body.useGravity);
            aimCamera.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            yield return null;
        }
        private void AssertDynamic(CarryableBlock block)
        {
            Assert.AreEqual(CarryableBlockState.Dynamic, block.State);
            Assert.IsFalse(block.Body.isKinematic);
            Assert.IsTrue(block.Body.useGravity);
            Assert.IsFalse(block.IsStoredInMirror);
            foreach (var collider in block.GetComponentsInChildren<Collider>(true))
                Assert.AreEqual(colliderDefaults[collider], collider.enabled, "Release must restore the original collision state of " + collider.name);
            foreach (var renderer in block.GetComponentsInChildren<Renderer>(true))
                Assert.AreEqual(rendererDefaults[renderer], renderer.enabled, "Release must restore the original visibility of " + renderer.name);
        }
        private IEnumerator WaitForFloor(CarryableBlock block)
        {
            var collider = block.GetComponentsInChildren<Collider>(true)
                .First(c => c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy);
            int stable = 0;
            float deadline = Time.realtimeSinceStartup + 6f;
            while (stable < 3 && Time.realtimeSinceStartup < deadline)
            {
                yield return new WaitForFixedUpdate();
                Assert.Greater(block.Body.position.y, Origin.y - 1f, "The released block must not tunnel through the isolated floor.");
                bool onFloor = Mathf.Abs(collider.bounds.min.y - Origin.y) < .045f && Mathf.Abs(block.Body.linearVelocity.y) < .1f;
                stable = onFloor ? stable + 1 : 0;
            }
            Assert.GreaterOrEqual(stable, 3, "The actual rigidbody must land and settle on the floor.");
            Assert.GreaterOrEqual(collider.bounds.min.y, Origin.y - .025f);
        }

        [UnityTest]
        public IEnumerator RealSquareAndTriangleCanDropWithXLandAndBePickedUpAgainWithE()
        {
            foreach (var block in new[] { square, triangle })
            {
                Vector3 home = block.HomePosition;
                Vector3 serializedHome = block.GetComponent<LabInteractable>().homePosition;
                var constraints = block.Body.constraints;
                // Keep the release orientation observable even if input frames already include landing.
                // Translation and gravity remain fully simulated; manual rotation changes would still fail.
                block.Body.constraints = constraints | RigidbodyConstraints.FreezeRotation;
                try
                {
                    yield return PickUpWithE(block);
                    Assert.IsTrue(user.CanDropHeld);
                    Assert.IsTrue(user.RotateHeld(new Vector3(0f, 23f, 0f)));
                    Quaternion heldRotation = block.transform.rotation;
                    float expectedReleaseHeight = aimCamera.transform.position.y - user.blockDropBelowEye;
                    yield return Press(Key.X);
                    Assert.IsFalse(user.IsHolding); Assert.IsFalse(user.IsPlacing);
                    AssertDynamic(block);
                    Assert.Less(Quaternion.Angle(heldRotation, block.transform.rotation), .2f, "Dropping must preserve the held orientation.");
                    Assert.LessOrEqual(block.Body.position.y, expectedReleaseHeight + .05f);
                    Assert.Less(Vector2.Distance(new Vector2(Origin.x, Origin.z),
                        new Vector2(block.Body.position.x, block.Body.position.z)), 1.3f, "X releases nearby rather than returning home.");
                    yield return WaitForFloor(block);
                    Assert.Less(block.Body.position.y, expectedReleaseHeight - .2f, "The physical body must land below the configured release height.");
                    yield return PickUpWithE(block, false);
                    Assert.Less(Vector3.Distance(home, block.HomePosition), .0001f);
                    Assert.Less(Vector3.Distance(serializedHome, block.GetComponent<LabInteractable>().homePosition), .0001f);
                    user.ReturnHeld();
                }
                finally { block.Body.constraints = constraints; }
            }
            Assert.AreEqual(5, session.projection.blocks.Length);
        }

        [UnityTest]
        public IEnumerator ACloseWallRejectsXWithoutReleasingTheClippedHeldObjectThroughIt()
        {
            yield return PickUpWithE(square);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "DropBlockingWall"; wall.transform.SetParent(fixture.transform, false);
            wall.transform.localPosition = new Vector3(0f, 1f, .45f);
            wall.transform.localScale = new Vector3(5f, 4f, .1f);
            Physics.SyncTransforms();
            Vector3 pose = square.transform.position;
            Quaternion rotation = square.transform.rotation;
            Transform parent = square.transform.parent;
            Assert.Greater(pose.z, wall.GetComponent<Collider>().bounds.max.z,
                "Start with a held model already extending beyond the close wall; a clear endpoint alone is insufficient.");
            yield return Press(Key.X, Key.E);
            Assert.AreSame(square.GetComponent<LabInteractable>(), user.HeldProp);
            Assert.AreEqual(CarryableBlockState.Held, square.State); Assert.IsTrue(square.Body.isKinematic);
            Assert.AreSame(parent, square.transform.parent);
            Assert.Less(Vector3.Distance(pose, square.transform.position), .0001f);
            Assert.Less(Quaternion.Angle(rotation, square.transform.rotation), .001f);
            Assert.IsTrue(square.GetComponentsInChildren<Collider>(true).All(c => !c.enabled));
            Assert.IsFalse(user.IsPlacing);
            Object.Destroy(wall); yield return null;
            yield return Press(Key.X);
            Assert.IsFalse(user.IsHolding); AssertDynamic(square);
        }

        [UnityTest]
        public IEnumerator DisabledOptInSideModeAndPlacementDoNotAllowXToReleaseAHeldBlock()
        {
            yield return PickUpWithE(square);
            user.allowBlockDrop = false;
            Assert.IsFalse(user.CanDropHeld); yield return Press(Key.X);
            Assert.AreSame(square.GetComponent<LabInteractable>(), user.HeldProp);
            user.allowBlockDrop = true;
            session.State.Mode = WorldMode.Side;
            Assert.IsFalse(user.CanDropHeld); yield return Press(Key.X);
            Assert.AreEqual(CarryableBlockState.Held, square.State);
            Assert.IsTrue(user.IsHolding);
            session.State.Mode = WorldMode.Room;
            Assert.IsTrue(user.BeginPlacement()); Assert.IsTrue(user.IsPlacing);
            Assert.IsFalse(user.CanDropHeld); yield return Press(Key.X);
            Assert.IsTrue(user.IsHolding); Assert.IsTrue(user.IsPlacing);
            Assert.AreEqual(CarryableBlockState.Placing, square.State);
            Assert.IsTrue(square.Body.isKinematic);
        }

        [UnityTest]
        public IEnumerator CAndXOnTheSameInputFrameReturnsHomeInsteadOfDroppingNearby()
        {
            Vector3 home = triangle.GetComponent<LabInteractable>().homePosition;
            yield return PickUpWithE(triangle);
            var constraints = triangle.Body.constraints;
            // Verify the C destination without post-return gravity accumulating on a slow editor frame.
            triangle.Body.constraints = RigidbodyConstraints.FreezeAll;
            try
            {
                yield return Press(Key.C, Key.X);
                Assert.IsFalse(user.IsHolding); Assert.IsFalse(user.IsPlacing);
                AssertDynamic(triangle);
                Assert.Less(Vector3.Distance(home, triangle.transform.position), .003f, "C has priority over X and returns to the original scene home.");
                Assert.Greater(Vector3.Distance(Origin, triangle.transform.position), 100f);
                Assert.Less(Vector3.Distance(home, triangle.HomePosition), .0001f);
            }
            finally { triangle.Body.constraints = constraints; }
        }

        [UnityTest]
        public IEnumerator RepeatedDropAndRepickNeverRewritesTheOriginalHome()
        {
            Vector3 home = square.HomePosition;
            Vector3 serializedHome = square.GetComponent<LabInteractable>().homePosition;
            Quaternion homeRotation = square.HomeRotation;
            yield return PickUpWithE(square);
            for (int cycle = 0; cycle < 3; cycle++)
            {
                yield return Press(Key.X);
                AssertDynamic(square);
                yield return WaitForFloor(square);
                yield return PickUpWithE(square, false);
                Assert.Less(Vector3.Distance(home, square.HomePosition), .0001f);
                Assert.Less(Vector3.Distance(serializedHome, square.GetComponent<LabInteractable>().homePosition), .0001f);
                Assert.Less(Quaternion.Angle(homeRotation, square.HomeRotation), .001f);
            }
            var constraints = square.Body.constraints;
            square.Body.constraints = RigidbodyConstraints.FreezeAll;
            try
            {
                yield return Press(Key.C);
                Assert.IsFalse(user.IsHolding);
                Assert.Less(Vector3.Distance(serializedHome, square.transform.position), .003f);
            }
            finally { square.Body.constraints = constraints; }
            Assert.AreEqual(5, session.projection.blocks.Length);
        }

        [UnityTest]
        public IEnumerator DroppingOneHeldBlockLeavesAnotherStoredBlockAndItsPublishedPlatformIntact()
        {
            var mirror = session.projection.mirrorSurface;
            triangle.transform.SetPositionAndRotation(mirror.position - mirror.forward * .8f, mirror.rotation);
            triangle.StoreInMirror(mirror);
            session.projection.ConfirmBlock(triangle);
            var platform = session.projection.GetPlatform(triangle.blockId, LifeAge.Child);
            Assert.IsNotNull(platform); Assert.IsTrue(platform.HasSnapshot); Assert.IsTrue(platform.solid.enabled);
            Vector3 storedPose = triangle.transform.position;
            yield return PickUpWithE(square);
            yield return Press(Key.X, Key.E);
            Assert.IsFalse(user.IsHolding, "A successful X must return before E can pick the dropped block back up in the same frame.");
            AssertDynamic(square);
            Assert.IsTrue(triangle.IsStoredInMirror); Assert.IsTrue(triangle.IsSuspended);
            Assert.IsTrue(triangle.Body.isKinematic); Assert.IsFalse(triangle.Body.useGravity);
            Assert.IsTrue(triangle.GetComponentsInChildren<Renderer>(true).All(r => !r.enabled));
            Assert.IsTrue(triangle.GetComponentsInChildren<Collider>(true).All(c => !c.enabled));
            Assert.Less(Vector3.Distance(storedPose, triangle.transform.position), .0001f);
            Assert.AreSame(platform, session.projection.GetPlatform(triangle.blockId, LifeAge.Child));
            Assert.IsTrue(platform.HasSnapshot); Assert.IsTrue(platform.solid.enabled);
            Assert.AreEqual(0, session.projection.GetCandidateHull(square.blockId).Length);
            Assert.GreaterOrEqual(session.projection.GetCandidateHull(triangle.blockId).Length, 3);
            Assert.AreEqual(5, session.projection.blocks.Length);
        }
    }
}
