using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultBossSmokingPlayTests
    {
        GameSession session;
        AdultBossInteraction boss;
        AdultBossSmokingVisual visual;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.sideInteractor.enabled = session.checkpoints.interactor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            boss = Object.FindFirstObjectByType<AdultBossInteraction>();
            Assert.IsNotNull(boss); visual = boss.smokingVisual;
            Assert.IsNotNull(visual); Assert.IsTrue(visual.animator.isHuman);
            session.State.Acquire("lighter");
            session.side.Teleport(boss.InteractionPosition + Vector3.left * 1.2f + Vector3.down * .8f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (session != null) typeof(GameSession).GetProperty("MenuOpen").SetValue(session, false);
            StageTransfer.Clear(); yield return null;
        }

        [UnityTest]
        public IEnumerator LendingStartsOneWalkThenSmokingAndKeepsTheLighter()
        {
            Vector3 origin = boss.transform.position;
            Assert.IsTrue(boss.TryInteract(session));
            Assert.IsTrue(boss.IsComplete);
            Assert.IsTrue(session.State.CanUse("lighter"));
            Assert.AreEqual(1, visual.AnimationStartedCount);
            Assert.Less(Vector3.Distance(origin, boss.transform.position), .001f, "The boss must not teleport when the puzzle completes.");
            foreach (var blocker in boss.blockerColliders) if (blocker != null) Assert.IsFalse(blocker.enabled);
            Assert.IsFalse(boss.TryInteract(session)); session.Notify();
            Assert.AreEqual(1, visual.AnimationStartedCount, "Repeated refresh cannot restart the sequence.");
            yield return new WaitForSeconds(visual.lightSeconds + .35f);
            Assert.IsTrue(visual.IsWalking);
            Assert.Greater(Vector3.Distance(origin, boss.transform.position), .1f);
            Assert.Greater(Vector3.Distance(visual.TargetPosition, boss.transform.position), .1f);
            Transform leg = visual.animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Quaternion before = leg.localRotation;
            yield return new WaitForSeconds(.16f);
            Assert.Greater(Quaternion.Angle(before, leg.localRotation), 1, "The walking rig should take real steps.");
            float deadline = Time.realtimeSinceStartup + 8;
            while (!visual.IsSmoking && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(visual.IsSmoking);
            Assert.Less(Vector3.Distance(boss.transform.position, visual.TargetPosition), .001f);
            Assert.IsTrue(visual.Cigarette.activeInHierarchy);
            Assert.IsEmpty(visual.Cigarette.GetComponentsInChildren<Collider>());
            var hand = visual.animator.GetBoneTransform(HumanBodyBones.RightHand);
            Vector3 handBefore = hand.position;
            yield return new WaitForSeconds(visual.smokingCycleSeconds * .35f);
            Assert.Greater(Vector3.Distance(handBefore, hand.position), .035f, "The boss should raise the cigarette to the mouth.");
            // Observe an actual exhale rather than one exact render-frame phase;
            // an editor import or GameView refresh can overshoot WaitForSeconds.
            deadline = Time.realtimeSinceStartup + visual.smokingCycleSeconds + 1;
            while (visual.Smoke.particleCount == 0 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.Greater(visual.Smoke.particleCount, 0, "The smoking loop should exhale a soft puff.");
            Assert.IsTrue(session.State.CanUse("lighter"));
        }

        [UnityTest]
        public IEnumerator PausesInMenuAndRoomAndRestoresCompletedStateWithoutReplaying()
        {
            Vector3 origin = boss.transform.position;
            Assert.IsTrue(boss.TryInteract(session));
            yield return new WaitForSeconds(visual.lightSeconds + .2f);
            typeof(GameSession).GetProperty("MenuOpen").SetValue(session, true);
            yield return null;
            Vector3 stopped = boss.transform.position; float elapsed = visual.AnimationElapsed;
            yield return new WaitForSecondsRealtime(.15f);
            Assert.AreEqual(elapsed, visual.AnimationElapsed, .00001f);
            Assert.Less(Vector3.Distance(stopped, boss.transform.position), .00001f);
            typeof(GameSession).GetProperty("MenuOpen").SetValue(session, false);
            session.CompleteTransition(WorldMode.Room); yield return null;
            elapsed = visual.AnimationElapsed;
            yield return new WaitForSeconds(.15f);
            Assert.AreEqual(elapsed, visual.AnimationElapsed, .00001f);
            session.CompleteTransition(WorldMode.Side);
            yield return new WaitForSeconds(.15f);
            Assert.Greater(visual.AnimationElapsed, elapsed);
            session.State.CompletedPuzzles.Remove(boss.puzzleId); session.Notify();
            Assert.IsFalse(visual.HasStarted);
            Assert.Less(Vector3.Distance(origin, boss.transform.position), .001f);
            session.State.CompletedPuzzles.Add(boss.puzzleId); session.Notify();
            Assert.IsTrue(visual.IsSmoking);
            Assert.Less(Vector3.Distance(boss.stepAsidePoint.position, boss.transform.position), .001f);
            Assert.AreEqual(1, visual.AnimationStartedCount, "Restoring completed state should settle without a second lending animation.");
        }

        [UnityTest]
        public IEnumerator SmokingUsesABentElbowWithoutFoldingTheWrist()
        {
            session.State.CompletedPuzzles.Add(boss.puzzleId); session.Notify();
            var elbow = visual.animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var wrist = visual.animator.GetBoneTransform(HumanBodyBones.RightHand);
            var head = visual.animator.GetBoneTransform(HumanBodyBones.Head);
            Transform index = null, fingers = null;
            foreach (Transform joint in wrist.GetComponentsInChildren<Transform>())
            {
                if (joint.name.StartsWith("IndexFinger_01")) index = joint;
                else if (joint.name.StartsWith("Finger_01")) fingers = joint;
            }
            Assert.IsNotNull(index); Assert.IsNotNull(fingers);
            float greatestWristAngle = 0, closestGripToHead = float.PositiveInfinity, elbowLeadAtFace = 0;
            int samples = 0;
            float deadline = Time.realtimeSinceStartup + visual.smokingCycleSeconds + .25f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                Vector3 palm = (index.position + fingers.position) * .5f - wrist.position;
                float angle = Vector3.Angle(wrist.position - elbow.position, palm);
                greatestWristAngle = Mathf.Max(greatestWristAngle, angle);
                float distance = Vector3.Distance(visual.Cigarette.transform.position, head.position);
                if (distance < closestGripToHead)
                {
                    closestGripToHead = distance;
                    elbowLeadAtFace = Vector3.Dot(elbow.position - wrist.position, visual.visualRoot.forward);
                }
                Assert.Less(wrist.position.y, head.position.y + .05f, "The wrist must stay below the face; fingers should not become a salute.");
                samples++;
            }
            Assert.Greater(samples, 5, "Observe both lifting and lowering poses.");
            Assert.LessOrEqual(greatestWristAngle, 25.5f, "Measure the rendered palm against the forearm, independently of the driver's configured angle.");
            Assert.Less(closestGripToHead, .18f, "A straight wrist must still bring the cigarette close to the face.");
            Assert.Greater(elbowLeadAtFace, .005f, "The elbow should move in front so the forearm slopes back toward the mouth.");
        }
    }
}
