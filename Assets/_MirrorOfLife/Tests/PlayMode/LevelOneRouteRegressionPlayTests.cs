using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // These tests keep the authored Level 01 map and tuning. They manually drive the
    // player once per frame, while the real checkpoint components run Update/LateUpdate.
    public sealed class LevelOneRouteRegressionPlayTests
    {
        private const float Step = .02f;
        private GameSession session;
        private LevelOneController level;
        private BubbleController bubbles;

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
            Assert.IsNotNull(bubbles);
            Assert.IsNotNull(bubbles.tuning);
            Assert.IsNotNull(bubbles.bubblePrefab);
            Assert.AreEqual(LifeAge.Child, session.State.Age);
            session.room.enabled = false;
            session.side.enabled = false;
            session.presentation.enabled = false;
            // SideMotor.Tick already advances BubbleController.Tick. Disable both Updates
            // so neither carrier movement nor the cooldown clock is advanced twice.
            bubbles.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(session.SideInputActive);
            Assert.IsFalse(session.IsTransitioning);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (bubbles != null) bubbles.ClearBubble();
            yield return null;
        }

        private Transform MapPoint(string name)
        {
            Transform point = level.transform.Find(name);
            Assert.IsNotNull(point, "The real Level 01 map must contain " + name);
            return point;
        }

        private static Vector3 SafePosition(Transform point)
        {
            // Preserve the existing SafePosition when an old marker is upgraded;
            // also support the standalone checkpoint prefab's RespawnPoint child.
            Transform safe = point.Find("SafePosition");
            if (safe == null) safe = point.Find("RespawnPoint");
            return safe != null ? safe.position : point.position;
        }

        private void StandAt(Vector3 feet)
        {
            session.side.Teleport(feet);
            session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded, "The actual Level 01 terrain must support this test position.");
            Assert.IsFalse(bubbles.IsCarrying);
        }

        private IEnumerator ObserveCheckpoint()
        {
            // Let both the old Update marker and the replacement LateUpdate checkpoint
            // evaluate through their actual lifecycle, rather than invoking either API.
            yield return null;
            yield return null;
        }

        private void AssertCurrentCheckpoint(Transform point)
        {
            Assert.Less(Vector3.Distance(SafePosition(point), session.checkpoints.CurrentPosition), .001f,
                "The last grounded checkpoint touched must become the real respawn position.");
        }

        [UnityTest] public IEnumerator PassingOverTheRealBubbleIslandCheckpointInTheAirDoesNotSaveIt()
        {
            Transform upper = MapPoint("Checkpoint_Upper");
            Transform island = MapPoint("Checkpoint_BubbleIslands");
            StandAt(SafePosition(upper));
            yield return ObserveCheckpoint();
            AssertCurrentCheckpoint(upper);
            Vector3 saved = session.checkpoints.CurrentPosition;
            int respawns = session.checkpoints.RespawnCount;

            // This pose is inside the old marker's two-metre vertical range but
            // above the actual island. Keep SideMotor disabled so Update cannot
            // turn this airborne observation into a landing between assertions.
            session.side.Teleport(SafePosition(island) + Vector3.up * 1.25f);
            session.side.Tick(0, false, Step);
            Assert.IsFalse(session.side.Grounded);
            Assert.IsTrue(session.side.Air.IsAirborne);
            yield return ObserveCheckpoint();
            Assert.IsFalse(session.side.Grounded);
            Assert.Less(Vector3.Distance(saved, session.checkpoints.CurrentPosition), .001f,
                "Passing over the real island checkpoint must not save it before a safe landing.");
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);

            // Positive control: the same checkpoint must still save through its
            // real lifecycle once the player genuinely touches its safe terrain.
            StandAt(SafePosition(island));
            yield return ObserveCheckpoint();
            AssertCurrentCheckpoint(island);
        }

        [UnityTest] public IEnumerator ReturningToTheRealUpperCheckpointAfterTheIslandSavesUpperAgain()
        {
            Transform upper = MapPoint("Checkpoint_Upper");
            Transform island = MapPoint("Checkpoint_BubbleIslands");
            int respawns = session.checkpoints.RespawnCount;
            StandAt(SafePosition(upper));
            yield return ObserveCheckpoint();
            AssertCurrentCheckpoint(upper);
            StandAt(SafePosition(island));
            yield return ObserveCheckpoint();
            AssertCurrentCheckpoint(island);
            StandAt(SafePosition(upper));
            yield return ObserveCheckpoint();
            AssertCurrentCheckpoint(upper);
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
            session.checkpoints.Respawn("Level 01 latest grounded checkpoint regression");
            Assert.Less(Vector3.Distance(SafePosition(upper), session.side.transform.position), .001f,
                "Death must restore the last Upper visit rather than the previously visited island.");
        }
    }
}
