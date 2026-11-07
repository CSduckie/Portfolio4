using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace MirrorOfLife.Tests
{
    public sealed class SideContactPlayTests
    {
        private GameSession session;
        private GameObject fixture;
        private Mesh rampShape;
        private GameObject projectedRoute;
        private GameTuning originalTuning, seamTuning;
        private AgeProfile seamProfile;
        private const float PlaneZ=70f;
        private const float Step=0.02f;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("TestScene");
            yield return null;
            var level=Object.FindFirstObjectByType<LevelOneController>();
            if(level!=null) level.UseLegacyAcceptance();
            yield return null;
            session=Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            Assert.AreEqual(WorldMode.Room,session.State.Mode);
            Assert.IsFalse(session.SideRunning,"Manual Tick tests require the automatic side world to remain frozen.");
            fixture=new GameObject("SideContact_TestFixture");
            Box("Floor",new Vector3(0,-0.5f,PlaneZ),new Vector3(24,1,4));
            Physics.SyncTransforms();
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(originalTuning!=null && session!=null) session.tuning=originalTuning;
            if(seamTuning!=null) Object.Destroy(seamTuning);
            if(seamProfile!=null) Object.Destroy(seamProfile);
            if(fixture!=null) Object.Destroy(fixture);
            if(rampShape!=null) Object.Destroy(rampShape);
            yield return null;
        }
        private GameObject Box(string name,Vector3 position,Vector3 size)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=name; go.transform.SetParent(fixture.transform);
            go.transform.position=position; go.transform.localScale=size; go.layer=0;
            go.GetComponent<Collider>().sharedMaterial=session.side.GetComponent<CharacterController>().sharedMaterial;
            return go;
        }
        private void GrowTo(LifeAge age)
        {
            while(session.State.Age<age) Assert.IsTrue(session.Advance(session.State.Age,"contact-test-"+session.State.Age));
        }
        private void CreateRamp()
        {
            var go=new GameObject("Ramp"); go.transform.SetParent(fixture.transform);
            go.transform.position=new Vector3(0,0,PlaneZ); go.layer=0;
            rampShape=new Mesh {name="SideContact_TestRamp"};
            rampShape.vertices=new[]
            {
                new Vector3(0,-0.5f,-1.5f),new Vector3(4,-0.5f,-1.5f),
                new Vector3(4,1.2f,-1.5f),new Vector3(0,0,-1.5f),
                new Vector3(0,-0.5f,1.5f),new Vector3(4,-0.5f,1.5f),
                new Vector3(4,1.2f,1.5f),new Vector3(0,0,1.5f)
            };
            rampShape.triangles=new[]
            {
                0,2,1,0,3,2,4,5,6,4,6,7,
                0,1,5,0,5,4,1,2,6,1,6,5,
                2,3,7,2,7,6,3,0,4,3,4,7
            };
            rampShape.RecalculateNormals(); rampShape.RecalculateBounds();
            var collider=go.AddComponent<MeshCollider>(); collider.sharedMesh=rampShape; collider.convex=true;
            collider.sharedMaterial=session.side.GetComponent<CharacterController>().sharedMaterial;
            Physics.SyncTransforms();
        }
        [UnityTest] public IEnumerator ContinuousInputAgainstVerticalWallStillFallsForStudentAndAdult()
        {
            var wall=Box("Wall",new Vector3(0,3,PlaneZ),new Vector3(1,6,4));
            Physics.SyncTransforms();
            var controller=session.side.GetComponent<CharacterController>();
            foreach(var age in new[] {LifeAge.Student,LifeAge.Adult})
            {
                GrowTo(age);
                float startX=wall.GetComponent<Collider>().bounds.min.x-controller.radius+0.005f;
                session.side.Teleport(new Vector3(startX,4,PlaneZ));
                int respawns=session.checkpoints.RespawnCount;
                float previousY=session.side.transform.position.y,previousSpeed=0;
                for(int i=0;i<20;i++)
                {
                    session.side.Tick(1,false,Step);
                    Assert.IsFalse(session.side.Grounded,"A vertical wall cannot be support at mid height.");
                    Assert.LessOrEqual(session.side.transform.position.y,previousY+0.003f,"Wall pressure must not lift a falling capsule.");
                    Assert.Less(session.side.VerticalSpeed,previousSpeed,"Gravity must continue accumulating while pushing the wall.");
                    previousY=session.side.transform.position.y; previousSpeed=session.side.VerticalSpeed;
                }
                Assert.Less(session.side.transform.position.y,2.7f,"Holding toward a wall must not suspend Jay.");
                Assert.Less(session.side.transform.position.x,wall.GetComponent<Collider>().bounds.min.x-controller.radius+0.07f);
                Assert.AreEqual(4,session.side.Air.PeakFeetY,0.005f);
                Assert.IsTrue(session.side.Air.IsAirborne); Assert.AreEqual(respawns,session.checkpoints.RespawnCount);
            }
            yield return null;
        }
        [UnityTest] public IEnumerator ReleasingAndMovingAwayFromWallPreserveTheFall()
        {
            GrowTo(LifeAge.Adult);
            Box("Wall",new Vector3(0,3,PlaneZ),new Vector3(1,6,4)); Physics.SyncTransforms();
            session.side.Teleport(new Vector3(-0.745f,4,PlaneZ));
            for(int i=0;i<8;i++) session.side.Tick(1,false,Step);
            float pressedY=session.side.transform.position.y,pressedX=session.side.transform.position.x;
            for(int i=0;i<6;i++) session.side.Tick(0,false,Step);
            Assert.Less(session.side.transform.position.y,pressedY-0.25f);
            Assert.AreEqual(pressedX,session.side.transform.position.x,0.025f);
            float releasedY=session.side.transform.position.y;
            for(int i=0;i<6;i++) session.side.Tick(-1,false,Step);
            Assert.Less(session.side.transform.position.x,pressedX-0.25f,"Reverse input must release contact immediately.");
            Assert.Less(session.side.transform.position.y,releasedY-0.25f);
            Assert.IsFalse(session.side.Grounded); Assert.IsFalse(session.side.UphillBlocked);
            yield return null;
        }
        [UnityTest] public IEnumerator GroundBesideWallStaysSupportedAndAllowsWalkingAway()
        {
            GrowTo(LifeAge.Student);
            Box("Wall",new Vector3(0,3,PlaneZ),new Vector3(1,6,4)); Physics.SyncTransforms();
            session.side.Teleport(new Vector3(-1.1f,0.06f,PlaneZ));
            for(int i=0;i<30;i++) session.side.Tick(1,false,Step);
            Assert.IsTrue(session.side.Grounded);
            Assert.Less(Mathf.Abs(session.side.transform.position.y),0.12f);
            float x=session.side.transform.position.x;
            for(int i=0;i<20;i++) session.side.Tick(-1,false,Step);
            Assert.Less(session.side.transform.position.x,x-0.8f); Assert.IsTrue(session.side.Grounded);
            Assert.Less(Mathf.Abs(session.side.transform.position.y),0.12f);
            yield return null;
        }
        [UnityTest] public IEnumerator TrueGroundNormalPreservesStudentAndElderSlopeRules()
        {
            CreateRamp(); GrowTo(LifeAge.Student);
            session.side.Teleport(new Vector3(-0.7f,0.06f,PlaneZ));
            // Check support while still on the ramp. At the legacy student speed,
            // sixty fixed ticks already carry a smaller capsule past the x=4 edge.
            for(int i=0;i<60 && session.side.transform.position.x<2.5f;i++) session.side.Tick(1,false,Step);
            Assert.Greater(session.side.transform.position.x,2f);
            Assert.Greater(session.side.transform.position.y,0.65f);
            Assert.IsTrue(session.side.Grounded,"The student must remain supported halfway up the ramp.");
            GrowTo(LifeAge.Elder);
            session.side.Teleport(new Vector3(-0.7f,0.06f,PlaneZ));
            for(int i=0;i<65;i++) session.side.Tick(1,false,Step);
            float blockedX=session.side.transform.position.x;
            Assert.Less(blockedX,0.3f); Assert.IsTrue(session.side.UphillBlocked);
            session.State.Acquire("cane"); session.State.CaneEquipped=true;
            for(int i=0;i<70;i++) session.side.Tick(1,false,Step);
            Assert.Greater(session.side.transform.position.x,blockedX+1f);
            Assert.Greater(session.side.transform.position.y,0.25f);
            Assert.AreEqual(0,session.Profile.AllowedJumps);
            yield return null;
        }

        private ProjectedPlatform ProjectedSolid(string name,Vector2[] hull)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider),typeof(ProjectedPlatform));
            go.transform.SetParent(projectedRoute!=null ? projectedRoute.transform : fixture.transform,false);go.layer=0;
            var platform=go.GetComponent<ProjectedPlatform>();
            platform.Configure(hull,PlaneZ,3f,true);
            platform.solid.sharedMaterial=session.side.GetComponent<CharacterController>().sharedMaterial;
            Assert.IsTrue(platform.HasSnapshot);Assert.IsTrue(platform.solid.enabled);Assert.IsTrue(platform.solid.convex);
            Assert.AreSame(platform.meshFilter.sharedMesh,platform.solid.sharedMesh);
            return platform;
        }
        private float CreateProjectedRoute(float degrees,float noseRise=0f)
        {
            if(projectedRoute!=null) { projectedRoute.SetActive(false);Object.Destroy(projectedRoute); }
            projectedRoute=new GameObject("ProjectedRoute_"+degrees+"_"+noseRise);
            projectedRoute.transform.SetParent(fixture.transform,false);
            float height=4f*Mathf.Tan(degrees*Mathf.Deg2Rad)+noseRise;
            var up=ProjectedSolid("Projected_Ascent_"+degrees,new[]
            {
                new Vector2(0,-0.5f),new Vector2(4,-0.5f),new Vector2(4,height),new Vector2(0,noseRise)
            });
            ProjectedSolid("Projected_UpperPlatform",new[]
            {
                new Vector2(4,height-0.5f),new Vector2(7,height-0.5f),new Vector2(7,height),new Vector2(4,height)
            });
            var down=ProjectedSolid("Projected_Descent_"+degrees,new[]
            {
                new Vector2(7,-0.5f),new Vector2(11,-0.5f),new Vector2(11,noseRise),new Vector2(7,height)
            });
            Box("RightFloor",new Vector3(13,-0.5f,PlaneZ),new Vector3(4,1,4)).transform.SetParent(projectedRoute.transform,true);
            Physics.SyncTransforms();
            RaycastHit hit;
            Assert.IsTrue(up.solid.Raycast(new Ray(new Vector3(2,height+1,PlaneZ),Vector3.down),out hit,height+2));
            Assert.AreEqual(degrees,Vector3.Angle(hit.normal,Vector3.up),0.02f,"Fixture must use the real cooked projected slope.");
            Assert.AreEqual((height+noseRise)*0.5f,hit.point.y,0.003f);
            Assert.IsTrue(down.solid.Raycast(new Ray(new Vector3(9,height+1,PlaneZ),Vector3.down),out hit,height+2));
            Assert.AreEqual(degrees,Vector3.Angle(hit.normal,Vector3.up),0.02f);
            Assert.AreEqual((height+noseRise)*0.5f,hit.point.y,0.003f);
            return height;
        }
        private static float RouteHeight(float x,float height,float noseRise)
        {
            if(x<0 || x>11) return 0;
            if(x<4) return noseRise+(height-noseRise)*x/4f;
            if(x<=7) return height;
            return noseRise+(height-noseRise)*(11f-x)/4f;
        }
        private void WalkProjectedRoute(float target,float direction,float height,int respawns,string context,float noseRise=0f)
        {
            float start=session.side.transform.position.x;
            int maximumTicks=Mathf.CeilToInt(Mathf.Abs(target-start)/(session.Profile.moveSpeed*Step)*2f)+30;
            float windowStart=start;int unsupported=0;
            for(int i=0;i<maximumTicks && direction*(target-session.side.transform.position.x)>0;i++)
            {
                Vector3 before=session.side.transform.position;
                session.side.Tick(direction,false,Step);
                Vector3 after=session.side.transform.position;
                string location=context+" tick "+i+" at "+after;
                Assert.AreEqual(respawns,session.checkpoints.RespawnCount,location+": crossing a connected surface must not respawn.");
                Assert.GreaterOrEqual(direction*(after.x-before.x),-0.003f,location+": slope contact cannot push the player backward.");
                Assert.IsFalse(session.side.UphillBlocked,location+": this age is allowed to walk this slope.");
                Assert.AreEqual(0,session.side.Air.JumpsUsed,location+": no extra jump may be consumed.");
                Assert.LessOrEqual(session.side.VerticalSpeed,0.001f,location+": walking must not launch a jump.");
                float feetAboveSurface=after.y-RouteHeight(after.x,height,noseRise);
                Assert.GreaterOrEqual(feetAboveSurface,-0.12f,location+": the capsule cannot sink through a seam.");
                Assert.Less(feetAboveSurface,0.22f,location+": walking must stay against the slope, not hop over it.");
                unsupported=session.side.Grounded ? 0 : unsupported+1;
                Assert.LessOrEqual(unsupported,3,location+": slope seams must not produce a sustained fall.");
                if((i+1)%10==0)
                {
                    Assert.Greater(direction*(after.x-windowStart),session.Profile.moveSpeed*Step*10f*0.35f,
                        location+": sustained input must keep advancing across every slope and platform seam.");
                    windowStart=after.x;
                }
            }
            Assert.GreaterOrEqual(direction*(session.side.transform.position.x-target),0,context+": the complete route must be traversable.");
            for(int i=0;i<5;i++) session.side.Tick(0,false,Step);
            Assert.IsTrue(session.side.Grounded,context+": the final flat floor must support the player.");
            Assert.Less(Mathf.Abs(session.side.transform.position.y),0.12f,context);
            Assert.AreEqual(respawns,session.checkpoints.RespawnCount,context);
        }
        private IEnumerator TraverseProjectedSeams(float degrees)
        {
            foreach(var age in new[] {LifeAge.Child,LifeAge.Student,LifeAge.Adult})
            {
                GrowTo(age);
                foreach(float noseRise in new[] {0f,0.04f})
                {
                    float height=CreateProjectedRoute(degrees,noseRise);
                    session.side.Teleport(new Vector3(-1,0.06f,PlaneZ));
                    for(int i=0;i<5;i++) session.side.Tick(0,false,Step);
                    Assert.IsTrue(session.side.Grounded);
                    int respawns=session.checkpoints.RespawnCount;
                    string context=age+" "+degrees+" degree with "+noseRise+"m seam";
                    WalkProjectedRoute(12,1,height,respawns,context+" forward",noseRise);
                    WalkProjectedRoute(-1,-1,height,respawns,context+" reverse",noseRise);
                }
                yield return null;
            }
        }
        [UnityTest] public IEnumerator FifteenDegreeProjectedSlopeCrossesFloorAndPlatformSeamsWithoutStopping()
        { yield return TraverseProjectedSeams(15); }
        [UnityTest] public IEnumerator ThirtyDegreeProjectedSlopeCrossesFloorAndPlatformSeamsWithoutStopping()
        { yield return TraverseProjectedSeams(30); }
        [UnityTest] public IEnumerator ThirtyFiveDegreeProjectedSlopeCrossesFloorAndPlatformSeamsWithoutStopping()
        { yield return TraverseProjectedSeams(35); }
        [UnityTest] public IEnumerator ProjectedVerticalStepStillBlocksWalkingInsteadOfGrantingAutomaticUplift()
        {
            var step=ProjectedSolid("Projected_VerticalStep",new[]
            {
                new Vector2(0,-0.5f),new Vector2(4,-0.5f),new Vector2(4,0.6f),new Vector2(0,0.6f)
            });
            Physics.SyncTransforms();
            foreach(var age in new[] {LifeAge.Child,LifeAge.Student,LifeAge.Adult})
            {
                GrowTo(age);session.side.Teleport(new Vector3(-1,0.06f,PlaneZ));
                int respawns=session.checkpoints.RespawnCount;
                for(int i=0;i<70;i++)
                {
                    session.side.Tick(1,false,Step);
                    Assert.Less(Mathf.Abs(session.side.transform.position.y),0.12f,age+": a vertical face is not a walkable slope.");
                    Assert.AreEqual(0,session.side.Air.JumpsUsed);
                    Assert.AreEqual(respawns,session.checkpoints.RespawnCount);
                }
                float stopped=session.side.transform.position.x;
                Assert.Greater(stopped,-0.8f,age+": the player must approach the step.");
                Assert.Less(session.side.GetComponent<CharacterController>().bounds.max.x,step.solid.bounds.min.x+0.08f,
                    age+": a slope fix must not climb a genuine vertical step.");
                Assert.IsTrue(session.side.Grounded);
                for(int i=0;i<15;i++) session.side.Tick(-1,false,Step);
                Assert.Less(session.side.transform.position.x,stopped-0.3f,age+": moving away must release contact.");
            }
            yield return null;
        }
        [UnityTest] public IEnumerator ProjectedSlopeBlocksUnaidedElderButCaneAllowsBothDirections()
        {
            float height=CreateProjectedRoute(15);GrowTo(LifeAge.Elder);
            session.side.Teleport(new Vector3(-1,0.06f,PlaneZ));
            int respawns=session.checkpoints.RespawnCount;
            for(int i=0;i<80;i++) session.side.Tick(1,false,Step);
            Assert.IsFalse(session.State.CaneEquipped);Assert.IsTrue(session.side.UphillBlocked);
            Assert.Less(session.side.transform.position.x,0.12f,"The elder cannot enter an uphill projection without the cane.");
            Assert.Less(session.side.transform.position.y,0.12f);
            Assert.AreEqual(respawns,session.checkpoints.RespawnCount);Assert.AreEqual(0,session.Profile.AllowedJumps);
            Assert.IsTrue(session.State.Acquire("cane"));session.State.CaneEquipped=true;
            WalkProjectedRoute(12,1,height,respawns,"Elder with cane forward");
            WalkProjectedRoute(-1,-1,height,respawns,"Elder with cane reverse");
            Assert.IsTrue(session.State.CaneEquipped);Assert.AreEqual(0,session.side.Air.JumpsUsed);
            yield return null;
        }

        private void ConfigureElderSeamProfile()
        {
            GrowTo(LifeAge.Elder);
            originalTuning=session.tuning;
            seamTuning=Object.Instantiate(originalTuning);
            seamTuning.ages=(AgeProfile[])originalTuning.ages.Clone();
            seamProfile=Object.Instantiate(session.Profile);
            seamProfile.maxSlope=46f;
            seamTuning.ages[(int)LifeAge.Elder]=seamProfile;
            seamTuning.groundSeamHeight=.05f;
            session.tuning=seamTuning;
            session.side.ApplyProfile();
            Assert.IsTrue(session.Profile.needsCaneForUphill);
            Assert.AreEqual(0,session.Profile.AllowedJumps);
        }

        private ProjectedPlatform CreateRoofReturnSeam(float lip,bool cane)
        {
            fixture.transform.Find("Floor").gameObject.SetActive(false);
            if(projectedRoute!=null) { projectedRoute.SetActive(false);Object.Destroy(projectedRoute); }
            projectedRoute=new GameObject("RoofReturnSeam_"+lip);
            projectedRoute.transform.SetParent(fixture.transform,false);
            Box("RoofLanding",new Vector3(3,-.5f,PlaneZ),new Vector3(6,1,4))
                .transform.SetParent(projectedRoute.transform,true);
            const float degrees=33.6419f, length=10f, thickness=.18f;
            float angle=degrees*Mathf.Deg2Rad;
            Vector2 along=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            Vector2 normal=new Vector2(-along.y,along.x);
            Vector2 rightTop=new Vector2(.03f,lip), leftTop=rightTop-along*length;
            var ramp=ProjectedSolid("RotatedRoofBridge",new[]
            {
                leftTop-normal*thickness,rightTop-normal*thickness,rightTop,leftTop
            });
            Physics.SyncTransforms();
            RaycastHit endFace;
            Assert.IsTrue(ramp.solid.Raycast(new Ray(new Vector3(.035f,.6f,PlaneZ),Vector3.down),out endFace,1f));
            Assert.Greater(Vector3.Angle(endFace.normal,Vector3.up),session.Profile.maxSlope,
                "The regression must hit the actual steep rotated end face, not the walkable top.");
            Assert.Greater(endFace.normal.x,0f,"The end face points against the leftward return walk.");
            Assert.Greater(endFace.point.y,.015f,"The old ahead guard must encounter a raised end face.");
            if(lip<=session.tuning.groundSeamHeight)
                Assert.LessOrEqual(endFace.point.y,session.tuning.groundSeamHeight);
            session.State.CaneEquipped=cane;
            session.side.Teleport(new Vector3(.39f,.06f,PlaneZ));
            for(int i=0;i<5;i++) session.side.Tick(0,false,Step);
            Assert.IsTrue(session.side.Grounded);
            Assert.AreEqual("RoofLanding",session.side.SupportCollider.name);
            return ramp;
        }

        [UnityTest] public IEnumerator CaneEquippedElderCrossesSmallRotatedProjectionEndFaceWhenReturningFromRoof()
        {
            ConfigureElderSeamProfile();
            var ramp=CreateRoofReturnSeam(.035f,true);
            int respawns=session.checkpoints.RespawnCount;
            bool touchedRamp=false;
            for(int i=0;i<100 && session.side.transform.position.x>-.9f;i++)
            {
                session.side.Tick(-1,false,Step);
                touchedRamp|=session.side.SupportCollider==ramp.solid;
                Assert.IsFalse(session.side.UphillBlocked,"A .035m end-face lip is within the configured .05m grounded seam allowance.");
                Assert.AreEqual(respawns,session.checkpoints.RespawnCount);
                Assert.AreEqual(0,session.side.Air.JumpsUsed);
                Assert.LessOrEqual(session.side.VerticalSpeed,.001f);
            }
            Assert.LessOrEqual(session.side.transform.position.x,-.9f,"Sustained left input must cross the roof/bridge seam.");
            Assert.IsTrue(touchedRamp,"The actual cooked projection must carry the returning elder.");
            Assert.Less(session.side.transform.position.y,-.35f,"The actor must continue down the bridge after its end face.");
            yield return null;
        }

        [UnityTest] public IEnumerator RotatedProjectionSeamStillBlocksUnaidedElderAndAnOversizedEndFace()
        {
            ConfigureElderSeamProfile();
            foreach(float lip in new[] {.035f,.1f})
            {
                bool cane=lip>.05f;
                CreateRoofReturnSeam(lip,cane);
                int respawns=session.checkpoints.RespawnCount;
                bool blocked=false;
                for(int i=0;i<60;i++)
                {
                    session.side.Tick(-1,false,Step); blocked|=session.side.UphillBlocked;
                    Assert.AreEqual(respawns,session.checkpoints.RespawnCount);
                    Assert.AreEqual(0,session.side.Air.JumpsUsed);
                }
                Assert.IsTrue(blocked,"lip="+lip+", cane="+cane+": the ahead guard must still reject this end face.");
                Assert.Greater(session.side.transform.position.x,.15f,"The elder must remain on the roof side of the rejected seam.");
                Assert.IsTrue(session.side.Grounded);
                Assert.AreEqual(cane,session.State.CaneEquipped);
            }
            yield return null;
        }

        [UnityTest] public IEnumerator GroundedSeamAllowanceDoesNotLetCaneEquippedElderClimbAFiftyFiveDegreeProjection()
        {
            ConfigureElderSeamProfile();
            session.State.CaneEquipped=true;
            CreateProjectedRoute(55);
            session.side.Teleport(new Vector3(-.7f,.06f,PlaneZ));
            int respawns=session.checkpoints.RespawnCount;
            bool blocked=false;
            for(int i=0;i<100;i++)
            {
                session.side.Tick(1,false,Step);blocked|=session.side.UphillBlocked;
                Assert.AreEqual(respawns,session.checkpoints.RespawnCount);
                Assert.AreEqual(0,session.side.Air.JumpsUsed);
            }
            Assert.IsTrue(blocked,"The actual 55 degree face must still be rejected by the 46 degree profile.");
            Assert.Less(session.side.transform.position.x,.2f);
            Assert.Less(session.side.transform.position.y,.15f);
            Assert.IsTrue(session.side.Grounded);
            Assert.IsTrue(session.State.CaneEquipped);
            yield return null;
        }

        [UnityTest] public IEnumerator SceneUsesOneCompactCapsuleControllerAndNoFrictionMaterial()
        {
            var controller=session.side.GetComponent<CharacterController>();
            Assert.AreEqual(1,session.side.GetComponentsInChildren<CharacterController>(true).Length);
            Assert.AreEqual(1,session.side.GetComponentsInChildren<Collider>(true).Length);
            Assert.AreEqual(0,session.side.GetComponentsInChildren<CapsuleCollider>(true).Length);
            Assert.AreEqual(0,session.side.GetComponentsInChildren<Rigidbody>(true).Length);
            Assert.AreEqual(1.5f,controller.height,0.002f);
            Assert.AreEqual(.20f,controller.radius,0.002f);
            Assert.AreEqual(0,controller.center.y-controller.height*.5f,.001f,"The smaller capsule keeps the feet origin.");
            Assert.IsFalse(session.side.body.gameObject.activeInHierarchy,"The obsolete debug capsule is not the character model.");
            var visual=session.side.GetComponent<SideCharacterVisual>();
            Assert.IsNotNull(visual);
            Assert.IsTrue(visual.facingRoot.gameObject.activeInHierarchy);
            Assert.IsEmpty(visual.facingRoot.GetComponentsInChildren<Collider>(true));
            Assert.IsNotNull(controller.sharedMaterial);
            Assert.AreEqual(0,controller.sharedMaterial.staticFriction,0.0001f);
            Assert.AreEqual(0,controller.sharedMaterial.dynamicFriction,0.0001f);
            Assert.AreEqual(0,controller.sharedMaterial.bounciness,0.0001f);
            Assert.AreEqual(PhysicsMaterialCombine.Minimum,controller.sharedMaterial.frictionCombine);
            yield return null;
        }
    }
}
