using UnityEngine;

namespace MirrorOfLife
{
    /// <summary>Shows the existing mirror composition on a normal-UV monitor, without rendering another camera.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer))]
    [DefaultExecutionOrder(10000)]
    public sealed class MirrorFeedMonitor : MonoBehaviour
    {
        public GameSession session;
        [Tooltip("Physical screen width / height. The mirror image is fitted inside this area with black bars.")]
        [Min(.01f)] public float screenAspect = .7975f / .435f;

        static readonly int TextureId = Shader.PropertyToID("_MirrorTexture");
        static readonly int SourceRectId = Shader.PropertyToID("_SourceRect");
        static readonly int ContentRectId = Shader.PropertyToID("_ContentRect");
        static readonly int AvailableId = Shader.PropertyToID("_FeedAvailable");
        MeshRenderer screen;
        MaterialPropertyBlock properties;

        public RenderTexture SourceTexture { get; private set; }
        public Rect SourceCrop { get; private set; } = new Rect(0, 0, 1, 1);
        public Rect ContentRect { get; private set; } = new Rect(0, 0, 1, 1);
        public float ImageAspect { get; private set; } = 1;
        public bool HasLiveTexture { get; private set; }
        public MeshRenderer ScreenRenderer { get { return screen != null ? screen : GetComponent<MeshRenderer>(); } }

        void OnEnable() { Refresh(); }
        void LateUpdate() { Refresh(); }
        void OnValidate() { screenAspect = Mathf.Max(.01f, screenAspect); }

        /// <summary>Safe from the main thread in Edit or Play Mode; only writes this renderer's property block.</summary>
        public void Refresh()
        {
            if (screen == null) screen = GetComponent<MeshRenderer>();
            if (screen == null) return;
            SourceTexture = null;
            SourceCrop = ContentRect = new Rect(0, 0, 1, 1);
            ImageAspect = 1;
            HasLiveTexture = false;

            var presentation = session != null ? session.presentation : null;
            var mirror = presentation != null ? presentation.mirrorSurfaceRenderer : null;
            if (isActiveAndEnabled && session != null && session.mirrorCamera != null &&
                session.sideCamera != null && mirror != null)
            {
                Vector3 size = mirror.transform.lossyScale;
                ImageAspect = Mathf.Max(.01f, Mathf.Abs(size.x) / Mathf.Max(.0001f, Mathf.Abs(size.y)));
                SourceTexture = session.mirrorCamera.targetTexture;
                // LabPresentation uses the same crop. Its negative scale only compensates the cube's front UVs;
                // this independent monitor plane has normal UVs and must not receive that 180-degree flip.
                SourceCrop = MirrorTransition.FitView(ImageAspect, session.sideCamera.aspect);
                ContentRect = MirrorTransition.FitView(ImageAspect, Mathf.Max(.01f, screenAspect));
                HasLiveTexture = SourceTexture != null && SourceTexture.IsCreated();
            }

            if (properties == null) properties = new MaterialPropertyBlock();
            screen.GetPropertyBlock(properties);
            properties.SetTexture(TextureId, HasLiveTexture ? (Texture)SourceTexture : Texture2D.blackTexture);
            properties.SetVector(SourceRectId, ToVector(SourceCrop));
            properties.SetVector(ContentRectId, ToVector(ContentRect));
            properties.SetFloat(AvailableId, HasLiveTexture ? 1 : 0);
            screen.SetPropertyBlock(properties);
        }

        void OnDisable() { Refresh(); }
        static Vector4 ToVector(Rect rect) { return new Vector4(rect.x, rect.y, rect.width, rect.height); }
    }
}
