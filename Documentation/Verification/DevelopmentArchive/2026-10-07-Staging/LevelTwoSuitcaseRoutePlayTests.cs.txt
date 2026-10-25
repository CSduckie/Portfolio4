using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class LevelTwoSuitcaseRoutePlayTests
    {
        private GameSession session;
        private SuitcaseController suitcase;
        private const float Step = .01f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level02");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = false;
            session.side.enabled = false;
            session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
            if (session.sideInteractor != null) session.sideInteractor.enabled = false;
            suitcase = session.suitcase;
            Assert.IsNotNull(suitcase); Assert.IsNotNull(suitcase.suitcasePrefab);
            session.State.Acquire(suitcase.itemId);
            session.CompleteTransition(WorldMode.Side);
        }

        private Bounds Terrain(string name)
        {
            var collider = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Single(c => c.name == name);
            return collider.bounds;
        }

        private void StandAt(float x, Bounds bank)
        {
            session.side.Teleport(new Vector3(x, bank.max.y + .06f, bank.center.z));
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded);
            Assert.AreEqual(bank.max.y, session.side.transform.position.y, .1f);
        }

        private void DeployAndLift()
        {
            Assert.IsTrue(suitcase.TryDeploy(), "Deploy into the clear space immediately ahead of the bank.");
            Assert.IsFalse(suitcase.Suitcase.IsOpen);
            Assert.IsTrue(suitcase.TryBeginHold(suitcase.Suitcase), "Default deployment must stay within lift reach.");
        }

        private void MoveHeldTo(Vector3 target)
        {
            // Use the same swept movement API as WASD. No direct suitcase transform,
            // ApplyPose or collision-mask overrides are permitted in these tests.
            for (int i = 0; i < 400; i++)
            {
                Vector2 difference = target - suitcase.Suitcase.transform.position;
                if (difference.sqrMagnitude < .000001f) break;
                Assert.IsTrue(suitcase.TryMoveHeld(Vector2.ClampMagnitude(difference, .04f)),
                    "Suitcase movement blocked at " + suitcase.Suitcase.transform.position + " toward " + target);
            }
            Assert.Less(Vector3.Distance(target, suitcase.Suitcase.transform.position), .003f);
        }

        private void RotateHeld(float degrees)
        {
            float remaining = degrees;
            while (Mathf.Abs(remaining) > .0001f)
            {
                float step = Mathf.Clamp(remaining, -1f, 1f);
                Assert.IsTrue(suitcase.TryRotateHeld(step), "Suitcase rotation must keep its swept volume clear.");
                remaining -= step;
            }
        }

        private void JumpTo(float targetX, float expectedTop, Collider expectedSupport = null)
        {
            Assert.IsTrue(session.side.Grounded);
            Assert.IsTrue(session.side.TryJump());
            int respawns = session.checkpoints.RespawnCount;
            for (int i = 0; i < 350; i++)
            {
                float delta = targetX - session.side.transform.position.x;
                session.side.Tick(Mathf.Abs(delta) > .025f ? Mathf.Sign(delta) : 0, false, Step);
                if (session.side.Grounded && i > 3) break;
            }
            Assert.IsTrue(session.side.Grounded);
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
            Assert.AreEqual(targetX, session.side.transform.position.x, .13f);
            Assert.AreEqual(expectedTop, session.side.transform.position.y, .13f);
            if (expectedSupport != null) Assert.AreEqual(expectedSupport, session.side.SupportCollider);
        }

        private void WalkTo(float targetX, float expectedTop)
        {
            int respawns = session.checkpoints.RespawnCount;
            for (int i = 0; i < 500; i++)
            {
                float delta = targetX - session.side.transform.position.x;
                session.side.Tick(Mathf.Abs(delta) > .025f ? Mathf.Sign(delta) : 0, false, Step);
                if (Mathf.Abs(delta) < .08f && session.side.Grounded) break;
            }
            Assert.IsTrue(session.side.Grounded);
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
            Assert.AreEqual(targetX, session.side.transform.position.x, .13f);
            Assert.AreEqual(expectedTop, session.side.transform.position.y, .13f);
        }

        [UnityTest] public IEnumerator ClosedSuitcaseProvidesARealSteppingStoneAcrossFirstGap()
        {
            Bounds left = Terrain("Lower_Pillar_01"), right = Terrain("Lower_Pillar_02");
            Assert.AreEqual(3.42f, right.min.x - left.max.x, .02f);
            StandAt(left.max.x - 1f, left);
            DeployAndLift();
            float centerX = (left.max.x + right.min.x) * .5f;
            float halfHeight = suitcase.Suitcase.SizeFor(false).y * .5f;
            Vector3 goal = new Vector3(centerX, left.max.y - halfHeight, left.center.z);
            MoveHeldTo(new Vector3(goal.x, suitcase.Suitcase.transform.position.y, goal.z));
            MoveHeldTo(goal);
            Assert.IsTrue(suitcase.TryPlace());
            yield return null; // The release frame intentionally suppresses player input.
            Assert.IsTrue(session.SideInputActive);
            Assert.IsFalse(suitcase.Suitcase.IsOpen);
            JumpTo(centerX, left.max.y, suitcase.Suitcase.solid);
            JumpTo(right.center.x, right.max.y);
        }

        [UnityTest] public IEnumerator RaisedThenUnfoldedSuitcaseBridgesFirstGapWithoutOverlap()
        {
            Bounds left = Terrain("Lower_Pillar_01"), right = Terrain("Lower_Pillar_02");
            StandAt(left.max.x - 1f, left);
            DeployAndLift();
            float centerX = (left.max.x + right.min.x) * .5f;
            MoveHeldTo(new Vector3(suitcase.Suitcase.transform.position.x, left.max.y + 1f, left.center.z));
            MoveHeldTo(new Vector3(centerX, left.max.y + 1f, left.center.z));
            Assert.IsTrue(suitcase.TryToggleOpen());
            float halfHeight = suitcase.Suitcase.SizeFor(true).y * .5f;
            MoveHeldTo(new Vector3(centerX, left.max.y + halfHeight + .02f, left.center.z));
            Assert.IsTrue(suitcase.TryPlace());
            yield return null;
            Bounds bridge = suitcase.Suitcase.solid.bounds;
            Assert.Less(bridge.min.x, left.max.x); Assert.Greater(bridge.max.x, right.min.x);
            JumpTo(bridge.min.x + .6f, bridge.max.y, suitcase.Suitcase.solid);
            WalkTo(right.center.x, right.max.y);
        }

        [UnityTest] public IEnumerator RaisedUnfoldedAndRotatedSuitcaseMakesWalkableSecondGapRamp()
        {
            Bounds left = Terrain("Lower_Plateau_01"), right = Terrain("Lower_Plateau_02");
            float gap = right.min.x - left.max.x;
            Assert.AreEqual(3.48f, gap, .02f);
            StandAt(left.max.x - .9f, left);
            DeployAndLift();
            float centerX = (left.max.x + right.min.x) * .5f;
            float stagingY = left.max.y + .84f;
            MoveHeldTo(new Vector3(suitcase.Suitcase.transform.position.x, stagingY, left.center.z));
            MoveHeldTo(new Vector3(centerX, stagingY, left.center.z));
            Assert.IsTrue(suitcase.TryToggleOpen());
            float degrees = Mathf.Atan2(right.max.y - left.max.y, gap) * Mathf.Rad2Deg;
            Assert.Less(Mathf.Abs(degrees), session.Profile.maxSlope);
            RotateHeld(degrees);
            Vector3 size = suitcase.Suitcase.SizeFor(true);
            float radians = degrees * Mathf.Deg2Rad;
            float verticalExtent = Mathf.Abs(Mathf.Sin(radians)) * size.x * .5f +
                Mathf.Abs(Mathf.Cos(radians)) * size.y * .5f;
            // Keep the far bottom corner above the lower bank; do not bury either
            // ramp endpoint in terrain just to make its top line look continuous.
            float centerY = right.max.y + verticalExtent + .04f;
            MoveHeldTo(new Vector3(centerX, centerY, left.center.z));
            Assert.IsTrue(suitcase.TryPlace());
            yield return null;
            Assert.IsTrue(session.SideInputActive);
            float mountX = left.max.x - .1f;
            float surfaceY = centerY + Mathf.Tan(radians) * (mountX - centerX) +
                size.y * .5f / Mathf.Cos(radians);
            JumpTo(mountX, surfaceY, suitcase.Suitcase.solid);
            WalkTo(right.center.x, right.max.y);
        }
    }
}
