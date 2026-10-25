using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace MirrorOfLife.Tests
{
    public sealed class PlacementTransitionPlayTests
    {
        private GameSession session;
        private RoomInteractor user;
        private MirrorGridPlacement grid;
        private CarryableBlock square;
        private GameTuning originalTuning,temporaryTuning;
        private Keyboard keyboard;
        private Key[] requestedKeys=new Key[0];
        private int inputFrames;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");yield return null;yield return null;
            session=Object.FindFirstObjectByType<GameSession>();Assert.IsNotNull(session);
            user=session.checkpoints.interactor;grid=user.gridPlacement;
            Assert.IsNotNull(grid);Assert.IsTrue(grid.animatePlacementEntry,"The playable scene must enable the mirror entry animation.");
            session.room.enabled=false;session.side.enabled=false;session.presentation.enabled=false;user.enabled=false;
            originalTuning=session.tuning;temporaryTuning=Object.Instantiate(originalTuning);session.tuning=temporaryTuning;
            temporaryTuning.mirrorAlignSeconds=.3f;temporaryTuning.mirrorTravelSeconds=.6f;temporaryTuning.mirrorRevealSeconds=.1f;
            temporaryTuning.pauseSideWorldInRoom=true;
            square=session.projection.blocks.First(b=>b.GetComponent<BoxCollider>()!=null);
            session.side.Teleport(new Vector3(-3,.06f,70f));
            session.sideCamera.transform.SetPositionAndRotation(new Vector3(0,3.2f,50),Quaternion.identity);
            var surface=session.projection.mirrorSurface;
            session.room.AdoptViewPose(surface.position-surface.forward*3,Quaternion.LookRotation(surface.forward,Vector3.up));
            session.presentation.SyncMirrorView();Physics.SyncTransforms();
            keyboard=InputSystem.AddDevice<Keyboard>();requestedKeys=new Key[0];inputFrames=0;
            InputSystem.onBeforeUpdate+=PushInput;InputSystem.onAfterUpdate+=SelectKeyboard;yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate-=PushInput;InputSystem.onAfterUpdate-=SelectKeyboard;
            if(keyboard!=null) InputSystem.RemoveDevice(keyboard);
            if(user!=null) user.CancelPlacement();
            if(session!=null) session.tuning=originalTuning;
            if(temporaryTuning!=null) Object.Destroy(temporaryTuning);yield return null;
        }
        private void PushInput()
        {
            if(keyboard!=null && InputState.currentUpdateType==InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(requestedKeys));
        }
        private void SelectKeyboard()
        {
            if(InputState.currentUpdateType!=InputUpdateType.Dynamic) return;
            if(keyboard!=null) keyboard.MakeCurrent();inputFrames++;
        }
        private IEnumerator InputFrames(int count)
        {
            int target=inputFrames+count;float deadline=Time.realtimeSinceStartup+5;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);
        }
        private void Begin()
        {
            Assert.IsTrue(user.PickUp(square.GetComponent<LabInteractable>()));
            Assert.IsTrue(user.BeginPlacement());
            Assert.IsTrue(grid.IsActive);Assert.IsFalse(grid.IsReady);
            Assert.IsTrue(session.IsTransitioning);Assert.IsTrue(session.transition.IsPlacementTransition);
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
        }
        private IEnumerator WaitForUnfold()
        {
            float deadline=Time.realtimeSinceStartup+5;
            while(session.IsTransitioning && (!session.transition.SheetVisible || session.transition.Progress<.35f)
                && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsTrue(session.IsTransitioning,"The entry must expose an unfolding phase before the board opens.");
            Assert.IsTrue(session.transition.SheetVisible);Assert.GreaterOrEqual(session.transition.Progress,.35f);
            Assert.Less(session.transition.Progress,.9f);
        }
        private IEnumerator WaitForEntry()
        {
            float deadline=Time.realtimeSinceStartup+5;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);Assert.IsFalse(session.transition.IsPlacementTransition);
            Assert.IsTrue(grid.IsActive);Assert.IsTrue(grid.IsReady);
        }
        private void AssertRoomViewRestored(Vector3 eye,Quaternion rotation)
        {
            Assert.AreEqual(WorldMode.Room,session.State.Mode);Assert.IsFalse(session.IsTransitioning);
            Assert.IsFalse(grid.IsActive);Assert.IsFalse(grid.IsReady);
            Assert.IsTrue(session.roomCamera.enabled);Assert.IsFalse(session.sideCamera.enabled);
            Assert.IsFalse(session.transition.transitCamera.enabled);Assert.IsFalse(session.transition.SheetVisible);
            Assert.IsTrue(session.roomCamera.GetComponent<AudioListener>().enabled);
            Assert.IsFalse(session.sideCamera.GetComponent<AudioListener>().enabled);
            Assert.IsFalse(session.transition.transitCamera.GetComponent<AudioListener>().enabled);
            Assert.Less(Vector3.Distance(eye,session.room.view.position),.001f);
            Assert.Less(Quaternion.Angle(rotation,session.room.view.rotation),.001f);
        }
        [UnityTest] public IEnumerator PlacementUsesTheMirrorAlignmentAndUnfoldWithoutEnteringOrPublishingTheWorld()
        {
            Vector3 eye=session.room.view.position,body=session.room.transform.position,side=session.side.transform.position;
            Quaternion rotation=session.room.view.rotation;
            Begin();
            Assert.IsTrue(session.transition.transitCamera.enabled);Assert.IsFalse(session.transition.transitCamera.orthographic);
            Assert.IsFalse(session.roomCamera.enabled);Assert.IsFalse(session.sideCamera.enabled);
            Assert.IsTrue(session.transition.transitCamera.GetComponent<AudioListener>().enabled);
            Assert.IsFalse(session.roomCamera.GetComponent<AudioListener>().enabled);
            Assert.IsFalse(session.sideCamera.GetComponent<AudioListener>().enabled);
            Assert.IsFalse(session.projection.IsPending);Assert.IsFalse(session.SideRunning);
            Vector2Int cell=grid.Cell;Quaternion blockRotation=square.transform.rotation;
            Assert.IsFalse(grid.TryMove(Vector2Int.right));Assert.IsFalse(grid.Rotate(1));
            Assert.IsFalse(grid.CanConfirm());Assert.IsFalse(user.ConfirmPlacement());
            grid.Tick();Assert.IsTrue(grid.IsActive,"Its own entrance must not auto-cancel the placement.");
            yield return WaitForUnfold();
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.AreSame(session.mirrorCamera.targetTexture,session.transition.sheet.texture);
            Rect frame=session.transition.SheetViewport,uv=session.transition.sheet.uvRect;
            Assert.Less(frame.width,1f);Assert.Less(frame.height,1f);
            float frameAspect=session.sideCamera.aspect*frame.width/frame.height;
            float textureAspect=session.mirrorCamera.aspect*uv.width/uv.height;
            Assert.AreEqual(frameAspect,textureAspect,.003f,"The shared entry image must unfold without stretching.");
            Assert.Greater(Vector3.Distance(eye,session.transition.transitCamera.transform.position),.05f,
                "The transit view must align to the floor mirror before unfolding.");
            Assert.AreEqual(cell,grid.Cell);Assert.Less(Quaternion.Angle(blockRotation,square.transform.rotation),.001f);
            yield return WaitForEntry();
            Assert.IsTrue(session.sideCamera.enabled);Assert.IsTrue(session.sideCamera.orthographic);
            Assert.IsTrue(session.sideCamera.GetComponent<AudioListener>().enabled);
            Assert.IsFalse(session.roomCamera.enabled);Assert.IsFalse(session.transition.transitCamera.enabled);
            Assert.IsFalse(session.transition.SheetVisible);Assert.AreEqual(1,session.transition.Progress,.001f);
            Assert.AreEqual(WorldMode.Room,session.State.Mode);Assert.IsFalse(session.SideRunning);
            Assert.IsFalse(session.projection.IsPending);Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length);
            Assert.Less(Vector3.Distance(body,session.room.transform.position),.001f);
            Assert.Less(Vector3.Distance(eye,session.room.view.position),.001f);
            Assert.Less(Quaternion.Angle(rotation,session.room.view.rotation),.001f);
            Assert.Less(Vector3.Distance(side,session.side.transform.position),.001f);
            Assert.IsTrue(user.IsHolding);Assert.IsTrue(user.IsPlacing);Assert.IsFalse(square.IsSuspended);
        }
        [UnityTest] public IEnumerator RealCCancelsTheUnfoldingEntranceAndRestoresTheOriginalRoomView()
        {
            Vector3 eye=session.room.view.position;Quaternion rotation=session.room.view.rotation;
            Begin();yield return WaitForUnfold();
            user.enabled=true;requestedKeys=new[]{Key.C};yield return InputFrames(2);
            requestedKeys=new Key[0];yield return InputFrames(2);
            AssertRoomViewRestored(eye,rotation);
            Assert.IsFalse(user.IsHolding);Assert.IsFalse(user.IsPlacing);
            Assert.AreEqual(CarryableBlockState.Dynamic,square.State);Assert.IsFalse(square.IsEntryFrozen);
            Assert.IsFalse(session.projection.IsPending);Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length);
        }
        [UnityTest] public IEnumerator DisablingTheTransitionDuringUnfoldReturnsTheBlockAndCleansEveryView()
        {
            Vector3 eye=session.room.view.position;Quaternion rotation=session.room.view.rotation;
            Begin();yield return WaitForUnfold();
            session.transition.enabled=false;
            AssertRoomViewRestored(eye,rotation);
            Assert.IsFalse(user.IsHolding);Assert.IsFalse(user.IsPlacing);
            Assert.AreEqual(CarryableBlockState.Dynamic,square.State);
            Assert.IsTrue(square.Body.useGravity);Assert.IsFalse(square.Body.isKinematic);
            Assert.IsFalse(session.projection.IsPending);Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length);
            yield return null;
        }
        [UnityTest] public IEnumerator ConfirmingTheReadyBoardRestoresTheSavedViewAndKeepsSideActorsPausedWhileThePlatformFalls()
        {
            Vector3 eye=session.room.view.position;Quaternion rotation=session.room.view.rotation;
            Begin();yield return WaitForEntry();
            var target=new Vector2Int(0,1);int guard=0;
            while(grid.Cell!=target && guard++<100)
            {
                var direction=grid.Cell.x!=target.x ? new Vector2Int(target.x>grid.Cell.x?1:-1,0) :
                    new Vector2Int(0,target.y>grid.Cell.y?1:-1);
                Assert.IsTrue(grid.TryMove(direction));
            }
            Assert.AreEqual(target,grid.Cell);Assert.IsTrue(grid.CanConfirm());Assert.IsTrue(user.ConfirmPlacement());
            AssertRoomViewRestored(eye,rotation);
            Assert.IsFalse(user.IsHolding);Assert.IsFalse(user.IsPlacing);Assert.IsTrue(square.IsSuspended);
            Assert.IsFalse(square.Body.useGravity);Assert.IsTrue(square.Body.isKinematic);
            Assert.IsFalse(session.SideRunning);Assert.IsFalse(session.projection.IsPending);
            Assert.AreEqual(1,session.projection.GetPlatforms(LifeAge.Child).Length,
                "Confirmation now publishes the gravity platform while side actors remain paused.");
            var motion=session.projection.GetGravity(square.blockId,LifeAge.Child);
            Assert.IsNotNull(motion);Assert.IsTrue(session.projection.GravityRunning);
            float confirmedY=motion.transform.position.y;
            yield return null;yield return null;
            Assert.Less(motion.transform.position.y,confirmedY,
                "The confirmed block must fall even before the player enters the mirror.");
        }
    }
}
