using UnityEngine;

namespace MirrorOfLife
{
    /// <summary>Visual cloud motion, optionally relative to a moving parallax parent.</summary>
    [DisallowMultipleComponent]
    public sealed class ChildTownCloudDrift : MonoBehaviour
    {
        [Tooltip("Signed horizontal speed: negative moves left, positive moves right.")]
        [Range(-.35f, .35f)] public float speed = -.25f;
        public float minX = 140f;
        public float maxX = 325f;
        public bool useLocalSpace;

        private void Update() { Advance(Time.deltaTime); }

        /// <summary>Advances by elapsed seconds; also supports explicit wraparound validation.</summary>
        public void Advance(float seconds)
        {
            float width = maxX - minX;
            if (seconds <= 0f || width <= 0f || speed == 0f ||
                float.IsNaN(seconds) || float.IsInfinity(seconds)) return;

            Vector3 position = useLocalSpace ? transform.localPosition : transform.position;
            float nextX = position.x + speed * seconds;
            if (float.IsNaN(nextX) || float.IsInfinity(nextX) ||
                float.IsNaN(width) || float.IsInfinity(width)) return;

            position.x = minX + Mathf.Repeat(nextX - minX, width);
            if (useLocalSpace) transform.localPosition = position;
            else transform.position = position;
        }
    }
}
