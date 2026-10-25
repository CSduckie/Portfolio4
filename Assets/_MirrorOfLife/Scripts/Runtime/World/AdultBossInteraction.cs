using System;
using UnityEngine;

namespace MirrorOfLife
{
    [AddComponentMenu("Mirror Of Life/World/Adult Boss Interaction")]
    public sealed class AdultBossInteraction : SideInteractable
    {
        public string puzzleId = "adult_boss_lighter";
        public string itemId = "lighter";
        public Collider[] blockerColliders = Array.Empty<Collider>();
        public Renderer[] blockingVisuals = Array.Empty<Renderer>();
        public Transform stepAsidePoint;
        private GameSession subscribedSession;
        private bool asidePositionCaptured;
        private Vector3 asidePosition;

        public AdultBossInteraction() { ageMask = 4; displayName = "Lend the boss a light"; }
        public bool IsComplete { get { return session != null && session.State != null &&
            !string.IsNullOrWhiteSpace(puzzleId) && session.State.CompletedPuzzles.Contains(puzzleId); } }
        private void OnEnable()
        {
            subscribedSession = ResolveSession(null);
            if (subscribedSession != null) subscribedSession.Changed += RefreshFromState;
            RefreshFromState();
        }
        private void Start() { RefreshFromState(); }
        private void OnDisable()
        { if (subscribedSession != null) subscribedSession.Changed -= RefreshFromState; }
        public void RefreshFromState()
        {
            bool complete = IsComplete;
            if (blockerColliders != null) foreach (var value in blockerColliders) if (value != null) value.enabled = !complete;
            if (blockingVisuals != null) foreach (var value in blockingVisuals)
                if (value != null) value.enabled = !complete || stepAsidePoint != null;
            if (complete && stepAsidePoint != null)
            {
                if (!asidePositionCaptured) { asidePosition = stepAsidePoint.position; asidePositionCaptured = true; }
                transform.position = asidePosition;
            }
        }
        public override bool CanInteract(GameSession user)
        { return base.CanInteract(user) && !IsComplete && !string.IsNullOrWhiteSpace(puzzleId); }
        public override string GetPrompt(GameSession user)
        {
            return user != null && user.State != null && user.State.CanUse(itemId)
                ? "E / Lend the boss a light — open the route" : "E / The boss needs a light";
        }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (!CanInteract(user) || !AdultInteractionRules.InReach(this, user) || string.IsNullOrWhiteSpace(itemId) ||
                !user.State.CanUse(itemId)) return false;
            user.State.CompletedPuzzles.Add(puzzleId);
            RefreshFromState(); user.Notify();
            user.Tell("The boss borrows a light and clears the route. You keep the lighter.");
            return true;
        }
    }
}
