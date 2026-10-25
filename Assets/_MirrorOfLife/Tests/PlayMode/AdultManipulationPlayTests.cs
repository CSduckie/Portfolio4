using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultManipulationPlayTests
    {
        private GameSession session;
        private AdultMouseController mouse;
        private GameObject fixture;
        private Vector3 origin;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = false; session.sideInteractor.enabled = false;
            Assert.IsTrue(session.State.TryGrow(LifeAge.Student, "adult_manipulation_fixture"));
            session.CompleteTransition(WorldMode.Side);
            session.side.Teleport(new Vector3(1400, 0, 60));
            origin = SideInteractor.InteractionOrigin(session);
            fixture = new GameObject("AdultManipulationFixture");
            mouse = session.gameObject.AddComponent<AdultMouseController>(); mouse.session = session;
            session.adultMouse = mouse;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        { if (fixture != null) Object.Destroy(fixture); yield return null; }
        private GameObject Cube(string name, Vector3 offset, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(fixture.transform);
            go.transform.position = origin + offset; go.transform.localScale = size; return go;
        }
        private AdultDraggableBlock Block(Vector3 offset)
        {
            var block = Cube("DesignatedMouseBlock", offset, Vector3.one).AddComponent<AdultDraggableBlock>();
            block.session = session; block.showOutline = false;
            mouse.targets = new[] { block }; return block;
        }
        [UnityTest] public IEnumerator MouseRequiresOwnedAdultItemAndPreservesSizeAndPlane()
        {
            var block = Block(Vector3.right * 4); Vector3 size = block.transform.localScale;
            Assert.IsFalse(mouse.TryBeginDrag(block)); session.State.Acquire(mouse.itemId);
            session.State.Mode = WorldMode.Room; Assert.IsFalse(mouse.TryBeginDrag(block)); session.State.Mode = WorldMode.Side;
            Assert.IsTrue(mouse.TryBeginDrag(block)); Assert.IsTrue(mouse.BlocksPlayerInput);
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(6, 0, 500)));
            Assert.AreEqual(origin + Vector3.right * 4, block.transform.position, "Solid remains at its safe source while previewing.");
            Assert.IsTrue(mouse.TryRelease()); Assert.AreEqual(origin + Vector3.right * 6, block.transform.position);
            Assert.AreEqual(size, block.transform.localScale); Assert.AreEqual(Quaternion.identity, block.transform.rotation);
            yield return null;
            Assert.IsTrue(session.State.TryGrow(LifeAge.Adult, "elder_no_mouse"));
            Assert.IsFalse(mouse.TryBeginDrag(block));
        }
        [UnityTest] public IEnumerator WallCrossingAndInvalidDropsRollBackButAPathAroundTheWallWorks()
        {
            var block = Block(Vector3.right * 4); Vector3 start = block.transform.position;
            Cube("BlockingWall", Vector3.right * 6, new Vector3(.2f, 3, 2)); session.State.Acquire(mouse.itemId);
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsFalse(mouse.UpdateDrag(origin + Vector3.right * 8), "A clear endpoint cannot tunnel through the wall.");
            Assert.IsFalse(mouse.TryRelease()); Assert.AreEqual(start, block.transform.position);
            yield return null;
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(4, 3, 0)));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(8, 3, 0)));
            Assert.IsTrue(mouse.UpdateDrag(origin + new Vector3(8, 0, 0)));
            Assert.IsTrue(mouse.TryRelease()); Assert.AreEqual(origin + Vector3.right * 8, block.transform.position);
        }
        [UnityTest] public IEnumerator PlayerIsProtectedEvenOutsideObstacleMaskAndRoomReturnCancelsPreview()
        {
            var block = Block(Vector3.right * 4); Vector3 start = block.transform.position;
            session.State.Acquire(mouse.itemId); mouse.obstacleMask = 0;
            Assert.IsTrue(mouse.TryBeginDrag(block)); Assert.IsFalse(mouse.UpdateDrag(origin));
            Assert.IsFalse(mouse.TryRelease()); Assert.AreEqual(start, block.transform.position);
            yield return null;
            Assert.IsTrue(mouse.TryBeginDrag(block)); Assert.IsTrue(mouse.UpdateDrag(origin + Vector3.right * 6));
            session.State.Mode = WorldMode.Room; mouse.Tick();
            Assert.IsFalse(mouse.IsDragging); Assert.AreEqual(start, block.transform.position); Assert.IsFalse(mouse.TryRelease());
        }
        [UnityTest] public IEnumerator OptionalSlotsStillRecheckDynamicObstructionsAtRelease()
        {
            var block = Block(Vector3.right * 4); session.State.Acquire(mouse.itemId);
            var slot = new GameObject("ValidGapSlot"); slot.transform.SetParent(fixture.transform); slot.transform.position = origin + Vector3.right * 7;
            block.placementSlots = new[] { slot.transform };
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + Vector3.right * 6), "Clear space outside a slot is a valid destination.");
            Assert.IsTrue(mouse.UpdateDrag(origin + Vector3.right * 7.1f)); Assert.AreEqual(slot.transform.position, mouse.PreviewPosition);
            Cube("NewBlocker", Vector3.right * 7, Vector3.one);
            Assert.IsFalse(mouse.TryRelease()); Assert.AreEqual(origin + Vector3.right * 4, block.transform.position);
            yield return null;
        }
        private Transform Slot(string name, Vector3 offset)
        {
            var slot = new GameObject(name).transform; slot.SetParent(fixture.transform);
            slot.position = origin + offset; return slot;
        }
        [UnityTest] public IEnumerator PointerOffsetCanSnapToTheOptionalSlot()
        {
            var block = Block(new Vector3(4, .6f, 0)); session.State.Acquire(mouse.itemId);
            var slot = Slot("LegalMinimumHeightSlot", Vector3.right * 7);
            block.placementSlots = new[] { slot }; block.slotTolerance = .4f;
            Vector3 requested = slot.position + new Vector3(.1f, -.08f, 0);
            Assert.Less(Vector3.Distance(requested, slot.position), block.slotTolerance);
            Vector3 resolved;
            Assert.IsTrue(block.ResolvePlacement(requested, out resolved),
                "Optional snapping accepts a nearby pointer offset.");
            Assert.AreEqual(slot.position, resolved);
            Vector3 scale = block.transform.localScale;
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(requested), "The legal snapped path and endpoint are clear.");
            Assert.AreEqual(slot.position, mouse.PreviewPosition);
            Assert.IsTrue(mouse.TryRelease()); Assert.AreEqual(slot.position, block.transform.position);
            Assert.AreEqual(scale, block.transform.localScale);
            yield return null;
        }
        [UnityTest] public IEnumerator SnappingToAClearSlotCannotCrossAWallAlongTheDragPath()
        {
            var block = Block(Vector3.right * 4); session.State.Acquire(mouse.itemId);
            Vector3 source = block.transform.position;
            var slot = Slot("ClearSlotBeyondWall", Vector3.right * 8);
            block.placementSlots = new[] { slot };
            var wall = Cube("WallBeforeSnapSlot", Vector3.right * 6, new Vector3(.2f, 3f, 2f)).GetComponent<Collider>();
            Physics.SyncTransforms();
            Assert.IsFalse(wall.bounds.Intersects(new Bounds(slot.position, block.solid.bounds.size)),
                "The destination itself is clear; only the swept path intersects this wall.");
            Vector3 requested = slot.position + new Vector3(.1f, .08f, 0), resolved;
            Assert.IsTrue(block.ResolvePlacement(requested, out resolved)); Assert.AreEqual(slot.position, resolved);
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsFalse(mouse.UpdateDrag(requested), "A legal snap must still validate the path to it.");
            Assert.IsFalse(mouse.PreviewValid); Assert.IsFalse(mouse.TryRelease());
            Assert.AreEqual(source, block.transform.position, "A blocked snap must preserve the original solid.");
            // Removing just that wall proves the same slot was otherwise usable.
            wall.enabled = false; Physics.SyncTransforms(); yield return null;
            Assert.IsTrue(mouse.TryBeginDrag(block)); Assert.IsTrue(mouse.UpdateDrag(requested));
            Assert.IsTrue(mouse.TryRelease()); Assert.AreEqual(slot.position, block.transform.position);
        }
        [UnityTest] public IEnumerator SlotsOnAnotherPlaneDoNotRestrictFreePlacementOrHideAValidSnap()
        {
            var block = Block(Vector3.right * 4); session.State.Acquire(mouse.itemId);
            var invalid = Slot("SlotOnAnotherPlane", new Vector3(8, 0, 1));
            block.placementSlots = new[] { invalid }; block.slotTolerance = .4f;
            Vector3 requested = origin + Vector3.right * 7.85f, resolved;
            Assert.IsTrue(block.ResolvePlacement(requested, out resolved)); Assert.AreEqual(requested, resolved);
            Assert.IsTrue(mouse.TryBeginDrag(block)); Assert.IsTrue(mouse.UpdateDrag(requested));
            Assert.IsTrue(mouse.TryRelease()); Assert.AreEqual(requested, block.transform.position);
            yield return null;
            var valid = Slot("SlightlyFartherLegalSlot", Vector3.right * 7.6f);
            block.placementSlots = new[] { valid, invalid };
            Assert.Greater(Vector2.Distance(requested, valid.position), Vector2.Distance(requested, invalid.position));
            Assert.IsTrue(block.ResolvePlacement(requested, out resolved),
                "A closer invalid slot must not hide another legal slot within tolerance.");
            Assert.AreEqual(valid.position, resolved);
            Assert.IsTrue(mouse.TryBeginDrag(block)); Assert.IsTrue(mouse.UpdateDrag(requested));
            Assert.IsTrue(mouse.TryRelease()); Assert.AreEqual(valid.position, block.transform.position);
        }
        [UnityTest] public IEnumerator FreePlacementCanLeaveFormerBoundsAndPlayerRadiusThenBeDraggedAgain()
        {
            var block = Block(Vector3.right * 4); session.State.Acquire(mouse.itemId);
            block.placementSlots = new[] { Slot("OptionalSlot", Vector3.right * 7) };
            Vector3 destination = origin + new Vector3(30, 4, 0);
            Assert.IsTrue(mouse.TryBeginDrag(block)); Assert.IsTrue(mouse.UpdateDrag(destination));
            Assert.IsTrue(mouse.TryRelease()); Assert.AreEqual(destination, block.transform.position);
            yield return null;
            Assert.IsTrue(mouse.TryBeginDrag(block), "A moved block remains draggable beyond the old player radius.");
            destination += new Vector3(2, 1, 0);
            Assert.IsTrue(mouse.UpdateDrag(destination)); Assert.IsTrue(mouse.TryRelease());
            Assert.AreEqual(destination, block.transform.position);
        }
        [UnityTest] public IEnumerator DisablingSnapAllowsExactFreePlacementEvenBesideAnOptionalSlot()
        {
            var block = Block(Vector3.right * 4); session.State.Acquire(mouse.itemId);
            var slot = Slot("OptionalSlot", Vector3.right * 7); block.placementSlots = new[] { slot };
            Vector3 requested = slot.position + Vector3.left * .15f;
            Assert.IsTrue(mouse.TryBeginDrag(block)); Assert.IsTrue(mouse.UpdateDrag(requested, false));
            Assert.AreEqual(requested, mouse.PreviewPosition); Assert.IsTrue(mouse.TryRelease());
            Assert.AreEqual(requested, block.transform.position);
            yield return null;
            block.snapToSlots = false; requested = slot.position + Vector3.right * .1f;
            Assert.IsTrue(mouse.TryBeginDrag(block)); Assert.IsTrue(mouse.UpdateDrag(requested));
            Assert.IsTrue(mouse.TryRelease()); Assert.AreEqual(requested, block.transform.position);
        }
        [UnityTest] public IEnumerator AssistedDownwardSnapRejectsWallsOnBothTheHorizontalAndVerticalLegs()
        {
            var block = Block(new Vector3(4, 1.2f, 0)); session.State.Acquire(mouse.itemId);
            Vector3 source = block.transform.position;
            var slot = Slot("LowerSlotBeyondBarrier", new Vector3(8, -1.2f, 0));
            block.placementSlots = new[] { slot };
            Vector3 requested = slot.position + new Vector3(.1f, .08f, 0), resolved;
            Assert.IsTrue(block.ResolvePlacement(requested, out resolved)); Assert.AreEqual(slot.position, resolved);
            var verticalWall = Cube("WallAcrossHorizontalSnapLeg", Vector3.right * 6,
                new Vector3(.2f, 6f, 2f)).GetComponent<Collider>();
            Physics.SyncTransforms();
            Assert.IsFalse(verticalWall.bounds.Intersects(new Bounds(slot.position, block.solid.bounds.size)));
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsFalse(mouse.UpdateDrag(requested),
                "Horizontal-then-down assistance must not move through the wall on its first leg.");
            Assert.IsFalse(mouse.TryRelease()); Assert.AreEqual(source, block.transform.position);
            verticalWall.enabled = false; Physics.SyncTransforms(); yield return null;

            var horizontalWall = Cube("WallAcrossVerticalSnapLeg", Vector3.right * 8,
                new Vector3(3f, .2f, 2f)).GetComponent<Collider>();
            Physics.SyncTransforms();
            Assert.IsFalse(horizontalWall.bounds.Intersects(new Bounds(slot.position, block.solid.bounds.size)),
                "The lower destination remains clear beneath this barrier.");
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsFalse(mouse.UpdateDrag(requested),
                "A clear horizontal leg must not permit the second leg to descend through a solid shelf.");
            Assert.IsFalse(mouse.TryRelease()); Assert.AreEqual(source, block.transform.position);
            horizontalWall.enabled = false; Physics.SyncTransforms(); yield return null;
            Assert.IsTrue(mouse.TryBeginDrag(block)); Assert.IsTrue(mouse.UpdateDrag(requested));
            Assert.IsTrue(mouse.TryRelease()); Assert.AreEqual(slot.position, block.transform.position);
        }
        private AdultBookProjection Book()
        {
            var station = new GameObject("RoomBookStation"); station.transform.SetParent(fixture.transform);
            var model = Cube("RoomBook", new Vector3(0, 0, -30), new Vector3(.8f, .1f, .5f));
            var ramp = Cube("ProjectedBookRamp", new Vector3(0, 8, 0), new Vector3(6, .3f, 1.5f));
            var book = station.AddComponent<AdultBookProjection>(); book.session = session; book.roomBook = model.transform;
            book.projectedPlatform = ramp.transform; book.solid = ramp.GetComponent<BoxCollider>();
            book.minAngle = 0; book.maxAngle = 35; return book;
        }
        [UnityTest] public IEnumerator BookAnglePreviewCommitsMatchingCollisionAndSurvivesModeSwitches()
        {
            var book = Book(); session.State.Mode = WorldMode.Room;
            Assert.IsFalse(book.TryBeginAdjustment()); session.State.Acquire("book");
            Assert.IsTrue(book.TryBeginAdjustment()); Assert.IsFalse(session.RoomInputActive);
            Assert.IsFalse(book.solid.enabled); Assert.IsTrue(book.TrySetAngle(20)); Assert.IsTrue(book.PreviewValid);
            Assert.AreEqual(Quaternion.identity, book.projectedPlatform.rotation, "Preview does not mutate the committed collider.");
            Assert.IsTrue(book.TryCommit()); Assert.IsTrue(book.IsProjected); Assert.IsTrue(book.solid.enabled);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(0, 0, 20), book.projectedPlatform.rotation), .01f);
            Assert.AreSame(book.projectedPlatform, book.solid.transform); Assert.IsTrue(session.RoomInputActive);
            session.State.Mode = WorldMode.Side; book.Tick(1); Assert.IsTrue(book.solid.enabled);
            session.State.Mode = WorldMode.Room; Assert.IsTrue(book.TryBeginAdjustment());
            Assert.IsTrue(book.TrySetLight(false)); Assert.IsTrue(book.TryCommit()); Assert.IsFalse(book.solid.enabled);
            Assert.IsFalse(book.projectedPlatform.GetComponent<Renderer>().enabled);
            yield return null;
        }
        [UnityTest] public IEnumerator InvalidBookProjectionKeepsPreviousStateAndModeExitCancelsAdjustment()
        {
            var book = Book(); session.State.Mode = WorldMode.Room; session.State.Acquire("book");
            Assert.IsTrue(book.TryBeginAdjustment()); Assert.IsTrue(book.TrySetAngle(10)); Assert.IsTrue(book.TryCommit());
            Quaternion committed = book.projectedPlatform.rotation;
            Cube("ProjectionObstruction", new Vector3(0, 8, 0), Vector3.one);
            Assert.IsTrue(book.TryBeginAdjustment()); Assert.IsTrue(book.TrySetAngle(30)); Assert.IsFalse(book.PreviewValid);
            Assert.IsFalse(book.TryCommit()); Assert.AreEqual(committed, book.projectedPlatform.rotation);
            session.State.Mode = WorldMode.Side; book.Tick(0);
            Assert.IsFalse(book.IsAdjusting); Assert.IsTrue(book.solid.enabled); Assert.AreEqual(committed, book.projectedPlatform.rotation);
            yield return null;
        }
        [UnityTest] public IEnumerator WorkDocumentsAcquireRequiresItsConfiguredSuitcase()
        {
            var prop = Cube("WorkDocuments", new Vector3(0, 0, -30), Vector3.one).AddComponent<LabInteractable>();
            prop.session = session; prop.kind = InteractionKind.Acquire; prop.itemId = "work_documents";
            prop.requiredItemId = "suitcase"; prop.ageMask = 4; session.State.Mode = WorldMode.Room;
            Assert.IsFalse(prop.Interact(session.checkpoints.interactor)); Assert.IsFalse(session.State.CanUse(prop.itemId));
            session.State.Acquire("suitcase"); Assert.IsTrue(prop.Interact(session.checkpoints.interactor));
            Assert.IsTrue(session.State.CanUse(prop.itemId)); yield return null;
        }
    }
}
