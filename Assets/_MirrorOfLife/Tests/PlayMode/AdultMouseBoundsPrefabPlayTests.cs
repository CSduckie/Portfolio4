using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultMouseBoundsPrefabPlayTests
    {
        private const string PrefabPath = "Assets/_MirrorOfLife/Prefabs/Levels/Level03/PF_MouseDraggableBlock.prefab";
        private Vector3 origin;
        private GameSession session;
        private AdultMouseController mouse;
        private AdultDraggableBlock block;
        private AdultDraggableBlock[] authoredTargets;
        private GameObject fixture, instance;
        private BoxCollider floor;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            mouse = session.adultMouse;
            Assert.IsNotNull(mouse);
            Assert.IsTrue(mouse.isActiveAndEnabled);
            authoredTargets = mouse.targets.ToArray();
            Assert.GreaterOrEqual(authoredTargets.Length, 3, "Exercise the existing scene's nonempty serialized target list.");
            session.State.Acquire(mouse.itemId);
            origin = new Vector3(1500f, 8f, 40f);
            fixture = new GameObject("AdultMouseBoundsPrefabFixture");
            floor = Cube("LandingFloorBelowTheDragArea", origin + new Vector3(5, -6.05f, 0),
                new Vector3(60, .1f, 8)).GetComponent<BoxCollider>();
            session.side.Teleport(origin + new Vector3(-12, -5.94f, 0));
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, .01f);
            Assert.IsTrue(session.side.Grounded);
            block = InstantiatePrefab(origin, out instance);
            origin = block.transform.position;
            yield return null;
            Assert.AreSame(session, block.session, "Prefab instances must discover the scene session without manual wiring.");
            Assert.AreEqual(1, mouse.targets.Count(value => value == block));
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (mouse != null) mouse.CancelDrag();
            if (fixture != null) Object.Destroy(fixture);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            yield return null;
        }

        private AdultDraggableBlock InstantiatePrefab(Vector3 position, out GameObject result)
        {
            GameObject asset = null;
#if UNITY_EDITOR
            asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#else
            Assert.Ignore("This authored-prefab test requires the Unity Editor asset database.");
#endif
            Assert.IsNotNull(asset, "Create and save the actual reusable mouse-block prefab before running this suite.");
            result = Object.Instantiate(asset, position, Quaternion.identity, fixture.transform);
            var value = result.GetComponentInChildren<AdultDraggableBlock>(true);
            Assert.IsNotNull(value);
            Assert.IsNotNull(value.solid);
            Assert.IsNotNull(value.movementBounds, "The prefab must retain its own editable area reference.");
            return value;
        }

        private GameObject Cube(string name, Vector3 position, Vector3 size)
        {
            var value = GameObject.CreatePrimitive(PrimitiveType.Cube);
            value.name = name; value.transform.SetParent(fixture.transform, false);
            value.transform.position = position; value.transform.localScale = size;
            return value;
        }

        private Transform Slot(Vector3 position)
        {
            var value = new GameObject("OptionalSlot").transform;
            value.SetParent(fixture.transform, false); value.position = position;
            return value;
        }

        private void ConfigureUnitBlock(Vector3 areaSize)
        {
            block.solid.size = Vector3.one; block.solid.center = Vector3.zero;
            block.transform.localScale = Vector3.one;
            var area = block.movementBounds;
            area.transform.position = block.transform.position;
            area.transform.localRotation = Quaternion.identity;
            area.transform.localScale = Vector3.one;
            area.center = Vector3.zero; area.size = areaSize;
            block.placementSlots = new Transform[0]; block.snapToSlots = true;
            Physics.SyncTransforms();
        }

        private void Place(Vector3 destination)
        {
            Assert.IsTrue(mouse.TryBeginDrag(block), "Could not begin dragging the prefab at " + block.transform.position);
            Assert.IsTrue(mouse.UpdateDrag(destination), "Rejected clear bounded placement at " + destination);
            Assert.IsTrue(mouse.TryRelease(), "Release must repeat the same bounds and collision validation.");
        }

        private static Vector3 ColliderCenterOffset(BoxCollider solid, Quaternion rotation)
        { return rotation * Vector3.Scale(solid.center, solid.transform.lossyScale); }

        [UnityTest] public IEnumerator AuthoredPrefabRegistersIntoExistingTargetsAndItsSeparateAreaDoesNotFollowTheBlock()
        {
            var area = block.movementBounds;
            Assert.IsTrue(area.isTrigger, "The editable area must not become a physical wall or floor.");
            Assert.AreEqual(new Vector3(12, 8, 4), area.size);
            Assert.AreEqual(new Vector3(0, 2, 0), area.center);
            Assert.AreEqual(new Vector3(0, .56f, 0), block.transform.localPosition);
            Assert.AreEqual(block.transform.position, block.HomePosition, "Awake must capture the instantiated world position.");
            Assert.AreSame(block.transform.parent, area.transform.parent, "Block and movement area must be siblings.");
            Assert.AreNotSame(block.transform, area.transform);
            Assert.IsFalse(area.transform.IsChildOf(block.transform));
            Assert.AreSame(block.transform, block.solid.transform);
            foreach (var existing in authoredTargets) Assert.Contains(existing, mouse.targets);
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(block.solid.bounds.center - Vector3.forward * 10, Vector3.forward,
                out hit, 20, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(block.solid, hit.collider, "The area trigger must not intercept a normal selection ray.");

            GameObject secondInstance;
            var second = InstantiatePrefab(origin + Vector3.right * 20, out secondInstance);
            yield return null;
            Assert.AreEqual(1, mouse.targets.Count(value => value == block));
            Assert.AreEqual(1, mouse.targets.Count(value => value == second));
            Assert.AreSame(session, second.session);
            Assert.AreNotSame(area, second.movementBounds, "Each prefab copy needs its own independently editable region.");
            Assert.IsTrue(second.movementBounds.transform.IsChildOf(secondInstance.transform));
            Vector3 areaPosition = area.transform.position, areaScale = area.transform.lossyScale;
            Quaternion areaRotation = area.transform.rotation;
            Vector3 secondPosition = second.transform.position;
            Vector3 destination = block.transform.position + new Vector3(2, .5f, 0);
            Place(destination);
            Assert.AreEqual(destination, block.transform.position);
            block.TickGravity(.1f);
            Assert.AreEqual(areaPosition, area.transform.position);
            Assert.AreEqual(areaScale, area.transform.lossyScale);
            Assert.AreEqual(areaRotation, area.transform.rotation);
            Assert.AreEqual(secondPosition, second.transform.position);
            Assert.IsTrue(second.IsWithinMovementBounds(secondPosition, second.transform.rotation));
        }

        [UnityTest] public IEnumerator RotatedScaledOffsetAreaContainsTheEntireBlockInsteadOfOnlyItsCenterOrWorldAabb()
        {
            ConfigureUnitBlock(new Vector3(8, 6, 4));
            var area = block.movementBounds;
            area.transform.localRotation = Quaternion.Euler(0, 0, 37);
            area.transform.localScale = new Vector3(1.2f, .8f, 1.4f);
            area.center = new Vector3(.4f, -.3f, .2f);
            block.solid.size = new Vector3(2, 1, 1);
            block.solid.center = new Vector3(.3f, -.2f, .1f);
            block.transform.localScale = new Vector3(1.3f, .8f, 1.1f);
            Quaternion rotation = area.transform.rotation * Quaternion.Euler(0, 0, 25);
            Vector3 offset = ColliderCenterOffset(block.solid, rotation);
            Vector3 centered = area.transform.TransformPoint(area.center) - offset;
            Assert.IsTrue(block.IsWithinMovementBounds(centered, rotation));

            // Work out the physical box's furthest local X corner independently
            // so exact edge contact remains accepted under rotation and scale.
            float rightExtent = 0;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 localCorner = block.solid.center + Vector3.Scale(block.solid.size * .5f, new Vector3(x, y, z));
                        Vector3 world = centered + rotation * Vector3.Scale(localCorner, block.transform.lossyScale);
                        rightExtent = Mathf.Max(rightExtent, area.transform.InverseTransformPoint(world).x - area.center.x);
                    }
            Vector3 localCenter = area.center + Vector3.right * (area.size.x * .5f - rightExtent - .002f);
            Vector3 almostTouching = area.transform.TransformPoint(localCenter) - offset;
            Assert.IsTrue(block.IsWithinMovementBounds(almostTouching, rotation), "A fully contained box near the true oriented edge is valid.");
            Vector3 crossing = area.transform.TransformPoint(localCenter + Vector3.right * .04f) - offset;
            Assert.IsFalse(block.IsWithinMovementBounds(crossing, rotation), "A single corner crossing must be rejected even though the center remains inside.");
            Vector3 nearCorner = area.transform.TransformPoint(area.center + new Vector3(area.size.x * .5f - .01f, 0, 0)) - offset;
            Assert.IsFalse(block.IsWithinMovementBounds(nearCorner, rotation));
            Physics.SyncTransforms();
            Vector3 aabbCorner = new Vector3(area.bounds.max.x - .03f, area.bounds.max.y - .03f, area.bounds.center.z);
            Assert.IsTrue(area.bounds.Contains(aabbCorner));
            Assert.IsFalse(block.IsWithinMovementBounds(aabbCorner - offset, rotation), "The enclosing world AABB is not the permitted oriented region.");
            yield return null;
        }

        [UnityTest] public IEnumerator AssignedDisabledAreasStillRestrictWhileNullIsFreeAndMalformedOrSelfMovingAreasReject()
        {
            ConfigureUnitBlock(new Vector3(6, 4, 4));
            var area = block.movementBounds;
            Vector3 outside = origin + Vector3.right * 20;
            area.enabled = false;
            Assert.IsTrue(block.IsWithinMovementBounds(origin, Quaternion.identity));
            Assert.IsFalse(block.IsWithinMovementBounds(outside, Quaternion.identity));
            area.gameObject.SetActive(false);
            Assert.IsTrue(block.IsWithinMovementBounds(origin, Quaternion.identity));
            Assert.IsFalse(block.IsWithinMovementBounds(outside, Quaternion.identity));
            area.gameObject.SetActive(true); area.enabled = true;
            area.size = Vector3.zero;
            Assert.IsFalse(block.IsWithinMovementBounds(origin, Quaternion.identity));
            area.size = new Vector3(6, 4, 4);
            Assert.IsFalse(block.IsWithinMovementBounds(new Vector3(float.NaN, 0, 40), Quaternion.identity));
            block.movementBounds = block.solid;
            Assert.IsFalse(block.IsWithinMovementBounds(origin, Quaternion.identity), "The moving solid cannot define its own fixed area.");
            var child = new GameObject("InvalidMovingChildArea"); child.transform.SetParent(block.transform, false);
            var childArea = child.AddComponent<BoxCollider>(); childArea.isTrigger = true; childArea.size = Vector3.one * 20;
            block.movementBounds = childArea;
            Assert.IsFalse(block.IsWithinMovementBounds(origin, Quaternion.identity), "A descendant area would move with the block.");
            block.movementBounds = null;
            Assert.IsTrue(block.IsWithinMovementBounds(outside, Quaternion.identity), "Legacy unbounded blocks retain free placement.");
            block.movementBounds = area;
            yield return null;
        }

        [UnityTest] public IEnumerator OutOfBoundsSnapFallsBackToTheValidPointerAndShiftCannotBypassTheArea()
        {
            ConfigureUnitBlock(new Vector3(6, 8, 4));
            block.slotTolerance = .8f;
            block.placementSlots = new[] { Slot(origin + Vector3.right * 3) };
            Vector3 requested = origin + Vector3.right * 2.4f;
            Vector3 resolved; bool snapped;
            Assert.IsTrue(block.ResolvePlacement(requested, out resolved, out snapped));
            Assert.IsFalse(snapped, "A nearby slot whose box extends beyond the area cannot be selected.");
            Assert.AreEqual(requested, resolved);
            Place(requested);
            yield return null;
            Vector3 before = block.transform.position;
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsFalse(mouse.UpdateDrag(origin + Vector3.right * 3, false), "No-snap input changes snapping, not region permissions.");
            Assert.IsTrue(mouse.PreviewOutsideMovementBounds);
            StringAssert.Contains("Outside movement area", mouse.Prompt);
            Assert.IsFalse(mouse.TryRelease());
            Assert.AreEqual(before, block.transform.position);
        }

        [UnityTest] public IEnumerator SlotAssistanceCannotEscapeARotatedAreaThroughItsHorizontalCorner()
        {
            ConfigureUnitBlock(new Vector3(10, 3, 4));
            block.solid.size = new Vector3(.5f, .5f, 1);
            var area = block.movementBounds;
            area.transform.localRotation = Quaternion.Euler(0, 0, 45);
            Vector3 start = origin;
            area.transform.position = origin + area.transform.right * 3;
            Vector3 destination = origin + area.transform.right * 6;
            block.placementSlots = new[] { Slot(destination) };
            block.slotTolerance = .3f;
            Cube("DirectPathObstacle", area.transform.position, new Vector3(.6f, .6f, 2));
            Physics.SyncTransforms();
            Assert.IsTrue(block.IsWithinMovementBounds(start, Quaternion.identity));
            Assert.IsTrue(block.IsWithinMovementBounds(destination, Quaternion.identity));
            Assert.IsFalse(block.IsWithinMovementBounds(new Vector3(destination.x, start.y, start.z), Quaternion.identity));
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsFalse(mouse.UpdateDrag(destination), "Both the direct obstacle and the out-of-area assistance corner must be respected.");
            Assert.IsTrue(mouse.PreviewOutsideMovementBounds);
            Assert.IsFalse(mouse.TryRelease());
            Assert.AreEqual(start, block.transform.position);
            yield return null;
            block.movementBounds = null;
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(destination), "The same collision-safe L route works when no area is assigned; the first rejection really was the area boundary.");
            mouse.CancelDrag();
        }

        [UnityTest] public IEnumerator EditingTheAreaDuringDraggingInvalidatesTheEndpointAndPreviouslyAcceptedPath()
        {
            ConfigureUnitBlock(new Vector3(12, 8, 4));
            var area = block.movementBounds;
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + Vector3.right * 3));
            area.size = new Vector3(2, 8, 4);
            Assert.IsFalse(mouse.TryRelease(), "Release cannot trust the cached green preview after its area is edited.");
            Assert.AreEqual(origin, block.transform.position);
            yield return null;
            area.size = new Vector3(12, 8, 4);
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + Vector3.right * 4));
            Assert.IsTrue(mouse.UpdateDrag(origin + Vector3.right * .2f));
            area.size = new Vector3(2, 8, 4);
            Assert.IsTrue(block.IsWithinMovementBounds(mouse.PreviewPosition, block.transform.rotation));
            Assert.IsFalse(mouse.TryRelease(), "The endpoint fits, but the previously accepted route now leaves the edited area.");
            Assert.AreEqual(origin, block.transform.position);
        }

        [UnityTest] public IEnumerator GravityPassesThroughTheAreaBoundaryAndTheSameFallenBlockCanBeDraggedBackIn()
        {
            ConfigureUnitBlock(new Vector3(8, 2, 4));
            var area = block.movementBounds;
            Vector3 areaPosition = area.transform.position;
            Place(origin + new Vector3(2, .2f, 0));
            for (int i = 0; i < 400 && !block.IsSettled; i++) block.TickGravity(.02f);
            Assert.IsTrue(block.IsSettled);
            Assert.AreSame(floor, block.SupportCollider, "The area trigger must not behave like a gravity floor.");
            Assert.AreEqual(floor.bounds.max.y + block.groundClearance, block.solid.bounds.min.y, .015f);
            Assert.IsFalse(block.IsWithinMovementBounds(block.transform.position, block.transform.rotation));
            Assert.AreEqual(areaPosition, area.transform.position);
            var original = block;
            yield return null;
            Assert.IsTrue(mouse.TryBeginDrag(block), "Falling outside the region must not permanently make the same block unusable.");
            Vector3 destination = origin + Vector3.right * 3;
            Assert.IsTrue(mouse.UpdateDrag(destination), "Allow the collision-checked reentry segment from the original out-of-area gravity pose.");
            Assert.IsTrue(mouse.TryRelease(), "Release must permit the original outside path point while requiring the new destination to fit.");
            Assert.AreSame(original, block);
            Assert.AreEqual(destination, block.transform.position);
            Assert.IsTrue(block.IsWithinMovementBounds(block.transform.position, block.transform.rotation));
            Assert.AreEqual(areaPosition, area.transform.position);
        }

        [UnityTest] public IEnumerator DisablingDraggingKeepsSolidDoorProtectionButInactiveAndDestroyedInstancesUnregister()
        {
            ConfigureUnitBlock(new Vector3(12, 8, 4));
            var door = Cube("DoorContainingTheRealSource", origin, new Vector3(3, 6, 3)).AddComponent<LockedDoor>();
            door.session = session;
            Assert.IsTrue(door.TrySetOpen(true, session));
            Physics.SyncTransforms();
            Assert.IsTrue(mouse.TryBeginDrag(block));
            Assert.IsTrue(mouse.UpdateDrag(origin + Vector3.right * 2));
            block.enabled = false;
            Assert.IsFalse(mouse.IsDragging, "Disabling the component must immediately release its input lock.");
            Assert.IsFalse(block.IsDragPaused);
            Assert.AreEqual(1, mouse.targets.Count(value => value == block), "The still-active solid remains registered for door safety.");
            Assert.IsFalse(door.TrySetOpen(false, session), "A disabled dragging script must not let a door close through its solid.");
            block.enabled = true;
            Assert.AreEqual(1, mouse.targets.Count(value => value == block), "Re-enabling cannot register a duplicate.");
            instance.SetActive(false);
            Assert.IsFalse(mouse.targets.Contains(block));
            Assert.IsTrue(door.TrySetOpen(false, session));
            Assert.IsTrue(door.TrySetOpen(true, session));
            instance.SetActive(true);
            yield return null;
            Assert.AreEqual(1, mouse.targets.Count(value => value == block));
            Assert.IsTrue(mouse.TryBeginDrag(block));
            var destroyedReference = block;
            Object.Destroy(block.gameObject);
            yield return null;
            Assert.IsFalse(mouse.IsDragging);
            Assert.IsFalse(mouse.targets.Any(value => ReferenceEquals(value, destroyedReference)), "Destroyed instances must leave the scene target registry.");
            Assert.IsTrue(door.TrySetOpen(false, session));
        }
    }
}
