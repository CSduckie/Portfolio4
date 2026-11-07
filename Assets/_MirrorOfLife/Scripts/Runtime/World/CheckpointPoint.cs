using UnityEngine;
namespace MirrorOfLife
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class CheckpointPoint : MonoBehaviour
    {
        [Tooltip("可留空；运行时自动寻找当前场景的 GameSession。预制体无需场景引用。")]
        public GameSession session;
        [Tooltip("复活时角色脚底的位置。请放在安全地面上；随预制体一起移动。留空时使用根节点上方 0.06 米。")]
        public Transform respawnPoint;
        [Tooltip("保留当前谜题编号；关闭后使用下方 Puzzle Id。不会清空库存或完成进度。")]
        public bool useCurrentPuzzle = true;
        public string puzzleId = "level1_blocks";
        [Range(0, 15), Tooltip("年龄位掩码：儿童=1，学生=2，中年=4，老年=8，全部=15。")]
        public int ageMask = 15;
        [Tooltip("默认仅角色落地且不在泡泡中时激活。关闭可允许空中经过，但仍使用指定的安全复活点。")]
        public bool requireGrounded = true;
        [Tooltip("旧版检查点外观引用，包括根节点之外的装饰；运行时和制作流程统一隐藏，不影响触发与复活。")]
        public Renderer[] indicators = new Renderer[0];
        public Color inactiveColor = new Color(1f, .73f, .32f);
        public Color activeColor = new Color(.24f, 1f, .56f);
        public bool IsActivated { get; private set; }
        public int ActivationCount { get; private set; }
        public Vector3 RespawnPosition
        {
            get { return respawnPoint != null ? respawnPoint.position : transform.TransformPoint(Vector3.up * .06f); }
        }
        private BoxCollider volume;
        private bool inside;
        private void Awake()
        {
            volume = GetComponent<BoxCollider>();
            volume.isTrigger = true;
            ResolveSession(null);
            HideVisuals();
        }
        private void OnEnable() { inside = false; HideVisuals(); }
        private void LateUpdate() { Evaluate(); }
        private GameSession ResolveSession(GameSession user)
        {
            if (user != null) return user;
            if (session == null) session = UnityEngine.Object.FindFirstObjectByType<GameSession>();
            return session;
        }
        // Feet enter the actual local box, including its center, rotation and scale.
        // A manual check avoids missed CharacterController trigger callbacks.
        public bool ContainsPlayer(GameSession user = null)
        {
            user = ResolveSession(user);
            if (!isActiveAndEnabled || user == null || user.side == null) return false;
            if (volume == null) volume = GetComponent<BoxCollider>();
            if (volume == null || !volume.enabled) return false;
            Vector3 local = volume.transform.InverseTransformPoint(user.side.transform.position) - volume.center;
            Vector3 half = volume.size * .5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }
        public bool TryActivate(GameSession user = null)
        {
            user = ResolveSession(user);
            if (inside || user == null || user.State == null || user.checkpoints == null || !ContainsPlayer(user)) return false;
            if (!user.SideInputActive || (ageMask & (1 << (int)user.State.Age)) == 0) return false;
            if (requireGrounded && (!user.side.Grounded || (user.bubbles != null && user.bubbles.IsCarrying))) return false;
            string puzzle = useCurrentPuzzle ? user.checkpoints.CurrentPuzzle : puzzleId;
            if (string.IsNullOrEmpty(puzzle)) puzzle = puzzleId;
            if (string.IsNullOrEmpty(puzzle)) return false;
            user.checkpoints.ArriveAtCheckpoint(RespawnPosition, puzzle, this);
            inside = true;
            IsActivated = true;
            ActivationCount++;
            return true;
        }
        public void Evaluate()
        {
            GameSession user = ResolveSession(null);
            if (!ContainsPlayer(user)) inside = false;
            else if (!inside) TryActivate(user);
        }
        // A safety fallback is not a new player arrival. Rearm normally when Jay
        // leaves the volume so deliberately walking back can still activate it.
        internal void SuppressCurrentEntry(GameSession user)
        {
            if (ContainsPlayer(user)) inside = true;
        }
        // Keep the volume and respawn child active; only presentation components
        // are disabled. This also serves prefab/scene authoring passes.
        public void HideVisuals()
        {
            HideVisualsUnder(transform, indicators);
        }
        public static void HideVisualsUnder(Transform root, Renderer[] externalIndicators = null)
        {
            if (root == null) return;
            foreach (var visual in root.GetComponentsInChildren<Renderer>(true)) visual.enabled = false;
            foreach (var light in root.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true)) canvas.enabled = false;
            if (externalIndicators != null)
                foreach (var visual in externalIndicators) if (visual != null) visual.enabled = false;
        }
        private void OnValidate()
        {
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null) box.isTrigger = true;
            ageMask = Mathf.Clamp(ageMask, 0, 15);
        }
        private void OnDrawGizmosSelected()
        {
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null)
            {
                Matrix4x4 old = Gizmos.matrix;
                Gizmos.matrix = box.transform.localToWorldMatrix;
                Gizmos.color = new Color(.2f, .85f, 1f, .15f);
                Gizmos.DrawCube(box.center, box.size);
                Gizmos.color = new Color(.2f, .85f, 1f, 1f);
                Gizmos.DrawWireCube(box.center, box.size);
                Gizmos.matrix = old;
            }
            Gizmos.color = activeColor;
            Gizmos.DrawWireSphere(RespawnPosition, .1f);
            Gizmos.DrawLine(RespawnPosition, RespawnPosition + Vector3.up * 1.6f);
        }
    }
}
