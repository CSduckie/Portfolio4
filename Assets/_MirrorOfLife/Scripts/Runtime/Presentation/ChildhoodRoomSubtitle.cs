using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>Displays one inspection caption for the selected life stage in its owning room.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(23000)] // Place the card after the contextual controls have settled.
    [AddComponentMenu("Mirror Of Life/Childhood/Room Subtitle")]
    public sealed class ChildhoodRoomSubtitle : MonoBehaviour
    {
        public const float DefaultBottomMargin = 100f;
        private const float FadeOutSeconds = .5f;
        public GameSession session;
        public LifeAge stageAge = LifeAge.Child;
        public Font font;
        [Range(12, 36)] public int fontSize = 22;
        [Tooltip("字幕底边距（1920×1080 基准），默认位于常规交互提示上方。")]
        [Min(0)] public float bottomMargin = DefaultBottomMargin;
        [Tooltip("字幕中心距屏幕底部的固定高度（1920×1080 基准）。设为 0 时自动避让按键提示。")]
        [Min(0)] public float fixedCenterFromBottom;
        public Text Label => card?.Label;
        public bool IsVisible { get { return Label != null && Label.gameObject.activeInHierarchy; } }
        private GameObject uiRoot;
        private PromptCard card;
        private CanvasGroup cardOpacity;
        private RectTransform controlsRect;
        private readonly Vector3[] corners = new Vector3[4];
        private Font runtimeFont;
        private Font displayFont;
        private float until;
        private bool fadeOut;
        private string sourceText;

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
            if (Label != null) return;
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
            card = new PromptCard(uiRoot.transform, "Subtitle");
            cardOpacity = card.Rect.gameObject.AddComponent<CanvasGroup>();
            cardOpacity.blocksRaycasts = false;
            cardOpacity.interactable = false;
            card.Rect.anchorMin = card.Rect.anchorMax = card.Rect.pivot = new Vector2(.5f, 0f);
            var chinese = session != null ? session.GetComponent<ChildhoodRoomChinese>() : null;
            if (chinese != null && chinese.hud != null && chinese.hud.controls != null)
                controlsRect = chinese.hud.controls.rectTransform;
            card.Rect.gameObject.SetActive(false);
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
        public void Show(string text, float seconds = 4f, bool fadeOut = false)
        {
            if (!isActiveAndEnabled || session == null || session.State == null ||
                session.State.Age != stageAge || !session.RoomInputActive || string.IsNullOrEmpty(text)) return;
            EnsureUI();
            displayFont = ResolveFont();
            sourceText = text;
            until = Time.unscaledTime + (float.IsNaN(seconds) || float.IsInfinity(seconds) ? 4f : Mathf.Max(.1f, seconds));
            this.fadeOut = fadeOut;
            if (fadeOut) until += FadeOutSeconds;
            cardOpacity.alpha = 1f;
            card.Rect.gameObject.SetActive(true);
            LayoutCard();
        }
        private void LayoutCard()
        {
            var root = (RectTransform)uiRoot.transform;
            card.Fit(GameLanguage.Text(sourceText), displayFont, fontSize, Mathf.Min(620f, root.rect.width * .85f));
            if (fixedCenterFromBottom > 0f)
            {
                card.Rect.pivot = new Vector2(.5f, .5f);
                card.Rect.anchoredPosition = new Vector2(0f, fixedCenterFromBottom);
                return;
            }
            card.Rect.pivot = new Vector2(.5f, 0f);
            float bottom = bottomMargin;
            if (controlsRect != null && controlsRect.gameObject.activeInHierarchy)
            {
                controlsRect.GetWorldCorners(corners);
                float controlsRight = root.InverseTransformPoint(corners[2]).x;
                float cardLeft = root.rect.center.x - card.Rect.rect.width * .5f;
                if (controlsRight + 12f > cardLeft)
                    bottom = Mathf.Max(bottom, root.InverseTransformPoint(corners[2]).y - root.rect.yMin + 12f);
            }
            card.Rect.anchoredPosition = new Vector2(0f, bottom);
        }
        private void LateUpdate()
        {
            if (!IsVisible) return;
            if (session == null || session.State == null || session.State.Age != stageAge ||
                !session.RoomInputActive || Time.unscaledTime >= until)
                card.Rect.gameObject.SetActive(false);
            else
            {
                if (fadeOut) cardOpacity.alpha = Mathf.Clamp01((until - Time.unscaledTime) / FadeOutSeconds);
                LayoutCard();
            }
        }
        private void OnDisable() { if (card != null && card.Rect != null) card.Rect.gameObject.SetActive(false); }
        private void OnDestroy()
        {
            if (runtimeFont != null) Destroy(runtimeFont);
            if (uiRoot != null) Destroy(uiRoot);
        }
    }
}
