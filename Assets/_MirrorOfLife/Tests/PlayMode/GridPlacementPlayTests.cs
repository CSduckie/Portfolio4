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
    public sealed class GridPlacementPlayTests
    {
        private const float PlaneZ=70f;
        private GameSession session;
        private RoomInteractor user;
        private MirrorGridPlacement grid;
        private CarryableBlock square,triangle;
        private GameObject fixture;
        private GameTuning originalTuning,testTuning;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] requestedKeys=new Key[0];
        private bool requestedClick;
        private Vector2 requestedLook;
        private int inputFrames;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");yield return null;yield return null;
            session=Object.FindFirstObjectByType<GameSession>();Assert.IsNotNull(session);
            user=session.checkpoints.interactor;grid=user.gridPlacement;
            Assert.IsNotNull(grid,"Level1TestScene must wire the reusable mirror grid.");
            Assert.IsTrue(grid.isActiveAndEnabled);Assert.AreSame(session,grid.session);Assert.AreSame(user,grid.interactor);
            // Entry animation is exercised in PlacementTransitionPlayTests; this fixture isolates grid geometry.
            grid.animatePlacementEntry=false;
            // Freeze confirmed platforms only in this geometry/input fixture; ProjectedGravityPlayTests exercises production gravity.
            session.projection.confirmedPlatformsUseGravity=false;
            session.room.enabled=false;session.side.enabled=false;session.presentation.enabled=false;
            originalTuning=session.tuning;testTuning=Object.Instantiate(originalTuning);session.tuning=testTuning;
            testTuning.mirrorAlignSeconds=.08f;testTuning.mirrorTravelSeconds=.18f;testTuning.mirrorRevealSeconds=.06f;
            square=session.projection.blocks.First(b=>b.GetComponent<BoxCollider>()!=null);
            triangle=session.projection.blocks.First(b=>b.GetComponent<MeshCollider>()!=null);
            foreach(var block in session.projection.blocks) if(block!=square && block!=triangle) block.gameObject.SetActive(false);
            session.projection.blocks=new[]{square,triangle};session.projection.source=square.GetComponent<LabInteractable>();
            fixture=new GameObject("GridPlacement_TestFixture");
            Box("IsolatedFloor",new Vector3(0,-.5f,PlaneZ),new Vector3(24,1,5));
            session.side.Teleport(new Vector3(-3,.06f,PlaneZ));
            session.sideCamera.transform.SetPositionAndRotation(new Vector3(0,1.85f,PlaneZ-20),Quaternion.identity);
            FaceMirror();session.presentation.SyncMirrorView();Physics.SyncTransforms();
            grid.repeatDelay=2f; // A short press must exercise one edge, independently of editor frame rate.
            keyboard=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();
            requestedKeys=new Key[0];requestedClick=false;requestedLook=Vector2.zero;inputFrames=0;
            InputSystem.onBeforeUpdate+=PushInput;InputSystem.onAfterUpdate+=SelectDevices;yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate-=PushInput;InputSystem.onAfterUpdate-=SelectDevices;
            if(keyboard!=null) InputSystem.RemoveDevice(keyboard);if(mouse!=null) InputSystem.RemoveDevice(mouse);
            if(user!=null) user.CancelPlacement();
            if(session!=null)
            {
                if(session.IsTransitioning) session.transition.enabled=false;
                session.tuning=originalTuning;
            }
            if(testTuning!=null) Object.Destroy(testTuning);
            if(fixture!=null) Object.Destroy(fixture);yield return null;
        }
        private void PushInput()
        {
            if(InputState.currentUpdateType!=InputUpdateType.Dynamic) return;
            if(keyboard!=null) InputSystem.QueueStateEvent(keyboard,new KeyboardState(requestedKeys));
            if(mouse!=null)
            {
                var state=new MouseState { delta=requestedLook };
                if(requestedClick) state=state.WithButton(MouseButton.Left);
                InputSystem.QueueStateEvent(mouse,state);
            }
        }
        private void SelectDevices()
        {
            if(InputState.currentUpdateType!=InputUpdateType.Dynamic) return;
            if(keyboard!=null) keyboard.MakeCurrent();if(mouse!=null) mouse.MakeCurrent();inputFrames++;
        }
        private IEnumerator InputFrames(int count)
        {
            int target=inputFrames+count;float deadline=Time.realtimeSinceStartup+5f;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target,"Real player input updates must advance.");
        }
        private IEnumerator Press(Key key)
        {
            requestedKeys=new[]{key};yield return InputFrames(2);
            requestedKeys=new Key[0];yield return InputFrames(2);
        }
        private IEnumerator Click()
        {
            requestedClick=true;yield return InputFrames(2);
            requestedClick=false;yield return InputFrames(2);
        }
        private void FaceMirror()
        {
            var surface=session.projection.mirrorSurface;
            session.room.AdoptViewPose(surface.position-surface.forward*3,Quaternion.LookRotation(surface.forward,Vector3.up));
        }
        private GameObject Box(string name,Vector3 center,Vector3 size)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(fixture.transform);
            go.transform.position=center;go.transform.localScale=size;
            go.GetComponent<Collider>().sharedMaterial=session.side.GetComponent<CharacterController>().sharedMaterial;return go;
        }
        private void Begin(CarryableBlock block)
        {
            FaceMirror();
            Assert.IsTrue(user.PickUp(block.GetComponent<LabInteractable>()));
            session.projection.UpdatePreview();
            Assert.AreEqual(0,session.projection.GetCandidateHull(block.blockId).Length,"Ordinary carrying must hide this block while keeping other suspended projections.");
            Assert.IsNull(session.projection.GetPreview(block.blockId));
            Assert.IsTrue(user.BeginPlacement());Assert.IsTrue(grid.IsActive);Assert.IsTrue(user.IsPlacing);
        }
        private void MoveTo(Vector2Int target)
        {
            int guard=0;
            while(grid.Cell!=target && guard++<100)
            {
                Vector2Int direction=grid.Cell.x!=target.x ? new Vector2Int(target.x>grid.Cell.x?1:-1,0) :
                    new Vector2Int(0,target.y>grid.Cell.y?1:-1);
                Assert.IsTrue(grid.TryMove(direction),"Requested fixture cell must fit the visible board. Current="+grid.Cell+" target="+target+" rect="+grid.WorldRect);
            }
            Assert.AreEqual(target,grid.Cell);Physics.SyncTransforms();
        }
        private static Rect HullBounds(Vector2[] hull)
        {
            Assert.GreaterOrEqual(hull.Length,3);Vector2 min=hull[0],max=hull[0];
            foreach(var p in hull) {min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        private Rect AssertUnitHull(CarryableBlock block)
        {
            Assert.IsTrue(session.projection.UpdatePreview());Rect bounds=HullBounds(session.projection.GetCandidateHull(block.blockId));
            Assert.AreEqual(1,bounds.width,.003f,"A small room piece must produce a 1m platform.");
            Assert.AreEqual(1,bounds.height,.003f);
            Assert.Less(Vector2.Distance(grid.CellCenter(grid.Cell),bounds.center),.003f,"The silhouette must occupy the selected cell.");
            return bounds;
        }
        private IEnumerator WaitForCrossing()
        {
            float deadline=Time.realtimeSinceStartup+10f;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);
        }
        [UnityTest] public IEnumerator LeftClickOpensTheFullOrthographicBoardAndLocksRoomMotionAndLook()
        {
            FaceMirror();Assert.IsTrue(user.PickUp(square.GetComponent<LabInteractable>()));
            session.room.enabled=true;
            yield return Click();Assert.IsTrue(grid.IsActive);Assert.IsTrue(user.IsPlacing);
            Assert.IsTrue(session.sideCamera.enabled);Assert.IsFalse(session.roomCamera.enabled);
            Assert.IsTrue(session.sideCamera.orthographic);Assert.IsNull(session.sideCamera.targetTexture);
            Assert.AreEqual(new Rect(0,0,1,1),session.sideCamera.rect);
            Assert.IsTrue(session.sideCamera.GetComponent<AudioListener>().enabled);
            Assert.IsFalse(session.roomCamera.GetComponent<AudioListener>().enabled);
            Assert.AreEqual(WorldMode.Room,session.State.Mode,"The board is a room-placement mode, not a mirror crossing.");
            Vector3 body=session.room.transform.position,eye=session.room.view.position,camera=session.sideCamera.transform.position;
            Quaternion look=session.room.view.rotation;
            requestedLook=new Vector2(25,15);yield return Press(Key.W);requestedLook=Vector2.zero;
            Assert.Less(Vector3.Distance(body,session.room.transform.position),.001f,"W must move the piece rather than the room controller.");
            Assert.Less(Vector3.Distance(eye,session.room.view.position),.001f);
            Assert.Less(Quaternion.Angle(look,session.room.view.rotation),.001f,"Mouse input must not turn the room view during placement.");
            Assert.Less(Vector3.Distance(camera,session.sideCamera.transform.position),.001f,"The board composition must remain fixed.");
        }
        [UnityTest] public IEnumerator RealWasdMovesExactlyOneMetrePerPressAndCannotCrossTheVisibleBoard()
        {
            Begin(square);MoveTo(new Vector2Int(0,1));Vector2Int start=grid.Cell;Rect first=AssertUnitHull(square);
            yield return Press(Key.D);Assert.AreEqual(start+Vector2Int.right,grid.Cell);
            Rect right=AssertUnitHull(square);Assert.AreEqual(1,right.center.x-first.center.x,.003f);Assert.AreEqual(first.center.y,right.center.y,.003f);
            yield return Press(Key.W);Assert.AreEqual(start+Vector2Int.right+Vector2Int.up,grid.Cell);
            Rect up=AssertUnitHull(square);Assert.AreEqual(1,up.center.y-right.center.y,.003f);
            yield return Press(Key.A);yield return Press(Key.S);Assert.AreEqual(start,grid.Cell);
            for(int i=0;i<30 && grid.TryMove(Vector2Int.left);i++) {}
            Vector2Int edge=grid.Cell;yield return Press(Key.A);Assert.AreEqual(edge,grid.Cell);
            Rect atEdge=AssertUnitHull(square);
            Assert.GreaterOrEqual(atEdge.xMin,grid.WorldRect.xMin-.003f);Assert.LessOrEqual(atEdge.xMax,grid.WorldRect.xMax+.003f);
            Assert.GreaterOrEqual(atEdge.yMin,grid.WorldRect.yMin-.003f);Assert.LessOrEqual(atEdge.yMax,grid.WorldRect.yMax+.003f);
        }
        [UnityTest] public IEnumerator RealQzRotatesTheTriangleByQuarterTurnsWithoutChangingItsUnitFootprint()
        {
            Begin(triangle);MoveTo(new Vector2Int(0,1));AssertUnitHull(triangle);
            var hull=session.projection.GetCandidateHull(triangle.blockId);Assert.AreEqual(3,hull.Length);
            float twiceArea=0;for(int i=0;i<hull.Length;i++) twiceArea+=hull[i].x*hull[(i+1)%hull.Length].y-hull[(i+1)%hull.Length].x*hull[i].y;
            Assert.AreEqual(.5f,Mathf.Abs(twiceArea)*.5f,.003f,"The triangle must keep its empty half-cell.");
            Quaternion before=triangle.transform.rotation;Vector2Int cell=grid.Cell;
            yield return Press(Key.Q);Assert.AreEqual(90,Quaternion.Angle(before,triangle.transform.rotation),.01f);
            Assert.AreEqual(cell,grid.Cell);AssertUnitHull(triangle);
            yield return Press(Key.Z);Assert.Less(Quaternion.Angle(before,triangle.transform.rotation),.01f);
            Assert.AreEqual(cell,grid.Cell);AssertUnitHull(triangle);
        }
        [UnityTest] public IEnumerator TerrainOrJayOverlapPreventsConfirmationAndNeverPublishesCollision()
        {
            Begin(square);MoveTo(new Vector2Int(0,1));Rect hull=AssertUnitHull(square);Assert.IsTrue(grid.CanConfirm());
            var obstacle=Box("ProjectedTerrainObstacle",new Vector3(hull.center.x,hull.center.y,PlaneZ),new Vector3(.5f,.5f,1));
            Physics.SyncTransforms();Assert.IsFalse(grid.CanConfirm());Assert.IsFalse(user.ConfirmPlacement());
            Assert.IsTrue(user.IsPlacing);Assert.IsTrue(grid.IsActive);Assert.IsFalse(square.IsSuspended);
            var preview=session.projection.GetPreview(square.blockId);Assert.IsNotNull(preview);Assert.IsFalse(preview.solid.enabled);
            Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length);
            obstacle.SetActive(false);Physics.SyncTransforms();Assert.IsTrue(grid.CanConfirm());
            var actor=session.side.GetComponent<CharacterController>();
            session.side.Teleport(new Vector3(hull.center.x,hull.center.y-actor.center.y,PlaneZ));
            Assert.IsFalse(grid.CanConfirm());yield return Click();
            Assert.IsTrue(grid.IsActive);Assert.IsTrue(user.IsHolding);Assert.IsFalse(square.IsSuspended);
            Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length);
            session.side.Teleport(new Vector3(-3,.06f,PlaneZ));Assert.IsTrue(grid.CanConfirm());
        }

        [UnityTest] public IEnumerator CheckpointDecorationsNeverBlockPlacementWhileGrowthMarkersAndTerrainStillDo()
        {
            Begin(square);MoveTo(new Vector2Int(0,0));Rect hull=AssertUnitHull(square);Assert.IsTrue(grid.CanConfirm());
            var legacy=new GameObject("PlacementCheckpoint_Legacy");legacy.transform.SetParent(fixture.transform);
            legacy.transform.position=new Vector3(hull.center.x,.06f,PlaneZ);
            var marker=legacy.AddComponent<ProgressMarker>();marker.session=session;marker.age=LifeAge.Child;
            marker.kind=MarkerKind.Checkpoint;marker.puzzleId="level1_blocks";
            var safe=new GameObject("SafePosition").transform;safe.SetParent(legacy.transform,false);marker.checkpoint=safe;
            var strip=Box("LegacyCheckpointStrip",new Vector3(hull.center.x,.04f,PlaneZ),new Vector3(.25f,.04f,2f));
            strip.transform.SetParent(legacy.transform,true);
            var stripCollider=strip.GetComponent<Collider>();Assert.IsTrue(stripCollider.enabled);Assert.IsFalse(stripCollider.isTrigger);
            Physics.SyncTransforms();Assert.IsTrue(grid.CanConfirm(),
                "The old 4cm checkpoint decoration must be ignored even if it still has a solid collider.");
            foreach(var kind in new[]{MarkerKind.CompletePuzzle,MarkerKind.Grow,MarkerKind.Finish})
            {
                marker.kind=kind;Physics.SyncTransforms();
                Assert.IsFalse(grid.CanConfirm(),"Only checkpoint decorations are exempt; "+kind+" solids remain obstacles.");
            }
            marker.kind=MarkerKind.Checkpoint;Assert.IsTrue(grid.CanConfirm());
            legacy.SetActive(false);Physics.SyncTransforms();
#if UNITY_EDITOR
            var asset=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_MirrorOfLife/Prefabs/World/PF_Checkpoint.prefab");
            Assert.IsNotNull(asset);
            var checkpoint=Object.Instantiate(asset,fixture.transform);checkpoint.name="PlacementCheckpoint_Prefab";
            checkpoint.transform.position=new Vector3(hull.center.x,0f,PlaneZ);
            var volume=checkpoint.GetComponent<BoxCollider>();Assert.IsNotNull(volume);
            Assert.IsTrue(volume.enabled);Assert.IsTrue(volume.isTrigger);
            var decoration=Box("CustomCheckpointSolidDecoration",new Vector3(hull.center.x,.04f,PlaneZ),new Vector3(.25f,.04f,2f));
            decoration.transform.SetParent(checkpoint.transform,true);
            var decorationCollider=decoration.GetComponent<Collider>();
            Assert.IsTrue(decorationCollider.enabled);Assert.IsFalse(decorationCollider.isTrigger);
            Physics.SyncTransforms();Assert.IsTrue(grid.CanConfirm(),
                "Custom checkpoint child solids must not obstruct a mirror platform.");
            Assert.IsTrue(volume.enabled);Assert.IsTrue(volume.isTrigger,"Placement filtering must preserve the checkpoint trigger.");
            decoration.transform.SetParent(fixture.transform,true);Physics.SyncTransforms();
            Assert.IsFalse(grid.CanConfirm(),"The identical solid outside a checkpoint hierarchy is real terrain and must still block placement.");
            Assert.IsTrue(user.IsPlacing);Assert.IsTrue(grid.IsActive);Assert.IsFalse(square.IsStoredInMirror);
#else
            Assert.Fail("Checkpoint prefab regression requires the Unity Editor.");
#endif
            yield return null;
        }

        [UnityTest] public IEnumerator TwoConfirmedGridPiecesRestoreRoomViewThenPublishSeparatelyAndFallOnExit()
        {
            FaceMirror();Vector3 eye=session.room.view.position;Quaternion look=session.room.view.rotation;
            Begin(square);MoveTo(new Vector2Int(0,1));Assert.IsTrue(grid.CanConfirm());
            yield return Click();Assert.IsFalse(grid.IsActive);Assert.IsFalse(user.IsHolding);Assert.IsTrue(square.IsSuspended);
            Assert.IsTrue(session.roomCamera.enabled);Assert.IsFalse(session.sideCamera.enabled);
            Assert.Less(Vector3.Distance(eye,session.room.view.position),.001f);Assert.Less(Quaternion.Angle(look,session.room.view.rotation),.001f);
            Vector3 squarePosition=square.transform.position;yield return new WaitForSeconds(.1f);
            Assert.Less(Vector3.Distance(squarePosition,square.transform.position),.001f);
            Begin(triangle);MoveTo(new Vector2Int(2,1));Assert.IsTrue(grid.CanConfirm());yield return Click();
            Assert.IsTrue(square.IsSuspended);Assert.IsTrue(triangle.IsSuspended);
            session.EnterSide();yield return WaitForCrossing();Assert.AreEqual(WorldMode.Side,session.State.Mode);
            var a=session.projection.GetPlatform(square.blockId,LifeAge.Child);var b=session.projection.GetPlatform(triangle.blockId,LifeAge.Child);
            Assert.IsNotNull(a);Assert.IsNotNull(b);Assert.AreNotSame(a,b);Assert.IsTrue(a.solid.enabled);Assert.IsTrue(b.solid.enabled);
            Assert.AreEqual(2,session.projection.GetPlatforms(LifeAge.Child).Length);
            Assert.AreSame(a.meshFilter.sharedMesh,a.solid.sharedMesh);Assert.AreSame(b.meshFilter.sharedMesh,b.solid.sharedMesh);
            Assert.IsTrue(square.IsStoredInMirror);Assert.IsTrue(triangle.IsStoredInMirror);
            session.EnterRoom();yield return WaitForCrossing();
            Assert.IsFalse(a.HasSnapshot);Assert.IsFalse(b.HasSnapshot);Assert.IsFalse(a.solid.enabled);Assert.IsFalse(b.solid.enabled);
            foreach(var block in new[]{square,triangle})
            {
                Assert.AreEqual(CarryableBlockState.Dynamic,block.State);Assert.IsTrue(block.Body.useGravity);Assert.IsFalse(block.Body.isKinematic);
                Assert.IsFalse(block.IsStoredInMirror);Assert.IsTrue(block.GetComponentsInChildren<Renderer>(true).All(r=>r.enabled));
                Assert.Greater(Vector3.Dot(block.Body.linearVelocity,-session.projection.mirrorSurface.forward),.1f);
            }
            Vector3 emittedSquare=square.transform.position,emittedTriangle=triangle.transform.position;
            yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();
            Vector3 outward=-session.projection.mirrorSurface.forward;
            Assert.Greater(Vector3.Dot(square.transform.position-emittedSquare,outward),.01f);
            Assert.Greater(Vector3.Dot(triangle.transform.position-emittedTriangle,outward),.01f);
            Assert.AreEqual(WorldMode.Room,session.State.Mode);Assert.IsFalse(grid.IsActive);
        }
        [UnityTest] public IEnumerator RealCCancelReturnsThePieceAndRemovesTheBoardAndOnlyItsPreview()
        {
            Vector3 home=square.HomePosition;Quaternion homeRotation=square.HomeRotation;
            Begin(square);MoveTo(new Vector2Int(0,1));yield return Press(Key.Q);AssertUnitHull(square);
            Assert.IsTrue(Resources.FindObjectsOfTypeAll<LineRenderer>().Any(r=>r.gameObject.scene.IsValid() && r.transform.parent!=null &&
                r.transform.parent.name=="MirrorPlacementGrid_Runtime" && r.gameObject.activeInHierarchy));
            yield return Press(Key.C);Assert.IsFalse(grid.IsActive);Assert.IsFalse(user.IsHolding);Assert.IsFalse(user.IsPlacing);
            Assert.IsTrue(session.roomCamera.enabled);Assert.IsFalse(session.sideCamera.enabled);
            Assert.AreEqual(CarryableBlockState.Dynamic,square.State);
            Assert.Less(Vector3.Distance(home,square.transform.position),.15f,"C must return the block to its configured home; gravity may then settle it.");
            Assert.Less(Quaternion.Angle(homeRotation,square.transform.rotation),.1f);
            Assert.IsFalse(session.projection.UpdatePreview());Assert.AreEqual(0,session.projection.CandidateCount);
            Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length);
            Assert.IsFalse(Resources.FindObjectsOfTypeAll<LineRenderer>().Any(r=>r.gameObject.scene.IsValid() && r.transform.parent!=null &&
                r.transform.parent.name=="MirrorPlacementGrid_Runtime" && r.gameObject.activeInHierarchy));
            Assert.IsFalse(Resources.FindObjectsOfTypeAll<Collider>().Any(c=>c.gameObject.scene.IsValid() && c.name=="GridCollisionQuery_Runtime" && c.enabled));
        }


        [UnityTest] public IEnumerator RestoredZoomKeepsTheSameConfirmedSquareOneMetreAcrossAspectAndMirrorScaleChanges()
        {
            var camera=session.sideCamera;Transform surface=session.projection.mirrorSurface;
            Transform mirrorRoot=surface.parent;Vector3 originalScale=mirrorRoot.localScale;float originalAspect=camera.aspect;
            Assert.AreEqual(80f/27f,session.presentation.projectionWorldScale,.0001f);
            Begin(square);MoveTo(new Vector2Int(0,1));Assert.IsTrue(grid.CanConfirm());Assert.IsTrue(user.ConfirmPlacement());
            Assert.IsTrue(square.IsSuspended);
            try
            {
                foreach(float aspect in new[]{16f/9f,4f/3f,21f/9f})
                foreach(Vector2 factor in new[]{Vector2.one,new Vector2(.95f,1.05f),new Vector2(1.07f,.93f)})
                {
                    camera.aspect=aspect;
                    mirrorRoot.localScale=new Vector3(originalScale.x*factor.x,originalScale.y*factor.y,originalScale.z);
                    session.presentation.SyncMirrorView();
                    if(Mathf.Abs(aspect-16f/9f)<.0001f && factor==Vector2.one)
                        Assert.AreEqual(5.6f,camera.orthographicSize,.003f,"The original default 2D zoom must be restored at 16:9.");
                    // Keep the same confirmed physical piece centrally inside the opening.
                    // Its mapped centre may shift when the viewport changes; its full outline must not scale or clip.
                    square.transform.SetPositionAndRotation(surface.position-surface.forward*grid.planeDistance,surface.rotation);
                    Physics.SyncTransforms();Assert.IsTrue(square.IsSuspended);Assert.IsTrue(session.projection.UpdatePreview());
                    Vector2[] hull=session.projection.GetCandidateHull(square.blockId);
                    Assert.AreEqual(4,hull.Length,"All four square corners must survive mirror clipping.");
                    Rect full=HullBounds(hull);
                    Assert.AreEqual(1,full.width,.003f,"The small room piece must still map to a 1m platform at aspect "+aspect+" mirror "+factor);
                    Assert.AreEqual(1,full.height,.003f);
                    Assert.Less(Vector2.Distance(full.center,grid.WorldRect.center),.003f);
                    Begin(square);MoveTo(new Vector2Int(0,1));Rect before=AssertUnitHull(square);
                    Assert.IsTrue(grid.TryMove(Vector2Int.right));Rect after=AssertUnitHull(square);
                    Assert.AreEqual(1,after.center.x-before.center.x,.003f,"A grid movement remains one metre after camera and mirror changes.");
                    Assert.AreEqual(before.center.y,after.center.y,.003f);
                    Assert.IsTrue(grid.CanConfirm());Assert.IsTrue(user.ConfirmPlacement());Assert.IsTrue(square.IsSuspended);
                }
            }
            finally
            {
                user.CancelPlacement();mirrorRoot.localScale=originalScale;camera.aspect=originalAspect;
                session.presentation.SyncMirrorView();Physics.SyncTransforms();
            }
            yield return null;
        }

        private static bool BoardLinesVisible()
        {
            return Resources.FindObjectsOfTypeAll<LineRenderer>().Any(r=>r.gameObject.scene.IsValid() &&
                r.transform.parent!=null && r.transform.parent.name=="MirrorPlacementGrid_Runtime" &&
                r.gameObject.activeInHierarchy);
        }
        [UnityTest] public IEnumerator EscapePausesGridInputsAndHidesTheBoardThenResumesTheSamePlacement()
        {
            Begin(triangle);MoveTo(new Vector2Int(0,1));AssertUnitHull(triangle);
            Assert.IsTrue(BoardLinesVisible());
            Vector2Int cell=grid.Cell;Vector3 pose=triangle.transform.position;
            Quaternion rotation=triangle.transform.rotation;Vector3 room=session.room.transform.position;
            yield return Press(Key.Escape);
            Assert.IsTrue(session.MenuOpen);Assert.IsTrue(grid.IsActive);Assert.IsTrue(user.IsPlacing);
            Assert.IsFalse(BoardLinesVisible(),"Grid lines must hide while the pause menu is open.");
            requestedKeys=new[]{Key.D,Key.Q};requestedClick=true;
            yield return InputFrames(3);
            requestedKeys=new Key[0];requestedClick=false;yield return InputFrames(2);
            Assert.AreEqual(cell,grid.Cell,"Paused WASD must not move the piece.");
            Assert.Less(Vector3.Distance(pose,triangle.transform.position),.001f);
            Assert.Less(Quaternion.Angle(rotation,triangle.transform.rotation),.001f,"Paused Q must not rotate the piece.");
            Assert.Less(Vector3.Distance(room,session.room.transform.position),.001f);
            Assert.IsFalse(triangle.IsSuspended,"Paused left click must not confirm placement.");
            Assert.IsTrue(user.IsHolding);Assert.IsTrue(grid.IsActive);Assert.IsFalse(BoardLinesVisible());
            yield return Press(Key.Escape);
            Assert.IsFalse(session.MenuOpen);Assert.IsTrue(grid.IsActive);Assert.IsTrue(BoardLinesVisible());
            Assert.AreEqual(cell,grid.Cell);Assert.Less(Vector3.Distance(pose,triangle.transform.position),.001f);
            yield return Press(Key.D);Assert.AreEqual(cell+Vector2Int.right,grid.Cell);AssertUnitHull(triangle);
            yield return Press(Key.Q);Assert.AreEqual(90,Quaternion.Angle(rotation,triangle.transform.rotation),.01f);
            Assert.IsTrue(user.IsPlacing);Assert.IsTrue(grid.IsActive);
        }

        [UnityTest] public IEnumerator TheChildCanWalkTheActualOneMetreFortyFiveDegreeTriangleOntoTheNextPlatform()
        {
            // This traversal also verifies the production gravity platform when it rests on real terrain.
            session.projection.confirmedPlatformsUseGravity=true;
            Assert.AreEqual(45,session.Profile.maxSlope,.001f);Assert.AreEqual(0,session.Profile.AllowedJumps);
            Begin(triangle);MoveTo(new Vector2Int(0,0));Rect hull=AssertUnitHull(triangle);
            Assert.IsTrue(grid.CanConfirm(),"A triangle resting against a floor may touch it without penetrating it.");
            Assert.IsTrue(user.ConfirmPlacement());
            Box("UpperPlatform",new Vector3(hull.xMax+1.5f,.5f,PlaneZ),new Vector3(3,1,4));Physics.SyncTransforms();
            session.EnterSide();yield return WaitForCrossing();
            var platform=session.projection.GetPlatform(triangle.blockId,LifeAge.Child);Assert.IsNotNull(platform);Assert.IsTrue(platform.solid.enabled);
            RaycastHit hit;
            Assert.IsTrue(platform.solid.Raycast(new Ray(new Vector3(hull.center.x,2,PlaneZ),Vector3.down),out hit,3));
            Assert.AreEqual(45,Vector3.Angle(hit.normal,Vector3.up),.05f,"The cooked real projection must be a 45-degree walkable slope.");
            session.side.Teleport(new Vector3(hull.xMin-1,.06f,PlaneZ));int respawns=session.checkpoints.RespawnCount;
            float previous=session.side.transform.position.x;
            for(int i=0;i<120 && session.side.transform.position.x<hull.xMax+.75f;i++)
            {
                session.side.Tick(1,false,.02f);Vector3 feet=session.side.transform.position;
                Assert.GreaterOrEqual(feet.x,previous-.003f);Assert.AreEqual(0,session.side.Air.JumpsUsed);
                Assert.LessOrEqual(session.side.VerticalSpeed,.001f);Assert.AreEqual(respawns,session.checkpoints.RespawnCount);
                Assert.IsFalse(session.side.UphillBlocked);previous=feet.x;
            }
            Assert.Greater(session.side.transform.position.x,hull.xMax+.7f,"The child must reach the higher platform by walking.");
            Assert.AreEqual(1,session.side.transform.position.y,.12f);Assert.IsTrue(session.side.Grounded);
            Assert.AreEqual(respawns,session.checkpoints.RespawnCount);
        }
    }
}
