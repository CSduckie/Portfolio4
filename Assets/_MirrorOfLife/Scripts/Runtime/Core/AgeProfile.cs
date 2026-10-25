using UnityEngine;
namespace MirrorOfLife
{
    public enum LifeAge { Child, Student, Adult, Elder }
    public enum WorldMode { Room, Side }
    public enum ItemStatus { Available, Owned, Delivered }

    [CreateAssetMenu(menuName = "Mirror of Life/Age Profile")]
    public sealed class AgeProfile : ScriptableObject
    {
        public LifeAge age;
        public string displayName;
        [Header("Prototype values - editable, not final balance")]
        [Min(0.1f)] public float moveSpeed = 4f;
        [Min(0f)] public float jumpHeight = 1.8f;
        [Range(0, 2)] public int maxJumps;
        [Range(0f, 70f)] public float maxSlope = 35f;
        public bool limitHighFalls;
        [Min(0f)] public float safeDrop = 1.5f;
        public bool needsCaneForUphill;
        public Color accent = Color.cyan;
        public int AllowedJumps { get { return age == LifeAge.Child || age == LifeAge.Elder ? 0 : age == LifeAge.Student ? 2 : Mathf.Clamp(maxJumps, 0, 2); } }
        public bool HasFallLimit { get { return limitHighFalls && (age == LifeAge.Child || age == LifeAge.Elder); } }
    }
}