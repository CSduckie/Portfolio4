using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>Shared presentation for dialogue and inspection hints. Position the card; show or hide the whole card.</summary>
    public sealed class PromptCard
    {
        private const float SidePadding = 16f, VerticalPadding = 8f;
        public RectTransform Rect { get; }
        public Text Label { get; }

        private string measuredText;
        private float measuredWidth;
        private int measuredSize;
        private Font measuredFont;
        private bool measuredSingleLine;

        public PromptCard(Transform parent, string labelName)
        {
            var panel = new GameObject(labelName + "_Backdrop", typeof(RectTransform), typeof(Image));
            Rect = (RectTransform)panel.transform;
            Rect.SetParent(parent, false);
            var background = panel.GetComponent<Image>();
            background.color = Color.black;
            background.raycastTarget = false;

            var textObject = new GameObject(labelName, typeof(RectTransform), typeof(Text));
            Label = textObject.GetComponent<Text>();
            var inner = Label.rectTransform;
            inner.SetParent(Rect, false);
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.offsetMin = new Vector2(SidePadding, VerticalPadding);
            inner.offsetMax = -inner.offsetMin;
            Label.alignment = TextAnchor.MiddleCenter;
            Label.color = Color.white;
            Label.raycastTarget = false;
            Label.supportRichText = false;
            Label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        public void Fit(string text, Font font, int size, float maxWidth, bool singleLine = false)
        {
            Label.text = text;
            if (measuredText == text && Mathf.Approximately(measuredWidth, maxWidth) &&
                measuredSize == size && measuredFont == font && measuredSingleLine == singleLine) return;
            measuredText = text;
            measuredWidth = maxWidth;
            measuredSize = size;
            measuredFont = font;
            measuredSingleLine = singleLine;

            Label.font = font;
            Label.fontSize = size;
            Label.horizontalOverflow = singleLine ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
            float available = Mathf.Max(1f, maxWidth - 2f * SidePadding);
            float natural = Mathf.Ceil(Label.preferredWidth) + 2f;
            if (singleLine && natural > available)
            {
                Label.fontSize = Mathf.Max(1, Mathf.FloorToInt(size * available / natural));
                natural = Mathf.Ceil(Label.preferredWidth) + 2f;
            }
            Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(natural, available) + 2f * SidePadding);
            Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(Label.fontSize, Mathf.Ceil(Label.preferredHeight) + 2f) + 2f * VerticalPadding);
        }
    }
}
