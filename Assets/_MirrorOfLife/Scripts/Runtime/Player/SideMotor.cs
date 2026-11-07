using UnityEngine;
namespace MirrorOfLife
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class SideMotor : MonoBehaviour
    {
        public GameSession session;
        public BubbleController bubbles;
        public LayerMask groundMask = 1;
        public Renderer body;
        public readonly AirborneState Air = new AirborneState();
        public float VerticalSpeed { get; private set; }
        public float HorizontalSpeed { get; private set; }
        public float MoveIntent { get; private set; }
        public bool Grounded { get; private set; }
        public bool UphillBlocked { get; private set; }
        public float LastLandingDrop { get; private set; }
        public Collider SupportCollider { get; private set; }
        private CharacterController controller;
        private float planeZ;
        private Vector3 supportLocalPoint, supportWorldPoint;
        private void Awake() { controller = GetComponent<CharacterController>(); planeZ = transform.position.z; }
        public void ApplyProfile()
        {
            if (controller == null) controller = GetComponent<CharacterController>();
            controller.stepOffset = 0.001f;
            // Convex cooking can turn an exact 45 degree projection into 45.00001 degrees.
            // Match the configured walkable slope with a small numerical margin.
            controller.slopeLimit = Mathf.Clamp(session.Profile.maxSlope + 0.1f, 0f, 89f);
            if (body != null) { var b = new MaterialPropertyBlock(); body.GetPropertyBlock(b); b.SetColor("_BaseColor", session.Profile.accent); body.SetPropertyBlock(b); }
        }
        private bool Ground(out RaycastHit hit)
        {
            // Prefer the face directly under the capsule: a nearby plateau corner may be
            // the first sweep contact even while the feet are still supported by its ramp.
            if (Physics.Raycast(transform.position + Vector3.up * 0.10f, Vector3.down,
                out hit, 0.22f, groundMask, QueryTriggerInteraction.Ignore) &&
                hit.normal.y > 0.2f && hit.point.y <= transform.position.y + 0.035f)
                return true;
            RaycastHit support;
            // If the centre misses an edge, verify the sweep's actual supporting face.
            // A corner-to-sphere direction alone must not make a wall count as floor.
            if (controller == null) controller = GetComponent<CharacterController>();
            float worldRadius = controller.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
            float probeRadius = Mathf.Min(.20f, worldRadius * .85f);
            if (Physics.SphereCast(transform.position + Vector3.up * 0.30f, probeRadius, Vector3.down,
                out support, 0.18f, groundMask, QueryTriggerInteraction.Ignore) &&
                support.collider.Raycast(new Ray(support.point + Vector3.up * 0.08f, Vector3.down),
                    out hit, 0.16f) && hit.normal.y > 0.2f)
                return true;
            hit = new RaycastHit(); return false;
        }
        public bool CanAscend(float slope)
        {
            if (session.Profile.needsCaneForUphill && !session.State.CaneEquipped) return false;
            return slope <= session.Profile.maxSlope + 0.5f;
        }
        private void Update()
        {
            if (!session.SideRunning) { HorizontalSpeed = 0f; MoveIntent = 0f; return; }
            // CharacterController motion and camera follow share the rendered-frame clock.
            // Carry this frame's support motion before a jump detaches it; Tick also
            // handles support for deterministic/manual callers, with no repeated delta.
            ApplySupportMotion();
            if (session.SideInputActive && session.input.JumpPressed)
            {
                if(bubbles==null || !bubbles.TryPopBubble()) TryJump();
            }
            Tick(session.SideInputActive ? session.input.Move.x : 0, false, Time.deltaTime);
        }
        public bool TryJump()
        {
            if(bubbles!=null && (bubbles.IsCarrying || bubbles.JumpSuppressedThisFrame)) return false;
            if (!session.SideInputActive || !Air.TryJump(Grounded, session.Profile.AllowedJumps)) return false;
            Air.Observe(transform.position.y);
            VerticalSpeed = Mathf.Sqrt(2f * session.tuning.gravity * session.Profile.jumpHeight);
            ClearSupport();
            Grounded = false; return true;
        }
        /// <summary>Submit lift before this motor's Update. Lift never restores or consumes jumps.</summary>
        public void ApplyUpdraft(float upwardSpeed)
        {
            if (session == null || !session.SideRunning || upwardSpeed <= 0 ||
                float.IsNaN(upwardSpeed) || float.IsInfinity(upwardSpeed)) return;
            VerticalSpeed = Mathf.Max(VerticalSpeed, upwardSpeed);
            Grounded = false;
            ClearSupport();
            Air.Observe(transform.position.y);
        }
        /// <summary>Collision-aware carrier/external motion on the side plane, preserving airborne state.</summary>
        public CollisionFlags ApplyExternalDisplacement(Vector3 displacement)
        {
            if (session == null || !session.SideRunning ||
                float.IsNaN(displacement.x) || float.IsInfinity(displacement.x) ||
                float.IsNaN(displacement.y) || float.IsInfinity(displacement.y)) return CollisionFlags.None;
            if (controller == null) controller = GetComponent<CharacterController>();
            if (!controller.enabled) return CollisionFlags.None;
            displacement.z = planeZ - transform.position.z;
            return displacement.sqrMagnitude > .000000001f ? controller.Move(displacement) : CollisionFlags.None;
        }
        /// <summary>Commit motion already applied by a carrier without replaying it next frame.</summary>
        public void SyncSupportPose(Collider support)
        {
            if (support == null || SupportCollider != support || !Grounded || VerticalSpeed > 0) return;
            supportWorldPoint = transform.position;
            supportLocalPoint = support.transform.InverseTransformPoint(supportWorldPoint);
        }
        private void ClearSupport() { SupportCollider = null; }
        private void ApplySupportMotion()
        {
            if (SupportCollider == null || SupportCollider.isTrigger || !SupportCollider.enabled || !SupportCollider.gameObject.activeInHierarchy ||
                !Grounded || VerticalSpeed > 0)
            { ClearSupport(); return; }
            Vector3 next = SupportCollider.transform.TransformPoint(supportLocalPoint);
            ApplyExternalDisplacement(next - supportWorldPoint);
            supportWorldPoint = next;
        }
        private void RememberSupport()
        {
            RaycastHit support;
            if (VerticalSpeed > 0 || !Ground(out support)) { ClearSupport(); return; }
            SupportCollider = support.collider;
            supportWorldPoint = transform.position;
            supportLocalPoint = SupportCollider.transform.InverseTransformPoint(supportWorldPoint);
        }
        public void Tick(float horizontal, bool jump, float dt)
        {
            HorizontalSpeed = 0f;
            MoveIntent = Mathf.Clamp(horizontal, -1f, 1f);
            ApplySupportMotion();
            if(jump && bubbles!=null && bubbles.IsCarrying && bubbles.TryPopBubble()) jump=false;
            if(bubbles!=null && bubbles.IsCarrying) { bubbles.Tick(horizontal,dt); return; }
            RaycastHit floor;
            bool groundedNow = Ground(out floor) && VerticalSpeed <= 0;
            if (groundedNow)
            {
                LastLandingDrop = Air.Land(transform.position.y);
                if (session.Profile.HasFallLimit && LastLandingDrop > session.Profile.safeDrop)
                { session.checkpoints.Respawn("Unsafe fall (" + LastLandingDrop.ToString("0.00") + "m): checkpoint restored."); return; }
                VerticalSpeed = -2f;
            }
            else Air.Observe(transform.position.y);
            Grounded = groundedNow;
            if (jump) TryJump();
            // Only grounded movement may bridge tiny mesh seams. Keep airborne wall sliding
            // and the elder's cane requirement independent of CharacterController auto stepping.
            bool allowSeamStep = Grounded && !(session.Profile.needsCaneForUphill && !session.State.CaneEquipped);
            controller.stepOffset = allowSeamStep
                ? Mathf.Clamp(session.tuning.groundSeamHeight, 0.001f, controller.radius * 0.5f)
                : 0.001f;
            float dx = Mathf.Clamp(horizontal, -1, 1) * session.Profile.moveSpeed * dt;
            UphillBlocked = false;
            if (Grounded && Mathf.Abs(dx) > 0.0001f)
            {
                RaycastHit ahead;
                Vector3 p = transform.position + Vector3.right * Mathf.Sign(dx) * (controller.radius + Mathf.Abs(dx) + 0.05f);
                if (Physics.Raycast(p + Vector3.up * 0.55f, Vector3.down, out ahead, 0.9f, groundMask, QueryTriggerInteraction.Ignore))
                {
                    float angle = Vector3.Angle(ahead.normal, Vector3.up);
                    // The outward end face of a rotated platform faces along our
                    // travel direction. Its steep normal describes a descending edge,
                    // not an uphill wall; blocking it traps Jay at a ramp's exit.
                    bool uphillFace = ahead.normal.x * Mathf.Sign(dx) <= .001f;
                    // A thin ramp end cap can be steep even when its lip fits the
                    // grounded seam step already allowed above. Preserve the cane
                    // gate and let the controller resolve these tiny contacts.
                    float riseThreshold = allowSeamStep ? Mathf.Max(.015f, controller.stepOffset) : .015f;
                    if (uphillFace && ahead.point.y > floor.point.y + riseThreshold && !CanAscend(angle)) { dx = 0; UphillBlocked = true; }
                }
            }
            Vector3 before = transform.position;
            VerticalSpeed -= session.tuning.gravity * dt;
            CollisionFlags flags;
            if (Grounded)
            {
                float slopeY = -floor.normal.x * dx / Mathf.Max(floor.normal.y, 0.2f);
                if (slopeY > 0 && !CanAscend(Vector3.Angle(floor.normal, Vector3.up))) slopeY = 0;
                // Walk along the supporting face before applying downward adhesion. Combining
                // ascent with gravity can pin the capsule against a separate hull's top edge.
                Vector3 tangent = new Vector3(dx, slopeY, planeZ - transform.position.z);
                flags = tangent.sqrMagnitude > 0.00000001f ? controller.Move(tangent) : CollisionFlags.None;
                flags |= controller.Move(Vector3.up * (VerticalSpeed * dt));
            }
            else
            {
                // Resolve wall pressure separately from gravity while airborne. A blocked horizontal
                // sweep must not consume the vertical movement or make holding a direction suspend Jay.
                Vector3 lateral = new Vector3(dx, 0, planeZ - transform.position.z);
                flags = lateral.sqrMagnitude > 0.00000001f ? controller.Move(lateral) : CollisionFlags.None;
                flags |= controller.Move(Vector3.up * (VerticalSpeed * dt));
            }
            if ((flags & CollisionFlags.Above) != 0 && VerticalSpeed > 0) VerticalSpeed = 0;
            // No automatic controller uplift is allowed to grant an unaided elder uphill movement.
            if (Grounded && session.Profile.needsCaneForUphill && !session.State.CaneEquipped && transform.position.y > before.y + 0.012f)
            { controller.enabled = false; transform.position = before; controller.enabled = true; UphillBlocked = true; }
            HorizontalSpeed = dt > 0f ? (transform.position.x - before.x) / dt : 0f;
            if (transform.position.y < session.tuning.outOfBoundsY) session.checkpoints.Respawn("Outside the level: checkpoint restored.");
            else RememberSupport();
        }
        public CollisionFlags MoveWithBubble(Vector3 displacement)
        {
            if(controller==null) controller=GetComponent<CharacterController>();
            ClearSupport();
            VerticalSpeed=0; HorizontalSpeed=0; Grounded=false; UphillBlocked=false;
            controller.stepOffset=0.001f;
            var flags=controller.Move(displacement); Air.Observe(transform.position.y); return flags;
        }
        public void Teleport(Vector3 position)
        {
            ClearSupport();
            if(bubbles!=null) bubbles.ClearBubble();
            if (controller == null) controller = GetComponent<CharacterController>();
            controller.enabled = false; transform.position = position; planeZ = position.z; controller.enabled = true;
            VerticalSpeed = 0; HorizontalSpeed = 0; MoveIntent = 0; Grounded = false; Air.Reset(position.y); Physics.SyncTransforms();
            if(session!=null && session.presentation!=null && session.presentation.cameraRig!=null)
                session.presentation.cameraRig.RequestSideSnap();
        }
    }
}


