using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultBookResetPlayTests
    {
        private GameSession session;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
            session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (session != null) session.CancelAdultOperations();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            yield return null;
        }

        private void Stand(Vector3 feet)
        {
            session.side.Teleport(feet);
            for (int i = 0; i < 120 && !session.side.Grounded; i++) session.side.Tick(0f, false, .01f);
            Assert.IsTrue(session.side.Grounded, "The reset precondition needs real support at " + feet);
        }

        [UnityTest] public IEnumerator ResetWhileStandingOnTheCurrentPuzzleBookReturnsBothSourceAndProjectionConsistently()
        {
            var book = AdultBookTestFlow.Book(session, "BookProjector_Climb");
            var checkpoint = Object.FindObjectsByType<CheckpointPoint>(FindObjectsSortMode.None)
                .Single(point => point.gameObject.scene == session.gameObject.scene &&
                    !point.useCurrentPuzzle && point.puzzleId == book.puzzleId);
            Stand(checkpoint.RespawnPosition);
            checkpoint.Evaluate();
            Assert.IsTrue(checkpoint.IsActivated, "Use the authored checkpoint rather than replacing the current puzzle in the fixture.");
            Assert.AreEqual(book.puzzleId, session.checkpoints.CurrentPuzzle);
            Assert.IsFalse(session.State.CompletedPuzzles.Contains(book.puzzleId));
            Vector3 returnPosition = session.checkpoints.CurrentPosition;
            int respawns = session.checkpoints.RespawnCount;

            yield return AdultBookTestFlow.PlaceForRoute(session, book,
                AdultBookTestFlow.ClimbCenter, AdultBookTestFlow.ClimbAngle);
            var motion = session.projection.GetGravity(book.blockId, LifeAge.Adult);
            Assert.IsNotNull(motion);
            for (int i = 0; i < 150 && !motion.IsSettled; i++) session.projection.TickGravity(.01f);
            Assert.IsTrue(motion.IsSettled);
            var platform = motion.Platform;
            RaycastHit hit;
            Assert.IsTrue(platform.solid.Raycast(new Ray(new Vector3(AdultBookTestFlow.ClimbCenter.x,
                12f, AdultBookTestFlow.PlaneZ), Vector3.down), out hit, 20f));
            Stand(hit.point + Vector3.up * .06f);
            Assert.AreSame(platform.solid, session.side.SupportCollider,
                "Jay must actually be standing on this book when the reset begins.");
            Assert.IsFalse(session.projection.CanRemoveBlock(book),
                "Normal pickup protection must be active so this exercises the supporting-book reset branch.");
            Assert.IsTrue(book.IsStoredInMirror);
            Assert.IsTrue(book.IsSuspended);

            // This is the actual R-key service entry. Do not pre-move Jay,
            // directly remove the platform, or return the source in the fixture.
            session.checkpoints.ResetCurrentPuzzle();
            session.projection.TickGravity(.02f);
            string diagnostic = "After R: source=" + book.State + ", stored=" + book.IsStoredInMirror +
                ", gravityPresent=" + (session.projection.GetGravity(book.blockId, LifeAge.Adult) != null) +
                ", snapshot=" + platform.HasSnapshot + ", solid=" + platform.solid.enabled +
                ", actor=" + session.side.transform.position + ", checkpoint=" + returnPosition;
            TestContext.WriteLine(diagnostic);
            var failures = new List<string>();
            System.Action<bool, string> require = (valid, message) => { if (!valid) failures.Add(message); };
            require(respawns == session.checkpoints.RespawnCount, "Puzzle reset is not a death.");
            require(book.puzzleId == session.checkpoints.CurrentPuzzle, "Reset must keep the current puzzle.");
            require(Vector3.Distance(returnPosition, session.side.transform.position) < .2f,
                "The current puzzle must return Jay to its authored safe checkpoint.");
            require(!platform.HasSnapshot, "The old 2D book must be cleared by this puzzle reset.");
            require(!platform.solid.enabled, "The old shadow collider must be disabled.");
            require(session.projection.GetGravity(book.blockId, LifeAge.Adult) == null,
                "A cleared shadow must not retain an unreachable gravity record for a still-stored source.");
            require(!book.IsStoredInMirror, "Reset must return the source as well as clearing its shadow.");
            require(book.State == CarryableBlockState.Dynamic, "The reset source must be Dynamic.");
            require(Vector3.Distance(book.HomePosition, book.transform.position) < .003f, "The source must return home.");
            require(book.GetComponentsInChildren<Renderer>(true).All(renderer => renderer.enabled), "The source must be visible.");
            require(book.GetComponentsInChildren<Collider>(true).All(collider => collider.enabled), "The source colliders must be enabled.");
            require(book.Body.useGravity, "The source must regain room gravity.");
            require(!book.Body.isKinematic, "The source body must regain room physics.");
            require(!session.checkpoints.interactor.IsHolding, "Reset must not leave a held source.");
            Assert.AreEqual(0, failures.Count, diagnostic + "\n" + string.Join("\n", failures));
            yield return null;
        }
    }
}
