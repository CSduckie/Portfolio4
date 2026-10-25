using System.Collections.Generic;
using UnityEngine;
namespace MirrorOfLife
{
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(CharacterController))]
    public sealed class RoomMotor : MonoBehaviour
    {
        public GameSession session;
        public Transform view;
        [Header("Physical block pushing")]
        public bool pushDynamicBlocks=true;
        [Tooltip("Opt-in: detect low room blocks before the character steps over them. Only actual horizontal movement input can queue this push.")]
        public bool pushLowBlocksBeforeStep;
        [Tooltip("Horizontal push force in newtons. Heavier blocks accelerate more slowly.")]
        [Min(0f)] public float blockPushForce=30f;
        [Tooltip("Maximum speed along the player's push direction, in metres per second.")]
        [Min(0f)] public float blockPushMaxSpeed=2.5f;
        private readonly Dictionary<Rigidbody,Vector3> requestedPushes=new Dictionary<Rigidbody,Vector3>();
        private struct LowBlockContact
        {
            public Collider collider;
            public float distance;
        }
        private readonly List<LowBlockContact> lowBlockContacts=new List<LowBlockContact>();
        private CharacterController controller;
        private RoomInteractor interactor;
        private float pitch, vertical;
        private int handoffFrame=-1, lookResumeFrame=-1;
        private void Awake() { controller=GetComponent<CharacterController>(); interactor=GetComponent<RoomInteractor>(); }
        public void AlignView(Quaternion orientation)
        {
            transform.rotation=Quaternion.Euler(0,orientation.eulerAngles.y,0);
            pitch=0; view.localRotation=Quaternion.identity;
            SyncCamera(true);
        }
        public Vector3 GroundedEyePosition(Vector3 desiredEye,Quaternion orientation)
        {
            if(controller==null) controller=GetComponent<CharacterController>();
            Quaternion yaw=Quaternion.Euler(0,orientation.eulerAngles.y,0);
            Vector3 offset=yaw*Quaternion.Inverse(transform.rotation)*(view.position-transform.position);
            Vector3 body=desiredEye-offset;
            RaycastHit floor;
            if(!Physics.Raycast(body+Vector3.up*(controller.height+0.5f),Vector3.down,out floor,
                controller.height+10f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                desiredEye.y=transform.position.y+offset.y;
                return desiredEye;
            }
            // A ray hit does not include the controller's skin penetration. Measure its actual resting pose.
            var probeObject=new GameObject("ExitGroundProbe_Runtime");
            var probe=probeObject.AddComponent<CharacterController>();
            probe.enabled=false;
            try
            {
                probeObject.layer=gameObject.layer;
                probe.height=controller.height; probe.center=controller.center; probe.radius=controller.radius;
                probe.skinWidth=controller.skinWidth; probe.stepOffset=controller.stepOffset; probe.slopeLimit=controller.slopeLimit;
                probe.minMoveDistance=controller.minMoveDistance; probe.enableOverlapRecovery=controller.enableOverlapRecovery;
                probe.detectCollisions=controller.detectCollisions;
                probe.includeLayers=controller.includeLayers; probe.excludeLayers=controller.excludeLayers;
                probe.layerOverridePriority=controller.layerOverridePriority;
                probe.contactOffset=controller.contactOffset; probe.sharedMaterial=controller.sharedMaterial;
                Vector3 scale=transform.lossyScale; probeObject.transform.localScale=scale;
                body.y=floor.point.y-(controller.center.y-controller.height*0.5f)*scale.y+(controller.skinWidth+0.05f)*scale.y;
                probeObject.transform.SetPositionAndRotation(body,yaw);
                probe.enabled=true;
                if(controller.enabled) Physics.IgnoreCollision(probe,controller,true);
                probe.Move(Vector3.down*((controller.skinWidth+0.3f)*scale.y+0.05f));
                // Settle with the same small downward motion as normal grounded exploration.
                for(int i=0;i<3;i++) probe.Move(Vector3.down*0.04f);
                if((probe.collisionFlags & CollisionFlags.Below)!=0)
                    return probeObject.transform.position+offset;
                desiredEye.y=transform.position.y+offset.y;
                return desiredEye;
            }
            finally
            {
                probe.enabled=false;
                if(Application.isPlaying) Destroy(probeObject); else DestroyImmediate(probeObject);
            }
        }
        public void AdoptViewPose(Vector3 eyePosition,Quaternion orientation,bool groundedPose=false)
        {
            if(controller==null) controller=GetComponent<CharacterController>();
            bool enabled=controller.enabled;
            controller.enabled=false;
            // Rotate first, then compensate the eye offset; this also supports an offset camera mount.
            AlignView(orientation);
            transform.position+=eyePosition-view.position;
            vertical=0;
            controller.enabled=enabled;
            Physics.SyncTransforms();
            // Exit poses were sampled at ground contact. Rebuild the native contact flag now,
            // rather than depending on several frame-sized gravity moves exceeding minMoveDistance.
            if(enabled && groundedPose)
            {
                vertical=-2f;
                controller.Move(Vector3.down*Mathf.Max(.04f,controller.minMoveDistance+.001f));
            }
            handoffFrame=Time.frameCount; lookResumeFrame=Time.frameCount+1;
            SyncCamera(true);
        }
        private void SyncCamera(bool snap=false)
        {
            var rig=session!=null && session.presentation!=null ? session.presentation.cameraRig : null;
            if(rig!=null) rig.SyncRoomView(snap);
        }
        private bool CanPushBlocks()
        {
            if(!isActiveAndEnabled || !pushDynamicBlocks || blockPushForce<=0f || blockPushMaxSpeed<=0f ||
                session==null || session.State==null || !session.RoomInputActive ||
                session.MenuOpen || session.IsTransitioning || Time.frameCount==handoffFrame) return false;
            var roomUser=interactor!=null ? interactor :
                session.checkpoints!=null ? session.checkpoints.interactor : null;
            if(roomUser!=null && roomUser.BlocksRoomMovement) return false;
            return roomUser==null || roomUser.gridPlacement==null ||
                (!roomUser.gridPlacement.BlocksRoomInput &&
                !(roomUser.gridPlacement.isActiveAndEnabled && roomUser.IsHolding && session.input.PlacementPressed));
        }
        private static bool Pushable(Rigidbody body)
        {
            if(body==null || body.isKinematic) return false;
            var block=body.GetComponent<CarryableBlock>();
            return block!=null && block.isActiveAndEnabled && block.State==CarryableBlockState.Dynamic && !block.IsEntryFrozen;
        }
        private bool IgnoreLowBlockContact(Collider other)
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
            if(bounds.size.y>controller.stepOffset*Mathf.Abs(scale.y)+skin+.02f) return;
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
        {
            if(!CanPushBlocks()) return;
            // Floor/ceiling contacts and gravity alone must not slide a block from under the feet.
            if(Mathf.Abs(hit.normal.y)>.5f) return;
            Vector3 direction=new Vector3(hit.moveDirection.x,0f,hit.moveDirection.z);
            if(direction.sqrMagnitude<.0001f) return;
            direction.Normalize();
            if(Vector3.Dot(direction,hit.normal)>=-.05f) return;
            var body=hit.collider.attachedRigidbody;
            if(!Pushable(body)) return;
            // Render frames can outnumber physics steps. Record one request per body rather
            // than queuing several impulses against the same stale Rigidbody velocity.
            requestedPushes[body]=direction;
        }
        private void FixedUpdate()
        {
            if(CanPushBlocks())
                foreach(var request in requestedPushes)
                {
                    var body=request.Key;
                    if(!Pushable(body)) continue;
                    Vector3 direction=request.Value;
                    float remainingSpeed=blockPushMaxSpeed-Vector3.Dot(body.linearVelocity,direction);
                    if(remainingSpeed<=0f) continue;
                    float impulse=Mathf.Min(blockPushForce*Time.fixedDeltaTime,body.mass*remainingSpeed);
                    // Apply exactly once before this PhysX step; gravity and vertical velocity
                    // are preserved, and mass still controls the acceleration.
                    if(impulse>0f) body.AddForce(direction*impulse,ForceMode.Impulse);
                }
            requestedPushes.Clear();
        }
        private void OnDisable() { requestedPushes.Clear();lowBlockContacts.Clear(); }
        private void Update()
        {
            if(interactor!=null && interactor.gridPlacement!=null &&
                (interactor.gridPlacement.BlocksRoomInput || (interactor.gridPlacement.isActiveAndEnabled && interactor.IsHolding && session.input.PlacementPressed))) return;
            if(!session.RoomInputActive || Time.frameCount==handoffFrame) return;
            Vector2 look=Time.frameCount>lookResumeFrame ? session.input.Look*session.tuning.mouseSensitivity : Vector2.zero;
            transform.Rotate(0,look.x,0);
            pitch=Mathf.Clamp(pitch-look.y,-75f,75f);
            view.localRotation=Quaternion.Euler(pitch,0,0);
            // Keep looking/aiming while placing, but never walk or push furniture.
            Vector2 input=interactor!=null && interactor.BlocksRoomMovement ? Vector2.zero : Vector2.ClampMagnitude(session.input.Move,1);
            if(controller.isGrounded && vertical<0) vertical=-2;
            vertical-=session.tuning.gravity*Time.deltaTime;
            Vector3 horizontalMove=(transform.right*input.x+transform.forward*input.y)*session.tuning.roomMoveSpeed*Time.deltaTime;
            // Only this frame's actual, unlocked horizontal input enables the low-block fallback.
            QueueLowBlockPushBeforeMove(horizontalMove);
            controller.Move(horizontalMove+Vector3.up*vertical*Time.deltaTime);
            SyncCamera();
        }
    }
}


