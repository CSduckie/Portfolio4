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
        private GameSession subscribedSession;
        private SessionState managedState;

        private bool SessionReady { get { return session != null && session.State != null &&
            gameObject.scene == session.gameObject.scene; } }
        public bool IsEquipped { get { return SessionReady && session.State.Age == LifeAge.Elder &&
            session.State.CanUse(BatItemId) && session.State.CaneEquipped; } }
        public string Prompt { get { return !SessionReady || session.State.Age != LifeAge.Elder
            ? "The walking support is only used in the elder stage"
            : !session.State.CanUse(BatItemId) ? "Bring your baseball bat from the earlier stages first"
            : IsEquipped ? "E / Put the walking support away" : "E / Use the baseball bat as a walking support"; } }

        public bool TryToggle(RoomInteractor user)
        {
            RefreshFromState();
            if (!isActiveAndEnabled || !SessionReady || user == null || user.session != session ||
                user.gameObject.scene != gameObject.scene || session.State.Age != LifeAge.Elder ||
                !session.RoomInputActive || user.IsHolding || user.IsPlacing || !session.State.CanUse(BatItemId)) return false;
            var interaction = GetComponent<LabInteractable>();
            if (interaction != null && (interaction.session != session || !interaction.AgeAllowed)) return false;

            // This is a new use for the inherited bat. Never create or consume a separate cane item.
            managedState = session.State;
            managedState.CaneEquipped = !managedState.CaneEquipped;
            session.Tell(managedState.CaneEquipped
                ? "Walking support equipped. You can walk up gentle slopes. Take care at ledges."
                : "Walking support put away. Use it again before climbing a slope.");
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
