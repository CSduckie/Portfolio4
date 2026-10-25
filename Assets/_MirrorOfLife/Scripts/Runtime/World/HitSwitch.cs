using System;
using UnityEngine;

namespace MirrorOfLife
{
    [AddComponentMenu("Mirror Of Life/World/Hit Switch")]
    public sealed class HitSwitch : SideInteractable
    {
        public LockedDoor[] doors = Array.Empty<LockedDoor>();
        public Collider targetCollider;
        public Renderer visual;
        public Color offColor = new Color(1, .23f, .3f);
        public Color onColor = new Color(.25f, .9f, .4f);
        public bool IsOn { get; private set; }
        public override bool SupportsBatReach { get { return true; } }

        public HitSwitch() { ageMask = 2; displayName = "Operate switch with bat"; }

        private void Awake()
        {
            if (targetCollider == null) targetCollider = GetComponentInChildren<Collider>();
            if (visual == null) visual = GetComponentInChildren<Renderer>();
            ApplyVisual();
        }

        public bool TryReceiveHit(BatController source)
        {
            return source != null && source.IsResolvingContact(this) && Activate(source.session);
        }

        public override bool CanInteract(GameSession user)
        {
            if (!base.CanInteract(user) || !CanActivate(user)) return false;
            var bat = user.GetComponent<BatController>();
            return bat != null && bat.CanReachInteraction(this, SideInteractor.InteractionOrigin(user));
        }

        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            return CanInteract(user) && Activate(user);
        }

        private bool CanActivate(GameSession user)
        {
            if (!isActiveAndEnabled || IsOn || targetCollider == null ||
                !targetCollider.enabled || !targetCollider.gameObject.activeInHierarchy ||
                user == null || user.gameObject.scene != gameObject.scene ||
                (session != null && session != user) || doors == null || doors.Length == 0) return false;
            foreach (var door in doors)
                if (door == null || door.gameObject.scene != gameObject.scene || !door.CanSetOpen(true, user)) return false;
            return true;
        }

        private bool Activate(GameSession user)
        {
            if (!CanActivate(user)) return false;
            foreach (var door in doors) door.TrySetOpen(true, user);
            session = user;
            IsOn = true;
            ApplyVisual();
            user.Notify();
            user.Tell("Bat interaction activated the switch. The linked door stays open.");
            return true;
        }

        private void ApplyVisual()
        {
            if (visual == null) return;
            var properties = new MaterialPropertyBlock();
            visual.GetPropertyBlock(properties);
            properties.SetColor("_BaseColor", IsOn ? onColor : offColor);
            properties.SetColor("_Color", IsOn ? onColor : offColor);
            visual.SetPropertyBlock(properties);
        }
    }
}
