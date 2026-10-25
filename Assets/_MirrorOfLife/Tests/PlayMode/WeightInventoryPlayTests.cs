using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class WeightInventoryPlayTests
    {
        private GameSession session;
        private WeightInventoryController owner;
        private GameObject fixture;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] requestedKeys = new Key[0];
        private ushort mouseButtons;
        private int inputFrames;
        private const float PlaneZ = 120f;
        private const float Step = .02f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            session.room.enabled = false; session.side.enabled = false;
            session.checkpoints.interactor.enabled = false; session.sideInteractor.enabled = false;
            session.transition.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            fixture = new GameObject("WeightInventory_TestFixture");
            Cube("Floor", new Vector3(10, -.5f, PlaneZ), new Vector3(80, 1, 6));
            var template = new GameObject("Weight_Template");
            template.transform.SetParent(fixture.transform); template.SetActive(false);
            var solid = template.AddComponent<BoxCollider>(); solid.size = new Vector3(.96f, .52f, 1.12f);
            var metadata = template.AddComponent<StudentWeight>(); metadata.mass = 2;
            var prefab = template.AddComponent<PortableWeight>();
            prefab.solid = solid; prefab.weight = metadata; prefab.size = solid.size;
            owner = session.GetComponent<WeightInventoryController>();
            if (owner == null) owner = session.gameObject.AddComponent<WeightInventoryController>();
            owner.session = session; owner.weightPrefab = prefab; session.weights = owner;
            owner.itemIds = new[] { "student_weight_1", "student_weight_2", "student_weight_3" };
            StandAt(0);
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            requestedKeys = new Key[0]; mouseButtons = 0; inputFrames = 0;
            InputSystem.onBeforeUpdate += PushInput; InputSystem.onAfterUpdate += SelectInput;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput; InputSystem.onAfterUpdate -= SelectInput;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (session != null && session.studentConsole != null) session.studentConsole.ForceExit();
            if (owner != null) Object.Destroy(owner);
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }
        private GameObject Cube(string name, Vector3 position, Vector3 size)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.name = name;
            cube.transform.SetParent(fixture.transform); cube.transform.position = position; cube.transform.localScale = size;
            Physics.SyncTransforms(); return cube;
        }
        private void StandAt(float x)
        {
            session.side.Teleport(new Vector3(x, .06f, PlaneZ)); Physics.SyncTransforms();
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded);
        }
        private void PushInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(requestedKeys));
            if (mouse != null) InputSystem.QueueStateEvent(mouse, new MouseState { buttons = mouseButtons });
        }
        private void SelectInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) keyboard.MakeCurrent(); if (mouse != null) mouse.MakeCurrent(); inputFrames++;
        }
        private IEnumerator InputFrames(int count)
        {
            int target = inputFrames + count; float deadline = Time.realtimeSinceStartup + 5;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "The real player input update must advance.");
        }
        private IEnumerator Press(params Key[] keys)
        {
            requestedKeys = keys; yield return InputFrames(3);
            foreach (var key in keys) Assert.IsTrue(keyboard[key].isPressed, key + " must reach the test keyboard.");
            requestedKeys = new Key[0]; yield return InputFrames(2);
        }
        private PortableWeight TakeOne()
        {
            Assert.IsTrue(owner.TryDeploy()); Assert.IsTrue(owner.IsHolding);
            Assert.IsNotNull(owner.HeldWeight); return owner.HeldWeight;
        }
        private void MoveHeld(Vector2 target)
        {
            for (int i = 0; i < 400; i++)
            {
                Vector2 delta = target - (Vector2)owner.HeldWeight.transform.position;
                if (delta.sqrMagnitude < .000001f) break;
                Assert.IsTrue(owner.TryMoveHeld(Vector2.ClampMagnitude(delta, .04f)));
            }
            Assert.Less(Vector2.Distance(target, owner.HeldWeight.transform.position), .003f);
        }

        [UnityTest] public IEnumerator RoomAcquisitionGivesThreeFiniteReusableInventoryItems()
        {
            Assert.IsFalse(owner.TryDeploy()); Assert.AreEqual(0, owner.AvailableCount);
            session.CompleteTransition(WorldMode.Room);
            foreach (string id in owner.itemIds)
            {
                var go = Cube(id, new Vector3(-4, 1, -3), Vector3.one * .2f);
                var pickup = go.AddComponent<LabInteractable>();
                pickup.session = session; pickup.kind = InteractionKind.Acquire; pickup.itemId = id; pickup.ageMask = 2;
                pickup.visual = go.GetComponent<Renderer>();
                yield return null; // Start subscribes Refresh before real inventory change notifications.
                Assert.IsTrue(pickup.Interact(session.checkpoints.interactor));
                Assert.IsTrue(pickup.Interact(session.checkpoints.interactor));
                Assert.AreEqual(1, session.State.OwnedItems.Count(value => value == id), "Duplicate pickup cannot add another copy.");
                Assert.IsFalse(session.checkpoints.interactor.IsHolding, "Inventory weights do not enter the room projection carry state.");
                Assert.IsFalse(go.GetComponent<Collider>().enabled);
            }
            Assert.AreEqual(3, owner.AvailableCount); Assert.IsFalse(owner.TryDeploy(), "B is a 2D operation.");
            session.CompleteTransition(WorldMode.Side);
            PortableWeight last = null;
            for (int i = 0; i < 3; i++)
            {
                StandAt(i * 8); last = TakeOne();
                Assert.IsTrue(owner.TryPlace()); owner.Tick(2);
            }
            Assert.AreEqual(0, owner.AvailableCount); Assert.AreEqual(3, owner.DeployedCount);
            Assert.AreEqual(3, owner.DeployedWeights.Select(value => value.ItemId).Distinct().Count());
            Assert.IsFalse(owner.TryDeploy(), "Exhausting three acquired weights must not mint a fourth.");
            StandAt(last.transform.position.x - 1.3f);
            Assert.IsTrue(owner.TryRecall(last)); Assert.AreEqual(1, owner.AvailableCount); Assert.AreEqual(2, owner.DeployedCount);
            Assert.IsFalse(owner.TryRecall(last)); Assert.AreEqual(1, owner.AvailableCount);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(last.ItemId), "Deploying and recalling never consume ownership.");
            Assert.IsTrue(owner.TryDeploy()); Assert.AreEqual(last.ItemId, owner.HeldWeight.ItemId);
            owner.CancelHolding(); Assert.AreEqual(1, owner.AvailableCount);
            Assert.IsTrue(session.Advance(LifeAge.Student, "weight-age-test"));
            Assert.IsFalse(owner.TryDeploy(), "Student weight controls stop at the adult handoff.");
            yield return null;
        }

        [UnityTest] public IEnumerator RealBWasdQeAndMouseControlOnlyTheHeldWeight()
        {
            session.State.Acquire(owner.itemIds[0]); session.side.enabled = true;
            var zone = session.studentConsole.zones[0]; zone.transform.position = session.side.transform.position;
            session.State.Acquire("game_console"); Physics.SyncTransforms();
            Assert.IsTrue(zone.Contains(session.side.transform.position));
            Vector3 actorStart = session.side.transform.position;
            yield return Press(Key.B);
            var held = owner.HeldWeight; Assert.IsNotNull(held); Assert.IsTrue(held.IsHeld);
            var actorBounds = session.side.GetComponent<CharacterController>().bounds;
            Assert.AreEqual(actorStart.x, held.transform.position.x, .001f, "B starts above Jay, regardless of facing.");
            Assert.Greater(held.solid.bounds.min.y, actorBounds.max.y);
            Assert.IsTrue(held.solid.isTrigger, "The held preview must not physically push or support anything.");
            Assert.IsFalse(session.SideInputActive); Assert.IsTrue(session.SideRunning);
            Vector3 before = held.transform.position;
            yield return Press(Key.W); Assert.Greater(held.transform.position.y, before.y + .001f);
            before = held.transform.position;
            yield return Press(Key.A); Assert.Less(held.transform.position.x, before.x - .001f);
            before = held.transform.position;
            yield return Press(Key.D); Assert.Greater(held.transform.position.x, before.x + .001f);
            // Leave enough ground clearance for both continuous rotation directions.
            Assert.IsTrue(owner.TryMoveHeld(Vector2.up));
            before = held.transform.position;
            yield return Press(Key.S); Assert.Less(held.transform.position.y, before.y - .001f);
            Quaternion initial = held.transform.rotation;
            yield return Press(Key.Q); Assert.Greater(Quaternion.Angle(initial, held.transform.rotation), .1f);
            Quaternion turned = held.transform.rotation;
            yield return Press(Key.E); Assert.Greater(Quaternion.Angle(turned, held.transform.rotation), .1f);
            Assert.IsTrue(owner.IsHolding, "E rotates while adjusting; it must not recall the held weight.");
            Assert.AreEqual(1, owner.DeployedCount);
            yield return Press(Key.Space, Key.F);
            Assert.IsFalse(session.studentConsole.IsActive); Assert.AreEqual(0, session.side.Air.JumpsUsed);
            Assert.AreEqual(actorStart.x, session.side.transform.position.x, .003f);
            Assert.AreEqual(actorStart.y, session.side.transform.position.y, .05f);
            Assert.AreEqual(PlaneZ, held.transform.position.z, .001f);
            float releaseY = held.transform.position.y;
            mouseButtons = 1; yield return InputFrames(2);
            Assert.IsTrue(mouse.leftButton.isPressed);
            mouseButtons = 0; yield return InputFrames(2);
            Assert.IsFalse(owner.IsHolding); Assert.IsFalse(held.IsHeld); Assert.IsTrue(session.SideInputActive);
            Assert.Less(held.transform.position.y, releaseY, "Confirming through the mouse starts falling.");
        }

        [UnityTest] public IEnumerator UnconfirmedWeightFloatsAndConfirmationStartsNormalGravity()
        {
            session.State.Acquire(owner.itemIds[0]); var value = TakeOne();
            Assert.IsTrue(owner.TryMoveHeld(Vector2.up * 3));
            Assert.IsTrue(owner.TryMoveHeld(Vector2.right * 1.5f));
            Vector3 suspended = value.transform.position;
            owner.Tick(2);
            Assert.Less(Vector3.Distance(suspended, value.transform.position), .001f);
            Assert.IsFalse(value.weight.ContributesWeight, "Held preview cannot load a pressure plate or balance.");
            Assert.IsTrue(owner.TryPlace()); Assert.IsTrue(value.weight.ContributesWeight);
            Assert.IsFalse(value.solid.isTrigger, "Confirmed weight must restore its physical platform.");
            owner.Tick(.04f);
            Assert.Less(value.transform.position.y, suspended.y);
            Assert.Greater(value.solid.bounds.min.y, 1, "Confirmation begins falling instead of hard-dropping to the floor.");
            owner.Tick(3);
            Assert.IsTrue(value.IsSettled); Assert.That(value.solid.bounds.min.y, Is.InRange(-.01f, .1f));
            Assert.AreEqual(PlaneZ, value.transform.position.z, .001f);
            yield return null;
        }

        [UnityTest] public IEnumerator ThinWallsPlayerLayerTwoAndHoldRadiusConstrainManipulation()
        {
            session.State.Acquire(owner.itemIds[0]); session.side.gameObject.layer = 2;
            var actor = session.side.GetComponent<CharacterController>();
            Vector3 spawn = actor.bounds.center + Vector3.up * owner.deployDistance;
            var wall = Cube("DeploymentCeiling", new Vector3(0, spawn.y - .5f, PlaneZ), new Vector3(3, .04f, 4));
            Assert.IsFalse(owner.TryDeploy(), "A clear destination above a thin ceiling is still unreachable.");
            Assert.AreEqual(1, owner.AvailableCount); Assert.AreEqual(0, owner.DeployedCount);
            wall.SetActive(false); Physics.SyncTransforms(); var value = TakeOne();
            Vector3 start = value.transform.position;
            Assert.IsFalse(owner.TryMoveHeld(Vector2.down * 3), "Layer 2 Jay must still block movement through his capsule.");
            Assert.Less(Vector3.Distance(start, value.transform.position), .001f);
            // Test the wall sweep at head height, independently from overhead take-out.
            wall.transform.position = new Vector3(1.5f, 2, PlaneZ); wall.transform.localScale = new Vector3(.04f, 6, 4);
            wall.SetActive(true); Physics.SyncTransforms();
            Assert.IsFalse(owner.TryMoveHeld(new Vector2(3, 0)), "The swept path must block an intervening wall.");
            Assert.Less(Vector3.Distance(start, value.transform.position), .001f);
            wall.SetActive(false); Physics.SyncTransforms();
            MoveHeld(new Vector2(2f, start.y));
            MoveHeld(new Vector2(2f, value.solid.bounds.extents.y + owner.deployClearance));
            Assert.IsFalse(owner.TryRotateHeld(90), "Rotation near the floor cannot bury the long side in terrain.");
            Assert.IsTrue(owner.TryMoveHeld(new Vector2(30, 30)));
            Vector3 anchor = actor.bounds.center;
            Assert.LessOrEqual(Vector3.Distance(anchor, value.transform.position), owner.maxHoldDistance + .003f);
            Assert.AreEqual(PlaneZ, value.transform.position.z, .001f);
            Assert.IsFalse(owner.TryMoveHeld(new Vector2(float.NaN, 0)));
            Assert.IsFalse(owner.TryRotateHeld(float.PositiveInfinity));
            yield return null;
        }


        [UnityTest] public IEnumerator HeldMovementAndRotationCannotPushTheLivePlayer()
        {
            session.State.Acquire(owner.itemIds[0]); session.side.gameObject.layer = 2;
            session.side.enabled = true;
            yield return Press(Key.B);
            var value = owner.HeldWeight;
            Assert.IsTrue(value.solid.isTrigger);
            Vector3 playerStart = session.side.transform.position;
            // Repeated small steps exercise the old sub-millimetre contact/depenetration path.
            for (int i = 0; i < 250; i++)
                if (!owner.TryMoveHeld(Vector2.down * .01f)) break;
            requestedKeys = new[] { Key.S, Key.E };
            yield return InputFrames(25);
            requestedKeys = new Key[0];
            yield return InputFrames(2);
            Assert.Less(Vector3.Distance(playerStart, session.side.transform.position), .005f);
            MoveHeld(new Vector2(value.transform.position.x, playerStart.y + 3f));
            MoveHeld(new Vector2(playerStart.x + 1.5f, playerStart.y + 3f));
            MoveHeld(new Vector2(playerStart.x + 1.5f, playerStart.y + .8f));
            for (int i = 0; i < 160; i++)
                if (!owner.TryMoveHeld(Vector2.left * .01f)) break;
            requestedKeys = new[] { Key.A, Key.Q };
            yield return InputFrames(25);
            requestedKeys = new Key[0];
            yield return InputFrames(2);
            Assert.IsTrue(owner.IsHolding);
            Assert.Less(Vector3.Distance(playerStart, session.side.transform.position), .005f,
                "Moving/rotating the preview against Jay must not push or lift him.");
            Assert.AreNotSame(value.solid, session.side.SupportCollider);
        }


        [UnityTest] public IEnumerator ConfirmationRejectsSubProbePlayerOverlapAndRestoresSolidOnlyWhenClear()
        {
            session.State.Acquire(owner.itemIds[0]);
            var value = TakeOne();
            var actor = session.side.GetComponent<CharacterController>();
            Vector3 candidate = actor.bounds.center;
            candidate.z = PlaneZ;
            Vector3 half = value.solid.bounds.extents;
            // Find the controller's queried boundary, including its native capsule skin.
            float occupied = candidate.x, clear = candidate.x + 2;
            for (int i = 0; i < 20; i++)
            {
                candidate.x = (occupied + clear) * .5f;
                if (Physics.OverlapBox(candidate, half, Quaternion.identity, 1 << actor.gameObject.layer,
                    QueryTriggerInteraction.Ignore).Contains(actor)) occupied = candidate.x;
                else clear = candidate.x;
            }
            candidate.x = occupied - .001f;
            Assert.That(Physics.OverlapBox(candidate, half, Quaternion.identity, 1 << actor.gameObject.layer,
                QueryTriggerInteraction.Ignore), Does.Contain(actor));
            Assert.IsFalse(Physics.OverlapBox(candidate, half - Vector3.one * .003f, Quaternion.identity,
                1 << actor.gameObject.layer, QueryTriggerInteraction.Ignore).Contains(actor));
            Assert.IsFalse(owner.CanOccupyPose(candidate, Quaternion.identity),
                "A penetration smaller than the terrain probe tolerance must still block confirmation.");
            // A moving character/platform may enter a suspended preview between input frames.
            value.body.position = candidate; value.transform.position = candidate; Physics.SyncTransforms();
            Assert.IsFalse(owner.TryPlace());
            Assert.IsTrue(value.IsHeld); Assert.IsTrue(value.solid.isTrigger);
            session.side.enabled = true;
            Vector3 before = session.side.transform.position;
            yield return InputFrames(5);
            Assert.Less(Vector3.Distance(before, session.side.transform.position), .005f);
            Assert.IsTrue(owner.TryMoveHeld(Vector2.right * .25f));
            Assert.IsTrue(owner.TryPlace()); Assert.IsFalse(value.solid.isTrigger);
            yield return InputFrames(12);
            Assert.IsFalse(Physics.OverlapBox(value.transform.position, half, value.transform.rotation,
                1 << actor.gameObject.layer, QueryTriggerInteraction.Ignore).Contains(actor));
            Assert.Less(Vector3.Distance(before, session.side.transform.position), .005f,
                "Restoring a confirmed solid must not depenetrate or push the player.");
        }

        [UnityTest] public IEnumerator HeldPreviewCannotCarryAWeightStackOrItsPlayer()
        {
            session.State.Acquire(owner.itemIds[0]); session.State.Acquire(owner.itemIds[1]);
            var falling = TakeOne();
            MoveHeld(new Vector2(2, 4));
            Assert.IsTrue(owner.TryPlace());
            var preview = TakeOne();
            MoveHeld(new Vector2(2, 2.5f));
            Assert.IsTrue(preview.solid.isTrigger);
            owner.Tick(1);
            Assert.IsTrue(falling.IsSettled);
            Assert.AreNotSame(preview.solid, falling.SupportCollider);
            Assert.Less(falling.solid.bounds.max.y, preview.solid.bounds.min.y);
            // Jay falls through a preview onto the real weight below it.
            session.side.Teleport(new Vector3(2, preview.solid.bounds.max.y + .06f, PlaneZ));
            for (int i = 0; i < 100; i++)
            {
                session.side.Tick(0, false, Step);
                Assert.AreNotSame(preview.solid, session.side.SupportCollider);
            }
            Assert.IsTrue(session.side.Grounded);
            Assert.AreSame(falling.solid, session.side.SupportCollider);
            Vector3 before = session.side.transform.position;
            Assert.IsTrue(owner.TryMoveHeld(Vector2.right));
            owner.Tick(Step); session.side.Tick(0, false, Step);
            Assert.Less(Vector3.Distance(before, session.side.transform.position), .005f,
                "A preview must not transmit its movement through another weight to Jay.");
            yield return null;
        }

        [UnityTest] public IEnumerator ERecallsOnlyANearbyUnobstructedPlacedWeightOnce()
        {
            session.State.Acquire(owner.itemIds[0]); var value = TakeOne();
            Assert.IsTrue(owner.TryPlace()); owner.Tick(2);
            StandAt(10); Assert.IsFalse(owner.TryRecall(value));
            StandAt(value.transform.position.x - 1.3f);
            var wall = Cube("RecallWall", new Vector3(value.transform.position.x - .9f, 1.5f, PlaneZ), new Vector3(.04f, 3, 3));
            session.sideInteractor.enabled = true;
            yield return Press(Key.E);
            Assert.AreEqual(1, owner.DeployedCount); Assert.AreEqual(0, owner.AvailableCount);
            wall.SetActive(false); Physics.SyncTransforms();
            var probeObject = new GameObject("NextNearestInteraction"); probeObject.transform.SetParent(fixture.transform);
            probeObject.transform.position = session.side.GetComponent<CharacterController>().bounds.center + Vector3.left * 1.8f;
            var probe = probeObject.AddComponent<WeightRecallInteractionProbe>();
            probe.session = session; probe.ageMask = 2; probe.interactionRadius = 3;
            session.sideInteractor.RefreshTargets();
            Assert.AreSame(value, session.sideInteractor.RefreshTarget(), "Spawned weights must register with the scene interactor.");
            yield return Press(Key.E);
            Assert.AreEqual(0, owner.DeployedCount); Assert.AreEqual(1, owner.AvailableCount);
            Assert.AreEqual(0, probe.interactions, "The E that recalls a weight must not activate the next-nearest target in the same frame.");
            yield return Press(Key.E); Assert.AreEqual(1, owner.AvailableCount); Assert.AreEqual(1, probe.interactions);
        }

        [UnityTest] public IEnumerator MenuAndConsoleFreezePlacedWeightThenResumeTheSameInstance()
        {
            session.State.Acquire(owner.itemIds[0]); var value = TakeOne();
            Assert.IsTrue(owner.TryMoveHeld(Vector2.up * 3)); Assert.IsTrue(owner.TryPlace()); owner.Tick(.04f);
            var menu = typeof(GameSession).GetProperty(nameof(GameSession.MenuOpen));
            menu.SetValue(session, true); Vector3 paused = value.transform.position;
            owner.Tick(1); Assert.Less(Vector3.Distance(paused, value.transform.position), .001f);
            Assert.IsFalse(owner.TryDeploy()); Assert.IsFalse(owner.TryRecall(value));
            // Room ejection is covered by M2WeightRoomReturnPlayTests; menu and console still only pause.
            yield return null;
            Assert.Less(Vector3.Distance(paused, value.transform.position), .001f);
            Assert.IsFalse(owner.BlocksPlayerInput);
            menu.SetValue(session, false);
            session.State.Acquire("game_console"); var zone = session.studentConsole.zones[0];
            session.side.Teleport(zone.transform.position + Vector3.up * .06f);
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.studentConsole.TryBegin(zone)); owner.Tick(1);
            Assert.Less(Vector3.Distance(paused, value.transform.position), .001f);
            session.studentConsole.ForceExit(); yield return null;
            owner.Tick(.1f); Assert.Less(value.transform.position.y, paused.y);
            Assert.AreSame(value, owner.GetWeight(value.ItemId));
        }

        [UnityTest] public IEnumerator BRoomAndRespawnCancelOnlyUnconfirmedInventoryWeight()
        {
            session.State.Acquire(owner.itemIds[0]); session.State.Acquire(owner.itemIds[1]);
            yield return Press(Key.B); Assert.IsTrue(owner.IsHolding);
            yield return Press(Key.B); Assert.IsFalse(owner.IsHolding); Assert.AreEqual(2, owner.AvailableCount);
            TakeOne(); session.EnterRoom();
            Assert.AreEqual(WorldMode.Room, session.State.Mode); Assert.IsFalse(owner.IsHolding);
            Assert.AreEqual(2, owner.AvailableCount); Assert.AreEqual(0, owner.DeployedCount);
            session.CompleteTransition(WorldMode.Side); StandAt(0);
            var placed = TakeOne(); Assert.IsTrue(owner.TryPlace()); owner.Tick(2);
            StandAt(8); TakeOne(); session.checkpoints.Respawn("Weight fixture respawn");
            Assert.IsFalse(owner.IsHolding); Assert.AreEqual(1, owner.AvailableCount); Assert.AreEqual(1, owner.DeployedCount);
            Assert.AreSame(placed, owner.GetWeight(placed.ItemId));
            Assert.IsTrue(placed.gameObject.activeInHierarchy); Assert.IsFalse(placed.IsHeld);
            yield return null;
        }

        [UnityTest] public IEnumerator RestingOnJaysHeadDoesNotFollowHimWhenHeLeaves()
        {
            session.State.Acquire(owner.itemIds[0]); var value = TakeOne();
            MoveHeld(new Vector2(value.transform.position.x, 3.5f));
            MoveHeld(new Vector2(0, 3.5f)); Assert.IsTrue(owner.TryPlace()); owner.Tick(3);
            var actor = session.side.GetComponent<CharacterController>();
            Assert.IsTrue(value.IsSettled);
            Assert.AreEqual(actor.bounds.max.y, value.solid.bounds.min.y, .06f);
            float supportedY = value.transform.position.y, supportedX = value.transform.position.x;
            StandAt(6); owner.Tick(.3f);
            Assert.Less(value.transform.position.y, supportedY - .05f);
            Assert.AreEqual(supportedX, value.transform.position.x, .001f,
                "The character blocks a falling weight but must never become its horizontal carrier.");
            yield return null;
        }

        [UnityTest] public IEnumerator LandedPortableWeightTransmitsItsRidersMassToTheMovingBalance()
        {
            var left = Cube("PortableLeftPan", new Vector3(4.2f, .8f, PlaneZ), new Vector3(2, .2f, 2));
            var right = Cube("PortableRightPan", new Vector3(7.2f, .8f, PlaneZ), new Vector3(2, .2f, 2));
            var balance = fixture.AddComponent<BalancePlatform>(); balance.enabled = false; balance.session = session;
            balance.leftPan = left.transform; balance.rightPan = right.transform;
            balance.leftSurface = left.GetComponent<Collider>(); balance.rightSurface = right.GetComponent<Collider>();
            balance.includePlayer = true; balance.playerMass = 1; balance.maximumTravel = .4f; balance.travelSpeed = .3f;
            session.State.Acquire(owner.itemIds[0]); var value = TakeOne();
            MoveHeld(new Vector2(value.transform.position.x, 3)); MoveHeld(new Vector2(4.2f, 3));
            Assert.IsTrue(owner.TryPlace());
            // A confirmed placement owns its release frame; resume player input on the next frame.
            yield return null;
            Assert.IsTrue(session.SideInputActive);
            owner.Tick(1);
            Assert.IsTrue(value.IsSettled); Assert.AreSame(balance.leftSurface, value.SupportCollider);
            balance.Tick(Step); owner.Tick(Step);
            Assert.AreEqual(value.weight.mass, balance.LeftMass, .001f); Assert.AreEqual(0, balance.RightMass);
            session.side.Teleport(new Vector3(value.transform.position.x, value.solid.bounds.max.y + .06f, PlaneZ));
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded); Assert.AreSame(value.solid, session.side.SupportCollider);
            for (int i = 0; i < 12; i++)
            {
                balance.Tick(Step); owner.Tick(Step); session.side.Tick(0, false, Step);
                Assert.AreEqual(value.weight.mass + balance.playerMass, balance.LeftMass, .001f);
                Assert.AreEqual(0, balance.RightMass);
            }
            Assert.AreEqual(balance.leftSurface.bounds.max.y, value.solid.bounds.min.y, .02f);
            Assert.AreEqual(value.solid.bounds.max.y, session.side.transform.position.y, .05f);
            Assert.IsTrue(session.side.TryJump()); balance.Tick(Step);
            Assert.AreEqual(value.weight.mass, balance.LeftMass, .001f, "Jumping detaches only the rider's contribution.");
            owner.Tick(Step); StandAt(value.transform.position.x - 1.3f);
            Assert.IsFalse(owner.TryRecall(value), "The solid pan rim blocks the recall ray from this low floor position.");
            // Return from above, where the player has an unobstructed view of the weight.
            session.side.Teleport(new Vector3(value.transform.position.x, value.solid.bounds.max.y + .06f, PlaneZ));
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded); Assert.AreSame(value.solid, session.side.SupportCollider);
            Assert.IsTrue(owner.TryRecall(value)); balance.Tick(Step);
            Assert.AreEqual(0, balance.LeftMass); Assert.AreEqual(0, balance.RightMass);
            yield return null;
        }

        [UnityTest] public IEnumerator WeightLostBelowTheLevelReturnsToFiniteInventory()
        {
            session.State.Acquire(owner.itemIds[0]); var value = TakeOne();
            Assert.IsTrue(owner.TryPlace());
            StandAt(-3); // The overhead spawn must leave Jay's head before testing loss below the world.
            fixture.transform.Find("Floor").GetComponent<Collider>().enabled = false; Physics.SyncTransforms();
            for (int i = 0; i < 5 && owner.DeployedCount > 0; i++) owner.Tick(1);
            Assert.AreEqual(0, owner.DeployedCount); Assert.AreEqual(1, owner.AvailableCount);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(value.ItemId));
            yield return null;
        }

        [UnityTest] public IEnumerator WeightSuitcaseAndConsoleCannotTakeControlInTheSameInputFrame()
        {
            var template = new GameObject("MutualExclusionSuitcaseTemplate");
            template.transform.SetParent(fixture.transform); template.SetActive(false);
            var prefab = template.AddComponent<PortableSuitcase>();
            var suitcase = session.GetComponent<SuitcaseController>();
            if (suitcase == null) suitcase = session.gameObject.AddComponent<SuitcaseController>();
            suitcase.session = session; suitcase.suitcasePrefab = prefab; session.suitcase = suitcase;
            session.State.Acquire("suitcase"); session.State.Acquire("game_console"); session.State.Acquire(owner.itemIds[0]);
            var zone = session.studentConsole.zones[0]; zone.transform.position = session.side.transform.position;
            Physics.SyncTransforms(); Assert.IsTrue(zone.Contains(session.side.transform.position));
            yield return Press(Key.B, Key.V, Key.F);
            Assert.IsTrue(owner.IsHolding); Assert.IsFalse(suitcase.HasDeployed); Assert.IsFalse(suitcase.IsHolding);
            Assert.IsFalse(session.studentConsole.IsActive); Assert.IsFalse(session.SideInputActive);
            yield return Press(Key.B); Assert.IsFalse(owner.IsHolding); Assert.AreEqual(1, owner.AvailableCount);
            Assert.IsTrue(suitcase.TryDeploy()); Assert.IsTrue(suitcase.TryBeginHold(suitcase.Suitcase));
            yield return Press(Key.B);
            Assert.IsTrue(suitcase.IsHolding); Assert.IsFalse(owner.IsHolding); Assert.AreEqual(0, owner.DeployedCount);
            Assert.AreEqual(1, owner.AvailableCount); Assert.IsFalse(session.studentConsole.IsActive);
            suitcase.CancelHolding();
            Object.Destroy(suitcase);
        }

        [UnityTest] public IEnumerator GlobalShortcutsCancelHeldWeightBeforeSimultaneousBAndStillExecute()
        {
            session.State.Acquire(owner.itemIds[0]);
            foreach (Key shortcut in new[] { Key.Tab, Key.R, Key.Backspace })
            {
                session.CompleteTransition(WorldMode.Side); StandAt(0);
                Vector3 checkpoint = new Vector3(8, .06f, PlaneZ);
                session.checkpoints.SetCheckpoint(checkpoint, "inventory_cancel_fixture");
                yield return InputFrames(1);
                TakeOne(); int respawns = session.checkpoints.RespawnCount;
                yield return Press(shortcut, Key.B);
                Assert.IsFalse(owner.IsHolding, shortcut + " must cancel the held weight before interpreting B.");
                Assert.AreEqual(0, owner.DeployedCount, shortcut + " + B must not deploy again later in the same frame.");
                Assert.AreEqual(1, owner.AvailableCount);
                Assert.AreEqual(ItemStatus.Owned, session.State.Item(owner.itemIds[0]));
                if (shortcut == Key.Tab)
                {
                    Assert.AreEqual(WorldMode.Room, session.State.Mode, "The simultaneous B must not swallow the mirror return.");
                    Assert.AreEqual(0, session.side.transform.position.x, .003f, "Returning to the room preserves the side position.");
                }
                else
                {
                    Assert.AreEqual(WorldMode.Side, session.State.Mode);
                    Assert.Less(Vector3.Distance(checkpoint, session.side.transform.position), .003f,
                        shortcut + " must execute the actual checkpoint action after cancellation.");
                }
                Assert.AreEqual(respawns + (shortcut == Key.Backspace ? 1 : 0), session.checkpoints.RespawnCount,
                    "Reset and mirror return must not become respawns; Backspace must respawn exactly once.");
                Assert.IsFalse(session.studentConsole.IsActive);
            }
        }

        [UnityTest] public IEnumerator ResetWhileHoldingWeightCannotEnterConsoleOnTheSameF()
        {
            session.State.Acquire(owner.itemIds[0]); session.State.Acquire("game_console");
            var zone = session.studentConsole.zones[0]; zone.transform.position = session.side.transform.position;
            Physics.SyncTransforms(); Assert.IsTrue(zone.Contains(session.side.transform.position));
            Assert.IsTrue(session.side.Grounded);
            Vector3 checkpoint = new Vector3(8, .06f, PlaneZ);
            session.checkpoints.SetCheckpoint(checkpoint, "inventory_console_cancel_fixture");
            TakeOne(); int respawns = session.checkpoints.RespawnCount;
            yield return Press(Key.R, Key.F);
            Assert.IsFalse(owner.IsHolding); Assert.AreEqual(0, owner.DeployedCount); Assert.AreEqual(1, owner.AvailableCount);
            Assert.IsFalse(session.studentConsole.IsActive, "R must complete the held-item cancellation and reset before F can start the console.");
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            Assert.Less(Vector3.Distance(checkpoint, session.side.transform.position), .003f);
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
        }
    }

    public sealed class WeightRecallInteractionProbe : SideInteractable
    {
        public int interactions;
        public override bool TryInteract(GameSession user)
        {
            if (!CanInteract(user)) return false;
            interactions++; return true;
        }
    }
}
