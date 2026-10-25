using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class ProjectedSupportPlayTests
    {
        private const float PlaneZ = 110f;
        private GameSession session;
        private GameObject fixture;
        private Collider pan;
        private ProjectedBlockGravity gravity;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.side.enabled = false;
            session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            session.projection.enabled = false;
            session.projection.confirmedPlatformsUseGravity = true;
            session.projection.gravityOnlyInSide = true;
            session.side.Teleport(new Vector3(-5, .06f, PlaneZ));
            fixture = new GameObject("ProjectedSupport_TestFixture");
            Cube("Floor", new Vector3(0, -.5f, PlaneZ), new Vector3(30, 1, 4));
            pan = Cube("MovingPan", new Vector3(0, 1, PlaneZ), new Vector3(2, .4f, 2)).GetComponent<Collider>();
            gravity = Projection("StudentWeight", 0, 4, 2);
            Settle(gravity);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }

        private GameObject Cube(string name, Vector3 position, Vector3 size)
        {
            var result = GameObject.CreatePrimitive(PrimitiveType.Cube);
            result.name = name;
            result.transform.SetParent(fixture.transform);
            result.transform.position = position;
            result.transform.localScale = size;
            return result;
        }

        private ProjectedBlockGravity Projection(string name, float x, float y, float mass)
        {
            var sourceObject = Cube(name + "_RoomSource", new Vector3(x, 8, PlaneZ + 20), Vector3.one);
            var source = sourceObject.AddComponent<CarryableBlock>();
            source.blockId = name;
            var prop = source.GetComponent<LabInteractable>();
            prop.session = session;
            prop.kind = InteractionKind.Move;
            source.StoreInMirror(session.projection.mirrorSurface);
            var result = new GameObject(name + "_Projection", typeof(ProjectedPlatform));
            result.transform.SetParent(fixture.transform);
            result.transform.position = new Vector3(x, y, PlaneZ);
            var hull = new[]
            {
                new Vector2(x - .5f, y - .5f), new Vector2(x + .5f, y - .5f),
                new Vector2(x + .5f, y + .5f), new Vector2(x - .5f, y + .5f)
            };
            var platform = result.GetComponent<ProjectedPlatform>();
            platform.Configure(hull, PlaneZ, 1, true);
            var motion = result.AddComponent<ProjectedBlockGravity>();
            motion.Initialize(session.projection, source, LifeAge.Student, hull, PlaneZ);
            result.AddComponent<StudentWeight>().mass = mass;
            Physics.SyncTransforms();
            return motion;
        }

        private static void Settle(ProjectedBlockGravity motion)
        {
            for (int i = 0; i < 120 && !motion.IsSettled; i++) motion.Tick(.02f);
            Assert.IsTrue(motion.IsSettled);
        }

        private static void AssertOnPan(ProjectedBlockGravity motion, Collider surface)
        {
            Assert.IsTrue(motion.IsSettled);
            float gap = motion.Platform.solid.bounds.min.y - surface.bounds.max.y;
            Assert.That(gap, Is.InRange(-.005f, .035f));
        }

        private static void AssertNoPenetration(Collider a, Collider b)
        {
            Vector3 direction;
            float depth;
            bool overlaps = Physics.ComputePenetration(a, a.transform.position, a.transform.rotation,
                b, b.transform.position, b.transform.rotation, out direction, out depth);
            Assert.IsTrue(!overlaps || depth <= .003f, "Carried projections must not pass through scene solids or the player.");
        }

        [UnityTest] public IEnumerator SettledProjectionFollowsPanUpDownAndSidewaysThenFallsWhenSupportDisappears()
        {
            AssertOnPan(gravity, pan);
            Vector3 start = gravity.transform.position;
            pan.transform.position += new Vector3(.4f, .6f, 0);
            gravity.Tick(.02f);
            Assert.Less(Vector3.Distance(start + new Vector3(.4f, .6f, 0), gravity.transform.position), .008f);
            AssertOnPan(gravity, pan);
            start = gravity.transform.position;
            pan.transform.position += new Vector3(-.2f, -.35f, 0);
            gravity.Tick(.02f);
            Assert.Less(Vector3.Distance(start + new Vector3(-.2f, -.35f, 0), gravity.transform.position), .008f);
            AssertOnPan(gravity, pan);
            pan.enabled = false;
            start = gravity.transform.position;
            for (int i = 0; i < 10; i++) gravity.Tick(.02f);
            Assert.Less(gravity.transform.position.y, start.y - .1f);
            Assert.IsFalse(gravity.IsSettled);
            Assert.AreEqual(PlaneZ, gravity.transform.position.z, .001f);
            yield return null;
        }

        [UnityTest] public IEnumerator BalancePansCarryBothProjectedWeightsThroughTheirFullTravel()
        {
            var right = Cube("RightPan", new Vector3(3, 1, PlaneZ), new Vector3(2, .4f, 2)).GetComponent<Collider>();
            var heavier = Projection("HeavierStudentWeight", 3, 4, 3);
            Settle(heavier);
            var scaleObject = new GameObject("TestBalance");
            scaleObject.transform.SetParent(fixture.transform);
            var scale = scaleObject.AddComponent<BalancePlatform>();
            scale.enabled = false;
            scale.session = session;
            scale.leftPan = pan.transform;
            scale.rightPan = right.transform;
            scale.leftSurface = pan;
            scale.rightSurface = right;
            scale.maximumTravel = .6f;
            scale.travelSpeed = 2;
            scale.weights = new[] { gravity.GetComponent<StudentWeight>(), heavier.GetComponent<StudentWeight>() };
            for (int i = 0; i < 40; i++)
            {
                scale.Tick(.02f);
                gravity.Tick(.02f);
                heavier.Tick(.02f);
                AssertOnPan(gravity, pan);
                AssertOnPan(heavier, right);
            }
            Assert.AreEqual(-.6f, scale.Offset, .003f);
            Assert.AreEqual(2, scale.LeftMass, .001f);
            Assert.AreEqual(3, scale.RightMass, .001f);
            Assert.AreEqual(1.6f, pan.transform.position.y, .003f);
            Assert.AreEqual(.4f, right.transform.position.y, .003f);
            yield return null;
        }

        [UnityTest] public IEnumerator CarriedProjectionStopsBelowACeilingInsteadOfPassingThroughIt()
        {
            var ceiling = Cube("Ceiling", new Vector3(0, 3.2f, PlaneZ), new Vector3(3, .4f, 2)).GetComponent<Collider>();
            float before = gravity.transform.position.y;
            pan.transform.position += Vector3.up * 1.3f;
            gravity.Tick(.02f);
            Assert.Greater(gravity.transform.position.y, before + .2f);
            Assert.LessOrEqual(gravity.Platform.solid.bounds.max.y, ceiling.bounds.min.y + .003f);
            AssertNoPenetration(gravity.Platform.solid, ceiling);
            yield return null;
        }

        [UnityTest] public IEnumerator CarrySweepProtectsThePlayerEvenOutsideTheGroundMask()
        {
            var actor = session.side.GetComponent<CharacterController>();
            session.side.gameObject.layer = 2;
            session.side.groundMask = session.side.groundMask.value & ~(1 << 2);
            session.side.Teleport(new Vector3(1.5f, pan.bounds.max.y + .02f, PlaneZ));
            Physics.SyncTransforms();
            float before = gravity.transform.position.x;
            pan.transform.position += Vector3.right;
            gravity.Tick(.02f);
            Assert.Greater(gravity.transform.position.x, before + .1f);
            Assert.Less(gravity.transform.position.x, before + .95f);
            AssertNoPenetration(gravity.Platform.solid, actor);
            yield return null;
        }

        [UnityTest] public IEnumerator StudentRoomPausesGravityAndSupportMotionUntilSideWorldResumes()
        {
            session.State.Mode = WorldMode.Room;
            Assert.IsFalse(session.projection.GravityRunning);
            Vector3 start = gravity.transform.position;
            pan.transform.position += Vector3.up * .25f;
            gravity.Tick(.5f);
            Assert.AreEqual(start, gravity.transform.position);
            session.State.Mode = WorldMode.Side;
            gravity.Tick(.02f);
            AssertOnPan(gravity, pan);
            Assert.AreEqual(start.y + .25f, gravity.transform.position.y, .005f);
            pan.enabled = false;
            session.State.Mode = WorldMode.Room;
            start = gravity.transform.position;
            gravity.Tick(.1f);
            Assert.AreEqual(start, gravity.transform.position);
            session.projection.gravityOnlyInSide = false;
            gravity.Tick(.1f);
            Assert.Less(gravity.transform.position.y, start.y - .03f,
                "Existing scenes with live room gravity must retain their previous behavior.");
            yield return null;
        }

        [UnityTest] public IEnumerator PlayerRidingAProjectedWeightFollowsItsPanWithoutASecondCarry()
        {
            session.side.Teleport(new Vector3(0, gravity.Platform.solid.bounds.max.y + .02f, PlaneZ));
            for(int i = 0; i < 20 && !session.side.Grounded; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded);
            Assert.AreSame(gravity.Platform.solid, session.side.SupportCollider);
            Vector3 playerBefore = session.side.transform.position;
            Vector3 weightBefore = gravity.transform.position;
            pan.transform.position += Vector3.up * .3f;
            gravity.Tick(.02f);
            Assert.AreEqual(weightBefore.y + .3f, gravity.transform.position.y, .008f);
            Assert.AreEqual(playerBefore.y + .3f, session.side.transform.position.y, .025f);
            AssertNoPenetration(gravity.Platform.solid, session.side.GetComponent<CharacterController>());
            float afterCarry = session.side.transform.position.y;
            session.side.Tick(0, false, .02f);
            Assert.AreEqual(afterCarry, session.side.transform.position.y, .025f,
                "The next motor tick must not inherit the same support delta twice.");
            playerBefore = session.side.transform.position;
            pan.transform.position += Vector3.down * .2f;
            gravity.Tick(.02f);
            Assert.AreEqual(playerBefore.y - .2f, session.side.transform.position.y, .025f);
            AssertOnPan(gravity, pan);
            AssertNoPenetration(gravity.Platform.solid, session.side.GetComponent<CharacterController>());
            yield return null;
        }

        [UnityTest] public IEnumerator AProjectedWeightCannotLiftItsRiderThroughTheCeiling()
        {
            session.side.Teleport(new Vector3(0, gravity.Platform.solid.bounds.max.y + .02f, PlaneZ));
            for(int i = 0; i < 20 && !session.side.Grounded; i++) session.side.Tick(0, false, .02f);
            Assert.AreSame(gravity.Platform.solid, session.side.SupportCollider);
            var actor = session.side.GetComponent<CharacterController>();
            var ceiling = Cube("RiderCeiling", new Vector3(0, actor.bounds.max.y + .3f, PlaneZ),
                new Vector3(3, .2f, 2)).GetComponent<Collider>();
            pan.transform.position += Vector3.up * .6f;
            gravity.Tick(.02f);
            AssertNoPenetration(actor, ceiling);
            AssertNoPenetration(gravity.Platform.solid, actor);
            Assert.Less(gravity.Platform.solid.bounds.max.y, ceiling.bounds.min.y - 1f);
            yield return null;
        }

        [UnityTest] public IEnumerator StopAndRepublishForgetThePreviousSupportAnchor()
        {
            gravity.Stop();
            Assert.IsFalse(gravity.Platform.HasSnapshot);
            pan.transform.position += Vector3.up * 3;
            var hull = new[] { new Vector2(-.5f, 7.5f), new Vector2(.5f, 7.5f), new Vector2(.5f, 8.5f), new Vector2(-.5f, 8.5f) };
            var source = fixture.GetComponentInChildren<CarryableBlock>();
            gravity.transform.position = new Vector3(0, 8, PlaneZ);
            gravity.GetComponent<Rigidbody>().position = gravity.transform.position;
            gravity.Platform.Configure(hull, PlaneZ, 1, true);
            gravity.Initialize(session.projection, source, LifeAge.Student, hull, PlaneZ);
            gravity.Tick(.02f);
            Assert.That(gravity.transform.position.y, Is.InRange(7.98f, 8f));
            Assert.IsFalse(gravity.IsSettled);
            yield return null;
        }
    }
}
