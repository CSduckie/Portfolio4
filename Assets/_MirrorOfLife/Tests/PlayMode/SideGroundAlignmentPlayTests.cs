using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class SideGroundAlignmentPlayTests
    {
        const float Z = 120f;
        GameSession session;
        GameObject fixture;
        Mesh rampMesh;

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (fixture != null) Object.Destroy(fixture);
            if (rampMesh != null) Object.Destroy(rampMesh);
            StageTransfer.Clear();
            yield return null;
        }
        IEnumerator Load(string scene)
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync(scene); yield return null; yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            if (session.sideInteractor != null) session.sideInteractor.enabled = false;
            if (session.checkpoints.interactor != null) session.checkpoints.interactor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
        }
        void Floor()
        {
            fixture = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fixture.name = "GroundAlignmentTest_Floor";
            fixture.transform.position = new Vector3(0, -.5f, Z);
            fixture.transform.localScale = new Vector3(20, 1, 4);
            Physics.SyncTransforms();
        }
        float LowestSole()
        {
            float lowest = float.PositiveInfinity;
            var baked = new Mesh();
            try
            {
                foreach (var skin in session.side.GetComponent<SideCharacterVisual>().facingRoot
                    .GetComponentsInChildren<SkinnedMeshRenderer>().Where(value => value.enabled))
                {
                    skin.BakeMesh(baked);
                    foreach (Vector3 vertex in baked.vertices)
                        lowest = Mathf.Min(lowest, skin.transform.TransformPoint(vertex).y);
                }
            }
            finally { Object.Destroy(baked); }
            Assert.IsFalse(float.IsInfinity(lowest), "A visible skinned actor is required.");
            return lowest;
        }

        [UnityTest] public IEnumerator AllSixScenesKeepFullSizeArtAndBringIdleSolesToTheFloor()
        {
            foreach (string scene in new[] { "Level1TestScene", "Level02", "Level03", "Level04", "TestScene", "Level2Test" })
            {
                yield return Load(scene); Floor();
                var motor = session.side;
                var visual = motor.GetComponent<SideCharacterVisual>();
                var cc = motor.GetComponent<CharacterController>();
                Assert.IsNotNull(visual, scene);
                Assert.AreEqual(1.5f, cc.height, .0001f, scene);
                Assert.AreEqual(.20f, cc.radius, .0001f, scene);
                Assert.AreEqual(.015f, cc.skinWidth, .0001f, scene);
                Assert.AreEqual(0, cc.center.y - cc.height * .5f, .0001f, "Root remains the feet coordinate.");
                Vector3 originalScale = visual.facingRoot.localScale;
                motor.Teleport(new Vector3(0, .08f, Z));
                for (int i = 0; i < 50; i++) motor.Tick(0, false, .02f);
                Assert.IsTrue(motor.Grounded, scene);
                Vector3 actor = motor.transform.position;
                yield return new WaitForSeconds(.30f);
                var animator = visual.animator;
                float idleDeadline = Time.realtimeSinceStartup + 2;
                while ((animator.IsInTransition(0) || !animator.GetCurrentAnimatorStateInfo(0).IsName("Idle")) &&
                    Time.realtimeSinceStartup < idleDeadline) yield return null;
                Assert.IsFalse(animator.IsInTransition(0), scene + " must finish its landing-to-idle transition.");
                var idle = animator.GetCurrentAnimatorStateInfo(0);
                Assert.IsTrue(idle.IsName("Idle"), scene + " must sample the idle state, not a landing pose.");
                Assert.IsTrue(animator.GetCurrentAnimatorClipInfo(0).Any(info => info.clip.name == "BreathingIdle"),
                    scene + " must exercise the real breathing animation.");
                float originalSpeed = animator.speed;
                foreach (float direction in new[] { -1f, 1f })
                {
                    visual.FaceWorldDirection(direction);
                    float minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
                    // Sample every part of one complete cycle, including its loop seam.
                    // Evaluate immediately before baking; no renderer bounds or assumed
                    // bind-pose sole height may substitute for the animated shoe mesh.
                    for (int sample = 0; sample <= 64; sample++)
                    {
                        animator.speed = 0;
                        animator.Play(idle.fullPathHash, 0, sample / 64f);
                        animator.Update(0);
                        float sole = LowestSole();
                        minimum = Mathf.Min(minimum, sole);
                        maximum = Mathf.Max(maximum, sole);
                        yield return null;
                    }
                    string facing = direction < 0 ? "left" : "right";
                    Debug.Log(scene + " idle sole / " + facing + ": min=" + minimum.ToString("F5") +
                        "m, max=" + maximum.ToString("F5") + "m (65 samples)");
                    Assert.GreaterOrEqual(minimum, -.035f, scene + " / " + facing + " shoes must not sink deeply into the floor.");
                    Assert.LessOrEqual(maximum, .002f, scene + " / " + facing + " shoes must remain in contact throughout idle.");
                    Assert.AreEqual(originalScale, visual.facingRoot.localScale, scene + " art must not be scaled down with the capsule.");
                    Assert.Less(Vector3.Distance(actor, motor.transform.position), .0001f, "Visual alignment cannot move gameplay root.");
                }
                animator.speed = originalSpeed;
                animator.Play(idle.fullPathHash, 0, 0);
                animator.Update(0);
                Object.Destroy(fixture); fixture = null; yield return null;
            }
        }

        [UnityTest] public IEnumerator RampAlignmentMovesOnlyArtAndReleasesWhenJumping()
        {
            yield return Load("Level03");
            fixture = new GameObject("GroundAlignmentTest_45DegreeRamp");
            fixture.transform.position = new Vector3(0, 0, Z);
            rampMesh = new Mesh { name = "GroundAlignment_45DegreeSupport" };
            rampMesh.vertices = new[] { new Vector3(0, 0, -2), new Vector3(2, 2, -2), new Vector3(2, 0, -2),
                new Vector3(0, 0, 2), new Vector3(2, 2, 2), new Vector3(2, 0, 2) };
            rampMesh.triangles = new[] { 0, 1, 2, 3, 5, 4, 0, 3, 4, 0, 4, 1, 1, 4, 5, 1, 5, 2, 0, 2, 5, 0, 5, 3 };
            rampMesh.RecalculateNormals(); rampMesh.RecalculateBounds();
            fixture.AddComponent<MeshCollider>().sharedMesh = rampMesh;
            Physics.SyncTransforms();
            var motor = session.side; var visual = motor.GetComponent<SideCharacterVisual>();
            motor.Teleport(new Vector3(1, 1.13f, Z));
            for (int i = 0; i < 30; i++) motor.Tick(0, false, .02f);
            Assert.IsTrue(motor.Grounded);
            Vector3 actor = motor.transform.position;
            yield return new WaitForSeconds(.25f);
            Assert.Less(visual.CurrentGroundOffset, visual.airborneVisualOffset - .02f,
                "A capsule on a 45 degree ramp needs extra visual correction beyond the flat floor.");
            Assert.Less(Vector3.Distance(actor, motor.transform.position), .0001f);
            Assert.IsTrue(motor.TryJump());
            motor.Tick(0, false, .02f);
            Assert.IsFalse(motor.Grounded); Assert.Greater(motor.VerticalSpeed, 0);
            float airborneY = motor.transform.position.y;
            yield return new WaitForSeconds(.25f);
            Assert.AreEqual(visual.airborneVisualOffset, visual.CurrentGroundOffset, .002f,
                "Airborne art must stop following the floor.");
            Assert.AreEqual(airborneY, motor.transform.position.y, .0001f);
        }
    }
}
