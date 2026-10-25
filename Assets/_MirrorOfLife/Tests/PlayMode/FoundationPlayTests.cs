using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace MirrorOfLife.Tests
{
    public sealed class FoundationPlayTests
    {
        private GameSession session;
        private Keyboard virtualKeyboard;
        [UnityTearDown] public IEnumerator Cleanup() { if(virtualKeyboard!=null) InputSystem.RemoveDevice(virtualKeyboard); virtualKeyboard=null; yield return null; }
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("TestScene");
            yield return null;
            var level=Object.FindFirstObjectByType<LevelOneController>();
            if(level!=null) level.UseLegacyAcceptance();
            yield return null; session=Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            // Preserve the legacy bridge/entry/render geometry contracts; the new Level 1 integration suite leaves gravity enabled.
            session.projection.confirmedPlatformsUseGravity=false;
            yield return new WaitForSeconds(0.1f);
        }
        private IEnumerator WaitForCrossing()
        {
            float deadline=Time.realtimeSinceStartup+5f;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning,"Mirror crossing did not finish.");
        }
        private void GrowTo(LifeAge age)
        {
            while(session.State.Age<age) session.Advance(session.State.Age,"test_"+session.State.Age);
        }

        private RoomInteractor Interactor { get { return session.room.GetComponent<RoomInteractor>(); } }
        private static Vector2[] Rectangle(Rect r)
        {
            return new[] { r.min,new Vector2(r.xMax,r.yMin),r.max,new Vector2(r.xMin,r.yMax) };
        }
        private static Rect HullBounds(Vector2[] hull)
        {
            Assert.IsNotNull(hull); Assert.GreaterOrEqual(hull.Length,3);
            Vector2 min=hull[0],max=hull[0];
            foreach(var p in hull) { min=Vector2.Min(min,p); max=Vector2.Max(max,p); }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        private static Bounds MeshWorldBounds(ProjectedPlatform platform)
        {
            Assert.IsNotNull(platform.meshFilter); Assert.IsNotNull(platform.meshFilter.sharedMesh);
            var vertices=platform.meshFilter.sharedMesh.vertices;
            Assert.GreaterOrEqual(vertices.Length,6);
            var bounds=new Bounds(platform.meshFilter.transform.TransformPoint(vertices[0]),Vector3.zero);
            foreach(var v in vertices) bounds.Encapsulate(platform.meshFilter.transform.TransformPoint(v));
            return bounds;
        }
        private static void AssertRect(Rect expected,Rect actual,float tolerance=0.005f)
        {
            Assert.Less(Vector2.Distance(expected.min,actual.min),tolerance);
            Assert.Less(Vector2.Distance(expected.max,actual.max),tolerance);
        }
        private static Rect PlatformRect(ProjectedPlatform platform)
        {
            var b=MeshWorldBounds(platform); return Rect.MinMaxRect(b.min.x,b.min.y,b.max.x,b.max.y);
        }
        private void ConfigureBridge(int age)
        {
            session.projection.platforms[age].Configure(Rectangle(new Rect(age*36+9.85f,-0.5f,3.35f,0.5f)),
                40,session.tuning.projectionDepth,true);
        }
        private LabInteractable ArrangeHeldSourceAtMirror(float distance=1f)
        {
            session.room.enabled=false; Interactor.enabled=false; session.presentation.enabled=false;
            var prop=session.projection.source;
            Assert.IsNotNull(prop);
            var block=prop.GetComponent<CarryableBlock>(); Assert.IsNotNull(block);
            if(!block.IsSuspended) { Assert.IsTrue(Interactor.IsHolding || Interactor.PickUp(prop)); Assert.IsTrue(Interactor.BeginPlacement()); }
            var mirror=session.projection.mirrorSurface;
            session.room.AlignView(Quaternion.LookRotation(mirror.forward,Vector3.up));
            prop.transform.SetPositionAndRotation(mirror.position-mirror.forward*distance,mirror.rotation);
            Physics.SyncTransforms();
            if(Interactor.IsPlacing) Assert.IsTrue(Interactor.ConfirmPlacement(),"The arranged mirror source must be a legal suspended placement.");
            session.presentation.SyncMirrorView();
            Assert.IsTrue(session.projection.UpdatePreview()); Assert.IsTrue(session.projection.IsCandidateVisible);
            return prop;
        }
        private void AssertProjectionRenderAndCollision(ProjectedPlatform platform,Vector2[] hull)
        {
            Assert.IsTrue(platform.HasSnapshot); Assert.IsTrue(platform.solid.enabled);
            Assert.AreSame(platform.meshFilter.sharedMesh,platform.solid.sharedMesh);
            AssertRect(HullBounds(hull),PlatformRect(platform));
            Physics.SyncTransforms();
            var visible=MeshWorldBounds(platform); var solid=platform.solid.bounds;
            Assert.Less(Vector3.Distance(visible.center,solid.center),0.005f);
            Assert.Less(Vector3.Distance(visible.size,solid.size),0.005f);
        }

        [UnityTest] public IEnumerator SceneReferencesAndRoomInputAreReady()
        {
            Assert.IsNotNull(session.input.source); Assert.IsNotNull(session.roomCamera); Assert.IsNotNull(session.mirrorCamera.targetTexture);
            Assert.AreEqual(4,session.tuning.ages.Length); Assert.AreEqual(8,session.checkpoints.links.Length);
            Assert.IsNotNull(session.projection); Assert.AreEqual(4,session.projection.platforms.Length);
            Assert.IsFalse(System.Array.Exists(session.checkpoints.links,l=>l.puzzleId.StartsWith("bridge_")));
            Assert.IsTrue(session.roomCamera.enabled); Assert.IsFalse(session.sideCamera.enabled); yield return null;
        }
        [UnityTest] public IEnumerator SwitchingPausesMotionClockAndPreservesAirJump()
        {
            GrowTo(LifeAge.Student); session.EnterSide(); yield return WaitForCrossing(); yield return new WaitForSeconds(0.15f);
            Assert.IsTrue(session.side.Grounded); Assert.IsTrue(session.side.TryJump()); yield return new WaitForSeconds(0.12f);
            session.EnterRoom(); Vector3 position=session.side.transform.position;
            int jumps=session.side.Air.JumpsUsed; float peak=session.side.Air.PeakFeetY; float velocity=session.side.VerticalSpeed;
            var clock=Object.FindFirstObjectByType<SideClock>(); float elapsed=clock.Elapsed;
            yield return new WaitForSeconds(0.25f);
            Assert.Less(Vector3.Distance(position,session.side.transform.position),0.001f);
            Assert.AreEqual(jumps,session.side.Air.JumpsUsed); Assert.AreEqual(peak,session.side.Air.PeakFeetY); Assert.AreEqual(velocity,session.side.VerticalSpeed,0.001f);
            Assert.AreEqual(elapsed,clock.Elapsed,0.001f);
            yield return WaitForCrossing(); session.EnterSide(); yield return WaitForCrossing(); Assert.IsTrue(session.side.TryJump()); Assert.IsFalse(session.side.TryJump());
        }

        [UnityTest] public IEnumerator RemainingWorldLinksStillUpdateColliderAndRejectPlayerOverlap()
        {
            var link=session.checkpoints.links[0];
            Assert.IsFalse(link.puzzleId.StartsWith("bridge_"));
            Assert.IsTrue(link.TrySet(1)); Assert.Less(Vector3.Distance(link.target.position,link.activePosition),0.001f);
            Assert.IsNotNull(link.target.GetComponent<Collider>());
            Assert.IsTrue(link.TrySet(0)); session.side.Teleport(link.activePosition);
            Assert.IsFalse(link.TrySet(1)); Assert.AreEqual(0,link.State);
            yield return null;
        }

        [UnityTest] public IEnumerator LocalResetKeepsDeliveryCompletedProjectionsAndGrowth()
        {
            session.State.Acquire("test_token"); session.State.Deliver("test_token");
            ConfigureBridge(0); session.State.CompletedPuzzles.Add("bridge_0");
            Rect completed=PlatformRect(session.projection.platforms[0]);
            session.checkpoints.ResetCurrentPuzzle();
            Assert.IsTrue(session.projection.platforms[0].HasSnapshot);
            AssertRect(completed,PlatformRect(session.projection.platforms[0]));
            Assert.AreEqual(ItemStatus.Delivered,session.State.Item("test_token"));
            session.Advance(LifeAge.Child,"child-test");
            ConfigureBridge(1); session.checkpoints.ResetCurrentPuzzle();
            Assert.IsFalse(session.projection.platforms[1].HasSnapshot);
            Assert.IsTrue(session.projection.platforms[0].HasSnapshot);
            Assert.AreEqual(LifeAge.Student,session.State.Age); Assert.AreEqual(1,session.State.GrowthNodes.Count);
            Assert.AreEqual(ItemStatus.Delivered,session.State.Item("test_token"));
            yield return null;
        }

        [UnityTest] public IEnumerator UnfinishedProjectionResetReturnsHeldObjectAndPreservesOtherAgeSnapshots()
        {
            ConfigureBridge(0); ConfigureBridge(2);
            var prop=session.projection.source;
            Assert.IsTrue(Interactor.PickUp(prop)); Assert.IsTrue(Interactor.IsHolding);
            session.checkpoints.ResetCurrentPuzzle();
            Assert.IsFalse(session.projection.platforms[0].HasSnapshot);
            Assert.IsFalse(session.projection.platforms[0].solid.enabled);
            Assert.IsTrue(session.projection.platforms[2].HasSnapshot);
            Assert.IsFalse(Interactor.IsHolding);
            Assert.Less(Vector3.Distance(prop.transform.position,prop.homePosition),0.001f);
            Assert.Less(Vector3.Distance(session.side.transform.position,session.checkpoints.CurrentPosition),0.01f);
            yield return null;
        }
        [UnityTest] public IEnumerator ChildHighFallRestoresCheckpoint()
        {
            int before=session.checkpoints.RespawnCount;
            Object.FindFirstObjectByType<LabDiagnostics>().DropTest(); yield return WaitForCrossing();
            yield return new WaitForSeconds(1.4f);
            Assert.Greater(session.checkpoints.RespawnCount,before);
            Assert.Less(Mathf.Abs(session.side.transform.position.y-session.checkpoints.CurrentPosition.y),0.15f);
        }
        [UnityTest] public IEnumerator StudentHighFallIsAllowedButVoidStillResets()
        {
            GrowTo(LifeAge.Student); int before=session.checkpoints.RespawnCount;
            var lab=Object.FindFirstObjectByType<LabDiagnostics>(); lab.DropTest(); yield return WaitForCrossing();
            yield return new WaitForSeconds(1.4f); Assert.AreEqual(before,session.checkpoints.RespawnCount);
            lab.VoidTest(); yield return new WaitForSeconds(0.2f); Assert.Greater(session.checkpoints.RespawnCount,before);
        }
        [UnityTest] public IEnumerator ElderCannotAscendUntilCaneIsUsed()
        {
            GrowTo(LifeAge.Elder); session.EnterRoom();
            session.side.Teleport(new Vector3(125.3f,0.06f,40));
            for(int i=0;i<65;i++) session.side.Tick(1,false,0.02f);
            float blockedX=session.side.transform.position.x;
            Assert.Less(blockedX,126.2f);
            session.State.Acquire("cane"); session.State.CaneEquipped=true;
            for(int i=0;i<70;i++) session.side.Tick(1,false,0.02f);
            Assert.Greater(session.side.transform.position.x,blockedX+1f);
            Assert.Greater(session.side.transform.position.y,0.25f);
            Assert.AreEqual(0,session.Profile.AllowedJumps); Assert.IsTrue(session.Profile.HasFallLimit);
            yield return null;
        }
        [UnityTest] public IEnumerator GrowthMarkerIsProgressDrivenAndOnlyFiresOnce()
        {
            session.EnterSide(); yield return WaitForCrossing(); session.side.Teleport(new Vector3(30,0.06f,40)); yield return null;
            Assert.AreEqual(LifeAge.Child,session.State.Age);
            session.State.CompletedPuzzles.Add("bridge_0"); yield return null; yield return null;
            Assert.AreEqual(LifeAge.Student,session.State.Age); Assert.AreEqual(1,session.State.GrowthNodes.Count);
            Assert.IsFalse(session.Advance(LifeAge.Child,"growth_0")); Assert.AreEqual(1,session.State.GrowthNodes.Count);
        }


        [UnityTest] public IEnumerator RealEInputCarriesObjectToMirrorAndJayStandsOnItsCommittedProjection()
        {
            virtualKeyboard=InputSystem.AddDevice<Keyboard>(); session.room.enabled=false;
            var prop=session.projection.source; var user=Interactor;
            var controller=session.room.GetComponent<CharacterController>();
            controller.enabled=false; session.room.transform.position=prop.homePosition+new Vector3(0,-prop.homePosition.y+0.1f,-2);
            controller.enabled=true; session.room.view.LookAt(prop.homePosition);
            yield return null; yield return null;
            StringAssert.Contains(prop.displayName,user.Prompt);
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState(Key.E)); yield return null; yield return null;
            Assert.IsTrue(user.IsHolding); Assert.AreSame(prop,user.HeldProp);
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState()); yield return null;
            session.room.AlignView(Quaternion.identity); session.room.enabled=true;
            Vector3 start=session.room.transform.position;
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState(Key.W));
            for(int i=0;i<10;i++) yield return null;
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState()); yield return null;
            Assert.Greater(Vector3.Distance(start,session.room.transform.position),0.05f);
            Assert.Less(Vector3.Distance(prop.transform.position,session.room.view.TransformPoint(session.tuning.carryOffset)),0.015f);
            session.room.enabled=false;
            var mirror=session.projection.mirrorSurface;
            Quaternion facing=Quaternion.LookRotation(mirror.forward,Vector3.up);
            Vector3 eye=mirror.position+mirror.right*1.2f-mirror.forward-facing*session.tuning.carryOffset;
            session.room.AdoptViewPose(eye,facing);
            yield return null; yield return null;
            Assert.IsFalse(user.IsPlacing);
            Assert.IsFalse(session.projection.UpdatePreview(),"Ordinary carrying must not appear as a projected platform.");
            Assert.IsFalse(session.projection.IsCandidateVisible);Assert.AreEqual(0,session.projection.CandidateCount);
            Assert.IsNull(session.projection.GetPreview(prop.GetComponent<CarryableBlock>().blockId));
            Assert.IsFalse(session.projection.preview.GetComponent<Renderer>().enabled);
            Vector3 heldPosition=prop.transform.position; Quaternion heldRotation=prop.transform.rotation;
            Assert.IsTrue(user.BeginPlacement()); prop.transform.SetPositionAndRotation(heldPosition,heldRotation);
            Physics.SyncTransforms();
            Assert.IsTrue(session.projection.UpdatePreview());Assert.IsTrue(session.projection.IsCandidateVisible);
            Assert.IsFalse(session.projection.preview.solid.enabled,"A live preview must not move frozen world collision.");
            Assert.IsTrue(user.ConfirmPlacement());
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState(Key.E)); yield return null; yield return null;
            Assert.IsTrue(session.IsTransitioning); Assert.IsTrue(session.projection.IsPending);
            var hull=(Vector2[])session.projection.CandidateHull.Clone();
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState()); yield return WaitForCrossing();
            var platform=session.projection.platforms[0]; AssertProjectionRenderAndCollision(platform,hull);
            Assert.IsFalse(user.IsHolding); Assert.IsTrue(prop.GetComponent<CarryableBlock>().IsSuspended);
            var bounds=platform.solid.bounds;
            Assert.Greater(bounds.max.y,0.1f);
            int respawns=session.checkpoints.RespawnCount;
            session.side.Teleport(new Vector3(bounds.center.x,bounds.max.y+0.6f,40));
            for(int i=0;i<45;i++) { session.side.Tick(0,false,0.02f); yield return null; }
            Assert.IsTrue(session.side.Grounded);
            Assert.Less(Mathf.Abs(session.side.transform.position.y-bounds.max.y),0.12f);
            Assert.AreEqual(respawns,session.checkpoints.RespawnCount);
            Rect committed=PlatformRect(platform);
            session.EnterRoom(); yield return WaitForCrossing(); yield return null;
            Assert.IsFalse(user.IsHolding); Assert.IsFalse(platform.HasSnapshot); Assert.IsFalse(platform.solid.enabled);
            var released=prop.GetComponent<CarryableBlock>();
            Assert.AreEqual(CarryableBlockState.Dynamic,released.State);
            Assert.IsTrue(released.Body.useGravity); Assert.IsFalse(released.Body.isKinematic);
        }
        [UnityTest] public IEnumerator ElderUsesItsOwnSmallerSafeDrop()
        {
            GrowTo(LifeAge.Elder); session.EnterSide(); yield return WaitForCrossing();
            int before=session.checkpoints.RespawnCount;
            session.side.Teleport(session.checkpoints.CurrentPosition+Vector3.up*1.2f);
            yield return new WaitForSeconds(1f);
            Assert.Greater(session.checkpoints.RespawnCount,before);
        }

        [UnityTest] public IEnumerator AllFourAgeRoutesUseProjectedBridgesWithRequiredAgeAbilities()
        {
            session.EnterSide(); yield return WaitForCrossing();
            for(int age=0;age<4;age++)
            {
                Assert.AreEqual((LifeAge)age,session.State.Age); ConfigureBridge(age);
                Assert.IsTrue(session.projection.platforms[age].solid.enabled);
                if(age==3) { session.State.Acquire("cane"); session.State.CaneEquipped=true; }
                int frames=0; bool walkedOnProjection=false;
                while((int)session.State.Age==age && session.side.transform.position.x<age*36+30 && frames++<400)
                {
                    session.side.Tick(1,false,0.04f);
                    float x=session.side.transform.position.x-age*36;
                    if(x>10.5f && x<12.5f)
                    {
                        walkedOnProjection=true;
                        Assert.IsTrue(session.side.Grounded,"The projection must support non-jumping ages across the gap.");
                        Assert.Less(Mathf.Abs(session.side.transform.position.y),0.12f);
                    }
                    yield return null;
                }
                Assert.IsTrue(walkedOnProjection,"Route never traversed the projected bridge at age "+age);
                Assert.Less(frames,400,"Route blocked at age "+age+" / "+session.side.transform.position);
                if(age<3) { yield return null; yield return null; Assert.AreEqual((LifeAge)(age+1),session.State.Age); }
            }
            Assert.AreEqual(3,session.State.GrowthNodes.Count); Assert.AreEqual(4,session.State.CompletedPuzzles.Count);
        }
        [UnityTest] public IEnumerator TestSceneHasLargerRoomAndGroundedWideMirror()
        {
            Assert.AreEqual("TestScene",SceneManager.GetActiveScene().name);
            Assert.AreEqual(new Vector3(24,0.5f,21),GameObject.Find("_Room3D/Floor").transform.localScale);
            var root=GameObject.Find("_Room3D/FloorMirror");
            Assert.IsNotNull(root);
            int labels=1<<LayerMask.NameToLayer("MirrorWorldText");
            Assert.AreEqual(0,session.roomCamera.cullingMask & labels);
            Assert.AreNotEqual(0,session.mirrorCamera.cullingMask & labels);
            Assert.AreNotEqual(0,session.sideCamera.cullingMask & labels);
            Assert.AreEqual(0,root.transform.Find("Foot_Left").GetComponent<Collider>().bounds.min.y,0.001f);
            Assert.AreEqual(0,root.transform.Find("Foot_Right").GetComponent<Collider>().bounds.min.y,0.001f);
            var mirror=session.transition.mirrorSurface;
            Assert.Greater(mirror.lossyScale.x,4.8f);
#if UNITY_EDITOR
            var mirrorPrefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_MirrorOfLife/Prefabs/Interactables/PF_FloorMirror.prefab");
            Assert.IsNotNull(mirrorPrefab,"The reusable floor mirror prefab must exist.");
            Assert.IsTrue(UnityEditor.EditorUtility.IsPersistent(mirrorPrefab));
#endif
            Assert.Less(mirror.GetComponent<Collider>().bounds.min.y,0.2f);
            var rt=session.mirrorCamera.targetTexture;
            Assert.AreEqual(session.sideCamera.aspect,session.mirrorCamera.aspect,0.001f);
            Assert.Less(Vector3.Distance(session.mirrorCamera.transform.position,session.sideCamera.transform.position),0.001f);
            yield return null;
        }
        [UnityTest] public IEnumerator CrossingAlignsViewBlocksReentryAndMovesRoomActorToExitView()
        {
            session.room.enabled=false;
            var controller=session.room.GetComponent<CharacterController>();
            controller.enabled=false; session.room.transform.position=new Vector3(1.1f,0.05f,5.7f); controller.enabled=true;
            session.room.AlignView(Quaternion.Euler(0,-20,0));
            session.room.view.localRotation=Quaternion.Euler(20,0,4);
            // This fixture edits the logical eye target outside the normal render update.
            if(session.presentation.cameraRig!=null) session.presentation.cameraRig.SyncRoomView(true);
            Vector3 eye=session.roomCamera.transform.position, body=session.room.transform.position;
            Quaternion before=session.roomCamera.transform.rotation;
            Vector3 actor=session.side.transform.position;
            float clock=Object.FindFirstObjectByType<SideClock>().Elapsed;
            session.EnterSide();
            Assert.IsTrue(session.IsTransitioning); Assert.IsFalse(session.SideInputActive);
            Assert.IsFalse(session.roomCamera.enabled); Assert.IsTrue(session.transition.transitCamera.enabled);
            Assert.AreEqual(session.roomCamera.cullingMask,session.transition.transitCamera.cullingMask);
            Assert.Less(Quaternion.Angle(before,session.transition.transitCamera.transform.rotation),0.1f);
            session.EnterRoom(); session.EnterSide();
            yield return new WaitForSeconds(session.tuning.mirrorAlignSeconds+0.035f);
            Assert.IsTrue(session.IsTransitioning);
            var cam=session.transition.transitCamera.transform;
            Assert.Greater(Vector3.Dot(cam.forward,session.transition.mirrorSurface.forward),0.999f);
            Assert.Greater(Vector3.Dot(cam.up,Vector3.up),0.999f);
            Assert.Greater(Vector3.Distance(cam.position,eye),0.3f);
            Assert.Less(Vector3.Distance(session.side.transform.position,actor),0.001f);
            Assert.AreEqual(clock,Object.FindFirstObjectByType<SideClock>().Elapsed,0.001f);
            yield return WaitForCrossing();
            Assert.AreEqual(WorldMode.Side,session.State.Mode);
            Assert.IsTrue(session.sideCamera.enabled); Assert.IsFalse(session.transition.transitCamera.enabled);
            session.EnterRoom(); Assert.IsTrue(session.IsTransitioning);
            Vector3 exitEye=cam.position; Quaternion exitRotation=cam.rotation;
            Assert.Less(Vector3.Distance(session.room.transform.position,body),0.001f,"Do not move the actor before exit commits.");
            yield return WaitForCrossing();
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.Greater(Vector3.Distance(session.room.transform.position,body),0.5f);
            Assert.Less(Vector3.Distance(session.roomCamera.transform.position,exitEye),0.001f);
            Assert.Less(Vector3.Distance(cam.position,session.roomCamera.transform.position),0.001f);
            Assert.Less(Quaternion.Angle(exitRotation,session.roomCamera.transform.rotation),0.01f);
            Assert.AreEqual(0,session.roomCamera.transform.forward.y,0.0001f);
            session.room.enabled=true; yield return null; yield return null; yield return null;
            Assert.IsTrue(controller.isGrounded,"Controller must be resting at ground contact after handoff.");
            Assert.Less(Vector3.Distance(exitEye,session.roomCamera.transform.position),0.02f,"No suspended-body drop after handoff.");
            Assert.Less(Quaternion.Angle(exitRotation,session.roomCamera.transform.rotation),0.1f);
            Assert.IsFalse(session.transition.SheetVisible); Assert.IsFalse(session.transition.transitCamera.enabled);
            Assert.AreEqual(1,System.Array.FindAll(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None),a=>a.enabled).Length);
            virtualKeyboard=InputSystem.AddDevice<Keyboard>();
            Vector3 start=session.room.transform.position, forward=session.room.transform.forward;
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState(Key.W));
            yield return null; yield return null; yield return null;
            Assert.Greater(Vector3.Dot(session.room.transform.position-start,forward),0.01f,"Movement must start from the exit viewpoint.");
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState());
        }
        [UnityTest] public IEnumerator RealMirrorEAndTabAnimateBothDirections()
        {
            virtualKeyboard=InputSystem.AddDevice<Keyboard>();
            var controller=session.room.GetComponent<CharacterController>();
            controller.enabled=false;
            session.room.transform.position=session.transition.mirrorSurface.position+new Vector3(0,-1.95f,-2.2f);
            controller.enabled=true; session.room.AlignView(Quaternion.identity);
            yield return null; yield return null;
            StringAssert.Contains("Enter the mirror",session.room.GetComponent<RoomInteractor>().Prompt);
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState(Key.E)); yield return null; yield return null;
            Assert.IsTrue(session.IsTransitioning); Assert.AreEqual(WorldMode.Room,session.State.Mode);
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState()); yield return WaitForCrossing();
            Assert.AreEqual(WorldMode.Side,session.State.Mode);
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState(Key.Tab)); yield return null; yield return null;
            Assert.IsTrue(session.IsTransitioning);
            InputSystem.QueueStateEvent(virtualKeyboard,new KeyboardState()); yield return WaitForCrossing();
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.IsTrue(session.roomCamera.enabled);
        }

        private IEnumerator WaitForSheet(float minimumProgress)
        {
            float deadline=Time.realtimeSinceStartup+5f;
            while((!session.transition.SheetVisible || session.transition.Progress<minimumProgress) && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsTrue(session.transition.SheetVisible,"Live mirror sheet did not appear.");
        }
        private void AssertSheetProportions()
        {
            var transition=session.transition; Rect uv=transition.sheet.uvRect, rect=transition.SheetViewport;
            float frameAspect=session.sideCamera.aspect*rect.width/rect.height;
            float contentAspect=session.mirrorCamera.aspect*uv.width/uv.height;
            Assert.AreEqual(frameAspect,contentAspect,0.002f,"Live image must crop instead of stretching.");
            Assert.AreEqual(0.5f,uv.center.x,0.001f); Assert.AreEqual(0.5f,uv.center.y,0.001f);
            Assert.AreSame(session.mirrorCamera.targetTexture,transition.sheet.texture);
            Assert.AreEqual(1,transition.sheet.color.a,0.001f);
        }
        [UnityTest] public IEnumerator LiveImageUnfoldsFromMirrorIntoMatchingPlayableComposition()
        {
            session.EnterSide(); yield return WaitForSheet(0.28f);
            var t=session.transition; Rect mirrorRect=t.ProjectMirror();
            Assert.Less(Vector2.Distance(mirrorRect.center,t.SheetViewport.center),0.015f);
            Assert.Less(Vector2.Distance(mirrorRect.size,t.SheetViewport.size),0.025f);
            AssertSheetProportions();
            yield return WaitForSheet(0.55f);
            Assert.Greater(t.SheetViewport.width,mirrorRect.width);
            Assert.Less(t.SheetViewport.width,1);
            AssertSheetProportions();
            Vector3 point=session.side.transform.position+Vector3.up*0.8f;
            var feed=session.mirrorCamera.WorldToViewportPoint(point);
            var playable=session.sideCamera.WorldToViewportPoint(point);
            Assert.Less(Vector3.Distance(feed,playable),0.001f);
            yield return WaitForSheet(0.91f);
            Assert.AreEqual(new Rect(0,0,1,1),t.SheetViewport);
            Assert.AreEqual(new Rect(0,0,1,1),t.sheet.uvRect);
            Assert.IsTrue(t.transitCamera.orthographic);
            Assert.AreEqual(session.sideCamera.orthographicSize,t.transitCamera.orthographicSize,0.001f);
            AssertSheetProportions();
            yield return WaitForCrossing();
            Assert.IsFalse(t.SheetVisible); Assert.IsTrue(session.sideCamera.enabled);
            Assert.AreEqual(WorldMode.Side,session.State.Mode);
        }
        [UnityTest] public IEnumerator ReturningImageContractsWhileAirborneVelocityAndClockStayFrozen()
        {
            GrowTo(LifeAge.Student); session.EnterSide(); yield return WaitForCrossing();
            yield return new WaitForSeconds(0.15f);
            Assert.IsTrue(session.side.TryJump()); yield return new WaitForSeconds(0.12f);
            Vector3 position=session.side.transform.position;
            float velocity=session.side.VerticalSpeed,peak=session.side.Air.PeakFeetY;
            int jumps=session.side.Air.JumpsUsed;
            var clock=Object.FindFirstObjectByType<SideClock>(); float elapsed=clock.Elapsed;
            session.EnterRoom();
            Assert.IsTrue(session.transition.SheetVisible);
            Assert.AreEqual(new Rect(0,0,1,1),session.transition.SheetViewport);
            yield return WaitForSheet(0.4f);
            Assert.Less(session.transition.SheetViewport.width,1);
            AssertSheetProportions();
            Assert.Less(Vector3.Distance(position,session.side.transform.position),0.001f);
            Assert.AreEqual(velocity,session.side.VerticalSpeed,0.001f);
            Assert.AreEqual(peak,session.side.Air.PeakFeetY,0.001f);
            Assert.AreEqual(jumps,session.side.Air.JumpsUsed); Assert.AreEqual(elapsed,clock.Elapsed,0.001f);
            yield return WaitForCrossing();
            Assert.IsFalse(session.transition.SheetVisible);
            Assert.IsTrue(session.roomCamera.enabled);
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.AreEqual(velocity,session.side.VerticalSpeed,0.001f);
            Assert.Less(Vector3.Distance(position,session.side.transform.position),0.001f);
            Assert.AreEqual(peak,session.side.Air.PeakFeetY,0.001f);
            Assert.AreEqual(jumps,session.side.Air.JumpsUsed); Assert.AreEqual(elapsed,clock.Elapsed,0.001f);
        }
        [UnityTest] public IEnumerator InterruptedUnfoldClearsSheetAndRestoresTheSourceView()
        {
            session.EnterSide(); Assert.IsTrue(session.IsTransitioning,session.Message); yield return WaitForSheet(0.5f);
            Assert.IsTrue(session.transition.SheetVisible);
            session.transition.enabled=false; yield return null;
            Assert.IsFalse(session.IsTransitioning); Assert.IsFalse(session.transition.SheetVisible);
            Assert.IsFalse(session.transition.transitCamera.enabled);
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.IsTrue(session.roomCamera.enabled); Assert.IsFalse(session.sideCamera.enabled);
            Assert.AreEqual(1,System.Array.FindAll(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None),a=>a.enabled).Length);
        }

        [UnityTest] public IEnumerator CancellingExitLeavesRoomActorAtItsUncommittedPosition()
        {
            session.EnterSide(); yield return WaitForCrossing();
            Vector3 roomPosition=session.room.transform.position;
            session.EnterRoom(); yield return WaitForSheet(0.4f);
            Assert.Less(Vector3.Distance(roomPosition,session.room.transform.position),0.001f);
            session.transition.enabled=false; yield return null;
            Assert.AreEqual(WorldMode.Side,session.State.Mode); Assert.IsFalse(session.IsTransitioning);
            Assert.Less(Vector3.Distance(roomPosition,session.room.transform.position),0.001f);
            Assert.IsFalse(session.transition.SheetVisible); Assert.IsFalse(session.roomCamera.enabled);
            Assert.IsTrue(session.sideCamera.enabled);
            Assert.AreEqual(1,System.Array.FindAll(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None),a=>a.enabled).Length);
        }
        [UnityTest] public IEnumerator EyePoseHandoffSupportsOffsetCameraMountAndPreservesControllerState()
        {
            session.room.enabled=false;
            var controller=session.room.GetComponent<CharacterController>();
            session.room.view.localPosition=new Vector3(0.22f,1.8f,0.15f);
            Vector3 eye=new Vector3(2,1.805f,4.6f); Quaternion orientation=Quaternion.Euler(0,45,0);
            controller.enabled=false;
            session.room.AdoptViewPose(eye,orientation);
            Assert.IsFalse(controller.enabled);
            Assert.Less(Vector3.Distance(eye,session.room.view.position),0.001f);
            Assert.Less(Quaternion.Angle(orientation,session.room.view.rotation),0.001f);
            controller.enabled=true;
            session.room.AdoptViewPose(eye,orientation);
            Assert.IsTrue(controller.enabled);
            Assert.Less(Vector3.Distance(eye,session.room.view.position),0.001f);
            yield return null;
        }

        [UnityTest] public IEnumerator ExitGroundProbeIgnoresTheActorAlreadyStandingAtTheLanding()
        {
            session.room.enabled=false;
            var mirror=session.transition.mirrorSurface;
            Quaternion facing=Quaternion.LookRotation(mirror.forward,Vector3.up);
            Vector3 eye=session.room.GroundedEyePosition(mirror.position-mirror.forward*session.tuning.mirrorStandOff,facing);
            session.room.AdoptViewPose(eye,facing);
            Vector3 body=session.room.transform.position;
            session.EnterSide(); yield return WaitForCrossing();
            session.EnterRoom(); yield return WaitForCrossing();
            Assert.Less(Vector3.Distance(eye,session.room.view.position),0.005f);
            Assert.Less(Vector3.Distance(body,session.room.transform.position),0.005f);
            yield return null; yield return null;
            Assert.AreEqual(0,System.Array.FindAll(Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None),c=>c.name=="ExitGroundProbe_Runtime").Length);
        }

        [UnityTest] public IEnumerator OrthographicProjectionKeepsScaleAcrossDepthAndClipsToMirror()
        {
            var prop=ArrangeHeldSourceAtMirror(1);
            Rect close=HullBounds(session.projection.CandidateHull);
            prop.transform.position-=session.projection.mirrorSurface.forward*2;
            Assert.IsTrue(session.projection.UpdatePreview());
            AssertRect(close,HullBounds(session.projection.CandidateHull));
            var mirror=session.projection.mirrorSurface;
            prop.transform.position=mirror.position+mirror.right*mirror.lossyScale.x*0.49f-mirror.forward;
            Assert.IsTrue(session.projection.UpdatePreview());
            Rect uv=MirrorTransition.FitView(mirror.lossyScale.x/mirror.lossyScale.y,session.sideCamera.aspect);
            bool reachesEdge=false;
            foreach(var p in session.projection.CandidateHull)
            {
                Vector3 view=session.sideCamera.WorldToViewportPoint(new Vector3(p.x,p.y,40));
                Assert.GreaterOrEqual(view.x,uv.xMin-0.002f); Assert.LessOrEqual(view.x,uv.xMax+0.002f);
                Assert.GreaterOrEqual(view.y,uv.yMin-0.002f); Assert.LessOrEqual(view.y,uv.yMax+0.002f);
                if(Mathf.Abs(view.x-uv.xMax)<0.003f) reachesEdge=true;
            }
            Assert.IsTrue(reachesEdge,"The orthographic hull must be clipped at the mirror boundary.");
            yield return null;
        }
        [UnityTest] public IEnumerator ProjectionKeepsTheActualRotatedSilhouetteAndMatchingCollision()
        {
            var prop=ArrangeHeldSourceAtMirror();
            prop.transform.rotation=session.projection.mirrorSurface.rotation*Quaternion.Euler(0,0,30);
            Assert.IsTrue(session.projection.UpdatePreview());
            var hull=(Vector2[])session.projection.CandidateHull.Clone();
            bool diagonal=false;
            for(int i=0;i<hull.Length;i++)
            {
                Vector2 edge=hull[(i+1)%hull.Length]-hull[i];
                if(Mathf.Abs(edge.x)>0.02f && Mathf.Abs(edge.y)>0.02f) diagonal=true;
            }
            Assert.IsTrue(diagonal,"Projected geometry must preserve the mesh silhouette rather than replacing it with an AABB.");
            Assert.IsTrue(session.projection.PrepareEntry(),session.Message); session.projection.CommitEntry();
            AssertProjectionRenderAndCollision(session.projection.platforms[0],hull);
            yield return null;
        }
        [UnityTest] public IEnumerator EntryFreezesPreviewDuringAlignmentAndCommitsCollisionOnlyAtCompletion()
        {
            var prop=ArrangeHeldSourceAtMirror(); ConfigureBridge(0);
            Rect old=PlatformRect(session.projection.platforms[0]);
            session.EnterSide(); Assert.IsTrue(session.IsTransitioning,session.Message); Assert.IsTrue(session.projection.IsPending,session.Message);
            var frozen=(Vector2[])session.projection.CandidateHull.Clone();
            prop.transform.position+=Vector3.right*0.5f;
            yield return WaitForSheet(0.55f);
            AssertRect(HullBounds(frozen),HullBounds(session.projection.CandidateHull));
            AssertRect(old,PlatformRect(session.projection.platforms[0]));
            yield return WaitForCrossing();
            Assert.IsFalse(session.projection.IsPending);
            AssertProjectionRenderAndCollision(session.projection.platforms[0],frozen);
        }
        [UnityTest] public IEnumerator CancellingEntryKeepsCommittedPlatformAndSuspendedObject()
        {
            var prop=ArrangeHeldSourceAtMirror(); ConfigureBridge(0);
            Rect old=PlatformRect(session.projection.platforms[0]);
            session.EnterSide(); Assert.IsTrue(session.IsTransitioning,session.Message); yield return WaitForSheet(0.5f);
            session.transition.enabled=false; yield return null;
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.IsFalse(session.projection.IsPending); Assert.IsFalse(session.IsTransitioning);
            Assert.IsFalse(Interactor.IsHolding); Assert.IsTrue(prop.GetComponent<CarryableBlock>().IsSuspended);
            AssertRect(old,PlatformRect(session.projection.platforms[0]));
        }
        [UnityTest] public IEnumerator OverlappingProjectionRejectsEntryAndKeepsExistingPlatform()
        {
            ArrangeHeldSourceAtMirror(); ConfigureBridge(0);
            Rect old=PlatformRect(session.projection.platforms[0]);
            Rect candidate=HullBounds(session.projection.CandidateHull);
            session.side.Teleport(new Vector3(candidate.center.x,candidate.yMin+0.02f,40));
            Assert.IsFalse(session.projection.PrepareEntry());
            Assert.IsFalse(session.projection.IsPending);
            AssertRect(old,PlatformRect(session.projection.platforms[0]));
            session.EnterSide();
            Assert.AreEqual(WorldMode.Room,session.State.Mode); Assert.IsFalse(session.IsTransitioning);
            yield return null;
        }
        [UnityTest] public IEnumerator MirrorFeedMatchesTheSameFrameAndProjectionHasNoShadowOrTransitionFrame()
        {
            ArrangeHeldSourceAtMirror();
            session.presentation.enabled=true; Interactor.enabled=true;
            var renderers=GameObject.Find("_MirrorWorld").GetComponentsInChildren<Renderer>(true);
            foreach(var renderer in renderers)
            {
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off,renderer.shadowCastingMode,renderer.name);
                Assert.IsFalse(renderer.receiveShadows,renderer.name);
            }
            foreach(var platform in session.projection.platforms)
            foreach(var renderer in platform.GetComponentsInChildren<Renderer>(true))
            {
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off,renderer.shadowCastingMode,renderer.name);
                Assert.IsFalse(renderer.receiveShadows,renderer.name);
            }
            foreach(var renderer in session.projection.preview.GetComponentsInChildren<Renderer>(true))
            {
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off,renderer.shadowCastingMode,renderer.name);
                Assert.IsFalse(renderer.receiveShadows,renderer.name);
            }
            Assert.IsFalse(System.Array.Exists(session.transition.GetComponentsInChildren<RectTransform>(true),
                t=>t.name.StartsWith("Edge_") && t.gameObject.activeInHierarchy),"The cyan transition UI frame must remain inactive.");
            var observer=session.gameObject.AddComponent<ProjectionCameraFrameProbe>(); observer.session=session;
            for(int i=0;i<3;i++)
            {
                session.side.Teleport(new Vector3(4+i*2,0.06f,40)); yield return null;
            }
            Assert.GreaterOrEqual(observer.samples,3);
            Assert.Less(observer.maxViewportError,0.001f);
            Assert.Less(observer.maxPositionError,0.001f);
            Assert.GreaterOrEqual(observer.projectionSamples,3); Assert.Less(observer.maxProjectionError,0.002f);
        }
    }
    [DefaultExecutionOrder(30000)]
    public sealed class ProjectionCameraFrameProbe : MonoBehaviour
    {
        public GameSession session;
        public int samples,projectionSamples;
        public float maxViewportError,maxPositionError,maxProjectionError;
        private void LateUpdate()
        {
            if(session==null) return;
            Vector3 point=session.side.transform.position+Vector3.up*0.8f;
            maxViewportError=Mathf.Max(maxViewportError,Vector3.Distance(session.mirrorCamera.WorldToViewportPoint(point),session.sideCamera.WorldToViewportPoint(point)));
            maxPositionError=Mathf.Max(maxPositionError,Vector3.Distance(session.mirrorCamera.transform.position,session.sideCamera.transform.position));
            samples++;
            var projection=session.projection;
            if(projection==null || !projection.IsCandidateVisible) return;
            Vector2 min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            Vector2 max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            foreach(var filter in projection.source.GetComponentsInChildren<MeshFilter>())
            foreach(var vertex in filter.sharedMesh.vertices)
            {
                Vector3 local=projection.mirrorSurface.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                min=Vector2.Min(min,new Vector2(local.x,local.y)); max=Vector2.Max(max,new Vector2(local.x,local.y));
            }
            min=Vector2.Max(min,Vector2.one*-0.5f); max=Vector2.Min(max,Vector2.one*0.5f);
            var scale=projection.mirrorSurface.lossyScale;
            Rect crop=MirrorTransition.FitView(scale.x/scale.y,session.sideCamera.aspect);
            Vector2 expectedMin=crop.position+Vector2.Scale(min+Vector2.one*0.5f,crop.size);
            Vector2 expectedMax=crop.position+Vector2.Scale(max+Vector2.one*0.5f,crop.size);
            Vector2 actualMin=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            Vector2 actualMax=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            foreach(var p in projection.CandidateHull)
            {
                Vector3 v=session.sideCamera.WorldToViewportPoint(new Vector3(p.x,p.y,session.side.transform.position.z));
                actualMin=Vector2.Min(actualMin,new Vector2(v.x,v.y)); actualMax=Vector2.Max(actualMax,new Vector2(v.x,v.y));
            }
            maxProjectionError=Mathf.Max(maxProjectionError,Mathf.Max(Vector2.Distance(actualMin,expectedMin),Vector2.Distance(actualMax,expectedMax)));
            projectionSamples++;
        }
    }

}
