using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>A single unobtrusive bottom caption, local to its owning childhood scene.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/Childhood/Room Subtitle")]
    public sealed class ChildhoodRoomSubtitle : MonoBehaviour
    {
        public const float DefaultBottomMargin = 100f;
        public GameSession session;
        public Font font;
        [Range(12, 36)] public int fontSize = 22;
        [Tooltip("字幕底边距（1920×1080 基准），默认位于常规交互提示上方。")]
        [Min(0)] public float bottomMargin = DefaultBottomMargin;
        public Text Label { get; private set; }
        public bool IsVisible { get { return Label != null && Label.gameObject.activeInHierarchy; } }
        private GameObject uiRoot;
        private Font runtimeFont;
        private float until;

        public static ChildhoodRoomSubtitle For(GameSession owner)
        {
            if (owner == null) return null;
            var value = owner.GetComponent<ChildhoodRoomSubtitle>();
            if (value == null) value = owner.gameObject.AddComponent<ChildhoodRoomSubtitle>();
            value.session = owner;
            return value;
        }
        private void Awake() { if (session == null) session = GetComponent<GameSession>(); }
        public void EnsureUI()
        {
            if (Label != null)
            {
                Label.rectTransform.anchoredPosition = new Vector2(0, bottomMargin);
                return;
            }
            uiRoot = new GameObject("ChildhoodSubtitleCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            uiRoot.transform.SetParent(transform, false);
            var canvas = uiRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150; // Below mirror (200) and scene iris (32767).
            var scaler = uiRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            var child = new GameObject("Subtitle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            child.transform.SetParent(uiRoot.transform, false);
            Label = child.GetComponent<Text>();
            var rect = Label.rectTransform;
            rect.anchorMin = new Vector2(.08f, 0); rect.anchorMax = new Vector2(.92f, 0);
            rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(0, bottomMargin);
            rect.sizeDelta = new Vector2(0, 44);
            Label.font = ResolveFont(); Label.fontSize = fontSize;
            Label.alignment = TextAnchor.MiddleCenter;
            Label.color = Color.white; Label.raycastTarget = false;
            Label.supportRichText = false;
            Label.horizontalOverflow = HorizontalWrapMode.Overflow;
            Label.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = child.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .8f); shadow.effectDistance = new Vector2(1, -1);
            child.SetActive(false);
        }
        private Font ResolveFont()
        {
            if (font != null) return font;
            var chineseFont = ChildhoodRoomChinese.ResolveFont(session);
            if (chineseFont != null) return chineseFont;
            if (runtimeFont == null)
                runtimeFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "Microsoft YaHei UI", "Noto Sans CJK SC", "SimHei", "Arial Unicode MS" }, fontSize);
            return runtimeFont;
        }
        public void Show(string text, float seconds = 4f)
        {
            if (!isActiveAndEnabled || session == null || session.State == null ||
                session.State.Age != LifeAge.Child || !session.RoomInputActive || string.IsNullOrEmpty(text)) return;
            EnsureUI();
            Label.font = ResolveFont(); Label.fontSize = fontSize;
            Label.text = text;
            until = Time.unscaledTime + (float.IsNaN(seconds) || float.IsInfinity(seconds) ? 4f : Mathf.Max(.1f, seconds));
            Label.gameObject.SetActive(true);
        }
        private void Update()
        {
            if (Label == null || !Label.gameObject.activeSelf) return;
            if (session == null || session.State == null || session.State.Age != LifeAge.Child ||
                !session.RoomInputActive || Time.unscaledTime >= until)
                Label.gameObject.SetActive(false);
        }
        private void OnDisable() { if (Label != null) Label.gameObject.SetActive(false); }
        private void OnDestroy()
        {
            if (runtimeFont != null) Destroy(runtimeFont);
            if (uiRoot != null) Destroy(uiRoot);
        }
    }
}
