using UnityEngine;

namespace MirrorOfLife
{
    [AddComponentMenu("Mirror Of Life/World/Elder Lighter Handover")]
    public sealed class ElderLighterHandover : SideInteractable
    {
        public string puzzleId = "elder_lighter_handover";
        [TextArea] public string completedMessage = "The lighter is put away for good. Continue along the path.";
        public ElderLighterHandover() { ageMask = 8; displayName = "Put away the lighter"; }
        public bool IsComplete { get { return session != null && session.State != null &&
            !string.IsNullOrWhiteSpace(puzzleId) && session.State.CompletedPuzzles.Contains(puzzleId); } }
        public override string GetPrompt(GameSession user)
        {
            if (IsComplete) return "The lighter has been put away";
            return user != null && user.State != null && user.State.CanUse("lighter")
                ? "E / Hand over the lighter" : "Bring the lighter from your earlier years";
        }
        public override bool CanInteract(GameSession user)
        { return base.CanInteract(user) && !IsComplete && !string.IsNullOrWhiteSpace(puzzleId); }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (!CanInteract(user) || !AdultInteractionRules.InReach(this, user) ||
                !user.State.Deliver("lighter")) return false;
            user.State.CompletedPuzzles.Add(puzzleId);
            user.Notify(); user.Tell(completedMessage); return true;
        }
    }
}
