using UnityEngine;
namespace MirrorOfLife
{
    public sealed class SideInteractor : MonoBehaviour
    {
        public GameSession session;
        [Tooltip("Optional explicit targets. If empty, discover the loaded scene on Start.")]
        public SideInteractable[] targets;
        public SideInteractable CurrentTarget { get; private set; }
        public bool CurrentTargetUsesBatReach { get; private set; }
        public string Prompt { get { return CurrentTarget != null ? CurrentTarget.GetPrompt(session) +
            (CurrentTargetUsesBatReach ? " / Bat reach" : "") : ""; } }
        private BatController bat;
        private void Awake() { if (session == null) session = UnityEngine.Object.FindFirstObjectByType<GameSession>(); }
        private void Start()
        {
            if (targets == null || targets.Length == 0) { RefreshTargets(); return; }
            // Existing student scenes serialized their explicit list before the bat
            // switch joined ordinary E interactions. Register those switches once
            // without rewriting the scene or replacing its hand-authored target list.
            foreach (var target in UnityEngine.Object.FindObjectsByType<HitSwitch>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (session == null || target.gameObject.scene != session.gameObject.scene ||
                    (target.session != null && target.session != session) || System.Array.IndexOf(targets, target) >= 0) continue;
                int index = targets.Length;
                System.Array.Resize(ref targets, index + 1);
                targets[index] = target;
            }
        }
        public void RefreshTargets()
        {
            targets = UnityEngine.Object.FindObjectsByType<SideInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }
        private void Update()
        {
            RefreshTarget();
            if (session != null && session.SideInputActive && session.input != null && session.input.InteractPressed) InteractNearest();
        }
        public SideInteractable RefreshTarget()
        {
            CurrentTarget = null;
            CurrentTargetUsesBatReach = false;
            if (session == null || session.side == null || !session.SideInputActive || targets == null) return null;
            if (bat == null || bat.session != session) bat = session.GetComponent<BatController>();
            Vector3 origin = InteractionOrigin(session);
            float nearest = float.PositiveInfinity;
            foreach (SideInteractable target in targets)
            {
                if (target == null || !target.CanInteract(session) || target.interactionRadius < 0 ||
                    float.IsNaN(target.interactionRadius) || float.IsInfinity(target.interactionRadius)) continue;
                float distance = (target.InteractionPosition - origin).sqrMagnitude;
                if (distance >= nearest || float.IsNaN(distance)) continue;
                bool ordinaryReach = distance <= target.interactionRadius * target.interactionRadius;
                if (!ordinaryReach && (bat == null || !bat.CanReachInteraction(target, origin))) continue;
                nearest = distance; CurrentTarget = target; CurrentTargetUsesBatReach = !ordinaryReach;
            }
            return CurrentTarget;
        }
        public static Vector3 InteractionOrigin(GameSession user)
        {
            CharacterController controller = user.side.GetComponent<CharacterController>();
            return controller != null ? user.side.transform.TransformPoint(controller.center) : user.side.transform.position;
        }
        public bool InteractNearest()
        {
            SideInteractable target = RefreshTarget();
            if (target == null || !target.TryInteract(session)) return false;
            if (CurrentTargetUsesBatReach && bat != null) bat.ShowInteractionReach(target);
            return true;
        }
        private void OnDisable() { CurrentTarget = null; CurrentTargetUsesBatReach = false; }
    }
}
