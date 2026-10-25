using UnityEngine;

namespace MirrorOfLife
{
    /// <summary>Keeps one existing inventory pickup in an animated drawer until it is collected.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(LabInteractable))]
    public sealed class DrawerContainedPickup : MonoBehaviour
    {
        public AnimatedRoomFurniture drawer;
        public Transform pickupAnchor;
        public Transform collectedParent;
        public Vector3 storedLocalScale = Vector3.one;
        public string openIdleStateName = "OpenIdle";

        LabInteractable pickup;
        GameSession subscribedSession;
        bool observedState, previousAvailable, previousAccessible;

        LabInteractable Pickup { get { return pickup != null ? pickup : (pickup = GetComponent<LabInteractable>()); } }
        public string BlockedPrompt { get { return "先打开抽屉，再拾取里面的物品"; } }
        public bool IsStored { get { return pickupAnchor != null && transform.parent == pickupAnchor; } }
        public bool IsConfigured
        {
            get
            {
                var prop = Pickup;
                var drawerProp = drawer != null ? drawer.GetComponent<LabInteractable>() : null;
                return prop != null && prop.kind == InteractionKind.Acquire && prop.session != null &&
                    drawer != null && drawerProp != null && drawerProp.session == prop.session &&
                    drawerProp.kind == InteractionKind.Open && pickupAnchor != null &&
                    pickupAnchor != drawer.transform && pickupAnchor.IsChildOf(drawer.transform) &&
                    !pickupAnchor.IsChildOf(transform) && collectedParent != null &&
                    collectedParent != transform && !collectedParent.IsChildOf(transform) &&
                    !collectedParent.IsChildOf(drawer.transform) && !string.IsNullOrEmpty(openIdleStateName);
            }
        }
        public bool IsDrawerAccessible
        {
            get
            {
                if (!isActiveAndEnabled || !IsConfigured || !drawer.isActiveAndEnabled || !drawer.IsConfigured || !drawer.IsOpen)
                    return false;
                var animator = drawer.animator;
                return animator != null && animator.isInitialized && animator.layerCount > 0 &&
                    !animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).IsName(openIdleStateName);
            }
        }
        public bool CanAcquire(RoomInteractor user)
        {
            var prop = Pickup;
            return IsDrawerAccessible && IsStored && user != null && prop.session == user.session &&
                prop.session.State != null && prop.session.RoomInputActive && !user.IsPlacing && prop.AgeAllowed &&
                prop.session.State.Item(prop.itemId) == ItemStatus.Available;
        }

        void OnEnable() { if (Application.isPlaying) { ObserveSession(); Synchronize(true); } }
        void Start() { ObserveSession(); Synchronize(true); }
        void LateUpdate() { ObserveSession(); Synchronize(false); }
        void OnDisable()
        {
            Unsubscribe(); observedState = false;
            if (Application.isPlaying) DisablePickupCollider();
        }
        void OnDestroy() { Unsubscribe(); }

        void ObserveSession()
        {
            var next = Pickup != null ? Pickup.session : null;
            if (next == subscribedSession) return;
            Unsubscribe(); subscribedSession = next;
            if (subscribedSession != null) subscribedSession.Changed += OnSessionChanged;
            observedState = false;
        }
        void Unsubscribe()
        {
            if (subscribedSession != null) subscribedSession.Changed -= OnSessionChanged;
            subscribedSession = null;
        }
        void OnSessionChanged() { Synchronize(true); }
        void DisablePickupCollider()
        {
            var collider = GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
        }
        void Synchronize(bool force)
        {
            if (!Application.isPlaying) return;
            var prop = Pickup;
            if (prop == null || prop.session == null || prop.session.State == null || !IsConfigured)
            { DisablePickupCollider(); observedState = false; return; }

            bool available = prop.session.State.Item(prop.itemId) == ItemStatus.Available;
            var desiredParent = available ? pickupAnchor : collectedParent;
            bool movedParent = transform.parent != desiredParent;
            if (movedParent)
            {
                transform.SetParent(desiredParent, !available);
                if (available)
                {
                    transform.localPosition = Vector3.zero;
                    transform.localRotation = Quaternion.identity;
                    transform.localScale = storedLocalScale;
                }
            }
            bool accessible = IsDrawerAccessible;
            if (force || movedParent || !observedState || available != previousAvailable || accessible != previousAccessible)
                prop.Refresh();
            previousAvailable = available; previousAccessible = accessible; observedState = true;
        }
    }
}
