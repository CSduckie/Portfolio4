using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(11000)]
    public sealed class TeacherProximityLine : MonoBehaviour
    {
        public Canvas canvas;
        [Tooltip("Interaction that owns this dialogue. Defaults to the goal on the speaker.")]
        public SideInteractable goal;
        [Min(.1f)] public float radius = 3.2f;
        public float heightAboveGoal = 1.25f;
        public string chinese = "上交你的玩具，学校里不可以带。";
        public string english = "Hand in your toy. Toys aren't allowed at school.";
        [Min(12)] public int fontSize = 24;
        [Tooltip("Maximum dialogue width in canvas units. Zero keeps short lines on a single row.")]
        [Min(0)] public float wrapWidth;
        public Font font;

        private PromptCard card;
        private Font displayFont;
        private Font fallbackFont;

        private void Awake() { if (goal == null) goal = GetComponent<LevelGoal>(); }

        private void LateUpdate()
        {
            var session = goal != null ? goal.session : null;
            if (canvas == null || session == null || !goal.CanInteract(session) || session.sideCamera == null ||
                (goal is LevelGoal child && child.IsComplete) || (goal is StudentLevelGoal student && student.IsComplete) ||
                (SideInteractor.InteractionOrigin(session) - goal.InteractionPosition).sqrMagnitude > radius * radius)
            {
                Hide();
                return;
            }

            var screen = session.sideCamera.WorldToScreenPoint(transform.position + Vector3.up * heightAboveGoal);
            var root = (RectTransform)canvas.transform;
            var canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (screen.z <= 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, canvasCamera, out var point))
            {
                Hide();
                return;
            }

            if (card == null) CreateLabel(session, root);
            const float margin = 10f;
            Rect bounds = root.rect;
            float width = Mathf.Max(1f, bounds.width - margin * 2f);
            string line = GameLanguage.IsEnglish ? english : chinese;
            card.Rect.gameObject.SetActive(true);
            card.Fit(line, displayFont, fontSize, wrapWidth > 0 ? Mathf.Min(width, wrapWidth) : width, singleLine: wrapWidth <= 0);
            float halfWidth = card.Rect.rect.width * .5f;
            float halfHeight = card.Rect.rect.height * .5f;
            point.x = Mathf.Clamp(point.x, bounds.xMin + margin + halfWidth, bounds.xMax - margin - halfWidth);
            point.y = Mathf.Clamp(point.y, bounds.yMin + margin + halfHeight, bounds.yMax - margin - halfHeight);
            card.Rect.anchoredPosition = point;
        }

        private void CreateLabel(GameSession session, RectTransform root)
        {
            card = new PromptCard(root, "TeacherProximityLine_Label");
            card.Rect.anchorMin = card.Rect.anchorMax = root.pivot;
            displayFont = font != null ? font : ChildhoodRoomChinese.ResolveFont(session);
            var hud = canvas.GetComponentInChildren<LabHud>(true);
            if (displayFont == null && hud != null && hud.controls != null) displayFont = hud.controls.font;
            if (displayFont == null)
            {
                fallbackFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "SimHei", "PingFang SC", "Arial Unicode MS" }, fontSize);
                displayFont = fallbackFont != null ? fallbackFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }

        private void Hide() { if (card != null && card.Rect != null) card.Rect.gameObject.SetActive(false); }
        private void OnDisable() { Hide(); }
        private void OnDestroy()
        {
            if (card != null && card.Rect != null) Destroy(card.Rect.gameObject);
            if (fallbackFont != null) Destroy(fallbackFont);
        }
    }
}
