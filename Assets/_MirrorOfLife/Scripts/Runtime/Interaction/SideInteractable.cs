using UnityEngine;
namespace MirrorOfLife
{
    public abstract class SideInteractable : MonoBehaviour
    {
        public GameSession session;
        public string displayName = "Interact";
        public Transform interactionPoint;
        [Min(0.1f)] public float interactionRadius = 1.8f;
        [Tooltip("Age bitmask: Child=1, Student=2, Adult=4, Elder=8")]
        public int ageMask = 1;
        // Physical pickups and NPC deliveries keep their ordinary reach. Mechanisms
        // that can be operated with the bat opt in explicitly.
        public virtual bool SupportsBatReach { get { return false; } }
        public Vector3 InteractionPosition { get { return interactionPoint != null ? interactionPoint.position : transform.position; } }
        public string Prompt { get { return GetPrompt(ResolveSession(null)); } }
        protected GameSession ResolveSession(GameSession user)
        {
            if (user != null) { if (session == null) session = user; return user; }
            if (session == null) session = UnityEngine.Object.FindFirstObjectByType<GameSession>();
            return session;
        }
        public bool AgeAllowed(GameSession user)
        {
            return user != null && user.State != null && (ageMask & (1 << (int)user.State.Age)) != 0;
        }
        public virtual bool CanInteract(GameSession user)
        {
            return isActiveAndEnabled && AgeAllowed(user) && user.SideInputActive;
        }
        public virtual string GetPrompt(GameSession user) { return "E / " + displayName; }
        public abstract bool TryInteract(GameSession user);
    }
}
