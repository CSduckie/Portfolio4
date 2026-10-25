using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Keep the authored checkpoint lifecycle active when exercising a stage-start fallback.
    public sealed class AdultCheckpointFallbackAuditPlayTests
    {
        private GameSession session;
        private GameObject sealObject;
        private const float Step = .02f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            Assert.AreEqual(LifeAge.Adult, session.State.Age);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(session.SideInputActive);
            // Keep every real checkpoint enabled: their LateUpdate is the behavior under audit.
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (sealObject != null) Object.Destroy(sealObject);
            if (session != null) session.CancelAdultOperations();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }

        private CheckpointPoint Point(string name)
        {
            var point = Object.FindObjectsByType<CheckpointPoint>(FindObjectsSortMode.None)
                .Single(value => value.name == name);
            Assert.IsTrue(point.isActiveAndEnabled, name + " must retain its real Evaluate/LateUpdate.");
            return point;
        }

        private void Stand(Vector3 position)
        {
            session.side.Teleport(position);
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded, "No real ground at " + session.side.transform.position);
        }

        private bool SealOverlapsActorAt(Vector3 feet)
        {
            var actor = session.side.GetComponent<CharacterController>();
            Assert.IsTrue(actor.enabled);
            Physics.SyncTransforms();
            Bounds bounds = actor.bounds;
            Vector3 scale = actor.transform.lossyScale;
            float fullRadius = Mathf.Min(bounds.extents.y,
                actor.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            float lineHalf = Mathf.Max(0, bounds.extents.y - fullRadius);
            Vector3 center = bounds.center + feet - actor.transform.position;
            return Physics.OverlapCapsule(center + Vector3.up * lineHalf,
                center - Vector3.up * lineHalf, fullRadius - .004f,
                Physics.AllLayers, QueryTriggerInteraction.Ignore).Contains(sealObject.GetComponent<Collider>());
        }

        [UnityTest]
        public IEnumerator StageFallbackDoesNotLetTheRealStartMarkerReplaceTheSavedCheckpointOnFollowingFrames()
        {
            yield return AssertFallbackPreservesSavedCheckpoint(false);
        }

        [UnityTest]
        public IEnumerator PuzzleResetStageFallbackKeepsTheSavedCheckpointWithoutCountingADeath()
        {
            yield return AssertFallbackPreservesSavedCheckpoint(true);
        }

        private IEnumerator AssertFallbackPreservesSavedCheckpoint(bool resetPuzzle)
        {
            var start = Point("Checkpoint_Start");
            var target = Point("Checkpoint_AfterStep");
            Vector3 stage = session.checkpoints.stageSpawns[(int)LifeAge.Adult].position;
            Assert.Less(Vector3.Distance(stage, start.RespawnPosition), .001f,
                "This regression requires the real stage spawn to be inside the real start checkpoint.");
            Stand(stage); start.Evaluate();
            Assert.IsTrue(start.IsActivated); Assert.IsTrue(start.ContainsPlayer(session));
            int startActivations = start.ActivationCount;

            Stand(target.RespawnPosition);
            start.Evaluate(); target.Evaluate();
            Assert.IsFalse(start.ContainsPlayer(session));
            Assert.IsTrue(target.IsActivated);
            Vector3 saved = target.RespawnPosition;
            string savedPuzzle = session.checkpoints.CurrentPuzzle;
            Assert.AreEqual(saved, session.checkpoints.CurrentPosition);
            yield return null; // Let the unmodified start marker observe that Jay left it.
            Assert.AreEqual(saved, session.checkpoints.CurrentPosition);

            // Seal the entire finite +/-4 m search, including its vertical range.
            // The top is above the resolver's +8 m ceiling; there is no nearby escape surface.
            sealObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sealObject.name = "AdultFallback_SealedCheckpointSearch";
            sealObject.transform.position = saved + Vector3.up * 4f;
            sealObject.transform.localScale = new Vector3(9.5f, 28f, 4f);
            sealObject.layer = 0;
            Assert.AreNotEqual(0, session.side.groundMask.value & (1 << sealObject.layer));
            Physics.SyncTransforms();
            Assert.IsTrue(SealOverlapsActorAt(saved), "The saved checkpoint must actually be obstructed.");
            Assert.IsFalse(SealOverlapsActorAt(stage), "The authored stage start must remain clear.");
            Assert.Greater(Mathf.Abs(saved.x - stage.x), 5f);

            int respawns = session.checkpoints.RespawnCount;
            int expectedRespawns = respawns + (resetPuzzle ? 0 : 1);
            if (resetPuzzle)
            {
                // A distinct, clear old position rules out the reset's last-resort
                // "stay where Jay was" fallback accidentally satisfying this test.
                Stand(stage + Vector3.right * 2f);
                Assert.IsFalse(start.ContainsPlayer(session));
                Assert.IsFalse(SealOverlapsActorAt(session.side.transform.position));
                start.Evaluate();
                session.checkpoints.ResetCurrentPuzzle();
            }
            else
            {
                session.side.Teleport(new Vector3(stage.x, session.tuning.outOfBoundsY - 2f, stage.z));
                session.side.Tick(0, false, Step); // Use the real out-of-bounds Respawn caller.
                StringAssert.Contains("Returned to the safe stage start", session.Message);
            }
            Assert.AreEqual(expectedRespawns, session.checkpoints.RespawnCount,
                resetPuzzle ? "R reset must not count as a death." : "The out-of-bounds return must count once.");
            Assert.Less(Vector3.Distance(stage, session.side.transform.position), .001f,
                "This must be the authored stage fallback, not a local search result or failed return.");
            Assert.AreEqual(saved, session.checkpoints.CurrentPosition,
                "The service itself must preserve the checkpoint immediately after fallback.");

            for (int frame = 0; frame < 20; frame++)
            {
                session.side.Tick(0, false, Step);
                start.Evaluate();
                yield return null; // Also exercise the real enabled LateUpdate on every frame.
                Assert.AreEqual(saved, session.checkpoints.CurrentPosition,
                    "Fallback was overwritten by a live marker on frame " + frame +
                    "; start activations " + startActivations + " -> " + start.ActivationCount +
                    "; player=" + session.side.transform.position);
                Assert.AreEqual(savedPuzzle, session.checkpoints.CurrentPuzzle);
                Assert.AreEqual(expectedRespawns, session.checkpoints.RespawnCount,
                    "A safe fallback must not add later respawns.");
            }
            Assert.IsTrue(session.side.Grounded); Assert.IsTrue(start.ContainsPlayer(session));
            Assert.IsTrue(start.isActiveAndEnabled, "Preservation must not disable the authored checkpoint.");
            Assert.AreEqual(startActivations, start.ActivationCount,
                "A safety fallback is not an intentional new checkpoint entry.");

            // Real movement out of the volume must rearm it. A later intentional
            // walk back remains an ordinary checkpoint activation, not a permanent suppression.
            float outsideX = start.GetComponent<BoxCollider>().bounds.max.x + .5f;
            for (int frame = 0; frame < 100 && session.side.transform.position.x < outsideX; frame++)
            {
                session.side.Tick(1, false, Step); start.Evaluate(); yield return null;
                Assert.AreEqual(saved, session.checkpoints.CurrentPosition,
                    "Leaving the suppressed entry must retain the saved checkpoint.");
            }
            Assert.GreaterOrEqual(session.side.transform.position.x, outsideX,
                "Jay must actually walk out of the start volume.");
            Assert.IsFalse(start.ContainsPlayer(session));
            Assert.AreEqual(startActivations, start.ActivationCount);
            for (int frame = 0; frame < 100 && !start.ContainsPlayer(session); frame++)
            {
                session.side.Tick(-1, false, Step); start.Evaluate(); yield return null;
            }
            Assert.IsTrue(start.ContainsPlayer(session), "Jay must walk back into the start volume.");
            Assert.IsTrue(session.side.Grounded);
            Assert.AreEqual(startActivations + 1, start.ActivationCount,
                "Leaving and re-entering must reactivate the real checkpoint exactly once.");
            Assert.AreEqual(start.RespawnPosition, session.checkpoints.CurrentPosition);
            Assert.AreEqual(start.useCurrentPuzzle ? savedPuzzle : start.puzzleId, session.checkpoints.CurrentPuzzle);
            Assert.AreEqual(expectedRespawns, session.checkpoints.RespawnCount);
        }
    }
}
