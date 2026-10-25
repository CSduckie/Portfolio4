using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class LevelTwoScenePlayTests
    {
        private GameSession session;
        private Vector3 Spawn { get { return session.checkpoints.stageSpawns[(int)LifeAge.Student].position; } }

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.side.enabled = false;
            session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
        }

        private IEnumerator WaitForCrossing()
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (session.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning, "The shared mirror transition must finish.");
        }

        private void SettleOnFloor()
        {
            session.side.Teleport(Spawn);
            for (int i = 0; i < 60 && !session.side.Grounded; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded, "The student test spawn must have safe supporting terrain.");
        }

        [UnityTest] public IEnumerator StudentStartsDirectlyWithSharedSystemsAndNoStoryRoute()
        {
            Assert.AreEqual(LifeAge.Student, session.startingAge);
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            Assert.AreEqual(2, session.Profile.AllowedJumps);
            Assert.IsFalse(session.Profile.HasFallLimit);
            Assert.IsEmpty(session.State.GrowthNodes, "Starting this test must not fabricate childhood completion.");
            Assert.IsEmpty(session.State.CompletedPuzzles);
            Assert.Less(Vector3.Distance(Spawn, session.side.transform.position), .15f);
            Assert.IsNotNull(session.input);
            Assert.IsNotNull(session.presentation);
            Assert.IsNotNull(session.presentation.cameraRig);
            Assert.IsTrue(session.presentation.cameraRig.IsConfigured);
            Assert.IsNotNull(session.transition);
            Assert.IsNotNull(session.transition.mirrorSurface);
            Assert.IsNotNull(session.projection);
            Assert.IsNotNull(session.projection.mirrorSurface);
            Assert.IsNotNull(session.mirrorCamera.targetTexture);
            Assert.IsTrue(session.roomCamera.enabled);
            Assert.IsFalse(session.sideCamera.enabled);
            Assert.IsFalse(session.SideRunning);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(a => a.enabled));
            Assert.IsFalse(Object.FindObjectsByType<LevelOneController>(FindObjectsSortMode.None).Any(c => c.isActiveAndEnabled));
            Assert.IsFalse(Object.FindObjectsByType<ProgressMarker>(FindObjectsSortMode.None)
                .Any(m => m.isActiveAndEnabled && (m.kind == MarkerKind.Grow || m.kind == MarkerKind.Finish)));
            Assert.IsFalse(Object.FindObjectsByType<LevelGoal>(FindObjectsSortMode.None).Any(g => g.isActiveAndEnabled));
            yield return null;
        }

        [UnityTest] public IEnumerator MirrorRoundTripPreservesTheOneRemainingStudentAirJump()
        {
            session.EnterSide();
            yield return WaitForCrossing();
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            SettleOnFloor();
            Assert.IsTrue(session.side.TryJump());
            for (int i = 0; i < 6; i++) session.side.Tick(0, false, .02f);
            Vector3 position = session.side.transform.position;
            float velocity = session.side.VerticalSpeed;
            float peak = session.side.Air.PeakFeetY;

            session.EnterRoom();
            yield return WaitForCrossing();
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            Assert.IsFalse(session.SideRunning);
            Assert.IsFalse(session.side.TryJump());
            session.EnterSide();
            yield return WaitForCrossing();
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            Assert.Less(Vector3.Distance(position, session.side.transform.position), .001f);
            Assert.AreEqual(velocity, session.side.VerticalSpeed, .001f);
            Assert.AreEqual(peak, session.side.Air.PeakFeetY, .001f);
            Assert.AreEqual(1, session.side.Air.JumpsUsed);
            Assert.IsTrue(session.side.TryJump(), "Exactly one additional jump must remain after crossing.");
            Assert.IsFalse(session.side.TryJump(), "A third jump must be rejected.");
            for (int i = 0; i < 250 && !session.side.Grounded; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded);
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
            Assert.IsTrue(session.side.TryJump(), "Landing, rather than crossing the mirror, replenishes jumps.");
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            Assert.IsEmpty(session.State.GrowthNodes);
        }

        [UnityTest] public IEnumerator StudentCanLandFromSixMetresButVoidStillRestoresTheCheckpoint()
        {
            session.CompleteTransition(WorldMode.Side);
            SettleOnFloor();
            Vector3 floorPosition = session.side.transform.position;
            int respawns = session.checkpoints.RespawnCount;
            session.side.Teleport(floorPosition + Vector3.up * 6f);
            for (int i = 0; i < 250 && !session.side.Grounded; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded);
            Assert.Greater(session.side.LastLandingDrop, 5.8f);
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount, "Student high falls must not trigger the child fall rule.");
            Assert.Less(Mathf.Abs(session.side.transform.position.y - floorPosition.y), .15f);

            Vector3 outside = floorPosition;
            outside.y = session.tuning.outOfBoundsY - 2f;
            session.side.Teleport(outside);
            session.side.Tick(0, false, .02f);
            Assert.AreEqual(respawns + 1, session.checkpoints.RespawnCount);
            Assert.Less(Vector3.Distance(session.checkpoints.CurrentPosition, session.side.transform.position), .001f);
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            yield return null;
        }

        [UnityTest] public IEnumerator PuzzleResetRestoresStudentCheckpointWithoutCreatingGrowth()
        {
            session.CompleteTransition(WorldMode.Side);
            SettleOnFloor();
            session.checkpoints.SetCheckpoint(Spawn, "level2_student_test");
            Assert.IsTrue(session.side.TryJump());
            for (int i = 0; i < 6; i++) session.side.Tick(0, false, .02f);
            Assert.Greater(session.side.transform.position.y, Spawn.y + .1f);
            session.checkpoints.ResetCurrentPuzzle();
            Assert.Less(Vector3.Distance(Spawn, session.side.transform.position), .001f);
            Assert.AreEqual("level2_student_test", session.checkpoints.CurrentPuzzle);
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
            Assert.IsEmpty(session.State.GrowthNodes);
            Assert.IsEmpty(session.State.CompletedPuzzles);
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            yield return null;
        }
    }
}
