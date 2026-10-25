from pathlib import Path
import hashlib
import difflib

root = Path(r'E:\Portfolio4')
source = root / 'Assets/_MirrorOfLife/Tests/PlayMode/RoomPushPlayTests.cs'
out = root / 'Documentation/Verification/RoomAA_Drop_20261021/Pending'
original = source.read_bytes()
text = original.decode('utf-8-sig').replace('\r\n', '\n')

def once(old, new):
    global text
    assert text.count(old) == 1, (old[:90], text.count(old))
    text = text.replace(old, new, 1)

once('        private GameTuning temporaryTuning,originalTuning;\n',
     '        private GameTuning temporaryTuning,originalTuning;\n'
     '        private RoomPushContactDiagnosticProbe contactDiagnostic;\n')
once('            motor=actor.AddComponent<RoomMotor>();motor.session=session;motor.view=eye.transform;\n',
     '            motor=actor.AddComponent<RoomMotor>();motor.session=session;motor.view=eye.transform;\n'
     '            contactDiagnostic=actor.AddComponent<RoomPushContactDiagnosticProbe>();\n'
     '            contactDiagnostic.controller=controller;contactDiagnostic.motor=motor;contactDiagnostic.blockRoot=fixture.transform;\n'
     '            contactDiagnostic.testName=TestContext.CurrentContext.Test.Name;\n')
once('        [UnityTearDown] public IEnumerator Cleanup()\n        {\n',
     '        [UnityTearDown] public IEnumerator Cleanup()\n        {\n'
     '            if(contactDiagnostic!=null) contactDiagnostic.Save("teardown",TestContext.CurrentContext.Result.Outcome.Status.ToString());\n')
once('            Physics.SyncTransforms();return block;\n',
     '            Physics.SyncTransforms();\n'
     '            if(contactDiagnostic!=null) contactDiagnostic.TrackInitialBlock(block,template.blockId);\n'
     '            return block;\n')
once('                controller.Move(direction*.12f+Vector3.down*.04f);\n',
     '                if(contactDiagnostic!=null) contactDiagnostic.BeforeMove(direction*.12f+Vector3.down*.04f);\n'
     '                controller.Move(direction*.12f+Vector3.down*.04f);\n')
once('                yield return WalkAgainst(direction,24);\n',
     '                yield return WalkAgainst(direction,24);\n'
     '                if(contactDiagnostic!=null) contactDiagnostic.Save("after-walk-"+template.blockId,"Running");\n')
once('        [UnityTest] public IEnumerator ActualSmallSquareAndTriangleMoveWhenTheRoomCapsuleWalksIntoThem()\n',
     '''        [UnityTest] public IEnumerator ActualKeyboardDPushesSmallSquareThroughRoomMotorUpdate()
        { yield return RunRealKeyboardPush(squareTemplate,Key.D,Vector3.right); }
        [UnityTest] public IEnumerator ActualKeyboardWPushesSmallTriangleThroughRoomMotorUpdate()
        { yield return RunRealKeyboardPush(triangleTemplate,Key.W,Vector3.forward); }
        private IEnumerator RunRealKeyboardPush(CarryableBlock template,Key key,Vector3 direction)
        {
            Assert.AreEqual(.2f,controller.stepOffset,.001f);
            Assert.IsTrue(motor.enabled);Assert.IsTrue(session.RoomInputActive);
            var block=Block(template);
            yield return new WaitForFixedUpdate();yield return null;
            controller.transform.rotation=Quaternion.identity;
            Approach(block,direction);Vector3 start=block.Body.position;
            // Capture the real post-Approach pose before a single key-driven Update can run.
            contactDiagnostic.BeginInputDrive("RoomMotor.Update / real held Keyboard "+key);
            requestedKeys=new[]{key};
            try
            {
                int target=inputFrames+2;float deadline=Time.realtimeSinceStartup+5f;
                while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
                Assert.GreaterOrEqual(inputFrames,target);
                if(key==Key.D) Assert.Greater(session.input.Move.x,.5f,"The actual GameInput action must read held D.");
                else Assert.Greater(session.input.Move.y,.5f,"The actual GameInput action must read held W.");
                for(int frame=0;frame<24;frame++)
                {
                    contactDiagnostic.heldFixedTicks++;
                    yield return new WaitForFixedUpdate();yield return null;
                }
            }
            finally {requestedKeys=new Key[0];}
            yield return null;yield return new WaitForFixedUpdate();
            contactDiagnostic.Save("after-real-input-"+template.blockId,"Running");
            Assert.Greater(Vector3.Dot(block.Body.position-start,direction),.12f,
                "Real held "+key+" input through RoomMotor.Update must push "+template.name+".");
            Assert.LessOrEqual(new Vector2(block.Body.linearVelocity.x,block.Body.linearVelocity.z).magnitude,motor.blockPushMaxSpeed+.05f);
            Assert.AreEqual(start.y,block.Body.position.y,.04f,"Ordinary horizontal input must keep the block on the floor.");
        }
        [UnityTest] public IEnumerator ActualSmallSquareAndTriangleMoveWhenTheRoomCapsuleWalksIntoThem()
''')

probe = '''
// TEMPORARY TEST DIAGNOSTIC ONLY. Restore the saved RoomPushPlayTests original after reading the JSON.
namespace MirrorOfLife.Tests
{
    public sealed class RoomPushContactDiagnosticProbe : MonoBehaviour
    {
        public CharacterController controller;
        public RoomMotor motor;
        public Transform blockRoot;
        public string testName;
        public string driveMode="direct controller.Move fixture";
        public int heldFixedTicks;
        private const int SampleLimit=30;
        private int carryableCallbacks,normalFiltered,directionFiltered,dotFiltered,bodyFiltered;
        private int firstRejectGating,firstRejectNormal,firstRejectDirection,firstRejectDot,firstRejectBody,passAllConditions,gateUnavailable;
        private int moveAttempts;
        private float requestedHorizontalDistance;
        private Vector3 firstMoveFeet,lastMoveFeet,lastRequestedMove;
        private bool hasInputStart;
        private int inputStartFrame;
        private Vector3 inputStartActorPosition,inputStartActorFeet;
        private readonly System.Reflection.MethodInfo canPushMethod=typeof(RoomMotor).GetMethod("CanPushBlocks",
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        private readonly System.Collections.Generic.List<ContactSample> contacts=new System.Collections.Generic.List<ContactSample>();
        private readonly System.Collections.Generic.List<BlockState> initialBlocks=new System.Collections.Generic.List<BlockState>();

        [System.Serializable] public sealed class ContactSample
        {
            public int frame;
            public string collider,colliderType,blockId,attachedBody,blockState,firstReject,gateError;
            public Vector3 normal,moveDirection,point,actorFeet,actorPosition,blockBoundsCenter,blockBoundsSize;
            public Vector2 actionMove;
            public Vector3 blockBoundsMin,blockBoundsMax,bodyPosition,bodyVelocity;
            public float moveLength,horizontalNormalDot,bodyMass;
            public bool normalPass,directionPass,dotPass,bodyPass,motorEnabled,pushEnabled,roomInputActive;
            public bool bodyKinematic,bodyGravity;
            public bool gateAvailable,canPushBlocks;
        }
        [System.Serializable] public sealed class BlockState
        {
            public string name,blockId,templateId,state;
            public bool active,kinematic,gravity,hasActiveCollider;
            public Vector3 position,velocity,boundsCenter,boundsSize,boundsMin,boundsMax;
        }
        [System.Serializable] public sealed class Report
        {
            public string testName,savePhase,testOutcome,utc,driveMode,filterCountMeaning;
            public int frame,carryableCallbacks,theoreticalNormalRejects,theoreticalDirectionRejects,theoreticalDotRejects,theoreticalBodyRejects,recordedSamples,moveAttempts;
            public int firstRejectGating,firstRejectNormal,firstRejectDirection,firstRejectDot,firstRejectBody,passAllConditions,gateUnavailable;
            public int heldFixedTicks,inputStartFrame;
            public float requestedHorizontalDistance;
            public float controllerHeight,controllerRadius,controllerSkinWidth,controllerStepOffset,controllerSlopeLimit;
            public Vector3 controllerCenter,actorFeet,actorPosition,firstMoveFeet,lastMoveFeet,lastRequestedMove;
            public Vector3 inputStartActorPosition,inputStartActorFeet,inputActorDisplacement,inputFeetDisplacement;
            public bool actorGrounded,hasInputStart;
            public System.Collections.Generic.List<ContactSample> contacts;
            public System.Collections.Generic.List<BlockState> initialBlocks,finalBlocks;
        }
        private Vector3 Feet
        {
            get { return controller!=null ? controller.transform.TransformPoint(controller.center-Vector3.up*controller.height*.5f) : transform.position; }
        }
        public void BeforeMove(Vector3 move)
        {
            if(moveAttempts==0) firstMoveFeet=Feet;
            moveAttempts++;lastMoveFeet=Feet;lastRequestedMove=move;
            requestedHorizontalDistance+=new Vector2(move.x,move.z).magnitude;
        }
        public void BeginInputDrive(string mode)
        {
            driveMode=mode;hasInputStart=true;inputStartFrame=Time.frameCount;
            inputStartActorPosition=transform.position;inputStartActorFeet=Feet;
        }
        private static BlockState Snapshot(CarryableBlock block,string templateId="")
        {
            var result=new BlockState { name=block.name,blockId=block.blockId,templateId=templateId,
                state=block.State.ToString(),active=block.gameObject.activeInHierarchy,position=block.transform.position };
            var body=block.GetComponent<Rigidbody>();
            if(body!=null)
            {result.kinematic=body.isKinematic;result.gravity=body.useGravity;result.velocity=body.linearVelocity;}
            foreach(var collider in block.GetComponentsInChildren<Collider>(true))
            {
                if(!collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy) continue;
                Bounds bounds;
                if(!result.hasActiveCollider)
                { bounds=collider.bounds;result.hasActiveCollider=true; }
                else { bounds=new Bounds(result.boundsCenter,result.boundsSize);bounds.Encapsulate(collider.bounds); }
                result.boundsCenter=bounds.center;result.boundsSize=bounds.size;result.boundsMin=bounds.min;result.boundsMax=bounds.max;
            }
            return result;
        }
        public void TrackInitialBlock(CarryableBlock block,string templateId)
        { initialBlocks.Add(Snapshot(block,templateId)); }
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var collider=hit.collider;
            if(collider==null) return;
            var body=collider.attachedRigidbody;
            var block=body!=null ? body.GetComponent<CarryableBlock>() : collider.GetComponentInParent<CarryableBlock>();
            if(block==null) return;
            carryableCallbacks++;
            Vector3 horizontal=new Vector3(hit.moveDirection.x,0f,hit.moveDirection.z);
            bool normalPass=Mathf.Abs(hit.normal.y)<=.5f;
            bool directionPass=horizontal.sqrMagnitude>=.0001f;
            float dot=directionPass ? Vector3.Dot(horizontal.normalized,hit.normal) : 0f;
            bool dotPass=directionPass && dot<-.05f;
            bool bodyPass=body!=null && !body.isKinematic && block.isActiveAndEnabled &&
                block.State==CarryableBlockState.Dynamic && !block.IsEntryFrozen;
            // Query the real aggregate gate. This read-only method does not queue a push or change gameplay.
            bool gateAvailable=motor!=null && canPushMethod!=null;
            bool canPushBlocks=false;string gateError="";
            if(gateAvailable)
            {
                try {canPushBlocks=(bool)canPushMethod.Invoke(motor,null);}
                catch(System.Exception exception) {gateAvailable=false;gateError=exception.GetType().Name;}
            }
            string firstReject=!gateAvailable ? "gating-unavailable" : !canPushBlocks ? "gating" :
                !normalPass ? "normal" : !directionPass ? "direction" : !dotPass ? "dot" : !bodyPass ? "body" : "none";
            if(!gateAvailable) gateUnavailable++;
            else if(!canPushBlocks) firstRejectGating++;
            else if(!normalPass) firstRejectNormal++;
            else if(!directionPass) firstRejectDirection++;
            else if(!dotPass) firstRejectDot++;
            else if(!bodyPass) firstRejectBody++;
            else passAllConditions++;
            // Independent theoretical predicates, not counts of executed product branches.
            if(!normalPass) normalFiltered++;
            if(!directionPass) directionFiltered++;
            if(!dotPass) dotFiltered++;
            if(!bodyPass) bodyFiltered++;
            if(contacts.Count>=SampleLimit) return;
            var bounds=collider.bounds;
            contacts.Add(new ContactSample { frame=Time.frameCount,collider=collider.name,colliderType=collider.GetType().Name,
                blockId=block.blockId,attachedBody=body!=null ? body.name : "NONE",blockState=block.State.ToString(),
                normal=hit.normal,moveDirection=hit.moveDirection,moveLength=hit.moveLength,point=hit.point,
                actionMove=motor!=null && motor.session!=null && motor.session.input!=null ? motor.session.input.Move : Vector2.zero,
                actorFeet=Feet,actorPosition=transform.position,blockBoundsCenter=bounds.center,blockBoundsSize=bounds.size,
                blockBoundsMin=bounds.min,blockBoundsMax=bounds.max,normalPass=normalPass,directionPass=directionPass,
                gateAvailable=gateAvailable,canPushBlocks=canPushBlocks,firstReject=firstReject,gateError=gateError,
                horizontalNormalDot=dot,dotPass=dotPass,bodyPass=bodyPass,motorEnabled=motor!=null && motor.isActiveAndEnabled,
                pushEnabled=motor!=null && motor.pushDynamicBlocks,roomInputActive=motor!=null && motor.session!=null && motor.session.RoomInputActive,
                bodyKinematic=body!=null && body.isKinematic,bodyGravity=body!=null && body.useGravity,
                bodyMass=body!=null ? body.mass : 0f,bodyPosition=body!=null ? body.position : block.transform.position,
                bodyVelocity=body!=null ? body.linearVelocity : Vector3.zero });
        }
        public void Save(string phase,string outcome)
        {
            var finalBlocks=new System.Collections.Generic.List<BlockState>();
            if(blockRoot!=null) foreach(var block in blockRoot.GetComponentsInChildren<CarryableBlock>(true))
                if(block!=null) finalBlocks.Add(Snapshot(block));
            var report=new Report {testName=testName,savePhase=phase,testOutcome=outcome,utc=System.DateTime.UtcNow.ToString("o"),driveMode=driveMode,
                filterCountMeaning="Theoretical independent condition failures; firstReject fields follow gating > normal > direction > dot > body and do not instrument product branches.",
                frame=Time.frameCount,carryableCallbacks=carryableCallbacks,theoreticalNormalRejects=normalFiltered,theoreticalDirectionRejects=directionFiltered,
                theoreticalDotRejects=dotFiltered,theoreticalBodyRejects=bodyFiltered,recordedSamples=contacts.Count,moveAttempts=moveAttempts,
                firstRejectGating=firstRejectGating,firstRejectNormal=firstRejectNormal,firstRejectDirection=firstRejectDirection,
                firstRejectDot=firstRejectDot,firstRejectBody=firstRejectBody,passAllConditions=passAllConditions,gateUnavailable=gateUnavailable,
                heldFixedTicks=heldFixedTicks,hasInputStart=hasInputStart,inputStartFrame=inputStartFrame,
                inputStartActorPosition=inputStartActorPosition,inputStartActorFeet=inputStartActorFeet,
                inputActorDisplacement=hasInputStart ? transform.position-inputStartActorPosition : Vector3.zero,
                inputFeetDisplacement=hasInputStart ? Feet-inputStartActorFeet : Vector3.zero,
                requestedHorizontalDistance=requestedHorizontalDistance,contacts=contacts,initialBlocks=initialBlocks,finalBlocks=finalBlocks,
                firstMoveFeet=firstMoveFeet,lastMoveFeet=lastMoveFeet,lastRequestedMove=lastRequestedMove,
                actorPosition=transform.position,actorFeet=Feet,actorGrounded=controller!=null && controller.isGrounded,
                controllerHeight=controller!=null ? controller.height : 0f,controllerRadius=controller!=null ? controller.radius : 0f,
                controllerSkinWidth=controller!=null ? controller.skinWidth : 0f,controllerStepOffset=controller!=null ? controller.stepOffset : 0f,
                controllerSlopeLimit=controller!=null ? controller.slopeLimit : 0f,controllerCenter=controller!=null ? controller.center : Vector3.zero};
            string folder=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,
                "../Documentation/Verification/RoomAA_Drop_20261021"));
            System.IO.Directory.CreateDirectory(folder);
            string name=string.IsNullOrEmpty(testName) ? "UnknownTest" : testName;
            foreach(char invalid in System.IO.Path.GetInvalidFileNameChars()) name=name.Replace(invalid,'_');
            string path=System.IO.Path.Combine(folder,"RoomPushContactDiagnostic_"+name+".json");
            System.IO.File.WriteAllText(path,JsonUtility.ToJson(report,true),new System.Text.UTF8Encoding(false));
        }
    }
}
'''
text += probe
newline = '\r\n' if b'\r\n' in original else '\n'
pending = text.replace('\n', newline).encode('utf-8')
(out / 'RoomPushPlayTests.original.cs.txt').write_bytes(original)
(out / 'RoomPushContactDiagnostic.cs.txt').write_bytes(pending)
(out / 'RoomPushContactDiagnostic.diff.txt').write_text(''.join(difflib.unified_diff(
    original.decode('utf-8-sig').splitlines(keepends=True), pending.decode('utf-8').splitlines(keepends=True),
    fromfile='Assets/_MirrorOfLife/Tests/PlayMode/RoomPushPlayTests.cs', tofile='RoomPushContactDiagnostic.cs.txt')), encoding='utf-8')
manifest = ('Source: Assets/_MirrorOfLife/Tests/PlayMode/RoomPushPlayTests.cs\n'
            'Source SHA256: ' + hashlib.sha256(original).hexdigest().upper() + '\n'
            'Pending SHA256: ' + hashlib.sha256(pending).hexdigest().upper() + '\n'
            'Original bytes: ' + str(len(original)) + '\nPending bytes: ' + str(len(pending)) + '\n')
(out / 'RoomPushContactDiagnostic.hashes.txt').write_text(manifest, encoding='utf-8')
assert source.read_bytes() == original, 'Source changed during preparation'
print(manifest)
