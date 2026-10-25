using Unity.Cinemachine;
using UnityEngine;
namespace MirrorOfLife
{
    // Separate channels keep the room, side world and unfolding view independent.
    [DefaultExecutionOrder(-5)]
    [DisallowMultipleComponent]
    public sealed class CinemachineRig : MonoBehaviour
    {
        public GameSession session;
        [Tooltip("Automatically calibrate side Orthographic Size from the mirror and projection scale. Disable for direct Cinemachine lens control; projected grid sizes can change.")]
        public bool matchMirrorProjectionScale=true;
        public CinemachineBrain roomBrain,sideBrain,transitionBrain;
        public CinemachineCamera roomVirtualCamera,sideVirtualCamera,transitionVirtualCamera;
        public Transform roomViewTarget,sideFollowTarget;
        private int roomFrame=-1,sideFrame=-1;
        private Vector3 lastRoomPosition,lastSideTarget;
        private Quaternion lastRoomRotation;
        private LensSettings lastRoomLens,lastSideLens;
        private bool sideFrozen;
        private bool sideSnapRequested;
        private bool followWasEnabled;
        private Vector3 frozenSidePosition;
        private Quaternion frozenSideRotation;
        private bool pendingRoomSnap,pendingSideUpdate,pendingSideFrozen,pendingTransitionPose;
        private Vector3 pendingSideTarget,pendingTransitionPosition;
        private Quaternion pendingTransitionRotation;
        private float pendingSideSize;
        private Camera pendingTransitionSource;
        public bool IsConfigured
        {
            get { return session!=null && roomBrain!=null && sideBrain!=null && transitionBrain!=null &&
                roomVirtualCamera!=null && sideVirtualCamera!=null && transitionVirtualCamera!=null &&
                roomViewTarget!=null && sideFollowTarget!=null; }
        }
        private void Awake()
        {
            if(session==null) session=FindFirstObjectByType<GameSession>();
            if(session!=null) Bind(session);
        }
        public void Bind(GameSession value)
        {
            session=value;
            if(session==null || session.room==null || roomVirtualCamera==null ||
                sideVirtualCamera==null || transitionVirtualCamera==null || sideFollowTarget==null) return;
            if(roomViewTarget==null || roomViewTarget==session.roomCamera.transform)
            {
                if(session.room.view!=null && session.room.view!=session.roomCamera.transform)
                    roomViewTarget=session.room.view;
                else
                {
                    var previous=session.room.view!=null ? session.room.view : session.roomCamera.transform;
                    var anchor=new GameObject("ViewTarget_Cinemachine");
                    anchor.transform.SetParent(session.room.transform,false);
                    anchor.transform.SetPositionAndRotation(previous.position,previous.rotation);
                    roomViewTarget=anchor.transform;
                }
            }
            session.room.view=roomViewTarget;
            session.presentation.cameraRig=this;
            roomBrain=ConfigureBrain(session.roomCamera,OutputChannels.Channel01);
            sideBrain=ConfigureBrain(session.sideCamera,OutputChannels.Channel02);
            transitionBrain=ConfigureBrain(session.transition.transitCamera,OutputChannels.Channel03);
            roomVirtualCamera.OutputChannel=OutputChannels.Channel01;
            sideVirtualCamera.OutputChannel=OutputChannels.Channel02;
            transitionVirtualCamera.OutputChannel=OutputChannels.Channel03;
            roomVirtualCamera.Follow=roomViewTarget;
            sideVirtualCamera.Follow=sideFollowTarget;
            roomVirtualCamera.StandbyUpdate=sideVirtualCamera.StandbyUpdate=transitionVirtualCamera.StandbyUpdate=
                CinemachineVirtualCameraBase.StandbyUpdateMode.Always;
        }
        private static CinemachineBrain ConfigureBrain(Camera output,OutputChannels channel)
        {
            var brain=output.GetComponent<CinemachineBrain>();
            if(brain==null) brain=output.gameObject.AddComponent<CinemachineBrain>();
            brain.ChannelMask=channel;
            brain.UpdateMethod=CinemachineBrain.UpdateMethods.ManualUpdate;
            brain.BlendUpdateMethod=CinemachineBrain.BrainUpdateMethods.LateUpdate;
            brain.IgnoreTimeScale=true;
            brain.DefaultBlend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut,0f);
            brain.LensModeOverride=new CinemachineBrain.LensModeOverrideSettings
                { Enabled=true,DefaultMode=output.orthographic ? LensSettings.OverrideModes.Orthographic : LensSettings.OverrideModes.Perspective };
            return brain;
        }
        private void Update() { SyncRoomView(); FlushTransitionRequests(); }
        private void LateUpdate()
        {
            SyncRoomView();
            if(pendingSideUpdate)
            {
                pendingSideUpdate=false;
                if(session!=null && session.presentation!=null && session.presentation.isActiveAndEnabled)
                    UpdateSideView(pendingSideTarget,pendingSideSize,pendingSideFrozen);
            }
            FlushTransitionRequests();
        }
        private void FlushTransitionRequests()
        {
            if(Time.inFixedTimeStep) return;
            var source=pendingTransitionSource;
            bool hasPose=pendingTransitionPose;
            Vector3 position=pendingTransitionPosition;
            Quaternion rotation=pendingTransitionRotation;
            pendingTransitionSource=null;pendingTransitionPose=false;
            if(source!=null) CopyTransitionView(source);
            if(hasPose) SetTransitionPose(position,rotation);
        }
        public void SyncRoomView(bool snap=false)
        {
            if(!isActiveAndEnabled || !IsConfigured || !roomBrain.isActiveAndEnabled) return;
            // Physics callbacks may request a cut, but Cinemachine's manual clock is render-only.
            if(Time.inFixedTimeStep) { pendingRoomSnap|=snap; return; }
            snap|=pendingRoomSnap;pendingRoomSnap=false;
            bool sameFrame=roomFrame==Time.frameCount;
            bool changed=(lastRoomPosition-roomViewTarget.position).sqrMagnitude>.0000000001f ||
                Quaternion.Angle(lastRoomRotation,roomViewTarget.rotation)>.00001f ||
                !LensSettings.AreEqual(ref lastRoomLens,ref roomVirtualCamera.Lens);
            if(sameFrame && !snap && !changed) return;
            // Same-frame handoffs are explicit cuts; normal rendered frames damp exactly once.
            bool cut=snap || sameFrame || roomFrame<0;
            if(cut) roomVirtualCamera.CancelDamping(true);
            roomBrain.ManualUpdate(Time.frameCount,cut ? 0f : Time.unscaledDeltaTime);
            roomFrame=Time.frameCount;
            lastRoomPosition=roomViewTarget.position;lastRoomRotation=roomViewTarget.rotation;
            lastRoomLens=roomVirtualCamera.Lens;
        }
        // Respawn and stage changes are cuts; ordinary movement keeps Cinemachine damping.
        public void RequestSideSnap() { sideSnapRequested=true; }
        public void SetSideLens(float orthographicSize)
        {
            if(sideVirtualCamera==null) return;
            sideVirtualCamera.Lens.OrthographicSize=Mathf.Max(.01f,orthographicSize);
            sideVirtualCamera.Lens.ModeOverride=LensSettings.OverrideModes.Orthographic;
        }
        public void UpdateSideView(Vector3 target,float orthographicSize,bool frozen)
        {
            if(!isActiveAndEnabled || !IsConfigured || !sideBrain.isActiveAndEnabled) return;
            if(Time.inFixedTimeStep)
            {
                SetSideLens(orthographicSize);
                pendingSideTarget=target;pendingSideSize=orthographicSize;pendingSideFrozen=frozen;
                pendingSideUpdate=true;return;
            }
            pendingSideUpdate=false;
            SetSideLens(orthographicSize);
            var follow=sideVirtualCamera.GetComponent<CinemachineFollow>();
            bool freezeChanged=sideFrozen!=frozen;
            if(freezeChanged)
            {
                if(frozen)
                {
                    frozenSidePosition=session.sideCamera.transform.position;
                    frozenSideRotation=session.sideCamera.transform.rotation;
                    followWasEnabled=follow!=null && follow.enabled;
                    if(follow!=null) follow.enabled=false;
                    sideVirtualCamera.ForceCameraPosition(frozenSidePosition,frozenSideRotation);
                }
                else
                {
                    if(follow!=null) follow.enabled=followWasEnabled;
                    sideVirtualCamera.PreviousStateIsValid=false;
                }
                sideFrozen=frozen;
            }
            if(!frozen) sideFollowTarget.position=target;
            bool sameFrame=sideFrame==Time.frameCount;
            bool requestedSnap=sideSnapRequested && !frozen;
            bool changed=requestedSnap || freezeChanged || (lastSideTarget-sideFollowTarget.position).sqrMagnitude>.0000000001f ||
                !LensSettings.AreEqual(ref lastSideLens,ref sideVirtualCamera.Lens);
            if(sameFrame && !changed) return;
            bool cut=requestedSnap || freezeChanged || frozen || sameFrame || sideFrame<0;
            if(frozen) sideVirtualCamera.ForceCameraPosition(frozenSidePosition,frozenSideRotation);
            if(cut) sideVirtualCamera.CancelDamping(true);
            sideBrain.ManualUpdate(Time.frameCount,cut ? 0f : Time.unscaledDeltaTime);
            sideFrame=Time.frameCount;lastSideTarget=sideFollowTarget.position;lastSideLens=sideVirtualCamera.Lens;
            if(!frozen) sideSnapRequested=false;
        }
        public void CopyTransitionView(Camera source)
        {
            if(!isActiveAndEnabled || !IsConfigured) return;
            if(Time.inFixedTimeStep)
            { pendingTransitionSource=source;pendingTransitionPose=false;return; }
            pendingTransitionSource=null;
            if(source==session.roomCamera) SyncRoomView(true);
            var output=session.transition.transitCamera;
            output.CopyFrom(source);output.targetTexture=null;output.rect=new Rect(0,0,1,1);
            transitionVirtualCamera.Lens=LensSettings.FromCamera(source);
            transitionVirtualCamera.Lens.ModeOverride=source.orthographic
                ? LensSettings.OverrideModes.Orthographic : LensSettings.OverrideModes.Perspective;
            SetTransitionPose(source.transform.position,source.transform.rotation);
        }
        public void SetTransitionPose(Vector3 position,Quaternion rotation)
        {
            if(!isActiveAndEnabled || !IsConfigured || !transitionBrain.isActiveAndEnabled) return;
            if(Time.inFixedTimeStep)
            {
                pendingTransitionPosition=position;pendingTransitionRotation=rotation;
                pendingTransitionPose=true;return;
            }
            pendingTransitionPose=false;
            transitionVirtualCamera.ForceCameraPosition(position,rotation);
            transitionVirtualCamera.CancelDamping(true);
            // Refresh the virtual state immediately, then let the Brain apply it without accumulating damping.
            transitionBrain.ManualUpdate(Time.frameCount,0f);
        }
        private void OnDisable()
        {
            pendingRoomSnap=false;pendingSideUpdate=false;
            pendingTransitionSource=null;pendingTransitionPose=false;
            if(sideFrozen && sideVirtualCamera!=null)
            {
                var follow=sideVirtualCamera.GetComponent<CinemachineFollow>();
                if(follow!=null) follow.enabled=followWasEnabled;
            }
            sideFrozen=false;sideSnapRequested=true;
        }
    }
}
