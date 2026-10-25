using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultFreeBlockDoorPlayTests
    {
        private GameSession session;
        private AdultMouseController mouse;
        private LockedDoor door;
        private WeightedPressurePlate plate;
        private GameObject fixture;
        private Vector3 origin;
        private BoxCollider floor;
        private Keyboard keyboard;
        private Key[] requestedKeys = new Key[0];
        private int inputFrames;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            Assert.IsTrue(session.State.TryGrow(LifeAge.Student, "adult_free_block_door_fixture"));
            session.CompleteTransition(WorldMode.Side);
            session.side.Teleport(new Vector3(1750, 0, 80));
            origin = SideInteractor.InteractionOrigin(session);
            fixture = new GameObject("AdultFreeBlockDoorFixture");
            mouse = session.gameObject.AddComponent<AdultMouseController>();
            mouse.session = session; session.adultMouse = mouse;
            session.State.Acquire(mouse.itemId);
            door = Cube("ClosingDoor", new Vector3(8, 0, 0), new Vector3(.3f, 3, 2)).AddComponent<LockedDoor>();
            door.session = session;
            var pad = Cube("ReleasedPressurePlate", new Vector3(-4, -2, 0), new Vector3(1, .1f, 1));
            plate = pad.AddComponent<WeightedPressurePlate>(); plate.session = session;
            plate.latch = false; plate.allowPlayer = false; plate.doors = new[] { door };
            floor = Cube("ThinLandingFloor", new Vector3(10, -1.025f, 0), new Vector3(26, .05f, 4)).GetComponent<BoxCollider>();
            Physics.SyncTransforms();
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput; InputSystem.onAfterUpdate -= SelectInput;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) mouse.CancelDrag();
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }

        private GameObject Cube(string name, Vector3 offset, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
            go.transform.SetParent(fixture.transform); go.transform.position = origin + offset;
            go.transform.localScale = size; return go;
        }

        private AdultDraggableBlock Block(float x)
        {
            var block = Cube("DesignatedMouseBlock", Vector3.right * x, Vector3.one).AddComponent<AdultDraggableBlock>();
            block.session = session; block.showOutline = false; mouse.targets = new[] { block };
            Physics.SyncTransforms(); return block;
        }

        private void OpenDoorBeforeDragging()
        {
            // SetUp may finish on an earlier frame, when the released plate's
            // normal LateUpdate closes the door. Establish this precondition here.
            Assert.IsTrue(door.TrySetOpen(true, session));
            Assert.IsTrue(door.IsOpen);
            Assert.IsFalse(door.solidCollider.enabled);
            Physics.SyncTransforms();
        }

        private void Place(AdultDraggableBlock block, Vector3 destination)
        {
            Assert.IsTrue(mouse.TryBeginDrag(block), "Could not start drag at " + block.transform.position);
            Assert.IsTrue(mouse.UpdateDrag(destination), "Clear fixture placement was blocked: " + destination);
            Assert.IsTrue(mouse.TryRelease(), "Clear fixture placement failed on release: " + destination);
        }

        private void Settle(AdultDraggableBlock block, Collider expectedSupport)
        {
            for (int i = 0; i < 100 && !block.IsSettled; i++) block.TickGravity(.1f);
            Assert.IsTrue(block.IsSettled, "Block did not settle: position=" + block.transform.position + ", speed=" + block.VerticalSpeed);
            if (expectedSupport != null) Assert.AreSame(expectedSupport, block.SupportCollider);
            Assert.AreEqual(0, block.VerticalSpeed, .0001f);
        }

        private void PushInput()
        {
            if (keyboard != null && InputState.currentUpdateType == InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(requestedKeys));
        }

        private void SelectInput()
        {
            if (keyboard == null || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            keyboard.MakeCurrent(); inputFrames++;
        }

        private IEnumerator InputFrames(int count)
        {
            int target = inputFrames + count; float deadline = Time.realtimeSinceStartup + 30;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "Real keyboard Dynamic input timed out: actual=" + inputFrames + ", target=" + target);
            yield return null;
        }

        [UnityTest] public IEnumerator RealMenuInputFreezesGravityAndUnpausingResumesIt()
        {
            var block = Block(4);
            // Plenty of air remains after the few real input frames used to open
            // the menu, even when a slow graphics device supplies large deltaTime.
            Place(block, origin + new Vector3(6, 20, 0));
            keyboard = InputSystem.AddDevice<Keyboard>(); requestedKeys = new Key[0]; inputFrames = 0;
            InputSystem.onBeforeUpdate += PushInput; InputSystem.onAfterUpdate += SelectInput;
            session.enabled = true;
            yield return InputFrames(2);
            requestedKeys = new[] { Key.Escape }; yield return InputFrames(2);
            Assert.IsTrue(session.MenuOpen, "The actual Escape input must open the pause menu.");
            Assert.IsFalse(block.IsSettled, "The fixture must still be in flight when paused.");
            Vector3 paused = block.transform.position; float speed = block.VerticalSpeed;
            requestedKeys = new Key[0]; yield return InputFrames(3); block.TickGravity(.25f);
            Assert.AreEqual(paused, block.transform.position); Assert.AreEqual(speed, block.VerticalSpeed);
            requestedKeys = new[] { Key.Escape }; yield return InputFrames(2);
            Assert.IsFalse(session.MenuOpen);
            Assert.Less(block.transform.position.y, paused.y, "Normal frame updates must resume the saved fall after unpausing.");
            requestedKeys = new Key[0]; yield return InputFrames(2);
        }

        [UnityTest] public IEnumerator OnlyConfirmedBlocksFallOntoAThinFloorAndCanBeDraggedAgain()
        {
            var block = Block(4); Vector3 home = block.transform.position;
            Vector3 size = block.solid.size, scale = block.transform.localScale;
            Quaternion rotation = block.transform.rotation;
            block.TickGravity(.25f);
            Assert.AreEqual(home, block.transform.position, "Unplaced authored blocks remain in their original pose.");
            Assert.IsFalse(block.HasBeenPlaced);
            Place(block, origin + new Vector3(6, 4, 0));
            Assert.IsTrue(block.HasBeenPlaced);
            block.TickGravity(.1f);
            Assert.Less(block.transform.position.y, origin.y + 4);
            Assert.Less(block.VerticalSpeed, 0);
            Settle(block, floor);
            Assert.AreEqual(floor.bounds.max.y + block.groundClearance, block.solid.bounds.min.y, .01f,
                "The swept fall must land on, rather than tunnel through, the five-centimeter floor.");
            Assert.AreEqual(origin.x + 6, block.transform.position.x, .001f);
            Assert.AreEqual(home.z, block.transform.position.z, .001f);
            yield return null;

            Place(block, origin + new Vector3(5, 3, 0));
            Settle(block, floor);
            Assert.AreEqual(origin.x + 5, block.transform.position.x, .001f);
            Assert.AreEqual(size, block.solid.size); Assert.AreEqual(scale, block.transform.localScale);
            Assert.AreEqual(rotation, block.transform.rotation);
            Assert.AreEqual(1, fixture.GetComponentsInChildren<AdultDraggableBlock>(true).Length,
                "Repeated placement moves the original instance.");
        }

        [UnityTest] public IEnumerator DragPausesAFallingSourceAndCancelResumesItsSavedFall()
        {
            var block = Block(4);
            Place(block, origin + new Vector3(6, 8, 0));
            block.TickGravity(.1f);
            yield return null;
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Vector3 paused = block.transform.position; float speed = block.VerticalSpeed;
            Assert.Less(speed, 0);
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(5, 8, 0)));
            block.TickGravity(.25f);
            Assert.AreEqual(paused, block.transform.position, "Only the preview moves during a drag.");
            Assert.AreEqual(speed, block.VerticalSpeed);
            mouse.CancelDrag();
            Assert.AreEqual(paused, block.transform.position);
            Assert.IsFalse(block.IsDragPaused);
            block.TickGravity(.1f);
            Assert.Less(block.transform.position.y, paused.y);
            Assert.Less(block.VerticalSpeed, speed);
            Settle(block, floor);
        }

        [UnityTest] public IEnumerator GravityEntersAFlushWidthRecessAndThePlayerCannotDragItsOwnSupport()
        {
            var block = Block(4);
            Cube("RecessLeftBank", new Vector3(14.5f, -.5f, 0), new Vector3(2, 1, 3));
            Cube("RecessRightBank", new Vector3(17.5f, -.5f, 0), new Vector3(2, 1, 3));
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(4, 4, 0)));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(16, 4, 0)));
            Assert.IsTrue(mouse.TryRelease());
            Settle(block, floor);
            Assert.AreEqual(origin.y + block.groundClearance, block.solid.bounds.max.y, .01f,
                "Touching the recess side walls must not suspend the falling block above the bottom.");
            yield return null;
            session.side.Teleport(new Vector3(block.transform.position.x, block.solid.bounds.max.y + .06f, origin.z));
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, .01f);
            Assert.IsTrue(session.side.Grounded, "The real character must stand on the landed block.");
            Assert.AreSame(block.solid, session.side.SupportCollider);
            Assert.IsFalse(mouse.TryBeginDrag(block), "The player must step off before removing their own solid support.");
        }

        [UnityTest] public IEnumerator RoomAndMirrorTransitionFreezeFallingBlocks()
        {
            var block = Block(4);
            Place(block, origin + new Vector3(6, 8, 0)); block.TickGravity(.1f);
            Vector3 paused = block.transform.position; float speed = block.VerticalSpeed;
            session.EnterRoom();
            Assert.IsTrue(session.IsTransitioning, "Use the actual scene mirror transition, not a fabricated pause flag.");
            block.TickGravity(.25f);
            Assert.AreEqual(paused, block.transform.position); Assert.AreEqual(speed, block.VerticalSpeed);
            float deadline = Time.realtimeSinceStartup + 30;
            while (session.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning, "The real mirror transition did not finish within 30 seconds.");
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            block.TickGravity(.25f);
            Assert.AreEqual(paused, block.transform.position); Assert.AreEqual(speed, block.VerticalSpeed);
            session.CompleteTransition(WorldMode.Side);
            block.TickGravity(.1f);
            Assert.Less(block.transform.position.y, paused.y);
        }

        [UnityTest] public IEnumerator FallingBlocksRespectThePlayerEvenOutsideTheObstacleMask()
        {
            var block = Block(4); mouse.obstacleMask = 0;
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(4, 4, 0)));
            Assert.IsTrue(mouse.UpdateDrag(origin + Vector3.up * 4));
            Assert.IsTrue(mouse.TryRelease());
            var actor = session.side.GetComponent<CharacterController>(); Assert.IsTrue(actor.enabled);
            Settle(block, null);
            Assert.GreaterOrEqual(block.solid.bounds.min.y, actor.bounds.max.y - .002f,
                "A falling block must stop above the player's full scaled capsule even with no terrain layers selected.");
            Assert.Less(block.solid.bounds.min.y - actor.bounds.max.y, .02f);
            Assert.AreEqual(origin.x, block.transform.position.x, .001f);
            Vector3 normal; float depth;
            Assert.IsFalse(Physics.ComputePenetration(block.solid, block.transform.position, block.transform.rotation,
                actor, actor.transform.position, actor.transform.rotation, out normal, out depth));
            yield return null;
        }

        [UnityTest] public IEnumerator FallingOntoAClosedDoorStopsAtItsTopWithoutEmbedding()
        {
            var block = Block(4);
            Assert.IsFalse(door.IsOpen);
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(4, 4, 0)));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(8, 4, 0)));
            Assert.IsTrue(mouse.TryRelease());
            Settle(block, door.solidCollider);
            Assert.AreEqual(door.solidCollider.bounds.max.y + block.groundClearance, block.solid.bounds.min.y, .01f);
            Vector3 normal; float depth;
            Assert.IsFalse(Physics.ComputePenetration(block.solid, block.transform.position, block.transform.rotation,
                door.solidCollider, door.transform.position, door.transform.rotation, out normal, out depth));
            yield return null;
        }

        [UnityTest] public IEnumerator LostBlockReturnsToClearHomeAndRemainsTheSameDraggableInstance()
        {
            var block = Block(4); Vector3 home = block.HomePosition;
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(4, 4, 0)));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(30, 4, 0)));
            Assert.IsTrue(mouse.TryRelease());
            for (int i = 0; i < 160 && block.HasBeenPlaced; i++) block.TickGravity(.1f);
            Assert.IsFalse(block.HasBeenPlaced, "The block must recover after falling below the scene's existing out-of-bounds threshold.");
            Assert.IsFalse(block.RecoveryPending); Assert.AreEqual(home, block.transform.position);
            Assert.IsTrue(block.solid.enabled); Assert.IsTrue(block.GetComponent<Renderer>().enabled);
            Assert.AreEqual(1, fixture.GetComponentsInChildren<AdultDraggableBlock>(true).Length);
            yield return null;
            Assert.IsTrue(mouse.TryBeginDrag(block), "Recovery must not leave the only instance permanently unavailable.");
            mouse.CancelDrag();
        }

        [UnityTest] public IEnumerator OccupiedRecoveryAreaWaitsThenRestoresTheSameVisibleSolidWhenClear()
        {
            var block = Block(4); Vector3 home = block.HomePosition;
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(4, 4, 0)));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(30, 4, 0)));
            Assert.IsTrue(mouse.TryRelease());
            var occupiedHome = Cube("EntireRecoveryAreaOccupied", new Vector3(4, 2, 0), new Vector3(12, 12, 4));
            for (int i = 0; i < 160 && !block.RecoveryPending; i++) block.TickGravity(.1f);
            Assert.IsTrue(block.RecoveryPending, "No collision-free home or nearby fallback exists while the recovery area is sealed.");
            Assert.IsFalse(block.solid.enabled); Assert.IsFalse(block.GetComponent<Renderer>().enabled);
            Assert.IsFalse(mouse.TryBeginDrag(block));
            occupiedHome.SetActive(false); Physics.SyncTransforms(); block.TickGravity(.1f);
            Assert.IsFalse(block.RecoveryPending); Assert.IsFalse(block.HasBeenPlaced);
            Assert.AreEqual(home, block.transform.position);
            Assert.IsTrue(block.solid.enabled); Assert.IsTrue(block.GetComponent<Renderer>().enabled);
            Assert.AreEqual(1, fixture.GetComponentsInChildren<AdultDraggableBlock>(true).Length);
            yield return null;
            Assert.IsTrue(mouse.TryBeginDrag(block)); mouse.CancelDrag();
        }

        [UnityTest] public IEnumerator PlacedBlockDelaysClosingAndMovingItAwayLetsThePlateRetry()
        {
            var block = Block(4);
            OpenDoorBeforeDragging();
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(door.transform.position));
            Assert.IsTrue(mouse.TryRelease());
            plate.Evaluate();
            Assert.IsFalse(plate.IsPressed);
            Assert.IsTrue(door.IsOpen, "A released plate must not close its door inside a freely placed block.");
            Assert.IsFalse(door.solidCollider.enabled);
            yield return null;

            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + Vector3.right * 12));
            Assert.IsTrue(mouse.TryRelease());
            plate.Evaluate();
            Assert.IsFalse(door.IsOpen, "The next normal plate evaluation must close the door once the real block moves clear.");
            Assert.IsTrue(door.solidCollider.enabled);
            Assert.IsFalse(door.solidCollider.bounds.Intersects(block.solid.bounds));
        }

        [UnityTest] public IEnumerator PreviewInsideDoorDoesNotHoldItOpenAndCannotCommitAfterItCloses()
        {
            var block = Block(4); Vector3 source = block.transform.position;
            OpenDoorBeforeDragging();
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(door.transform.position));
            Assert.AreEqual(source, block.transform.position, "Only the preview occupies the doorway.");
            plate.Evaluate();
            Assert.IsFalse(door.IsOpen, "An outline must not hold a released door open.");
            Assert.IsTrue(door.solidCollider.enabled);
            Assert.IsFalse(mouse.TryRelease(), "Release must recheck the newly closed door instead of committing into it.");
            Assert.AreEqual(source, block.transform.position);
            yield return null;
        }

        [UnityTest] public IEnumerator SourceSolidHoldsDoorOpenWhilePreviewLeavesEvenWithThePlayerColliderDisabled()
        {
            var block = Block(8); Vector3 source = block.transform.position;
            session.side.GetComponent<CharacterController>().enabled = false;
            OpenDoorBeforeDragging();
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + Vector3.right * 12));
            Assert.AreEqual(source, block.transform.position);
            plate.Evaluate();
            Assert.IsTrue(door.IsOpen, "The source solid remains in the opening until release, independently of player collider state.");
            Assert.IsFalse(door.solidCollider.enabled);
            Assert.IsTrue(mouse.TryRelease());
            plate.Evaluate();
            Assert.IsFalse(door.IsOpen, "A clear source after release must not leave the door permanently blocked.");
            yield return null;
        }
    }
}
