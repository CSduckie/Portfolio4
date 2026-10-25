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
    // Exercise the actual screen ray and Update handler, not the public drag API.
    public sealed class AdultMouseInputPlayTests
    {
        private GameSession session;
        private AdultMouseController controller;
        private AdultDraggableBlock block;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] requestedKeys = new Key[0];
        private ushort mouseButtons;
        private Vector3 requestedWorld;
        private Vector2 requestedScreen;
        private int inputFrames;
        private GameObject snapSlotFixture;
        private Transform[] savedPlacementSlots;
        private const float Step = .01f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            Assert.AreEqual(LifeAge.Adult, session.State.Age);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            controller = session.adultMouse; Assert.IsNotNull(controller);
            block = Object.FindObjectsByType<AdultDraggableBlock>(FindObjectsSortMode.None)
                .Single(value => value.name == "MouseBlock_01");
            Assert.IsTrue(controller.isActiveAndEnabled); Assert.IsTrue(block.isActiveAndEnabled);

            session.CompleteTransition(WorldMode.Room);
            var pickup = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.kind == InteractionKind.Acquire && value.itemId == controller.itemId);
            Assert.IsTrue(pickup.GetComponent<Collider>().enabled);
            Assert.IsTrue(pickup.Interact(session.checkpoints.interactor), "The authored room mouse must be collected.");
            Assert.IsTrue(session.State.CanUse(controller.itemId));
            session.CompleteTransition(WorldMode.Side);
            session.side.Teleport(new Vector3(224f, .06f, 40f));
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded);
            Assert.IsTrue(session.presentation.isActiveAndEnabled, "Use the live authored presentation.");
            Assert.IsTrue(session.sideCamera.isActiveAndEnabled, "Use the real enabled side camera.");
            Assert.IsNull(session.sideCamera.targetTexture, "The playable side camera must render to the screen.");

            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            requestedKeys = new Key[0]; mouseButtons = 0; inputFrames = 0;
            requestedWorld = block.solid.bounds.center;
            InputSystem.onBeforeUpdate += PushInput; InputSystem.onAfterUpdate += SelectInput;
            session.enabled = true;
            // Do not freeze or replace presentation/Cinemachine. Project the desired
            // world point again each input frame using the actual current camera.
            yield return InputFrames(3, "settle live camera and neutral input");
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput; InputSystem.onAfterUpdate -= SelectInput;
            if (controller != null) controller.CancelDrag();
            if (block != null && savedPlacementSlots != null) block.placementSlots = savedPlacementSlots;
            if (snapSlotFixture != null) Object.Destroy(snapSlotFixture);
            savedPlacementSlots = null;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }

        private void PushInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (session != null && session.sideCamera != null)
                requestedScreen = session.sideCamera.WorldToScreenPoint(requestedWorld);
            if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(requestedKeys));
            if (mouse != null) InputSystem.QueueStateEvent(mouse,
                new MouseState { position = requestedScreen, buttons = mouseButtons });
        }

        private void SelectInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) keyboard.MakeCurrent();
            if (mouse != null) mouse.MakeCurrent();
            inputFrames++;
        }

        private IEnumerator InputFrames(int count, string purpose)
        {
            int initial = inputFrames, target = initial + count;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target,
                purpose + ": timed out waiting for real Dynamic input; initial=" + initial +
                ", actual=" + inputFrames + ", target=" + target + ", renderFrame=" + Time.frameCount + ". " + Diagnostics());
            // Let the final input state reach MonoBehaviour.Update before assertions.
            yield return null;
        }

        private string Diagnostics()
        {
            if (session == null || controller == null || block == null) return "Missing scene references.";
            Physics.SyncTransforms();
            var camera = session.sideCamera;
            Vector2 position = mouse != null ? mouse.position.ReadValue() : requestedScreen;
            var hits = camera != null
                ? Physics.RaycastAll(camera.ScreenPointToRay(position), 1000f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(hit => hit.distance).ToArray()
                : new RaycastHit[0];
            string ray = string.Join(", ", hits.Take(5).Select(hit => hit.collider.name + "@" + hit.distance.ToString("F3")));
            var support = session.side.SupportCollider;
            return "age=" + session.State.Age + ", mode=" + session.State.Mode +
                ", mouseItem=" + session.State.Item(controller.itemId) + ", running=" + session.SideRunning +
                ", sideInput=" + session.SideInputActive + ", menu=" + session.MenuOpen +
                ", transition=" + session.IsTransitioning + ", controller=" + controller.isActiveAndEnabled +
                ", dragging=" + controller.IsDragging + ", previewValid=" + controller.PreviewValid +
                ", placed=" + block.HasBeenPlaced + ", settled=" + block.IsSettled + ", fallSpeed=" + block.VerticalSpeed +
                ", preview=" + controller.PreviewPosition + ", player=" + session.side.transform.position +
                ", reach=" + Vector3.Distance(SideInteractor.InteractionOrigin(session), block.transform.position).ToString("F3") +
                ", support=" + (support != null ? support.name : "none") +
                ", suitcaseBlocked=" + (session.adultSuitcase != null && session.adultSuitcase.BlocksPlayerInput) +
                ", legacySuitcaseBlocked=" + (session.suitcase != null && session.suitcase.BlocksPlayerInput) +
                ", weightsBlocked=" + (session.weights != null && session.weights.BlocksPlayerInput) +
                ", targetListed=" + (controller.targets != null && controller.targets.Contains(block)) +
                ", sameScene=" + (block.gameObject.scene == session.gameObject.scene) +
                ", sameSession=" + (block.session == session) + ", blockActive=" + block.isActiveAndEnabled +
                ", solidEnabled=" + (block.solid != null && block.solid.enabled) +
                ", solidTrigger=" + (block.solid != null && block.solid.isTrigger) +
                ", currentMouse=" + (Mouse.current == mouse) + ", held=" + (mouse != null && mouse.leftButton.isPressed) +
                ", screen=" + position + ", requestedWorld=" + requestedWorld + ", cursor=" + Cursor.lockState +
                ", camera=" + (camera != null ? camera.name + " enabled=" + camera.enabled + " pos=" + camera.transform.position +
                    " rect=" + camera.pixelRect + " size=" + camera.orthographicSize : "none") +
                ", rayHits=[" + ray + "], frames=" + inputFrames + ", message=" + session.Message;
        }

        private IEnumerator BeginWithRealClick()
        {
            requestedWorld = block.solid.bounds.center; mouseButtons = 0;
            yield return InputFrames(2, "aim at the authored block center");
            Vector3 viewport = session.sideCamera.WorldToViewportPoint(requestedWorld);
            Assert.IsTrue(viewport.z > 0 && viewport.x > 0 && viewport.x < 1 && viewport.y > 0 && viewport.y < 1,
                "The clicked block must be visible in the actual camera. " + Diagnostics());
            Assert.AreSame(mouse, Mouse.current, Diagnostics());
            mouseButtons = 1;
            yield return InputFrames(2, "press and hold the real left mouse button");
            Assert.IsTrue(controller.IsDragging, "The first real screen click did not start dragging. " + Diagnostics());
            Assert.AreSame(block, controller.DraggedBlock, "The real click selected the wrong object. " + Diagnostics());
        }

        [UnityTest]
        public IEnumerator ScreenClickStartsDragMovesVisiblePreviewAndCCancelsWithoutMovingTheSolid()
        {
            Vector3 original = block.transform.position;
            yield return BeginWithRealClick();
            requestedWorld = original + Vector3.right * .6f;
            yield return InputFrames(3, "drag horizontally under the roof");
            Assert.IsTrue(controller.IsDragging, Diagnostics());
            Assert.Greater(Vector3.Distance(original, controller.PreviewPosition), .4f,
                "The held screen pointer must move the preview. " + Diagnostics());
            Assert.IsTrue(controller.PreviewPathClear, "Clear travel must not be labelled as blocked. " + Diagnostics());
            Assert.IsTrue(controller.PreviewValid, "An empty position is valid even outside every optional slot.");
            StringAssert.DoesNotContain("Blocked", controller.Prompt);
            var preview = controller.GetComponentsInChildren<LineRenderer>(true)
                .SingleOrDefault(value => value.name == "Mouse placement preview");
            Assert.IsNotNull(preview, "Dragging must create its visible outline. " + Diagnostics());
            Assert.IsTrue(preview.enabled && preview.gameObject.activeInHierarchy);
            Assert.Greater(preview.startColor.g, .6f, "A legal free position uses a valid outline rather than a blocked one.");
            Assert.AreEqual(5, preview.positionCount);
            Assert.IsTrue(Enumerable.Range(0, preview.positionCount).Any(index =>
            {
                Vector3 view = session.sideCamera.WorldToViewportPoint(preview.GetPosition(index));
                return view.z > 0 && view.x > 0 && view.x < 1 && view.y > 0 && view.y < 1;
            }), "At least part of the moving outline must remain visible in the live camera.");
            Assert.AreEqual(original, block.transform.position, "Only the preview moves before release.");
            requestedKeys = new[] { Key.C };
            yield return InputFrames(2, "cancel using the real C key while the mouse is held");
            Assert.IsFalse(controller.IsDragging, Diagnostics());
            Assert.AreEqual(original, block.transform.position);
            Assert.IsFalse(preview.enabled);
            requestedKeys = new Key[0]; mouseButtons = 0;
            yield return InputFrames(2, "release cancelled input");
        }

        [UnityTest]
        public IEnumerator DiagonalScreenDropGuidesTheBlockOverTheRimBeforeSnapping()
        {
            Vector3 destination = block.placementSlots[0].position;
            yield return BeginWithRealClick();
            requestedWorld = destination + new Vector3(-.1f, -.08f, 0);
            Assert.Less(requestedWorld.y, -.55f, "The pointer is below the former local movement minimum.");
            yield return InputFrames(3, "drag diagonally into the recess with an offset below its floor");
            Assert.IsTrue(controller.PreviewValid, "The checked horizontal and vertical route must fit. " + Diagnostics());
            mouseButtons = 0;
            yield return InputFrames(2, "release a diagonal drag");
            Assert.IsFalse(controller.IsDragging, Diagnostics());
            Assert.Less(Vector3.Distance(destination, block.transform.position), .01f, Diagnostics());
        }

        [UnityTest]
        public IEnumerator ScreenDropWithinTheAuthoredSlotToleranceSnapsIntoTheEqualSizedRecess()
        {
            Vector3 original = block.transform.position, scale = block.transform.localScale;
            Quaternion rotation = block.transform.rotation;
            Assert.AreEqual(1, block.placementSlots.Length);
            Vector3 destination = block.placementSlots[0].position;
            yield return BeginWithRealClick();
            requestedWorld = new Vector3(destination.x, original.y, original.z);
            yield return InputFrames(3, "drag above the recess before lowering");
            Assert.IsTrue(controller.IsDragging, Diagnostics());
            Assert.Less(Vector3.Distance(requestedWorld, controller.PreviewPosition), .04f,
                "The actual pointer must first clear the ledge horizontally. " + Diagnostics());
            requestedWorld = destination + new Vector3(.1f, .08f, 0);
            Assert.Less(Vector3.Distance(requestedWorld, destination), block.slotTolerance,
                "The deliberate hand-placement error is inside the authored snap tolerance.");
            yield return InputFrames(3, "lower with a human-sized offset inside snap tolerance");
            bool previewWasValid = controller.PreviewValid;
            Vector3 previewBeforeRelease = controller.PreviewPosition;
            mouseButtons = 0;
            yield return InputFrames(2, "release the real mouse button into the recess");
            Assert.IsFalse(controller.IsDragging, "A real release must finish the drag. " + Diagnostics());
            Assert.Less(Vector3.Distance(destination, block.transform.position), .01f,
                "A drop within tolerance must snap into the recess; validBeforeRelease=" + previewWasValid +
                ", previewBeforeRelease=" + previewBeforeRelease + ", actual=" + block.transform.position + ". " + Diagnostics());
            Assert.IsTrue(previewWasValid, "The accepted snapped destination must have a valid preview before release.");
            Assert.AreEqual(scale, block.transform.localScale); Assert.AreEqual(rotation, block.transform.rotation);
            Assert.AreEqual(original.z, block.transform.position.z, .001f);
        }

        private IEnumerator StandAndLetTheLiveCameraFollow(float x, float floor)
        {
            Assert.IsFalse(controller.IsDragging);
            session.side.Teleport(new Vector3(x, floor + .06f, 40f));
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded, "The camera approach needs real ground at " + session.side.transform.position);
            yield return InputFrames(3, "let the real camera follow the new player position");
        }

        [UnityTest]
        public IEnumerator ScreenDragPlacesOutsideSlotsAndFormerBoundsThenRedragsTheSameBlock()
        {
            var originalBlock = block;
            Vector3 originalScale = block.transform.localScale, originalSize = block.solid.size;
            Quaternion originalRotation = block.transform.rotation;
            float originalPlane = block.transform.position.z;
            int blockCount = Object.FindObjectsByType<AdultDraggableBlock>(FindObjectsSortMode.None).Length;
            // Both points are clear of the terrain and well beyond the former x <= 231.3 restriction.
            var destinations = new[] { new Vector3(233f, 1.2f, 40f), new Vector3(234.4f, 1.2f, 40f) };
            for (int attempt = 0; attempt < destinations.Length; attempt++)
            {
                // Stay beside the solid, and keep both click and drop visible even in a narrow view.
                // The second approach uses the real recess floor; it does not move or recreate the block.
                if (attempt == 0) yield return StandAndLetTheLiveCameraFollow(225.3f, 0f);
                else yield return StandAndLetTheLiveCameraFollow(231.1f, -1.1f);
                Vector3 source = block.transform.position, destination = destinations[attempt];
                Assert.Greater(destination.x, 231.3f, "The test must cross the old authored movement boundary.");
                Assert.IsTrue(block.placementSlots.All(slot => slot == null ||
                    Vector3.Distance(slot.position, destination) > block.slotTolerance),
                    "This must be a free placement, not an optional-slot snap.");
                yield return BeginWithRealClick();
                requestedWorld = destination;
                Vector3 viewport = session.sideCamera.WorldToViewportPoint(destination);
                Assert.IsTrue(viewport.z > 0 && viewport.x > 0 && viewport.x < 1 && viewport.y > 0 && viewport.y < 1,
                    "The free drop must be reachable by a pointer inside the actual game view. " + Diagnostics());
                yield return InputFrames(3, "drag to a clear position outside every slot and former bounds");
                Assert.IsTrue(controller.PreviewPathClear, Diagnostics());
                Assert.IsTrue(controller.PreviewValid, "A clear free position must allow release. " + Diagnostics());
                Assert.Less(Vector3.Distance(destination, controller.PreviewPosition), .02f, Diagnostics());
                Assert.AreEqual(source, block.transform.position, "The solid stays at its source until mouse release.");
                mouseButtons = 0;
                yield return InputFrames(2, "release at a free position");
                Assert.IsFalse(controller.IsDragging, Diagnostics());
                Assert.IsTrue(block.HasBeenPlaced, "The real release must activate the block's falling state. " + Diagnostics());
                float deadline = Time.realtimeSinceStartup + 30f;
                while (!block.IsSettled && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(block.IsSettled, "The released block must land using its actual frame updates. " + Diagnostics());
                Assert.AreEqual(destination.x, block.transform.position.x, .02f,
                    "Gravity must retain the freely selected horizontal position. " + Diagnostics());
                Assert.Less(block.transform.position.y, destination.y - .4f,
                    "A release in empty air must fall instead of remaining suspended. " + Diagnostics());
                Assert.AreEqual(block.groundClearance, block.solid.bounds.min.y, .015f,
                    "Both free drops must settle on the authored upper route floor at y=0. " + Diagnostics());
                Assert.AreSame(originalBlock, block);
                Assert.AreEqual(blockCount, Object.FindObjectsByType<AdultDraggableBlock>(FindObjectsSortMode.None).Length);
                Assert.AreEqual(originalScale, block.transform.localScale); Assert.AreEqual(originalSize, block.solid.size);
                Assert.AreEqual(originalRotation, block.transform.rotation); Assert.AreEqual(originalPlane, block.transform.position.z, .001f);
            }
        }

        [UnityTest]
        public IEnumerator HoldingShiftDuringARealScreenDropKeepsThePointerPositionInsteadOfSnapping()
        {
            savedPlacementSlots = block.placementSlots;
            snapSlotFixture = new GameObject("MouseInput_OptionalSnapSlot");
            snapSlotFixture.transform.position = block.transform.position + Vector3.right;
            block.placementSlots = new[] { snapSlotFixture.transform };
            Vector3 slot = snapSlotFixture.transform.position;
            Vector3 freePosition = slot + Vector3.right * .15f;
            Assert.Less(Vector3.Distance(freePosition, slot), block.slotTolerance,
                "Without Shift, this pointer position is close enough for optional snapping.");
            yield return BeginWithRealClick();
            requestedKeys = new[] { Key.LeftShift }; requestedWorld = freePosition;
            yield return InputFrames(3, "hold real Left Shift while dragging inside the snap tolerance");
            Assert.IsTrue(keyboard.leftShiftKey.isPressed, "The real input device must supply the snap override.");
            Assert.IsTrue(controller.PreviewValid, Diagnostics());
            Assert.Less(Vector3.Distance(freePosition, controller.PreviewPosition), .02f,
                "Shift must preview the pointer's free position rather than the nearby slot. " + Diagnostics());
            mouseButtons = 0;
            yield return InputFrames(2, "release the real mouse while keeping Shift held");
            Assert.IsFalse(controller.IsDragging, Diagnostics());
            Assert.Less(Vector3.Distance(freePosition, block.transform.position), .02f, Diagnostics());
            Assert.Greater(Vector3.Distance(slot, block.transform.position), .1f,
                "The released block must stay visibly distinct from the optional slot.");
            requestedKeys = new Key[0];
            yield return InputFrames(2, "release Shift after the free placement");
        }
    }
}
