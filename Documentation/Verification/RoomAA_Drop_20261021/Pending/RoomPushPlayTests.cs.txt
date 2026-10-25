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
    public sealed class RoomPushPlayTests
    {
        private const float PlaneZ=90f;
        private GameSession session;
        private RoomMotor motor;
        private CharacterController controller;
        private GameObject fixture;
        private CarryableBlock squareTemplate,triangleTemplate;
        private PhysicsMaterial frictionless;
        private Keyboard keyboard;
        private Key[] requestedKeys=new Key[0];
        private int inputFrames;
        private Vector2 dynamicMove;
        private GameTuning temporaryTuning,originalTuning;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");yield return null;yield return null;
            session=Object.FindFirstObjectByType<GameSession>();Assert.IsNotNull(session);
            session.room.enabled=false;session.side.enabled=false;
            squareTemplate=session.projection.blocks.First(b=>b.blockId.StartsWith("cube_",System.StringComparison.Ordinal));
            triangleTemplate=session.projection.blocks.First(b=>b.blockId.StartsWith("ramp_",System.StringComparison.Ordinal));
            fixture=new GameObject("RoomPush_TestFixture");
            frictionless=new PhysicsMaterial("RoomPush_Frictionless")
            { staticFriction=0,dynamicFriction=0,bounciness=0,frictionCombine=PhysicsMaterialCombine.Minimum };
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.SetParent(fixture.transform);
            floor.transform.position=new Vector3(0,-.5f,PlaneZ);floor.transform.localScale=new Vector3(40,1,30);
            floor.GetComponent<Collider>().sharedMaterial=frictionless;
            var actor=new GameObject("RoomPush_Actor",typeof(CharacterController));
            actor.transform.SetParent(fixture.transform);actor.layer=session.room.gameObject.layer;
            controller=actor.GetComponent<CharacterController>();controller.enabled=false;
            var source=session.room.GetComponent<CharacterController>();
            controller.height=source.height;controller.center=source.center;controller.radius=source.radius;
            controller.skinWidth=source.skinWidth;controller.stepOffset=source.stepOffset;
            controller.slopeLimit=source.slopeLimit;controller.minMoveDistance=source.minMoveDistance;
            controller.enableOverlapRecovery=source.enableOverlapRecovery;
            controller.includeLayers=source.includeLayers;controller.excludeLayers=source.excludeLayers;
            controller.sharedMaterial=source.sharedMaterial;
            actor.transform.position=new Vector3(-2,.03f,PlaneZ);controller.enabled=true;
            var eye=new GameObject("View");eye.transform.SetParent(actor.transform,false);
            eye.transform.localPosition=new Vector3(0,1.55f,0);
            motor=actor.AddComponent<RoomMotor>();motor.session=session;motor.view=eye.transform;
            motor.pushDynamicBlocks=session.room.pushDynamicBlocks;
            motor.pushLowBlocksBeforeStep=session.room.pushLowBlocksBeforeStep;
            motor.blockPushForce=session.room.blockPushForce;motor.blockPushMaxSpeed=session.room.blockPushMaxSpeed;
            keyboard=InputSystem.AddDevice<Keyboard>();requestedKeys=new Key[0];inputFrames=0;dynamicMove=Vector2.zero;
            InputSystem.onBeforeUpdate+=PushInput;InputSystem.onAfterUpdate+=SelectKeyboard;
            Physics.SyncTransforms();yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate-=PushInput;InputSystem.onAfterUpdate-=SelectKeyboard;
            if(keyboard!=null) InputSystem.RemoveDevice(keyboard);
            if(session!=null)
            {
                if(session.IsTransitioning) session.transition.enabled=false;
                session.checkpoints.interactor.CancelPlacement();
                if(originalTuning!=null) session.tuning=originalTuning;
            }
            if(temporaryTuning!=null) Object.Destroy(temporaryTuning);
            if(fixture!=null) Object.Destroy(fixture);
            if(frictionless!=null) Object.Destroy(frictionless);
            yield return null;
        }
        private void PushInput()
        {
            if(keyboard!=null && InputState.currentUpdateType==InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(requestedKeys));
        }
        private void SelectKeyboard()
        {
            if(keyboard!=null && InputState.currentUpdateType==InputUpdateType.Dynamic)
            {
                keyboard.MakeCurrent();inputFrames++;
                dynamicMove=session!=null && session.input!=null ? session.input.Move : Vector2.zero;
            }
        }
        private IEnumerator Press(Key key)
        {
            requestedKeys=new[]{key};int target=inputFrames+2;float deadline=Time.realtimeSinceStartup+5f;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);
            requestedKeys=new Key[0];target=inputFrames+2;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);
        }
        private CarryableBlock Block(CarryableBlock template,float z=PlaneZ)
        {
            var block=Object.Instantiate(template,new Vector3(.5f,.5f,z),Quaternion.identity,fixture.transform);
            block.name="RoomPush_"+template.name;
            block.transform.localScale=template.transform.lossyScale;
            block.blockId="room_push_"+block.GetInstanceID();
            var body=block.Body;body.constraints=RigidbodyConstraints.FreezeRotation;
            body.interpolation=RigidbodyInterpolation.None;
            foreach(var collider in block.GetComponentsInChildren<Collider>()) collider.sharedMaterial=frictionless;
            Physics.SyncTransforms();
            float halfHeight=ActiveColliderBounds(block).extents.y;
            body.position=new Vector3(.5f,halfHeight+.015f,z);
            body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;
            Physics.SyncTransforms();return block;
        }
        private static Bounds ActiveColliderBounds(CarryableBlock block)
        {
            var colliders=block.GetComponentsInChildren<Collider>()
                .Where(c=>c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy).ToArray();
            Assert.IsNotEmpty(colliders,"The dynamic test block must have an enabled solid collider.");
            var bounds=colliders[0].bounds;
            foreach(var collider in colliders.Skip(1)) bounds.Encapsulate(collider.bounds);
            return bounds;
        }
        private void Approach(CarryableBlock block,Vector3 direction)
        { Approach(ActiveColliderBounds(block),direction); }
        private void Approach(Bounds bounds,Vector3 direction)
        {
            Vector3 position=bounds.center;
            position.y=.03f;
            if(direction.x!=0) position.x=bounds.min.x-controller.radius-.07f;
            else position.z=bounds.min.z-controller.radius-.07f;
            controller.enabled=false;controller.transform.position=position;controller.enabled=true;Physics.SyncTransforms();
        }
        // Explicit Controller.Move exercises the legacy collision callback, not the low-block input sweep.
        private IEnumerator MoveThroughControllerCallback(Vector3 direction,int frames)
        {
            for(int i=0;i<frames;i++)
            {
                yield return null;
                controller.Move(direction*.12f+Vector3.down*.04f);
                yield return new WaitForFixedUpdate();
            }
        }
        private string MoveInputDiagnostic(Key key,string phase,string context,int confirmed)
        {
            return phase+" ["+context+"] key="+key+", inputFrames="+inputFrames+", confirmedFrames="+confirmed+
                ", dynamicMove="+dynamicMove+", liveMove="+session.input.Move+
                ", keyDown="+(keyboard!=null && keyboard[key].isPressed)+
                ", testKeyboardCurrent="+(Keyboard.current==keyboard)+
                ", keyboards="+InputSystem.devices.OfType<Keyboard>().Count();
        }
        private IEnumerator WaitForReleasedMove(Key key,string context)
        {
            requestedKeys=new Key[0];
            int observed=inputFrames,stableFrames=0;
            float deadline=Time.realtimeSinceStartup+5f;
            while(stableFrames<2 && Time.realtimeSinceStartup<deadline)
            {
                yield return null;
                if(inputFrames==observed) continue;
                observed=inputFrames;
                stableFrames=dynamicMove.sqrMagnitude<.0001f ? stableFrames+1 : 0;
            }
            Assert.GreaterOrEqual(stableFrames,2,MoveInputDiagnostic(key,"Move did not release",context,stableFrames));
        }
        private IEnumerator WalkWithMoveInput(Key key,int frames,string context="movement")
        {
            Vector2 expected=key==Key.D ? Vector2.right : Vector2.up;
            yield return WaitForReleasedMove(key,context+" / before press");
            requestedKeys=new[]{key};
            int initialFrames=inputFrames,observed=inputFrames,heldFrames=0;
            float deadline=Time.realtimeSinceStartup+5f;
            try
            {
                // Count only actual matching Dynamic samples. Startup latency is not held input.
                // Retain a physics step per confirmed sample so faster render rates do not shorten the push.
                while(heldFrames<frames && Time.realtimeSinceStartup<deadline)
                {
                    yield return null;
                    if(inputFrames==observed) continue;
                    observed=inputFrames;
                    if(Vector2.Dot(dynamicMove,expected)>.99f)
                    {
                        heldFrames++;
                        yield return new WaitForFixedUpdate();
                    }
                    else heldFrames=0;
                }
                Assert.Greater(inputFrames,initialFrames,"The input system must actually process the held key.");
                Assert.GreaterOrEqual(heldFrames,frames,MoveInputDiagnostic(key,"Move did not remain active",context,heldFrames));
            }
            finally { requestedKeys=new Key[0]; }
            yield return WaitForReleasedMove(key,context+" / after release");
            yield return new WaitForFixedUpdate();
        }
        private IEnumerator IdleWithNoInput(int frames)
        {
            requestedKeys=new Key[0];
            for(int i=0;i<frames;i++)
            {
                yield return null;
                yield return new WaitForFixedUpdate();
            }
            Assert.Less(session.input.Move.sqrMagnitude,.0001f);
        }
        private static void AssertNoHorizontalPush(CarryableBlock block,Vector3 start)
        {
            Assert.Less(Vector2.Distance(new Vector2(start.x,start.z),
                new Vector2(block.Body.position.x,block.Body.position.z)),.015f,"Blocked modes must not apply a hidden horizontal impulse.");
            Assert.Less(new Vector2(block.Body.linearVelocity.x,block.Body.linearVelocity.z).magnitude,.02f);
        }
        private IEnumerator AssertNoPush(CarryableBlock block,int frames=6)
        {
            block.Body.linearVelocity=Vector3.zero;
            Vector3 start=block.Body.position;Approach(block,Vector3.right);
            yield return MoveThroughControllerCallback(Vector3.right,frames);
            AssertNoHorizontalPush(block,start);
            Approach(block,Vector3.right);
            yield return WalkWithMoveInput(Key.D,frames);
            AssertNoHorizontalPush(block,start);
        }
        [UnityTest] public IEnumerator ActualSmallSquareAndTriangleMoveWhenTheRoomCapsuleWalksIntoThem()
        {
            Assert.AreEqual(.2f,controller.stepOffset,.001f);
            Assert.IsTrue(motor.pushLowBlocksBeforeStep,"Level1 must explicitly enable low-block pushing.");
            foreach(var template in new[]{squareTemplate,triangleTemplate})
            {
                var block=Block(template);
                Assert.AreEqual(.16875f,ActiveColliderBounds(block).size.y,.003f,"Use the actual scene's small room blocks.");
                yield return new WaitForFixedUpdate();yield return null;
                Vector3 direction=template==squareTemplate ? Vector3.right : Vector3.forward;
                Approach(block,direction);Vector3 start=block.Body.position;
                yield return WalkWithMoveInput(template==squareTemplate ? Key.D : Key.W,24);
                Assert.Greater(Vector3.Dot(block.Body.position-start,direction),.12f,"Real movement input must push the "+template.name+".");
                Assert.LessOrEqual(new Vector2(block.Body.linearVelocity.x,block.Body.linearVelocity.z).magnitude,motor.blockPushMaxSpeed+.05f);
                Assert.AreEqual(start.y,block.Body.position.y,.04f,"Horizontal pushing must preserve resting height.");
                Assert.AreEqual(CarryableBlockState.Dynamic,block.State);Assert.IsFalse(block.Body.isKinematic);
                block.gameObject.SetActive(false);Object.Destroy(block.gameObject);
            }
        }
        [UnityTest] public IEnumerator ActualRotatedSmallSquareMovesWhenTheRoomCapsuleWalksIntoIt()
        {
            Assert.IsTrue(motor.pushLowBlocksBeforeStep,"Level1 must explicitly enable low-block pushing.");
            var block=Block(squareTemplate);
            Quaternion rotation=Quaternion.Euler(35,25,45);
            block.transform.rotation=rotation;block.Body.rotation=rotation;
            Physics.SyncTransforms();
            block.Body.position+=Vector3.up*(.015f-ActiveColliderBounds(block).min.y);
            Physics.SyncTransforms();
            Assert.AreEqual(RigidbodyConstraints.FreezeRotation,block.Body.constraints);
            yield return new WaitForFixedUpdate();yield return null;
            Approach(block,Vector3.right);Vector3 start=block.Body.position;
            yield return WalkWithMoveInput(Key.D,24);
            Assert.Greater(block.Body.position.x-start.x,.12f,"Real movement input must push an arbitrarily rotated small square.");
            Assert.LessOrEqual(new Vector2(block.Body.linearVelocity.x,block.Body.linearVelocity.z).magnitude,motor.blockPushMaxSpeed+.05f);
            Assert.AreEqual(start.y,block.Body.position.y,.04f,"Horizontal pushing must preserve the rotated block's resting height.");
            Assert.AreEqual(CarryableBlockState.Dynamic,block.State);Assert.IsFalse(block.Body.isKinematic);
        }
        [UnityTest] public IEnumerator PushForceRespectsMassAndCapsSpeedWithoutReplacingVerticalVelocity()
        {
            var light=Block(squareTemplate,PlaneZ);var heavy=Block(squareTemplate,PlaneZ+4);
            light.Body.useGravity=false;heavy.Body.useGravity=false;
            light.Body.mass=1;heavy.Body.mass=8;motor.blockPushMaxSpeed=.8f;
            // Keep the real small meshes, but raise them to the capsule's straight side so this
            // separate test exercises the shared callback/FixedUpdate impulse queue directly.
            light.Body.position+=Vector3.up*.8f;heavy.Body.position+=Vector3.up*.8f;
            light.Body.linearVelocity=Vector3.up*.1f;heavy.Body.linearVelocity=Vector3.up*.1f;
            Physics.SyncTransforms();yield return null;
            for(int pulse=0;pulse<2;pulse++)
            {
                Approach(light,Vector3.right);controller.Move(Vector3.right*.2f);
                Approach(heavy,Vector3.right);controller.Move(Vector3.right*.2f);
                yield return new WaitForFixedUpdate();yield return null;
            }
            float lightSpeed=light.Body.linearVelocity.x,heavySpeed=heavy.Body.linearVelocity.x;
            Assert.Greater(lightSpeed,0f);Assert.Greater(heavySpeed,0f);
            Assert.LessOrEqual(lightSpeed,.81f);
            Assert.Less(heavySpeed,lightSpeed*.6f+.005f,"The same force must accelerate a heavier block less.");
            Assert.AreEqual(.1f,light.Body.linearVelocity.y,.005f);
            Assert.AreEqual(.1f,heavy.Body.linearVelocity.y,.005f,"Pushing must not reset airborne vertical velocity.");
        }
        [UnityTest] public IEnumerator StandingOnABlockDoesNotPushItDownOrSlideItSideways()
        {
            var block=Block(squareTemplate);block.Body.useGravity=false;
            var bounds=ActiveColliderBounds(block);
            controller.enabled=false;controller.transform.position=new Vector3(bounds.center.x,bounds.max.y+.03f,bounds.center.z);controller.enabled=true;
            Physics.SyncTransforms();Vector3 start=block.Body.position;
            // RoomMotor.Update supplies gravity; there is no synthetic Controller.Move or movement key.
            yield return IdleWithNoInput(16);
            Assert.IsTrue(controller.isGrounded);
            Assert.Less(Vector3.Distance(start,block.Body.position),.005f);
            Assert.Less(block.Body.linearVelocity.magnitude,.005f,"Gravity-only capsule contact must not inject any push impulse.");
        }
        [UnityTest] public IEnumerator LowBlocksAreNotPushedByMoveInputWhenTheSceneOptInIsOff()
        {
            var block=Block(squareTemplate);block.Body.useGravity=false;
            motor.pushLowBlocksBeforeStep=false;
            Approach(block,Vector3.right);Vector3 start=block.Body.position;
            yield return WalkWithMoveInput(Key.D,24);
            AssertNoHorizontalPush(block,start);
        }
        [UnityTest] public IEnumerator MoveInputCannotPushALowBlockThroughAStaticWall()
        {
            Assert.IsTrue(motor.enabled && session.RoomInputActive && motor.pushLowBlocksBeforeStep,
                "The wall must block an otherwise enabled low-block input sweep.");
            var block=Block(squareTemplate);block.Body.useGravity=false;
            var bounds=ActiveColliderBounds(block);
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="RoomPush_ForwardBlocker";
            wall.transform.SetParent(fixture.transform);
            wall.transform.position=new Vector3(bounds.min.x-.04f,.8f,bounds.center.z);
            wall.transform.localScale=new Vector3(.04f,1.6f,2f);
            Physics.SyncTransforms();
            Approach(block,Vector3.right);Vector3 start=block.Body.position;
            yield return WalkWithMoveInput(Key.D,24);
            AssertNoHorizontalPush(block,start);
        }
        [UnityTest] public IEnumerator WalkingOffABlockDoesNotKickTheSupportingBlock()
        {
            var block=Block(squareTemplate);block.Body.useGravity=false;
            var bounds=ActiveColliderBounds(block);
            controller.enabled=false;
            controller.transform.position=new Vector3(bounds.center.x,bounds.max.y+.03f,bounds.center.z);
            controller.enabled=true;Physics.SyncTransforms();
            yield return IdleWithNoInput(8);Assert.IsTrue(controller.isGrounded);
            Vector3 start=block.Body.position,actorStart=controller.transform.position;
            yield return WalkWithMoveInput(Key.D,16);
            Assert.Greater(controller.transform.position.x-actorStart.x,.12f,"The actor must actually walk off its support.");
            Assert.Less(Vector3.Distance(start,block.Body.position),.005f);
            Assert.Less(block.Body.linearVelocity.magnitude,.005f,"Walking off must not kick the block under the feet.");
        }
        [UnityTest] public IEnumerator HeldPlacingSuspendedAndEntryFrozenBlocksCannotBePushed()
        {
            foreach(int state in new[]{0,1,2,3})
            {
                var block=Block(squareTemplate,PlaneZ+state*3);
                // Hold and placement disable collision; retain the real shape for the approach.
                var bounds=ActiveColliderBounds(block);
                if(state==0) block.Hold();
                else if(state==1) block.BeginPlacement();
                else if(state==2) block.Suspend();
                else block.FreezeForEntry();
                Vector3 start=block.Body.position;Approach(bounds,Vector3.right);
                yield return MoveThroughControllerCallback(Vector3.right,6);
                Assert.IsTrue(block.Body.isKinematic);
                Assert.Less(Vector3.Distance(start,block.Body.position),.005f,"Only ordinary dynamic room blocks may move.");
                Approach(bounds,Vector3.right);
                yield return WalkWithMoveInput(Key.D,6,"carryable state="+state);
                Assert.IsTrue(block.Body.isKinematic);
                Assert.Less(Vector3.Distance(start,block.Body.position),.005f,"Actual movement input must not push held, placing, suspended or entry-frozen blocks.");
            }
        }
        [UnityTest] public IEnumerator DisabledPushAndSideModeCannotApplyPhysicalPushes()
        {
            var block=Block(squareTemplate);block.Body.useGravity=false;
            motor.pushDynamicBlocks=false;yield return AssertNoPush(block);
            motor.pushDynamicBlocks=true;motor.enabled=false;yield return AssertNoPush(block);
            motor.enabled=true;session.State.Mode=WorldMode.Side;yield return AssertNoPush(block);
            session.State.Mode=WorldMode.Room;
        }
        [UnityTest] public IEnumerator PauseTransitionAndGridPlacementPreventPushesEvenThroughRealCapsuleCollision()
        {
            var block=Block(squareTemplate);block.Body.useGravity=false;
            yield return Press(Key.Escape);Assert.IsTrue(session.MenuOpen);
            yield return AssertNoPush(block);yield return Press(Key.Escape);Assert.IsFalse(session.MenuOpen);
            originalTuning=session.tuning;temporaryTuning=Object.Instantiate(originalTuning);session.tuning=temporaryTuning;
            temporaryTuning.mirrorAlignSeconds=5;temporaryTuning.mirrorTravelSeconds=5;temporaryTuning.mirrorRevealSeconds=5;
            session.transition.Begin(WorldMode.Side);Assert.IsTrue(session.IsTransitioning);
            yield return AssertNoPush(block);Assert.IsTrue(session.IsTransitioning);
            session.transition.enabled=false;Assert.IsFalse(session.IsTransitioning);session.transition.enabled=true;
            var user=session.checkpoints.interactor;Assert.IsNotNull(user.gridPlacement);
            user.gridPlacement.animatePlacementEntry=false;
            Assert.IsTrue(user.PickUp(squareTemplate.GetComponent<LabInteractable>()));
            Assert.IsTrue(user.BeginPlacement());Assert.IsTrue(user.gridPlacement.IsActive);
            yield return AssertNoPush(block);user.CancelPlacement();
            Assert.IsFalse(user.gridPlacement.IsActive);
        }
    }
}
