using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>Shared player-facing controls. Legacy HUD components retain their serialized bindings.</summary>
    [DefaultExecutionOrder(22000)]
    [DisallowMultipleComponent]
    public sealed class ContextualControlsHud : MonoBehaviour
    {
        private GameSession session;
        private RoomInteractor room;
        private SideInteractor side;
        private Text title, controls, prompt, status, message, menu, crosshair;
        private Image ageLine;
        private InventoryHud inventory;
        private CanvasGroup visibility;
        private Font runtimeFont;
        private ControlPromptIcons controlIcons;
        private readonly StringBuilder lines = new StringBuilder(512);
        private readonly List<Renderer> worldLabels = new List<Renderer>();
        private ElderHiddenRoute[] hiddenRoutes;
        private BatController bat;
        private float discoverAt;

        public static void Bind(MonoBehaviour owner, GameSession session, RoomInteractor room,
            SideInteractor side, Text title, Text controls, Text prompt, Text status, Text message, Text menu, Image ageLine)
        {
            var view = owner.GetComponent<ContextualControlsHud>();
            if (view == null) view = owner.gameObject.AddComponent<ContextualControlsHud>();
            view.session = session; view.room = room; view.side = side;
            view.title = title; view.controls = controls; view.prompt = prompt;
            view.status = status; view.message = message; view.menu = menu; view.ageLine = ageLine;
        }

        /// <summary>Also usable by the scene finishing pass, without entering Play Mode.</summary>
        public static void ApplyCleanLayout(Transform root, Text title, Text controls, Text prompt,
            Text status, Text message, Image ageLine)
        {
            Hide(title); Hide(status); Hide(prompt); Hide(message); Hide(ageLine);
            foreach (var name in new[] { "TitleBacking", "StatusBacking", "ControlsBacking", "PromptBacking", "MessageBacking" })
            {
                var child = root.Find(name);
                if (child != null) child.gameObject.SetActive(false);
            }
            Style(controls, 21);
            if (controls != null)
            {
                controls.text = "WASD  移动    鼠标  环顾\nEsc  暂停";
                SetRect(controls, new Vector2(24, 24), 520, 58);
            }
            // Session feedback is intentionally hidden. The independent checkpoint toast,
            // room subtitle and book reader still own their own presentation.
            if (message != null) message.text = "";
        }

        private static void Hide(Graphic value) { if (value != null) value.gameObject.SetActive(false); }
        private static void Style(Text value, int size)
        {
            if (value == null) return;
            value.gameObject.SetActive(true); value.enabled = true; value.fontSize = size;
            value.resizeTextForBestFit = false;
            value.alignment = TextAnchor.LowerLeft; value.raycastTarget = false;
            value.horizontalOverflow = HorizontalWrapMode.Wrap; value.verticalOverflow = VerticalWrapMode.Truncate;
            value.color = new Color(.97f, .98f, 1, 1); value.lineSpacing = 1.12f;
            var shadow = value.GetComponent<Shadow>();
            if (shadow == null) shadow = value.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .8f); shadow.effectDistance = new Vector2(1, -1);
        }
        private static void SetRect(Text value, Vector2 position, float width, float height)
        {
            if (value == null) return;
            var rect = value.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = position; rect.sizeDelta = new Vector2(width, height);
        }
        private void LateUpdate()
        {
            if (session == null || session.State == null) return;
            if (visibility == null) visibility = GetComponent<CanvasGroup>();
            bool crossing = session.IsTransitioning || session.IsChangingScene;
            // Never fade a whole HUD hierarchy: a scene may parent its mirror/iris overlay here.
            // The prompt, inventory, placement preview and menu each own their visibility.
            if (visibility != null) visibility.alpha = 1;
            if (inventory == null) inventory = GetComponentInChildren<InventoryHud>(true);
            if (inventory != null && inventory.NeedsInventoryRefresh) inventory.Refresh();
            ApplyCleanLayout(transform, title, controls, prompt, status, message, ageLine);
            SuppressWorldLabels();
            bool isSide = session.State.Mode == WorldMode.Side;
            lines.Clear();
            if (!crossing && !session.MenuOpen && !session.BookInputBlocked)
            {
                if (isSide) SideControls(); else RoomControls();
            }
            if (controls != null)
            {
                controls.text = lines.ToString().TrimEnd();
                controls.enabled = !crossing && !session.MenuOpen && !session.BookInputBlocked;
            }
            if (crosshair == null)
            {
                var aim = transform.Find("Crosshair");
                if (aim != null) crosshair = aim.GetComponent<Text>();
            }
            if (crosshair != null) crosshair.gameObject.SetActive(!isSide && !crossing && !session.MenuOpen && !session.BookInputBlocked);
            if (menu != null)
            {
                menu.gameObject.SetActive(session.MenuOpen && !crossing);
                menu.text = "已暂停\n\nEsc  继续游戏\n\nR  重置当前机关\nBackspace  返回检查点";
            }
            Font font = ChildhoodRoomChinese.ResolveFont(session);
            if (font == null)
            {
                if (runtimeFont == null) runtimeFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "Microsoft YaHei UI", "Noto Sans CJK SC", "SimHei", "Arial Unicode MS" }, 24);
                font = runtimeFont;
            }
            if (font != null)
                foreach (var text in new[] { controls, menu }) if (text != null) text.font = font;
            float width = Mathf.Min(560, Mathf.Max(220, ((RectTransform)transform).rect.width - 48));
            float bottom = 24;
            if (isSide && inventory != null && inventory.isActiveAndEnabled && inventory.DisplayedItemCount > 0)
                bottom = inventory.screenMargin.y + ((RectTransform)inventory.transform).rect.height + 16;
            if (controls != null)
            {
                SetRect(controls, new Vector2(24, bottom), width, 240);
                float height = Mathf.Max(28, controls.preferredHeight + 4);
                if (controlIcons == null)
                {
                    controlIcons = GetComponent<ControlPromptIcons>();
                    if (controlIcons == null) controlIcons = gameObject.AddComponent<ControlPromptIcons>();
                }
                Color controlColor = new Color(.97f, .98f, 1, 1);
                bool useIcons = controlIcons.Present(controls.text, font, controls.fontSize, controlColor,
                    new Vector2(24, bottom), width, controls.enabled);
                if (useIcons && controls.enabled && !string.IsNullOrWhiteSpace(controls.text))
                    height = controlIcons.Height;
                // Keep the legacy text value for accessibility/state inspection, without drawing it twice.
                controlColor.a = useIcons ? 0 : 1;
                controls.color = controlColor;
                SetRect(controls, new Vector2(24, bottom), width, height);
            }
        }
        private void Line(string text) { if (!string.IsNullOrWhiteSpace(text)) lines.AppendLine(text); }
        private static bool HasChinese(string text)
        { foreach (char c in text) if (c >= '\u3400' && c <= '\u9fff') return true; return false; }
        private static string KeyName(Key key)
        { return key == Key.Space ? "空格" : key == Key.LeftShift || key == Key.RightShift ? "Shift" : key.ToString().ToUpperInvariant(); }
        private string Localize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string value = ChildhoodRoomChinese.Translate(session, text);
            value = AdultChineseText.Translate(StudentChineseText.Translate(value));
            return value.Replace("LEFT CLICK", "左键").Replace("RIGHT CLICK", "右键")
                .Replace("MIDDLE CLICK", "中键").Replace("SPACE", "空格").Replace(" / ", "  ");
        }
        private void RoomControls()
        {
            var adjusting = AdultBookProjection.AdjustingFor(session);
            if (adjusting != null)
            {
                Line("Q / Z  调整角度    F  开关灯光");
                if (adjusting.PreviewValid) Line("左键  确认投影");
                Line("C  取消    Esc  暂停"); return;
            }
            var packing = session.adultSuitcase != null ? session.adultSuitcase.roomPickup : null;
            if (packing != null && packing.OwnsRoomInput)
            {
                if (packing.IsHeld) { Line("WASD  移动    鼠标  环顾"); Line("左键  放下并打开公文箱    C  归还"); }
                else Line(packing.Prompt);
                Line("Esc  暂停"); return;
            }
            if (room != null && room.gridPlacement != null && room.gridPlacement.IsActive)
            {
                Line("WASD  移动一格    Q / Z  旋转");
                if (room.gridPlacement.CanConfirm()) Line("左键  确认摆放");
                Line("C  归还    Esc  暂停"); return;
            }
            if (room != null && room.IsHolding)
            {
                if (!room.IsPlacing) Line("WASD  移动    鼠标  环顾");
                else if (room.HeldProp.GetComponent<BookProjectionSource>() != null) Line("鼠标  移动投影");
                else Line("鼠标  调整位置    滚轮  调整距离");
                Line(room.IsPlacing ? "左键  确认摆放" : "左键  进入摆放");
                Line("Q / Z · T / G · F / H  旋转");
                Line((room.CanDropHeld ? "X  放到附近    " : "") + "C  归还    Esc  暂停"); return;
            }
            Line("WASD  移动    鼠标  环顾");
            // Use the exact interaction ray, rather than the legacy fallback that always advertises E.
            if (room != null && room.view != null && session.RoomInputActive)
            {
                RaycastHit hit;
                if (Physics.Raycast(room.view.transform.position, room.view.transform.forward, out hit,
                    session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    var target = hit.collider.GetComponentInParent<LabInteractable>();
                    if (target != null && target.AgeAllowed)
                    {
                        string action = target.Prompt;
                        if (action.StartsWith("E /") || action.StartsWith("E "))
                        {
                            string translated = Localize(action);
                            Line(HasChinese(translated) ? translated : target.kind == InteractionKind.Mirror ? "E  进入镜中世界"
                                : target.kind == InteractionKind.Move || target.kind == InteractionKind.Acquire ? "E  拾取"
                                : target.kind == InteractionKind.Inspect ? "E  查看" : "E  互动");
                        }
                    }
                }
            }
            Line("Esc  暂停");
        }
        private void SideControls()
        {
            var console = session.studentConsole;
            if (console != null && console.IsActive)
            {
                if (!console.IsBlending)
                {
                    Line(KeyName(console.leftKey) + " / " + KeyName(console.rightKey) + "  移动    " + KeyName(console.rotateKey) + "  旋转");
                    if (console.Board != null && !console.Board.IsFalling)
                        Line(KeyName(console.cycleKey) + "  切换积木    " + KeyName(console.dropKey) + "  放下");
                    Line(KeyName(console.useKey) + "  退出游戏机    Esc  暂停");
                }
                return;
            }
            if (session.weights != null && session.weights.IsHolding)
            {
                var w = session.weights;
                Line(KeyName(w.leftKey) + " / " + KeyName(w.rightKey) + " / " + KeyName(w.upKey) + " / " + KeyName(w.downKey) + "  移动书堆");
                Line(KeyName(w.rotateLeftKey) + " / " + KeyName(w.rotateRightKey) + "  旋转    " + Localize(w.ConfirmLabel) + "  放下");
                Line(KeyName(w.deployKey) + "  取消    Tab  返回房间"); return;
            }
            if (session.suitcase != null && session.suitcase.IsHolding)
            {
                var bag = session.suitcase;
                Line("WASD  移动行李箱    " + KeyName(bag.rotateLeftKey) + " / " + KeyName(bag.rotateRightKey) + "  旋转");
                Line(KeyName(bag.openKey) + "  展开 / 合上    " + (bag.useMouseConfirm ? "左键" : KeyName(bag.confirmKey)) + "  放下");
                Line(KeyName(bag.deployKey) + "  收回    Tab  返回房间"); return;
            }
            if (session.adultSuitcase != null && session.adultSuitcase.Held != null)
            {
                Line("WASD  移动公文箱    左键  放下"); Line("V  收回    C  取消    Tab  返回房间"); return;
            }
            if (session.adultMouse != null && session.adultMouse.IsDragging)
            {
                Line("鼠标  拖动    松开左键  放置"); Line("Shift  暂停吸附    C  取消    Tab  返回房间"); return;
            }
            Line("A / D  移动");
            if (session.bubbles != null && session.bubbles.IsCarrying) Line("空格  戳破泡泡");
            else if (session.Profile.AllowedJumps > 0 && (session.side.Grounded || session.side.Air.JumpsUsed < session.Profile.AllowedJumps))
                Line(session.Profile.AllowedJumps > 1 ? "空格  跳跃 / 二段跳" : "空格  跳跃");
            var interactionTarget = side != null ? side.RefreshTarget() : null;
            if (interactionTarget != null)
            {
                if (session.gameObject.scene.name == "Level4WallProjectionTestScene" &&
                    interactionTarget.gameObject.scene == session.gameObject.scene && interactionTarget is HitSwitch)
                    Line(GameLanguage.IsEnglish ? "Interact" : "交互");
                else
                {
                    string translated = Localize(side.Prompt);
                    Line(HasChinese(translated) ? translated : "E  互动");
                }
            }
            if (session.State.Age == LifeAge.Child && session.bubbles != null && session.bubbles.isActiveAndEnabled &&
                session.State.CanUse(session.bubbles.itemId) && !session.bubbles.IsOnCooldown)
                Line("F  使用泡泡棒");
            if (session.State.Age == LifeAge.Student && console != null && console.isActiveAndEnabled &&
                session.State.CanUse(console.itemId) && console.FindZone() != null && session.side.Grounded)
                Line(KeyName(console.useKey) + "  使用游戏机");
            if (session.State.Age == LifeAge.Student)
            {
                if (session.weights != null && session.weights.AvailableCount > 0) Line(KeyName(session.weights.deployKey) + "  取出书堆");
                if (session.suitcase != null && session.State.CanUse(session.suitcase.itemId))
                    Line(KeyName(session.suitcase.deployKey) + (session.suitcase.HasDeployed ? "  收回行李箱" : "  取出行李箱"));
            }
            if (session.State.Age == LifeAge.Adult && session.adultSuitcase != null && session.adultSuitcase.IsCollected)
            {
                if (session.adultSuitcase.HasDeployed) Line("V  收回公文箱");
                else if (session.adultSuitcase.CanDeploy) Line("V  取出公文箱");
            }
            if (bat == null) bat = session.GetComponent<BatController>();
            if (bat != null && bat.isActiveAndEnabled && bat.strikeKey != Key.None && bat.CanStrike) Line(KeyName(bat.strikeKey) + "  向鼠标方向挥棒");
            AdultDraggableBlock hovered;
            if (session.adultMouse != null && session.adultMouse.TryGetHoveredBlock(out hovered) && session.adultMouse.CanBeginDrag(hovered))
                Line("按住左键  拖动积木");
            if (session.State.Age == LifeAge.Elder && CanRevealHoveredWall()) Line("左键  显现隐藏通道");
            Line("Tab  返回房间    Esc  暂停");
        }
        private bool CanRevealHoveredWall()
        {
            if (Mouse.current == null || session.sideCamera == null || !session.SideInputActive) return false;
            if (hiddenRoutes == null) hiddenRoutes = FindObjectsByType<ElderHiddenRoute>(FindObjectsSortMode.None);
            RaycastHit hit;
            if (!Physics.Raycast(session.sideCamera.ScreenPointToRay(Mouse.current.position.ReadValue()), out hit,
                session.sideCamera.farClipPlane, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            foreach (var route in hiddenRoutes)
            {
                if (route == null || route.session != session || !route.isActiveAndEnabled || !route.IsDiscovered || route.IsRevealed || route.IsFading || route.closedBlockers == null) continue;
                foreach (var wall in route.closedBlockers) if (wall != null && hit.collider.transform.IsChildOf(wall.transform)) return true;
            }
            return false;
        }
        private void SuppressWorldLabels()
        {
            if (Time.unscaledTime >= discoverAt)
            {
                discoverAt = Time.unscaledTime + .25f; worldLabels.Clear();
                foreach (var label in FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (label.gameObject.scene != session.gameObject.scene) continue;
                    Transform root = label.transform; while (root.parent != null) root = root.parent;
                    if (root.name == "_Room3D") continue;
                    var renderer = label.GetComponent<Renderer>(); if (renderer != null) worldLabels.Add(renderer);
                    CollectFloatingLabelBackings(label, worldLabels);
                }
            }
            foreach (var renderer in worldLabels) if (renderer != null) renderer.forceRenderingOff = true;
            // The bubble may have been instantiated this frame, after the discovery pass.
            if (session.bubbles != null && session.bubbles.ActiveBubble != null && session.bubbles.ActiveBubble.countdown != null)
            {
                var renderer = session.bubbles.ActiveBubble.countdown.GetComponent<Renderer>();
                if (renderer != null) renderer.forceRenderingOff = true;
            }
        }
        /// <summary>
        /// Only the known builders' floating instruction cards. Physical shop signs,
        /// office noticeboards, doors and level geometry are deliberately excluded.
        /// </summary>
        public static void CollectFloatingLabelBackings(TextMesh label, List<Renderer> output)
        {
            if (label == null || output == null || label.transform.parent == null) return;
            var parent = label.transform.parent;
            string stem = null, first = null, second = null;
            if (parent.name == "_ChildTown_Level01" && label.name.StartsWith("Lettering_", System.StringComparison.Ordinal))
            {
                stem = label.name.Substring("Lettering_".Length);
                if (stem == "01 / LITTLE OAK" || stem == "GATE A" || stem == "GATE B" || stem == "E / HAND IN WAND")
                    first = "Signboard_" + stem;
            }
            else if (label.name.EndsWith("_Chinese", System.StringComparison.Ordinal) && parent.parent != null)
            {
                stem = label.name.Substring(0, label.name.Length - "_Chinese".Length);
                if (parent.name == "06_Wayfinding" && parent.parent.name == "_StudentTown_Level02" &&
                    (stem == "Start" || stem == "Weight" || stem == "Balance" || stem == "Wind" ||
                     stem == "Luggage" || stem == "Console" || stem == "Bat" || stem == "Arrival"))
                { first = stem + "_Board"; second = stem + "_Trim"; }
                else if (parent.parent.name == "_AdultOffice_Level03" &&
                    (stem == "Department" || stem == "Reception" || stem == "GlassNotice" || stem == "NextDepartment" ||
                     stem == "Manager" || stem == "Climb" || stem == "Bridge" || stem == "Exit" ||
                     (parent.name == "11_MechanicWayfinding" &&
                      (stem == "Door_A_Instructions" || stem == "Door_B_Instructions" || stem == "Door_C_Instructions" ||
                       stem == "Door_D_Instructions" || stem == "Door_E_Instructions" || stem == "MouseBlock_01_Guide" ||
                       stem == "MouseBlock_02_Guide" || stem == "MouseBlock_03_Guide"))))
                { first = stem + "_Board"; second = stem + "_Index"; }
            }
            if (first == null) return;
            Transform root = parent; while (root.parent != null) root = root.parent;
            if (root.name != "_MirrorWorld") return;
            // Enumerate rather than Transform.Find: some literal object names contain '/'.
            foreach (Transform sibling in parent)
            {
                if (sibling.name != first && sibling.name != second) continue;
                if (sibling.GetComponentsInChildren<Collider>(true).Length != 0 ||
                    sibling.GetComponentsInChildren<MonoBehaviour>(true).Length != 0) continue;
                var renderer = sibling.GetComponent<Renderer>();
                if (renderer != null && !output.Contains(renderer)) output.Add(renderer);
            }
        }
        private void OnDestroy() { if (runtimeFont != null) Destroy(runtimeFont); }
    }
}
