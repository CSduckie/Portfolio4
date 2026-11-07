using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace MirrorOfLife.Tests
{
    // Focused safe-respawn fixture: production Level1 actor, profile, terrain and stage spawn,
    // plus production convex projected collision. Gravity and crossing are tested separately.
    public sealed class SafeRespawnRegressionPlayTests
    {
        private GameSession session;
        private LevelOneController level;
        private ProjectedPlatform block;
        private Transform safePoint;
        private GameObject fixture,referenceObject;
        private CapsuleCollider reference;
        private CharacterController actor;
        private Vector3 checkpoint;
        private const float Step=.02f;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null;yield return null;
            session=Object.FindFirstObjectByType<GameSession>();
            level=Object.FindFirstObjectByType<LevelOneController>();
            Assert.IsNotNull(session);Assert.IsNotNull(level);
            Assert.AreEqual(LifeAge.Child,session.State.Age);
            session.room.enabled=false;session.side.enabled=false;
            session.presentation.enabled=false;session.projection.enabled=false;
            foreach(var legacy in level.GetComponentsInChildren<ProgressMarker>(true))
                if(legacy.kind==MarkerKind.Checkpoint) legacy.enabled=false;
            foreach(var point in level.GetComponentsInChildren<CheckpointPoint>(true)) point.enabled=false;
            var root=level.transform.Find("Checkpoint_BubbleIslands");
            Assert.IsNotNull(root);
            var current=root.GetComponent<CheckpointPoint>();
            var former=root.GetComponent<ProgressMarker>();
            safePoint=current!=null ? current.respawnPoint : former.checkpoint;
            Assert.IsNotNull(safePoint);
            checkpoint=safePoint.position;
            Assert.Less(Vector3.Distance(checkpoint,new Vector3(261,1.06f,40)),.003f);
            Assert.AreSame(level.spawn,session.checkpoints.stageSpawns[(int)session.State.Age]);
            Assert.AreEqual(checkpoint.z,level.spawn.position.z,.0001f);
            fixture=new GameObject("SafeRespawn_ConvexFixture");
            var platformObject=new GameObject("ConfirmedSquare_RespawnFixture",typeof(ProjectedPlatform));
            platformObject.transform.SetParent(fixture.transform);
            platformObject.transform.position=new Vector3(261.5f,1.5f,40);
            block=platformObject.GetComponent<ProjectedPlatform>();block.puzzleId="level1_blocks";
            block.Configure(new[]{new Vector2(261,1),new Vector2(262,1),
                new Vector2(262,2),new Vector2(261,2)},40,.6f,true);
            Assert.IsTrue(block.HasSnapshot);Assert.IsTrue(block.solid.enabled);
            actor=session.side.GetComponent<CharacterController>();
            Assert.AreEqual(.20f,actor.radius,.001f);
            referenceObject=new GameObject("SafeRespawn_FullCapsuleReference",typeof(CapsuleCollider));
            referenceObject.layer=2;referenceObject.transform.position=new Vector3(0,-10000,0);
            reference=referenceObject.GetComponent<CapsuleCollider>();
            reference.isTrigger=true;reference.center=Vector3.zero;reference.direction=1;
            Physics.SyncTransforms();
            Bounds bounds=actor.bounds;Vector3 scale=actor.transform.lossyScale;
            reference.height=bounds.size.y;
            reference.radius=Mathf.Min(bounds.extents.y,
                actor.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z)));
            reference.enabled=false;
            session.CompleteTransition(WorldMode.Side);Assert.IsTrue(session.SideInputActive);
            session.checkpoints.SetCheckpoint(checkpoint,"level1_blocks");
            Assert.IsTrue(session.State.Acquire("safe_respawn_keep"));
            Assert.IsTrue(session.State.Deliver("safe_respawn_keep"));
            session.State.CompletedPuzzles.Add("safe_respawn_completed_keep");
            session.State.GrowthNodes.Add("safe_respawn_growth_keep");
            session.side.Teleport(new Vector3(251,1.06f,40));
            Physics.SyncTransforms();yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(reference!=null) reference.enabled=false;
            if(referenceObject!=null) Object.Destroy(referenceObject);
            if(fixture!=null) Object.Destroy(fixture);
            yield return null;
        }
        private Collider Box(string name,Vector3 minimum,Vector3 maximum)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;
            go.transform.SetParent(fixture.transform);
            go.transform.position=(minimum+maximum)*.5f;
            go.transform.localScale=maximum-minimum;Physics.SyncTransforms();
            return go.GetComponent<Collider>();
        }
        private bool Overlaps(Collider solid,Vector3 feet,out float penetration)
        {
            Vector3 centre=actor.bounds.center+(feet-session.side.transform.position);
            reference.enabled=true;
            try
            {
                Physics.SyncTransforms();Vector3 direction;
                bool hasDirection=Physics.ComputePenetration(solid,solid.transform.position,solid.transform.rotation,
                    reference,centre,Quaternion.identity,out direction,out penetration);
                if(!hasDirection) penetration=0;
                float half=reference.height*.5f-reference.radius;
                // Query the capsule itself: an absent penetration vector is not proof of empty space.
                return Physics.OverlapCapsule(centre+Vector3.up*half,centre-Vector3.up*half,
                    reference.radius-.003f,Physics.AllLayers,QueryTriggerInteraction.Ignore).Contains(solid);
            }
            finally {reference.enabled=false;}
        }
        private void AssertPreserved(Mesh originalShape)
        {
            Assert.Less(Vector3.Distance(checkpoint,session.checkpoints.CurrentPosition),.0001f);
            Assert.Less(Vector3.Distance(checkpoint,safePoint.position),.0001f);
            Assert.AreEqual("level1_blocks",session.checkpoints.CurrentPuzzle);
            Assert.AreEqual(ItemStatus.Delivered,session.State.Item("safe_respawn_keep"));
            Assert.IsTrue(session.State.CompletedPuzzles.Contains("safe_respawn_completed_keep"));
            Assert.IsTrue(session.State.GrowthNodes.Contains("safe_respawn_growth_keep"));
            Assert.IsTrue(block.HasSnapshot);Assert.IsTrue(block.solid.enabled);
            Assert.AreSame(originalShape,block.solid.sharedMesh,
                "Safety must retain the existing projection, not destroy/rebuild it.");
        }
        private IEnumerator AssertNoQueryLeak()
        {
            yield return null;
            Assert.IsFalse(Resources.FindObjectsOfTypeAll<GameObject>()
                .Any(go=>go!=null && go.name=="RespawnCapsuleQuery_Runtime"),
                "Every temporary respawn query must be disabled and destroyed after the call.");
        }
        [UnityTest] public IEnumerator ObstructedCheckpointUnderLowRoofUsesNearbyGroundWithoutTeleportingOntoRoof()
        {
            var roof=Box("LowRoof",new Vector3(260.8f,2.20f,39),new Vector3(262.2f,2.35f,41));
            float depth;
            Assert.IsTrue(Overlaps(block.solid,checkpoint,out depth),"Obstruction fixture: shapeHeight="+reference.height+", radius="+reference.radius+", actorBounds="+actor.bounds+", cubeBounds="+block.solid.bounds+", snapshot="+block.HasSnapshot+", safe="+checkpoint+", depth="+depth);
            Assert.IsTrue(Overlaps(roof,checkpoint,out depth),
                "The authored full capsule already reaches this roof; there is no standing space above the block.");
            Mesh shape=block.solid.sharedMesh;int count=session.checkpoints.RespawnCount;
            session.checkpoints.Respawn("Low-roof respawn regression");
            Assert.AreEqual(count+1,session.checkpoints.RespawnCount);
            Vector3 actual=session.side.transform.position;
            Assert.AreEqual(checkpoint.z,actual.z,.0001f);
            Assert.AreEqual(260.75f,actual.x,.003f,"The compact capsule fits the nearest quarter-unit column left of the obstruction.");
            Assert.AreEqual(1f,actual.y,.12f,"Use the real island, not the ceiling roof.");
            Assert.IsFalse(Overlaps(block.solid,actual,out depth));
            Assert.IsFalse(Overlaps(roof,actual,out depth));
            AssertPreserved(shape);
            for(int i=0;i<20;i++) {session.side.Tick(0,false,Step);yield return null;}
            Assert.IsTrue(session.side.Grounded);
            Assert.AreSame(level.transform.Find("Section_02/BubbleIsland_02").GetComponent<Collider>(),
                session.side.SupportCollider,"The actual island must support the fallback pose.");
            Assert.AreEqual(count+1,session.checkpoints.RespawnCount);
            AssertPreserved(shape);yield return AssertNoQueryLeak();
        }
        [UnityTest] public IEnumerator FullySealedCheckpointFromVoidReturnsToSamePlaneStageStartOnceAndKeepsSavedCheckpoint()
        {
            var seal=Box("SealedSearchWindow",new Vector3(256.5f,-10,39),new Vector3(265.5f,18,41));
            float depth;Assert.IsTrue(Overlaps(seal,checkpoint,out depth));
            Vector3 start=session.checkpoints.stageSpawns[(int)session.State.Age].position;
            Assert.AreEqual(checkpoint.z,start.z,.0001f);
            Assert.IsFalse(Overlaps(seal,start,out depth),"The real authored stage start remains safe.");
            Mesh shape=block.solid.sharedMesh;int count=session.checkpoints.RespawnCount;
            // Exercise the real out-of-bounds caller. A failed checkpoint alone must
            // not leave Jay below the map and repeat Respawn on every following Tick.
            session.side.Teleport(new Vector3(251,session.tuning.outOfBoundsY-2f,checkpoint.z));
            session.side.Tick(0,false,Step);
            Assert.AreEqual(count+1,session.checkpoints.RespawnCount);
            Assert.Less(Vector3.Distance(start,session.side.transform.position),.0001f,
                "Exhausting the local search must resolve the safe same-plane stage start.");
            StringAssert.Contains("blocked",session.Message);
            Assert.IsFalse(Overlaps(seal,session.side.transform.position,out depth));
            Assert.IsFalse(Overlaps(block.solid,session.side.transform.position,out depth));
            AssertPreserved(shape);
            for(int i=0;i<20;i++) {session.side.Tick(0,false,Step);yield return null;}
            Assert.IsTrue(session.side.Grounded);
            Assert.Greater(session.side.transform.position.y,session.tuning.outOfBoundsY);
            Assert.AreEqual(count+1,session.checkpoints.RespawnCount,"A safe fallback must stop the void respawn loop.");
            AssertPreserved(shape);yield return AssertNoQueryLeak();
        }
    }
}
