using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>Renders the existing contextual instructions with reusable key glyphs.</summary>
    [DisallowMultipleComponent]
    public sealed class ControlPromptIcons : MonoBehaviour
    {
        [Min(16)] public float iconHeight = 28;
        [Min(0)] public float actionGap = 22;
        [Min(0)] public float rowGap = 6;
        private RectTransform root;
        private readonly List<ActionView> pool = new List<ActionView>();
        private readonly List<string> visibleIds = new List<string>();
        private string previousText;
        private Font previousFont;
        private UiIconLibrary previousLibrary;
        private float previousWidth, previousIconHeight, previousGap;
        private int previousSize;
        private int previousLanguage = -1;
        private Color previousColor;
        public float Height { get; private set; }
        public int VisibleGlyphCount { get { return visibleIds.Count; } }
        public bool HasControlIcon(string id) { return visibleIds.Contains(id); }
        private static readonly Regex ActionBreak = new Regex(@" {3,}");
        private static readonly Regex KeyBreak = new Regex(@"(/|·|\+)");
        private sealed class ActionView
        {
            public RectTransform root;
            public Text label;
            public readonly List<GlyphView> glyphs = new List<GlyphView>();
        }
        private sealed class GlyphView
        {
            public RectTransform root;
            public Image image;
            public Text separator;
        }

        public bool Present(string instructions, Font font, int fontSize, Color color,
            Vector2 position, float availableWidth, bool visible)
        {
            var library = UiIconLibrary.Default;
            bool ready = library != null && font != null;
            if (!ready || !visible || string.IsNullOrWhiteSpace(instructions))
            {
                if (root != null) root.gameObject.SetActive(false);
                visibleIds.Clear();
                // Force rebuilding on reappearance, even when the instruction text is unchanged.
                previousText = null;
                Height = 0;
                return ready;
            }
            if (root == null)
            {
                root = Rect("ControlIconRows", transform);
                root.anchorMin = root.anchorMax = root.pivot = Vector2.zero;
            }
            root.gameObject.SetActive(true);
            root.anchoredPosition = position;
            availableWidth = Mathf.Max(160, availableWidth);
            if (previousLanguage != GameLanguage.Version || instructions != previousText || font != previousFont || library != previousLibrary ||
                fontSize != previousSize || Mathf.Abs(availableWidth - previousWidth) > .1f ||
                color != previousColor || previousIconHeight != iconHeight || previousGap != actionGap + rowGap)
            {
                previousLanguage = GameLanguage.Version;
                previousText = instructions; previousFont = font; previousSize = fontSize;
                previousLibrary = library; previousWidth = availableWidth; previousColor = color;
                previousIconHeight = iconHeight; previousGap = actionGap + rowGap;
                Rebuild(instructions, font, fontSize, color, availableWidth, library);
            }
            root.sizeDelta = new Vector2(availableWidth, Height);
            return true;
        }

        private void Rebuild(string instructions, Font font, int size, Color color, float width, UiIconLibrary library)
        {
            visibleIds.Clear();
            float y = 0, x = 0, lineHeight = iconHeight;
            int count = 0;
            foreach (string line in instructions.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                x = 0; lineHeight = iconHeight;
                foreach (string section in ActionBreak.Split(line.Trim()))
                {
                    if (string.IsNullOrWhiteSpace(section)) continue;
                    ActionView view = GetAction(count++);
                    view.root.gameObject.SetActive(true);
                    string key, action;
                    SplitAction(section, out key, out action);
                    float keyWidth = BuildKeys(view, key, font, size, color, library);
                    if (keyWidth == 0) action = section.Trim();
                    else if (key.StartsWith("按住", StringComparison.Ordinal)) action = "按住 · " + action;
                    else if (key.StartsWith("松开", StringComparison.Ordinal)) action = "松开 · " + action;
                    Style(view.label, font, size, color);
                    view.label.text = GameLanguage.Text(action);
                    view.label.horizontalOverflow = HorizontalWrapMode.Overflow;
                    float labelWidth = Mathf.Max(1, view.label.preferredWidth + 2);
                    float labelX = keyWidth > 0 ? keyWidth + 8 : 0;
                    float totalWidth = labelX + labelWidth;
                    if (x > 0 && x + totalWidth > width)
                    { y += lineHeight + rowGap; x = 0; lineHeight = iconHeight; }
                    labelWidth = Mathf.Max(40, Mathf.Min(labelWidth, width - labelX));
                    view.label.horizontalOverflow = HorizontalWrapMode.Wrap;
                    view.label.rectTransform.sizeDelta = new Vector2(labelWidth, 200);
                    float actionHeight = Mathf.Max(iconHeight, view.label.preferredHeight + 2);
                    view.label.rectTransform.sizeDelta = new Vector2(labelWidth, actionHeight);
                    view.label.rectTransform.anchoredPosition = new Vector2(labelX, 0);
                    totalWidth = Mathf.Min(width, labelX + labelWidth);
                    view.root.anchoredPosition = new Vector2(x, -y);
                    view.root.sizeDelta = new Vector2(totalWidth, actionHeight);
                    lineHeight = Mathf.Max(lineHeight, actionHeight);
                    x += totalWidth + actionGap;
                }
                if (x > 0) y += lineHeight + rowGap;
            }
            for (int i = count; i < pool.Count; i++) pool[i].root.gameObject.SetActive(false);
            Height = Mathf.Max(iconHeight, y - rowGap);
        }

        private static void SplitAction(string source, out string key, out string action)
        {
            int split = source.IndexOf("  ", StringComparison.Ordinal);
            if (split < 0) split = source.IndexOf(" / ", StringComparison.Ordinal);
            if (split < 0) { key = ""; action = source; return; }
            key = source.Substring(0, split).Trim().TrimEnd('/', ':', '：');
            action = source.Substring(split).Trim().TrimStart('/', ':', '：').TrimStart();
        }

        private float BuildKeys(ActionView action, string key, Font font, int size, Color color, UiIconLibrary library)
        {
            var parts = new List<string>();
            string plain = key.Replace("按住", "").Replace("松开", "").Trim();
            if (string.Equals(plain, "WASD", StringComparison.OrdinalIgnoreCase)) parts.AddRange(new[] { "W", "A", "S", "D" });
            else foreach (var value in KeyBreak.Split(plain)) if (!string.IsNullOrWhiteSpace(value)) parts.Add(value.Trim());
            // Do not erase a key name that is not yet represented by the art library.
            foreach (string part in parts)
                if (!IsSeparator(part) && library.GetControlSprite(ControlId(part)) == null)
                { foreach (var old in action.glyphs) old.root.gameObject.SetActive(false); return 0; }
            float x = 0; int count = 0;
            foreach (string part in parts)
            {
                var glyph = GetGlyph(action, count++);
                glyph.root.gameObject.SetActive(true);
                bool separator = IsSeparator(part);
                glyph.image.enabled = !separator; glyph.separator.enabled = separator;
                float w;
                if (separator)
                {
                    Style(glyph.separator, font, Mathf.Max(12, size - 5), color);
                    glyph.separator.text = part;
                    w = part == "·" ? 12 : 9;
                }
                else
                {
                    string id = ControlId(part); visibleIds.Add(id);
                    Sprite sprite = library.GetControlSprite(id);
                    glyph.image.sprite = sprite;
                    glyph.image.color = color;
                    glyph.image.preserveAspect = true;
                    w = iconHeight * sprite.rect.width / Mathf.Max(1, sprite.rect.height);
                }
                glyph.root.anchoredPosition = new Vector2(x, 0);
                glyph.root.sizeDelta = new Vector2(w, iconHeight);
                x += w + 3;
            }
            for (int i = count; i < action.glyphs.Count; i++) action.glyphs[i].root.gameObject.SetActive(false);
            return Mathf.Max(0, x - 3);
        }
        private static bool IsSeparator(string value) { return value == "/" || value == "·" || value == "+"; }
        public static string ControlId(string key)
        {
            string value = key.Trim().ToLowerInvariant();
            switch (value)
            {
                case "左键": return "mouse_left_outline";
                case "右键": return "mouse_right_outline";
                case "中键": return "mouse_scroll_outline";
                case "鼠标": return "mouse_move";
                case "滚轮": return "mouse_scroll_vertical_outline";
                case "空格": case "space": return "keyboard_space_outline";
                case "esc": case "escape": return "keyboard_escape_outline";
                case "leftshift": case "rightshift": case "shift": return "keyboard_shift_outline";
                case "leftctrl": case "rightctrl": case "ctrl": return "keyboard_ctrl_outline";
                case "leftalt": case "rightalt": case "alt": return "keyboard_alt_outline";
                case "uparrow": return "keyboard_arrow_up_outline";
                case "downarrow": return "keyboard_arrow_down_outline";
                case "leftarrow": return "keyboard_arrow_left_outline";
                case "rightarrow": return "keyboard_arrow_right_outline";
                case "backquote": return "keyboard_tilde_outline";
                case "return": return "keyboard_enter_outline";
            }
            if (value.StartsWith("digit", StringComparison.Ordinal)) value = value.Substring(5);
            return "keyboard_" + value + "_outline";
        }
        private ActionView GetAction(int index)
        {
            while (pool.Count <= index)
            {
                var view = new ActionView { root = Rect("Action_" + pool.Count, root) };
                view.label = Rect("ActionLabel", view.root).gameObject.AddComponent<Text>();
                AddShadow(view.label);
                pool.Add(view);
            }
            return pool[index];
        }
        private static GlyphView GetGlyph(ActionView action, int index)
        {
            while (action.glyphs.Count <= index)
            {
                var view = new GlyphView { root = Rect("Key_" + action.glyphs.Count, action.root) };
                var imageRect = Rect("Icon", view.root); Stretch(imageRect);
                view.image = imageRect.gameObject.AddComponent<Image>();
                view.image.raycastTarget = false; AddShadow(view.image);
                var textRect = Rect("Separator", view.root); Stretch(textRect);
                view.separator = textRect.gameObject.AddComponent<Text>();
                view.separator.raycastTarget = false; AddShadow(view.separator);
                action.glyphs.Add(view);
            }
            return action.glyphs[index];
        }
        private static RectTransform Rect(string name, Transform parent)
        {
            var value = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            value.SetParent(parent, false);
            value.anchorMin = value.anchorMax = value.pivot = new Vector2(0, 1);
            return value;
        }
        private static void Stretch(RectTransform value)
        { value.anchorMin = Vector2.zero; value.anchorMax = Vector2.one; value.offsetMin = value.offsetMax = Vector2.zero; }
        private static void Style(Text value, Font font, int size, Color color)
        {
            value.font = font; value.fontSize = size; value.color = color;
            value.raycastTarget = false; value.resizeTextForBestFit = false;
            value.alignment = TextAnchor.MiddleLeft; value.verticalOverflow = VerticalWrapMode.Overflow;
        }
        private static void AddShadow(Graphic value)
        {
            var shadow = value.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .8f); shadow.effectDistance = new Vector2(1, -1);
        }
        private void OnDisable() { if (root != null) root.gameObject.SetActive(false); previousText = null; }
    }
}
