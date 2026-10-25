using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    // The same live mirror feed used by free block placement, shared by both HUDs.
    public sealed class PlacementMirrorPreview : MonoBehaviour
    {
        public GameSession session;
        public RoomInteractor interactor;
        public Font font;
        public bool showPreview = true;
        [Range(240, 640)] public float width = 432;
        private GameObject panel;
        private RawImage picture;
        private Text caption;
        public bool IsVisible { get { return panel != null && panel.activeInHierarchy; } }

        private void Build()
        {
            panel = new GameObject("PlacementMirrorPreview", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(transform, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0);
            rect.anchoredPosition = new Vector2(-24, 166);
            var backing = panel.GetComponent<Image>();
            backing.color = new Color(.025f, .06f, .085f, .96f); backing.raycastTarget = false;
            var label = new GameObject("Caption", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(panel.transform, false); caption = label.GetComponent<Text>();
            caption.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            caption.fontSize = 18; caption.alignment = TextAnchor.MiddleLeft;
            caption.color = new Color(.85f, .92f, .93f); caption.raycastTarget = false;
            var textRect = caption.rectTransform;
            textRect.anchorMin = textRect.anchorMax = textRect.pivot = new Vector2(0, 1);
            textRect.anchoredPosition = new Vector2(12, -8);
            var image = new GameObject("MirrorFeed", typeof(RectTransform), typeof(RawImage));
            image.transform.SetParent(panel.transform, false); picture = image.GetComponent<RawImage>();
            picture.raycastTarget = false; picture.color = Color.white;
            var imageRect = picture.rectTransform;
            imageRect.anchorMin = imageRect.anchorMax = imageRect.pivot = Vector2.zero;
            imageRect.anchoredPosition = new Vector2(12, 12);
            panel.SetActive(false);
        }

        private void LateUpdate()
        {
            if (panel == null) Build();
            bool visible = showPreview && session != null && session.State != null &&
                session.State.Mode == WorldMode.Room && interactor != null && interactor.IsPlacing &&
                (interactor.gridPlacement == null || !interactor.gridPlacement.IsActive) &&
                !session.MenuOpen && !session.IsTransitioning && session.mirrorCamera != null &&
                session.mirrorCamera.targetTexture != null && session.projection != null;
            panel.SetActive(visible);
            if (!visible) return;
            var canvas = (RectTransform)transform;
            float available = Mathf.Max(160, canvas.rect.width - 48);
            float panelWidth = Mathf.Min(Mathf.Clamp(width, 240, 640), available - 24);
            Vector3 scale = session.projection.mirrorSurface.lossyScale;
            float aspect = Mathf.Max(.1f, Mathf.Abs(scale.x / scale.y));
            float height = panelWidth / aspect;
            panel.GetComponent<RectTransform>().sizeDelta = new Vector2(panelWidth + 24, height + 56);
            picture.rectTransform.sizeDelta = new Vector2(panelWidth, height);
            caption.rectTransform.sizeDelta = new Vector2(panelWidth, 28);
            caption.text = "LIVE MIRROR / AIM > ROTATE > CLICK";
            picture.texture = session.mirrorCamera.targetTexture;
            picture.uvRect = MirrorTransition.FitView(aspect, session.sideCamera.aspect);
        }

        private void OnDisable() { if (panel != null) panel.SetActive(false); }
        private void OnDestroy() { if (panel != null) Destroy(panel); }
    }
}
