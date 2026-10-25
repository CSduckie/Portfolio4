using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultSceneMousePrefabPlayTests
    {
        private static readonly string[] Names = { "MouseBlock_01", "MouseBlock_02", "MouseBlock_03" };
        private static readonly Vector3[] Sizes =
        { new Vector3(2.7f, 1.1f, 2), new Vector3(.95f, 1.2f, 2), new Vector3(1.4f, 1.1f, 2) };
        private static readonly Vector3[] Homes =
        { new Vector3(227.25f, .56f, 40), new Vector3(242.25f, .61f, 40), new Vector3(259.25f, 3.86f, 40) };
        private static readonly Vector3[] Minimums =
        { new Vector3(224, -1.5f, 38.5f), new Vector3(238.5f, -1.5f, 38.5f), new Vector3(257, -1.5f, 38.5f) };
        private static readonly Vector3[] Maximums =
        { new Vector3(236, 5.5f, 41.5f), new Vector3(248.5f, 6, 41.5f), new Vector3(271, 7, 41.5f) };
        private GameSession session;
        private AdultMouseController mouse;
        private AdultDraggableBlock[] blocks;
        private AreaSnapshot[] areas;

        private sealed class AreaSnapshot
        {
            private readonly BoxCollider area;
            private readonly Matrix4x4 world;
            private readonly Vector3 center, size;
            internal AreaSnapshot(BoxCollider source)
            { area = source; world = area.transform.localToWorldMatrix; center = area.center; size = area.size; }
            internal void AssertUnchanged(string context)
            {
                Assert.IsNotNull(area, context);
                Assert.AreEqual(center, area.center, context + ": area center moved");
                Assert.AreEqual(size, area.size, context + ": area dimensions changed");
                Matrix4x4 actual = area.transform.localToWorldMatrix;
                for (int row = 0; row < 4; row++)
                    for (int column = 0; column < 4; column++)
                        Assert.AreEqual(world[row, column], actual[row, column], .0001f,
                            context + ": the region followed its draggable block");
            }
        }

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            mouse = session.adultMouse;
            Assert.IsNotNull(mouse); Assert.IsTrue(mouse.isActiveAndEnabled);
            var active = Object.FindObjectsByType<AdultDraggableBlock>(FindObjectsSortMode.None)
                .Where(value => value.gameObject.scene == session.gameObject.scene && value.gameObject.activeInHierarchy).ToArray();
            Assert.AreEqual(3, active.Length, "Migration must replace the existing three blocks without leaving copies behind.");
            blocks = Names.Select(name => active.Single(value => value.name == name)).ToArray();
            foreach (var block in blocks) Assert.IsNotNull(block.movementBounds, block.name);
            areas = blocks.Select(block => new AreaSnapshot(block.movementBounds)).ToArray();
            Physics.SyncTransforms();
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (mouse != null) mouse.CancelDrag();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }

        private void StandBeside(int index)
        {
            var feet = index == 0 ? new Vector3(224, .06f, 40) :
                index == 1 ? new Vector3(239, .06f, 40) : new Vector3(264.2f, 1.56f, 40);
            session.side.Teleport(feet);
            for (int i = 0; i < 120 && !session.side.Grounded; i++) session.side.Tick(0, false, .01f);
            Assert.IsTrue(session.side.Grounded, "The scene fixture needs real flooring beside " + blocks[index].name);
            Assert.AreNotSame(blocks[index].solid, session.side.SupportCollider);
        }

        private void TakeTheActualRoomMouse()
        {
            Assert.IsFalse(session.State.CanUse(mouse.itemId), "The fixture must not inject ownership into inventory.");
            session.CompleteTransition(WorldMode.Side);
            StandBeside(0);
            Assert.IsFalse(mouse.TryBeginDrag(blocks[0]), "A prefab instance still requires the mouse item.");
            session.CompleteTransition(WorldMode.Room);
            var pickup = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.gameObject.scene == session.gameObject.scene &&
                    value.kind == InteractionKind.Acquire && value.itemId == mouse.itemId);
            var solid = pickup.GetComponent<Collider>();
            Assert.IsNotNull(solid); Assert.IsTrue(solid.enabled);
            Vector3 target = solid.bounds.center;
            var actor = session.room.GetComponent<CharacterController>();
            float eyeHeight = Mathf.Max(1.2f, session.room.view.position.y - session.room.transform.position.y);
            actor.enabled = false;
            session.room.transform.SetPositionAndRotation(new Vector3(target.x, .06f, target.z - 1.2f), Quaternion.identity);
            actor.enabled = true; Physics.SyncTransforms(); actor.Move(Vector3.down * .15f);
            Assert.IsTrue(actor.isGrounded);
            Vector3 eye = session.room.transform.position + Vector3.up * eyeHeight;
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(target - eye));
            RaycastHit hit;
            var user = session.checkpoints.interactor;
            Assert.IsTrue(Physics.Raycast(user.view.transform.position, user.view.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(pickup, hit.collider.GetComponentInParent<LabInteractable>(),
                "The physical mouse pickup must be visible to the normal room interaction ray.");
            Assert.IsTrue(pickup.Interact(user), session.Message);
            Assert.IsTrue(session.State.CanUse(mouse.itemId));
            Assert.IsFalse(solid.enabled, "The collected room item must disappear through its real refresh lifecycle.");
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(session.SideRunning);
        }

        [UnityTest] public IEnumerator AllThreeRuntimeBlocksPreserveAuthoredGeometryRegionsAndUniqueRegistration()
        {
            Assert.AreEqual(3, mouse.targets.Length, "The target registry must not keep stale originals or duplicates.");
            Assert.AreEqual(3, blocks.Select(block => block.movementBounds.GetInstanceID()).Distinct().Count());
            for (int i = 0; i < blocks.Length; i++)
            {
                var block = blocks[i]; var area = block.movementBounds;
                Assert.IsTrue(block.isActiveAndEnabled); Assert.AreSame(session, block.session);
                Assert.AreEqual(1, mouse.targets.Count(target => target == block));
                Assert.Less(Vector3.Distance(Sizes[i], block.solid.size), .0001f, block.name + ": original dimensions changed");
                Assert.Less(Vector3.Distance(Homes[i], block.transform.position), .0001f, block.name + ": initial pose changed");
                Assert.Less(Vector3.Distance(Homes[i], block.HomePosition), .0001f, block.name + ": Awake recorded the wrong home");
                Assert.AreEqual(Vector3.one, block.transform.localScale);
                Assert.Less(Quaternion.Angle(Quaternion.identity, block.transform.rotation), .001f);
                Assert.AreSame(block.transform, block.solid.transform);
                Assert.IsTrue(block.solid.enabled); Assert.IsFalse(block.solid.isTrigger);
                Assert.AreEqual("MovementBounds", area.name);
                Assert.IsTrue(area.isTrigger); Assert.IsTrue(area.enabled);
                Assert.AreEqual(2, area.gameObject.layer, "Area geometry must not intercept the selection ray.");
                Assert.AreSame(block.transform.parent, area.transform.parent);
                Assert.IsFalse(area.transform.IsChildOf(block.transform));
                Assert.Less(Vector3.Distance(Minimums[i], area.bounds.min), .001f, block.name + ": unexpected region minimum");
                Assert.Less(Vector3.Distance(Maximums[i], area.bounds.max), .001f, block.name + ": unexpected region maximum");
                Assert.IsTrue(block.IsWithinMovementBounds(block.HomePosition, block.transform.rotation));
                Assert.AreEqual(1, block.placementSlots.Length, "The authored recess/stair slot must survive conversion.");
                Assert.IsTrue(block.snapToSlots);
                foreach (var slot in block.placementSlots)
                {
                    Assert.IsNotNull(slot);
                    Assert.IsTrue(block.IsWithinMovementBounds(slot.position, block.transform.rotation),
                        block.name + ": the whole block must fit at its authored slot");
                }
                areas[i].AssertUnchanged(block.name);
            }
            yield return null;
        }

        [UnityTest] public IEnumerator ActualRoomPickupUnlocksTheSceneInstancesAndOutsideDropsRollBackWithoutMovingTheirAreas()
        {
            TakeTheActualRoomMouse();
            for (int i = 0; i < blocks.Length; i++)
            {
                yield return null;
                StandBeside(i);
                var block = blocks[i]; Vector3 source = block.transform.position;
                Vector3 outside = new Vector3(Maximums[i].x + block.solid.bounds.extents.x + .5f, source.y, source.z);
                Assert.IsFalse(block.IsWithinMovementBounds(outside, block.transform.rotation));
                Assert.IsTrue(mouse.TryBeginDrag(block), block.name + ": the acquired mouse should unlock this existing prefab instance");
                Assert.IsFalse(mouse.UpdateDrag(outside, false));
                Assert.IsTrue(mouse.PreviewOutsideMovementBounds);
                StringAssert.Contains("Outside movement area", mouse.Prompt);
                Assert.AreEqual(source, block.transform.position, "An invalid preview cannot move the source solid.");
                Assert.IsFalse(mouse.TryRelease());
                Assert.AreEqual(source, block.transform.position);
                Assert.IsFalse(block.HasBeenPlaced); Assert.IsFalse(mouse.IsDragging);
                areas[i].AssertUnchanged(block.name + " after invalid release");
                Assert.AreEqual(1, mouse.targets.Count(value => value == block));
            }
        }

        private IEnumerator DragAndLand(int index, params Vector3[] points)
        {
            yield return null;
            var block = blocks[index];
            Vector3 source = block.transform.position, size = block.solid.size, scale = block.transform.localScale;
            Quaternion rotation = block.transform.rotation;
            Assert.IsTrue(mouse.TryBeginDrag(block), block.name + ": same landed instance must be draggable again");
            foreach (Vector3 point in points)
            {
                Assert.IsTrue(block.IsWithinMovementBounds(point, rotation), block.name + ": authored route lies outside its region at " + point);
                Assert.IsTrue(mouse.UpdateDrag(point), block.name + ": collision or area rejected route point " + point + "; " + mouse.Prompt);
                Assert.AreEqual(source, block.transform.position, "Only the outline moves until release.");
            }
            Assert.IsTrue(mouse.TryRelease(), block.name + ": valid route failed its final checks");
            Assert.IsTrue(block.HasBeenPlaced);
            for (int i = 0; i < 350 && !block.IsSettled; i++)
            {
                block.TickGravity(.01f);
                session.side.Tick(0, false, .01f);
            }
            Assert.IsTrue(block.IsSettled, block.name + ": the real gravity controller did not land at " + block.transform.position);
            Assert.IsFalse(block.RecoveryPending);
            Assert.IsNotNull(block.SupportCollider, block.name + ": settling requires real terrain support");
            Assert.AreEqual(points[points.Length - 1].x, block.transform.position.x, .015f);
            Assert.AreEqual(block.SupportCollider.bounds.max.y + block.groundClearance, block.solid.bounds.min.y, .02f,
                block.name + ": the block must settle on top of the authored support");
            Assert.AreEqual(source.z, block.transform.position.z, .001f);
            Assert.AreEqual(size, block.solid.size); Assert.AreEqual(scale, block.transform.localScale); Assert.AreEqual(rotation, block.transform.rotation);
            Assert.IsTrue(block.IsWithinMovementBounds(block.transform.position, rotation));
            areas[index].AssertUnchanged(block.name + " after drag and gravity");
            Assert.AreEqual(1, mouse.targets.Count(value => value == block));
        }

        [UnityTest] public IEnumerator AllThreeMigratedInstancesKeepTheirRepeatedRecessAndStairRoutesAfterRealLanding()
        {
            TakeTheActualRoomMouse();
            int respawns = session.checkpoints.RespawnCount;
            var original = blocks.ToArray();
            StandBeside(0);
            yield return DragAndLand(0, new Vector3(227.85f, .7f, 40));
            yield return DragAndLand(0, new Vector3(230.25f, .56f, 40), new Vector3(230.25f, -.55f, 40));
            yield return DragAndLand(0, new Vector3(230.25f, .56f, 40), new Vector3(227.85f, .7f, 40));
            yield return DragAndLand(0, new Vector3(230.25f, .56f, 40), new Vector3(230.25f, -.55f, 40));
            StandBeside(1);
            yield return DragAndLand(1, new Vector3(240.3f, .8f, 40));
            yield return DragAndLand(1, new Vector3(240.3f, 4.5f, 40),
                new Vector3(246, 4.5f, 40), new Vector3(246, 1.61f, 40));
            StandBeside(2);
            yield return DragAndLand(2, new Vector3(265.8f, 3.86f, 40));
            yield return DragAndLand(2, new Vector3(269, -.54f, 40));
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount, "A hidden respawn cannot substitute for a valid mouse path.");
            for (int i = 0; i < blocks.Length; i++)
            {
                Assert.AreSame(original[i], blocks[i]);
                Assert.AreEqual(Sizes[i], blocks[i].solid.size);
                areas[i].AssertUnchanged(blocks[i].name + " final");
            }
            Assert.AreEqual(3, Object.FindObjectsByType<AdultDraggableBlock>(FindObjectsSortMode.None)
                .Count(value => value.gameObject.scene == session.gameObject.scene && value.gameObject.activeInHierarchy));
        }
    }
}
