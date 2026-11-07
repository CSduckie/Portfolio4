using UnityEngine;

namespace MirrorOfLife
{
    [AddComponentMenu("Mirror Of Life/World/Elder Lighter Handover")]
    public sealed class ElderLighterHandover : SideInteractable
    {
        public string puzzleId = "elder_lighter_handover";
        [TextArea] public string completedMessage = "The lighter is put away for good. Continue along the path.";
        [Tooltip("Optional solid passage barrier. It stays closed until this handover is complete. Leave empty for the original ungated interaction.")]
        public Collider passageBarrier;
        private GameSession subscribedSession;

        public ElderLighterHandover() { ageMask = 8; displayName = "Put away the lighter"; }
        public bool IsComplete { get { return session != null && session.State != null &&
            !string.IsNullOrWhiteSpace(puzzleId) && session.State.CompletedPuzzles.Contains(puzzleId); } }

        private void OnEnable() { RefreshPassageBarrier(); }
        private void Start() { RefreshPassageBarrier(); }
        private void OnDisable() { Unsubscribe(); }
        private void OnDestroy() { Unsubscribe(); }

        public void RefreshPassageBarrier()
        {
            if (passageBarrier == null || passageBarrier.gameObject.scene != gameObject.scene) return;
            var user = ResolveSession(null);
            if (user != null && user.gameObject.scene != gameObject.scene) return;
            if (subscribedSession != user)
            {
                Unsubscribe();
                subscribedSession = user;
                if (subscribedSession != null) subscribedSession.Changed += RefreshPassageBarrier;
            }
            passageBarrier.enabled = !IsComplete;
        }

        private void Unsubscribe()
        {
            if (subscribedSession != null) subscribedSession.Changed -= RefreshPassageBarrier;
            subscribedSession = null;
        }

        public override string GetPrompt(GameSession user)
        {
            if (passageBarrier != null)
            {
                user = ResolveSession(user);
                if (IsComplete) return GameLanguage.IsEnglish ? "The path is open" : "道路已开放";
                return user != null && user.State != null && user.State.CanUse("lighter")
                    ? (GameLanguage.IsEnglish ? "E / Hand over the lighter" : "E / 上交打火机")
                    : (GameLanguage.IsEnglish ? "E / Bring the lighter from your room" : "E / 请先从房间带来打火机");
            }
            if (IsComplete) return "The lighter has been put away";
            return user != null && user.State != null && user.State.CanUse("lighter")
                ? "E / Hand over the lighter" : "Bring the lighter from your earlier years";
        }
        public override bool CanInteract(GameSession user)
        { return base.CanInteract(user) && !IsComplete && !string.IsNullOrWhiteSpace(puzzleId); }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (!CanInteract(user) || !AdultInteractionRules.InReach(this, user)) return false;
            if (!user.State.Deliver("lighter"))
            {
                if (passageBarrier != null) user.Tell(GameLanguage.IsEnglish
                    ? "Bring the lighter from your room and hand it over before continuing."
                    : "请先从房间带来打火机，上交后再继续前行。");
                return false;
            }
            user.State.CompletedPuzzles.Add(puzzleId);
            RefreshPassageBarrier();
            user.Notify();
            user.Tell(passageBarrier != null
                ? (GameLanguage.IsEnglish ? "The lighter has been handed over. You may continue." : "打火机已上交，可以继续前行了。")
                : completedMessage);
            return true;
        }
    }
}
