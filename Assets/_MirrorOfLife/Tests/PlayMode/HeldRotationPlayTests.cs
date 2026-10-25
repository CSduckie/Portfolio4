using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace MirrorOfLife.Tests
{
    public sealed class HeldRotationPlayTests
    {
        private GameSession session;
        private Keyboard keyboard;
        private GameTuning originalTuning,temporaryTuning;
        private float originalCaptureDeltaTime;
        private Key[] requestedKeys=new Key[0];
        private int playerInputUpdates;
        private RoomInteractor Interactor { get { return session.checkpoints.interactor; } }

        [UnitySetUp]
        public IEnumerator Setup()
        {
            originalCaptureDeltaTime=Time.captureDeltaTime;
            yield return SceneManager.LoadSceneAsync("TestScene");
            yield return null;
            var level=Object.FindFirstObjectByType<LevelOneController>();
            if(level!=null) level.UseLegacyAcceptance();
            yield return null;
            session=Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session); Assert.IsNotNull(session.projection);
            // Held rotation and projection geometry are isolated from platform fall; production gravity is tested separately.
            session.projection.confirmedPlatformsUseGravity=false;
            originalTuning=session.tuning;
            temporaryTuning=Object.Instantiate(originalTuning);
            session.tuning=temporaryTuning;
            temporaryTuning.heldRotationDegreesPerSecond=90f;
            temporaryTuning.mirrorAlignSeconds=0.18f;
            temporaryTuning.mirrorTravelSeconds=0.35f;
            temporaryTuning.mirrorRevealSeconds=0.08f;
            // Deterministic rendered-frame input timing without changing the authored tuning asset.
            Time.captureDeltaTime=1f/30f;
            session.room.enabled=false;
            keyboard=InputSystem.AddDevice<Keyboard>();
            requestedKeys=new Key[0]; playerInputUpdates=0;
            InputSystem.onBeforeUpdate+=PushRequestedInput;
            InputSystem.onAfterUpdate+=SelectTestKeyboard;
            yield return null; yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            try
            {
                InputSystem.onBeforeUpdate-=PushRequestedInput;
                InputSystem.onAfterUpdate-=SelectTestKeyboard;
                if(keyboard!=null) InputSystem.RemoveDevice(keyboard);
            }
            finally
            {
                keyboard=null;
                if(session!=null && originalTuning!=null) session.tuning=originalTuning;
                if(temporaryTuning!=null) Object.Destroy(temporaryTuning);
                temporaryTuning=null; originalTuning=null;
                Time.captureDeltaTime=originalCaptureDeltaTime;
            }
            yield return null;
        }

        private LabInteractable PickUpSource()
        {
            var prop=session.projection.source;
            Assert.IsNotNull(prop);
            Assert.IsTrue(Interactor.PickUp(prop));
            Assert.AreSame(session.roomCamera.transform,prop.transform.parent);
            return prop;
        }
        private LabInteractable ArrangeHeldSourceAtMirror()
        {
            var prop=PickUpSource();
            var mirror=session.projection.mirrorSurface;
            Quaternion facing=Quaternion.LookRotation(mirror.forward,Vector3.up);
            Vector3 desiredSource=mirror.position-mirror.forward;
            session.room.AdoptViewPose(desiredSource-facing*Vector3.forward*session.tuning.placementDistance,facing);
            Assert.IsTrue(Interactor.BeginPlacement());
            prop.transform.SetPositionAndRotation(desiredSource,facing);
            session.presentation.SyncMirrorView(); Physics.SyncTransforms();
            Assert.IsTrue(session.projection.UpdatePreview(),"The carried source should project inside the mirror.");
            return prop;
        }
        private void PushRequestedInput()
        {
            if(keyboard==null || InputState.currentUpdateType!=InputUpdateType.Dynamic) return;
            // Queue into the player update that will immediately process it, preserving pressed-frame edges.
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(requestedKeys));
        }
        private void SelectTestKeyboard()
        {
            if(keyboard==null || InputState.currentUpdateType!=InputUpdateType.Dynamic) return;
            // Tests share the editor's native devices; keep production Keyboard.current on this fixture's device.
            keyboard.MakeCurrent(); playerInputUpdates++;
        }
        private string InputContext()
        {
            return "Current device="+(Keyboard.current==null ? "none" : Keyboard.current.deviceId.ToString())+
                ", expected="+(keyboard==null ? "none" : keyboard.deviceId.ToString())+
                ", update="+InputState.currentUpdateType+", player input updates="+playerInputUpdates;
        }
        private IEnumerator WaitForInputFrames(int count)
        {
            int target=playerInputUpdates+count;
            float deadline=Time.realtimeSinceStartup+5f;
            while(playerInputUpdates<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(playerInputUpdates,target,"The player input loop did not advance. "+InputContext());
            Assert.AreSame(keyboard,Keyboard.current,"Production input must read the fixture keyboard. "+InputContext());
        }
        private IEnumerator PressAndRelease(params Key[] keys)
        {
            requestedKeys=(Key[])keys.Clone();
            yield return WaitForInputFrames(3);
            foreach(var key in keys)
                Assert.IsTrue(keyboard[key].isPressed,key+" was not processed as pressed. "+InputContext());
            requestedKeys=new Key[0];
            yield return WaitForInputFrames(2);
            foreach(var key in keys)
                Assert.IsFalse(keyboard[key].isPressed,key+" was not processed as released. "+InputContext());
        }
        private IEnumerator WaitForCrossing()
        {
            float deadline=Time.realtimeSinceStartup+15f;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning,"The crossing failed to finish.");
        }
        private static void AssertAxis(Quaternion before,Quaternion after,Vector3 expected,string label)
        {
            float angle; Vector3 axis;
            (Quaternion.Inverse(before)*after).ToAngleAxis(out angle,out axis);
            Assert.Greater(angle,0.2f,label+" did not rotate the carried object.");
            Assert.Greater(Vector3.Dot(axis.normalized,expected),0.995f,label+" must rotate around the object's local axis in the expected direction.");
        }
        private static Rect HullBounds(Vector2[] hull)
        {
            Assert.GreaterOrEqual(hull.Length,3);
            Vector2 min=hull[0],max=hull[0];
            foreach(var point in hull) { min=Vector2.Min(min,point); max=Vector2.Max(max,point); }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        private static float HullDifference(Vector2[] first,Vector2[] second)
        {
            float difference=0;
            foreach(var point in first)
            {
                float nearest=float.PositiveInfinity;
                foreach(var other in second) nearest=Mathf.Min(nearest,Vector2.Distance(point,other));
                difference=Mathf.Max(difference,nearest);
            }
            foreach(var point in second)
            {
                float nearest=float.PositiveInfinity;
                foreach(var other in first) nearest=Mathf.Min(nearest,Vector2.Distance(point,other));
                difference=Mathf.Max(difference,nearest);
            }
            return difference;
        }

        [UnityTest]
        public IEnumerator RealKeysRotateAllThreeLocalAxesInBothDirections()
        {
            var prop=PickUpSource();
            Vector3 position=prop.transform.localPosition,scale=prop.transform.localScale;
            var keys=new[]{Key.T,Key.G,Key.F,Key.H,Key.Q,Key.Z};
            var axes=new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
            for(int i=0;i<keys.Length;i++)
            {
                prop.transform.localRotation=Quaternion.Euler(13,21,9);
                Quaternion before=prop.transform.localRotation;
                yield return PressAndRelease(keys[i]);
                AssertAxis(before,prop.transform.localRotation,axes[i],keys[i].ToString());
                Assert.Less(Vector3.Distance(position,prop.transform.localPosition),0.0001f);
                Assert.Less(Vector3.Distance(scale,prop.transform.localScale),0.0001f);
            }
            Quaternion combinedBefore=prop.transform.localRotation;
            requestedKeys=new[]{Key.T,Key.F,Key.Q};
            yield return WaitForInputFrames(2);
            Assert.IsTrue(keyboard.tKey.isPressed && keyboard.fKey.isPressed && keyboard.qKey.isPressed,InputContext());
            Assert.Less(Vector3.Distance(Vector3.one.normalized,session.input.HeldRotation),0.001f);
            Assert.LessOrEqual(session.input.HeldRotation.magnitude,1.001f);
            Assert.Greater(Quaternion.Angle(combinedBefore,prop.transform.localRotation),0.2f);
            requestedKeys=new Key[0];
            yield return WaitForInputFrames(1);
        }

        [UnityTest]
        public IEnumerator ConfiguredRotationSpeedChangesTheRealKeyRotationRate()
        {
            var prop=PickUpSource();
            temporaryTuning.heldRotationDegreesPerSecond=45f;
            prop.transform.localRotation=Quaternion.identity;
            yield return PressAndRelease(Key.Q);
            float slow=Quaternion.Angle(Quaternion.identity,prop.transform.localRotation);
            temporaryTuning.heldRotationDegreesPerSecond=135f;
            prop.transform.localRotation=Quaternion.identity;
            yield return PressAndRelease(Key.Q);
            float fast=Quaternion.Angle(Quaternion.identity,prop.transform.localRotation);
            Assert.Greater(slow,0.1f);
            Assert.AreEqual(3f,fast/slow,0.12f,"Inspector tuning must affect the continuous input rotation rate.");
            Assert.AreNotSame(originalTuning,session.tuning);
        }

        [UnityTest]
        public IEnumerator RotatingHeldObjectUpdatesItsSilhouetteAndMatchingPlatformCollision()
        {
            var prop=ArrangeHeldSourceAtMirror();
            var before=session.projection.CandidateHull;
            Assert.IsTrue(Interactor.RotateHeld(new Vector3(23,31,37)));
            Assert.IsTrue(session.projection.UpdatePreview());
            var rotated=session.projection.CandidateHull;
            Assert.Greater(HullDifference(before,rotated),0.1f,"Projection must use the rotated mesh rather than the original box.");
            var previewMesh=session.projection.preview.meshFilter.sharedMesh;
            Assert.IsNotNull(previewMesh);
            Assert.AreEqual(rotated.Length*2,previewMesh.vertexCount);
            Assert.IsTrue(Interactor.ConfirmPlacement());
            Assert.IsTrue(session.projection.PrepareEntry()); session.projection.CommitEntry();
            var platform=session.projection.platforms[(int)session.State.Age];
            Assert.IsTrue(platform.HasSnapshot); Assert.IsTrue(platform.solid.enabled);
            Assert.AreSame(platform.meshFilter.sharedMesh,platform.solid.sharedMesh);
            var vertices=platform.meshFilter.sharedMesh.vertices;
            Assert.AreEqual(rotated.Length*2,vertices.Length);
            for(int i=0;i<rotated.Length;i++)
            {
                Vector3 vertex=platform.meshFilter.transform.TransformPoint(vertices[i]);
                Assert.Less(Vector2.Distance(rotated[i],new Vector2(vertex.x,vertex.y)),0.001f);
            }
            Physics.SyncTransforms();
            var visible=platform.meshFilter.GetComponent<Renderer>().bounds;
            var solid=platform.solid.bounds;
            Assert.Less(Vector3.Distance(visible.center,solid.center),0.005f);
            Assert.Less(Vector3.Distance(visible.size,solid.size),0.005f);
            Rect hull=HullBounds(rotated);
            Assert.AreEqual(hull.xMin,solid.min.x,0.005f); Assert.AreEqual(hull.xMax,solid.max.x,0.005f);
            Assert.AreEqual(hull.yMin,solid.min.y,0.005f); Assert.AreEqual(hull.yMax,solid.max.y,0.005f);
            Assert.IsFalse(Interactor.IsHolding); Assert.IsTrue(prop.GetComponent<CarryableBlock>().IsSuspended);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PauseAndBothCrossingsFreezeRotationAndReleaseSuspendedObjectOnRoomReturn()
        {
            var prop=ArrangeHeldSourceAtMirror();
            Assert.IsTrue(Interactor.RotateHeld(new Vector3(15,25,35)));
            Quaternion held=prop.transform.rotation;
            yield return PressAndRelease(Key.Escape);
            Assert.IsTrue(session.MenuOpen);
            Assert.IsFalse(Interactor.RotateHeld(Vector3.one*30));
            yield return PressAndRelease(Key.T,Key.F,Key.Q);
            Assert.Less(Quaternion.Angle(held,prop.transform.rotation),0.01f);
            yield return PressAndRelease(Key.Escape);
            Assert.IsFalse(session.MenuOpen);
            Assert.IsTrue(Interactor.ConfirmPlacement());
            session.EnterSide(); Assert.IsTrue(session.IsTransitioning);
            Assert.IsFalse(Interactor.RotateHeld(Vector3.one*30));
            yield return PressAndRelease(Key.T,Key.F,Key.Q);
            Assert.IsTrue(session.IsTransitioning);
            Assert.Less(Quaternion.Angle(held,prop.transform.rotation),0.01f);
            yield return WaitForCrossing();
            Assert.AreEqual(WorldMode.Side,session.State.Mode);
            Assert.IsFalse(Interactor.RotateHeld(Vector3.one*30));
            yield return PressAndRelease(Key.Q);
            Assert.Less(Quaternion.Angle(held,prop.transform.rotation),0.01f);
            session.EnterRoom(); Assert.IsTrue(session.IsTransitioning);
            Assert.IsFalse(Interactor.RotateHeld(Vector3.one*30));
            yield return PressAndRelease(Key.T,Key.F,Key.Q);
            Assert.IsTrue(session.IsTransitioning);
            Assert.Less(Quaternion.Angle(held,prop.transform.rotation),0.01f);
            yield return WaitForCrossing();
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.IsFalse(Interactor.IsHolding); Assert.IsFalse(prop.IsHeld);
            Assert.AreNotSame(session.roomCamera.transform,prop.transform.parent);
            Assert.Less(Quaternion.Angle(held,prop.transform.rotation),0.01f);
            var block=prop.GetComponent<CarryableBlock>();
            Assert.AreEqual(CarryableBlockState.Dynamic,block.State);
            Assert.IsTrue(block.Body.useGravity); Assert.IsFalse(block.Body.isKinematic);
            Assert.IsFalse(session.projection.platforms[(int)session.State.Age].HasSnapshot);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReturningWithCRecoversTheOriginalNonIdentityHomeOrientation()
        {
            var prop=session.projection.source;
            Quaternion home=Quaternion.Euler(14,27,-9);
            prop.transform.rotation=home;
            Assert.IsFalse(Interactor.RotateHeld(Vector3.one*30),"Rotation requires a held object.");
            Assert.IsTrue(Interactor.PickUp(prop));
            Assert.IsTrue(Interactor.RotateHeld(new Vector3(25,-35,40)));
            Assert.Greater(Quaternion.Angle(Quaternion.identity,prop.transform.localRotation),1f);
            var probe=session.gameObject.AddComponent<ReturnedBlockPoseProbe>();probe.session=session;probe.prop=prop;
            yield return PressAndRelease(Key.C);
            Assert.IsFalse(Interactor.IsHolding); Assert.IsFalse(prop.IsHeld);
            Assert.AreNotSame(session.roomCamera.transform,prop.transform.parent);
            Assert.IsTrue(probe.recorded,"C must return the held block through the real input loop.");
            Assert.Less(Vector3.Distance(prop.homePosition,probe.position),0.001f);
            Assert.Less(Quaternion.Angle(home,probe.rotation),0.01f);
            Assert.AreEqual(CarryableBlockState.Dynamic,prop.GetComponent<CarryableBlock>().State);
            Assert.IsTrue(prop.GetComponent<Collider>().enabled);
            Assert.IsFalse(Interactor.RotateHeld(Vector3.right*10));
        }
    }

    [DefaultExecutionOrder(30000)]
    public sealed class ReturnedBlockPoseProbe : MonoBehaviour
    {
        public GameSession session;
        public LabInteractable prop;
        public bool recorded;
        public Vector3 position;
        public Quaternion rotation;
        private void LateUpdate()
        {
            if(recorded || session==null || prop==null || session.checkpoints.interactor.IsHolding) return;
            recorded=true;position=prop.transform.position;rotation=prop.transform.rotation;
        }
    }
}

