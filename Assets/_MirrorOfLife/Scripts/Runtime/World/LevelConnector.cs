using UnityEngine;
namespace MirrorOfLife
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class LevelConnector : MonoBehaviour
    {
        public GameSession session;
        public string sectionId = "child_lower_route";
        public string entryMessage = "Continue along the connected path.";
        public bool showOnce = true;
        [Tooltip("Age bitmask: Child=1, Student=2, Adult=4, Elder=8")]
        public int ageMask = 1;
        [Tooltip("Optional metadata for a camera controller. This component never moves the player.")]
        public bool useCameraHint;
        public Vector3 cameraHint;
        public bool HasVisited { get; private set; }
        private void Awake() { GetComponent<BoxCollider>().isTrigger = true; }
        private void OnTriggerEnter(Collider other)
        {
            if (session == null) session = UnityEngine.Object.FindFirstObjectByType<GameSession>();
            if (session != null && other.GetComponentInParent<SideMotor>() == session.side) Visit(session);
        }
        public bool Visit(GameSession user = null)
        {
            if (user == null) user = session;
            if (user == null || user.State == null || !user.SideInputActive || (ageMask & (1 << (int)user.State.Age)) == 0) return false;
            if (showOnce && HasVisited) return false;
            HasVisited = true;
            if (!string.IsNullOrEmpty(entryMessage)) user.Tell(entryMessage);
            return true;
        }
    }
}
