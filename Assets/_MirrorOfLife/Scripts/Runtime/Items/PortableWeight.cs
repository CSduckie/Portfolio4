using UnityEngine;

namespace MirrorOfLife
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody), typeof(StudentWeight))]
    [AddComponentMenu("Mirror Of Life/Items/Portable Weight")]
    public sealed class PortableWeight : SideInteractable, IWeightSupport
    {
        public WeightInventoryController owner;
        public BoxCollider solid;
        public Rigidbody body;
        public StudentWeight weight;
        public Vector3 size = new Vector3(.96f, .52f, 1.12f);
        public string ItemId { get; private set; }
        public bool IsHeld { get; private set; }
        public bool IsSettled { get; private set; }
        public float VerticalSpeed { get; private set; }
        public Collider SupportCollider { get; private set; }
        private Vector3 supportLocalPoint, supportWorldPoint;
        private float planeZ;
        internal Vector3 HalfSize
        {
            get
            {
                Vector3 scale = transform.lossyScale;
                return Vector3.Scale(solid.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) * .5f;
            }
        }

        public PortableWeight() { ageMask = 2; interactionRadius = 2.2f; displayName = "Return weight to inventory"; }
        private void Awake() { ConfigureBody(); }
        private void ConfigureBody()
        {
            if (solid == null) solid = GetComponent<BoxCollider>();
            if (body == null) body = GetComponent<Rigidbody>();
            if (weight == null) weight = GetComponent<StudentWeight>();
            size = new Vector3(Mathf.Max(.05f, size.x), Mathf.Max(.05f, size.y), Mathf.Max(.05f, size.z));
            solid.center = Vector3.zero; solid.size = size; solid.isTrigger = IsHeld;
            body.useGravity = false; body.isKinematic = true;
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.detectCollisions = true;
            weight.body = body; weight.weightColliders = new Collider[] { solid };
            body.mass = Mathf.Max(.001f, weight.mass);
        }
        internal void BeginPlacement(WeightInventoryController controller, string id, Vector3 position)
        {
            IsHeld = true;
            ConfigureBody(); owner = controller; session = controller.session; ItemId = id;
            planeZ = position.z;
            IsHeld = true; weight.SetHeld(true); VerticalSpeed = 0; IsSettled = false; SupportCollider = null;
            ApplyPose(position, Quaternion.identity);
        }
        internal void ApplyPose(Vector3 position, Quaternion rotation)
        {
            position.z = planeZ;
            body.position = position; body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation); Physics.SyncTransforms();
        }
        internal void Release()
        {
            IsHeld = false; solid.isTrigger = false; weight.SetHeld(false);
            VerticalSpeed = 0; IsSettled = false; SupportCollider = null;
            Physics.SyncTransforms();
        }
        internal void Store()
        {
            IsHeld = false; weight.SetHeld(true); VerticalSpeed = 0; IsSettled = false; SupportCollider = null;
            gameObject.SetActive(false);
        }
        public override bool CanInteract(GameSession user)
        { return base.CanInteract(user) && owner != null && owner.CanRecall(this); }
        public override string GetPrompt(GameSession user)
        { return owner != null ? owner.recallKey + " / Return weight to inventory" : "Weight controller is not configured"; }
        public override bool TryInteract(GameSession user)
        { return CanInteract(ResolveSession(user)) && owner.TryRecall(this); }

        internal bool Obstacle(Collider other)
        {
            if (other == null || other.transform.IsChildOf(transform) || other.isTrigger || !other.enabled ||
                !other.gameObject.activeInHierarchy) return false;
            if (owner == null || session == null || session.side == null) return false;
            if (other == session.side.GetComponent<CharacterController>()) return true;
            return (owner.CollisionMask & (1 << other.gameObject.layer)) != 0;
        }
        private bool Supports(Collider other)
        {
            if (!Obstacle(other)) return false;
            Bounds a = solid.bounds, b = other.bounds;
            return Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x) > .003f &&
                Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z) > .003f;
        }
        internal float PlayerClearance(Vector3 direction, float maximum, Collider ignored, out Collider obstruction)
        {
            obstruction = null;
            var actor = session.side.GetComponent<CharacterController>();
            if (actor == null || actor == ignored || !actor.enabled || !actor.gameObject.activeInHierarchy) return maximum;
            Bounds bounds = actor.bounds; Vector3 scale = actor.transform.lossyScale;
            float radius = Mathf.Min(bounds.extents.y, actor.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            float half = Mathf.Max(0, bounds.extents.y - radius);
            float clearance = owner.GroundClearance;
            // Symmetric capsule casting also sees controllers omitted by Rigidbody.SweepTestAll.
            foreach (var hit in Physics.CapsuleCastAll(bounds.center + Vector3.up * half,
                bounds.center - Vector3.up * half, radius, -direction, maximum + clearance,
                Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (hit.collider == solid && Vector3.Dot(hit.normal, direction) > .05f)
                {
                    float distance = Mathf.Max(0, hit.distance - clearance);
                    if (distance < maximum) { maximum = distance; obstruction = actor; }
                }
            return maximum;
        }
        internal void Translate(Vector3 delta) { ApplyPose(transform.position + delta, transform.rotation); }
        internal void SyncSupportPose()
        {
            if (SupportCollider == null) return;
            supportWorldPoint = transform.position;
            supportLocalPoint = SupportCollider.transform.InverseTransformPoint(supportWorldPoint);
        }
        private void RememberSupport(Collider contact)
        {
            // A head blocks a falling weight without turning Jay into its horizontal carrier.
            SupportCollider = contact is CharacterController ? null : contact;
            SyncSupportPose();
        }
        private void FollowSupport()
        {
            if (!IsSettled || !Obstacle(SupportCollider)) { SupportCollider = null; return; }
            Vector3 next = SupportCollider.transform.TransformPoint(supportLocalPoint);
            Vector3 delta = next - supportWorldPoint; delta.z = 0;
            if (delta.sqrMagnitude < .000000001f) return;
            float moved = owner.CarryStack(this, delta);
            if (moved < delta.magnitude - .00001f) { SupportCollider = null; IsSettled = false; }
        }
        internal void TickGravity(float dt)
        {
            if (owner == null || !owner.GravityRunning || IsHeld || !isActiveAndEnabled || dt <= 0) return;
            Physics.SyncTransforms(); FollowSupport();
            VerticalSpeed = Mathf.Max(-Mathf.Max(.1f, owner.maximumFallSpeed),
                VerticalSpeed - Mathf.Max(0, owner.gravity) * dt);
            float requested = Mathf.Max(0, -VerticalSpeed * dt);
            if (requested <= 0) return;
            float allowed = requested;
            Collider landedOn = null;
            foreach (var hit in body.SweepTestAll(Vector3.down, requested + owner.GroundClearance, QueryTriggerInteraction.Ignore))
            {
                if (!Supports(hit.collider) || hit.normal.y <= .05f) continue;
                float distance = Mathf.Max(0, hit.distance - owner.GroundClearance);
                if (distance < allowed) { allowed = distance; landedOn = hit.collider; }
            }
            Collider player;
            allowed = PlayerClearance(Vector3.down, allowed, null, out player);
            if (player != null) landedOn = player;
            IsSettled = allowed < requested - .000001f;
            if (allowed > 0) Translate(Vector3.down * allowed);
            if (IsSettled) VerticalSpeed = 0;
            RememberSupport(IsSettled ? landedOn : null);
            if (solid.bounds.max.y < session.tuning.outOfBoundsY) owner.RecoverLostWeight(this);
        }
    }
}

