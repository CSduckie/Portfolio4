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
    // Load production wiring and exercise the real E/C input path.
    public sealed class LevelOnePlacementRegressionPlayTests
    {
        private GameSession session;
        private RoomInteractor user;
        private Keyboard keyboard;
        private Key[] requestedKeys=new Key[0];
        private int inputFrames;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null;yield return null;
            session=Object.FindFirstObjectByType<GameSession>();Assert.IsNotNull(session);
            user=session.checkpoints.interactor;Assert.IsNotNull(user);
            Assert.IsNotNull(user.gridPlacement);
            Assert.IsTrue(user.gridPlacement.isActiveAndEnabled);
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            // Keep the real cameras, interactor, projection and transition. The motors are
            // idle so a physically held object can be aimed at the mirror deterministically.
            session.room.enabled=false;session.side.enabled=false;
            keyboard=InputSystem.AddDevice<Keyboard>();
            requestedKeys=new Key[0];inputFrames=0;
            InputSystem.onBeforeUpdate+=PushInput;
            InputSystem.onAfterUpdate+=SelectKeyboard;
            yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate-=PushInput;
            InputSystem.onAfterUpdate-=SelectKeyboard;
            if(keyboard!=null) InputSystem.RemoveDevice(keyboard);
            if(session!=null && session.IsTransitioning) session.transition.enabled=false;
            if(user!=null) user.CancelPlacement();
            yield return null;
        }
        private void PushInput()
        {
            if(keyboard!=null && InputState.currentUpdateType==InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(requestedKeys));
        }
        private void SelectKeyboard()
        {
            if(keyboard!=null && InputState.currentUpdateType==InputUpdateType.Dynamic)
            { keyboard.MakeCurrent();inputFrames++; }
        }
        private IEnumerator Frames(int count)
        {
            int target=inputFrames+count;float deadline=Time.realtimeSinceStartup+5f;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target,"The real input system must deliver the requested frames.");
        }
        private IEnumerator Press(Key key)
        {
            requestedKeys=new[]{key};yield return Frames(2);
            requestedKeys=new Key[0];yield return Frames(2);
        }
        private void FaceMirror()
        {
            var surface=session.projection.mirrorSurface;
            session.room.AdoptViewPose(surface.position-surface.forward*3f,
                Quaternion.LookRotation(surface.forward,Vector3.up));
            session.presentation.SyncMirrorView();
            Physics.SyncTransforms();
        }
        private IEnumerator AssertHeldEntryBlockedThenEmptyEntryRecovers(CarryableBlock block)
        {
            Assert.IsNotNull(block);
            var prop=block.GetComponent<LabInteractable>();
            Assert.IsTrue(user.PickUp(prop));FaceMirror();
            yield return null;yield return null;
            var mirror=Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(item=>item.kind==InteractionKind.Mirror && item.isActiveAndEnabled);
            StringAssert.Contains("E / "+mirror.displayName,user.Prompt,
                "The real E press must be aimed at the actual room mirror.");
            Assert.AreEqual(CarryableBlockState.Held,block.State);
            Assert.IsFalse(user.IsPlacing);Assert.IsFalse(user.gridPlacement.IsActive);
            Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length);
            Assert.IsFalse(session.projection.UpdatePreview(),"Ordinary carrying has no projected preview.");
            yield return Press(Key.E);
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.IsFalse(session.IsTransitioning,"A held block must not start mirror crossing.");
            Assert.IsFalse(session.projection.IsPending);
            Assert.AreSame(prop,user.HeldProp);Assert.IsTrue(user.IsHolding);
            Assert.AreEqual(CarryableBlockState.Held,block.State);
            Assert.IsFalse(block.IsSuspended);Assert.IsFalse(block.IsStoredInMirror);
            Assert.IsFalse(user.IsPlacing);Assert.IsFalse(user.gridPlacement.IsActive);
            Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length,
                "Unconfirmed held blocks must never publish solid platforms.");
            Assert.IsNull(session.projection.GetGravity(block.blockId,LifeAge.Child));
            StringAssert.Contains("Confirm placement",session.Message);
            StringAssert.Contains("C",session.Message);
            // C returns the same held object. The guard must not permanently block empty entry.
            yield return Press(Key.C);
            Assert.IsFalse(user.IsHolding);Assert.IsNull(user.HeldProp);
            Assert.AreEqual(CarryableBlockState.Dynamic,block.State);
            FaceMirror();yield return null;yield return null;
            yield return Press(Key.E);
            float deadline=Time.realtimeSinceStartup+8f;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);
            Assert.AreEqual(WorldMode.Side,session.State.Mode,
                "After returning the block, the same real E interaction must enter the mirror.");
            Assert.IsFalse(session.projection.IsPending);Assert.IsFalse(user.IsHolding);
            Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length);
        }
        [UnityTest] public IEnumerator HoldingTheConfiguredSourceCannotPublishViaEAndReturningItAllowsEmptyEntry()
        {
            var source=session.projection.source;Assert.IsNotNull(source);
            yield return AssertHeldEntryBlockedThenEmptyEntryRecovers(source.GetComponent<CarryableBlock>());
        }
        [UnityTest] public IEnumerator HoldingANonSourceBlockUsesTheSameEntryGuardAndReturningItAllowsEmptyEntry()
        {
            var block=session.projection.blocks.First(item=>item!=null &&
                item.GetComponent<LabInteractable>()!=session.projection.source);
            yield return AssertHeldEntryBlockedThenEmptyEntryRecovers(block);
        }
    }
}
