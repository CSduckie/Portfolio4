using UnityEngine;

namespace MirrorOfLife
{
    [DefaultExecutionOrder(-95)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/Elder/Cane Room Interaction")]
    public sealed class ElderCaneController : MonoBehaviour
    {
        public const string BatItemId = "baseball_bat";
        public GameSession session;
        [Tooltip("Opt-in physical pickup: E collects the cane, equips it, and removes its room visual instead of toggling an inherited item.")]
        public bool collectOnInteract;
        private GameSession subscribedSession;
        private SessionState managedState;

        private bool SessionReady { get { return session != null && session.State != null &&
            gameObject.scene == session.gameObject.scene; } }
        public bool IsEquipped { get { return SessionReady && session.State.Age == LifeAge.Elder &&
            session.State.CanUse(BatItemId) && session.State.CaneEquipped; } }
        public string Prompt { get { return !SessionReady || session.State.Age != LifeAge.Elder
            ? "拐杖仅在老年阶段使用"
            : collectOnInteract ? (session.State.Item(BatItemId) == ItemStatus.Available ? "E / 拾取拐杖" : "拐杖已拾取")
            : !session.State.CanUse(BatItemId) ? "需要先带回前几个阶段保留下来的物品"
            : IsEquipped ? "E / 收起拐杖" : "E / 使用拐杖"; } }

        public bool TryToggle(RoomInteractor user)
        {
            RefreshFromState();
            if (!isActiveAndEnabled || !SessionReady || user == null || user.session != session ||
                user.gameObject.scene != gameObject.scene || session.State.Age != LifeAge.Elder ||
                !session.RoomInputActive || user.IsHolding || user.IsPlacing) return false;
            var interaction = GetComponent<LabInteractable>();
            if (interaction != null && (interaction.session != session || !interaction.AgeAllowed)) return false;

            if (collectOnInteract)
            {
                if (!session.State.Acquire(BatItemId)) return false;
                managedState = session.State;
                managedState.CaneEquipped = true;
                session.Tell("已拾取拐杖，可以走上缓坡。请留意平台边缘。");
                session.Notify();
                return true;
            }
            if (!session.State.CanUse(BatItemId)) return false;

            // This is a new use for the inherited bat. Never create or consume a separate cane item.
            managedState = session.State;
            managedState.CaneEquipped = !managedState.CaneEquipped;
            session.Tell(managedState.CaneEquipped
                ? "已使用拐杖，可以走上缓坡。请留意平台边缘。"
                : "已收起拐杖，上坡前记得再次使用。");
            session.Notify();
            return true;
        }

        public void RefreshFromState()
        {
            if (managedState == null) return;
            if (!SessionReady || !ReferenceEquals(managedState, session.State))
            { managedState = null; return; }
            if (!managedState.CaneEquipped || (managedState.Age == LifeAge.Elder && managedState.CanUse(BatItemId))) return;
            // Clear only equipment this component has managed; legacy laboratory canes remain independent.
            managedState.CaneEquipped = false;
            session.Notify();
        }

        private void Start()
        {
            subscribedSession = session;
            if (subscribedSession != null) subscribedSession.Changed += RefreshFromState;
            RefreshFromState();
        }
        private void Update() { RefreshFromState(); }
        private void OnDestroy()
        {
            if (subscribedSession != null) subscribedSession.Changed -= RefreshFromState;
        }
    }
}
