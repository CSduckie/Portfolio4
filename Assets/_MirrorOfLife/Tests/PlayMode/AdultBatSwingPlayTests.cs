using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultBatSwingPlayTests
    {
        private GameSession session;
        private BatController bat;
        private AdultBatSwingVisual swing;
        private GameObject glassFixture;
        private GameObject groundFixture;
        private readonly List<SoleMesh> soleMeshes = new List<SoleMesh>();

        private sealed class SoleMesh
        {
            public SkinnedMeshRenderer skin;
            public Mesh baked;
            public int[] leftVertices, rightVertices;
        }

        [UnitySetUp]
        public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
            session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            session.side.Teleport(new Vector3(1200, 0, 40));
            session.State.Acquire("baseball_bat");
            bat = session.GetComponent<BatController>();
            Assert.IsNotNull(bat);
            // Reach checks require an enabled item component; suppress keyboard
            // input without disabling its real gameplay availability.
            bat.enabled = true;
            bat.strikeKey = UnityEngine.InputSystem.Key.None;
            swing = session.side.GetComponent<AdultBatSwingVisual>();
            Assert.IsNotNull(swing);
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (glassFixture != null) Object.Destroy(glassFixture);
            if (groundFixture != null) Object.Destroy(groundFixture);
            foreach (var sample in soleMeshes) Object.Destroy(sample.baked);
            soleMeshes.Clear();
            if (session != null) typeof(GameSession).GetProperty("MenuOpen").SetValue(session, false);
            yield return null;
        }

        [UnityTest]
        public IEnumerator StrikeAnimatesHumanoidAndHandheldBatWithoutMovingPlayer()
        {
            Assert.IsFalse(bat.showStrike, "Level03 must persist the gameplay default without debug strike lines");
            var animator = swing.animator;
            Assert.IsTrue(animator.isHuman && animator.avatar.isValid);
            Assert.IsFalse(animator.applyRootMotion);
            Assert.IsEmpty(swing.heldBatVisual.GetComponentsInChildren<Collider>(true));
            Assert.IsFalse(swing.heldBatVisual.activeSelf, "The inventory item must not float across an open idle hand");
            var arm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var torso = animator.GetBoneTransform(HumanBodyBones.Spine);
            var armBefore = arm.localRotation;
            var torsoBefore = torso.localRotation;
            var rootPosition = session.side.transform.position;
            var rootRotation = session.side.transform.rotation;
            Assert.IsTrue(bat.TryStrike(rootPosition + new Vector3(3, .8f, 0)));
            AssertStrikeLineHidden();
            Assert.AreEqual(1, swing.PlayedSwingCount);
            yield return new WaitForSeconds(.18f);
            Assert.IsTrue(swing.IsSwinging);
            Assert.IsTrue(swing.heldBatVisual.activeInHierarchy);
            AssertStrikeLineHidden();
            Assert.Greater(Quaternion.Angle(armBefore, arm.localRotation), 3f, "No retargeted arm motion");
            Assert.Greater(Quaternion.Angle(torsoBefore, torso.localRotation), 1f, "No retargeted torso motion");
            Assert.Less(Vector3.Distance(rootPosition, session.side.transform.position), .001f);
            Assert.Less(Quaternion.Angle(rootRotation, session.side.transform.rotation), .01f);

            typeof(GameSession).GetProperty("MenuOpen").SetValue(session, true);
            yield return null;
            float elapsed = swing.SwingElapsed;
            var pausedArm = arm.localRotation;
            yield return new WaitForSecondsRealtime(.12f);
            Assert.AreEqual(elapsed, swing.SwingElapsed, .0001f);
            Assert.Less(Quaternion.Angle(pausedArm, arm.localRotation), .01f);
            typeof(GameSession).GetProperty("MenuOpen").SetValue(session, false);
            yield return new WaitForSeconds(swing.swingSeconds + swing.recoverySeconds + .15f);
            Assert.IsFalse(swing.IsSwinging);
            Assert.IsFalse(swing.heldBatVisual.activeSelf, "The held visual must hide after recovery");
            Assert.IsTrue(session.State.CanUse("baseball_bat"), "Hiding the held visual must preserve inventory ownership");
            Assert.AreEqual(0, animator.GetLayerWeight(animator.GetLayerIndex(swing.actionLayerName)), .001f);
            session.CompleteTransition(WorldMode.Room);
            yield return null;
            Assert.IsFalse(swing.heldBatVisual.activeSelf);
        }

        [UnityTest]
        public IEnumerator RecoveryKeepsHeadAndHipsFacingTargetInBothDirections()
        {
            // A real support collider keeps the existing locomotion layer in
            // idle while its normal facing code continues to run alongside the action.
            CreateGroundFixture();

            var animator = swing.animator;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Assert.IsNotNull(head);
            Assert.IsNotNull(hips);
            var facingRoot = swing.character.facingRoot;
            Assert.IsNotNull(facingRoot);
            int layer = animator.GetLayerIndex(swing.actionLayerName);
            var rootPosition = session.side.transform.position;
            var rootRotation = session.side.transform.rotation;

            foreach (float sign in new[] { 1f, -1f })
            {
                var targetDirection = Vector3.right * sign;
                swing.character.FaceWorldDirection(sign);
                animator.Play("Base Layer.Idle", 0, 0f);
                yield return null;
                yield return null;

                // Humanoid bone axes vary between rigs. Calibrate the anatomical
                // forward directions from THIS model's settled idle, not head.forward.
                var headForwardInBone = head.InverseTransformDirection(targetDirection);
                var hipsForwardInBone = hips.InverseTransformDirection(targetDirection);
                var animatorLocalRotation = animator.transform.localRotation;
                int countBefore = swing.PlayedSwingCount;
                Assert.IsTrue(bat.TryStrike(rootPosition + targetDirection * 3f + Vector3.up * .8f));
                Assert.AreEqual(countBefore + 1, swing.PlayedSwingCount);
                int recoverySamples = 0;
                float deadline = Time.realtimeSinceStartup + swing.swingSeconds + swing.recoverySeconds + 2f;
                while (swing.IsSwinging && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    string phase = "Facing " + sign + ", elapsed " + swing.SwingElapsed.ToString("F3");
                    Assert.Less(Vector3.Distance(rootPosition, session.side.transform.position), .001f, phase);
                    Assert.Less(Quaternion.Angle(rootRotation, session.side.transform.rotation), .01f, phase);
                    Assert.Greater(Vector3.Dot(facingRoot.forward.normalized, targetDirection), .999f,
                        "Presentation root turned away: " + phase);
                    Assert.Less(Quaternion.Angle(animatorLocalRotation, animator.transform.localRotation), .01f,
                        "Animation rotated the model root: " + phase);

                    if (!swing.IsSwinging || !animator.GetCurrentAnimatorStateInfo(layer).IsName("Bat Action.Recover"))
                        continue;
                    var headDirection = Vector3.ProjectOnPlane(head.TransformDirection(headForwardInBone), Vector3.up);
                    var hipsDirection = Vector3.ProjectOnPlane(hips.TransformDirection(hipsForwardInBone), Vector3.up);
                    Assert.Greater(headDirection.sqrMagnitude, .01f, "Head direction became vertical: " + phase);
                    Assert.Greater(hipsDirection.sqrMagnitude, .01f, "Hips direction became vertical: " + phase);
                    Assert.Less(Vector3.Angle(targetDirection, headDirection), 85f,
                        "The recovery animation turned the head backwards: " + phase);
                    Assert.LessOrEqual(Vector3.Angle(targetDirection, hipsDirection), 15f,
                        "The recovery animation spun the hips: " + phase);
                    recoverySamples++;
                }
                Assert.IsFalse(swing.IsSwinging, "The complete swing/recovery did not finish");
                Assert.GreaterOrEqual(recoverySamples, 3, "The test must observe actual recovery frames");
                yield return null;
                yield return null;
                Assert.Greater(Vector3.Dot(facingRoot.forward.normalized, targetDirection), .999f);
                Assert.Less(Vector3.Angle(targetDirection,
                    Vector3.ProjectOnPlane(head.TransformDirection(headForwardInBone), Vector3.up)), 10f,
                    "The head did not return to its original facing after recovery");
                Assert.Less(Vector3.Angle(targetDirection,
                    Vector3.ProjectOnPlane(hips.TransformDirection(hipsForwardInBone), Vector3.up)), 10f,
                    "The hips did not return to their original facing after recovery");
                Assert.IsFalse(swing.heldBatVisual.activeSelf);
                Assert.IsTrue(session.State.CanUse("baseball_bat"));
            }
        }

        [UnityTest]
        public IEnumerator EntireGroundedSwingKeepsBothShoeSolesPlantedInBothDirections()
        {
            CreateGroundFixture();
            var animator = swing.animator;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Play("Base Layer.Idle", 0, 0f);
            yield return new WaitForSeconds(.2f);
            BuildSoleSamplers();
            var rootPosition = session.side.transform.position;

            foreach (float sign in new[] { 1f, -1f })
            {
                swing.character.FaceWorldDirection(sign);
                animator.Play("Base Layer.Idle", 0, 0f);
                yield return new WaitForSeconds(.15f);
                Vector2 idleSoles = SampleSoleHeights();
                Assert.IsTrue(bat.TryStrike(rootPosition + new Vector3(sign * 3f, .8f, 0)));
                int samples = 0, attackSamples = 0, recoverySamples = 0;
                float deadline = Time.realtimeSinceStartup + swing.swingSeconds + swing.recoverySeconds + 2f;
                while (swing.IsSwinging && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    Vector2 soles = SampleSoleHeights();
                    string phase = "Facing " + sign + ", elapsed " + swing.SwingElapsed.ToString("F3");
                    Assert.LessOrEqual(Mathf.Abs(soles.x - idleSoles.x), .02f,
                        "Left shoe lifted or sank during the swing: " + phase);
                    Assert.LessOrEqual(Mathf.Abs(soles.y - idleSoles.y), .02f,
                        "Right shoe lifted or sank during the swing: " + phase);
                    Assert.Less(Vector3.Distance(rootPosition, session.side.transform.position), .001f);
                    samples++;
                    if (swing.IsSwinging && swing.SwingElapsed < swing.swingSeconds) attackSamples++;
                    if (swing.IsSwinging && swing.SwingElapsed >= swing.swingSeconds) recoverySamples++;
                }
                Assert.IsFalse(swing.IsSwinging);
                Assert.GreaterOrEqual(samples, 4);
                Assert.Greater(attackSamples, 0, "Must sample windup/strike, not only recovery");
                Assert.Greater(recoverySamples, 0);
                Assert.IsFalse(swing.heldBatVisual.activeSelf);
            }
        }

        [UnityTest]
        public IEnumerator RealJumpDuringSwingKeepsAirborneLegMotionAndDoesNotPinSolesToFloor()
        {
            CreateGroundFixture();
            var animator = swing.animator;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            swing.character.FaceWorldDirection(1f);
            animator.Play("Base Layer.Idle", 0, 0f);
            yield return new WaitForSeconds(.2f);
            BuildSoleSamplers();
            Vector2 idleSoles = SampleSoleHeights();
            var leftLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var rightLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var leftIdle = leftLeg.localRotation;
            var rightIdle = rightLeg.localRotation;
            float startY = session.side.transform.position.y;
            Assert.IsTrue(session.side.TryJump(), "Use the real motor's authorized jump");
            Assert.Greater(session.side.VerticalSpeed, 0f);
            Assert.IsTrue(bat.TryStrike(session.side.transform.position + new Vector3(3f, .8f, 0)));
            float peak = 0f, legMotion = 0f;
            int risingSamples = 0, airborneSoleSamples = 0;
            bool sawJump = false, sawFall = false;
            float deadline = Time.realtimeSinceStartup + 4f;
            while ((swing.IsSwinging || !session.side.Grounded) && Time.realtimeSinceStartup < deadline)
            {
                // Setup disables automatic movement to isolate user input. Tick is
                // the real CharacterController/gravity path, not a pose teleport.
                float beforeY = session.side.transform.position.y;
                session.side.Tick(0f, false, Time.deltaTime);
                yield return null;
                float height = session.side.transform.position.y - startY;
                peak = Mathf.Max(peak, height);
                var state = animator.GetCurrentAnimatorStateInfo(0);
                sawJump |= state.IsName("Base Layer.Jump");
                sawFall |= state.IsName("Base Layer.Fall");
                if (swing.IsSwinging && !session.side.Grounded)
                {
                    legMotion = Mathf.Max(legMotion, Quaternion.Angle(leftIdle, leftLeg.localRotation),
                        Quaternion.Angle(rightIdle, rightLeg.localRotation));
                    if (session.side.VerticalSpeed > 0f)
                    {
                        Assert.Greater(session.side.transform.position.y, beforeY,
                            "The strike interrupted the motor's upward movement");
                        risingSamples++;
                        if (height > .25f)
                        {
                            Vector2 soles = SampleSoleHeights();
                            Assert.Greater(soles.x - idleSoles.x, .08f, "Left shoe was pinned to the floor in a real jump");
                            Assert.Greater(soles.y - idleSoles.y, .08f, "Right shoe was pinned to the floor in a real jump");
                            airborneSoleSamples++;
                        }
                    }
                }
            }
            Assert.Greater(peak, .25f);
            Assert.Greater(risingSamples, 0);
            Assert.Greater(airborneSoleSamples, 0);
            Assert.Greater(legMotion, 3f, "Legs were frozen in the idle pose during the jump");
            Assert.IsTrue(sawJump && sawFall, "The locomotion layer must retain both airborne states");
            Assert.IsTrue(session.side.Grounded, "The real jump must land back on its support");
            Assert.IsFalse(swing.IsSwinging);
        }

        private void CreateGroundFixture()
        {
            int groundLayer = -1;
            for (int i = 0; i < 32; i++)
                if ((session.side.groundMask.value & (1 << i)) != 0) { groundLayer = i; break; }
            Assert.GreaterOrEqual(groundLayer, 0, "The side motor needs a ground layer");
            groundFixture = GameObject.CreatePrimitive(PrimitiveType.Cube);
            groundFixture.name = "AdultBatSwing_GroundFixture";
            groundFixture.layer = groundLayer;
            groundFixture.transform.position = session.side.transform.position + Vector3.down * .1f;
            groundFixture.transform.localScale = new Vector3(8f, .2f, 8f);
            Physics.SyncTransforms();
            session.side.Tick(0f, false, 0f);
            Assert.IsTrue(session.side.Grounded);
        }

        private void BuildSoleSamplers()
        {
            var animator = swing.animator;
            var leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Assert.IsNotNull(leftFoot);
            Assert.IsNotNull(rightFoot);
            int leftCount = 0, rightCount = 0;
            foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var baked = new Mesh();
                skin.BakeMesh(baked);
                var left = new List<int>();
                var right = new List<int>();
                var vertices = baked.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    var point = skin.transform.TransformPoint(vertices[i]);
                    // Cache the actual shoe-region vertex indices in idle. This
                    // also works when the imported shared mesh is not readable.
                    if (point.y > Mathf.Max(leftFoot.position.y, rightFoot.position.y) + .05f) continue;
                    float leftDistance = Vector3.Distance(point, leftFoot.position);
                    float rightDistance = Vector3.Distance(point, rightFoot.position);
                    if (Mathf.Min(leftDistance, rightDistance) > .2f) continue;
                    if (leftDistance < rightDistance) left.Add(i); else right.Add(i);
                }
                if (left.Count + right.Count == 0) { Object.Destroy(baked); continue; }
                leftCount += left.Count;
                rightCount += right.Count;
                soleMeshes.Add(new SoleMesh { skin = skin, baked = baked,
                    leftVertices = left.ToArray(), rightVertices = right.ToArray() });
            }
            Assert.Greater(leftCount, 2, "No usable left shoe mesh vertices");
            Assert.Greater(rightCount, 2, "No usable right shoe mesh vertices");
        }

        private Vector2 SampleSoleHeights()
        {
            var result = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            foreach (var sample in soleMeshes)
            {
                sample.skin.BakeMesh(sample.baked);
                var vertices = sample.baked.vertices;
                foreach (int index in sample.leftVertices)
                    result.x = Mathf.Min(result.x, sample.skin.transform.TransformPoint(vertices[index]).y);
                foreach (int index in sample.rightVertices)
                    result.y = Mathf.Min(result.y, sample.skin.transform.TransformPoint(vertices[index]).y);
            }
            return result;
        }

        private void AssertStrikeLineHidden()
        {
            if (bat.strikeVisual != null)
                Assert.IsFalse(bat.strikeVisual.enabled, "The bat's attack/reach line is visible");
            foreach (var line in bat.GetComponentsInChildren<LineRenderer>(true))
                if (line.name == "RemoteBatStrike")
                    Assert.IsFalse(line.enabled, "A generated strike line remained visible");
        }

        [UnityTest]
        public IEnumerator DisablingDebugStrikeLineClearsItWhileSideSimulationIsPaused()
        {
            Assert.IsFalse(bat.showStrike, "Do not mask a scene that still enables strike lines");
            // Opt in deliberately to exercise clearing an existing diagnostic
            // renderer, separately from the default gameplay assertions.
            bat.showStrike = true;
            Assert.IsTrue(bat.TryStrike(session.side.transform.position + new Vector3(3, .8f, 0)));
            Assert.IsNotNull(bat.strikeVisual);
            Assert.IsTrue(bat.strikeVisual.enabled);
            typeof(GameSession).GetProperty("MenuOpen").SetValue(session, true);
            Assert.IsFalse(session.SideRunning);
            bat.showStrike = false;
            bat.Tick(0f);
            AssertStrikeLineHidden();
            Assert.AreEqual(0, bat.strikeVisual.positionCount);
            yield return null;
            AssertStrikeLineHidden();
        }

        [UnityTest]
        public IEnumerator GlassInteractionKeepsImmediateBreakAndPlaysExactlyOneSwing()
        {
            Assert.IsFalse(bat.showStrike, "E interactions must use the saved no-line presentation setting");
            glassFixture = GameObject.CreatePrimitive(PrimitiveType.Cube);
            glassFixture.name = "AdultBatSwing_GlassFixture";
            glassFixture.transform.position = SideInteractor.InteractionOrigin(session) + Vector3.right * 2;
            var glass = glassFixture.AddComponent<AdultBreakableGlass>();
            glass.session = session;
            glass.puzzleId = "adult_bat_animation_test";
            glass.interactionRadius = 3;
            Physics.SyncTransforms();
            Assert.IsTrue(glass.TryInteract(session));
            AssertStrikeLineHidden();
            Assert.IsTrue(glass.IsBroken, "Presentation must not defer the existing break");
            Assert.IsFalse(glassFixture.GetComponent<Collider>().enabled);
            Assert.AreEqual(1, swing.PlayedSwingCount);
            bat.ShowInteractionReach(glass);
            AssertStrikeLineHidden();
            Assert.AreEqual(1, swing.PlayedSwingCount, "One E input must not restart the same-frame swing twice");
            Assert.IsTrue(session.State.CanUse("baseball_bat"));
            Assert.IsFalse(glass.TryInteract(session));
            yield return new WaitForSeconds(.15f);
            Assert.IsTrue(swing.IsSwinging);
            AssertStrikeLineHidden();
        }
    }
}
