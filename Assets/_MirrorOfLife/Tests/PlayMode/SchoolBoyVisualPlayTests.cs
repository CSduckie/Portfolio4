using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace MirrorOfLife.Tests
{
    public sealed class SchoolBoyVisualPlayTests
    {
        GameSession session;
        SideMotor motor;
        SideCharacterVisual visual;
        Animator animator;
        GameObject floor, wall;
        const float Step=.02f, Z=120f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level02");
            yield return null; yield return null;
            Bind();
            session.CompleteTransition(WorldMode.Side);
            floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name="SchoolBoy_TestFloor";
            floor.transform.position=new Vector3(0,-.5f,Z);
            floor.transform.localScale=new Vector3(200,1,8);
            Physics.SyncTransforms();
            motor.Teleport(new Vector3(0,.06f,Z));
            for(int i=0;i<100&&!motor.Grounded;i++) motor.Tick(0,false,Step);
            Assert.IsTrue(motor.Grounded);
            yield return WaitState("Idle");
        }
        void Bind()
        {
            session=Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            motor=session.side; visual=motor.GetComponent<SideCharacterVisual>();
            Assert.IsNotNull(visual); animator=visual.animator; Assert.IsNotNull(animator);
            motor.enabled=false;session.room.enabled=false;session.transition.enabled=false;
            session.checkpoints.interactor.enabled=false;
            if(session.sideInteractor!=null)session.sideInteractor.enabled=false;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(session!=null)
            {
                if(session.studentConsole!=null)session.studentConsole.ForceExit();
                if(session.weights!=null)session.weights.CancelHolding();
                typeof(GameSession).GetProperty("MenuOpen").SetValue(session,false);
            }
            if(floor!=null)Object.Destroy(floor);if(wall!=null)Object.Destroy(wall);
            yield return null;
        }
        IEnumerator WaitState(string state)
        {
            float end=Time.realtimeSinceStartup+3;
            do {yield return null;if(!animator.IsInTransition(0)&&animator.GetCurrentAnimatorStateInfo(0).IsName(state))yield break;}
            while(Time.realtimeSinceStartup<end);
            Assert.Fail("Animator failed to reach "+state);
        }
        IEnumerator Drive(float input,float seconds)
        {
            float end=Time.realtimeSinceStartup+seconds;
            do {motor.Tick(input,false,Step);yield return null;}while(Time.realtimeSinceStartup<end);
        }
        Transform[] Bones()
        {
            return new[]{HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.LeftUpperLeg,
                HumanBodyBones.RightUpperLeg,HumanBodyBones.LeftUpperArm,HumanBodyBones.RightUpperArm}
                .Select(animator.GetBoneTransform).ToArray();
        }
        IEnumerator AssertBoneMotion(float seconds)
        {
            var bones=Bones();var initial=bones.Select(b=>b.localRotation).ToArray();
            var actor=motor.transform.position;var model=animator.transform.localPosition;
            var rotation=motor.transform.rotation;
            float change=0,end=Time.realtimeSinceStartup+seconds;
            do
            {
                yield return null;
                for(int i=0;i<bones.Length;i++)change=Mathf.Max(change,Quaternion.Angle(initial[i],bones[i].localRotation));
                Assert.Less(Vector3.Distance(actor,motor.transform.position),.001f,"Animation moved gameplay root");
                Assert.Less(Vector3.Distance(model,animator.transform.localPosition),.001f,"Animation moved model root");
                Assert.Less(Quaternion.Angle(rotation,motor.transform.rotation),.01f);
            }while(Time.realtimeSinceStartup<end);
            Assert.Greater(change,.01f,"Humanoid bones remained static");
        }
        IEnumerator Frozen()
        {
            yield return null;yield return null;
            Assert.AreEqual(0,animator.speed);
            var bones=Bones();var initial=bones.Select(b=>b.localRotation).ToArray();
            float t=animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            yield return new WaitForSecondsRealtime(.2f);
            Assert.AreEqual(t,animator.GetCurrentAnimatorStateInfo(0).normalizedTime,.0001f);
            for(int i=0;i<bones.Length;i++)Assert.Less(Quaternion.Angle(initial[i],bones[i].localRotation),.01f);
        }
        [UnityTest] public IEnumerator AllPlayableScenesKeepCollisionAndUseRealHumanoidAssets()
        {
            foreach(var scene in new[]{"Level02","Level2Test","Level1TestScene","TestScene","Level03"})
            {
                yield return SceneManager.LoadSceneAsync(scene);yield return null;yield return null;Bind();
                var cc=motor.GetComponent<CharacterController>();
                Assert.AreEqual(1.5f,cc.height,.0001f);Assert.AreEqual(.20f,cc.radius,.0001f);
                Assert.AreEqual(.015f,cc.skinWidth,.0001f);Assert.AreEqual(new Vector3(0,.75f,0),cc.center);
                Assert.AreEqual(new Vector3(1,.8f,1),motor.transform.localScale);
                Assert.AreEqual(2,motor.gameObject.layer);
                Assert.IsTrue(animator.avatar.isValid&&animator.avatar.isHuman);
                Assert.IsFalse(animator.applyRootMotion);
                Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate,animator.cullingMode);
                Assert.IsEmpty(visual.facingRoot.GetComponentsInChildren<Collider>(true));
                var meshes=visual.facingRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Where(r=>r.enabled&&r.gameObject.activeInHierarchy).ToArray();
                string expectedModel=scene=="Level1TestScene" ? "Character_Son_01" :
                    scene=="Level03" ? "Character_Father_01" : "Character_SchoolBoy_01";
                Assert.AreEqual(1,meshes.Length);Assert.AreEqual(expectedModel,meshes[0].name,scene);
                Assert.IsTrue(meshes[0].sharedMaterials.All(m=>m!=null));
                foreach(var name in new[]{"BreathingIdle","Running","Jump","FallingIdle"})
                {
                    var clip=animator.runtimeAnimatorController.animationClips.FirstOrDefault(c=>c.name==name);
                    Assert.IsNotNull(clip);Assert.IsTrue(clip.isHumanMotion);Assert.Greater(clip.length,.05f);
                }
                foreach(var name in new[]{"Body","Head"})Assert.IsFalse(motor.transform.Find(name).gameObject.activeInHierarchy);
            }
        }
        [UnityTest] public IEnumerator ProductionStageModelsAnimateTurnAndPauseWithoutChangingGameplayBindings()
        {
            foreach(var scene in new[]{"Level1TestScene","Level02","Level03"})
            {
                yield return SceneManager.LoadSceneAsync(scene);yield return null;yield return null;Bind();
                Assert.AreSame(session,motor.session,scene);
                Assert.AreSame(motor,visual.motor,scene);
                Assert.AreSame(motor.GetComponent<SideInteractor>(),session.sideInteractor,scene);
                Assert.IsNotNull(session.sideInteractor,scene);
                Assert.AreSame(session,session.sideInteractor.session,scene);
                Assert.IsNotNull(visual.facingRoot,scene);
                Assert.IsTrue(visual.facingRoot.IsChildOf(motor.transform),scene);
                Assert.IsTrue(animator.transform.IsChildOf(visual.facingRoot),scene);
                Assert.IsTrue(Bones().All(bone=>bone!=null),scene+" lost humanoid bone bindings");
                Assert.IsFalse(animator.applyRootMotion,scene);
                if(scene=="Level1TestScene")
                {
                    var bubbles=motor.GetComponent<BubbleController>();
                    Assert.IsNotNull(bubbles,"The child actor must retain its bubble controller");
                    Assert.AreSame(bubbles,session.bubbles);Assert.AreSame(bubbles,motor.bubbles);
                    Assert.AreSame(session,bubbles.session);Assert.IsNotNull(bubbles.tuning);
                    Assert.IsNotNull(bubbles.bubblePrefab);Assert.IsNotNull(bubbles.bubbleRoot);
                }
                if(scene=="Level02")
                {
                    var boards=Object.FindObjectsByType<TetrominoBoard>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                        .Where(board=>board.gameObject.scene==motor.gameObject.scene).ToArray();
                    Assert.IsNotEmpty(boards,"The student scene must retain its actual console boards");
                    foreach(var board in boards)Assert.AreSame(motor,board.protectedPlayer,board.name);
                }
                session.CompleteTransition(WorldMode.Side);
                floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name=scene+"_CharacterAnimationFloor";
                floor.transform.position=new Vector3(0,-.5f,Z);
                floor.transform.localScale=new Vector3(200,1,8);
                Physics.SyncTransforms();motor.Teleport(new Vector3(0,.06f,Z));
                for(int i=0;i<100&&!motor.Grounded;i++)motor.Tick(0,false,Step);
                Assert.IsTrue(motor.Grounded,scene);Assert.IsTrue(session.SideInputActive,scene);
                var rootRotation=motor.transform.rotation;
                var rootScale=motor.transform.localScale;
                yield return WaitState("Idle");yield return AssertBoneMotion(.25f);
                float startX=motor.transform.position.x;
                yield return Drive(1,.25f);yield return WaitState("Run");
                Assert.Greater(motor.transform.position.x,startX,scene+" did not move right");
                Assert.Greater(Vector3.Dot(visual.facingRoot.forward,Vector3.right),.99f,scene);
                yield return AssertBoneMotion(.2f);
                float rightX=motor.transform.position.x;
                yield return Drive(-1,.25f);yield return WaitState("Run");
                Assert.Less(motor.transform.position.x,rightX,scene+" did not move left");
                Assert.Greater(Vector3.Dot(visual.facingRoot.forward,Vector3.left),.99f,scene);
                yield return Drive(0,.15f);yield return WaitState("Idle");

                if(session.Profile.AllowedJumps==0)
                {
                    Assert.IsFalse(motor.TryJump(),scene+" must retain its no-jump age rule");
                    // Children rise through external lift, not a newly granted jump.
                    // Exercise the motor's real upward velocity without forcing an Animator state.
                    motor.ApplyUpdraft(Mathf.Sqrt(2f*session.tuning.gravity*.6f));
                }
                else Assert.IsTrue(motor.TryJump(),scene+" could not jump from the real controller");
                motor.Tick(0,false,Step);yield return WaitState("Jump");
                Assert.IsFalse(animator.GetBool("Grounded"),scene);
                Assert.Greater(animator.GetFloat("VerticalSpeed"),0f,scene);
                for(int i=0;i<200&&motor.VerticalSpeed>=0f;i++)motor.Tick(0,false,Step);
                Assert.IsFalse(motor.Grounded,scene);Assert.Less(motor.VerticalSpeed,0f,scene);
                yield return WaitState("Fall");yield return AssertBoneMotion(.15f);
                for(int i=0;i<300&&!motor.Grounded;i++)motor.Tick(0,false,Step);
                Assert.IsTrue(motor.Grounded,scene);Assert.AreEqual(0,motor.Air.JumpsUsed,scene);
                yield return WaitState("Idle");

                var pausedPosition=motor.transform.position;
                var modelPosition=animator.transform.localPosition;
                session.CompleteTransition(WorldMode.Room);yield return Frozen();
                Assert.Less(Vector3.Distance(pausedPosition,motor.transform.position),.001f,scene);
                Assert.Less(Vector3.Distance(modelPosition,animator.transform.localPosition),.001f,scene);
                session.CompleteTransition(WorldMode.Side);yield return null;yield return WaitState("Idle");
                typeof(GameSession).GetProperty("MenuOpen").SetValue(session,true);yield return Frozen();
                Assert.Less(Vector3.Distance(pausedPosition,motor.transform.position),.001f,scene);
                Assert.Less(Vector3.Distance(modelPosition,animator.transform.localPosition),.001f,scene);
                typeof(GameSession).GetProperty("MenuOpen").SetValue(session,false);yield return null;
                Assert.AreEqual(1f,animator.speed,scene);yield return AssertBoneMotion(.2f);
                Assert.Less(Quaternion.Angle(rootRotation,motor.transform.rotation),.01f,scene);
                Assert.AreEqual(rootScale,motor.transform.localScale,scene);
                Assert.AreEqual(Z,motor.transform.position.z,.001f,scene);
            }
        }
        [UnityTest] public IEnumerator IdleAndRunAnimateBonesWithoutRootDrift()
        {
            yield return AssertBoneMotion(.7f);
            motor.Tick(1,false,Step);yield return WaitState("Run");
            yield return AssertBoneMotion(.45f);
        }
        [UnityTest] public IEnumerator MovementTurnsVisualOnlyAndWallContactStopsRunning()
        {
            yield return Drive(1,.25f);yield return WaitState("Run");
            Assert.Greater(Vector3.Dot(visual.facingRoot.forward,Vector3.right),.99f);
            Assert.AreEqual(session.Profile.moveSpeed,motor.HorizontalSpeed,.05f);
            yield return Drive(-1,.25f);
            Assert.Greater(Vector3.Dot(visual.facingRoot.forward,Vector3.left),.99f);
            Assert.AreEqual(-session.Profile.moveSpeed,motor.HorizontalSpeed,.05f);
            Assert.AreEqual(Z,motor.transform.position.z,.001f);
            yield return Drive(0,.3f);yield return WaitState("Idle");
            wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position=motor.transform.position+new Vector3(-.8f,2,0);
            wall.transform.localScale=new Vector3(1,4,2);Physics.SyncTransforms();
            yield return Drive(-1,.5f);yield return WaitState("Idle");
            Assert.Less(Mathf.Abs(motor.HorizontalSpeed),.01f);
            Assert.Less(animator.GetFloat("MoveSpeed"),.08f);
            Assert.AreEqual(-1,motor.MoveIntent);
            Assert.Less(Quaternion.Angle(motor.transform.rotation,Quaternion.identity),.01f);
        }
        [UnityTest] public IEnumerator DoubleJumpRetriggersThenFallsAndLands()
        {
            Assert.IsTrue(motor.TryJump());motor.Tick(0,false,Step);yield return WaitState("Jump");
            Assert.IsFalse(animator.GetBool("Grounded"));Assert.Greater(animator.GetFloat("VerticalSpeed"),0);
            yield return new WaitForSecondsRealtime(.25f);
            float phase=animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            Assert.IsTrue(motor.TryJump());motor.Tick(0,false,Step);
            Assert.AreEqual(2,motor.Air.JumpsUsed);Assert.IsFalse(motor.TryJump());
            bool repeated=false;float end=Time.realtimeSinceStartup+2;
            while(!repeated&&Time.realtimeSinceStartup<end)
            {
                yield return null;
                repeated=animator.IsInTransition(0)?animator.GetNextAnimatorStateInfo(0).IsName("Jump"):
                    animator.GetCurrentAnimatorStateInfo(0).normalizedTime<phase-.005f;
            }
            Assert.IsTrue(repeated);yield return WaitState("Jump");
            bool fell=false;
            for(int i=0;i<300&&!motor.Grounded;i++)
            {
                motor.Tick(0,false,Step);yield return null;
                fell|=animator.GetCurrentAnimatorStateInfo(0).IsName("Fall")||
                    (animator.IsInTransition(0)&&animator.GetNextAnimatorStateInfo(0).IsName("Fall"));
            }
            Assert.IsTrue(fell);Assert.IsTrue(motor.Grounded);Assert.AreEqual(0,motor.Air.JumpsUsed);
            yield return WaitState("Idle");
        }
        [UnityTest] public IEnumerator WorldPauseFreezesBonesButHeldWeightDoesNotFreezeGravityAnimation()
        {
            session.CompleteTransition(WorldMode.Room);yield return Frozen();
            session.CompleteTransition(WorldMode.Side);yield return null;
            typeof(GameSession).GetProperty("MenuOpen").SetValue(session,true);yield return Frozen();
            typeof(GameSession).GetProperty("MenuOpen").SetValue(session,false);yield return null;
            var console=session.studentConsole;var zone=console.zones.First(z=>z!=null&&z.board!=null);
            zone.transform.position=motor.transform.position;Physics.SyncTransforms();
            session.State.Acquire(console.itemId);Assert.IsTrue(console.TryBegin(zone));yield return Frozen();
            console.ForceExit();yield return null;yield return null;
            var weights=session.weights;session.State.Acquire(weights.itemIds[0]);
            Assert.IsTrue(weights.TryDeploy());Assert.IsFalse(session.SideInputActive);Assert.IsTrue(session.SideRunning);
            motor.Tick(0,false,Step);yield return WaitState("Idle");
            Assert.AreEqual(1,animator.speed);yield return AssertBoneMotion(.5f);
            motor.Teleport(new Vector3(0,4,Z));motor.Tick(0,false,Step);yield return WaitState("Fall");
            Assert.IsTrue(weights.IsHolding);Assert.AreEqual(1,animator.speed);
            Assert.Less(animator.GetFloat("VerticalSpeed"),0);
            Assert.IsFalse(animator.GetBool("Grounded"));
        }
    }
}
