using UnityEngine;
namespace MirrorOfLife
{
    public sealed class SideClock : MonoBehaviour
    {
        public GameSession session;
        public Transform indicator;
        public float secondsPerCycle = 4f;
        public float Elapsed { get; private set; }
        private Vector3 origin;
        private void Awake() { origin = indicator.position; }
        private void Update()
        {
            if (!session.SideRunning) return;
            Elapsed += Time.deltaTime;
            indicator.position = origin + Vector3.up * Mathf.Sin(Elapsed * Mathf.PI * 2 / secondsPerCycle) * 0.6f;
        }
    }
}