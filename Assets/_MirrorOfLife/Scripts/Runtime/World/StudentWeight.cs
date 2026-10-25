using UnityEngine;

namespace MirrorOfLife
{
    /// <summary>Mass metadata shared by room rigidbodies and projected, independently simulated solids.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/World/Student Weight")]
    public sealed class StudentWeight : MonoBehaviour
    {
        [Min(.001f)] public float mass = 2f;
        [Tooltip("Optional. Projected platforms use their own gravity and do not need a Rigidbody.")]
        public Rigidbody body;
        [Tooltip("Solid colliders that represent this weight. Empty: find child colliders.")]
        public Collider[] weightColliders = new Collider[0];
        [SerializeField] private bool isHeld;
        public bool IsHeld { get { return isHeld; } }
        public Collider[] WeightColliders
        {
            get
            {
                if (weightColliders == null || weightColliders.Length == 0)
                    weightColliders = GetComponentsInChildren<Collider>(true);
                return weightColliders;
            }
        }
        public bool ContributesWeight
        {
            get
            {
                if (!isActiveAndEnabled || IsHeld) return false;
                foreach (var collider in WeightColliders)
                    if (collider != null && collider.enabled && !collider.isTrigger && collider.gameObject.activeInHierarchy) return true;
                return false;
            }
        }
        public float EffectiveMass { get { return ContributesWeight ? Mathf.Max(.001f, mass) : 0f; } }
        public void SetHeld(bool held) { isHeld = held; }
        private void Awake() { Configure(); }
        private void OnValidate() { Configure(); }
        private void Configure()
        {
            mass = Mathf.Max(.001f, mass);
            if (body == null) body = GetComponent<Rigidbody>();
            if (body != null) body.mass = mass;
        }
    }
}
