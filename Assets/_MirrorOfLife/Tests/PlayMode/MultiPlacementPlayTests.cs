using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace MirrorOfLife.Tests
{
    public sealed class MultiPlacementPlayTests
    {
        private GameSession session;
        private RoomInteractor user;
        private GameObject fixture;
        private CarryableBlock first,second;
        private Mouse mouse;
        private bool requestedClick;
        private int inputFrames;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene"); yield return null;
            yield return null;session=Object.FindFirstObjectByType<GameSession>();Assert.IsNotNull(session);
            user=session.checkpoints.interactor;
            // This fixture intentionally keeps legacy static projection geometry, including source edits after confirmation.
            session.projection.confirmedPlatformsUseGravity=false;
            // These fixtures verify the original arbitrary-rotation projection geometry.
            // Unit-grid input and collision rules have their own GridPlacementPlayTests.
            if(user.gridPlacement!=null) { user.gridPlacement.enabled=false;user.gridPlacement=null; }
            session.room.enabled=false;user.enabled=false;session.presentation.enabled=false;
            fixture=new GameObject("MultiPlacement_TestFixture");
            first=CreateBlock("fixture_block_a",new Vector3(-4,2.5f,4));
            second=CreateBlock("fixture_block_b",new Vector3(4,2.5f,4));
            session.projection.blocks=new[]{first,second};session.projection.source=first.GetComponent<LabInteractable>();
            var mirror=session.projection.mirrorSurface;
            session.room.AdoptViewPose(mirror.position-mirror.forward*3,Quaternion.LookRotation(mirror.forward,Vector3.up));
            session.presentation.SyncMirrorView();Physics.SyncTransforms();
            mouse=InputSystem.AddDevice<Mouse>();InputSystem.onBeforeUpdate+=PushInput;InputSystem.onAfterUpdate+=SelectMouse;yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate-=PushInput;InputSystem.onAfterUpdate-=SelectMouse;
            if(mouse!=null) InputSystem.RemoveDevice(mouse);
            if(user!=null) user.CancelPlacement();
            if(fixture!=null) Object.Destroy(fixture);yield return null;
        }
        private void PushInput()
        {
            if(mouse==null || InputState.currentUpdateType!=InputUpdateType.Dynamic) return;
            var state=new MouseState();if(requestedClick) state=state.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(mouse,state);
        }
        private void SelectMouse()
        {
            if(mouse!=null && InputState.currentUpdateType==InputUpdateType.Dynamic) {mouse.MakeCurrent();inputFrames++;}
        }
        private IEnumerator Click()
        {
            requestedClick=true;int target=inputFrames+2;float deadline=Time.realtimeSinceStartup+5;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);
            requestedClick=false;target=inputFrames+2;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);
        }
        private CarryableBlock CreateBlock(string id,Vector3 home)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=id;go.transform.SetParent(fixture.transform);
            go.transform.position=home;go.transform.localScale=new Vector3(0.5f,0.3f,0.5f);
            var lab=go.AddComponent<LabInteractable>();lab.session=session;lab.kind=InteractionKind.Move;lab.homePosition=home;lab.visual=go.GetComponent<Renderer>();lab.displayName=id;
            go.AddComponent<Rigidbody>();
            var block=go.AddComponent<CarryableBlock>();block.blockId=id;block.puzzleId="bridge_0";
            return block;
        }
        private Vector3 PlacementPosition(float lateral)
        {
            var mirror=session.projection.mirrorSurface;return mirror.position+mirror.right*lateral-mirror.forward;
        }
        private void Place(CarryableBlock block,float lateral)
        {
            Assert.IsTrue(user.PickUp(block.GetComponent<LabInteractable>()));Assert.IsTrue(user.BeginPlacement());
            block.transform.SetPositionAndRotation(PlacementPosition(lateral),session.projection.mirrorSurface.rotation);
            Physics.SyncTransforms();Assert.IsTrue(user.ConfirmPlacement(),"A clear mirror-front pose must be legal.");
            Assert.IsFalse(user.IsHolding);Assert.IsTrue(block.IsSuspended);Assert.IsTrue(block.Body.isKinematic);Assert.IsFalse(block.Body.useGravity);
            Assert.IsFalse(block.IsStoredInMirror,"Free-placement prototype confirmation retains its visible suspended room object.");
            Assert.IsTrue(block.GetComponentsInChildren<Renderer>(true).All(r=>r.enabled));
            Assert.IsTrue(block.GetComponent<Collider>().enabled);
        }
        private IEnumerator WaitForCrossing()
        {
            float deadline=Time.realtimeSinceStartup+10;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);
        }
        private static Rect PlatformBounds(ProjectedPlatform platform)
        {
            var mesh=platform.meshFilter.sharedMesh;Assert.IsNotNull(mesh);
            Vector2 min=new Vector2(float.PositiveInfinity,float.PositiveInfinity),max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            foreach(var vertex in mesh.vertices)
            {
                var p=platform.meshFilter.transform.TransformPoint(vertex);
                min=Vector2.Min(min,new Vector2(p.x,p.y));max=Vector2.Max(max,new Vector2(p.x,p.y));
            }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        [UnityTest] public IEnumerator TwoRealLeftClicksStartAndConfirmASuspendedPlacement()
        {
            Assert.IsTrue(user.PickUp(first.GetComponent<LabInteractable>()));user.enabled=true;
            yield return Click();Assert.IsTrue(user.IsPlacing);Assert.AreEqual(CarryableBlockState.Placing,first.State);
            Assert.AreNotSame(session.roomCamera.transform,first.transform.parent);
            Assert.IsTrue(user.RotateHeld(new Vector3(0,0,30)));Quaternion rotation=first.transform.rotation;
            yield return Click();Assert.IsFalse(user.IsPlacing);Assert.IsFalse(user.IsHolding);Assert.IsTrue(first.IsSuspended);
            Assert.Less(Quaternion.Angle(rotation,first.transform.rotation),0.01f);
            Vector3 position=first.transform.position;yield return new WaitForSeconds(0.15f);
            Assert.Less(Vector3.Distance(position,first.transform.position),0.001f,"Confirmed placement must remain suspended.");
            Assert.IsTrue(user.PickUp(second.GetComponent<LabInteractable>()));Assert.AreSame(second.GetComponent<LabInteractable>(),user.HeldProp);
        }
        [UnityTest] public IEnumerator IndependentBlocksProduceSeparatePlatformsAndLeaveTheGapEmpty()
        {
            Place(first,-0.9f);Place(second,0.9f);
            Assert.IsTrue(session.projection.UpdatePreview());Assert.AreEqual(2,session.projection.CandidateCount);
            Assert.IsTrue(session.projection.PrepareEntry());session.projection.CommitEntry();
            var a=session.projection.GetPlatform(first.blockId,LifeAge.Child);
            var b=session.projection.GetPlatform(second.blockId,LifeAge.Child);
            Assert.IsNotNull(a);Assert.IsNotNull(b);Assert.AreNotSame(a,b);
            Assert.AreEqual(2,session.projection.GetPlatforms(LifeAge.Child).Count(p=>p.HasSnapshot));
            Assert.IsTrue(a.solid.enabled);Assert.IsTrue(b.solid.enabled);
            Assert.AreSame(a.meshFilter.sharedMesh,a.solid.sharedMesh);Assert.AreSame(b.meshFilter.sharedMesh,b.solid.sharedMesh);
            Physics.SyncTransforms();Rect ra=PlatformBounds(a),rb=PlatformBounds(b);
            Assert.Less(ra.xMax,rb.xMin-0.1f,"A combined convex hull would incorrectly fill this gap.");
            Vector3 gap=new Vector3((ra.xMax+rb.xMin)*0.5f,(ra.center.y+rb.center.y)*0.5f,40);
            var ray=new Ray(gap-Vector3.forward*2,Vector3.forward);RaycastHit hit;
            Assert.IsFalse(a.solid.Raycast(ray,out hit,4));Assert.IsFalse(b.solid.Raycast(ray,out hit,4));yield return null;
        }
        [UnityTest] public IEnumerator EntryFreezesEveryCandidateAndCancelledEntryRetainsPreviousCollision()
        {
            Place(first,-0.9f);Place(second,0.9f);
            Assert.IsTrue(session.projection.PrepareEntry());session.projection.CommitEntry();
            var a=session.projection.GetPlatform(first.blockId,LifeAge.Child);var b=session.projection.GetPlatform(second.blockId,LifeAge.Child);
            Rect oldA=PlatformBounds(a),oldB=PlatformBounds(b);
            first.transform.position+=session.projection.mirrorSurface.up*0.4f;
            second.transform.position+=session.projection.mirrorSurface.up*0.6f;
            Assert.IsTrue(session.projection.UpdatePreview());var frozen=session.projection.CandidateHull;
            session.EnterSide();Assert.IsTrue(session.IsTransitioning);Assert.IsTrue(session.projection.IsPending);
            first.transform.position+=Vector3.right*0.2f;second.transform.position-=Vector3.right*0.2f;
            Assert.IsTrue(session.projection.UpdatePreview());Assert.AreEqual(2,session.projection.CandidateCount);
            var actual=session.projection.CandidateHull;Assert.AreEqual(frozen.Length,actual.Length);
            for(int i=0;i<frozen.Length;i++) Assert.Less(Vector2.Distance(frozen[i],actual[i]),0.0001f);
            Assert.AreEqual(oldA,PlatformBounds(a));Assert.AreEqual(oldB,PlatformBounds(b));
            session.transition.enabled=false;yield return null;
            Assert.IsFalse(session.IsTransitioning);Assert.IsFalse(session.projection.IsPending);Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.IsTrue(first.IsSuspended);Assert.IsTrue(second.IsSuspended);
            Assert.AreEqual(oldA,PlatformBounds(a));Assert.AreEqual(oldB,PlatformBounds(b));
            Assert.IsTrue(a.solid.enabled);Assert.IsTrue(b.solid.enabled);
        }
        [UnityTest] public IEnumerator CompletingExitClearsAllPlatformsAndBothBlocksFallUnderRealGravity()
        {
            Place(first,-0.9f);Place(second,0.9f);
            session.EnterSide();yield return WaitForCrossing();
            var platforms=session.projection.GetPlatforms(LifeAge.Child).ToArray();
            Assert.AreEqual(2,platforms.Count(p=>p.HasSnapshot));Assert.IsTrue(first.IsSuspended);Assert.IsTrue(second.IsSuspended);
            Vector3 a=first.transform.position,b=second.transform.position;
            session.EnterRoom();Assert.IsTrue(session.IsTransitioning);
            Assert.IsTrue(first.Body.isKinematic);Assert.IsTrue(second.Body.isKinematic);
            foreach(var platform in platforms) Assert.IsTrue(platform.HasSnapshot,"The pending exit must not clear a live side-world collider.");
            yield return WaitForCrossing();
            foreach(var platform in platforms) {Assert.IsFalse(platform.HasSnapshot);Assert.IsFalse(platform.solid.enabled);}
            Assert.AreEqual(CarryableBlockState.Dynamic,first.State);Assert.AreEqual(CarryableBlockState.Dynamic,second.State);
            Assert.IsTrue(first.Body.useGravity);Assert.IsTrue(second.Body.useGravity);
            Assert.IsFalse(first.Body.isKinematic);Assert.IsFalse(second.Body.isKinematic);
            yield return new WaitForSeconds(0.45f);
            Assert.Less(first.transform.position.y,a.y-0.2f);Assert.Less(second.transform.position.y,b.y-0.2f);
            yield return new WaitForSeconds(0.8f);
            Assert.Greater(first.GetComponent<Collider>().bounds.min.y,-0.05f);Assert.Greater(second.GetComponent<Collider>().bounds.min.y,-0.05f);
            Assert.Less(Mathf.Abs(first.Body.linearVelocity.y),0.2f);Assert.Less(Mathf.Abs(second.Body.linearVelocity.y),0.2f);
        }
        [UnityTest] public IEnumerator ResetUnfinishedPlacementReturnsBlocksSafelyAndPreservesDelivery()
        {
            Place(first,-0.9f);Place(second,0.9f);
            Assert.IsTrue(session.projection.PrepareEntry());session.projection.CommitEntry();
            var platforms=session.projection.GetPlatforms(LifeAge.Child).ToArray();
            session.State.Acquire("reset_delivery");session.State.Deliver("reset_delivery");
            session.checkpoints.SetCheckpoint(new Vector3(4,0.06f,40),"bridge_0");
            session.checkpoints.ResetCurrentPuzzle();
            foreach(var platform in platforms) {Assert.IsFalse(platform.HasSnapshot);Assert.IsFalse(platform.solid.enabled);}
            Assert.IsFalse(user.IsHolding);Assert.IsFalse(user.IsPlacing);
            Assert.Less(Vector3.Distance(session.side.transform.position,session.checkpoints.CurrentPosition),0.01f);
            Assert.Less(Vector3.Distance(first.transform.position,first.HomePosition),0.01f);
            Assert.Less(Vector3.Distance(second.transform.position,second.HomePosition),0.01f);
            Assert.AreEqual(ItemStatus.Delivered,session.State.Item("reset_delivery"));
            Assert.AreEqual(LifeAge.Child,session.State.Age);yield return null;
        }
        [UnityTest] public IEnumerator IllegalOverlappingPlacementCannotBeConfirmed()
        {
            Assert.IsTrue(user.PickUp(first.GetComponent<LabInteractable>()));Assert.IsTrue(user.BeginPlacement());
            first.transform.position=new Vector3(0,-0.1f,4);Physics.SyncTransforms();
            Assert.IsFalse(user.ConfirmPlacement());Assert.IsTrue(user.IsPlacing);Assert.IsTrue(user.IsHolding);
            Assert.AreEqual(CarryableBlockState.Placing,first.State);
            user.CancelPlacement();Assert.IsFalse(user.IsHolding);Assert.IsFalse(user.IsPlacing);yield return null;
        }

        [UnityTest] public IEnumerator SuspendedBlockOutsideMirrorOpeningDoesNotBlockAValidProjection()
        {
            Place(first,-0.9f);
            float outside=session.projection.mirrorSurface.lossyScale.x*0.5f+second.transform.lossyScale.x*0.5f+0.5f;
            Place(second,outside);
            Assert.IsTrue(first.IsSuspended);Assert.IsTrue(second.IsSuspended);
            Assert.IsTrue(session.projection.UpdatePreview());
            Assert.AreEqual(1,session.projection.CandidateCount);
            Assert.IsTrue(session.projection.PrepareEntry(),"A valid mirror-front block must remain usable when another placement is outside the mirror.");
            session.projection.CommitEntry();
            var valid=session.projection.GetPlatform(first.blockId,LifeAge.Child);
            var outsidePlatform=session.projection.GetPlatform(second.blockId,LifeAge.Child);
            Assert.IsNotNull(valid);Assert.IsTrue(valid.HasSnapshot);Assert.IsTrue(valid.solid.enabled);
            Assert.IsTrue(outsidePlatform==null || !outsidePlatform.HasSnapshot);
            Assert.AreEqual(1,session.projection.GetPlatforms(LifeAge.Child).Length);
            first.ResetHome();
            Assert.IsFalse(session.projection.UpdatePreview());Assert.AreEqual(0,session.projection.CandidateCount);
            Assert.IsTrue(session.projection.PrepareEntry(),"Only out-of-range placements must still allow an empty mirror entry.");
            session.projection.CommitEntry();Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length);
            Assert.IsFalse(valid.HasSnapshot);Assert.IsFalse(valid.solid.enabled);yield return null;
        }

        private void BeginSecondPreview()
        {
            Assert.IsTrue(user.PickUp(second.GetComponent<LabInteractable>()));Assert.IsTrue(user.BeginPlacement());
            second.transform.SetPositionAndRotation(PlacementPosition(0.9f),session.projection.mirrorSurface.rotation);
            Physics.SyncTransforms();
        }
        private void AssertPlacementImage(LabHud hud)
        {
            Assert.IsTrue(hud.PlacementPreviewVisible);
            var panel=hud.transform.Find("PlacementMirrorPreview");Assert.IsNotNull(panel);
            var image=panel.Find("MirrorFeed").GetComponent<RawImage>();Assert.IsNotNull(image);
            Assert.AreSame(session.mirrorCamera.targetTexture,image.texture);
            Vector3 scale=session.projection.mirrorSurface.lossyScale;
            Rect expected=MirrorTransition.FitView(Mathf.Abs(scale.x/scale.y),session.sideCamera.aspect);
            Assert.Less(Vector2.Distance(expected.position,image.uvRect.position),0.0001f);
            Assert.Less(Vector2.Distance(expected.size,image.uvRect.size),0.0001f);
            Assert.AreEqual(Mathf.Abs(scale.x/scale.y),image.rectTransform.rect.width/image.rectTransform.rect.height,0.002f);
            Assert.AreEqual(session.sideCamera.aspect*image.uvRect.width/image.uvRect.height,
                image.rectTransform.rect.width/image.rectTransform.rect.height,0.002f);
            foreach(var graphic in panel.GetComponentsInChildren<Graphic>(true)) Assert.IsFalse(graphic.raycastTarget,graphic.name);
        }
        private static float HullDistance(Vector2[] firstHull,Vector2[] secondHull)
        {
            float difference=0;
            foreach(var point in firstHull)
            {
                float nearest=float.PositiveInfinity;
                foreach(var other in secondHull) nearest=Mathf.Min(nearest,Vector2.Distance(point,other));
                difference=Mathf.Max(difference,nearest);
            }
            foreach(var point in secondHull)
            {
                float nearest=float.PositiveInfinity;
                foreach(var other in firstHull) nearest=Mathf.Min(nearest,Vector2.Distance(point,other));
                difference=Mathf.Max(difference,nearest);
            }
            return difference;
        }
        [UnityTest] public IEnumerator NonCompatibilityBlockPreviewsBesideSuspendedBlockAndLiveHudFollowsPlacementState()
        {
            var hud=Object.FindFirstObjectByType<LabHud>();Assert.IsNotNull(hud);Assert.AreSame(user,hud.interactor);
            hud.showPlacementPreview=true;hud.placementPreviewWidth=360;
            Place(first,-0.9f);BeginSecondPreview();
            Assert.IsTrue(session.projection.UpdatePreview());Assert.AreEqual(2,session.projection.CandidateCount);
            var existing=session.projection.GetPreview(first.blockId);var current=session.projection.GetPreview(second.blockId);
            Assert.IsNotNull(existing);Assert.IsNotNull(current);Assert.AreNotSame(existing,current);
            Assert.IsTrue(existing.meshFilter.GetComponent<Renderer>().enabled);Assert.IsTrue(current.meshFilter.GetComponent<Renderer>().enabled);
            Assert.IsFalse(existing.solid.enabled);Assert.IsFalse(current.solid.enabled);
            var before=session.projection.GetCandidateHull(second.blockId);
            Rect prior=PlatformBounds(current);
            Assert.IsTrue(user.RotateHeld(new Vector3(0,0,45)));Assert.IsTrue(session.projection.UpdatePreview());
            var rotated=session.projection.GetCandidateHull(second.blockId);
            Assert.Greater(HullDistance(before,rotated),0.05f);Assert.Greater(Mathf.Abs(PlatformBounds(current).height-prior.height),0.05f);
            Assert.AreEqual(rotated.Length*2,current.meshFilter.sharedMesh.vertexCount);
            yield return null;AssertPlacementImage(hud);
            var image=hud.transform.Find("PlacementMirrorPreview/MirrorFeed").GetComponent<RawImage>();
            Assert.AreEqual(360,image.rectTransform.rect.width,0.001f);
            hud.showPlacementPreview=false;yield return null;Assert.IsFalse(hud.PlacementPreviewVisible);
            hud.showPlacementPreview=true;yield return null;AssertPlacementImage(hud);
            user.CancelPlacement();yield return null;
            Assert.IsFalse(hud.PlacementPreviewVisible);Assert.IsTrue(first.IsSuspended);
            Assert.AreEqual(1,session.projection.CandidateCount);Assert.IsNull(session.projection.GetPreview(second.blockId));
            BeginSecondPreview();Assert.IsTrue(session.projection.UpdatePreview());yield return null;AssertPlacementImage(hud);
            Assert.IsTrue(user.ConfirmPlacement());yield return null;Assert.IsFalse(hud.PlacementPreviewVisible);
            Assert.AreEqual(2,session.projection.CandidateCount);
            session.EnterSide();yield return null;Assert.IsFalse(hud.PlacementPreviewVisible);
            yield return WaitForCrossing();Assert.AreEqual(WorldMode.Side,session.State.Mode);Assert.IsFalse(hud.PlacementPreviewVisible);
        }

        private static int VisibleNonSolidPreviews()
        {
            // Runtime previews use DontSave and are omitted by Object.FindObjectsByType.
            // Count active scene instances, excluding prefab assets and hidden stale previews.
            return Resources.FindObjectsOfTypeAll<ProjectedPlatform>()
                .Count(p=>p.gameObject.scene.IsValid() && p.gameObject.activeInHierarchy && p.HasSnapshot &&
                    p.meshFilter!=null && p.meshFilter.GetComponent<Renderer>().enabled && !p.solid.enabled);
        }
        [UnityTest] public IEnumerator OrdinaryHeldBlockHasNoProjectionUntilPlacementAndRepickingOnlyHidesThatBlock()
        {
            var hud=Object.FindFirstObjectByType<LabHud>();Assert.IsNotNull(hud);hud.showPlacementPreview=true;
            Assert.IsTrue(user.PickUp(first.GetComponent<LabInteractable>()));
            first.transform.SetPositionAndRotation(PlacementPosition(-0.9f),session.projection.mirrorSurface.rotation);
            Physics.SyncTransforms();Assert.AreEqual(CarryableBlockState.Held,first.State);Assert.IsFalse(user.IsPlacing);
            Assert.IsFalse(session.projection.UpdatePreview(),"Even a normal carried block inside the mirror opening must have no projected image.");
            Assert.AreEqual(0,session.projection.CandidateCount);Assert.IsNull(session.projection.GetPreview(first.blockId));
            Assert.AreEqual(0,session.projection.GetCandidateHull(first.blockId).Length);Assert.AreEqual(0,VisibleNonSolidPreviews());
            Assert.IsFalse(session.projection.preview.GetComponent<Renderer>().enabled);
            yield return null;Assert.IsFalse(hud.PlacementPreviewVisible);
            Assert.IsTrue(user.RotateHeld(new Vector3(0,0,15)),"Ordinary carrying must retain rotation controls.");
            Assert.IsFalse(session.projection.UpdatePreview());Assert.AreEqual(0,VisibleNonSolidPreviews());
            Assert.IsTrue(user.BeginPlacement());
            first.transform.SetPositionAndRotation(PlacementPosition(-0.9f),session.projection.mirrorSurface.rotation);
            Physics.SyncTransforms();Assert.IsTrue(session.projection.UpdatePreview());Assert.AreEqual(1,session.projection.CandidateCount);
            var firstPreview=session.projection.GetPreview(first.blockId);Assert.IsNotNull(firstPreview);
            Assert.IsTrue(firstPreview.meshFilter.GetComponent<Renderer>().enabled);Assert.IsFalse(firstPreview.solid.enabled);
            var before=session.projection.GetCandidateHull(first.blockId);
            Assert.IsTrue(user.RotateHeld(new Vector3(0,0,35)));Assert.IsTrue(session.projection.UpdatePreview());
            var rotated=session.projection.GetCandidateHull(first.blockId);Assert.Greater(HullDistance(before,rotated),0.05f);
            Assert.AreEqual(rotated.Length*2,session.projection.GetPreview(first.blockId).meshFilter.sharedMesh.vertexCount);
            yield return null;AssertPlacementImage(hud);
            Assert.IsTrue(user.ConfirmPlacement());Assert.IsTrue(first.IsSuspended);
            Assert.IsTrue(session.projection.UpdatePreview());Assert.AreEqual(1,session.projection.CandidateCount);
            Assert.Less(HullDistance(rotated,session.projection.GetCandidateHull(first.blockId)),0.0001f);
            yield return null;Assert.IsFalse(hud.PlacementPreviewVisible);
            Place(second,0.9f);Assert.IsTrue(session.projection.UpdatePreview());
            string diagnostic = "A="+first.State+" held="+first.GetComponent<LabInteractable>().IsHeld+" age="+first.GetComponent<LabInteractable>().AgeAllowed+" pos="+first.transform.position+" scale="+first.transform.lossyScale+" hull="+session.projection.GetCandidateHull(first.blockId).Length
                +" B="+second.State+" held="+second.GetComponent<LabInteractable>().IsHeld+" age="+second.GetComponent<LabInteractable>().AgeAllowed+" pos="+second.transform.position+" scale="+second.transform.lossyScale+" hull="+session.projection.GetCandidateHull(second.blockId).Length
                +" side="+session.side.transform.position+" camera="+session.sideCamera.transform.position+" ortho="+session.sideCamera.orthographicSize;
            Assert.AreEqual(2,session.projection.CandidateCount,diagnostic);Assert.AreEqual(2,VisibleNonSolidPreviews(),diagnostic);
            var otherHull=session.projection.GetCandidateHull(second.blockId);
            Assert.IsTrue(user.PickUp(first.GetComponent<LabInteractable>()));
            first.transform.SetPositionAndRotation(PlacementPosition(-0.9f),session.projection.mirrorSurface.rotation);
            Physics.SyncTransforms();Assert.AreEqual(CarryableBlockState.Held,first.State);
            Assert.IsTrue(session.projection.UpdatePreview());Assert.AreEqual(1,session.projection.CandidateCount);
            Assert.IsNull(session.projection.GetPreview(first.blockId));Assert.AreEqual(0,session.projection.GetCandidateHull(first.blockId).Length);
            Assert.IsNotNull(session.projection.GetPreview(second.blockId));Assert.IsTrue(second.IsSuspended);
            Assert.IsTrue(session.projection.GetPreview(second.blockId).meshFilter.GetComponent<Renderer>().enabled);
            Assert.Less(HullDistance(otherHull,session.projection.GetCandidateHull(second.blockId)),0.0001f,
                "Picking up one placement must not hide or deform another suspended block.");
            Assert.AreEqual(1,VisibleNonSolidPreviews());yield return null;Assert.IsFalse(hud.PlacementPreviewVisible);
            Assert.IsTrue(user.BeginPlacement());
            first.transform.SetPositionAndRotation(PlacementPosition(-0.9f),session.projection.mirrorSurface.rotation);
            Physics.SyncTransforms();Assert.IsTrue(session.projection.UpdatePreview());
            Assert.AreEqual(2,session.projection.CandidateCount);Assert.AreEqual(2,VisibleNonSolidPreviews());
            yield return null;AssertPlacementImage(hud);
            user.CancelPlacement();Assert.IsTrue(session.projection.UpdatePreview());
            Assert.AreEqual(1,session.projection.CandidateCount);Assert.IsNull(session.projection.GetPreview(first.blockId));
            Assert.IsTrue(second.IsSuspended);Assert.AreEqual(1,VisibleNonSolidPreviews());
            yield return null;Assert.IsFalse(hud.PlacementPreviewVisible);
        }

        [UnityTest] public IEnumerator UnconfirmedSecondBlockCanPreviewButCannotPublishCollision()
        {
            Place(first,-0.9f);Assert.IsTrue(session.projection.PrepareEntry());session.projection.CommitEntry();
            var published=session.projection.GetPlatform(first.blockId,LifeAge.Child);Assert.IsNotNull(published);
            Rect previous=PlatformBounds(published);var previousMesh=published.solid.sharedMesh;
            BeginSecondPreview();Assert.IsTrue(session.projection.UpdatePreview());Assert.AreEqual(2,session.projection.CandidateCount);
            Assert.IsFalse(session.projection.PrepareEntry());Assert.IsFalse(session.projection.IsPending);
            Assert.IsTrue(user.IsPlacing);Assert.IsFalse(session.projection.GetPreview(second.blockId).solid.enabled);
            session.projection.CommitEntry();
            Assert.IsNull(session.projection.GetPlatform(second.blockId,LifeAge.Child));
            Assert.AreSame(previousMesh,published.solid.sharedMesh);Assert.AreEqual(previous,PlatformBounds(published));
            Assert.IsTrue(published.HasSnapshot);Assert.IsTrue(published.solid.enabled);
            user.CancelPlacement();
            Assert.IsTrue(user.PickUp(second.GetComponent<LabInteractable>()));
            Assert.IsFalse(user.IsPlacing);Assert.IsTrue(session.projection.UpdatePreview());Assert.AreEqual(1,session.projection.CandidateCount);
            Assert.IsNull(session.projection.GetPreview(second.blockId));Assert.IsNotNull(session.projection.GetPreview(first.blockId));
            Assert.IsTrue(session.projection.PrepareEntry());session.projection.CommitEntry();
            Assert.IsNull(session.projection.GetPlatform(second.blockId,LifeAge.Child),"A new carried object must not become solid before placement confirmation.");
            Assert.AreEqual(1,session.projection.GetPlatforms(LifeAge.Child).Length);
            Assert.AreEqual(previous,PlatformBounds(published));Assert.IsTrue(user.IsHolding);
            user.CancelPlacement();yield return null;
        }
    }
}
