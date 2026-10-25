using System;
using UnityEngine;

namespace MirrorOfLife
{
    [AddComponentMenu("Mirror Of Life/World/Elder Level Goal")]
    public sealed class ElderLevelGoal : SideInteractable
    {
        public string goalId = "elder_level_04";
        public string[] requiredPuzzleIds = Array.Empty<string>();
        public ElderLevelGoal() { ageMask = 8; displayName = "Reach the end of the path"; }
        public bool IsComplete { get { return session != null && session.State != null &&
            !string.IsNullOrWhiteSpace(goalId) && session.State.CompletedPuzzles.Contains(goalId); } }
        public bool RequirementsMet(GameSession user = null)
        {
            user = ResolveSession(user);
            if (user == null || user.State == null || !AgeAllowed(user) || string.IsNullOrWhiteSpace(goalId)) return false;
            if (requiredPuzzleIds != null) foreach (string id in requiredPuzzleIds)
                if (string.IsNullOrWhiteSpace(id) || !user.State.CompletedPuzzles.Contains(id)) return false;
            return true;
        }
        public override bool CanInteract(GameSession user) { return base.CanInteract(user) && !IsComplete; }
        public override string GetPrompt(GameSession user)
        { return IsComplete ? "The path is complete" : RequirementsMet(user) ? "E / Complete the elder chapter" : "There are still memories along the path"; }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (!CanInteract(user) || !AdultInteractionRules.InReach(this, user) || !RequirementsMet(user)) return false;
            user.State.CompletedPuzzles.Add(goalId); user.Notify();
            user.Tell("The elder chapter is complete. You have reached the end of the path."); return true;
        }
    }
}
