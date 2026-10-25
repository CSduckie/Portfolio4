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
        private int previousJumps;
        private float facing = 1f;
        static readonly int SpeedId = Animator.StringToHash("MoveSpeed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int VerticalId = Animator.StringToHash("VerticalSpeed");
        static readonly int JumpId = Animator.StringToHash("Jump");

        void Awake()
        {
            if (motor == null) motor = GetComponent<SideMotor>();
            if (animator != null) animator.applyRootMotion = false;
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
    }
}
