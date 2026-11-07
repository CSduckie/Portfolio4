using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
namespace MirrorOfLife
{
    public sealed class LabPresentation : MonoBehaviour
    {
        public GameSession session;
        public CinemachineRig cameraRig;
        public Transform sideCamera;
        public Transform mirrorCamera;
        public Renderer mirrorSurfaceRenderer;
        public Renderer[] roomAccents;
        public GameObject[] ageDressing;
        public TextMesh roomTitle;
        [Header("Side-view camera")]
        [Tooltip("Sample the room camera's post-processing volumes for the playable side view and mirror overlays.")]
        public bool useRoomPostProcessing;
        [Tooltip("Additional grading volumes for the playable side camera and full-screen mirror image.")]
        public LayerMask sideOnlyVolumeLayers;
        [Tooltip("Legacy follow setting. Migrated once to Cinemachine Follow damping when upgrading; edit Cinemachine Follow afterwards.")]
        [Min(0f)] public float cameraFollowSharpness=0f;
        [Tooltip("Room-to-side world magnification. Match the room block sizes to this scale.")]
        [Min(.01f)] public float projectionWorldScale=1f;
        public bool useLevelBounds;
        public float levelMinX=180f,levelMaxX=268f;
        [Tooltip("At the left end, align the side camera's visible edge with Level Min X.")]
        public bool alignLeftViewportToLevelBound;
        [Tooltip("Lowest camera follow centre. Lower this for routes authored below the original ground plane.")]
        public float minimumFollowY=3.2f;
        [HideInInspector] public int mirrorRendererIndex=-1;
        private MaterialPropertyBlock mirrorBlock;
        private UniversalAdditionalCameraData sideEffects;
        private Camera overlayCamera;
        private RenderTexture overlayTexture;
        private RawImage overlayImage;
        private bool bookViewExpanded;
        private float savedSideSize;
        private void ConfigureBookView()
        {
            var interactor = session.checkpoints != null ? session.checkpoints.interactor : null;
            var book = interactor != null && interactor.IsPlacing && interactor.HeldProp != null
                ? interactor.HeldProp.GetComponent<BookProjectionSource>() : null;
            bool expand = book != null && session.State.Mode == WorldMode.Room &&
                (interactor.gridPlacement == null || !interactor.gridPlacement.IsActive);
            if (expand && !bookViewExpanded)
            { savedSideSize = session.sideCamera.orthographicSize; bookViewExpanded = true; }
            if (!expand && !bookViewExpanded) return;
            float size = expand ? Mathf.Max(savedSideSize, book.previewOrthographicSize) : savedSideSize;
            session.sideCamera.orthographicSize = size;
            if (cameraRig != null && cameraRig.isActiveAndEnabled && cameraRig.IsConfigured)
                cameraRig.SetSideLens(size);
            if (!expand) bookViewExpanded = false;
        }
        private void Awake()
        {
            if (!useRoomPostProcessing || session == null || session.roomCamera == null || session.sideCamera == null) return;
            var roomEffects = session.roomCamera.GetComponent<UniversalAdditionalCameraData>();
            if (roomEffects == null) return;
            sideEffects = session.sideCamera.GetUniversalAdditionalCameraData();
            sideEffects.renderPostProcessing = roomEffects.renderPostProcessing;
            sideEffects.volumeLayerMask = roomEffects.volumeLayerMask.value | sideOnlyVolumeLayers.value;
            // Local time-of-day volumes are authored around the room, far from the side route.
            sideEffects.volumeTrigger = roomEffects.volumeTrigger != null ? roomEffects.volumeTrigger : session.roomCamera.transform;
            session.sideCamera.allowHDR = session.roomCamera.allowHDR;
        }
        private void Start() { ApplyAge(); SyncMirrorView(); }

        // Physical screens are graded by the room camera. Canvas overlays bypass that pass.
        public Texture OverlayMirrorTexture(RawImage image)
        {
            var feed = session.mirrorCamera;
            if (sideEffects == null || !sideEffects.renderPostProcessing || feed.targetTexture == null)
                return feed.targetTexture;

            if (overlayCamera == null)
            {
                var view = new GameObject("Camera_MirrorOverlay", typeof(Camera));
                view.transform.SetParent(feed.transform, false);
                overlayCamera = view.GetComponent<Camera>();
                var effects = overlayCamera.GetUniversalAdditionalCameraData();
                effects.SetRenderer(mirrorRendererIndex);
                effects.renderPostProcessing = true;
                effects.renderShadows = sideEffects.renderShadows;
                effects.volumeLayerMask = sideEffects.volumeLayerMask;
                effects.volumeTrigger = sideEffects.volumeTrigger;
                effects.antialiasing = sideEffects.antialiasing;
                effects.antialiasingQuality = sideEffects.antialiasingQuality;
                overlayTexture = new RenderTexture(feed.targetTexture.descriptor) { name = "Graded Mirror Overlay", filterMode = feed.targetTexture.filterMode };
                overlayTexture.wrapMode = feed.targetTexture.wrapMode;
            }
            overlayImage = image;
            if (!overlayCamera.enabled || overlayCamera.targetTexture == null) SyncOverlayCamera();
            return overlayTexture;
        }

        private void SyncOverlayCamera()
        {
            var feed = session.mirrorCamera;
            overlayCamera.CopyFrom(feed);
            overlayCamera.targetTexture = overlayTexture;
            overlayCamera.aspect = feed.aspect;
            overlayCamera.enabled = true;
        }

        private void OnDisable()
        {
            if (overlayCamera != null) overlayCamera.enabled = false;
        }

        private void OnDestroy()
        {
            if (overlayCamera != null) Destroy(overlayCamera.gameObject);
            if (overlayTexture != null) Destroy(overlayTexture);
        }
        public void ApplyAge()
        {
            for(int i=0;i<ageDressing.Length;i++) ageDressing[i].SetActive(i==(int)session.State.Age);
            var block=new MaterialPropertyBlock(); block.SetColor("_BaseColor",session.Profile.accent);
            foreach(Renderer r in roomAccents) r.SetPropertyBlock(block);
            if(roomTitle!=null) roomTitle.text=session.Profile.displayName.ToUpperInvariant()+" / M1 SYSTEMS LAB";
        }
        private MirrorGridPlacement GridPlacement
        {
            get
            {
                if(session==null || session.checkpoints==null || session.checkpoints.interactor==null) return null;
                var grid=session.checkpoints.interactor.gridPlacement;
                return grid!=null && grid.enabled ? grid : null;
            }
        }
        private Vector2 MirrorWorldSize
        {
            get
            {
                var scale=mirrorSurfaceRenderer.transform.lossyScale;
                return new Vector2(Mathf.Max(.01f,Mathf.Abs(scale.x)),Mathf.Max(.01f,Mathf.Abs(scale.y)));
            }
        }
        private void ConfigureGridView()
        {
            // A fixed magnification keeps projected block sizes stable across aspect and mirror scale changes.
            if(GridPlacement==null || mirrorSurfaceRenderer==null || session.sideCamera==null) return;
            if(isActiveAndEnabled && cameraRig!=null && cameraRig.isActiveAndEnabled && cameraRig.IsConfigured && !cameraRig.matchMirrorProjectionScale) return;
            var size=MirrorWorldSize;
            var camera=session.sideCamera;
            var crop=MirrorTransition.FitView(size.x/size.y,Mathf.Max(.01f,camera.aspect));
            float orthographicSize=size.y*Mathf.Max(.01f,projectionWorldScale)/(2f*Mathf.Max(.0001f,crop.height));
            if(isActiveAndEnabled && cameraRig!=null && cameraRig.isActiveAndEnabled && cameraRig.IsConfigured)
                cameraRig.SetSideLens(orthographicSize);
            else { camera.orthographic=true; camera.orthographicSize=orthographicSize; }
        }
        private float SideFollowX(float actorX, float halfHeight)
        {
            float origin = (int)session.State.Age * 36f;
            if (!useLevelBounds) return Mathf.Clamp(actorX + 2.4f, origin + 6f, origin + 24f);
            float right = levelMaxX - 6f;
            float leftInset = alignLeftViewportToLevelBound ? halfHeight * session.sideCamera.aspect : 6f;
            return Mathf.Clamp(actorX + 2.4f, Mathf.Min(levelMinX + leftInset, right), right);
        }

        public void SyncMirrorView()
        {
            ConfigureBookView();
            bool console = session.studentConsole != null && session.studentConsole.IsActive;
            if (!console) ConfigureGridView();
            var grid=GridPlacement;
            if (console) session.studentConsole.ApplyCamera();
            else if(isActiveAndEnabled && cameraRig!=null && cameraRig.isActiveAndEnabled && cameraRig.IsConfigured)
            {
                Vector3 p=session.side.transform.position;
                float x=SideFollowX(p.x,cameraRig.sideVirtualCamera.Lens.OrthographicSize);
                cameraRig.UpdateSideView(new Vector3(x,Mathf.Max(minimumFollowY,p.y+1.7f),p.z),
                    cameraRig.sideVirtualCamera.Lens.OrthographicSize,grid!=null && grid.IsActive);
            }
            // One live composition is shared by the mirror, unfolding sheet and playable world.
            var feed=session.mirrorCamera; var source=session.sideCamera; var target=feed.targetTexture;
            feed.CopyFrom(source); feed.targetTexture=target; feed.aspect=source.aspect;
            mirrorCamera.SetPositionAndRotation(sideCamera.position,sideCamera.rotation);
            // The feed is visible only in the room or while its image is unfolding.
            feed.enabled=session.State==null || session.State.Mode==WorldMode.Room || session.IsTransitioning;
            if (overlayCamera != null)
            {
                if (overlayImage != null && overlayImage.isActiveAndEnabled) SyncOverlayCamera();
                else overlayCamera.enabled = false;
            }
            if(mirrorSurfaceRenderer!=null)
            {
                var scale=mirrorSurfaceRenderer.transform.lossyScale;
                Rect uv=MirrorTransition.FitView(scale.x/scale.y,source.aspect);
                if(mirrorBlock==null) mirrorBlock=new MaterialPropertyBlock();
                mirrorSurfaceRenderer.GetPropertyBlock(mirrorBlock);
                // Cube front UVs are rotated 180 degrees; UI RawImage uses the normal orientation.
                mirrorBlock.SetVector("_BaseMap_ST",new Vector4(-uv.width,-uv.height,uv.xMax,uv.yMax));
                mirrorSurfaceRenderer.SetPropertyBlock(mirrorBlock);
            }
        }
        private void LateUpdate()
        {
            var grid=GridPlacement;
            // A placement board must stay still while WASD moves its piece.
            if(!(session.studentConsole != null && session.studentConsole.IsActive) && (cameraRig==null || !cameraRig.isActiveAndEnabled || !cameraRig.IsConfigured) && (grid==null || !grid.IsActive))
            {
                Vector3 p=session.side.transform.position;
                float x=SideFollowX(p.x,session.sideCamera.orthographicSize);
                Vector3 target=new Vector3(x,Mathf.Max(minimumFollowY,p.y+1.7f),p.z-20f);
                sideCamera.position=cameraFollowSharpness<=0f ? target :
                    Vector3.Lerp(sideCamera.position,target,1-Mathf.Exp(-cameraFollowSharpness*Time.unscaledDeltaTime));
            }
            // Update the playable view first so the mirror texture uses this frame's final pose.
            SyncMirrorView();
        }
    }
}
