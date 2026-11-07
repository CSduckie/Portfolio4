using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
namespace MirrorOfLife
{
    /// <summary>Unfolds the live mirror image; the room actor adopts the final exit view when the transition commits.</summary>
    public sealed class MirrorTransition : MonoBehaviour
    {
        public GameSession session;
        public Transform mirrorSurface;
        public Camera transitCamera;
        public RawImage sheet;
        [Tooltip("Keep the alignment view at the player's grounded eye height, fitting tall mirrors without lifting the camera.")]
        public bool groundAlignedView;

        public bool IsActive { get; private set; }
        public bool IsPlacementTransition { get; private set; }
        public float Progress { get; private set; }
        public Rect SheetViewport { get; private set; }
        public bool SheetVisible { get { return sheet != null && sheet.gameObject.activeSelf; } }
        private AudioListener listener;
        private MirrorGridPlacement placementOwner;
        private GameTuning Tuning { get { return session.tuning; } }
        private void Awake()
        {
            listener = transitCamera.GetComponent<AudioListener>();
            transitCamera.enabled = false; listener.enabled = false;
            sheet.raycastTarget = false; sheet.gameObject.SetActive(false);
        }
        public void Begin(WorldMode target)
        {
            if (IsActive || session.MenuOpen || session.State.Mode == target) return;
            IsActive = true; IsPlacementTransition=false; placementOwner=null; Progress = 0;
            session.UpdateCursor();
            StartCoroutine(Cross(target));
        }
        public bool BeginPlacement(MirrorGridPlacement owner)
        {
            if(!isActiveAndEnabled || IsActive || owner==null || !owner.IsActive ||
                session==null || session.State==null || session.MenuOpen || session.State.Mode!=WorldMode.Room) return false;
            placementOwner=owner; IsPlacementTransition=true; IsActive=true; Progress=0;
            session.UpdateCursor();
            StartCoroutine(OpenPlacement());
            return true;
        }
        public bool CancelPlacement(MirrorGridPlacement owner)
        {
            if(!IsActive || !IsPlacementTransition || placementOwner!=owner) return false;
            StopAllCoroutines();
            IsActive=false; IsPlacementTransition=false; placementOwner=null; Progress=0;
            HideTransitionView();
            // Also support a direct abort, in addition to Grid.Stop calling this after deactivation.
            if(owner!=null && owner.IsActive)
            {
                if(owner.interactor!=null) owner.interactor.ReturnHeld();
                else owner.Stop();
            }
            if(session!=null && session.State!=null) session.UpdateCursor();
            return true;
        }
        public static Rect FitView(float imageAspect, float viewAspect)
        {
            imageAspect = Mathf.Max(0.01f, imageAspect); viewAspect = Mathf.Max(0.01f, viewAspect);
            float width = Mathf.Min(1, imageAspect / viewAspect);
            float height = Mathf.Min(1, viewAspect / imageAspect);
            return new Rect((1-width)*0.5f, (1-height)*0.5f, width, height);
        }
        private void CopyView(Camera source)
        {
            var rig=session.presentation.cameraRig;
            if(rig!=null && rig.isActiveAndEnabled && rig.IsConfigured) rig.CopyTransitionView(source);
            else
            {
                transitCamera.CopyFrom(source);
                transitCamera.targetTexture = null; transitCamera.rect = new Rect(0,0,1,1);
                transitCamera.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
            }
            var from=source.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var to=transitCamera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if(from!=null && to!=null)
            {
                to.renderShadows=from.renderShadows; to.renderPostProcessing=from.renderPostProcessing;
                if (session.presentation.useRoomPostProcessing)
                {
                    to.volumeLayerMask=from.volumeLayerMask; to.volumeTrigger=from.volumeTrigger;
                }
                to.antialiasing=from.antialiasing; to.antialiasingQuality=from.antialiasingQuality;
                to.SetRenderer(source==session.sideCamera ? session.presentation.mirrorRendererIndex : ResolveRendererIndex(from));
            }
            transitCamera.enabled = true;
        }
        private static int ResolveRendererIndex(UniversalAdditionalCameraData source)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) return -1;
            // Follow the room camera's actual renderer, including scene-specific lighting settings.
            var defaultRenderer = pipeline.GetRenderer(-1);
            var sourceRenderer = source.scriptableRenderer;
            if (sourceRenderer == null || object.ReferenceEquals(sourceRenderer, defaultRenderer)) return -1;
            var renderers = pipeline.renderers;
            for (int i = 0; i < renderers.Length; i++)
                if (object.ReferenceEquals(renderers[i], sourceRenderer)) return i;
            return -1;
        }
        private void HideWorldViews()
        {
            session.roomCamera.enabled = false; session.sideCamera.enabled = false;
            session.roomCamera.GetComponent<AudioListener>().enabled = false;
            session.sideCamera.GetComponent<AudioListener>().enabled = false;
            listener.enabled = true;
        }
        private Vector3 AlignedPosition(Quaternion facing)
        {
            // Fit the complete floor mirror before unfolding, even when E is pressed very close to it.
            float halfFov = session.roomCamera.fieldOfView * Mathf.Deg2Rad * 0.5f;
            float heightDistance = mirrorSurface.lossyScale.y / (2*Mathf.Tan(halfFov)*0.78f);
            float widthDistance = mirrorSurface.lossyScale.x / (2*Mathf.Tan(halfFov)*session.roomCamera.aspect*0.78f);
            float distance = Mathf.Max(Tuning.mirrorStandOff, Mathf.Max(heightDistance,widthDistance));
            Vector3 aligned = mirrorSurface.position - facing * Vector3.forward * distance;
            if (!groundAlignedView || session.room == null) return aligned;
            // A tall mirror can be above a child's eye line. Its off-centre viewport rectangle
            // is already supported by ProjectMirror/Unfold; keep the camera level and grounded.
            Vector3 grounded = session.room.GroundedEyePosition(aligned, facing);
            float verticalReach = mirrorSurface.lossyScale.y * .5f +
                Mathf.Abs(mirrorSurface.position.y - grounded.y);
            heightDistance = verticalReach / (Mathf.Tan(halfFov) * .78f);
            distance = Mathf.Max(Tuning.mirrorStandOff, Mathf.Max(heightDistance, widthDistance));
            aligned = mirrorSurface.position - facing * Vector3.forward * distance;
            aligned.y = grounded.y;
            return session.room.GroundedEyePosition(aligned, facing);
        }
        public Rect ProjectMirror()
        {
            // A Cube's front face is local -Z. Bounds would include the thickness and lose the precise seam.
            Vector3 a = transitCamera.WorldToViewportPoint(mirrorSurface.TransformPoint(new Vector3(-0.5f,-0.5f,-0.5f)));
            Vector3 b = transitCamera.WorldToViewportPoint(mirrorSurface.TransformPoint(new Vector3(0.5f,0.5f,-0.5f)));
            return Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Max(a.x,b.x),Mathf.Max(a.y,b.y));
        }
        private void SetSheet(Rect viewport)
        {
            SheetViewport = viewport;
            var rect = sheet.rectTransform;
            rect.anchorMin = viewport.min; rect.anchorMax = viewport.max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            sheet.texture = session.presentation.OverlayMirrorTexture(sheet);
            sheet.uvRect = FitView(session.sideCamera.aspect * viewport.width / Mathf.Max(0.001f,viewport.height), session.sideCamera.aspect);

        }
        private IEnumerator EnterImage(Vector3 aligned,Quaternion facing)
        {
            CopyView(session.roomCamera); HideWorldViews();
            yield return MoveView(aligned,facing,Tuning.mirrorAlignSeconds,0,0.28f);
            session.presentation.SyncMirrorView();
            Rect origin=ProjectMirror();
            SetSheet(origin); sheet.gameObject.SetActive(true);
            yield return Unfold(origin,new Rect(0,0,1,1),Tuning.mirrorTravelSeconds,0.28f,0.9f);
            CopyView(session.sideCamera);
            yield return HoldImage(Tuning.mirrorRevealSeconds,0.9f,1);
        }
        private IEnumerator OpenPlacement()
        {
            // Start from a rendered source view, even when a physics callback opens placement.
            while(Time.inFixedTimeStep) yield return null;
            Quaternion facing=Quaternion.LookRotation(mirrorSurface.forward,Vector3.up);
            yield return EnterImage(AlignedPosition(facing),facing);
            var owner=placementOwner;
            HideTransitionView();
            IsActive=false; IsPlacementTransition=false; placementOwner=null; Progress=1;
            // Placement opens a view of the paused world, without committing a world crossing.
            if(owner!=null && owner.isActiveAndEnabled && owner.IsActive) owner.CompleteEntry();
            else if(session!=null && session.State!=null) session.RestoreWorldView();
        }
        private void HideTransitionView()
        {
            if(sheet!=null) sheet.gameObject.SetActive(false);
            if(transitCamera!=null) transitCamera.enabled=false;
            if(listener!=null) listener.enabled=false;
        }
        private IEnumerator Cross(WorldMode target)
        {
            while(Time.inFixedTimeStep) yield return null;
            bool entering = target == WorldMode.Side;
            Quaternion facing = Quaternion.LookRotation(mirrorSurface.forward,Vector3.up);
            Vector3 aligned = AlignedPosition(facing);
            if(entering)
            {
                yield return EnterImage(aligned,facing);
            }
            else
            {
                session.presentation.SyncMirrorView();
                // The full-screen live sheet covers the camera handoff to the room completely.
                SetSheet(new Rect(0,0,1,1)); sheet.gameObject.SetActive(true);
                CopyView(session.roomCamera); HideWorldViews();
                Vector3 exitEye=session.room.GroundedEyePosition(aligned,facing);
                SetViewPose(exitEye,facing);
                Rect destination=ProjectMirror();
                yield return HoldImage(Tuning.mirrorRevealSeconds,0,0.1f);
                yield return Unfold(new Rect(0,0,1,1),destination,Tuning.mirrorTravelSeconds,0.1f,1);
                sheet.gameObject.SetActive(false);
                session.room.AdoptViewPose(transitCamera.transform.position,transitCamera.transform.rotation,groundedPose:true);
            }
            sheet.gameObject.SetActive(false);
            transitCamera.enabled=false; listener.enabled=false;
            IsActive=false; Progress=1;
            session.CompleteTransition(target);
        }
        private IEnumerator Unfold(Rect from,Rect to,float seconds,float start,float end)
        {
            seconds=Mathf.Max(0.01f,seconds);
            for(float elapsed=0;elapsed<seconds;elapsed+=Time.unscaledDeltaTime)
            {
                float t=elapsed/seconds, eased=Mathf.SmoothStep(0,1,t);
                var rect=new Rect(Vector2.Lerp(from.position,to.position,eased),Vector2.Lerp(from.size,to.size,eased));
                SetSheet(rect);
                Progress=Mathf.Lerp(start,end,t); yield return null;
            }
            SetSheet(to); Progress=end;
        }
        private void SetViewPose(Vector3 position,Quaternion rotation)
        {
            var rig=session.presentation.cameraRig;
            if(rig!=null && rig.isActiveAndEnabled && rig.IsConfigured) rig.SetTransitionPose(position,rotation);
            else transitCamera.transform.SetPositionAndRotation(position,rotation);
        }
        private IEnumerator MoveView(Vector3 position,Quaternion rotation,float seconds,float start,float end)
        {
            Vector3 p=transitCamera.transform.position; Quaternion q=transitCamera.transform.rotation;
            seconds=Mathf.Max(0.01f,seconds);
            for(float elapsed=0;elapsed<seconds;elapsed+=Time.unscaledDeltaTime)
            {
                float t=elapsed/seconds, eased=Mathf.SmoothStep(0,1,t);
                SetViewPose(Vector3.Lerp(p,position,eased),Quaternion.Slerp(q,rotation,eased));
                Progress=Mathf.Lerp(start,end,t); yield return null;
            }
            SetViewPose(position,rotation); Progress=end;
        }
        private IEnumerator HoldImage(float seconds,float start,float end)
        {
            seconds=Mathf.Max(0.01f,seconds);
            for(float elapsed=0;elapsed<seconds;elapsed+=Time.unscaledDeltaTime)
            { Progress=Mathf.Lerp(start,end,elapsed/seconds); yield return null; }
            Progress=end;
        }
        private void OnDisable()
        {
            StopAllCoroutines();
            bool interrupted=IsActive, wasPlacement=IsPlacementTransition;
            var owner=placementOwner;
            IsActive=false; IsPlacementTransition=false; placementOwner=null;
            HideTransitionView();
            if(wasPlacement && owner!=null && owner.IsActive)
            {
                if(owner.interactor!=null) owner.interactor.ReturnHeld();
                else owner.Stop();
            }
            if(interrupted && session!=null && session.isActiveAndEnabled && session.State!=null)
            {
                if(!wasPlacement && session.projection!=null && session.State.Mode==WorldMode.Room) session.projection.CancelEntry();
                session.RestoreWorldView();
            }
        }
    }
}
