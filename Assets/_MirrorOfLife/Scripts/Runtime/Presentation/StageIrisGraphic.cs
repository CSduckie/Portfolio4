using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>
    /// Opaque black outside a circular aperture. Use under a full-screen
    /// ScreenSpaceOverlay Canvas with ConstantPixelSize scaling.
    /// </summary>
    [AddComponentMenu("Mirror Of Life/UI/Stage Iris Graphic")]
    [RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
    public sealed class StageIrisGraphic : MaskableGraphic
    {
        public const int CircleSegments = 256;
        private const float CornerMargin = 2f;

        [SerializeField] private Vector2 center = new Vector2(.5f, .5f);
        [SerializeField, Range(0f, 1f)] private float aperture = 1f;

        /// <summary>Viewport coordinates with the origin at the bottom-left.</summary>
        public Vector2 Center { get { return center; } }
        /// <summary>Zero is fully black; one is fully clear.</summary>
        public float Aperture { get { return aperture; } }

        public void SetAperture(Vector2 normalizedViewportCenter, float value)
        {
            Vector2 nextCenter = new Vector2(
                FiniteUnit(normalizedViewportCenter.x, .5f),
                FiniteUnit(normalizedViewportCenter.y, .5f));
            float nextAperture = FiniteUnit(value, 0f);
            if (center == nextCenter && aperture == nextAperture) return;
            center = nextCenter;
            aperture = nextAperture;
            SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            color = Color.black;
            raycastTarget = true;
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            SetVerticesDirty();
        }

        /// <summary>
        /// Radius whose regular polygon encloses every viewport corner, even
        /// when the focus is near an edge. The small margin prevents seams.
        /// </summary>
        public static float CoverRadius(Rect viewport, Vector2 localCenter)
        {
            float dx = Mathf.Max(Mathf.Abs(viewport.xMin - localCenter.x),
                Mathf.Abs(viewport.xMax - localCenter.x));
            float dy = Mathf.Max(Mathf.Abs(viewport.yMin - localCenter.y),
                Mathf.Abs(viewport.yMax - localCenter.y));
            return Mathf.Sqrt(dx * dx + dy * dy) /
                Mathf.Cos(Mathf.PI / CircleSegments) + CornerMargin;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect viewport = rectTransform.rect;
            if (viewport.width <= 0f || viewport.height <= 0f) return;

            float open = FiniteUnit(aperture, 0f);
            if (open >= 1f) return;

            Color32 black = new Color32(0, 0, 0, 255);
            if (open <= 0f)
            {
                // An explicit quad guarantees the closed state has no hole or seam.
                mesh.AddVert(new Vector3(viewport.xMin, viewport.yMin), black, Vector2.zero);
                mesh.AddVert(new Vector3(viewport.xMin, viewport.yMax), black, Vector2.zero);
                mesh.AddVert(new Vector3(viewport.xMax, viewport.yMax), black, Vector2.zero);
                mesh.AddVert(new Vector3(viewport.xMax, viewport.yMin), black, Vector2.zero);
                mesh.AddTriangle(0, 1, 2);
                mesh.AddTriangle(2, 3, 0);
                return;
            }

            Vector2 focus = new Vector2(
                viewport.xMin + viewport.width * FiniteUnit(center.x, .5f),
                viewport.yMin + viewport.height * FiniteUnit(center.y, .5f));
            float outerRadius = CoverRadius(viewport, focus);
            float innerRadius = open * outerRadius;

            // Construct the circle in local pixels rather than normalized UVs,
            // so a wide or portrait viewport cannot stretch it into an ellipse.
            // The renderer clips the outer ring to the screen viewport.
            for (int i = 0; i < CircleSegments; i++)
            {
                float angle = (2f * Mathf.PI * i) / CircleSegments;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(focus + direction * innerRadius, black, Vector2.zero);
                mesh.AddVert(focus + direction * outerRadius, black, Vector2.zero);
            }
            for (int i = 0; i < CircleSegments; i++)
            {
                int inner = i * 2;
                int outer = inner + 1;
                int nextInner = ((i + 1) % CircleSegments) * 2;
                int nextOuter = nextInner + 1;
                mesh.AddTriangle(inner, outer, nextOuter);
                mesh.AddTriangle(nextOuter, nextInner, inner);
            }
        }

        private static float FiniteUnit(float value, float nanFallback)
        {
            return float.IsNaN(value) ? nanFallback : Mathf.Clamp01(value);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            center = new Vector2(FiniteUnit(center.x, .5f), FiniteUnit(center.y, .5f));
            aperture = FiniteUnit(aperture, 0f);
            base.OnValidate();
        }
#endif
    }
}
