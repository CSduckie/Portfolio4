using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    [AddComponentMenu("Mirror Of Life/UI/Checkpoint Toast")]
    public sealed class CheckpointToastHud : MonoBehaviour
    {
        public GameSession session;
        [Header("Animation (seconds)")]
        [Min(.01f)] public float fadeInDuration = .5f;
        [Min(0)] public float holdDuration = 1.4f;
        [Min(.01f)] public float fadeOutDuration = .8f;
        [Header("Top-left layout")]
        public Vector2 screenMargin = new Vector2(28, 28);
        [Min(12)] public int fontSize = 24;
        public Color textColor = new Color(.97f, .98f, 1, 1);
        public Font font;
        [SerializeField] private Text label;
        private CanvasGroup visibility;
        private CheckpointService subscribed;
        private Font runtimeFont;
        private float elapsed;
        private bool showing;
        public bool IsShowing { get { return showing; } }
        public float Alpha { get { return visibility != null ? visibility.alpha : 0; } }
        public string DisplayedText { get { return label != null ? label.text : ""; } }

        private void Awake() { Build(); }
        private void OnEnable() { Build(); Subscribe(); Cancel(); }
        private void OnDisable() { Unsubscribe(); Cancel(); }
        private void OnDestroy() { Unsubscribe(); if (runtimeFont != null) Destroy(runtimeFont); }

        // Called by the prefab/scene finishing pass as well as runtime startup.
        // There is intentionally no Image/backing or raycast-blocking element.
        public void Build()
        {
            visibility = GetComponent<CanvasGroup>();
            visibility.blocksRaycasts = false;
            visibility.interactable = false;
            visibility.alpha = 0;
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(screenMargin.x, -screenMargin.y);
            rect.sizeDelta = new Vector2(400, 48);
            if (label == null)
            {
                var child = transform.Find("Label");
                if (child != null) label = child.GetComponent<Text>();
                if (label == null)
                {
                    var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
                    go.transform.SetParent(transform, false);
                    label = go.GetComponent<Text>();
                }
            }
            var labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            label.text = GameLanguage.Text("到达检查点");
            label.fontSize = fontSize;
            label.color = textColor;
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.resizeTextForBestFit = false;
            label.raycastTarget = false;
            var shadow = label.GetComponent<Shadow>();
            if (shadow == null) shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .65f);
            shadow.effectDistance = new Vector2(1, -1);
            ResolveFont();
        }
        private void ResolveFont()
        {
            if (label == null) return;
            Font resolved = font != null ? font : ChildhoodRoomChinese.ResolveFont(session);
            // Keep preview assets independent of machine-specific transient font objects.
            if (resolved == null && Application.isPlaying)
            {
                if (runtimeFont == null)
                    runtimeFont = Font.CreateDynamicFontFromOSFont(new[] {
                        "Microsoft YaHei", "Microsoft YaHei UI", "Noto Sans CJK SC", "SimHei", "Arial Unicode MS"
                    }, fontSize);
                resolved = runtimeFont;
            }
            if (resolved != null) label.font = resolved;
        }
        private void Subscribe()
        {
            var next = session != null ? session.checkpoints : null;
            if (subscribed == next) return;
            Unsubscribe();
            subscribed = next;
            if (subscribed == null) return;
            subscribed.CheckpointReached += ShowArrival;
            subscribed.CheckpointPresentationReset += Cancel;
            ResolveFont();
        }
        private void Unsubscribe()
        {
            if (subscribed == null) return;
            subscribed.CheckpointReached -= ShowArrival;
            subscribed.CheckpointPresentationReset -= Cancel;
            subscribed = null;
        }
        private void ShowArrival()
        {
            if (session == null || session.State == null || session.State.Mode != WorldMode.Side) return;
            elapsed = 0;
            showing = true;
            visibility.alpha = 0;
        }
        public void Cancel()
        {
            showing = false;
            elapsed = 0;
            if (visibility != null) visibility.alpha = 0;
        }
        private void LateUpdate()
        {
            if (label != null) label.text = GameLanguage.Text("到达检查点");
            Subscribe();
            if (!showing) return;
            if (session == null || session.State == null || session.State.Mode != WorldMode.Side ||
                session.IsTransitioning || session.IsChangingScene)
            { Cancel(); return; }
            if (session.MenuOpen || session.BookInputBlocked) { visibility.alpha = 0; return; }
            elapsed += Time.unscaledDeltaTime;
            float fadeIn = Mathf.Max(.01f, fadeInDuration);
            float hold = Mathf.Max(0, holdDuration);
            float fadeOut = Mathf.Max(.01f, fadeOutDuration);
            if (elapsed < fadeIn) visibility.alpha = Mathf.SmoothStep(0, 1, elapsed / fadeIn);
            else if (elapsed < fadeIn + hold) visibility.alpha = 1;
            else if (elapsed < fadeIn + hold + fadeOut)
                visibility.alpha = Mathf.SmoothStep(1, 0, (elapsed - fadeIn - hold) / fadeOut);
            else Cancel();
        }
    }
}
