using System;
using UnityEngine;

namespace MirrorOfLife
{
    [AddComponentMenu("Mirror Of Life/World/Adult Breakable Glass")]
    public sealed class AdultBreakableGlass : SideInteractable
    {
        public string puzzleId = "adult_glass";
        public string itemId = "baseball_bat";
        public Collider[] solidColliders = Array.Empty<Collider>();
        public Renderer[] closedVisuals = Array.Empty<Renderer>();
        private GameSession subscribedSession;

        public AdultBreakableGlass() { ageMask = 4; displayName = "Break glass with bat"; }
        public override bool SupportsBatReach { get { return true; } }
        public bool IsBroken { get { return session != null && session.State != null &&
            !string.IsNullOrWhiteSpace(puzzleId) && session.State.CompletedPuzzles.Contains(puzzleId); } }

        private void Awake()
        {
            if (solidColliders == null || solidColliders.Length == 0) solidColliders = GetComponentsInChildren<Collider>(true);
            if (closedVisuals == null || closedVisuals.Length == 0) closedVisuals = GetComponentsInChildren<Renderer>(true);
        }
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
            bool closed = !IsBroken;
            if (solidColliders != null) foreach (var value in solidColliders) if (value != null) value.enabled = closed;
            if (closedVisuals != null) foreach (var value in closedVisuals) if (value != null) value.enabled = closed;
        }
        public override bool CanInteract(GameSession user)
        {
            if (!base.CanInteract(user) || IsBroken || string.IsNullOrWhiteSpace(puzzleId) ||
                user.side == null || user.gameObject.scene != gameObject.scene || !user.State.CanUse(itemId)) return false;
            var bat = user.GetComponent<BatController>();
            return bat != null && bat.CanReachInteraction(this, SideInteractor.InteractionOrigin(user));
        }
        public override string GetPrompt(GameSession user)
        {
            return user != null && user.State != null && user.State.CanUse(itemId)
                ? "E / Break glass with bat" : "E / Glass barrier — bring the baseball bat";
        }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (!CanInteract(user) || user.gameObject.scene != gameObject.scene || !user.State.CanUse(itemId)) return false;
            var bat = user.GetComponent<BatController>();
            if (bat == null || !bat.CanReachInteraction(this, SideInteractor.InteractionOrigin(user))) return false;
            if (!user.State.CompletedPuzzles.Add(puzzleId)) return false;
            RefreshFromState(); user.Notify();
            user.Tell("Glass cleared. The baseball bat stays in your inventory.");
            return true;
        }
    }
}
