using System;
using UnityEngine;

namespace MirrorOfLife
{
    [DefaultExecutionOrder(-60)]
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    [AddComponentMenu("Mirror Of Life/Adult/Draggable Block")]
    public sealed class AdultDraggableBlock : MonoBehaviour
    {
        public GameSession session;
        public BoxCollider solid;
        [Tooltip("Optional drag/drop area: the complete block must fit inside it. Its collider may be disabled; gravity still falls normally outside the area.")]
        public BoxCollider movementBounds;
        [Tooltip("Optional snap targets. Clear positions outside these targets remain valid.")]
        public Transform[] placementSlots = Array.Empty<Transform>();
        [Min(.01f)] public float slotTolerance = .4f;
        public bool snapToSlots = true;
        [Tooltip("When snapping onto a higher ledge, check the vertical lift before sliding onto it.")]
        public bool liftIntoRaisedSlots;
        public bool showOutline = true;
        public Color outlineColor = new Color(.45f, .78f, 1f, 1f);
        [Tooltip("Apply gravity from scene entry and after recovery, even before the first mouse placement.")]
        public bool startWithGravity;
        [Tooltip("Use planar rigidbody physics so an overhanging block can tip. Off preserves the original upright-only gravity behaviour.")]
        public bool allowPhysicalTipping;
        [Min(0)] public float tippingAngularDamping = .25f;
        [Min(.1f)] public float maximumAngularSpeed = 4f;
        [Min(0)] public float gravity = 22f;
        [Min(.1f)] public float maximumFallSpeed = 14f;
        [Min(.0005f)] public float groundClearance = .004f;
        public Vector3 HomePosition { get; private set; }
        public bool HasBeenPlaced { get; private set; }
        public bool IsDragPaused { get; private set; }
        public bool IsSettled { get; private set; }
        public bool RecoveryPending { get; private set; }
        public float VerticalSpeed { get; private set; }
        public Collider SupportCollider { get; private set; }
        private Rigidbody body;
        private float planeZ;
        private int collisionMask = Physics.DefaultRaycastLayers;
        private Renderer[] recoveryRenderers;
        private bool[] recoveryVisibility;
        private LineRenderer outline;
        private Material material;
        private Quaternion homeRotation;
        private Vector3 suspendedVelocity, suspendedAngularVelocity;
        internal AdultMouseController RegisteredController { get; private set; }
        private void Awake()
        {
            if (solid == null) solid = GetComponent<BoxCollider>();
            body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.useGravity = false; body.isKinematic = true;
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            HomePosition = transform.position; planeZ = HomePosition.z;
            homeRotation = transform.rotation;
            HasBeenPlaced = startWithGravity;
        }
        private void OnEnable() { RegisterAvailableController(); }
        private void Start() { RegisterAvailableController(); }
        private void RegisterAvailableController()
        {
            if (!Application.isPlaying) return;
            var controller = AdultMouseController.FindControllerFor(this);
            if (controller != null) controller.RegisterTarget(this);
        }
        internal void RegisteredWith(AdultMouseController controller)
        { RegisteredController = controller; session = controller.session; }
        internal void UnregisteredFrom(AdultMouseController controller)
        { if (RegisteredController == controller) RegisteredController = null; }
        private void Update() { TickGravity(Time.deltaTime); }
        private void FixedUpdate()
        {
            if (!allowPhysicalTipping) return;
            bool running = PhysicalGravityRunning;
            SetPhysicalActivity(running);
            if (!running) return;
            // Keep gravity tunable per block while the solver handles contacts and
            // torque around a ledge. Lock only the axes outside the 2D plane.
            Vector3 velocity = body.linearVelocity;
            velocity.z = 0;
            velocity.y = Mathf.Max(-Mathf.Max(.1f, maximumFallSpeed), velocity.y - Mathf.Max(0, gravity) * Time.fixedDeltaTime);
            body.linearVelocity = velocity;
            body.angularDamping = Mathf.Max(0, tippingAngularDamping);
            body.maxAngularVelocity = Mathf.Max(.1f, maximumAngularSpeed);
        }
        internal void PauseForDrag(GameSession user, int mask)
        {
            session = user; collisionMask = mask; IsDragPaused = true;
            if (allowPhysicalTipping) SetPhysicalActivity(false);
            // Keep position, velocity and support intact. The source remains solid.
        }
        internal void ResumeAfterCancelledDrag() { IsDragPaused = false; }
        internal void CommitPlacement(Vector3 position)
        {
            if (allowPhysicalTipping) { SetPhysicalActivity(false); ClearPhysicalMomentum(); }
            SetPosition(position);
            HasBeenPlaced = true; IsDragPaused = false; IsSettled = false;
            VerticalSpeed = 0; SupportCollider = null;
        }
        private void SetPosition(Vector3 position)
        {
            position.z = planeZ;
            body.position = position; body.rotation = transform.rotation;
            transform.position = position; Physics.SyncTransforms();
        }
        private bool GravityRunning
        {
            get { return session != null && session.State != null && session.State.Mode == WorldMode.Side &&
                session.SideRunning && isActiveAndEnabled && !IsDragPaused; }
        }
        private bool PhysicalGravityRunning
        {
            get { return GravityRunning && HasBeenPlaced && !RecoveryPending && solid != null && solid.enabled && !solid.isTrigger; }
        }
        private void SetPhysicalActivity(bool active)
        {
            if (body == null) return;
            if (active)
            {
                if (!body.isKinematic) return;
                body.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
                body.isKinematic = false;
                body.useGravity = false;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.linearVelocity = suspendedVelocity;
                body.angularVelocity = suspendedAngularVelocity;
                body.WakeUp();
            }
            else if (!body.isKinematic)
            {
                suspendedVelocity = body.linearVelocity;
                suspendedAngularVelocity = body.angularVelocity;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.isKinematic = true;
            }
        }
        private void ClearPhysicalMomentum()
        {
            suspendedVelocity = suspendedAngularVelocity = Vector3.zero;
            if (body != null && !body.isKinematic)
            { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        }
        private void OnCollisionEnter(Collision contact) { ObservePhysicalSupport(contact); }
        private void OnCollisionStay(Collision contact) { ObservePhysicalSupport(contact); }
        private void ObservePhysicalSupport(Collision contact)
        {
            if (!allowPhysicalTipping || !PhysicalGravityRunning || contact.collider is CharacterController) return;
            for (int i = 0; i < contact.contactCount; i++)
                if (contact.GetContact(i).normal.y > .2f)
                { SupportCollider = contact.collider; return; }
        }
        private void OnCollisionExit(Collision contact)
        {
            if (allowPhysicalTipping && SupportCollider == contact.collider)
            { SupportCollider = null; IsSettled = false; }
        }
        private bool Obstacle(Collider other)
        {
            if (other == null || !other.enabled || other.isTrigger || !other.gameObject.activeInHierarchy ||
                other.transform.IsChildOf(transform)) return false;
            if (session.side != null && other == session.side.GetComponent<CharacterController>()) return true;
            return (collisionMask & (1 << other.gameObject.layer)) != 0;
        }
        private bool Supports(Collider other)
        {
            if (!Obstacle(other)) return false;
            Bounds a = solid.bounds, b = other.bounds;
            return Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x) > .003f &&
                Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z) > .003f;
        }
        private float PlayerClearance(float maximum, float clearance, out Collider obstruction)
        {
            obstruction = null;
            var actor = session.side != null ? session.side.GetComponent<CharacterController>() : null;
            if (actor == null || !actor.enabled || !actor.gameObject.activeInHierarchy) return maximum;
            Bounds bounds = actor.bounds; Vector3 scale = actor.transform.lossyScale;
            float radius = Mathf.Min(bounds.extents.y, actor.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            float half = Mathf.Max(0, bounds.extents.y - radius);
            // Relative capsule motion catches controllers omitted from a rigidbody sweep.
            foreach (var hit in Physics.CapsuleCastAll(bounds.center + Vector3.up * half,
                bounds.center - Vector3.up * half, radius, Vector3.up, maximum + clearance,
                Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (hit.collider == solid && hit.normal.y < -.05f)
                {
                    float distance = Mathf.Max(0, hit.distance - clearance);
                    if (distance < maximum) { maximum = distance; obstruction = actor; }
                }
            return maximum;
        }
        private float FlushSupportClearance(float maximum, float clearance, out Collider obstruction)
        {
            obstruction = null;
            float probe = maximum + clearance;
            Bounds swept = solid.bounds; swept.Encapsulate(swept.min + Vector3.down * probe); swept.Expand(.006f);
            Vector3 proposed = transform.position + Vector3.down * probe;
            foreach (var candidate in Physics.OverlapBox(swept.center, swept.extents, Quaternion.identity,
                Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                if (candidate is CharacterController || !Supports(candidate)) continue;
                Vector3 normal; float depth;
                if (!Physics.ComputePenetration(solid, proposed, transform.rotation, candidate,
                    candidate.transform.position, candidate.transform.rotation, out normal, out depth) || normal.y <= .05f) continue;
                float distance = Mathf.Max(0, probe - depth / normal.y - clearance);
                if (distance < maximum) { maximum = distance; obstruction = candidate; }
            }
            return maximum;
        }
        public void TickGravity(float dt)
        {
            if (allowPhysicalTipping)
            {
                // Physics runs on FixedUpdate, but freeze immediately when a room,
                // menu, book, transition, or mouse-drag pauses the side world.
                SetPhysicalActivity(PhysicalGravityRunning);
                if (!GravityRunning) return;
                if (RecoveryPending) { TryRecover(); return; }
                if (!PhysicalGravityRunning) return;
                VerticalSpeed = body.linearVelocity.y;
                IsSettled = SupportCollider != null && SupportCollider.enabled &&
                    body.linearVelocity.sqrMagnitude < .0025f && body.angularVelocity.sqrMagnitude < .0025f;
                if (session.tuning != null && solid.bounds.max.y < session.tuning.outOfBoundsY) TryRecover();
                return;
            }
            if (!GravityRunning || !AdultPlacementGeometry.Finite(dt) || dt <= 0) return;
            if (RecoveryPending) { TryRecover(); return; }
            if (!HasBeenPlaced || solid == null || !solid.enabled || solid.isTrigger) return;
            float remaining = Mathf.Min(dt, .25f);
            while (remaining > .000001f && HasBeenPlaced && !RecoveryPending)
            {
                float step = Mathf.Min(.02f, remaining); remaining -= step;
                SimulateFall(step);
            }
        }
        private void SimulateFall(float dt)
        {
            Physics.SyncTransforms();
            float clearance = Mathf.Max(.0005f, groundClearance);
            VerticalSpeed = Mathf.Max(-Mathf.Max(.1f, maximumFallSpeed), VerticalSpeed - Mathf.Max(0, gravity) * dt);
            float requested = Mathf.Max(0, -VerticalSpeed * dt);
            if (requested <= 0) return;
            float allowed = requested; Collider support = null;
            foreach (var hit in body.SweepTestAll(Vector3.down, requested + clearance, QueryTriggerInteraction.Ignore))
            {
                if (!Supports(hit.collider) || hit.normal.y <= .05f) continue;
                float distance = Mathf.Max(0, hit.distance - clearance);
                if (distance < allowed) { allowed = distance; support = hit.collider; }
            }
            Collider flush;
            allowed = FlushSupportClearance(allowed, clearance, out flush);
            if (flush != null) support = flush;
            Collider player;
            allowed = PlayerClearance(allowed, clearance, out player);
            if (player != null) support = player;
            // Keep the complete actor shape and the destination overlap check even
            // when a sweep reports no contact at a touching convex boundary.
            if (allowed > 0 && !AdultPlacementGeometry.Clear(solid, transform.position + Vector3.down * allowed,
                transform.rotation, collisionMask, session))
            {
                float low = 0, high = allowed;
                for (int i = 0; i < 10; i++)
                {
                    float middle = (low + high) * .5f;
                    if (AdultPlacementGeometry.Clear(solid, transform.position + Vector3.down * middle,
                        transform.rotation, collisionMask, session)) low = middle;
                    else high = middle;
                }
                allowed = Mathf.Max(0, low - clearance);
            }
            IsSettled = allowed < requested - .000001f;
            if (allowed > 0) SetPosition(transform.position + Vector3.down * allowed);
            if (IsSettled) VerticalSpeed = 0;
            SupportCollider = IsSettled && !(support is CharacterController) ? support : null;
            if (session.tuning != null && solid.bounds.max.y < session.tuning.outOfBoundsY) TryRecover();
        }
        private bool TryRecoveryPosition(out Vector3 result)
        {
            result = HomePosition;
            Quaternion rotation = allowPhysicalTipping ? homeRotation : transform.rotation;
            if (AdultPlacementGeometry.Clear(solid, result, rotation, collisionMask, session)) return true;
            // A player or another free block may now occupy home. Search a bounded
            // nearby clear pose instead of restoring a solid through that occupant.
            for (int ring = 1; ring <= 8; ring++)
                for (int x = -1; x <= 1; x++)
                    for (int y = 0; y <= 1; y++)
                    {
                        result = HomePosition + new Vector3(x * ring * .5f, y * ring * .5f, 0);
                        if (AdultPlacementGeometry.Clear(solid, result, rotation, collisionMask, session)) return true;
                    }
            return false;
        }
        private void TryRecover()
        {
            if (allowPhysicalTipping) { SetPhysicalActivity(false); ClearPhysicalMomentum(); }
            Vector3 position;
            if (TryRecoveryPosition(out position))
            {
                if (allowPhysicalTipping) { transform.rotation = homeRotation; body.rotation = homeRotation; }
                SetPosition(position); solid.enabled = true;
                if (recoveryRenderers != null)
                    for (int i = 0; i < recoveryRenderers.Length; i++)
                        if (recoveryRenderers[i] != null) recoveryRenderers[i].enabled = recoveryVisibility[i];
                recoveryRenderers = null; recoveryVisibility = null;
                RecoveryPending = false; HasBeenPlaced = startWithGravity; IsSettled = false;
                VerticalSpeed = 0; SupportCollider = null;
                session.Tell("The fallen mouse block returned to a clear position near its starting point.");
                return;
            }
            if (RecoveryPending) return;
            // Retry on subsequent active 2D frames; do not permanently lose the
            // instance or materialize it inside an occupied recovery area.
            RecoveryPending = true; solid.enabled = false; VerticalSpeed = 0; IsSettled = false; SupportCollider = null;
            recoveryRenderers = GetComponentsInChildren<Renderer>(true);
            recoveryVisibility = new bool[recoveryRenderers.Length];
            for (int i = 0; i < recoveryRenderers.Length; i++)
            { recoveryVisibility[i] = recoveryRenderers[i].enabled; recoveryRenderers[i].enabled = false; }
            session.Tell("The mouse block is waiting for its starting area to become clear.");
        }
        private void LateUpdate()
        {
            if (solid == null) return;
            if (outline == null) outline = AdultPlacementGeometry.MakeOutline("Mouse draggable outline", transform, out material);
            outline.enabled = showOutline && !RecoveryPending;
            AdultPlacementGeometry.Draw(outline, solid, transform.position, transform.rotation, outlineColor);
        }
        // The passive silhouette presenter executes after this component's LateUpdate.
        // Suppression lasts one rendered frame; the ordinary LateUpdate restores the
        // configured availability line when hover/white drawing stops. Drag preview is separate.
        internal void SuppressAvailabilityOutlineForFrame()
        {
            if (outline != null) outline.enabled = false;
        }
        public bool ResolvePlacement(Vector3 requested, out Vector3 result, bool allowSnap = true)
        { bool snapped; return ResolvePlacement(requested, out result, out snapped, allowSnap); }
        public bool IsWithinMovementBounds(Vector3 position, Quaternion rotation)
        {
            if (!AdultPlacementGeometry.Finite(position) || !AdultPlacementGeometry.Finite(rotation.x) ||
                !AdultPlacementGeometry.Finite(rotation.y) || !AdultPlacementGeometry.Finite(rotation.z) ||
                !AdultPlacementGeometry.Finite(rotation.w) || Quaternion.Dot(rotation, rotation) < .000001f) return false;
            if (movementBounds == null) return true;
            var shape = solid != null ? solid : GetComponent<BoxCollider>();
            if (shape == null || movementBounds.transform.IsChildOf(transform)) return false;
            Vector3 size = movementBounds.size, scale = movementBounds.transform.lossyScale;
            Vector3 shapeSize = shape.size, shapeScale = shape.transform.lossyScale;
            if (!PositiveSize(size) || !PositiveSize(shapeSize) || !NonZeroScale(scale) || !NonZeroScale(shapeScale) ||
                !AdultPlacementGeometry.Finite(movementBounds.center) || !AdultPlacementGeometry.Finite(shape.center)) return false;
            Vector3 half = shapeSize * .5f, areaHalf = size * .5f;
            Quaternion change = rotation.normalized * Quaternion.Inverse(transform.rotation);
            // Transform all eight actual collider corners, including an offset centre
            // and parent scale. World AABBs would reject valid rotated boxes or admit
            // corners outside a rotated movement area.
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 corner = shape.center + Vector3.Scale(half, new Vector3(x, y, z));
                        Vector3 world = position + change * (shape.transform.TransformPoint(corner) - transform.position);
                        Vector3 local = movementBounds.transform.InverseTransformPoint(world) - movementBounds.center;
                        if (!AdultPlacementGeometry.Finite(local) ||
                            Mathf.Abs(local.x) > areaHalf.x + .0001f / Mathf.Abs(scale.x) ||
                            Mathf.Abs(local.y) > areaHalf.y + .0001f / Mathf.Abs(scale.y) ||
                            Mathf.Abs(local.z) > areaHalf.z + .0001f / Mathf.Abs(scale.z)) return false;
                    }
            return true;
        }
        private static bool PositiveSize(Vector3 size)
        { return AdultPlacementGeometry.Finite(size) && size.x > 0 && size.y > 0 && size.z > 0; }
        private static bool NonZeroScale(Vector3 scale)
        { return AdultPlacementGeometry.Finite(scale) && Mathf.Abs(scale.x) > .000001f && Mathf.Abs(scale.y) > .000001f && Mathf.Abs(scale.z) > .000001f; }
        public bool ResolvePlacement(Vector3 requested, out Vector3 result, out bool snapped, bool allowSnap = true)
        {
            result = requested; snapped = false;
            if (!AdultPlacementGeometry.Finite(requested)) return false;
            if (!allowSnap || !snapToSlots || placementSlots == null || placementSlots.Length == 0)
                return IsWithinMovementBounds(result, transform.rotation);
            Transform nearest = null; float distance = slotTolerance * slotTolerance;
            foreach (var slot in placementSlots)
            {
                if (slot == null || !AdultPlacementGeometry.Finite(slot.position) || Mathf.Abs(slot.position.z - transform.position.z) > .01f) continue;
                float d = ((Vector2)(slot.position - requested)).sqrMagnitude;
                if (d <= distance) { nearest = slot; distance = d; }
            }
            if (nearest != null)
            {
                Vector3 candidate = new Vector3(nearest.position.x, nearest.position.y, transform.position.z);
                if (IsWithinMovementBounds(candidate, transform.rotation)) { result = candidate; snapped = true; return true; }
            }
            // A nearby slot outside the area must not steal a legal free position.
            return IsWithinMovementBounds(result, transform.rotation);
        }
        private void OnDisable()
        {
            if (allowPhysicalTipping) SetPhysicalActivity(false);
            if (RegisteredController != null)
            {
                if (RegisteredController.DraggedBlock == this) RegisteredController.CancelDrag();
                // A disabled behaviour can still leave a solid in a doorway. Keep
                // that entity registered for door safety until its object is inactive.
                if (!gameObject.activeInHierarchy) RegisteredController.UnregisterTarget(this);
            }
            if (outline != null) outline.enabled = false;
        }
        private void OnDestroy()
        {
            if (RegisteredController != null) RegisteredController.UnregisterTarget(this);
            if (material != null) Destroy(material);
        }
    }

    internal static class AdultPlacementGeometry
    {
        internal static bool Finite(float n) { return !float.IsNaN(n) && !float.IsInfinity(n); }
        internal static bool Finite(Vector3 p) { return Finite(p.x) && Finite(p.y) && Finite(p.z); }
        internal static Vector3 Half(BoxCollider box)
        {
            var s = box.transform.lossyScale;
            return Vector3.Scale(box.size, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z))) * .5f;
        }
        internal static Vector3 Center(BoxCollider box, Vector3 position, Quaternion rotation)
        { return position + rotation * Vector3.Scale(box.center, box.transform.lossyScale); }
        private static Vector3 Probe(Vector3 half)
        { return new Vector3(Mathf.Max(.001f, half.x - .002f), Mathf.Max(.001f, half.y - .002f), Mathf.Max(.001f, half.z - .002f)); }
        internal static bool Clear(BoxCollider box, Vector3 position, Quaternion rotation, int mask, GameSession session, Collider ignored = null)
        {
            Physics.SyncTransforms();
            Vector3 center = Center(box, position, rotation), half = Half(box);
            // The terrain query mask and the solid's explicit contact exclusions are independent.
            mask &= ~box.excludeLayers.value;
            var actor = session != null && session.side != null ? session.side.GetComponent<CharacterController>() : null;
            if (BlocksActor(box, actor) && actor.enabled)
                foreach (var other in Physics.OverlapBox(center, half, rotation, 1 << actor.gameObject.layer, QueryTriggerInteraction.Ignore))
                    if (other == actor) return false;
            foreach (var other in Physics.OverlapBox(center, Probe(half), rotation, mask, QueryTriggerInteraction.Ignore))
                if (other != ignored && !other.transform.IsChildOf(box.transform)) return false;
            return true;
        }
        internal static bool Sweep(BoxCollider box, Vector3 from, Vector3 to, Quaternion rotation, int mask, GameSession session, Collider ignored = null)
        {
            var delta = to - from; float length = delta.magnitude;
            if (length <= .00001f) return true;
            Physics.SyncTransforms();
            var actor = session != null && session.side != null ? session.side.GetComponent<CharacterController>() : null;
            int queryMask = mask & ~box.excludeLayers.value;
            if (BlocksActor(box, actor) && actor.enabled)
            {
                queryMask |= 1 << actor.gameObject.layer;
                foreach (var hit in Physics.BoxCastAll(Center(box, from, rotation), Half(box), delta / length,
                    rotation, length, 1 << actor.gameObject.layer, QueryTriggerInteraction.Ignore))
                    if (hit.collider == actor && hit.distance < length - .00001f) return false;
            }
            // A sweep has contact skin around terrain edges. Use a small travel
            // inset so a flush-fitting block can slide between touching faces.
            // Endpoint overlap and the separate full-size player sweep stay strict.
            Vector3 half = Half(box);
            Vector3 sweepHalf = new Vector3(Mathf.Max(.001f, half.x - .015f),
                Mathf.Max(.001f, half.y - .015f), Mathf.Max(.001f, half.z - .015f));
            foreach (var hit in Physics.BoxCastAll(Center(box, from, rotation), sweepHalf, delta / length,
                rotation, length, queryMask, QueryTriggerInteraction.Ignore))
                if (hit.collider != ignored && !hit.collider.transform.IsChildOf(box.transform) && hit.distance < length - .002f) return false;
            return true;
        }
        internal static bool BlocksActor(BoxCollider box, CharacterController actor)
        {
            return actor != null && (box.excludeLayers.value & (1 << actor.gameObject.layer)) == 0;
        }
        internal static LineRenderer MakeOutline(string name, Transform parent, out Material material)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>(); line.useWorldSpace = true; line.widthMultiplier = .045f;
            line.loop = false; line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            material = shader != null ? new Material(shader) : null;
            if (material != null) line.sharedMaterial = material;
            return line;
        }
        internal static void Draw(LineRenderer line, BoxCollider box, Vector3 position, Quaternion rotation, Color color)
        {
            Vector3 half = Half(box), center = Center(box, position, rotation);
            line.positionCount = 5;
            var corners = new[] { new Vector3(-half.x,-half.y,-half.z-.025f), new Vector3(-half.x,half.y,-half.z-.025f),
                new Vector3(half.x,half.y,-half.z-.025f), new Vector3(half.x,-half.y,-half.z-.025f), new Vector3(-half.x,-half.y,-half.z-.025f) };
            for (int i = 0; i < 5; i++) line.SetPosition(i, center + rotation * corners[i]);
            line.startColor = line.endColor = color;
            if (line.sharedMaterial != null) { line.sharedMaterial.SetColor("_BaseColor", color); line.sharedMaterial.SetColor("_Color", color); }
        }
    }
}
