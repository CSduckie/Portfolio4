using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Reproduce the two real Level 01 confirmations which begin exactly flush with
    // terrain. No raised release pose, replacement floor or collider offset is used.
    public sealed class LevelOneFlushPlacementGravityPlayTests
    {
        private const float Step = .02f;
        private GameSession session;
        private LevelOneController level;
        private RoomInteractor user;
        private MirrorGridPlacement grid;
        private float originalAspect;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null;
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            level = Object.FindFirstObjectByType<LevelOneController>();
            Assert.IsNotNull(session);
            Assert.IsNotNull(level);
            originalAspect = session.sideCamera.aspect;
            user = session.checkpoints.interactor;
            grid = user.gridPlacement;
            Assert.IsNotNull(grid);
            Assert.IsTrue(grid.isActiveAndEnabled);
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            Assert.AreEqual(LifeAge.Child, session.State.Age);
            Assert.IsTrue(session.projection.confirmedPlatformsUseGravity);
            Assert.IsFalse(session.projection.gravityOnlyInSide);
            session.room.enabled = false;
            session.side.enabled = false;
            session.presentation.enabled = false;
            // TickGravity remains the production path; disable only its automatic clock.
            session.projection.enabled = false;
            grid.animatePlacementEntry = false;
            session.sideCamera.aspect = 16f / 9f;
            session.side.Teleport(new Vector3(251.7f, 1.06f, 40));
            session.sideCamera.transform.SetPositionAndRotation(new Vector3(254.1f, 3.2f, 20), Quaternion.identity);
            FaceMirror();
            session.presentation.SyncMirrorView();
            Physics.SyncTransforms();
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (user != null) user.CancelPlacement();
            if (session != null)
            {
                if (session.IsTransitioning) session.transition.enabled = false;
                session.projection.ClearOnRoomReturn();
                session.sideCamera.aspect = originalAspect;
            }
            yield return null;
        }

        private void FaceMirror()
        {
            Transform surface = session.projection.mirrorSurface;
            session.room.AdoptViewPose(surface.position - surface.forward * 3,
                Quaternion.LookRotation(surface.forward, Vector3.up));
            session.roomCamera.transform.SetPositionAndRotation(session.room.view.position, session.room.view.rotation);
        }

        private ProjectedBlockGravity ConfirmFlush(CarryableBlock block, Vector2Int target, Collider floor)
        {
            Assert.IsNotNull(floor);
            Physics.SyncTransforms();
            Assert.AreEqual(1, floor.bounds.max.y, .001f, "The original authored floor must remain at y=1.");
            FaceMirror();
            Assert.IsTrue(user.PickUp(block.GetComponent<LabInteractable>()));
            Assert.IsTrue(user.BeginPlacement());
            Assert.IsTrue(grid.IsReady);
            int guard = 0;
            while (grid.Cell != target && guard++ < 100)
            {
                Vector2Int direction = grid.Cell.x != target.x
                    ? new Vector2Int(target.x > grid.Cell.x ? 1 : -1, 0)
                    : new Vector2Int(0, target.y > grid.Cell.y ? 1 : -1);
                Assert.IsTrue(grid.TryMove(direction), "The real target cell must fit the mirror's construction view.");
            }
            Assert.AreEqual(target, grid.Cell);
            // Keep the supply block's default rotation, including the original triangle.
            Assert.IsTrue(grid.CanConfirm(), "Flush floor contact must be a legal confirmation rather than terrain penetration.");
            Assert.IsTrue(user.ConfirmPlacement());
            Assert.IsFalse(grid.IsActive);
            Assert.IsTrue(block.IsStoredInMirror);
            var motion = session.projection.GetGravity(block.blockId, LifeAge.Child);
            Assert.IsNotNull(motion);
            Assert.AreSame(block, motion.SourceBlock);
            Assert.IsTrue(motion.Platform.HasSnapshot);
            Assert.IsTrue(motion.Platform.solid.enabled);
            Physics.SyncTransforms();
            Bounds initial = motion.Platform.solid.bounds;
            Assert.AreEqual(target.x, initial.min.x, .003f);
            Assert.AreEqual(target.x + 1, initial.max.x, .003f);
            Assert.AreEqual(floor.bounds.max.y, initial.min.y, .003f,
                "The production confirmation must start flush; lifting the block would hide the failed initial sweep.");
            Assert.AreEqual(1, initial.size.y, .003f);
            Assert.AreEqual(40, motion.PlaneZ, .001f);
            return motion;
        }

        private void AssertStableContact(ProjectedBlockGravity motion, Collider floor, Quaternion rotation, Vector3 initialPose, int tick)
        {
            string evidence = "tick=" + tick + ", settled=" + motion.IsSettled +
                ", expired=" + motion.IsExpired + ", snapshot=" + motion.Platform.HasSnapshot +
                ", bounds=" + motion.Platform.solid.bounds + ", speed=" + motion.VerticalSpeed;
            Assert.IsTrue(motion.Platform.HasSnapshot, evidence);
            Assert.IsTrue(motion.Platform.solid.enabled, evidence);
            Assert.IsFalse(motion.IsExpired, evidence);
            Assert.IsTrue(motion.IsSettled, evidence);
            Assert.AreEqual(0, motion.VerticalSpeed, .0001f, evidence);
            Bounds bounds = motion.Platform.solid.bounds;
            Assert.GreaterOrEqual(bounds.min.y, floor.bounds.max.y - .003f, evidence);
            Assert.LessOrEqual(bounds.min.y, floor.bounds.max.y + .01f, evidence);
            Assert.Less(Vector3.Distance(initialPose, motion.transform.position), .003f,
                "A flush stationary support must prevent the first downward translation. " + evidence);
            Assert.Less(Quaternion.Angle(rotation, motion.transform.rotation), .001f, evidence);
            Vector3 normal;
            float depth;
            bool intersects = Physics.ComputePenetration(motion.Platform.solid,
                motion.Platform.solid.transform.position, motion.Platform.solid.transform.rotation,
                floor, floor.transform.position, floor.transform.rotation, out normal, out depth);
            Assert.IsFalse(intersects && depth > .003f,
                "The real convex platform must not be embedded in its actual terrain support. " + evidence + ", depth=" + depth);
        }

        private IEnumerator VerifyFlushContact(CarryableBlock block, Vector2Int cell, Collider floor)
        {
            var motion = ConfirmFlush(block, cell, floor);
            Quaternion rotation = motion.transform.rotation;
            Vector3 initialPose = motion.transform.position;
            // Assert the very first attempted fall, then retain support for three seconds.
            // Previously both confirmations could pass through the floor and expire.
            for (int tick = 1; tick <= 150; tick++)
            {
                session.projection.TickGravity(Step);
                Physics.SyncTransforms();
                AssertStableContact(motion, floor, rotation, initialPose, tick);
            }
            yield return null;
            AssertStableContact(motion, floor, rotation, initialPose, 151);
        }

        [UnityTest] public IEnumerator DefaultTriangleConfirmedFlushWithTheRealSecondIslandKeepsItsSupport()
        {
            var triangle = session.projection.blocks.First(b => b.GetComponent<MeshCollider>() != null);
            var floor = level.transform.Find("Section_02/BubbleIsland_02").GetComponent<Collider>();
            yield return VerifyFlushContact(triangle, new Vector2Int(261, 1), floor);
        }

        [UnityTest] public IEnumerator ConfirmedSquareIntersectingTheCapsuleAtItsEdgeBlocksEntryUntilJayIsClear()
        {
            var square=session.projection.blocks.First(block=>block.GetComponent<BoxCollider>()!=null);
            var floor=level.transform.Find("Section_02/BubbleIsland_02").GetComponent<Collider>();
            var motion=ConfirmFlush(square,new Vector2Int(261,1),floor);
            session.projection.TickGravity(Step);Assert.IsTrue(motion.IsSettled);
            session.side.Teleport(new Vector3(261,1.06f,40));
            var actor=session.side.GetComponent<CharacterController>();var bounds=actor.bounds;
            float half=bounds.extents.y-actor.radius;
            Assert.Contains(motion.Platform.solid,Physics.OverlapCapsule(bounds.center+Vector3.up*half,
                bounds.center-Vector3.up*half,actor.radius-.003f,Physics.AllLayers,QueryTriggerInteraction.Ignore));
            FaceMirror();Assert.IsFalse(session.projection.PrepareEntry());
            Assert.IsFalse(session.projection.IsPending);StringAssert.Contains("overlaps Jay",session.Message);
            session.side.Teleport(new Vector3(251.7f,1.06f,40));FaceMirror();
            Assert.IsTrue(session.projection.PrepareEntry());session.projection.CancelEntry();
            Assert.IsFalse(session.projection.IsPending);Assert.IsTrue(motion.Platform.HasSnapshot);
            yield return null;
        }

        [UnityTest] public IEnumerator SquareConfirmedFlushWithTheRealDoorPlatformKeepsItsSupport()
        {
            var square = session.projection.blocks.First(b => b.GetComponent<BoxCollider>() != null);
            var floor = level.transform.Find("Section_02/DoorPlatform").GetComponent<Collider>();
            yield return VerifyFlushContact(square, new Vector2Int(245, 1), floor);
        }
    }
}
