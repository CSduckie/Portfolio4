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
        [Tooltip("检查点外观；颜色通过 PropertyBlock 修改，不改变共享材质。")]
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
        private bool hasVisualState, visualCurrent;
        private MaterialPropertyBlock colorBlock;
        private void Awake()
        {
            volume = GetComponent<BoxCollider>();
            volume.isTrigger = true;
            ResolveSession(null);
            RefreshVisual();
        }
        private void OnEnable() { inside = false; hasVisualState = false; }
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
            user.checkpoints.SetCheckpoint(RespawnPosition, puzzle);
            inside = true;
            IsActivated = true;
            ActivationCount++;
            RefreshVisual(user);
            return true;
        }
        public void Evaluate()
        {
            GameSession user = ResolveSession(null);
            if (!ContainsPlayer(user)) inside = false;
            else if (!inside) TryActivate(user);
            RefreshVisual(user);
        }
        // A safety fallback is not a new player arrival. Rearm normally when Jay
        // leaves the volume so deliberately walking back can still activate it.
        internal void SuppressCurrentEntry(GameSession user)
        {
            if (ContainsPlayer(user)) inside = true;
        }
        private void RefreshVisual(GameSession user = null)
        {
            user = ResolveSession(user);
            bool current = IsActivated && user != null && user.checkpoints != null &&
                (user.checkpoints.CurrentPosition - RespawnPosition).sqrMagnitude < .000001f;
            if (hasVisualState && current == visualCurrent) return;
            hasVisualState = true;
            visualCurrent = current;
            if (colorBlock == null) colorBlock = new MaterialPropertyBlock();
            foreach (Renderer indicator in indicators)
            {
                if (indicator == null) continue;
                indicator.GetPropertyBlock(colorBlock);
                Color color = current ? activeColor : inactiveColor;
                colorBlock.SetColor("_BaseColor", color);
                colorBlock.SetColor("_Color", color);
                indicator.SetPropertyBlock(colorBlock);
            }
        }
        private void OnValidate()
        {
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null) box.isTrigger = true;
            ageMask = Mathf.Clamp(ageMask, 0, 15);
            hasVisualState = false;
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
