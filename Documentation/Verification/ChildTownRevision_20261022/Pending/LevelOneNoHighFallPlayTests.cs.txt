using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class LevelOneNoHighFallPlayTests
    {
        private const float CenterX=1000f,PlaneZ=120f,Step=.02f;
        private GameSession session;
        private GameObject fixture;
        private bool roomEnabled,sideEnabled,presentationEnabled,interactorEnabled;
        private Vector3 originalSidePosition;
        private WorldMode originalMode;

        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null;yield return null;
            session=Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            Assert.AreEqual(LifeAge.Child,session.State.Age);
            Assert.AreEqual("GameTuning_Level01",session.tuning.name);
            Assert.AreEqual("Age_Child_Level01",session.Profile.name);
            Assert.IsFalse(session.Profile.HasFallLimit,"Only the Level1 child profile should disable high-fall respawning.");
            Assert.AreEqual(0,session.Profile.AllowedJumps);
            roomEnabled=session.room.enabled;sideEnabled=session.side.enabled;
            presentationEnabled=session.presentation.enabled;
            interactorEnabled=session.checkpoints.interactor.enabled;
            originalSidePosition=session.side.transform.position;originalMode=session.State.Mode;
            session.room.enabled=false;session.side.enabled=false;session.presentation.enabled=false;
            session.checkpoints.interactor.enabled=false;
            // Manual Tick controls the actual motor clock; no keyboard input or automatic SideMotor.Update participates.
            session.State.Mode=WorldMode.Side;
            fixture=new GameObject("LevelOneNoHighFall_IsolatedFloor");
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name="ExplicitSafeLandingFloor";floor.layer=0;
            floor.transform.SetParent(fixture.transform,false);
            floor.transform.position=new Vector3(CenterX,-.5f,PlaneZ);
            floor.transform.localScale=new Vector3(16f,1f,6f);
            Physics.SyncTransforms();
            session.checkpoints.SetCheckpoint(new Vector3(CenterX-3f,.06f,PlaneZ),"level1_blocks");
            yield return null;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(session!=null && fixture!=null)
            {
                session.side.Teleport(originalSidePosition);
                session.State.Mode=originalMode;
                session.room.enabled=roomEnabled;session.side.enabled=sideEnabled;
                session.presentation.enabled=presentationEnabled;
                session.checkpoints.interactor.enabled=interactorEnabled;
            }
            if(fixture!=null) Object.Destroy(fixture);
            yield return null;
        }

        [UnityTest] public IEnumerator ChildHighLandingInLevelOneDoesNotRespawnOrGrantAJump()
        {
            int before=session.checkpoints.RespawnCount;
            Vector3 checkpoint=session.checkpoints.CurrentPosition;
            session.side.Teleport(new Vector3(CenterX,6f,PlaneZ));
            bool landed=false;float largestDrop=0f;
            for(int frame=0;frame<200;frame++)
            {
                session.side.Tick(0f,false,Step);
                largestDrop=Mathf.Max(largestDrop,session.side.LastLandingDrop);
                if(session.side.Grounded) {landed=true;break;}
            }
            Assert.IsTrue(landed,"The real CharacterController must land on the explicit floor.");
            Assert.Greater(largestDrop,session.Profile.safeDrop+2f,"Exercise a landing well beyond the old 1.5m test value.");
            Assert.AreEqual(before,session.checkpoints.RespawnCount,"A valid Level1 child landing must not restore the checkpoint.");
            Assert.AreEqual(CenterX,session.side.transform.position.x,.01f);
            Assert.AreEqual(0f,session.side.transform.position.y,.15f);
            Assert.Greater(Vector3.Distance(checkpoint,session.side.transform.position),2f);
            Assert.AreEqual(0,session.side.Air.JumpsUsed);
            Assert.AreEqual(0,session.Profile.AllowedJumps);
            Assert.IsFalse(session.Profile.HasFallLimit);
            yield return null;
        }

        [UnityTest] public IEnumerator FallingOutOfTheMapStillRestoresTheLatestSafeCheckpoint()
        {
            Vector3 earlier=new Vector3(CenterX-3f,.06f,PlaneZ);
            Vector3 latest=new Vector3(CenterX+3f,.06f,PlaneZ);
            session.checkpoints.SetCheckpoint(earlier,"level1_blocks");
            session.checkpoints.SetCheckpoint(latest,"level1_blocks");
            Assert.Less(Vector3.Distance(latest,session.checkpoints.CurrentPosition),.0001f);
            int before=session.checkpoints.RespawnCount;
            // Outside the floor footprint and already below the real level's out-of-bounds threshold.
            session.side.Teleport(new Vector3(CenterX+12f,session.tuning.outOfBoundsY-.5f,PlaneZ));
            session.side.Tick(0f,false,Step);
            Assert.AreEqual(before+1,session.checkpoints.RespawnCount);
            Assert.Less(Vector3.Distance(latest,session.side.transform.position),.15f,
                "The newest safe checkpoint is used, rather than an older point or the stage start.");
            Assert.Greater(Vector3.Distance(earlier,session.side.transform.position),5f);
            Assert.Less(Vector3.Distance(latest,session.checkpoints.CurrentPosition),.0001f);
            for(int frame=0;frame<8;frame++) session.side.Tick(0f,false,Step);
            Assert.AreEqual(before+1,session.checkpoints.RespawnCount,"Returning to safe ground must not create a respawn loop.");
            Assert.IsFalse(session.Profile.HasFallLimit);
            yield return null;
        }
    }
}
