using System.Collections.Generic;
using UnityEngine;
namespace MirrorOfLife
{
    // The same cooked hull is the visible platform, the support collider and the swept shape.
    // Gravity is vertical; carriers translate the hull without changing its baked grid quarter-turns.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ProjectedPlatform),typeof(Rigidbody))]
    public sealed class ProjectedBlockGravity : MonoBehaviour
    {
        public MirrorProjection Owner { get; private set; }
        public ProjectedPlatform Platform { get; private set; }
        public CarryableBlock SourceBlock { get; private set; }
        public LifeAge Age { get; private set; }
        public float PlaneZ { get; private set; }
        public float VerticalSpeed { get; private set; }
        public bool IsSettled { get; private set; }
        public bool IsExpired { get; private set; }
        private Rigidbody body;
        private Vector2[] localHull;
        private Quaternion orientation;
        private Collider support;
        private Vector3 supportLocalPoint, supportWorldPoint;
        private sealed class EmbeddedTerrain
        {
            public Collider collider;
            public Vector3 position, scale;
            public Quaternion rotation;
        }
        private readonly List<EmbeddedTerrain> embeddedTerrain = new List<EmbeddedTerrain>();
        public Vector2[] WorldHull
        {
            get
            {
                if(localHull==null || IsExpired || Platform==null || !Platform.HasSnapshot) return new Vector2[0];
                var result=new Vector2[localHull.Length];
                Vector2 position=new Vector2(transform.position.x,transform.position.y);
                for(int i=0;i<result.Length;i++) result[i]=localHull[i]+position;
                return result;
            }
        }
        public void Initialize(MirrorProjection owner,CarryableBlock source,LifeAge age,Vector2[] hull,float z)
        {
            Owner=owner;SourceBlock=source;Age=age;PlaneZ=z;
            Platform=GetComponent<ProjectedPlatform>();body=GetComponent<Rigidbody>();
            body.useGravity=false;body.isKinematic=true;
            body.constraints=RigidbodyConstraints.FreezePositionX|RigidbodyConstraints.FreezePositionZ|RigidbodyConstraints.FreezeRotation;
            body.interpolation=RigidbodyInterpolation.None;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            body.detectCollisions=true;
            orientation=transform.rotation;
            localHull=new Vector2[hull.Length];
            Vector2 position=new Vector2(transform.position.x,transform.position.y);
            for(int i=0;i<hull.Length;i++) localHull[i]=hull[i]-position;
            VerticalSpeed=0f;IsSettled=false;IsExpired=false;support=null;
            Physics.SyncTransforms();
            CaptureEmbeddedTerrain();
        }
        private void CaptureEmbeddedTerrain()
        {
            embeddedTerrain.Clear();
            if (SourceBlock == null || SourceBlock.GetComponent<BookProjectionSource>() == null) return;
            var prop = SourceBlock.GetComponent<LabInteractable>();
            Bounds bounds = Platform.solid.bounds;
            foreach (var collider in Physics.OverlapBox(bounds.center, bounds.extents + Vector3.one * .003f,
                Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                if (!ProjectedPlacementValidator.AllowsBookTerrainOverlap(Owner.session, prop, collider)) continue;
                Vector3 direction; float depth;
                if (!Physics.ComputePenetration(Platform.solid, transform.position, transform.rotation,
                    collider, collider.transform.position, collider.transform.rotation, out direction, out depth) || depth <= .001f) continue;
                embeddedTerrain.Add(new EmbeddedTerrain { collider = collider, position = collider.transform.position,
                    rotation = collider.transform.rotation, scale = collider.transform.lossyScale });
            }
        }
        private bool HasEmbeddedTerrainSupport()
        {
            if (embeddedTerrain.Count == 0) return false;
            bool supported = false;
            var prop = SourceBlock != null ? SourceBlock.GetComponent<LabInteractable>() : null;
            for (int i = embeddedTerrain.Count - 1; i >= 0; i--)
            {
                var anchor = embeddedTerrain[i]; var collider = anchor.collider;
                Vector3 direction; float depth;
                // The allowance belongs to the original static placement. Animated or
                // repositioned geometry must not carry a permanently embedded book.
                bool stillEmbedded = ProjectedPlacementValidator.AllowsBookTerrainOverlap(Owner.session, prop, collider) &&
                    (collider.transform.position - anchor.position).sqrMagnitude < .000001f &&
                    Quaternion.Angle(collider.transform.rotation, anchor.rotation) < .001f &&
                    (collider.transform.lossyScale - anchor.scale).sqrMagnitude < .000001f &&
                    Physics.ComputePenetration(Platform.solid, transform.position, transform.rotation,
                        collider, collider.transform.position, collider.transform.rotation, out direction, out depth) && depth > .001f;
                if (stillEmbedded) supported = true;
                else embeddedTerrain.RemoveAt(i);
            }
            return supported;
        }
        private bool IsObstacle(Collider collider)
        {
            if(collider==null || collider==Platform.solid || collider.isTrigger || !collider.enabled ||
                !collider.gameObject.activeInHierarchy || collider.GetComponentInParent<CheckpointPoint>()!=null) return false;
            var marker=collider.GetComponentInParent<ProgressMarker>();
            if(marker!=null && marker.kind==MarkerKind.Checkpoint) return false;
            var actor=collider as CharacterController;
            if(actor!=null) return Owner.session.side!=null && actor==Owner.session.side.GetComponent<CharacterController>();
            var projected=collider.GetComponentInParent<ProjectedPlatform>();
            if(projected!=null) return projected.HasSnapshot && projected.solid!=null && projected.solid.enabled;
            return Owner.session.side!=null && (Owner.session.side.groundMask.value & (1<<collider.gameObject.layer))!=0;
        }
        private bool Supports(Collider collider)
        {
            if(!IsObstacle(collider)) return false;
            // Convex sweeps can report an upward normal at a neighbouring cell's
            // corner. A shared edge has no horizontal support area and must not
            // suspend the falling block beside a taller step.
            Bounds own=Platform.solid.bounds,other=collider.bounds;
            if(Mathf.Min(own.max.x,other.max.x)-Mathf.Max(own.min.x,other.min.x)<=.003f ||
                Mathf.Min(own.max.z,other.max.z)-Mathf.Max(own.min.z,other.min.z)<=.003f) return false;
            return true;
        }
        private float PlayerClearance(Vector3 direction,float maximum,float clearance,Collider ignored,out Collider obstruction)
        {
            obstruction=null;
            var side=Owner.session.side;
            var actor=side==null ? null : side.GetComponent<CharacterController>();
            if(actor==null || actor==ignored || !actor.enabled || !actor.gameObject.activeInHierarchy) return maximum;
            Bounds bounds=actor.bounds;Vector3 scale=actor.transform.lossyScale;
            float radius=Mathf.Min(bounds.extents.y,actor.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z)));
            float straightHalf=Mathf.Max(0f,bounds.extents.y-radius);
            // Cast the real capsule dimensions towards this block as the symmetric relative
            // motion. This also works when PhysX omits a CharacterController from SweepTestAll.
            foreach(var hit in Physics.CapsuleCastAll(bounds.center+Vector3.up*straightHalf,
                bounds.center-Vector3.up*straightHalf,radius,-direction,maximum+clearance,
                Physics.AllLayers,QueryTriggerInteraction.Ignore))
                if(hit.collider==Platform.solid && Vector3.Dot(hit.normal,direction)>.05f)
                {
                    float distance=Mathf.Max(0f,hit.distance-clearance);
                    if(distance<maximum) { maximum=distance;obstruction=actor; }
                }
            return maximum;
        }
        private void Translate(Vector3 delta)
        {
            Vector3 position=body.position+delta;
            position.z=PlaneZ;
            body.position=position;body.rotation=orientation;
            transform.SetPositionAndRotation(position,orientation);
            Physics.SyncTransforms();
        }
        private void RememberSupport(Collider collider)
        {
            // Jay's head blocks falling geometry but must never carry that geometry away.
            support=collider is CharacterController ? null : collider;
            if(support==null) return;
            supportWorldPoint=body.position;
            supportLocalPoint=support.transform.InverseTransformPoint(supportWorldPoint);
        }
        private void FollowSupport(float clearance)
        {
            if(!IsSettled || !IsObstacle(support)) { support=null;return; }
            Vector3 next=support.transform.TransformPoint(supportLocalPoint);
            Vector3 delta=next-supportWorldPoint;
            supportWorldPoint=next;
            delta.z=0; // Projected geometry remains on the side-world plane.
            float requested=delta.magnitude;
            if(requested<=.000001f) return;
            Vector3 direction=delta/requested;
            float allowed=requested;
            var side=Owner.session.side;
            var rider=side!=null && side.Grounded && side.SupportCollider==Platform.solid ? side : null;
            Collider passenger=rider==null ? null : rider.GetComponent<CharacterController>();
            foreach(var hit in body.SweepTestAll(direction,requested+clearance,QueryTriggerInteraction.Ignore))
            {
                // The supporting pan has already moved; it can overlap its passenger at the old pose.
                if(hit.collider==support || hit.collider==passenger || !IsObstacle(hit.collider) || Vector3.Dot(hit.normal,direction)>=-.05f) continue;
                allowed=Mathf.Min(allowed,Mathf.Max(0f,hit.distance-clearance));
            }
            Collider player;
            allowed=PlayerClearance(direction,allowed,clearance,passenger!=null ? passenger : support,out player);
            // Lift a rider first so its head clearance limits this block as well. When descending,
            // move the support away first; otherwise the old top face blocks the controller's descent.
            if(rider!=null && direction.y>0f && allowed>0f)
            {
                Vector3 before=rider.transform.position;
                rider.ApplyExternalDisplacement(direction*allowed);
                allowed=Mathf.Min(allowed,Mathf.Max(0f,Vector3.Dot(rider.transform.position-before,direction)));
            }
            if(allowed>0f) Translate(direction*allowed);
            if(rider!=null)
            {
                if(direction.y<=0f && allowed>0f) rider.ApplyExternalDisplacement(direction*allowed);
                rider.SyncSupportPose(Platform.solid);
            }
            if(allowed<requested-.000001f) { support=null;IsSettled=false; }
        }
        private float FlushSupportClearance(float maximum, float clearance, out Collider obstruction)
        {
            obstruction = null;
            float probe = maximum + clearance;
            Collider solid = Platform.solid;
            Bounds swept = solid.bounds;
            swept.Encapsulate(swept.min + Vector3.down * probe);
            swept.Expand(.006f);
            Vector3 proposed = solid.transform.position + Vector3.down * probe;
            foreach (var candidate in Physics.OverlapBox(swept.center, swept.extents,
                Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                // CharacterController clearance uses the separate full-capsule cast.
                if (candidate is CharacterController || !Supports(candidate)) continue;
                Vector3 normal; float depth;
                // Check the real convex shape at a hypothetical lower pose. No body,
                // renderer or collider is temporarily moved during this fallback.
                if (!Physics.ComputePenetration(solid, proposed, solid.transform.rotation,
                    candidate, candidate.transform.position, candidate.transform.rotation,
                    out normal, out depth) || normal.y <= .05f) continue;
                float distance = Mathf.Max(0f, probe - depth / normal.y - clearance);
                if (distance < maximum) { maximum = distance; obstruction = candidate; }
            }
            return maximum;
        }
        public void Tick(float dt)
        {
            if(Owner==null || !Owner.GravityRunning || SourceBlock==null || !SourceBlock.IsSuspended ||
                Platform==null || !Platform.HasSnapshot || IsExpired || dt<=0f || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            float clearance=Mathf.Max(.0005f,Owner.projectionGroundClearance);
            Physics.SyncTransforms();
            if (HasEmbeddedTerrainSupport())
            {
                // Intentional book/terrain overlap is a support contact, not an error
                // to depenetrate or an initial-overlap sweep that should fall through.
                IsSettled = true; VerticalSpeed = 0; support = null;
                return;
            }
            FollowSupport(clearance);
            VerticalSpeed=Mathf.Max(-Mathf.Max(.1f,Owner.maximumProjectionFallSpeed),
                VerticalSpeed-Mathf.Max(0f,Owner.projectionGravityAcceleration)*dt);
            float requested=Mathf.Max(0f,-VerticalSpeed*dt);
            if(requested<=0f) return;
            Physics.SyncTransforms();
            float allowed=requested;
            Collider landedOn=null;
            foreach(var hit in body.SweepTestAll(Vector3.down,requested+clearance,QueryTriggerInteraction.Ignore))
            {
                // A vertical side wall is not support. Keep triangles and 45-degree terrain exact.
                if(!Supports(hit.collider) || hit.normal.y<=.05f) continue;
                float distance=Mathf.Max(0f,hit.distance-clearance);
                if(distance<allowed) { allowed=distance;landedOn=hit.collider; }
            }
            // A convex sweep may omit a collider already touching at its initial pose.
            // Resolve that case before any actual downward translation can penetrate it.
            if (landedOn == null)
            {
                Collider flushSupport;
                allowed = FlushSupportClearance(allowed, clearance, out flushSupport);
                if (flushSupport != null) landedOn = flushSupport;
            }
            Collider playerSupport;
            allowed=PlayerClearance(Vector3.down,allowed,clearance,null,out playerSupport);
            if(playerSupport!=null) landedOn=playerSupport;
            IsSettled=allowed<requested-.000001f;
            if(allowed>0f) Translate(Vector3.down*allowed);
            if(IsSettled) VerticalSpeed=0f;
            RememberSupport(IsSettled ? landedOn : null);
            if(Platform.solid.bounds.max.y<Owner.session.tuning.outOfBoundsY)
            {
                IsExpired=true;IsSettled=false;VerticalSpeed=0f;support=null;
                Platform.ClearSnapshot();
            }
        }
        public void Stop()
        {
            SourceBlock=null;localHull=null;VerticalSpeed=0f;IsSettled=false;IsExpired=false;support=null;
            embeddedTerrain.Clear();
            if(Platform==null) Platform=GetComponent<ProjectedPlatform>();
            if(Platform!=null) Platform.ClearSnapshot();
        }
    }
}


