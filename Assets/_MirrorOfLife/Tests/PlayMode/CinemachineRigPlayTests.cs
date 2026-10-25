using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Unity.Cinemachine;
namespace MirrorOfLife.Tests
{
    public sealed class CinemachineRigPlayTests
    {
        private GameSession session;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null; yield return null;
            session=Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.room.enabled=false; session.side.enabled=false;
        }
        private static CinemachineCamera Live(Camera output)
        {
            var brain=output.GetComponent<CinemachineBrain>();
            Assert.IsNotNull(brain,"Each gameplay output must be driven by a Cinemachine Brain.");
            Assert.AreEqual(CinemachineBrain.UpdateMethods.ManualUpdate,brain.UpdateMethod);
            var camera=brain.ActiveVirtualCamera as CinemachineCamera;
            Assert.IsNotNull(camera,"An actual Cinemachine camera must own the output.");
            Assert.IsNotNull(camera.GetComponent<CinemachineFollow>());
            return camera;
        }
        [UnityTest] public IEnumerator AllPlayableScenesUseDampedCinemachineOutputsWithoutRoomFeedback()
        {
            foreach(var scene in new[]{"Level1TestScene","TestScene","Level2Test","Level02","Level03"})
            {
                yield return SceneManager.LoadSceneAsync(scene);yield return null;yield return null;
                session=Object.FindFirstObjectByType<GameSession>();
                session.room.enabled=false;session.side.enabled=false;
                var room=Live(session.roomCamera);var side=Live(session.sideCamera);
                var damping=side.GetComponent<CinemachineFollow>().TrackerSettings.PositionDamping;
                Assert.Greater(damping.x,0f);Assert.Greater(damping.y,0f);
                Assert.AreEqual(0f,room.GetComponent<CinemachineFollow>().TrackerSettings.PositionDamping.sqrMagnitude,
                    "First-person aiming must remain responsive.");
                Assert.AreNotSame(session.roomCamera.transform,session.room.view,
                    "The room look anchor must not be the Brain's own output transform.");
                Assert.AreSame(session.room.view,room.Follow);
                Assert.AreNotSame(room,side);
                var roomBrain=session.roomCamera.GetComponent<CinemachineBrain>();
                var sideBrain=session.sideCamera.GetComponent<CinemachineBrain>();
                var transitBrain=session.transition.transitCamera.GetComponent<CinemachineBrain>();
                Assert.IsNotNull(transitBrain);
                Assert.AreEqual(0u,(uint)roomBrain.ChannelMask & (uint)sideBrain.ChannelMask);
                Assert.AreEqual(0u,(uint)roomBrain.ChannelMask & (uint)transitBrain.ChannelMask);
                Assert.AreEqual(0u,(uint)sideBrain.ChannelMask & (uint)transitBrain.ChannelMask);
                Assert.IsNull(session.mirrorCamera.GetComponent<CinemachineBrain>(),
                    "Mirror feed copies the final side output without competing for camera control.");
            }
        }

        [UnityTest] public IEnumerator MovingTargetLagsThenSettlesWhileMirrorMatchesEveryRenderedFrame()
        {
            session.State.Mode=WorldMode.Side;session.RestoreWorldView();
            session.side.Teleport(new Vector3(200,2,40));
            yield return null;yield return null;
            var rig=session.presentation.cameraRig;
            Vector3 before=session.sideCamera.transform.position;
            // Continuous movement changes the target without using the teleport cut path.
            session.side.transform.position+=new Vector3(2f,1f,0);
            yield return null;yield return new WaitForEndOfFrame();
            Vector3 desired=rig.sideFollowTarget.position+
                rig.sideVirtualCamera.GetComponent<CinemachineFollow>().FollowOffset;
            Vector3 initial=session.sideCamera.transform.position;
            Assert.Greater(initial.x,before.x+.001f);
            Assert.Less(initial.x,desired.x-.01f,"Cinemachine must visibly trail horizontal movement.");
            Assert.Greater(initial.y,before.y+.001f);
            Assert.Less(initial.y,desired.y-.005f,"Vertical following also uses damping.");
            float priorError=Vector3.Distance(initial,desired);
            float until=Time.realtimeSinceStartup+1f;
            while(Time.realtimeSinceStartup<until)
            {
                yield return new WaitForEndOfFrame();
                float error=Vector3.Distance(session.sideCamera.transform.position,desired);
                Assert.LessOrEqual(error,priorError+.002f,"Following should converge without overshoot.");
                Assert.Less(Vector3.Distance(session.sideCamera.transform.position,
                    session.mirrorCamera.transform.position),.001f);
                priorError=error;
            }
            Assert.Less(priorError,.02f,"The camera must finish catching up after movement stops.");
        }
        [UnityTest] public IEnumerator TeleportCutsToNewTargetThenOrdinaryMovementResumesDamping()
        {
            session.State.Mode=WorldMode.Side;session.RestoreWorldView();
            session.side.Teleport(new Vector3(220,4,40));
            yield return null;yield return new WaitForEndOfFrame();
            var rig=session.presentation.cameraRig;
            var follow=rig.sideVirtualCamera.GetComponent<CinemachineFollow>();
            Assert.Less(Vector3.Distance(rig.sideFollowTarget.position+follow.FollowOffset,
                session.sideCamera.transform.position),.002f,"Respawn must not fly across the old route.");
            session.side.transform.position+=Vector3.right*2f;
            yield return null;yield return new WaitForEndOfFrame();
            Assert.Greater(rig.sideFollowTarget.position.x+follow.FollowOffset.x-
                session.sideCamera.transform.position.x,.01f,"A teleport cut must only affect one update.");
        }

        [UnityTest] public IEnumerator CinemachineLensAndFollowSettingsControlRealCameraAndMirrorFeed()
        {
            var room=Live(session.roomCamera);
            var roomLens=room.Lens;roomLens.FieldOfView=51f;room.Lens=roomLens;
            yield return null;yield return null;
            Assert.AreEqual(51f,session.roomCamera.fieldOfView,.01f,
                "Inspector Cinemachine lens settings must reach the rendered room camera.");
            var side=Live(session.sideCamera);
            var follow=side.GetComponent<CinemachineFollow>();
            var settings=follow.TrackerSettings;settings.PositionDamping=Vector3.zero;follow.TrackerSettings=settings;
            Vector3 before=session.sideCamera.transform.position;
            follow.FollowOffset+=Vector3.right*.75f;
            yield return null;yield return null;
            Assert.AreEqual(before.x+.75f,session.sideCamera.transform.position.x,.01f,
                "Cinemachine Follow offset must affect the physical camera, not just an unused component.");
            Assert.Less(Vector3.Distance(session.sideCamera.transform.position,session.mirrorCamera.transform.position),.001f);
            Assert.AreEqual(session.sideCamera.orthographicSize,session.mirrorCamera.orthographicSize,.001f);
        }
        [UnityTest] public IEnumerator SideTrackingAndMirrorCompositionStayOnTheSameRenderedFrame()
        {
            var side=Live(session.sideCamera);
            var follow=side.GetComponent<CinemachineFollow>();
            var settings=follow.TrackerSettings;settings.PositionDamping=Vector3.zero;follow.TrackerSettings=settings;
            session.State.Mode=WorldMode.Side;session.RestoreWorldView();
            var probe=session.gameObject.AddComponent<CinemachineFrameProbe>();probe.session=session;
            float oldAspect=session.sideCamera.aspect;session.sideCamera.aspect=16f/9f;
            for(int i=0;i<12;i++)
            {
                session.side.Teleport(new Vector3(191f+i*.13f,2f+i*.04f,40f));
                yield return null;
            }
            Assert.GreaterOrEqual(probe.samples,10);
            Assert.Less(probe.maxFeedError,.001f,"The mirror must use this frame's final Cinemachine pose.");
            Assert.Less(probe.maxFollowError,.002f,"Zero-damping follow must not lag a frame behind Jay.");
            Assert.AreEqual(5.6f,session.sideCamera.orthographicSize,.003f);
            session.sideCamera.aspect=oldAspect;Object.Destroy(probe);
        }
    }
    [DefaultExecutionOrder(10000)]
    public sealed class CinemachineFrameProbe : MonoBehaviour
    {
        public GameSession session;
        public int samples;
        public float maxFeedError,maxFollowError;
        private void LateUpdate()
        {
            if(session==null)return;
            Vector3 actor=session.side.transform.position;
            var p=session.presentation;
            float x=Mathf.Clamp(actor.x+2.4f,p.levelMinX+6f,p.levelMaxX-6f);
            Vector3 expected=new Vector3(x,Mathf.Max(3.2f,actor.y+1.7f),actor.z-20f);
            maxFollowError=Mathf.Max(maxFollowError,Vector3.Distance(expected,session.sideCamera.transform.position));
            maxFeedError=Mathf.Max(maxFeedError,Vector3.Distance(session.sideCamera.transform.position,session.mirrorCamera.transform.position));
            samples++;
        }
    }
}
