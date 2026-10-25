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
    // Production gravity stays enabled here. The older geometry fixtures disable it explicitly.
    public sealed class ProjectedGravityPlayTests
    {
        private const float PlaneZ=90f;
        private GameSession session;
        private RoomInteractor user;
        private MirrorGridPlacement grid;
        private CarryableBlock lowerSquare,upperSquare,triangle;
        private GameObject fixture,floor;
        private GameTuning originalTuning,testTuning;
        private Keyboard keyboard;
        private Key[] requestedKeys=new Key[0];
        private int inputFrames;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");yield return null;yield return null;
            session=Object.FindFirstObjectByType<GameSession>();Assert.IsNotNull(session);
            user=session.checkpoints.interactor;grid=user.gridPlacement;Assert.IsNotNull(grid);
            grid.animatePlacementEntry=false; // The separate transition suite covers opening the placement board.
            Assert.IsTrue(session.projection.confirmedPlatformsUseGravity,"Production scenes must enable falling confirmed platforms.");
            session.room.enabled=false;session.side.enabled=false;session.presentation.enabled=false;
            originalTuning=session.tuning;testTuning=Object.Instantiate(originalTuning);session.tuning=testTuning;
            testTuning.mirrorAlignSeconds=.08f;testTuning.mirrorTravelSeconds=.18f;testTuning.mirrorRevealSeconds=.06f;
            var squares=session.projection.blocks.Where(b=>b.GetComponent<BoxCollider>()!=null).ToArray();
            Assert.AreEqual(2,squares.Length);lowerSquare=squares[0];upperSquare=squares[1];
            triangle=session.projection.blocks.First(b=>b.GetComponent<MeshCollider>()!=null);
            foreach(var block in session.projection.blocks)
                if(block!=lowerSquare && block!=upperSquare && block!=triangle) block.gameObject.SetActive(false);
            session.projection.blocks=new[]{lowerSquare,upperSquare,triangle};
            session.projection.source=lowerSquare.GetComponent<LabInteractable>();
            fixture=new GameObject("ProjectedGravity_TestFixture");
            floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="IsolatedFloor";
            floor.transform.SetParent(fixture.transform);floor.transform.position=new Vector3(0,-.5f,PlaneZ);
            floor.transform.localScale=new Vector3(24,1,5);
            floor.GetComponent<Collider>().sharedMaterial=session.side.GetComponent<CharacterController>().sharedMaterial;
            session.side.Teleport(new Vector3(-4,.06f,PlaneZ));
            session.checkpoints.SetCheckpoint(new Vector3(-4,.06f,PlaneZ),"level1_blocks");
            session.sideCamera.transform.SetPositionAndRotation(new Vector3(0,1.85f,PlaneZ-20),Quaternion.identity);
            FaceMirror();session.presentation.SyncMirrorView();Physics.SyncTransforms();
            keyboard=InputSystem.AddDevice<Keyboard>();requestedKeys=new Key[0];inputFrames=0;
            InputSystem.onBeforeUpdate+=PushInput;InputSystem.onAfterUpdate+=SelectKeyboard;yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate-=PushInput;InputSystem.onAfterUpdate-=SelectKeyboard;
            if(keyboard!=null) InputSystem.RemoveDevice(keyboard);
            if(user!=null) user.CancelPlacement();
            if(session!=null)
            {
                if(session.IsTransitioning) session.transition.enabled=false;
                session.projection.ClearOnRoomReturn();
                session.tuning=originalTuning;
            }
            if(testTuning!=null) Object.Destroy(testTuning);
            if(fixture!=null) Object.Destroy(fixture);yield return null;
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
        private IEnumerator Press(Key key)
        {
            requestedKeys=new[]{key};int target=inputFrames+2;float deadline=Time.realtimeSinceStartup+5;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);requestedKeys=new Key[0];target=inputFrames+2;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);
        }
        private void FaceMirror()
        {
            var surface=session.projection.mirrorSurface;
            session.room.AdoptViewPose(surface.position-surface.forward*3,Quaternion.LookRotation(surface.forward,Vector3.up));
            // Keep the optical camera coherent when this fixture drives the view without RoomMotor.Update.
            session.roomCamera.transform.SetPositionAndRotation(session.room.view.position,session.room.view.rotation);
        }
        private ProjectedBlockGravity Store(CarryableBlock block,Vector2Int cell,int quarterTurns=0)
        {
            FaceMirror();Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.IsTrue(user.PickUp(block.GetComponent<LabInteractable>()));
            Assert.IsTrue(user.BeginPlacement());Assert.IsTrue(grid.IsReady);
            int guard=0;
            while(grid.Cell!=cell && guard++<100)
            {
                Vector2Int direction=grid.Cell.x!=cell.x ? new Vector2Int(cell.x>grid.Cell.x?1:-1,0) :
                    new Vector2Int(0,cell.y>grid.Cell.y?1:-1);
                Assert.IsTrue(grid.TryMove(direction),"Fixture cell must fit the visible mirror board.");
            }
            Assert.AreEqual(cell,grid.Cell);
            if(quarterTurns!=0) Assert.IsTrue(grid.Rotate(quarterTurns));
            Assert.IsTrue(grid.CanConfirm(),"A clear fixture cell must be legal before any gravity simulation.");
            Assert.IsTrue(user.ConfirmPlacement());Assert.IsFalse(grid.IsActive);Assert.IsFalse(user.IsHolding);
            Assert.IsTrue(block.IsStoredInMirror);
            Assert.IsTrue(block.GetComponentsInChildren<Renderer>(true).All(r=>!r.enabled));
            Assert.IsTrue(block.GetComponentsInChildren<Collider>(true).All(c=>!c.enabled));
            var gravity=session.projection.GetGravity(block.blockId,LifeAge.Child);Assert.IsNotNull(gravity);
            Assert.AreSame(block,gravity.SourceBlock);Assert.AreEqual(LifeAge.Child,gravity.Age);
            Assert.AreSame(gravity.Platform,session.projection.GetPlatform(block.blockId,LifeAge.Child));
            Assert.IsTrue(gravity.Platform.HasSnapshot,"Confirmation must publish before entering the mirror.");
            Assert.IsTrue(gravity.Platform.solid.enabled,"The immediately falling platform needs real collision.");
            return gravity;
        }
        private static Bounds WorldBounds(ProjectedPlatform platform)
        {
            Assert.IsNotNull(platform.meshFilter.sharedMesh);
            var vertices=platform.meshFilter.sharedMesh.vertices;Assert.GreaterOrEqual(vertices.Length,6);
            var bounds=new Bounds(platform.meshFilter.transform.TransformPoint(vertices[0]),Vector3.zero);
            foreach(var vertex in vertices) bounds.Encapsulate(platform.meshFilter.transform.TransformPoint(vertex));
            return bounds;
        }
        private static void AssertSamePose(Bounds expected,ProjectedPlatform platform)
        {
            Bounds actual=WorldBounds(platform);
            Assert.Less(Vector3.Distance(expected.center,actual.center),.003f);
            Assert.Less(Vector3.Distance(expected.size,actual.size),.003f);
        }
        private static void AssertOnlyVerticalTranslation(Vector2[] before,Vector2[] after)
        {
            Assert.AreEqual(before.Length,after.Length);
            Vector2 delta=after[0]-before[0];Assert.AreEqual(0,delta.x,.003f);
            for(int i=0;i<before.Length;i++)
                Assert.Less(Vector2.Distance(before[i]+delta,after[i]),.003f,"Gravity must preserve the confirmed polygon's orientation.");
        }
        private void Simulate(float seconds)
        {
            int steps=Mathf.CeilToInt(seconds/.02f);
            for(int i=0;i<steps;i++) session.projection.TickGravity(.02f);
            Physics.SyncTransforms();
        }
        private static void AssertRestsOnFloor(ProjectedBlockGravity gravity)
        {
            Bounds bounds=WorldBounds(gravity.Platform);
            Assert.IsTrue(gravity.IsSettled);Assert.IsFalse(gravity.IsExpired);
            Assert.GreaterOrEqual(bounds.min.y,-.02f,"The collider must not pass through the actual floor.");
            Assert.LessOrEqual(bounds.min.y,.08f,"A floor-supported platform must not remain floating.");
            Assert.AreEqual(0,gravity.VerticalSpeed,.05f);
        }
        [UnityTest] public IEnumerator ConfirmPublishesAndFallsImmediatelyInTheRoomWithoutWaitingForMirrorEntry()
        {
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            var gravity=Store(lowerSquare,new Vector2Int(0,3));var platform=gravity.Platform;
            Bounds before=WorldBounds(platform);Vector2[] outline=gravity.WorldHull;
            Assert.AreEqual(1,before.size.x,.003f);Assert.AreEqual(1,before.size.y,.003f);
            Assert.AreEqual(PlaneZ,gravity.PlaneZ,.003f);
            Assert.IsFalse(session.SideRunning,"The room pauses the player world, but confirmed blocks must still fall.");
            // This is the automatic rendered-frame integration path, without a manual TickGravity call.
            yield return new WaitForSeconds(.2f);
            Bounds after=WorldBounds(platform);
            Assert.Less(after.min.y,before.min.y-.03f,"Confirmation must start gravity while the player is still in the room.");
            Assert.AreEqual(before.center.x,after.center.x,.003f);Assert.AreEqual(before.center.z,after.center.z,.003f);
            AssertOnlyVerticalTranslation(outline,gravity.WorldHull);
            Assert.AreEqual(WorldMode.Room,session.State.Mode);Assert.IsFalse(session.IsTransitioning);
            Assert.IsTrue(platform.HasSnapshot);Assert.IsTrue(platform.solid.enabled);
            Assert.IsTrue(lowerSquare.IsStoredInMirror);
        }
        [UnityTest] public IEnumerator RotatedTriangleFallsToRealTerrainWithoutRollingOrLeavingAnAirGap()
        {
            var gravity=Store(triangle,new Vector2Int(3,4),1);
            Bounds before=WorldBounds(gravity.Platform);Vector2[] outline=gravity.WorldHull;
            Assert.AreEqual(3,outline.Length,"The triangle must keep its actual projected shape.");
            Quaternion rotation=gravity.Platform.transform.rotation;
            Simulate(3);
            AssertRestsOnFloor(gravity);AssertOnlyVerticalTranslation(outline,gravity.WorldHull);
            Assert.Less(Quaternion.Angle(rotation,gravity.Platform.transform.rotation),.001f);
            Bounds after=WorldBounds(gravity.Platform);
            Assert.AreEqual(before.center.x,after.center.x,.003f);Assert.AreEqual(before.center.z,after.center.z,.003f);
            Assert.Less(Vector3.Distance(before.size,after.size),.003f);
            RaycastHit hit;
            Assert.IsTrue(gravity.Platform.solid.Raycast(new Ray(new Vector3(after.center.x,after.max.y+1,PlaneZ),Vector3.down),out hit,3),
                "The final orientation must also be represented by the real cooked collider.");
            yield return null;
        }
        [UnityTest] public IEnumerator BlocksAlignedWithAnAdjacentHighStepFallToTheFloorInsteadOfFloatingOnItsEdge()
        {
            var step=GameObject.CreatePrimitive(PrimitiveType.Cube);step.name="AdjacentHighStep";
            step.transform.SetParent(fixture.transform);
            step.transform.position=new Vector3(2.5f,.5f,PlaneZ);
            step.transform.localScale=new Vector3(3,1,3);Physics.SyncTransforms();
            Assert.AreEqual(1,step.GetComponent<Collider>().bounds.min.x,.001f);
            Assert.AreEqual(1,step.GetComponent<Collider>().bounds.max.y,.001f);
            // Reproduce the level's exact boundary: block x=0..1, high step x=1..4.
            // Both shapes must reach the floor; a sweep's edge hit is not supporting area.
            foreach(var block in new[]{lowerSquare,triangle})
            {
                var gravity=Store(block,new Vector2Int(0,3));
                Bounds placed=WorldBounds(gravity.Platform);Vector2[] outline=gravity.WorldHull;
                Assert.AreEqual(step.GetComponent<Collider>().bounds.min.x,placed.max.x,.001f,
                    "The regression requires coincident edges, rather than a preconfigured gap.");
                Assert.AreEqual(1,placed.size.x,.003f);
                Simulate(3);
                AssertRestsOnFloor(gravity);
                AssertOnlyVerticalTranslation(outline,gravity.WorldHull);
                Assert.Less(WorldBounds(gravity.Platform).min.y,
                    step.GetComponent<Collider>().bounds.max.y-.9f,
                    "An adjacent wall must not leave the block floating at its top.");
                // Remove the square's real platform before dropping the triangle in the same column.
                Assert.IsTrue(user.PickUp(block.GetComponent<LabInteractable>()));
                Assert.IsNull(session.projection.GetGravity(block.blockId,LifeAge.Child));
                Assert.IsFalse(gravity.Platform.solid.enabled);user.CancelPlacement();
            }
            yield return null;
        }
        [UnityTest] public IEnumerator SquaresStackOnEachOtherAndTheUpperSquareFallsWhenItsSupportIsRepicked()
        {
            var lower=Store(lowerSquare,new Vector2Int(0,2));
            var upper=Store(upperSquare,new Vector2Int(0,4));
            Simulate(3);AssertRestsOnFloor(lower);
            Bounds a=WorldBounds(lower.Platform),b=WorldBounds(upper.Platform);
            Assert.IsTrue(upper.IsSettled);Assert.AreEqual(0,upper.VerticalSpeed,.05f);
            Assert.GreaterOrEqual(b.min.y,a.max.y-.02f);
            Assert.LessOrEqual(b.min.y,a.max.y+.08f,"The upper block must rest on the lower block, rather than hover at its placement height.");
            Assert.AreEqual(a.center.x,b.center.x,.003f);
            Assert.IsTrue(user.PickUp(lowerSquare.GetComponent<LabInteractable>()));
            Assert.IsNull(session.projection.GetGravity(lowerSquare.blockId,LifeAge.Child));
            Assert.IsFalse(lower.Platform.HasSnapshot);Assert.IsFalse(lower.Platform.solid.enabled);
            Assert.IsTrue(upper.Platform.HasSnapshot);
            Simulate(.2f);
            Assert.Less(WorldBounds(upper.Platform).min.y,b.min.y-.05f,"A settled block must resume falling when its supporting block is removed.");
            Simulate(2);AssertRestsOnFloor(upper);
            user.CancelPlacement();yield return null;
        }
        [UnityTest] public IEnumerator FallingSquareStopsOnJaysCapsuleAndContinuesFallingAfterJayLeaves()
        {
            var gravity=Store(lowerSquare,new Vector2Int(0,3));
            Bounds placed=WorldBounds(gravity.Platform);
            var actor=session.side.GetComponent<CharacterController>();
            session.side.Teleport(new Vector3(placed.center.x,.06f,PlaneZ));Physics.SyncTransforms();
            Bounds actorBefore=actor.bounds;
            Simulate(2);
            Bounds supported=WorldBounds(gravity.Platform);
            Assert.IsTrue(gravity.IsSettled);Assert.AreEqual(0,gravity.VerticalSpeed,.05f);
            Assert.GreaterOrEqual(supported.min.y,actor.bounds.max.y-.02f,
                "A falling platform must stop before crossing into Jay's actual capsule.");
            Assert.LessOrEqual(supported.min.y,actor.bounds.max.y+.08f,
                "Jay's head is temporary contact support, rather than a floating exclusion zone.");
            Assert.Less(Vector3.Distance(actorBefore.center,actor.bounds.center),.003f,
                "The block must not move or push the disabled player through the floor.");
            Vector3 direction;float depth;
            bool overlap=Physics.ComputePenetration(gravity.Platform.solid,gravity.Platform.solid.transform.position,
                gravity.Platform.solid.transform.rotation,actor,actor.transform.position,actor.transform.rotation,out direction,out depth);
            Assert.IsFalse(overlap && depth>.02f,"The real platform collider must remain clear of the player capsule.");
            session.side.Teleport(new Vector3(-4,.06f,PlaneZ));Simulate(.2f);
            Assert.Less(WorldBounds(gravity.Platform).min.y,supported.min.y-.05f,
                "Removing Jay's temporary head support must wake gravity again.");
            Simulate(2);AssertRestsOnFloor(gravity);yield return null;
        }

        [UnityTest] public IEnumerator RotatedTriangleOnTheRoundCapsuleHeadAllowsEntryButRealPenetrationStillRejectsIt()
        {
            var gravity=Store(triangle,new Vector2Int(0,3),1);var platform=gravity.Platform;
            Bounds placed=WorldBounds(platform);var actor=session.side.GetComponent<CharacterController>();
            session.side.Teleport(new Vector3(placed.center.x,.06f,PlaneZ));Simulate(2);
            Assert.IsTrue(gravity.IsSettled);
            Assert.Less(WorldBounds(platform).min.y,actor.bounds.max.y-.05f,
                "The sloping underside must rest beside the round head, inside the capsule's rectangular bounds.");
            Vector3 supportedPose=platform.transform.position;Quaternion orientation=platform.transform.rotation;
            Vector2[] supportedOutline=gravity.WorldHull;
            // Use an actual full-size CapsuleCollider as the independent geometry reference:
            // native CharacterController penetration queries shrink/miss this shallow contact.
            var referenceObject=new GameObject("CapsuleContact_Reference",typeof(CapsuleCollider));
            referenceObject.layer=2;referenceObject.transform.position=new Vector3(0,-10000,0);
            var capsule=referenceObject.GetComponent<CapsuleCollider>();capsule.isTrigger=true;
            Bounds actorBounds=actor.bounds;Vector3 scale=actor.transform.lossyScale;
            capsule.center=Vector3.zero;capsule.direction=1;capsule.height=actorBounds.size.y;
            capsule.radius=Mathf.Min(actorBounds.extents.y,actor.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z)));
            Physics.SyncTransforms();
            Vector3 direction;float penetration;
            try
            {
                bool overlaps=Physics.ComputePenetration(platform.solid,platform.solid.transform.position,platform.solid.transform.rotation,
                    capsule,actorBounds.center,Quaternion.identity,out direction,out penetration);
                Assert.IsFalse(overlaps && penetration>.003f,"The full capsule is physically clear at the supported pose.");
                // A six-centimetre vertical move gives about four centimetres of actual oblique penetration.
                platform.transform.position=supportedPose-Vector3.up*.06f;Physics.SyncTransforms();
                overlaps=Physics.ComputePenetration(platform.solid,platform.solid.transform.position,platform.solid.transform.rotation,
                    capsule,actorBounds.center,Quaternion.identity,out direction,out penetration);
                Assert.IsTrue(overlaps,"The full capsule query must prove the probe intersects the real convex triangle.");
                Assert.Greater(penetration,.03f,"The rejection case must have material penetration, not merely bounds overlap.");
                Assert.IsFalse(session.projection.PrepareEntry(),"Actual full-capsule penetration must still block mirror entry.");
                Assert.IsFalse(session.projection.IsPending);StringAssert.Contains("overlaps Jay",session.Message);
                platform.transform.position=supportedPose;Physics.SyncTransforms();
                capsule.enabled=false;
                FaceMirror();session.EnterSide();
                Assert.IsTrue(session.IsTransitioning,"Round-head contact must not falsely trap Jay in the room.");
                yield return WaitForCrossing();Assert.AreEqual(WorldMode.Side,session.State.Mode);
                Assert.AreSame(gravity,session.projection.GetGravity(triangle.blockId,LifeAge.Child));
                Assert.IsTrue(platform.HasSnapshot);Assert.IsTrue(platform.solid.enabled);Assert.IsTrue(triangle.IsStoredInMirror);
                AssertOnlyVerticalTranslation(supportedOutline,gravity.WorldHull);
                Assert.Less(Quaternion.Angle(orientation,platform.transform.rotation),.001f);
                capsule.enabled=true;Physics.SyncTransforms();
                overlaps=Physics.ComputePenetration(platform.solid,platform.solid.transform.position,platform.solid.transform.rotation,
                    capsule,actorBounds.center,Quaternion.identity,out direction,out penetration);
                Assert.IsFalse(overlaps && penetration>.003f);
            }
            finally
            {
                platform.transform.position=supportedPose;Physics.SyncTransforms();
                capsule.enabled=false;Object.Destroy(referenceObject);
            }
        }

        [UnityTest] public IEnumerator RoomFallPausesInMenuAndCrossingThenKeepsItsEntryPoseAndClearsOnExit()
        {
            // A lower floor leaves enough falling distance to observe resumption after both pauses.
            floor.transform.position=new Vector3(0,-10.5f,PlaneZ);testTuning.outOfBoundsY=-50;Physics.SyncTransforms();
            testTuning.mirrorAlignSeconds=.2f;testTuning.mirrorTravelSeconds=1;testTuning.mirrorRevealSeconds=.1f;
            var gravity=Store(lowerSquare,new Vector2Int(0,5));var platform=gravity.Platform;
            Bounds initial=WorldBounds(platform);Simulate(.1f);
            Assert.Less(WorldBounds(platform).center.y,initial.center.y-.03f);
            yield return Press(Key.Escape);Assert.IsTrue(session.MenuOpen);
            Bounds paused=WorldBounds(platform);session.projection.TickGravity(1);
            yield return new WaitForSeconds(.12f);AssertSamePose(paused,platform);
            yield return Press(Key.Escape);Assert.IsFalse(session.MenuOpen);
            Bounds resumed=WorldBounds(platform);Simulate(.1f);
            Assert.Less(WorldBounds(platform).center.y,resumed.center.y-.03f);
            FaceMirror();Bounds entryPose=WorldBounds(platform),committedPose=new Bounds();bool sawCommit=false;
            System.Action capture=()=>{
                if(session.State.Mode==WorldMode.Side && !session.IsTransitioning)
                { committedPose=WorldBounds(platform);sawCommit=true; }
            };
            session.Changed+=capture;
            try
            {
                session.EnterSide();Assert.IsTrue(session.IsTransitioning);
                session.projection.TickGravity(1);AssertSamePose(entryPose,platform);
                yield return new WaitForSeconds(.08f);
                Assert.IsTrue(session.IsTransitioning);AssertSamePose(entryPose,platform);
                yield return WaitForCrossing();
            }
            finally {session.Changed-=capture;}
            Assert.IsTrue(sawCommit,"The completed world switch must notify the session.");
            Assert.Less(Vector3.Distance(entryPose.center,committedPose.center),.003f,
                "Entry must retain the platform's fallen pose instead of republishing its original suspended height.");
            Assert.AreSame(gravity,session.projection.GetGravity(lowerSquare.blockId,LifeAge.Child));
            Assert.AreSame(platform,session.projection.GetPlatform(lowerSquare.blockId,LifeAge.Child));
            Bounds sidePose=WorldBounds(platform);Simulate(.1f);
            Assert.Less(WorldBounds(platform).center.y,sidePose.center.y-.03f);
            session.EnterRoom();Assert.IsTrue(session.IsTransitioning);
            Bounds exitPose=WorldBounds(platform);session.projection.TickGravity(1);AssertSamePose(exitPose,platform);
            yield return WaitForCrossing();Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.IsFalse(platform.HasSnapshot);Assert.IsFalse(platform.solid.enabled);
            Assert.IsNull(session.projection.GetGravity(lowerSquare.blockId,LifeAge.Child));
            Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length);
            Assert.IsFalse(lowerSquare.IsStoredInMirror);Assert.IsTrue(lowerSquare.Body.useGravity);
        }
        [UnityTest] public IEnumerator RepickingRemovesOnlyThatPlatformAndPuzzleResetClearsGravityWithoutErasingProgress()
        {
            var first=Store(lowerSquare,new Vector2Int(0,2));
            var second=Store(upperSquare,new Vector2Int(2,2));Simulate(.1f);
            Assert.IsTrue(user.PickUp(lowerSquare.GetComponent<LabInteractable>()));
            Assert.IsNull(session.projection.GetGravity(lowerSquare.blockId,LifeAge.Child));
            Assert.IsFalse(first.Platform.HasSnapshot);Assert.IsFalse(first.Platform.solid.enabled);
            Assert.AreSame(second,session.projection.GetGravity(upperSquare.blockId,LifeAge.Child));
            Assert.IsTrue(second.Platform.HasSnapshot);Assert.IsTrue(second.Platform.solid.enabled);
            Assert.IsFalse(lowerSquare.IsStoredInMirror);user.CancelPlacement();
            Assert.IsTrue(lowerSquare.GetComponentsInChildren<Renderer>(true).All(r=>r.enabled));
            var replaced=Store(lowerSquare,new Vector2Int(0,3));
            Assert.IsTrue(session.State.Acquire("gravity_keep"));Assert.IsTrue(session.State.Deliver("gravity_keep"));
            session.State.GrowthNodes.Add("gravity_growth_keep");session.State.CompletedPuzzles.Add("gravity_completed_keep");
            session.checkpoints.ResetCurrentPuzzle();
            foreach(var gravity in new[]{replaced,second})
            {
                Assert.IsFalse(gravity.Platform.HasSnapshot);Assert.IsFalse(gravity.Platform.solid.enabled);

            }
            Assert.IsNull(session.projection.GetGravity(lowerSquare.blockId,LifeAge.Child));
            Assert.IsNull(session.projection.GetGravity(upperSquare.blockId,LifeAge.Child));
            Assert.AreEqual(0,session.projection.GetPlatforms(LifeAge.Child).Length);
            Assert.IsFalse(lowerSquare.IsStoredInMirror);Assert.IsFalse(upperSquare.IsStoredInMirror);
            Assert.Less(Vector3.Distance(lowerSquare.HomePosition,lowerSquare.transform.position),.003f);
            Assert.Less(Vector3.Distance(upperSquare.HomePosition,upperSquare.transform.position),.003f);
            Assert.AreEqual(ItemStatus.Delivered,session.State.Item("gravity_keep"));
            Assert.Contains("gravity_growth_keep",session.State.GrowthNodes.ToArray());
            Assert.Contains("gravity_completed_keep",session.State.CompletedPuzzles.ToArray());
            Assert.IsFalse(user.IsHolding);Assert.IsFalse(grid.IsActive);yield return null;
        }
        private IEnumerator WaitForCrossing()
        {
            float deadline=Time.realtimeSinceStartup+8;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);
        }
    }
}
