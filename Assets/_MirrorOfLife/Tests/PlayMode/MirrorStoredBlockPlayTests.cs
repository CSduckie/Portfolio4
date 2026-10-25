using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace MirrorOfLife.Tests
{
    public sealed class MirrorStoredBlockPlayTests
    {
        private const float PlaneZ=80f;
        private GameSession session;
        private RoomInteractor user;
        private MirrorGridPlacement grid;
        private CarryableBlock square,triangle;
        private readonly Dictionary<Collider,bool> originalColliderEnabled=new Dictionary<Collider,bool>();
        private readonly Dictionary<Renderer,bool> originalRendererEnabled=new Dictionary<Renderer,bool>();
        private GameObject fixture;
        private GameTuning originalTuning,testTuning;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");yield return null;yield return null;
            session=Object.FindFirstObjectByType<GameSession>();Assert.IsNotNull(session);
            user=session.checkpoints.interactor;grid=user.gridPlacement;Assert.IsNotNull(grid);
            // Animation has separate PlacementTransitionPlayTests; these exercise storage and physics.
            grid.animatePlacementEntry=false;
            // Isolate hidden-source storage, static shape and ejection; falling published platforms have ProjectedGravityPlayTests.
            session.projection.confirmedPlatformsUseGravity=false;
            session.room.enabled=false;session.side.enabled=false;session.presentation.enabled=false;
            originalTuning=session.tuning;testTuning=Object.Instantiate(originalTuning);session.tuning=testTuning;
            testTuning.mirrorAlignSeconds=.08f;testTuning.mirrorTravelSeconds=.18f;testTuning.mirrorRevealSeconds=.06f;
            square=session.projection.blocks.First(b=>b.blockId.StartsWith("cube_",System.StringComparison.Ordinal));
            triangle=session.projection.blocks.First(b=>b.blockId.StartsWith("ramp_",System.StringComparison.Ordinal));
            originalColliderEnabled.Clear();
            originalRendererEnabled.Clear();
            foreach(var block in new[]{square,triangle})
            {
                foreach(var collider in block.GetComponentsInChildren<Collider>(true))
                    originalColliderEnabled.Add(collider,collider.enabled);
                foreach(var renderer in block.GetComponentsInChildren<Renderer>(true))
                    originalRendererEnabled.Add(renderer,renderer.enabled);
            }
            foreach(var block in session.projection.blocks) if(block!=square && block!=triangle) block.gameObject.SetActive(false);
            session.projection.blocks=new[]{square,triangle};session.projection.source=square.GetComponent<LabInteractable>();
            fixture=new GameObject("MirrorStoredBlocks_TestFixture");
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="IsolatedSideFloor";
            floor.transform.SetParent(fixture.transform);floor.transform.position=new Vector3(0,-.5f,PlaneZ);
            floor.transform.localScale=new Vector3(24,1,5);
            floor.GetComponent<Collider>().sharedMaterial=session.side.GetComponent<CharacterController>().sharedMaterial;
            session.side.Teleport(new Vector3(-3,.06f,PlaneZ));
            session.sideCamera.transform.SetPositionAndRotation(new Vector3(0,1.85f,PlaneZ-20),Quaternion.identity);
            FaceMirror();session.presentation.SyncMirrorView();Physics.SyncTransforms();yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(user!=null) user.CancelPlacement();
            if(session!=null)
            {
                if(session.IsTransitioning) session.transition.enabled=false;
                session.tuning=originalTuning;
            }
            if(testTuning!=null) Object.Destroy(testTuning);
            if(fixture!=null) Object.Destroy(fixture);yield return null;
        }
        private void FaceMirror()
        {
            var surface=session.projection.mirrorSurface;
            session.room.AdoptViewPose(surface.position-surface.forward*3,Quaternion.LookRotation(surface.forward,Vector3.up));
        }
        private void Begin(CarryableBlock block,Vector2Int cell)
        {
            FaceMirror();Assert.IsTrue(user.PickUp(block.GetComponent<LabInteractable>()));
            Assert.IsTrue(user.BeginPlacement());Assert.IsTrue(grid.IsActive);MoveTo(cell);
        }
        private void MoveTo(Vector2Int cell)
        {
            int guard=0;
            while(grid.Cell!=cell && guard++<100)
            {
                var direction=grid.Cell.x!=cell.x ? new Vector2Int(cell.x>grid.Cell.x?1:-1,0) :
                    new Vector2Int(0,cell.y>grid.Cell.y?1:-1);
                Assert.IsTrue(grid.TryMove(direction));
            }
            Assert.AreEqual(cell,grid.Cell);Physics.SyncTransforms();
        }
        private void Store(CarryableBlock block,Vector2Int cell)
        {
            Begin(block,cell);Assert.IsTrue(grid.CanConfirm());Assert.IsTrue(user.ConfirmPlacement());
            AssertStored(block);Assert.IsFalse(user.IsHolding);Assert.IsFalse(grid.IsActive);
        }
        private static void AssertStored(CarryableBlock block)
        {
            Assert.IsTrue(block.IsStoredInMirror);Assert.IsTrue(block.IsSuspended);
            Assert.IsTrue(block.Body.isKinematic);Assert.IsFalse(block.Body.useGravity);
            Assert.IsTrue(block.gameObject.activeInHierarchy,"A stored source stays available to projection.");
            Assert.IsTrue(block.GetComponentsInChildren<Renderer>(true).All(r=>!r.enabled),
                "Confirmed storage must remove every room visual.");
            Assert.IsTrue(block.GetComponentsInChildren<Collider>(true).All(c=>!c.enabled),
                "Hidden sources must not collide with the room or the next placement.");
        }
        private void AssertVisibleDynamic(CarryableBlock block)
        {
            Assert.IsFalse(block.IsStoredInMirror);Assert.AreEqual(CarryableBlockState.Dynamic,block.State);
            Assert.IsFalse(block.Body.isKinematic);Assert.IsTrue(block.Body.useGravity);
            foreach(var renderer in block.GetComponentsInChildren<Renderer>(true))
                Assert.AreEqual(originalRendererEnabled[renderer],renderer.enabled,"Restore authored renderer visibility.");
            foreach(var collider in block.GetComponentsInChildren<Collider>(true))
            {
                bool expected;
                Assert.IsTrue(originalColliderEnabled.TryGetValue(collider,out expected),"Every collider must have a captured authored state.");
                Assert.AreEqual(expected,collider.enabled,"Dynamic blocks must restore the authored state of "+collider.GetType().Name+".");
            }
        }
        private IEnumerator WaitForCrossing()
        {
            float deadline=Time.realtimeSinceStartup+10f;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);
        }
        private static void AssertHullUnchanged(Vector2[] expected,Vector2[] actual)
        {
            Assert.AreEqual(expected.Length,actual.Length);
            for(int i=0;i<expected.Length;i++) Assert.Less(Vector2.Distance(expected[i],actual[i]),.0001f);
        }
        [UnityTest] public IEnumerator ConfirmedStorageHidesTheRoomObjectButKeepsItsStablePreviewAndPublishedShape()
        {
            Begin(square,new Vector2Int(0,1));Assert.IsTrue(session.projection.UpdatePreview());
            Vector2[] expected=session.projection.GetCandidateHull(square.blockId);
            Vector3 pose=square.transform.position;Quaternion rotation=square.transform.rotation;
            Assert.IsTrue(user.ConfirmPlacement());AssertStored(square);
            session.Notify();square.GetComponent<LabInteractable>().Refresh();AssertStored(square);
            Assert.IsTrue(session.projection.UpdatePreview());
            AssertHullUnchanged(expected,session.projection.GetCandidateHull(square.blockId));
            var preview=session.projection.GetPreview(square.blockId);Assert.IsNotNull(preview);
            Assert.IsTrue(preview.GetComponent<Renderer>().enabled);Assert.IsFalse(preview.solid.enabled);
            yield return new WaitForSeconds(.12f);
            Assert.Less(Vector3.Distance(pose,square.transform.position),.001f);
            Assert.Less(Quaternion.Angle(rotation,square.transform.rotation),.001f);
            session.EnterSide();yield return WaitForCrossing();AssertStored(square);
            var platform=session.projection.GetPlatform(square.blockId,LifeAge.Child);
            Assert.IsNotNull(platform);Assert.IsTrue(platform.HasSnapshot);Assert.IsTrue(platform.solid.enabled);
            Assert.AreSame(platform.meshFilter.sharedMesh,platform.solid.sharedMesh);
            var vertices=platform.meshFilter.sharedMesh.vertices;Assert.AreEqual(expected.Length*2,vertices.Length);
            for(int i=0;i<expected.Length;i++)
            {
                Vector3 world=platform.meshFilter.transform.TransformPoint(vertices[i]);
                Assert.Less(Vector2.Distance(expected[i],new Vector2(world.x,world.y)),.001f);
            }
        }
        [UnityTest] public IEnumerator RoomReturnEjectsEveryStoredBlockOutwardWithoutPenetratingTheMirrorOrPlayer()
        {
            Store(square,new Vector2Int(0,1));Store(triangle,new Vector2Int(2,1));
            session.EnterSide();yield return WaitForCrossing();AssertStored(square);AssertStored(triangle);
            var platforms=session.projection.GetPlatforms(LifeAge.Child).ToArray();Assert.AreEqual(2,platforms.Length);
            session.EnterRoom();Assert.IsTrue(session.IsTransitioning);AssertStored(square);AssertStored(triangle);
            yield return WaitForCrossing();Assert.AreEqual(WorldMode.Room,session.State.Mode);
            foreach(var platform in platforms) {Assert.IsFalse(platform.HasSnapshot);Assert.IsFalse(platform.solid.enabled);}
            Vector3 outward=-session.projection.mirrorSurface.forward;
            Collider[] avoid=session.projection.mirrorSurface.parent.GetComponentsInChildren<Collider>(true)
                .Where(c=>c.enabled && !c.isTrigger).Concat(new[]{session.room.GetComponent<CharacterController>()}).ToArray();
            foreach(var block in new[]{square,triangle})
            {
                AssertVisibleDynamic(block);
                Assert.Greater(Vector3.Dot(block.Body.linearVelocity,outward),.1f,"The block must emit from the mirror, not merely resume falling.");
                Assert.Greater(Vector3.Dot(block.transform.position-session.projection.mirrorSurface.position,outward),.1f);
                foreach(var own in block.GetComponentsInChildren<Collider>().Where(c=>c.enabled && !c.isTrigger))
                foreach(var other in avoid)
                {
                    Vector3 direction;float distance;
                    bool overlaps=Physics.ComputePenetration(own,own.transform.position,own.transform.rotation,
                        other,other.transform.position,other.transform.rotation,out direction,out distance);
                    Assert.IsFalse(overlaps && distance>.003f,"Ejection must start clear of "+other.name);
                }
            }
            Vector3 a=square.transform.position,b=triangle.transform.position;
            yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();
            Assert.Greater(Vector3.Dot(square.transform.position-a,outward),.01f);
            Assert.Greater(Vector3.Dot(triangle.transform.position-b,outward),.01f);
            AssertVisibleDynamic(square);AssertVisibleDynamic(triangle);
        }
        [UnityTest] public IEnumerator RepickingCancellationAndPuzzleResetRestoreStoredBlocksWithoutErasingProgress()
        {
            Store(square,new Vector2Int(0,1));square.transform.rotation=Quaternion.Euler(20,30,40);Assert.IsTrue(user.PickUp(square.GetComponent<LabInteractable>()));
            Assert.IsFalse(square.IsStoredInMirror);Assert.AreEqual(CarryableBlockState.Held,square.State);
            Assert.IsTrue(square.GetComponentsInChildren<Renderer>(true).All(r=>r.enabled));
            Assert.IsTrue(square.GetComponentsInChildren<Collider>(true).All(c=>!c.enabled),"Carrying is visible but still non-colliding.");
            session.projection.UpdatePreview();Assert.AreEqual(0,session.projection.GetCandidateHull(square.blockId).Length);
            user.CancelPlacement();AssertVisibleDynamic(square);Assert.Less(Quaternion.Angle(square.HomeRotation,square.transform.rotation),.001f);
            Assert.Less(Vector3.Distance(square.HomePosition,square.transform.position),.001f);
            Store(square,new Vector2Int(0,1));
            Assert.IsTrue(session.projection.PrepareEntry());session.projection.CommitEntry();
            var platform=session.projection.GetPlatform(square.blockId,LifeAge.Child);Assert.IsNotNull(platform);Assert.IsTrue(platform.HasSnapshot);
            Assert.IsTrue(session.State.Acquire("stored_reset_keep"));Assert.IsTrue(session.State.Deliver("stored_reset_keep"));
            session.State.GrowthNodes.Add("stored_growth_keep");session.State.CompletedPuzzles.Add("stored_completed_keep");
            session.checkpoints.SetCheckpoint(new Vector3(-3,.06f,PlaneZ),"level1_blocks");
            session.checkpoints.ResetCurrentPuzzle();AssertVisibleDynamic(square);
            Assert.Less(Vector3.Distance(square.HomePosition,square.transform.position),.001f);
            Assert.IsFalse(platform.HasSnapshot);Assert.IsFalse(platform.solid.enabled);
            Assert.AreEqual(ItemStatus.Delivered,session.State.Item("stored_reset_keep"));
            Assert.Contains("stored_growth_keep",session.State.GrowthNodes.ToArray());
            Assert.Contains("stored_completed_keep",session.State.CompletedPuzzles.ToArray());
            Assert.IsFalse(user.IsHolding);Assert.IsFalse(grid.IsActive);yield return null;
        }
        [UnityTest] public IEnumerator HiddenStoredSourcesStillRejectAnotherPieceInTheirCellButAllowTouchingAdjacentCells()
        {
            Store(square,new Vector2Int(0,1));Assert.IsTrue(session.projection.UpdatePreview());
            Vector2[] existing=session.projection.GetCandidateHull(square.blockId);
            Begin(triangle,new Vector2Int(0,1));Assert.IsFalse(grid.CanConfirm());
            Assert.IsFalse(user.ConfirmPlacement());AssertStored(square);
            Assert.IsTrue(user.IsHolding);Assert.IsTrue(grid.IsActive);Assert.IsFalse(triangle.IsStoredInMirror);
            AssertHullUnchanged(existing,session.projection.GetCandidateHull(square.blockId));
            MoveTo(new Vector2Int(1,1));Assert.IsTrue(grid.CanConfirm(),"Touching the existing silhouette edge must remain legal.");
            Assert.IsTrue(user.ConfirmPlacement());AssertStored(square);AssertStored(triangle);
            Assert.IsTrue(session.projection.UpdatePreview());Assert.AreEqual(2,session.projection.CandidateCount);
            yield return null;
        }
    }
}
