using UnityEngine;
namespace MirrorOfLife
{
    /// <summary>Presentation only: SideMotor remains the sole authority for player motion.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class SideCharacterVisual : MonoBehaviour
    {
        public SideMotor motor;
        public Animator animator;
        public Transform facingRoot;
        [Min(0f)] public float turnSpeed = 1080f;
        [Header("Visual floor alignment (world units)")]
        [Tooltip("Art height is independent of the smaller gameplay capsule. Used by character builders only.")]
        [Min(.1f)] public float visualHeight = 1.28f;
        [Tooltip("Idle shoe sole height above the visual root, measured once for this model; no runtime mesh baking.")]
        public float soleHeightAboveVisualRoot = .0175f;
        [Tooltip("Small constant visual correction while airborne. Does not move the controller or change jump height.")]
        public float airborneVisualOffset = -.03f;
        [Tooltip("Signed shoe-to-floor offset. A small negative value hides sub-pixel gaps without moving the gameplay capsule.")]
        [Range(-.05f, .02f)] public float floorClearance = -.015f;
        [Range(.01f, .25f)] public float maxGroundCorrection = .15f;
        [Range(.01f, .15f)] public float groundAlignmentSmoothTime = .035f;
        public float CurrentGroundOffset { get { return groundOffset; } }
        private int previousJumps;
        private float facing = 1f;
        private Transform alignedRoot;
        private Vector3 visualBaseLocalPosition;
        private float groundOffset, groundOffsetVelocity;
        static readonly int SpeedId = Animator.StringToHash("MoveSpeed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int VerticalId = Animator.StringToHash("VerticalSpeed");
        static readonly int JumpId = Animator.StringToHash("Jump");

        /// <summary>Lets a presentation action face its target without rotating the gameplay capsule.</summary>
        public void FaceWorldDirection(float horizontal)
        {
            if (Mathf.Abs(horizontal) < .001f || float.IsNaN(horizontal) || float.IsInfinity(horizontal)) return;
            facing = Mathf.Sign(horizontal);
            if (facingRoot != null) facingRoot.localRotation = Quaternion.Euler(0f, facing * 90f, 0f);
        }

        void Awake()
        {
            if (motor == null) motor = GetComponent<SideMotor>();
            if (animator != null) animator.applyRootMotion = false;
            CaptureVisualBase();
        }
        void Update()
        {
            if (motor == null || motor.session == null || motor.session.State == null ||
                animator == null || animator.runtimeAnimatorController == null) return;
            var session = motor.session;
            bool running = session.SideRunning;
            animator.speed = running ? 1f : 0f;
            if (!running) return;
            bool acceptsInput = session.SideInputActive;
            if (acceptsInput && Mathf.Abs(motor.MoveIntent) > .01f)
                facing = Mathf.Sign(motor.MoveIntent);
            if (facingRoot != null)
                facingRoot.localRotation = Quaternion.RotateTowards(facingRoot.localRotation,
                    Quaternion.Euler(0f, facing * 90f, 0f), turnSpeed * Time.deltaTime);
            float speed = acceptsInput ? Mathf.Abs(motor.HorizontalSpeed) / Mathf.Max(.01f, session.Profile.moveSpeed) : 0f;
            animator.SetFloat(SpeedId, Mathf.Clamp01(speed), .08f, Time.deltaTime);
            animator.SetBool(GroundedId, motor.Grounded);
            animator.SetFloat(VerticalId, motor.VerticalSpeed);
            if (motor.Air.JumpsUsed > previousJumps)
            {
                animator.ResetTrigger(JumpId);
                animator.SetTrigger(JumpId);
            }
            previousJumps = motor.Air.JumpsUsed;
        }
        void CaptureVisualBase()
        {
            if (facingRoot == null || facingRoot == alignedRoot) return;
            alignedRoot = facingRoot;
            visualBaseLocalPosition = facingRoot.localPosition;
            // Earlier child art used a hand-authored negative Y offset. All side
            // motors now share a feet-at-root convention, so replace that legacy
            // vertical compensation instead of applying a second correction to it.
            visualBaseLocalPosition.y = 0f;
            groundOffset = airborneVisualOffset;
            groundOffsetVelocity = 0;
            ApplyVisualOffset();
        }
        void ApplyVisualOffset()
        {
            if (alignedRoot == null) return;
            Vector3 localOffset = alignedRoot.parent != null
                ? alignedRoot.parent.InverseTransformVector(Vector3.up * groundOffset)
                : Vector3.up * groundOffset;
            alignedRoot.localPosition = visualBaseLocalPosition + localOffset;
        }
        void LateUpdate()
        {
            CaptureVisualBase();
            if (motor == null || alignedRoot == null || motor.session == null || motor.session.State == null ||
                !motor.session.SideRunning) return;
            float desired = airborneVisualOffset;
            RaycastHit floor;
            if (motor.Grounded && motor.VerticalSpeed <= 0 &&
                Physics.Raycast(motor.transform.position + Vector3.up * .20f, Vector3.down,
                    out floor, .50f, motor.groundMask, QueryTriggerInteraction.Ignore) && floor.normal.y > .2f)
            {
                Vector3 visualBaseWorld = alignedRoot.parent != null
                    ? alignedRoot.parent.TransformPoint(visualBaseLocalPosition) : visualBaseLocalPosition;
                desired = Mathf.Clamp(floor.point.y + floorClearance - visualBaseWorld.y - soleHeightAboveVisualRoot,
                    -maxGroundCorrection, maxGroundCorrection);
            }
            // Correct the capsule's contact skin and its raised bottom on ramps,
            // while preserving the rig's own walking/idle motion and all gameplay motion.
            groundOffset = Mathf.SmoothDamp(groundOffset, desired, ref groundOffsetVelocity,
                groundAlignmentSmoothTime, Mathf.Infinity, Time.deltaTime);
            ApplyVisualOffset();
        }
    }
}
