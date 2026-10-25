using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class BalancePlatformPlayTests
    {
        private GameSession session;
        private GameObject fixture;
        private BalancePlatform balance;
        private const float PlaneZ = 80f;
        private const float Step = .02f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = false;
            session.side.enabled = false;
            session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            fixture = new GameObject("BalancePlatform_TestFixture");
            var left = Box("LeftPan", new Vector3(-2, 1, PlaneZ), new Vector3(2, .2f, 2));
            var right = Box("RightPan", new Vector3(2, 1, PlaneZ), new Vector3(2, .2f, 2));
            balance = fixture.AddComponent<BalancePlatform>();
            balance.session = session;
            balance.leftPan = left.transform;
            balance.rightPan = right.transform;
            balance.leftSurface = left.GetComponent<Collider>();
            balance.rightSurface = right.GetComponent<Collider>();
            balance.maximumTravel = .8f;
            balance.travelSpeed = .5f;
            balance.enabled = false;
            Physics.SyncTransforms();
            session.side.Teleport(new Vector3(10, 4, PlaneZ));
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (session != null && session.studentConsole != null) session.studentConsole.ForceExit();
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }

        private GameObject Box(string name, Vector3 position, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(fixture.transform);
            go.transform.position = position;
            go.transform.localScale = size;
            go.GetComponent<Collider>().sharedMaterial = session.side.GetComponent<CharacterController>().sharedMaterial;
            return go;
        }

        private StudentWeight WeightOn(Collider pan, float mass)
        {
            var go = Box("DesignatedWeight", new Vector3(pan.bounds.center.x, pan.bounds.max.y + .3f, PlaneZ), new Vector3(.4f, .6f, .4f));
            var weight = go.AddComponent<StudentWeight>();
            weight.mass = mass;
            // A fixed supported fixture isolates the balance from the separate projected-gravity system.
            go.transform.SetParent(pan.transform, true);
            Physics.SyncTransforms();
            return weight;
        }

        private void SettleAt(Vector3 position)
        {
            session.side.Teleport(position);
            for (int i = 0; i < 120 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded);
        }

        [UnityTest] public IEnumerator MetadataWeightsLowerTheHeavierPanAndRespectTravelLimits()
        {
            var left = WeightOn(balance.leftSurface, 3f);
            var right = WeightOn(balance.rightSurface, 1f);
            Assert.IsNull(left.body, "Projected weights must work without a Rigidbody.");
            balance.weights = new[] { left, right };
            for (int i = 0; i < 200; i++) balance.Tick(Step);
            Assert.AreEqual(3, balance.LeftMass, .001f);
            Assert.AreEqual(1, balance.RightMass, .001f);
            Assert.AreEqual(balance.maximumTravel, balance.Offset, .001f);
            Assert.AreEqual(1 - balance.maximumTravel, balance.leftPan.position.y, .001f);
            Assert.AreEqual(1 + balance.maximumTravel, balance.rightPan.position.y, .001f);

            left.mass = 1;
            for (int i = 0; i < 200; i++) balance.Tick(Step);
            Assert.AreEqual(0, balance.Offset, .001f, "Equal mass must return to the captured rest pose.");
            right.mass = 4;
            for (int i = 0; i < 200; i++) balance.Tick(Step);
            Assert.AreEqual(-balance.maximumTravel, balance.Offset, .001f);
            yield return null;
        }

        [UnityTest] public IEnumerator HeldDisabledAndOrdinaryPhysicsObjectsDoNotCountAsWeights()
        {
            var weight = WeightOn(balance.leftSurface, 2);
            var ordinary = Box("OrdinaryRigidbody", new Vector3(2, 1.4f, PlaneZ), new Vector3(.4f, .6f, .4f));
            var body = ordinary.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.mass = 100;
            Physics.SyncTransforms();
            weight.SetHeld(true);
            balance.Tick(.5f);
            Assert.AreEqual(0, balance.LeftMass);
            Assert.AreEqual(0, balance.RightMass, "Only StudentWeight metadata participates; a Rigidbody alone is not a designated weight.");
            Assert.AreEqual(0, balance.Offset);
            weight.SetHeld(false);
            weight.WeightColliders[0].enabled = false;
            balance.Tick(.5f);
            Assert.AreEqual(0, balance.LeftMass);
            weight.WeightColliders[0].enabled = true;
            weight.transform.position += Vector3.up;
            Physics.SyncTransforms();
            balance.Tick(.5f);
            Assert.AreEqual(0, balance.LeftMass, "A weight merely above a pan must not load it.");
            yield return null;
        }

        [UnityTest] public IEnumerator PlayerRidesThePanButJumpAndLiftKeepAirborneState()
        {
            SettleAt(new Vector3(2, balance.rightSurface.bounds.max.y + .06f, PlaneZ));
            Assert.AreSame(balance.rightSurface, session.side.SupportCollider);
            float start = session.side.transform.position.y;
            balance.Tick(Step);
            Assert.AreEqual(balance.playerMass, balance.RightMass, .001f, "Grounded Jay loads the pan without requiring weight metadata.");
            balance.weights = new[] { WeightOn(balance.leftSurface, balance.playerMass + 1f) };
            for (int i = 0; i < 50; i++)
            {
                balance.Tick(Step);
                session.side.Tick(0, false, Step);
            }
            Assert.AreEqual(start + balance.Offset, session.side.transform.position.y, .06f);
            Assert.IsTrue(session.side.Grounded);
            Assert.IsTrue(session.side.TryJump());
            Assert.IsNull(session.side.SupportCollider, "Jumping immediately detaches the carrier.");
            for (int i = 0; i < 4; i++)
            {
                balance.Tick(Step);
                session.side.Tick(0, false, Step);
            }
            Assert.AreEqual(1, session.side.Air.JumpsUsed);
            session.side.ApplyExternalDisplacement(new Vector3(.1f, .1f, 10));
            Assert.AreEqual(PlaneZ, session.side.transform.position.z, .001f);
            Assert.AreEqual(1, session.side.Air.JumpsUsed);
            session.side.ApplyUpdraft(9f);
            Assert.GreaterOrEqual(session.side.VerticalSpeed, 9f);
            Assert.IsFalse(session.side.Grounded);
            Assert.AreEqual(1, session.side.Air.JumpsUsed, "External lift cannot replenish the second jump.");
            Assert.IsTrue(session.side.TryJump());
            Assert.AreEqual(2, session.side.Air.JumpsUsed);
            Assert.IsFalse(session.side.TryJump());
            yield return null;
        }

        [UnityTest] public IEnumerator RoomPauseAndConsoleFreezeTheBalanceWithoutResettingIt()
        {
            balance.weights = new[] { WeightOn(balance.leftSurface, 2) };
            balance.Tick(.4f);
            float offset = balance.Offset;
            Assert.Greater(offset, 0);
            session.State.Mode = WorldMode.Room;
            balance.Tick(1);
            Assert.AreEqual(offset, balance.Offset);
            session.State.Mode = WorldMode.Side;
            var menu = typeof(GameSession).GetProperty(nameof(GameSession.MenuOpen));
            menu.SetValue(session, true);
            balance.Tick(1);
            Assert.AreEqual(offset, balance.Offset);
            menu.SetValue(session, false);

            var console = session.studentConsole;
            Assert.IsNotNull(console);
            var zone = console.zones[0];
            SettleAt(zone.transform.position + Vector3.up * .06f);
            session.State.Acquire("game_console");
            Assert.IsTrue(console.TryBegin(zone));
            balance.Tick(1);
            Assert.AreEqual(offset, balance.Offset);
            console.ForceExit();
            yield return null;
            balance.Tick(.4f);
            Assert.Greater(balance.Offset, offset, "Exiting resumes the same balance state.");
        }

        [UnityTest] public IEnumerator PlayerLoadsEitherPanAndUnloadsOnJumpOrSideContact()
        {
            SettleAt(new Vector3(-2, balance.leftSurface.bounds.max.y + .06f, PlaneZ));
            float start = session.side.transform.position.y;
            balance.Tick(Step);
            Assert.AreEqual(balance.playerMass, balance.LeftMass, .001f);
            Assert.AreEqual(0, balance.RightMass);
            session.side.Tick(0, false, Step);
            Assert.Less(session.side.transform.position.y, start);
            Assert.IsTrue(session.side.TryJump());
            balance.Tick(Step);
            Assert.AreEqual(0, balance.LeftMass, "Jumping detaches the player's load immediately.");

            SettleAt(new Vector3(2, balance.rightSurface.bounds.max.y + .06f, PlaneZ));
            balance.Tick(Step);
            Assert.AreEqual(0, balance.LeftMass);
            Assert.AreEqual(balance.playerMass, balance.RightMass, .001f);
            var floor = Box("BesidePanFloor", new Vector3(-3.5f, .1f, PlaneZ), new Vector3(1, .2f, 2));
            SettleAt(new Vector3(-3.25f, .26f, PlaneZ));
            Assert.AreEqual(floor.GetComponent<Collider>(), session.side.SupportCollider);
            balance.Tick(Step);
            Assert.AreEqual(0, balance.LeftMass, "Standing beside the pan and brushing its side is not standing on it.");
            Assert.AreEqual(0, balance.RightMass);
            yield return null;
        }

        [UnityTest] public IEnumerator PlayerAndWeightOnSamePanAddAndEqualCombinedMassStaysLevel()
        {
            var left = WeightOn(balance.leftSurface, 2);
            var right = WeightOn(balance.rightSurface, 3);
            balance.weights = new[] { left, right, left };
            SettleAt(new Vector3(-2.65f, balance.leftSurface.bounds.max.y + .06f, PlaneZ));
            balance.Tick(Step);
            Assert.AreEqual(3, balance.LeftMass, .001f, "Player 1 plus weight 2, with duplicate references counted once.");
            Assert.AreEqual(3, balance.RightMass, .001f);
            Assert.AreEqual(0, balance.Offset, .001f);
            SettleAt(new Vector3(2.65f, balance.rightSurface.bounds.max.y + .06f, PlaneZ));
            balance.Tick(Step);
            Assert.AreEqual(2, balance.LeftMass, .001f);
            Assert.AreEqual(4, balance.RightMass, .001f);
            Assert.Less(balance.Offset, 0);
            yield return null;
        }

        [UnityTest] public IEnumerator PlayerLoadTravelsThroughAWeightStackAndHeldBaseBreaksTheChain()
        {
            var bottom = WeightOn(balance.leftSurface, 2);
            var topObject = Box("StackedWeight", new Vector3(-2, bottom.WeightColliders[0].bounds.max.y + .3f, PlaneZ),
                new Vector3(.4f, .6f, .4f));
            var top = topObject.AddComponent<StudentWeight>(); top.mass = 2;
            top.transform.SetParent(bottom.transform, true);
            balance.weights = new[] { bottom, top };
            Physics.SyncTransforms();
            SettleAt(new Vector3(-2, top.WeightColliders[0].bounds.max.y + .06f, PlaneZ));
            Assert.AreEqual(top.WeightColliders[0], session.side.SupportCollider);
            float start = session.side.transform.position.y;
            for (int i = 0; i < 30; i++)
            {
                balance.Tick(Step);
                Assert.AreEqual(5, balance.LeftMass, .001f);
                session.side.Tick(0, false, Step);
            }
            Assert.AreEqual(start - balance.Offset, session.side.transform.position.y, .06f);
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
            Assert.IsTrue(session.side.TryJump());
            balance.Tick(Step);
            Assert.AreEqual(4, balance.LeftMass, .001f);
            bottom.SetHeld(true);
            balance.Tick(Step);
            Assert.AreEqual(0, balance.LeftMass, "The top weight has no valid supporting chain when its base is held.");
            yield return null;
        }

        [UnityTest] public IEnumerator OptionalProportionalTravelRespondsToMassDifferenceWithinItsLimit()
        {
            balance.proportionalTravel = true;
            balance.massForMaximumTravel = 4;
            var weight = WeightOn(balance.leftSurface, 1);
            balance.weights = new[] { weight };
            for (int i = 0; i < 200; i++) balance.Tick(Step);
            Assert.AreEqual(balance.maximumTravel * .25f, balance.Offset, .001f);
            weight.mass = 4;
            for (int i = 0; i < 200; i++) balance.Tick(Step);
            Assert.AreEqual(balance.maximumTravel, balance.Offset, .001f);
            yield return null;
        }

        [UnityTest] public IEnumerator FallingProjectionOnlyLoadsAfterLandingAndThenCarriesThePlayersMass()
        {
            session.projection.enabled = false;
            session.projection.confirmedPlatformsUseGravity = true;
            session.projection.gravityOnlyInSide = true;
            var sourceObject = Box("ProjectionSource", new Vector3(-2, 8, PlaneZ + 20), Vector3.one);
            var source = sourceObject.AddComponent<CarryableBlock>();
            source.blockId = "balance_player_projection";
            var prop = source.GetComponent<LabInteractable>();
            prop.session = session; prop.kind = InteractionKind.Move;
            source.StoreInMirror(session.projection.mirrorSurface);
            var projectedObject = new GameObject("BalancePlayerProjection", typeof(ProjectedPlatform));
            projectedObject.transform.SetParent(fixture.transform);
            projectedObject.transform.position = new Vector3(-2, 4, PlaneZ);
            var hull = new[] { new Vector2(-2.5f, 3.7f), new Vector2(-1.5f, 3.7f),
                new Vector2(-1.5f, 4.3f), new Vector2(-2.5f, 4.3f) };
            var platform = projectedObject.GetComponent<ProjectedPlatform>();
            platform.Configure(hull, PlaneZ, 1, true);
            var gravity = projectedObject.AddComponent<ProjectedBlockGravity>();
            gravity.Initialize(session.projection, source, LifeAge.Student, hull, PlaneZ);
            var weight = projectedObject.AddComponent<StudentWeight>(); weight.mass = 2;
            balance.weights = new[] { weight };
            balance.Tick(Step);
            Assert.AreEqual(0, balance.LeftMass, "An airborne projection above a pan carries no load.");
            for (int i = 0; i < 150 && !gravity.IsSettled; i++) gravity.Tick(Step);
            Assert.IsTrue(gravity.IsSettled);
            SettleAt(new Vector3(-2, platform.solid.bounds.max.y + .06f, PlaneZ));
            Assert.AreEqual(platform.solid, session.side.SupportCollider);
            for (int i = 0; i < 25; i++)
            {
                balance.Tick(Step);
                Assert.AreEqual(3, balance.LeftMass, .001f);
                session.side.Tick(0, false, Step);
                gravity.Tick(Step);
            }
            Assert.IsTrue(session.side.Grounded);
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
            Assert.IsTrue(session.side.TryJump());
            balance.Tick(Step);
            Assert.AreEqual(2, balance.LeftMass, .001f);
            yield return null;
        }

        [UnityTest] public IEnumerator RisingPanStopsBothSidesBeforeItsDirectRiderIsPressedIntoCeiling()
        {
            SettleAt(new Vector3(2, balance.rightSurface.bounds.max.y + .06f, PlaneZ));
            var actor = session.side.GetComponent<CharacterController>();
            float initialHead = actor.bounds.max.y;
            float ceilingBottom = initialHead + .12f;
            var ceiling = Box("PassengerCeiling", new Vector3(2, ceilingBottom + .1f, PlaneZ),
                new Vector3(2, .2f, 2)).GetComponent<Collider>();
            balance.weights = new[] { WeightOn(balance.leftSurface, balance.playerMass + 1f) };
            Vector3 initialLeft = balance.leftPan.position, initialRight = balance.rightPan.position;
            for (int i = 0; i < 120; i++)
            {
                balance.Tick(Step);
                session.side.Tick(0, false, Step);
                Physics.SyncTransforms();
                Assert.LessOrEqual(actor.bounds.max.y, ceiling.bounds.min.y + .003f,
                    "The carrier must stop before pushing its passenger into the ceiling.");
                Assert.LessOrEqual(balance.rightSurface.bounds.max.y, session.side.transform.position.y + .035f,
                    "The platform may not keep rising into the blocked passenger.");
                Assert.IsTrue(session.side.Grounded);
                Assert.AreEqual(balance.rightSurface, session.side.SupportCollider);
            }
            Assert.That(balance.Offset, Is.InRange(.04f, .13f));
            Assert.Less(balance.Offset, balance.maximumTravel);
            Assert.AreEqual(initialLeft.y - balance.Offset, balance.leftPan.position.y, .001f);
            Assert.AreEqual(initialRight.y + balance.Offset, balance.rightPan.position.y, .001f);
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
            ceiling.enabled = false;
            for (int i = 0; i < 120; i++)
            {
                balance.Tick(Step);
                session.side.Tick(0, false, Step);
            }
            Assert.AreEqual(balance.maximumTravel, balance.Offset, .001f,
                "Removing the obstruction resumes the same load-driven motion.");
            yield return null;
        }
    }
}

