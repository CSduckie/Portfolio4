from pathlib import Path
import hashlib
import difflib

root = Path(r'E:\Portfolio4')
source = root / 'Assets/_MirrorOfLife/Scripts/Runtime/Player/RoomMotor.cs'
out = root / 'Documentation/Verification/RoomAA_Drop_20261021/Pending'
before = source.read_bytes()
text = before.decode('utf-8-sig').replace('\r\n', '\n')

def once(old, new):
    global text
    assert text.count(old) == 1, (old[:90], text.count(old))
    text = text.replace(old, new, 1)

once('        public bool pushDynamicBlocks=true;\n',
     '        public bool pushDynamicBlocks=true;\n'
     '        [Tooltip("Opt-in: detect low room blocks before the character steps over them. Only actual horizontal movement input can queue this push.")]\n'
     '        public bool pushLowBlocksBeforeStep;\n')
once('        private readonly Dictionary<Rigidbody,Vector3> requestedPushes=new Dictionary<Rigidbody,Vector3>();\n',
     '''        private readonly Dictionary<Rigidbody,Vector3> requestedPushes=new Dictionary<Rigidbody,Vector3>();
        private struct LowBlockContact
        {
            public Collider collider;
            public float distance;
        }
        private readonly List<LowBlockContact> lowBlockContacts=new List<LowBlockContact>();
''')
once('        private void OnControllerColliderHit(ControllerColliderHit hit)\n',
     '''        private bool IgnoreLowBlockContact(Collider other)
        {
            return other==null || !other.enabled || other.isTrigger || !other.gameObject.activeInHierarchy ||
                other.transform.IsChildOf(transform);
        }
        private static bool TryActiveBodyBounds(Rigidbody body,out Bounds bounds)
        {
            bounds=new Bounds(body.position,Vector3.zero);
            bool found=false;
            foreach(var solid in body.GetComponentsInChildren<Collider>(true))
            {
                if(!solid.enabled || solid.isTrigger || !solid.gameObject.activeInHierarchy || solid.attachedRigidbody!=body) continue;
                if(!found) {bounds=solid.bounds;found=true;}
                else bounds.Encapsulate(solid.bounds);
            }
            return found;
        }
        private void QueueLowBlockPushBeforeMove(Vector3 horizontalMove)
        {
            if(!pushLowBlocksBeforeStep || !CanPushBlocks() || horizontalMove.sqrMagnitude<.000001f) return;
            Vector3 direction=horizontalMove.normalized;
            Vector3 scale=transform.lossyScale;
            float horizontalScale=Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z));
            float radius=controller.radius*horizontalScale;
            float skin=controller.skinWidth*horizontalScale;
            Vector3 feet=transform.TransformPoint(controller.center-Vector3.up*controller.height*.5f);
            float queryRadius=Mathf.Max(.02f,radius-skin-.015f);
            // The real grounded controller's geometric feet sit above the floor by its skin.
            // Keep this query's bottom at feet: feet+radius would miss the 0.16875m toy.
            Vector3 origin=feet+Vector3.up*queryRadius;
            float distance=horizontalMove.magnitude+Mathf.Max(0f,radius-queryRadius)+skin+.03f;
            lowBlockContacts.Clear();
            foreach(var other in Physics.OverlapSphere(origin,queryRadius,Physics.AllLayers,QueryTriggerInteraction.Ignore))
            {
                if(IgnoreLowBlockContact(other)) continue;
                // Casts omit initial overlaps. A wall, furniture or frozen body here blocks the fallback.
                if(!Pushable(other.attachedRigidbody)) return;
                lowBlockContacts.Add(new LowBlockContact {collider=other,distance=0f});
            }
            foreach(var hit in Physics.SphereCastAll(origin,queryRadius,direction,distance,
                Physics.AllLayers,QueryTriggerInteraction.Ignore))
                if(!IgnoreLowBlockContact(hit.collider))
                    lowBlockContacts.Add(new LowBlockContact {collider=hit.collider,distance=hit.distance});
            lowBlockContacts.Sort((a,b)=>
            {
                int order=a.distance.CompareTo(b.distance);
                if(order!=0) return order;
                // Equally close obstacles take priority; never push a block through a coincident wall.
                bool blockedA=!Pushable(a.collider.attachedRigidbody),blockedB=!Pushable(b.collider.attachedRigidbody);
                return blockedA==blockedB ? 0 : blockedA ? -1 : 1;
            });
            if(lowBlockContacts.Count==0) return;
            var first=lowBlockContacts[0].collider;
            var body=first.attachedRigidbody;
            if(!Pushable(body)) return;
            Bounds bounds;
            if(!TryActiveBodyBounds(body,out bounds)) return;
            if(bounds.size.y>controller.stepOffset*Mathf.Abs(scale.y)+.02f) return;
            // Convert geometric feet back to the supporting floor height before classifying support.
            // A block in front rises above this sole; the block already underfoot does not.
            float supportTop=feet.y-skin+.03f;
            if(bounds.max.y<=supportTop) return;
            Vector3 nearest=first.ClosestPoint(new Vector3(feet.x,bounds.center.y,feet.z));
            Vector3 towards=nearest-feet;towards.y=0f;
            if(Vector3.Dot(towards,direction)<=.01f) return;
            // Share the normal collision queue, including mass response, speed cap and one impulse per physics tick.
            if(!requestedPushes.ContainsKey(body)) requestedPushes.Add(body,direction);
        }
        private void OnControllerColliderHit(ControllerColliderHit hit)
''')
once('        private void OnDisable() { requestedPushes.Clear(); }\n',
     '        private void OnDisable() { requestedPushes.Clear();lowBlockContacts.Clear(); }\n')
once('            controller.Move(((transform.right*input.x+transform.forward*input.y)*session.tuning.roomMoveSpeed+Vector3.up*vertical)*Time.deltaTime);\n',
     '''            Vector3 horizontalMove=(transform.right*input.x+transform.forward*input.y)*session.tuning.roomMoveSpeed*Time.deltaTime;
            // Only this frame's actual, unlocked horizontal input enables the low-block fallback.
            QueueLowBlockPushBeforeMove(horizontalMove);
            controller.Move(horizontalMove+Vector3.up*vertical*Time.deltaTime);
''')

newline = '\r\n' if b'\r\n' in before else '\n'
after = text.replace('\n', newline).encode('utf-8')
(out / 'RoomMotor.LowBlockSweep.original.cs.txt').write_bytes(before)
(out / 'RoomMotor.LowBlockSweep.cs.txt').write_bytes(after)
(out / 'RoomMotor.LowBlockSweep.diff.txt').write_text(''.join(difflib.unified_diff(
    before.decode('utf-8-sig').splitlines(keepends=True), after.decode('utf-8').splitlines(keepends=True),
    fromfile='Assets/_MirrorOfLife/Scripts/Runtime/Player/RoomMotor.cs', tofile='RoomMotor.LowBlockSweep.cs.txt')), encoding='utf-8')
manifest = ('Source: Assets/_MirrorOfLife/Scripts/Runtime/Player/RoomMotor.cs\n'
            'Source SHA256: ' + hashlib.sha256(before).hexdigest().upper() + '\n'
            'Pending SHA256: ' + hashlib.sha256(after).hexdigest().upper() + '\n')
(out / 'RoomMotor.LowBlockSweep.hashes.txt').write_text(manifest, encoding='utf-8')
assert source.read_bytes() == before, 'Source changed during preparation'
print(manifest)
