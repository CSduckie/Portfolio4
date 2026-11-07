using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MirrorOfLife.Tests
{
    // Presentation regression on the saved formal scenes. Poses are diagnostic; this
    // suite does not claim continuous traversal or replay the level-completion puzzle.
    public sealed class ContextualControlsHudPlayTests
    {
        GameSession session;
        ContextualControlsHud hud;
        Text controls;
        BubbleTuning originalBubbleTuning, testBubbleTuning;
        float previousTimeScale;

        [UnitySetUp] public IEnumerator Setup()
        {
            previousTimeScale = Time.timeScale; Time.timeScale = 1;
            StageTransfer.Clear();
            yield return null;
            Assert.IsNull(StageSceneTransition.Active, "A previous transition must finish before loading a test scene.");
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (session != null && session.bubbles != null && originalBubbleTuning != null)
            { session.bubbles.ClearBubble(); session.bubbles.tuning = originalBubbleTuning; }
            if (testBubbleTuning != null) Object.Destroy(testBubbleTuning);
            StageTransfer.Clear();
            float deadline = Time.realtimeSinceStartup + 30;
            while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline) yield return null;
            StageTransfer.Clear(); Time.timeScale = previousTimeScale;
            yield return null;
        }

        IEnumerator Load(string scene)
        {
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null; yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            FreezeDesktopInput(session);
            session.CompleteTransition(WorldMode.Room);
            yield return null; yield return null;
            BindHud();
        }
        static void FreezeDesktopInput(GameSession value)
        {
            // Keep HUD, localization, inventory, camera rig and transition coroutines live.
            // Queries/public interaction APIs still run, without workstation keyboard movement.
            value.enabled = value.room.enabled = value.side.enabled = false;
            if (value.checkpoints.interactor != null) value.checkpoints.interactor.enabled = false;
            if (value.sideInteractor != null) value.sideInteractor.enabled = false;
        }
        void BindHud()
        {
            hud = Object.FindObjectsByType<ContextualControlsHud>(FindObjectsSortMode.None)
                .Single(value => value.gameObject.scene == session.gameObject.scene);
            controls = hud.transform.Find("Controls").GetComponent<Text>(); Assert.IsNotNull(controls);
        }
        static bool Visible(Renderer value)
        { return value != null && value.enabled && !value.forceRenderingOff && value.gameObject.activeInHierarchy; }
        static string Path(Transform value)
        { return value.parent == null ? value.name : Path(value.parent) + "/" + value.name; }
        bool Advertises(string key)
        { return controls.text.Split('\n').Any(line => line.TrimStart().StartsWith(key + " ", System.StringComparison.Ordinal)); }

        void AssertCleanPresentation(int expectedCards)
        {
            foreach (string name in new[] { "Title", "Status", "AgeLine", "Prompt", "Message", "TitleBacking", "StatusBacking", "ControlsBacking", "PromptBacking" })
            {
                var value = hud.transform.Find(name); Assert.IsNotNull(value, name);
                Assert.IsFalse(value.gameObject.activeInHierarchy, "Legacy HUD still visible: " + name);
            }
            Assert.IsEmpty(hud.transform.Find("Message").GetComponent<Text>().text,
                "Session feedback must not remain above the first controls row.");
            Assert.AreEqual(Vector2.zero, controls.rectTransform.anchorMin);
            Assert.AreEqual(Vector2.zero, controls.rectTransform.anchorMax);
            Assert.AreEqual(Vector2.zero, controls.rectTransform.pivot);
            Assert.GreaterOrEqual(controls.rectTransform.anchoredPosition.x, 12);
            Assert.IsTrue(controls.isActiveAndEnabled); Assert.IsNotEmpty(controls.text);
            var iconPrompts = hud.GetComponent<ControlPromptIcons>();
            Assert.IsNotNull(iconPrompts);
            Assert.Greater(iconPrompts.VisibleGlyphCount, 0, "Contextual controls must show imported button sprites.");
            Assert.IsFalse(iconPrompts.HasControlIcon("keyboard_f10_outline"), "F10 remains a shortcut without a visible HUD row.");
            Assert.IsFalse(Advertises("F10"));
            Assert.AreEqual(0, controls.color.a, .001f, "The text source must not render over the icon rows.");
            var rows = hud.transform.Find("ControlIconRows");
            Assert.IsNotNull(rows); Assert.IsTrue(rows.gameObject.activeInHierarchy);
            foreach (var key in rows.GetComponentsInChildren<Image>())
            {
                if (!key.enabled) continue;
                Assert.IsNotNull(key.sprite, "A control glyph has no imported sprite.");
                Assert.IsFalse(key.raycastTarget);
            }
            var canvasRect = (RectTransform)hud.transform;
            foreach (var image in hud.GetComponentsInChildren<Image>(false))
            {
                if (!image.enabled || image.color.a < .15f || Mathf.Max(image.color.r, image.color.g, image.color.b) > .3f) continue;
                Vector3 center = canvasRect.InverseTransformPoint(image.rectTransform.TransformPoint(image.rectTransform.rect.center));
                Vector2 normalized = new Vector2((center.x - canvasRect.rect.xMin) / canvasRect.rect.width,
                    (center.y - canvasRect.rect.yMin) / canvasRect.rect.height);
                bool centralBottom = normalized.x > .3f && normalized.x < .7f && normalized.y < .3f &&
                    image.rectTransform.rect.width > canvasRect.rect.width * .3f;
                Assert.IsFalse(centralBottom, "Large dark bottom-center HUD strip: " + Path(image.transform));
            }
            foreach (var label in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (label.gameObject.scene != session.gameObject.scene || label.transform.root.name == "_Room3D") continue;
                Assert.IsFalse(Visible(label.GetComponent<Renderer>()), "Floating text: " + Path(label.transform));
            }
            // Independent saved-asset contract, rather than asking the production suppression
            // helper which boards to test. Counts catch missing/renamed authored instruction cards.
            var cards = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(value => value.gameObject.scene == session.gameObject.scene && IsInstructionCard(value.transform)).ToArray();
            Assert.AreEqual(expectedCards, cards.Length, "Authored instruction card inventory changed; review the new cards.");
            foreach (var card in cards)
            {
                Assert.IsFalse(card.enabled, "Card removal must survive scene reload: " + Path(card.transform));
                Assert.IsFalse(Visible(card), "Instruction card still rendered: " + Path(card.transform));
                Assert.IsEmpty(card.GetComponentsInChildren<Collider>(true), "A gameplay collider was mistaken for a label card.");
            }
        }
        static bool IsInstructionCard(Transform value)
        {
            string path = Path(value);
            if (path.StartsWith("_MirrorWorld/_ChildTown_Level01/", System.StringComparison.Ordinal))
                return value.name == "Signboard_01 / LITTLE OAK" || value.name == "Signboard_GATE A" ||
                    value.name == "Signboard_GATE B" || value.name == "Signboard_E / HAND IN WAND";
            if (path.StartsWith("_MirrorWorld/_StudentTown_Level02/06_Wayfinding/", System.StringComparison.Ordinal))
                return value.name.EndsWith("_Board", System.StringComparison.Ordinal) || value.name.EndsWith("_Trim", System.StringComparison.Ordinal);
            if (path.StartsWith("_MirrorWorld/_AdultOffice_Level03/", System.StringComparison.Ordinal))
                return value.name.EndsWith("_Board", System.StringComparison.Ordinal) || value.name.EndsWith("_Index", System.StringComparison.Ordinal);
            return false;
        }
        void Aim(Vector3 eye, Vector3 target)
        {
            var rotation = Quaternion.LookRotation(target - eye, Vector3.up);
            session.room.view.SetPositionAndRotation(eye, rotation);
            var rig = session.presentation.cameraRig;
            if (rig != null && rig.isActiveAndEnabled && rig.IsConfigured) rig.SyncRoomView(true);
            else session.checkpoints.interactor.view.transform.SetPositionAndRotation(eye, rotation);
            Physics.SyncTransforms();
        }
        IEnumerator VerifyLevel(string scene, int expectedCards)
        {
            yield return Load(scene);
            session.Tell("Inside the mirror. A / D move; Space jumps; Tab returns to the room.");
            yield return null; yield return null;
            AssertCleanPresentation(expectedCards);
            var empty = new Vector3(9000, 9000, 9000); Aim(empty, empty + Vector3.forward);
            yield return null; yield return null;
            Assert.IsFalse(Advertises("E"), "E must not be advertised without a target.");
            var mirror = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.gameObject.scene == session.gameObject.scene && value.kind == InteractionKind.Mirror);
            var collider = mirror.GetComponentsInChildren<Collider>().First(value => value.enabled && !value.isTrigger);
            Vector3 outward = -mirror.transform.forward;
            float extent = Vector3.Dot(collider.bounds.extents, new Vector3(Mathf.Abs(outward.x), Mathf.Abs(outward.y), Mathf.Abs(outward.z)));
            Aim(collider.bounds.center + outward * (extent + .4f), collider.bounds.center);
            yield return null; yield return null;
            var view = session.checkpoints.interactor.view.transform;
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(view.position, view.forward, out hit, session.tuning.interactionDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "Diagnostic aim missed the actual mirror.");
            Assert.AreSame(mirror, hit.collider.GetComponentInParent<LabInteractable>(), "A foreground object blocks the actual interaction ray.");
            Assert.IsTrue(Advertises("E"), "The reachable mirror must advertise E.");
            session.CompleteTransition(WorldMode.Side);
            session.Tell("Inside the mirror. A / D move; Space jumps; Tab returns to the room.");
            yield return null; yield return null;
            AssertCleanPresentation(expectedCards);
            StringAssert.Contains("A / D", controls.text);
            AssertInventoryClear();
        }
        void AssertInventoryClear()
        {
            var inventory = hud.GetComponentInChildren<InventoryHud>(true); Assert.IsNotNull(inventory);
            if (!inventory.IsVisible || inventory.DisplayedItemCount == 0) return;
            float top = inventory.screenMargin.y + ((RectTransform)inventory.transform).rect.height;
            Assert.GreaterOrEqual(controls.rectTransform.anchoredPosition.y, top + 15, "Controls overlap inventory rows.");
        }

        [UnityTest] public IEnumerator Level01HasCleanContextualPresentation() { yield return VerifyLevel("Level1TestScene", 4); }
        [UnityTest] public IEnumerator Level02HasCleanContextualPresentation() { yield return VerifyLevel("Level02", 16); }
        [UnityTest] public IEnumerator Level03HasCleanContextualPresentation() { yield return VerifyLevel("Level03", 50); }
        [UnityTest] public IEnumerator Level04HasCleanContextualPresentation() { yield return VerifyLevel("Level04", 0); }

        [UnityTest] public IEnumerator WandPromptTracksOwnershipCooldownAndBubblePopWithoutOverlappingInventory()
        {
            yield return Load("Level1TestScene");
            session.CompleteTransition(WorldMode.Side);
            session.side.Teleport(new Vector3(8000, 4, 40));
            yield return null; yield return null;
            Assert.IsFalse(session.State.CanUse("bubble_wand")); Assert.IsFalse(Advertises("F"));
            Assert.IsFalse(hud.GetComponent<ControlPromptIcons>().HasControlIcon("keyboard_f_outline"));
            var pickup = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.kind == InteractionKind.Acquire && value.itemId == "bubble_wand");
            session.CompleteTransition(WorldMode.Room);
            Assert.IsTrue(pickup.Interact(session.checkpoints.interactor), "Acquire via the authored pickup API.");
            session.CompleteTransition(WorldMode.Side); session.side.Teleport(new Vector3(8000, 4, 40));
            yield return null; yield return null;
            Assert.IsTrue(Advertises("F")); AssertInventoryClear();
            Assert.IsTrue(hud.GetComponent<ControlPromptIcons>().HasControlIcon("keyboard_f_outline"));
            var inventory = hud.GetComponentInChildren<InventoryHud>(true);
            Assert.IsTrue(inventory.IsVisible && inventory.IsDisplaying("bubble_wand"));
            originalBubbleTuning = session.bubbles.tuning;
            testBubbleTuning = Object.Instantiate(originalBubbleTuning); testBubbleTuning.useCooldown = 4;
            session.bubbles.tuning = testBubbleTuning;
            Assert.IsTrue(session.bubbles.TryUse());
            yield return null; yield return null;
            Assert.IsTrue(session.bubbles.IsOnCooldown); Assert.IsFalse(Advertises("F"));
            Assert.IsFalse(hud.GetComponent<ControlPromptIcons>().HasControlIcon("keyboard_f_outline"));
            Assert.IsTrue(hud.GetComponent<ControlPromptIcons>().HasControlIcon("keyboard_space_outline"));
            Assert.IsFalse(session.bubbles.TryUse(), "The unavailable action must also be rejected by gameplay.");
            StringAssert.Contains("空格", controls.text); StringAssert.Contains("戳破泡泡", controls.text);
            Assert.Greater(inventory.CooldownFill("bubble_wand"), 0); Assert.IsNotEmpty(inventory.CooldownText("bubble_wand"));
            Assert.IsFalse(Visible(session.bubbles.ActiveBubble.countdown.GetComponent<Renderer>()), "Newly spawned countdown is also a floating label.");
            AssertInventoryClear(); Assert.IsTrue(session.bubbles.TryPopBubble());
            yield return null; yield return null;
            StringAssert.DoesNotContain("戳破泡泡", controls.text); Assert.IsFalse(Advertises("F"));
            session.bubbles.TickCooldown(session.bubbles.CooldownRemaining + .1f);
            yield return null; yield return null;
            Assert.IsFalse(session.bubbles.IsOnCooldown); Assert.IsTrue(Advertises("F"));
            Assert.AreEqual(0, inventory.CooldownFill("bubble_wand"), .001f); AssertInventoryClear();
        }

        static void AssertOverlayVisible(Graphic graphic)
        {
            Assert.IsNotNull(graphic); Assert.IsTrue(graphic.isActiveAndEnabled);
            Assert.IsNotNull(graphic.canvas); Assert.IsTrue(graphic.canvas.isActiveAndEnabled);
            Assert.Greater(graphic.color.a, .9f);
            foreach (var group in graphic.GetComponentsInParent<CanvasGroup>(true))
                Assert.Greater(group.alpha, .99f, "An ancestor CanvasGroup hides the transition overlay.");
        }
        void AssertHudHiddenButRootVisible()
        {
            Assert.IsFalse(controls.enabled, "Controls must hide during crossing.");
            var iconRows = hud.transform.Find("ControlIconRows");
            if (iconRows != null) Assert.IsFalse(iconRows.gameObject.activeInHierarchy, "Key icons must also hide during crossing.");
            var rootGroup = hud.GetComponent<CanvasGroup>();
            if (rootGroup != null) Assert.AreEqual(1, rootGroup.alpha, .001f, "Never fade the entire shared HUD root.");
            var inventory = hud.GetComponentInChildren<InventoryHud>(true);
            if (inventory != null) Assert.IsFalse(inventory.IsVisible);
        }
        [UnityTest] public IEnumerator MirrorAndSceneIrisRemainVisibleWhileContextualControlsHide()
        {
            yield return Load("Level1TestScene");
            // Exercise the common-ancestor hazard even if this scene's Canvas did not
            // originally need a group. This is a transient test component, never an asset edit.
            if (hud.GetComponent<CanvasGroup>() == null) hud.gameObject.AddComponent<CanvasGroup>();
            Assert.IsNotNull(session.transition); session.EnterSide(); Assert.IsTrue(session.IsTransitioning);
            bool sawSheet = false; float deadline = Time.realtimeSinceStartup + 15;
            while (session.IsTransitioning && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (!session.IsTransitioning) break;
                AssertHudHiddenButRootVisible();
                if (session.transition.SheetVisible) { AssertOverlayVisible(session.transition.sheet); sawSheet = true; }
            }
            Assert.IsFalse(session.IsTransitioning); Assert.IsTrue(sawSheet, "The real mirror sheet was never rendered.");
            yield return null; yield return null; Assert.IsTrue(controls.enabled);
            Assert.IsTrue(StageTransfer.TryLoad(session, "Level02", new SessionState(LifeAge.Student)));
            bool sawBlack = false, sawOpening = false; deadline = Time.realtimeSinceStartup + 45;
            while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                var transition = StageSceneTransition.Active; if (transition == null) break;
                AssertOverlayVisible(transition.iris);
                if (transition.CurrentPhase == StageSceneTransition.Phase.Black)
                { sawBlack = true; Assert.AreEqual(0, transition.Aperture, .0001f); }
                if (transition.CurrentPhase == StageSceneTransition.Phase.Opening) sawOpening = true;
                var live = Object.FindFirstObjectByType<GameSession>();
                if (live == null || !live.HasStarted) continue;
                session = live; FreezeDesktopInput(session);
                // Allow the newly loaded scene one complete LateUpdate before checking its UI.
                var liveHud = Object.FindFirstObjectByType<ContextualControlsHud>();
                if (liveHud == null || liveHud.gameObject.scene != session.gameObject.scene) continue;
                bool firstHudFrame = liveHud != hud;
                BindHud();
                if (firstHudFrame) continue;
                if (session.IsChangingScene) AssertHudHiddenButRootVisible();
            }
            Assert.IsNull(StageSceneTransition.Active, "Scene transition did not finish.");
            Assert.IsTrue(sawBlack && sawOpening, "The actual scene load must pass through black and reveal phases.");
            yield return null; yield return null; session = Object.FindFirstObjectByType<GameSession>(); BindHud();
            Assert.AreEqual("Level02", session.gameObject.scene.name); Assert.IsTrue(controls.enabled);
            AssertInventoryClear();
        }
    }
}
