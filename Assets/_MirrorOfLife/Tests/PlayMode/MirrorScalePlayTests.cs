using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace MirrorOfLife.Tests
{
    public sealed class MirrorScalePlayTests
    {
        private GameSession session;
        private Transform mirrorRoot;
        private Vector3 originalScale;
        private GameTuning originalTuning,temporaryTuning;
        private RoomInteractor user;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");yield return null;
            session=Object.FindFirstObjectByType<GameSession>();Assert.IsNotNull(session);
            user=session.checkpoints.interactor;
            // Mirror cropping and source remapping are isolated from confirmed-platform movement, covered in ProjectedGravityPlayTests.
            session.projection.confirmedPlatformsUseGravity=false;
            // These fixtures verify the original arbitrary-rotation projection geometry.
            // Unit-grid input and collision rules have their own GridPlacementPlayTests.
            // Physical-to-projected toy calibration is covered independently in MirrorCalibrationTests.
            session.projection.blockGeometryScale=1f;
            if(user.gridPlacement!=null) { user.gridPlacement.enabled=false;user.gridPlacement=null; }
            session.room.enabled=false;user.enabled=false;session.presentation.enabled=false;
            mirrorRoot=session.projection.mirrorSurface.parent;Assert.IsNotNull(mirrorRoot);
            originalScale=mirrorRoot.localScale;
            originalTuning=session.tuning;temporaryTuning=Object.Instantiate(originalTuning);session.tuning=temporaryTuning;
            temporaryTuning.mirrorAlignSeconds=0.08f;temporaryTuning.mirrorTravelSeconds=0.3f;temporaryTuning.mirrorRevealSeconds=0.06f;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(mirrorRoot!=null) mirrorRoot.localScale=originalScale;
            if(user!=null) user.CancelPlacement();
            if(session!=null && originalTuning!=null) session.tuning=originalTuning;
            if(temporaryTuning!=null) Object.Destroy(temporaryTuning);yield return null;
        }
        private IEnumerator WaitForCrossing()
        {
            float deadline=Time.realtimeSinceStartup+10;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);
        }
        private void AssertMappedHull(Vector2[] hull,LabInteractable prop)
        {
            Transform surface=session.projection.mirrorSurface;
            Vector2 min=new Vector2(float.PositiveInfinity,float.PositiveInfinity),max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            foreach(var filter in prop.GetComponentsInChildren<MeshFilter>())
            foreach(var vertex in filter.sharedMesh.vertices)
            {
                Vector3 p=surface.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                min=Vector2.Min(min,new Vector2(p.x,p.y));max=Vector2.Max(max,new Vector2(p.x,p.y));
            }
            min=Vector2.Max(min,Vector2.one*-0.5f);max=Vector2.Min(max,Vector2.one*0.5f);
            Rect crop=MirrorTransition.FitView(surface.lossyScale.x/surface.lossyScale.y,session.sideCamera.aspect);
            Vector2 expectedMin=crop.position+Vector2.Scale(min+Vector2.one*0.5f,crop.size);
            Vector2 expectedMax=crop.position+Vector2.Scale(max+Vector2.one*0.5f,crop.size);
            Vector2 actualMin=new Vector2(float.PositiveInfinity,float.PositiveInfinity),actualMax=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            foreach(var point in hull)
            {
                Vector3 p=session.sideCamera.WorldToViewportPoint(new Vector3(point.x,point.y,session.side.transform.position.z));
                actualMin=Vector2.Min(actualMin,new Vector2(p.x,p.y));actualMax=Vector2.Max(actualMax,new Vector2(p.x,p.y));
                Assert.GreaterOrEqual(p.x,crop.xMin-0.002f);Assert.LessOrEqual(p.x,crop.xMax+0.002f);
                Assert.GreaterOrEqual(p.y,crop.yMin-0.002f);Assert.LessOrEqual(p.y,crop.yMax+0.002f);
            }
            Assert.Less(Vector2.Distance(expectedMin,actualMin),0.003f);Assert.Less(Vector2.Distance(expectedMax,actualMax),0.003f);
        }
        [UnityTest] public IEnumerator ScaledMirrorKeepsProjectionMappingAndUnfoldedImageProportions()
        {
            var surface=session.projection.mirrorSurface;
            float width=surface.lossyScale.x;
            var prop=session.projection.source;Assert.IsNotNull(prop);
            foreach(float factor in new[]{0.75f,1.25f})
            {
                mirrorRoot.localScale=new Vector3(originalScale.x*factor,originalScale.y,originalScale.z);Physics.SyncTransforms();
                Assert.AreEqual(width*factor,surface.lossyScale.x,0.003f);
                Assert.IsTrue(user.PickUp(prop));Assert.IsTrue(user.BeginPlacement());
                Vector3 position=surface.position+surface.right*surface.lossyScale.x*0.18f+surface.up*surface.lossyScale.y*0.12f-surface.forward;
                prop.transform.SetPositionAndRotation(position,surface.rotation*Quaternion.Euler(0,0,25));
                session.room.AdoptViewPose(surface.position-surface.forward*3,Quaternion.LookRotation(surface.forward,Vector3.up));
                Physics.SyncTransforms();Assert.IsTrue(user.ConfirmPlacement());
                session.presentation.SyncMirrorView();Assert.IsTrue(session.projection.UpdatePreview());Assert.AreEqual(1,session.projection.CandidateCount);
                var hull=session.projection.CandidateHull;Assert.GreaterOrEqual(hull.Length,3);AssertMappedHull(hull,prop);
                session.EnterSide();Assert.IsTrue(session.IsTransitioning);
                float deadline=Time.realtimeSinceStartup+10;
                while((!session.transition.SheetVisible || session.transition.Progress<0.55f) && Time.realtimeSinceStartup<deadline) yield return null;
                Assert.IsTrue(session.transition.SheetVisible);
                Rect frame=session.transition.SheetViewport,uv=session.transition.sheet.uvRect;
                float screenAspect=session.sideCamera.aspect*frame.width/frame.height;
                float textureAspect=session.mirrorCamera.aspect*uv.width/uv.height;
                Assert.AreEqual(screenAspect,textureAspect,0.003f,"Scaling the mirror must crop the live texture without stretching it.");
                yield return WaitForCrossing();
                Assert.AreEqual(WorldMode.Side,session.State.Mode);
                var platform=session.projection.GetPlatform(prop.GetComponent<CarryableBlock>().blockId,LifeAge.Child);
                Assert.IsNotNull(platform);Assert.IsTrue(platform.HasSnapshot);Assert.IsTrue(platform.solid.enabled);
                Assert.AreSame(platform.meshFilter.sharedMesh,platform.solid.sharedMesh);
                var vertices=platform.meshFilter.sharedMesh.vertices;Assert.AreEqual(hull.Length*2,vertices.Length);
                for(int i=0;i<hull.Length;i++)
                {
                    Vector3 p=platform.meshFilter.transform.TransformPoint(vertices[i]);
                    Assert.Less(Vector2.Distance(hull[i],new Vector2(p.x,p.y)),0.001f);
                }
                Vector3 reference=session.side.transform.position+Vector3.up*0.8f;
                Assert.Less(Vector3.Distance(session.mirrorCamera.WorldToViewportPoint(reference),session.sideCamera.WorldToViewportPoint(reference)),0.001f);
                session.EnterRoom();yield return WaitForCrossing();
                Assert.IsFalse(platform.HasSnapshot);Assert.IsFalse(platform.solid.enabled);
            }
        }
    }
}
