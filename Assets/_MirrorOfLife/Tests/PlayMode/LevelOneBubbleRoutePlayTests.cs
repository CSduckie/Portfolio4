using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // The original map stays unchanged. All landing geometry comes from real room
    // blocks confirmed through the production grid and settled by projection gravity.
    public sealed class LevelOneBubbleRoutePlayTests
    {
        private const float Step = .02f;
        private GameSession session;
        private LevelOneController level;
        private BubbleController bubbles;
        private RoomInteractor user;
        private MirrorGridPlacement grid;
        private float originalAspect, peakFeetY, maxX, maxDrop;
        private int originalRespawns;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null;
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            level = Object.FindFirstObjectByType<LevelOneController>();
            Assert.IsNotNull(session);
            Assert.IsNotNull(level);
            bubbles = session.bubbles;
            user = session.checkpoints.interactor;
            grid = user.gridPlacement;
            Assert.IsNotNull(bubbles);
            Assert.IsNotNull(grid);
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            Assert.AreEqual(LifeAge.Child, session.State.Age);
            Assert.IsTrue(session.projection.confirmedPlatformsUseGravity);
            Assert.IsFalse(session.projection.gravityOnlyInSide, "Level 01 blocks must settle while being placed in the room.");
            session.room.enabled = false;
            session.side.enabled = false;
            session.presentation.enabled = false;
            bubbles.enabled = false;
            grid.animatePlacementEntry = false; // Separate tests cover the grid entry animation.
            originalAspect = session.sideCamera.aspect;
            session.sideCamera.aspect = 16f / 9f; // A deterministic board frame; no scene/asset lens changes.
            session.side.Teleport(new Vector3(251.7f, 1.06f, 40));
            session.sideCamera.transform.SetPositionAndRotation(new Vector3(254.1f, 3.2f, 20), Quaternion.identity);
            FaceMirror();
            session.presentation.SyncMirrorView();
            Physics.SyncTransforms();
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (bubbles != null) bubbles.ClearBubble();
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

        private ProjectedBlockGravity PlaceAndSettle(CarryableBlock block, Vector2Int cell, int quarterTurns = 0)
        {
            FaceMirror();
            Assert.IsTrue(user.PickUp(block.GetComponent<LabInteractable>()));
            Assert.IsTrue(user.BeginPlacement());
            Assert.IsTrue(grid.IsReady);
            int guard = 0;
            while (grid.Cell != cell && guard++ < 100)
            {
                Vector2Int direction = grid.Cell.x != cell.x
                    ? new Vector2Int(cell.x > grid.Cell.x ? 1 : -1, 0)
                    : new Vector2Int(0, cell.y > grid.Cell.y ? 1 : -1);
                Assert.IsTrue(grid.TryMove(direction), "The landing must fit the actual mirror's construction board.");
            }
            Assert.AreEqual(cell, grid.Cell);
            if (quarterTurns != 0) Assert.IsTrue(grid.Rotate(quarterTurns));
            Assert.IsTrue(grid.CanConfirm(), "The proposed landing block must clear terrain, Jay and prior confirmed blocks.");
            Assert.IsTrue(user.ConfirmPlacement());
            Assert.IsFalse(grid.IsActive);
            Assert.IsTrue(block.IsStoredInMirror);
            var motion = session.projection.GetGravity(block.blockId, LifeAge.Child);
            Assert.IsNotNull(motion);
            Assert.AreSame(block, motion.SourceBlock);
            Assert.IsTrue(motion.Platform.HasSnapshot);
            Assert.IsTrue(motion.Platform.solid.enabled);
            for (int i = 0; i < 150; i++) session.projection.TickGravity(Step);
            Physics.SyncTransforms();
            Assert.IsTrue(motion.IsSettled, "Real confirmed geometry must land on the real island or another confirmed block.");
            Assert.IsFalse(motion.IsExpired);
            Assert.AreEqual(40, motion.PlaneZ, .001f);
            return motion;
        }

        private void Drive(float horizontal)
        {
            bubbles.TickCooldown(Step);
            session.side.Tick(horizontal, false, Step);
            peakFeetY = Mathf.Max(peakFeetY, session.side.transform.position.y);
            maxX = Mathf.Max(maxX, session.side.transform.position.x);
            maxDrop = Mathf.Max(maxDrop, session.side.LastLandingDrop);
            Assert.AreEqual(originalRespawns, session.checkpoints.RespawnCount, Metrics());
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
        }

        private string Metrics()
        {
            return "peakFeetY=" + peakFeetY.ToString("0.000") +
                ", maxX=" + maxX.ToString("0.000") +
                ", maxLandingDrop=" + maxDrop.ToString("0.000") +
                ", respawns=" + (session.checkpoints.RespawnCount - originalRespawns) +
                ", feet=" + session.side.transform.position;
        }

        private IEnumerator LandWithoutSteering()
        {
            int guard = 0;
            while (!session.side.Grounded && guard++ < 150)
            {
                Drive(0);
                yield return null;
            }
            Assert.IsTrue(session.side.Grounded, Metrics());
            Assert.LessOrEqual(maxDrop, session.Profile.safeDrop + .01f, Metrics());
        }

        [UnityTest] public IEnumerator ConfirmedRoomBlocksProvideASafeLandingForTheOriginalEightMetreBubbleGap()
        {
            Assert.IsNull(level.transform.Find("Section_02/BubbleIsland_Middle"),
                "This test must validate the original map, without introducing an extra island.");
            var first = level.transform.Find("Section_02/BubbleIsland_01").GetComponent<Collider>();
            var second = level.transform.Find("Section_02/BubbleIsland_02").GetComponent<Collider>();
            Physics.SyncTransforms();
            Assert.AreEqual(8, second.bounds.min.x - first.bounds.max.x, .001f);
            Assert.AreEqual(1, first.bounds.max.y, .001f);
            Assert.AreEqual(1, second.bounds.max.y, .001f);
            Assert.AreEqual(1, bubbles.tuning.riseSpeed, .001f);
            Assert.AreEqual(3, bubbles.tuning.lifetimeSeconds, .001f);
            Assert.AreEqual(4, bubbles.tuning.useCooldown, .001f);
            Assert.AreEqual(1.5f, session.Profile.safeDrop, .001f);
            Assert.AreEqual(0, session.Profile.AllowedJumps);
            var squares = session.projection.blocks.Where(b => b.GetComponent<BoxCollider>() != null).ToArray();
            var ramps = session.projection.blocks.Where(b => b.GetComponent<MeshCollider>() != null).ToArray();
            Assert.AreEqual(2, squares.Length);
            Assert.AreEqual(3, ramps.Length);
            var lower = PlaceAndSettle(squares[0], new Vector2Int(260, 3));
            var upper = PlaceAndSettle(squares[1], new Vector2Int(260, 5));
            var descent = PlaceAndSettle(ramps[0], new Vector2Int(261, 4), -1);
            Assert.AreEqual(1, lower.Platform.solid.bounds.min.y, .03f);
            Assert.AreEqual(2, lower.Platform.solid.bounds.max.y, .03f);
            Assert.AreEqual(2, upper.Platform.solid.bounds.min.y, .04f);
            Assert.AreEqual(3, upper.Platform.solid.bounds.max.y, .04f);
            Assert.AreEqual(1, descent.Platform.solid.bounds.min.y, .03f);
            Assert.AreEqual(2, descent.Platform.solid.bounds.max.y, .03f);
            Vector2[] hull = descent.WorldHull;
            float leftTop = hull.Where(p => Mathf.Abs(p.x - 261) < .005f).Max(p => p.y);
            float rightTop = hull.Where(p => Mathf.Abs(p.x - 262) < .005f).Max(p => p.y);
            Assert.AreEqual(1, leftTop - rightTop, .003f, "Z once must bake a real descending 45-degree surface.");
            Assert.IsTrue(ramps.Skip(1).All(b => !b.IsSuspended), "The route uses two squares and only one of the three triangles.");

            Assert.IsTrue(session.State.Acquire("bubble_wand"));
            session.Notify();
            session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded);
            session.checkpoints.SetCheckpoint(new Vector3(251.7f, 1.06f, 40), "level1_blocks");
            FaceMirror();
            session.EnterSide();
            float deadline = Time.realtimeSinceStartup + 10;
            while (session.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            Assert.AreSame(upper, session.projection.GetGravity(squares[1].blockId, LifeAge.Child));
            Assert.IsTrue(upper.Platform.solid.enabled);
            originalRespawns = session.checkpoints.RespawnCount;
            peakFeetY = session.side.transform.position.y;
            maxX = session.side.transform.position.x;
            maxDrop = 0;

            Assert.IsTrue(bubbles.TryUse());
            int guard = 0;
            while (session.side.transform.position.x < 260.2f && guard++ < 160)
            {
                Assert.IsTrue(bubbles.IsCarrying, "The original eight-metre flight must fit the three-second lifetime.");
                Drive(1);
                yield return null;
            }
            Assert.GreaterOrEqual(session.side.transform.position.x, 260.2f, Metrics());
            Assert.Less(session.side.transform.position.x, upper.Platform.solid.bounds.max.x);
            Assert.IsTrue(bubbles.TryPopBubble(), "SPACE must let Jay descend onto the elevated real projection.");
            yield return LandWithoutSteering();
            Assert.AreSame(upper.Platform.solid, session.side.SupportCollider,
                "The successful landing must use the confirmed tower, not an unmodified island or a replacement test cube.");
            Assert.AreEqual(upper.Platform.solid.bounds.max.y, session.side.transform.position.y, .12f);
            Assert.Greater(maxDrop, .5f, "The bubble must perform a real descent onto the raised landing.");

            // Step off the tower and release A/D above the high end of the descending
            // triangle. Continuing to steer through the whole fall would skip its landing.
            guard = 0;
            while (session.side.transform.position.x < 261.3f && guard++ < 60)
            {
                Drive(1);
                yield return null;
            }
            Assert.GreaterOrEqual(session.side.transform.position.x, 261.3f, Metrics());
            Assert.Less(session.side.transform.position.x, 261.5f);
            yield return LandWithoutSteering();
            Assert.AreSame(descent.Platform.solid, session.side.SupportCollider,
                "The actual rotated triangle must provide the first safe descent support.");
            guard = 0;
            while (session.side.transform.position.x < 263.05f && guard++ < 120)
            {
                Drive(1);
                yield return null;
            }
            Assert.GreaterOrEqual(session.side.transform.position.x, 263.05f, Metrics());
            yield return LandWithoutSteering();
            Assert.AreEqual(0, session.side.transform.position.y, .12f, "Jay must reach the unchanged WallApproach floor safely.");
            Assert.AreEqual(originalRespawns, session.checkpoints.RespawnCount, Metrics());
            Assert.IsTrue(session.State.CanUse("bubble_wand"));
            Assert.AreEqual(LifeAge.Child, session.State.Age);
            TestContext.WriteLine("Original-map tower crossing: " + Metrics());
        }
    }
}
