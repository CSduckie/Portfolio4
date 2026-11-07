using UnityEngine;

namespace MirrorOfLife
{
    /// <summary>Level03 humanoid animation and held-bat presentation. Hit resolution stays in the item/world logic.</summary>
    [DefaultExecutionOrder(150)]
    [AddComponentMenu("Mirror Of Life/Presentation/Adult Bat Swing Visual")]
    public sealed class AdultBatSwingVisual : MonoBehaviour
    {
        public GameSession session;
        public BatController bat;
        public SideCharacterVisual character;
        public Animator animator;
        public GameObject heldBatVisual;
        [Tooltip("Level03 upper-body action layer. Its AvatarMask leaves root, head and legs on the locomotion layer while the torso and arms swing.")]
        public string actionLayerName = "Bat Action";
        public string swingStateName = "Swing";
        [Min(.01f)] public float swingSeconds = .5f;
        [Min(0f)] public float recoverySeconds = .4f;
        [Min(0f)] public float blendInSeconds = .045f;
        [Min(0f)] public float blendOutSeconds = .1f;
        [Tooltip("Moment of contact within the swing, shared by animation and timed gameplay hits.")]
        [Range(.1f, .95f)] public float impactNormalizedTime = .60f;
        [Tooltip("Opt-in: ease into the swing and blend back to locomotion throughout recovery.")]
        public bool smoothRecovery;
        public float ImpactSeconds { get { return Mathf.Max(.01f, swingSeconds) * impactNormalizedTime; } }

        public bool IsSwinging { get; private set; }
        public int PlayedSwingCount { get; private set; }
        public float SwingElapsed { get; private set; }
        public Vector3 LastSwingTarget { get; private set; }
        private int layer = -1;
        private int lastSwingFrame = -1;
        private float swingFacing = 1f;
        private BatController subscribedBat;

        private void Awake()
        {
            if (character == null) character = GetComponent<SideCharacterVisual>();
            if (session == null && character != null && character.motor != null) session = character.motor.session;
            if (animator == null && character != null) animator = character.animator;
            if (bat == null && session != null) bat = session.GetComponent<BatController>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                layer = animator.GetLayerIndex(actionLayerName);
            }
            CancelSwing();
        }

        private void OnEnable()
        {
            if (bat == null && session != null) bat = session.GetComponent<BatController>();
            subscribedBat = bat;
            if (subscribedBat != null) subscribedBat.SwingPresented += PlaySwing;
        }

        private bool CanDisplay
        {
            get
            {
                return session != null && session.State != null && session.State.Age == LifeAge.Adult &&
                    session.State.Mode == WorldMode.Side && !session.IsTransitioning && !session.IsChangingScene &&
                    bat != null && session.State.CanUse(bat.itemId);
            }
        }

        public void PlaySwing(Vector3 target)
        {
            if (!CanDisplay || animator == null || !animator.isHuman || layer < 0 ||
                !animator.HasState(layer, Animator.StringToHash(actionLayerName + "." + swingStateName))) return;
            if (smoothRecovery && IsSwinging) return;
            // E may report both the glass break and extended-reach interaction in the same frame.
            if (lastSwingFrame == Time.frameCount) return;
            lastSwingFrame = Time.frameCount;
            LastSwingTarget = target;
            if (session.side != null && Mathf.Abs(target.x - session.side.transform.position.x) > .01f)
                swingFacing = Mathf.Sign(target.x - session.side.transform.position.x);
            if (character != null) character.FaceWorldDirection(swingFacing);
            SwingElapsed = 0f;
            IsSwinging = true;
            PlayedSwingCount++;
            animator.Play(actionLayerName + "." + swingStateName, layer, 0f);
            animator.SetLayerWeight(layer, blendInSeconds <= 0 ? 1f : 0f);
            if (heldBatVisual != null) heldBatVisual.SetActive(true);
        }

        private void Update()
        {
            if (!CanDisplay) { CancelSwing(); return; }
            // The existing idle pose has an open, empty hand. Equip the bat for
            // the full swing and recovery; possession remains in the inventory.
            if (heldBatVisual != null && heldBatVisual.activeSelf != IsSwinging)
                heldBatVisual.SetActive(IsSwinging);
            if (!IsSwinging || !session.SideRunning) return;
            SwingElapsed += Time.deltaTime;
            float duration = Mathf.Max(.01f, swingSeconds + recoverySeconds);
            if (SwingElapsed >= duration) { CancelSwing(); return; }
            if (character != null) character.FaceWorldDirection(swingFacing);
            float enter = blendInSeconds <= 0 ? 1f : Mathf.Clamp01(SwingElapsed / blendInSeconds);
            float exit = blendOutSeconds <= 0 ? 1f : Mathf.Clamp01((duration - SwingElapsed) / blendOutSeconds);
            if (smoothRecovery)
            {
                enter = Mathf.SmoothStep(0f, 1f, enter);
                float recover = Mathf.Clamp01((SwingElapsed - swingSeconds) / Mathf.Max(.01f, recoverySeconds));
                exit = 1f - Mathf.SmoothStep(0f, 1f, recover);
            }
            animator.SetLayerWeight(layer, Mathf.Min(enter, exit));
        }

        private void CancelSwing()
        {
            IsSwinging = false;
            SwingElapsed = 0;
            if (animator != null && layer >= 0 && layer < animator.layerCount) animator.SetLayerWeight(layer, 0f);
            if (heldBatVisual != null) heldBatVisual.SetActive(false);
        }

        private void OnDisable()
        {
            if (subscribedBat != null) subscribedBat.SwingPresented -= PlaySwing;
            subscribedBat = null;
            CancelSwing();
            if (heldBatVisual != null) heldBatVisual.SetActive(false);
        }
    }
}
