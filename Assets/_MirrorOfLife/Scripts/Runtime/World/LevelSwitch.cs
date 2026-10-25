using UnityEngine;
namespace MirrorOfLife
{
    public sealed class LevelSwitch : SideInteractable
    {
        public LockedDoor[] doors;
        [Tooltip("Permanent switches stay on after the first successful activation. Disable for a toggle switch.")]
        public bool permanent = true;
        public bool startOn;
        public Renderer visual;
        public Color offColor = new Color(1f, 0.32f, 0.36f);
        public Color onColor = new Color(0.28f, 0.85f, 0.42f);
        public bool IsOn { get; private set; }
        public override bool SupportsBatReach { get { return true; } }
        public override bool CanInteract(GameSession user)
        { return base.CanInteract(user) && (!permanent || !IsOn); }
        private void Awake() { IsOn = startOn; ApplyVisual(); }
        private void Start()
        {
            if (startOn && doors != null) foreach (LockedDoor door in doors) if (door != null) door.TrySetOpen(true, ResolveSession(null));
        }
        public override string GetPrompt(GameSession user)
        {
            if (permanent && IsOn) return displayName + " / Open";
            return "E / " + displayName + (IsOn ? " / Close linked door" : " / Open linked door");
        }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (!CanInteract(user)) return false;
            if (permanent && IsOn) { user.Tell("This switch is already on. The linked door stays open."); return false; }
            bool next = !IsOn;
            if (doors == null || doors.Length == 0)
            { user.Tell("This switch has no linked door."); return false; }
            foreach (LockedDoor door in doors)
            {
                if (door == null || !door.CanSetOpen(next, user))
                { user.Tell("The door cannot close while the player is in its opening."); return false; }
            }
            foreach (LockedDoor door in doors) door.TrySetOpen(next, user);
            IsOn = next; ApplyVisual(); user.Notify();
            user.Tell(IsOn ? "Switch activated. The linked door is open." : "Switch off. The linked door is closed.");
            return true;
        }
        public bool ResetUnfinished(GameSession user = null)
        {
            user = ResolveSession(user);
            if (permanent && IsOn) return false;
            if (doors != null)
            {
                foreach (LockedDoor door in doors) if (door != null && !door.CanSetOpen(startOn, user)) return false;
                foreach (LockedDoor door in doors) if (door != null) door.TrySetOpen(startOn, user);
            }
            IsOn = startOn; ApplyVisual(); return true;
        }
        private void ApplyVisual()
        {
            if (visual == null) visual = GetComponentInChildren<Renderer>(true);
            if (visual == null) return;
            MaterialPropertyBlock property = new MaterialPropertyBlock();
            visual.GetPropertyBlock(property); property.SetColor("_BaseColor", IsOn ? onColor : offColor); visual.SetPropertyBlock(property);
        }
    }
}
