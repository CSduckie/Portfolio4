using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class SuitcasePlayTests
    {
        private GameSession session;
        private SuitcaseController owner;
        private GameObject fixture;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] requestedKeys = new Key[0];
        private ushort mouseButtons;
        private int inputFrames;
        private readonly Vector3 feet = new Vector3(0, .06f, 120);

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            session.room.enabled = false; session.side.enabled = false;
            session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            fixture = new GameObject("Suitcase_TestFixture"); fixture.transform.position = new Vector3(0, 0, 120);
            Cube("Floor", new Vector3(0, -.5f, 120), new Vector3(30, 1, 4));
            var template = new GameObject("Suitcase_Template");
            template.transform.SetParent(fixture.transform, false); template.SetActive(false);
            var prefab = template.AddComponent<PortableSuitcase>();
            owner = session.GetComponent<SuitcaseController>();
            if (owner == null) owner = session.gameObject.AddComponent<SuitcaseController>();
            owner.session = session; owner.suitcasePrefab = prefab; session.suitcase = owner;
            session.side.Teleport(feet); Physics.SyncTransforms();
            for (int i = 0; i < 15 && !session.side.Grounded; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded);
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            requestedKeys = new Key[0]; mouseButtons = 0; inputFrames = 0;
            InputSystem.onBeforeUpdate += PushInput; InputSystem.onAfterUpdate += SelectInput;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput; InputSystem.onAfterUpdate -= SelectInput;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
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
            Assert.GreaterOrEqual(inputFrames, target);
        }
        private IEnumerator Press(Key key, int heldFrames = 2)
        {
            requestedKeys = new[] { key }; yield return InputFrames(heldFrames);
            requestedKeys = new Key[0]; yield return InputFrames(2);
        }
        private void DeployAndHold()
        {
            session.State.Acquire("suitcase"); Assert.IsTrue(owner.TryDeploy());
            Assert.IsTrue(owner.TryBeginHold(owner.Suitcase));
        }

        [UnityTest] public IEnumerator DeploymentNeedsOwnedStudentSideItemAndRecallReusesTheSameSuitcase()
        {
            Assert.IsFalse(owner.TryDeploy());
            Assert.IsTrue(session.State.Acquire("suitcase"));
            session.CompleteTransition(WorldMode.Room); Assert.IsFalse(owner.TryDeploy());
            session.CompleteTransition(WorldMode.Side); Assert.IsTrue(owner.TryDeploy());
            var first = owner.Suitcase; Assert.IsTrue(owner.HasDeployed); Assert.IsFalse(owner.TryDeploy());
            Assert.IsTrue(owner.TryRecall()); Assert.IsFalse(owner.HasDeployed);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("suitcase"));
            Assert.IsTrue(owner.TryDeploy()); Assert.AreSame(first, owner.Suitcase);
            Assert.IsTrue(session.Advance(LifeAge.Student, "suitcase-age-test"));
            Assert.IsFalse(owner.TryBeginHold(first)); Assert.IsFalse(owner.TryRecall());
            yield return null;
        }

        [UnityTest] public IEnumerator RealKeysManipulateTheSuitcaseWithoutMovingJayAndMouseConfirmsAStablePlatform()
        {
            session.State.Acquire("suitcase"); session.side.enabled = true;
            yield return Press(Key.V); Assert.IsTrue(owner.HasDeployed);
            Vector3 actorPosition = session.side.transform.position;
            yield return Press(Key.E); Assert.IsTrue(owner.IsHolding);
            Assert.IsTrue(owner.BlocksPlayerInput); Assert.IsFalse(session.SideInputActive); Assert.IsTrue(session.SideRunning);
            Vector3 before = owner.Suitcase.transform.position;
            yield return Press(Key.W, 6);
            Assert.Greater(owner.Suitcase.transform.position.y, before.y + .02f);
            Assert.Less(Mathf.Abs(session.side.transform.position.x - actorPosition.x), .01f);
            Assert.IsTrue(owner.TryMoveHeld(Vector2.up * 2f));
            float suitcaseX = owner.Suitcase.transform.position.x;
            yield return Press(Key.A, 4);
            Assert.Less(owner.Suitcase.transform.position.x, suitcaseX - .01f);
            Assert.Less(Mathf.Abs(session.side.transform.position.x - actorPosition.x), .01f,
                "Held suitcase movement must not leak into the player's horizontal movement.");
            yield return Press(Key.Space);
            Assert.AreEqual(0, session.side.Air.JumpsUsed, "The held controls must also block player jumps.");
            yield return Press(Key.F); Assert.IsTrue(owner.Suitcase.IsOpen);
            Quaternion rotation = owner.Suitcase.transform.rotation;
            yield return Press(Key.Q, 6);
            Assert.Greater(Quaternion.Angle(rotation, owner.Suitcase.transform.rotation), .2f);
            mouseButtons = 1; yield return InputFrames(2); mouseButtons = 0; yield return InputFrames(2);
            Assert.IsFalse(owner.IsHolding); Assert.IsTrue(session.SideInputActive);
            Assert.IsTrue(owner.Suitcase.solid.enabled); Assert.IsFalse(owner.Suitcase.solid.isTrigger);
            Vector3 placed = owner.Suitcase.transform.position; yield return InputFrames(3);
            Assert.Less(Vector3.Distance(placed, owner.Suitcase.transform.position), .001f);
        }

        [UnityTest] public IEnumerator MovementAndDeploymentCannotPassAcrossThinWalls()
        {
            session.State.Acquire("suitcase");
            var frontWall = Cube("DeploymentWall", new Vector3(.75f, 2, 120), new Vector3(.04f, 4, 3));
            Assert.IsFalse(owner.TryDeploy()); Assert.IsFalse(owner.HasDeployed);
            frontWall.SetActive(false); Physics.SyncTransforms();
            Assert.IsTrue(owner.TryDeploy());
            frontWall.SetActive(true); Physics.SyncTransforms();
            Assert.IsFalse(owner.TryBeginHold(owner.Suitcase), "A nearby suitcase cannot be lifted through a wall.");
            frontWall.SetActive(false); Physics.SyncTransforms();
            Assert.IsTrue(owner.TryBeginHold(owner.Suitcase));
            Assert.IsTrue(owner.TryMoveHeld(Vector2.up * 2f));
            Cube("ThinWall", new Vector3(3.3f, 2.5f, 120), new Vector3(.04f, 4, 3));
            Vector3 before = owner.Suitcase.transform.position;
            Assert.IsFalse(owner.TryMoveHeld(Vector2.right * 3f), "A clear destination on the far side must not bypass the wall.");
            Assert.Less(Vector3.Distance(before, owner.Suitcase.transform.position), .001f);
            yield return null;
        }

        [UnityTest] public IEnumerator RotationAndUnfoldingCannotCrossTerrainAndPlayerLayerIsAlwaysProtected()
        {
            DeployAndHold();
            session.side.gameObject.layer = 2; owner.obstacleMask = 0;
            Vector3 before = owner.Suitcase.transform.position;
            Assert.IsFalse(owner.TryMoveHeld(Vector2.left * 1.7f));
            Assert.Less(Vector3.Distance(before, owner.Suitcase.transform.position), .001f);
            owner.obstacleMask = Physics.DefaultRaycastLayers;
            Assert.IsTrue(owner.TryMoveHeld(Vector2.up * 2f));
            var roof = Cube("RotationBarrier", new Vector3(2, 3.3f, 120), new Vector3(5, .03f, 3));
            Quaternion angle = owner.Suitcase.transform.rotation;
            Assert.IsFalse(owner.TryRotateHeld(180), "Equal start/end footprints do not permit sweeping through a ceiling.");
            Assert.Less(Quaternion.Angle(angle, owner.Suitcase.transform.rotation), .001f);
            roof.SetActive(false); Physics.SyncTransforms();
            Cube("UnfoldBarrier", new Vector3(4.05f, 2.5f, 120), new Vector3(.03f, 1, 3));
            Assert.IsFalse(owner.TryToggleOpen()); Assert.IsFalse(owner.Suitcase.IsOpen);
            yield return null;
        }

        [UnityTest] public IEnumerator HoldReachIsLimitedAndAnObstructedCancelSafelyRecallsWithoutLosingTheItem()
        {
            DeployAndHold(); Vector3 original = owner.Suitcase.transform.position;
            Assert.IsTrue(owner.TryMoveHeld(Vector2.up * 100));
            Vector3 anchor = session.side.GetComponent<CharacterController>().bounds.center;
            Assert.LessOrEqual(Vector3.Distance(anchor, owner.Suitcase.transform.position), owner.maxHoldDistance + .001f);
            Cube("OldPoseOccupied", original, owner.Suitcase.closedSize);
            owner.CancelHolding(); Assert.IsFalse(owner.IsHolding); Assert.IsFalse(owner.HasDeployed);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("suitcase"));
            var same = owner.Suitcase;
            session.side.Teleport(feet + Vector3.left * 4); Assert.IsTrue(owner.TryDeploy());
            Assert.AreSame(same, owner.Suitcase);
            yield return null;
        }

        [UnityTest] public IEnumerator RoomReturnAndRespawnCancelHoldingAndRestoreTheLastPlacedPose()
        {
            DeployAndHold(); Vector3 original = owner.Suitcase.transform.position;
            Assert.IsTrue(owner.TryMoveHeld(Vector2.up * 2));
            session.CompleteTransition(WorldMode.Room); yield return null;
            Assert.IsFalse(owner.IsHolding); Assert.IsTrue(owner.HasDeployed);
            Assert.Less(Vector3.Distance(original, owner.Suitcase.transform.position), .001f);
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(owner.TryBeginHold(owner.Suitcase)); Assert.IsTrue(owner.TryMoveHeld(Vector2.up));
            session.checkpoints.Respawn("Suitcase test checkpoint"); yield return null;
            Assert.IsFalse(owner.IsHolding); Assert.IsTrue(owner.HasDeployed);
            Assert.Less(Vector3.Distance(original, owner.Suitcase.transform.position), .001f);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("suitcase"));
        }

        [UnityTest] public IEnumerator PlacedOpenSuitcaseCanSupportJayAndCannotBeLiftedFromUnderHisFeet()
        {
            DeployAndHold(); Assert.IsTrue(owner.TryMoveHeld(new Vector2(1.3f, 1.5f)));
            Assert.IsTrue(owner.TryToggleOpen()); Assert.IsTrue(owner.TryPlace());
            yield return null;
            Bounds bounds = owner.Suitcase.solid.bounds;
            session.side.Teleport(new Vector3(bounds.center.x, bounds.max.y + .06f, 120));
            for (int i = 0; i < 20; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded); Assert.AreSame(owner.Suitcase.solid, session.side.SupportCollider);
            Assert.IsFalse(owner.TryBeginHold(owner.Suitcase));
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
        }
        [UnityTest] public IEnumerator LandingOnAnAlreadyHeldSuitcaseCannotCarryJayHorizontally()
        {
            DeployAndHold();
            var bag = owner.Suitcase;
            Bounds box = bag.solid.bounds;
            session.side.Teleport(new Vector3(box.center.x, box.max.y + .6f, 120));
            for (int i = 0; i < 80; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded);
            Assert.AreSame(bag.solid, session.side.SupportCollider);
            Vector3 before = session.side.transform.position;
            for (int i = 0; i < 12; i++)
            {
                owner.TryMoveHeld(Vector2.right * .04f);
                session.side.Tick(0, false, .02f);
            }
            Assert.Less(Mathf.Abs(session.side.transform.position.x - before.x), .01f,
                "Landing on a suitcase after lifting it must not turn held movement into player transport.");
            Assert.IsFalse(owner.TryRotateHeld(1f));
            Assert.IsFalse(owner.TryToggleOpen(), "Changing the shape of Jay's support must also be blocked.");
            Assert.IsTrue(owner.TryPlace(), "A rider can still end manipulation without moving the platform.");
            yield return null;
        }

        [UnityTest] public IEnumerator SuitcaseUnderAWeightCannotCarryItsRiderWhileBeingAdjusted()
        {
            session.State.Acquire("suitcase"); Assert.IsTrue(owner.TryDeploy());
            var bag = owner.Suitcase;
            var template = new GameObject("SupportWeight_Template");
            template.transform.SetParent(fixture.transform); template.SetActive(false);
            var solid = template.AddComponent<BoxCollider>();
            solid.size = new Vector3(.96f, .52f, 1.12f);
            var metadata = template.AddComponent<StudentWeight>(); metadata.mass = 2;
            var prefab = template.AddComponent<PortableWeight>();
            prefab.solid = solid; prefab.weight = metadata; prefab.size = solid.size;
            var weights = session.GetComponent<WeightInventoryController>();
            if (weights == null) weights = session.gameObject.AddComponent<WeightInventoryController>();
            weights.session = session; weights.weightPrefab = prefab; session.weights = weights;
            weights.itemIds = new[] { "student_weight_1" }; session.State.Acquire("student_weight_1");
            Assert.IsTrue(weights.TryDeploy());
            var weight = weights.HeldWeight;
            float targetX = bag.transform.position.x + .7f;
            Assert.IsTrue(weights.TryMoveHeld(Vector2.right * (targetX - weight.transform.position.x)));
            Assert.IsTrue(weights.TryPlace());
            for (int i = 0; i < 80; i++) weights.Tick(.02f);
            Assert.IsTrue(weight.IsSettled); Assert.AreSame(bag.solid, weight.SupportCollider);
            yield return null;
            Bounds load = weight.solid.bounds;
            session.side.Teleport(new Vector3(load.min.x + .02f, load.max.y + .06f, 120));
            for (int i = 0; i < 20; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded); Assert.AreSame(weight.solid, session.side.SupportCollider);
            Vector3 before = session.side.transform.position;
            bool began = owner.TryBeginHold(bag);
            if (began)
                for (int i = 0; i < 12; i++)
                {
                    owner.TryMoveHeld(Vector2.left * .04f);
                    weights.Tick(.02f);
                    session.side.Tick(0, false, .02f);
                }
            Assert.Less(Mathf.Abs(session.side.transform.position.x - before.x), .01f,
                "A held suitcase must not move Jay through a settled weight support chain; hold began=" + began);
            Object.Destroy(weights);
            yield return null;
        }

        [UnityTest] public IEnumerator SuitcaseSupportingJayDoesNotHideTheNextUsableGrassPrompt()
        {
            session.State.Acquire("suitcase"); session.State.Acquire("lighter");
            Assert.IsTrue(owner.TryDeploy());
            var bag = owner.Suitcase;
            Bounds box = bag.solid.bounds;
            session.side.Teleport(new Vector3(box.center.x, box.max.y + .06f, 120));
            for (int i = 0; i < 20; i++) session.side.Tick(0, false, .02f);
            Assert.AreSame(bag.solid, session.side.SupportCollider);
            Assert.IsFalse(owner.TryBeginHold(bag));
            var pile = new GameObject("NextUsableGrass");
            pile.transform.SetParent(fixture.transform);
            pile.transform.position = new Vector3(box.center.x + 1.35f, box.max.y + .15f, 120);
            var grass = pile.AddComponent<BurnableGrass>();
            grass.session = session; grass.interactionRadius = 2f;
            Vector3 origin = SideInteractor.InteractionOrigin(session);
            Assert.Less(Vector3.Distance(origin, bag.InteractionPosition),
                Vector3.Distance(origin, grass.InteractionPosition));
            Assert.IsTrue(grass.CanInteract(session));
            session.sideInteractor.RefreshTargets();
            Assert.AreSame(grass, session.sideInteractor.RefreshTarget(),
                "An unliftable suitcase must not hide the next usable target.");
            Assert.IsTrue(session.sideInteractor.InteractNearest());
            Assert.IsTrue(grass.IsBurning);
            yield return null;
        }

        [UnityTest] public IEnumerator SuitcaseBehindAWallIsNotOfferedAsUsableTarget()
        {
            session.State.Acquire("suitcase"); Assert.IsTrue(owner.TryDeploy());
            Cube("ReachWall", new Vector3(.75f, 2, 120), new Vector3(.04f, 4, 3));
            Assert.IsFalse(owner.TryBeginHold(owner.Suitcase));
            Assert.IsFalse(owner.Suitcase.CanInteract(session),
                "A suitcase blocked by a wall must not advertise an impossible lift.");
            yield return null;
        }

    }
}
