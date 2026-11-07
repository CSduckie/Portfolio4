using UnityEngine;

namespace MirrorOfLife
{
    [RequireComponent(typeof(BoxCollider), typeof(StudentWeight))]
    public sealed class AdultWorkSuitcase : SideInteractable, IWeightSupport
    {
        public AdultSuitcaseController owner;
        public BoxCollider solid;
        public StudentWeight weight;
        public string documentsItemId = "work_documents";
        public float filledMass = 3f;
        public bool IsHeld { get; private set; }
        public bool IsSettled { get; private set; }
        public Collider SupportCollider { get; private set; }
        public bool IsFilled { get { return session != null && session.State != null &&
            session.State.CanUse(owner != null ? owner.suitcaseItemId : "suitcase") && session.State.CanUse(documentsItemId) &&
            (owner == null || owner.inventorySuitcase == null || (owner.inventorySuitcase == this && owner.IsCollected)); } }
        private Vector3 home;
        private float verticalSpeed;
        public AdultWorkSuitcase() { ageMask = 4; interactionRadius = 2.4f; displayName = "Move work suitcase"; }
        private void Awake()
        {
            EnsureReferences(); home = transform.position;
        }
        private void EnsureReferences()
        {
            if (solid == null) solid = GetComponent<BoxCollider>();
            if (weight == null) weight = GetComponent<StudentWeight>();
            weight.weightColliders = new Collider[] { solid };
        }
        internal void ConfigureInventory(AdultSuitcaseController controller)
        {
            owner = controller; session = controller.session; documentsItemId = controller.documentsItemId;
            EnsureReferences(); RefreshMass();
        }
        internal void StoreInInventory()
        {
            EnsureReferences(); IsHeld = false; IsSettled = false; SupportCollider = null; verticalSpeed = 0;
            weight.SetHeld(true); solid.isTrigger = false; gameObject.SetActive(false);
        }
        private void Update()
        {
            RefreshMass();
            if (owner != null) TickGravity(Time.deltaTime);
        }
        public void RefreshMass()
        {
            if (weight == null) return;
            weight.mass = Mathf.Max(.01f, filledMass);
            weight.SetHeld(IsHeld || !IsFilled);
        }
        public override bool CanInteract(GameSession user)
        { return base.CanInteract(user) && owner != null && owner.CanLift(this); }
        public override string GetPrompt(GameSession user)
        { return IsFilled ? "E / Lift suitcase filled with work documents" : "Collect work documents in the room to fill this suitcase."; }
        public override bool TryInteract(GameSession user)
        { return CanInteract(ResolveSession(user)) && owner.TryLift(this); }
        internal void SetHeld(bool value)
        {
            EnsureReferences();
            IsHeld = value; solid.isTrigger = value;
            IsSettled = false; SupportCollider = null; verticalSpeed = 0;
            RefreshMass(); Physics.SyncTransforms();
        }
        internal Vector3 HalfSize
        { get { var s = transform.lossyScale; return Vector3.Scale(solid.size,
            new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z))) * .5f; } }
        internal Vector3 Center { get { return transform.TransformPoint(solid.center); } }
        internal bool IsObstacle(Collider other)
        { return other != null && other.enabled && !other.isTrigger && !other.transform.IsChildOf(transform) &&
            (owner == null || other != owner.SourceReservation) && other.gameObject.activeInHierarchy; }
        public void TickGravity(float dt)
        {
            if (IsHeld || session == null || session.State == null || session.State.Mode != WorldMode.Side || !session.SideRunning || owner == null ||
                !isActiveAndEnabled || !solid.enabled || dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            dt = Mathf.Min(dt, .1f);
            Physics.SyncTransforms();
            verticalSpeed = Mathf.Max(-14f, verticalSpeed - owner.gravity * dt);
            float distance = -verticalSpeed * dt, allowed = distance;
            Collider support = null;
            Vector3 half = HalfSize;
            Vector3 probe = new Vector3(Mathf.Max(.001f, half.x - .002f), Mathf.Max(.001f, half.y - .002f), Mathf.Max(.001f, half.z - .002f));
            var actor = session.side != null ? session.side.GetComponent<CharacterController>() : null;
            bool blocksActor = AdultPlacementGeometry.BlocksActor(solid, actor);
            int mask = owner.collisionMask.value & ~solid.excludeLayers.value;
            if (blocksActor) mask |= 1 << actor.gameObject.layer;
            foreach (var hit in Physics.BoxCastAll(Center, probe, Vector3.down,
                transform.rotation, distance + .018f, mask, QueryTriggerInteraction.Ignore))
            {
                if (!IsObstacle(hit.collider) || hit.normal.y <= .05f) continue;
                float clearance = Mathf.Max(0, hit.distance - .012f);
                if (clearance < allowed) { allowed = clearance; support = hit.collider; }
            }
            if (blocksActor && actor.enabled)
                foreach (var hit in Physics.BoxCastAll(Center, half, Vector3.down, transform.rotation,
                    distance + .018f, 1 << actor.gameObject.layer, QueryTriggerInteraction.Ignore))
                    if (hit.collider == actor)
                    {
                        float clearance = Mathf.Max(0, hit.distance - .012f);
                        if (clearance < allowed) { allowed = clearance; support = actor; }
                    }
            transform.position += Vector3.down * allowed;
            IsSettled = support != null; SupportCollider = support;
            if (IsSettled) verticalSpeed = 0;
            if (solid.bounds.max.y < session.tuning.outOfBoundsY)
            {
                if (owner.RecoverLostSuitcase(this)) return;
                transform.position = home; verticalSpeed = 0; SupportCollider = null; IsSettled = false;
            }
            Physics.SyncTransforms();
        }
    }
}
