using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>A scene-local, terminal ending activated by an elder's memorial.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/World/Elder Memorial Ending")]
    public sealed class ElderMemorialEnding : SideInteractable
    {
        public enum EndingPhase { Idle, FadingToBlack, Black, RevealingMessage, Complete }

        [Header("Completion")]
        public string goalId = "elder_level_04";
        public string[] requiredPuzzleIds = { "elder_lighter_handover", "elder_book_clue" };

        [Header("Ending presentation")]
        [Min(.01f)] public float fadeToBlackSeconds = 1.8f;
        [Min(0f)] public float blackHoldSeconds = .35f;
        [Min(.01f)] public float textFadeSeconds = 1.2f;
        public string chineseMessage = "你度过了一生。";
        public string englishMessage = "You lived a life.";
        public Font font;
        [Range(24, 96)] public int fontSize = 44;

        public EndingPhase CurrentPhase { get; private set; }
        public bool HasStarted { get { return CurrentPhase != EndingPhase.Idle; } }
        public bool IsComplete { get { return session != null && session.State != null &&
            !string.IsNullOrWhiteSpace(goalId) && session.State.CompletedPuzzles.Contains(goalId); } }
        public float BlackAlpha { get { return black != null ? black.color.a : 0f; } }
        public float MessageAlpha { get { return message != null ? message.color.a : 0f; } }

        private GameSession endingSession;
        private SessionState endingState;
        private bool ownsSessionLock;
        private float phaseTime;
        private GameObject overlay;
        private Image black;
        private Text message;
        private Font runtimeFont;

        public ElderMemorialEnding() { ageMask = 8; displayName = "回望一生"; }

        private void OnEnable() { GameLanguage.Changed += RefreshMessage; }
        private void OnDisable()
        {
            GameLanguage.Changed -= RefreshMessage;
            ReleasePresentation();
        }
        private void OnDestroy()
        {
            ReleasePresentation();
            if (runtimeFont != null) Destroy(runtimeFont);
        }

        public bool RequirementsMet(GameSession user = null)
        {
            user = ResolveSession(user);
            if (user == null || user.State == null || !AgeAllowed(user) || string.IsNullOrWhiteSpace(goalId)) return false;
            if (requiredPuzzleIds != null) foreach (string id in requiredPuzzleIds)
                if (string.IsNullOrWhiteSpace(id) || !user.State.CompletedPuzzles.Contains(id)) return false;
            return true;
        }

        public override bool CanInteract(GameSession user)
        {
            return !HasStarted && !IsComplete && user != null &&
                (session == null || session == user) && gameObject.scene == user.gameObject.scene && base.CanInteract(user);
        }

        public override string GetPrompt(GameSession user)
        {
            if (HasStarted || IsComplete) return string.Empty;
            if (!RequirementsMet(user)) return GameLanguage.IsEnglish ?
                "There are still memories along the path" : "沿途仍有未完成的回忆";
            return GameLanguage.IsEnglish ? "E / Reflect on your life" : "E / 回望一生";
        }

        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (!CanInteract(user) || !AdultInteractionRules.InReach(this, user) || !RequirementsMet(user)) return false;
            EnsureOverlay();
            endingSession = user;
            endingState = user.State;
            // Reuse the session's atomic input/timer gate without loading a scene or
            // changing global time. This blocks Tab, resets, movement and item use.
            user.BeginSceneChange();
            ownsSessionLock = true;
            CurrentPhase = EndingPhase.FadingToBlack;
            phaseTime = 0f;
            SetAlpha(black, 0f);
            SetAlpha(message, 0f);
            user.Notify();
            return true;
        }

        private void Update()
        {
            if (!ownsSessionLock) return;
            // External editor resets must not leave a stale black overlay/input lock.
            if (endingSession == null || endingSession.State != endingState)
            { ReleasePresentation(); return; }
            if (CurrentPhase == EndingPhase.Complete) return;
            phaseTime += Time.unscaledDeltaTime;
            switch (CurrentPhase)
            {
                case EndingPhase.FadingToBlack:
                    float fade = SafeDuration(fadeToBlackSeconds, 1.8f, .01f);
                    SetAlpha(black, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(phaseTime / fade)));
                    if (phaseTime >= fade) NextPhase(EndingPhase.Black);
                    break;
                case EndingPhase.Black:
                    if (phaseTime >= SafeDuration(blackHoldSeconds, .35f, 0f)) NextPhase(EndingPhase.RevealingMessage);
                    break;
                case EndingPhase.RevealingMessage:
                    float reveal = SafeDuration(textFadeSeconds, 1.2f, .01f);
                    SetAlpha(message, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(phaseTime / reveal)));
                    if (phaseTime >= reveal)
                    {
                        NextPhase(EndingPhase.Complete);
                        endingState.CompletedPuzzles.Add(goalId);
                        endingSession.Notify();
                        // Keep this session locked on the final card. OnDisable/scene
                        // unload releases only the lock owned by this component.
                    }
                    break;
            }
        }

        private void NextPhase(EndingPhase phase) { CurrentPhase = phase; phaseTime = 0f; }
        private static float SafeDuration(float value, float fallback, float minimum)
        { return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, minimum, 30f); }
        private static void SetAlpha(Graphic graphic, float alpha)
        {
            if (graphic == null) return;
            Color color = graphic.color; color.a = alpha; graphic.color = color;
        }

        private void EnsureOverlay()
        {
            if (overlay != null) return;
            // A separate, scene-owned root avoids inheriting the tombstone's scale.
            overlay = new GameObject("ElderMemorialEnding_Overlay", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(overlay, gameObject.scene);
            Canvas canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32767;
            CanvasScaler scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;

            var blackObject = new GameObject("Black", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            blackObject.transform.SetParent(overlay.transform, false);
            black = blackObject.GetComponent<Image>();
            Stretch(black.rectTransform, Vector2.zero, Vector2.one);
            black.color = new Color(0f, 0f, 0f, 0f);
            black.raycastTarget = true;

            var messageObject = new GameObject("EndingMessage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            messageObject.transform.SetParent(overlay.transform, false);
            message = messageObject.GetComponent<Text>();
            Stretch(message.rectTransform, new Vector2(.1f, .35f), new Vector2(.9f, .65f));
            message.alignment = TextAnchor.MiddleCenter;
            message.color = new Color(1f, 1f, 1f, 0f);
            message.fontSize = fontSize;
            message.resizeTextForBestFit = true;
            message.resizeTextMinSize = 24;
            message.resizeTextMaxSize = Mathf.Max(24, fontSize);
            message.supportRichText = false;
            message.raycastTarget = false;
            Font resolved = font != null ? font : ChildhoodRoomChinese.ResolveFont(session);
            if (resolved == null)
            {
                if (runtimeFont == null) runtimeFont = Font.CreateDynamicFontFromOSFont(new[] {
                    "Microsoft YaHei", "Microsoft YaHei UI", "Noto Sans CJK SC", "SimHei", "Arial Unicode MS"
                }, fontSize);
                resolved = runtimeFont;
            }
            if (resolved == null) resolved = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            message.font = resolved;
            RefreshMessage();
        }

        private static void Stretch(RectTransform rect, Vector2 minimum, Vector2 maximum)
        {
            rect.anchorMin = minimum; rect.anchorMax = maximum;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        }

        private void RefreshMessage()
        { if (message != null) message.text = GameLanguage.IsEnglish ? englishMessage : chineseMessage; }

        private void ReleasePresentation()
        {
            if (ownsSessionLock)
            {
                ownsSessionLock = false;
                if (endingSession != null) endingSession.EndSceneChange();
            }
            endingSession = null;
            endingState = null;
            CurrentPhase = EndingPhase.Idle;
            phaseTime = 0f;
            if (overlay != null) Destroy(overlay);
            overlay = null; black = null; message = null;
        }
    }
}
