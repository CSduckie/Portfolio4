using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace MirrorOfLife.Tests
{
    // Keeps the real route, supply block, projection, gravity, grid, actor capsule and authored SafePosition.
    public sealed class LevelOneCheckpointObstructionRegressionPlayTests
    {
        private GameSession session;
        private LevelOneController level;
        private RoomInteractor user;
        private MirrorGridPlacement grid;
        private CheckpointPoint point;
        private CarryableBlock triangle;
        private CapsuleCollider reference;
        private GameObject referenceObject;
        private const float Step=.02f;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null;yield return null;
            session=Object.FindFirstObjectByType<GameSession>();
            level=Object.FindFirstObjectByType<LevelOneController>();
            Assert.IsNotNull(session);Assert.IsNotNull(level);
            user=session.checkpoints.interactor;grid=user.gridPlacement;
            Assert.IsNotNull(grid);Assert.IsTrue(grid.isActiveAndEnabled);
            Assert.IsTrue(session.projection.confirmedPlatformsUseGravity);
            session.room.enabled=false;session.side.enabled=false;
            grid.animatePlacementEntry=false;
            var checkpointRoot=level.transform.Find("Checkpoint_BubbleIslands");
            Assert.IsNotNull(checkpointRoot);
            point=checkpointRoot.GetComponent<CheckpointPoint>();
            Assert.IsNotNull(point,"The production checkpoint must use the reusable grounded component.");
            var legacy=checkpointRoot.GetComponent<ProgressMarker>();
            Assert.IsTrue(legacy==null || !legacy.enabled);
            point.enabled=false; // Activate only after the actual capsule has settled on the ramp.
            Assert.Less(Vector3.Distance(point.RespawnPosition,new Vector3(261,1.06f,40)),.003f,
                "This diagnostic targets the original island checkpoint, without moving its safe child.");
            triangle=session.projection.blocks.SingleOrDefault(block=>block!=null && block.blockId=="ramp_4");
            Assert.IsNotNull(triangle,"The authored ramp_4 supply block must exist uniquely.");
            var rampCollider=triangle.GetComponent<MeshCollider>();
            Assert.IsNotNull(rampCollider,"The selected triangle must retain its production MeshCollider.");
            Assert.IsTrue(rampCollider.enabled && rampCollider.convex && rampCollider.sharedMesh!=null,
                "The selected triangle must use its active, convex production mesh.");
            var actor=session.side.GetComponent<CharacterController>();
            Assert.AreEqual(.25f,actor.radius,.001f);
            referenceObject=new GameObject("CheckpointCapsuleContact_Reference",typeof(CapsuleCollider));
            referenceObject.layer=2;referenceObject.transform.position=new Vector3(0,-10000,0);
            reference=referenceObject.GetComponent<CapsuleCollider>();
            reference.isTrigger=true;reference.center=Vector3.zero;reference.direction=1;
            Physics.SyncTransforms();
            Bounds bounds=actor.bounds;Vector3 scale=actor.transform.lossyScale;
            reference.height=bounds.size.y;
            reference.radius=Mathf.Min(bounds.extents.y,
                actor.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z)));
            reference.enabled=false;
            // Jay is kept outside both the new hull and the checkpoint while placing.
            session.side.Teleport(new Vector3(259.3f,1.06f,40));
            FaceMirror();session.presentation.SyncMirrorView();Physics.SyncTransforms();
            yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(reference!=null) reference.enabled=false;
            if(referenceObject!=null) Object.Destroy(referenceObject);
            if(session!=null)
            {
                if(session.IsTransitioning) session.transition.enabled=false;
                if(user!=null) user.CancelPlacement();
                session.projection.ClearOnRoomReturn();
            }
            yield return null;
        }
        private void FaceMirror()
        {
            var surface=session.projection.mirrorSurface;
            session.room.AdoptViewPose(surface.position-surface.forward*3f,
                Quaternion.LookRotation(surface.forward,Vector3.up));
            session.roomCamera.transform.SetPositionAndRotation(session.room.view.position,session.room.view.rotation);
        }
        private ProjectedBlockGravity StoreAtRealIsland()
        {
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            FaceMirror();Assert.IsTrue(user.PickUp(triangle.GetComponent<LabInteractable>()));
            Assert.IsTrue(user.BeginPlacement());Assert.IsTrue(grid.IsReady);
            Vector2Int target=new Vector2Int(261,1);int attempts=0;
            while(grid.Cell!=target && attempts++<100)
            {
                Vector2Int direction=grid.Cell.x!=target.x
                    ? new Vector2Int(target.x>grid.Cell.x?1:-1,0)
                    : new Vector2Int(0,target.y>grid.Cell.y?1:-1);
                Assert.IsTrue(grid.TryMove(direction),"The real island cell must fit the mirror view.");
            }
            Assert.AreEqual(target,grid.Cell);
            Assert.IsTrue(grid.CanConfirm(),
                "A checkpoint trigger/decor must not prevent a clear one-unit ramp from being placed.");
            Assert.IsTrue(user.ConfirmPlacement());
            var motion=session.projection.GetGravity(triangle.blockId,LifeAge.Child);
            Assert.IsNotNull(motion);Assert.IsTrue(motion.Platform.solid.enabled);
            // Deterministic gravity only; the actual production sweep and support geometry still run.
            session.projection.enabled=false;
            for(int i=0;i<100;i++) session.projection.TickGravity(Step);
            Assert.IsTrue(motion.IsSettled, "Flush ramp gravity: expired="+motion.IsExpired+", snapshot="+motion.Platform.HasSnapshot+", bounds="+motion.Platform.solid.bounds+", speed="+motion.VerticalSpeed);
            Assert.AreEqual(1f,motion.Platform.solid.bounds.min.y,.02f);
            return motion;
        }
        private bool CapsuleAtFeetOverlaps(Collider solid,Vector3 feet,out float penetration)
        {
            var actor=session.side.GetComponent<CharacterController>();
            Vector3 centre=actor.bounds.center+(feet-session.side.transform.position);
            reference.enabled=true;
            try
            {
                Physics.SyncTransforms();Vector3 direction;
                bool overlaps=Physics.ComputePenetration(solid,solid.transform.position,solid.transform.rotation,
                    reference,centre,Quaternion.identity,out direction,out penetration);
                return overlaps && penetration>.003f;
            }
            finally { reference.enabled=false; }
        }
        private IEnumerator WaitForCrossing()
        {
            float deadline=Time.realtimeSinceStartup+8f;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);Assert.AreEqual(WorldMode.Side,session.State.Mode);
        }
        [UnityTest] public IEnumerator GroundedOnConfirmedRampMustNotRespawnInsideThatRampAtAuthoredCheckpoint()
        {
            var motion=StoreAtRealIsland();var solid=motion.Platform.solid;
            float occupiedDepth;
            Assert.IsTrue(CapsuleAtFeetOverlaps(solid,point.RespawnPosition,out occupiedDepth),
                "Precondition: the real full capsule at the configured island SafePosition intersects the placed ramp.");
            Assert.Greater(occupiedDepth,.003f);
            FaceMirror();session.EnterSide();yield return WaitForCrossing();
            int initialRespawns=session.checkpoints.RespawnCount;
            session.side.Teleport(new Vector3(261.45f,2.2f,40));
            for(int i=0;i<80 && !session.side.Grounded;i++)
            {
                session.side.Tick(0,false,Step);
                Physics.SyncTransforms();
            }
            Assert.AreEqual(initialRespawns,session.checkpoints.RespawnCount,
                "The short landing on the ramp must not trigger the child's unsafe-fall rule.");
            Assert.IsTrue(session.side.Grounded);
            Assert.AreSame(solid,session.side.SupportCollider,
                "The checkpoint is reached while standing on the actual confirmed projection, not the original island.");
            point.enabled=true;
            Assert.IsTrue(point.ContainsPlayer(session));
            Assert.IsTrue(point.TryActivate(session));
            Assert.IsTrue(point.IsActivated);
            Assert.Less(Vector3.Distance(point.RespawnPosition,session.checkpoints.CurrentPosition),.0001f,
                "Checkpoint activation currently saves its configured child even though Jay stood higher on the ramp.");
            point.enabled=false;
            session.side.Teleport(new Vector3(263.5f,.06f,40));
            session.checkpoints.Respawn("Level1 occupied-checkpoint diagnostic");
            Assert.AreEqual(initialRespawns+1,session.checkpoints.RespawnCount);
            Assert.IsTrue(motion.Platform.HasSnapshot);Assert.IsTrue(solid.enabled);
            Assert.AreSame(motion,session.projection.GetGravity(triangle.blockId,LifeAge.Child),
                "Respawn must preserve confirmed blocks rather than clear the puzzle to manufacture a safe result.");
            float immediateDepth;
            bool immediateOverlap=CapsuleAtFeetOverlaps(solid,session.side.transform.position,out immediateDepth);
            Vector3 immediatePose=session.side.transform.position;
            // Observe native CharacterController recovery separately. Do not claim a persistent
            // softlock merely because Teleport initially embedded its capsule.
            for(int i=0;i<20;i++) {session.side.Tick(0,false,Step);yield return null;}
            float laterDepth;
            bool laterOverlap=CapsuleAtFeetOverlaps(solid,session.side.transform.position,out laterDepth);
            Debug.Log("Level1 checkpoint obstruction: configured="+point.RespawnPosition+
                ", occupiedDepth="+occupiedDepth.ToString("F5")+
                ", immediatePose="+immediatePose+", immediateOverlap="+immediateOverlap+
                ", immediateDepth="+immediateDepth.ToString("F5")+
                ", after20Ticks="+session.side.transform.position+
                ", laterOverlap="+laterOverlap+", laterDepth="+laterDepth.ToString("F5"));
            Assert.IsFalse(immediateOverlap,
                "Respawn must choose a clear capsule pose before enabling it; the configured SafePosition is obstructed by a legal ramp. "+
                "Later native recovery="+(!laterOverlap)+", immediate penetration="+immediateDepth.ToString("F5"));
            // Native movement can use the CharacterController skin margin after the safe teleport.
            Assert.LessOrEqual(laterDepth,session.side.GetComponent<CharacterController>().skinWidth+.003f);
            Assert.AreEqual(initialRespawns+1,session.checkpoints.RespawnCount);
        }
    }
}
