using System;
using UnityEngine;

namespace MirrorOfLife
{
    [AddComponentMenu("Mirror Of Life/World/Adult Company Entrance")]
    public sealed class AdultCompanyEntrance : SideInteractable
    {
        public string puzzleId = "adult_company_entry";
        public string itemId = "game_console";
        public string keyId = "company_key";
        public LockedDoor[] doors = Array.Empty<LockedDoor>();
        private GameSession subscribedSession;

        public AdultCompanyEntrance() { ageMask = 4; displayName = "Collect company key"; }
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
            if (!IsComplete || doors == null) return;
            foreach (var door in doors) if (door != null) door.TrySetOpen(true, session);
        }
        public override bool CanInteract(GameSession user) { return base.CanInteract(user) && !IsComplete; }
        public override string GetPrompt(GameSession user)
        {
            if (user == null || user.State == null || user.State.Item(itemId) == ItemStatus.Available)
                return "E / Company entrance — bring the game console";
            return user.State.Item(itemId) == ItemStatus.Delivered
                ? "E / Student hand-in recorded — collect company key" : "E / Hand in console and collect company key";
        }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (!CanInteract(user) || !AdultInteractionRules.InReach(this, user) || string.IsNullOrWhiteSpace(puzzleId) ||
                string.IsNullOrWhiteSpace(itemId) || string.IsNullOrWhiteSpace(keyId) || itemId == keyId ||
                user.State.Item(itemId) == ItemStatus.Available || user.State.Item(keyId) == ItemStatus.Delivered ||
                doors == null || doors.Length == 0) return false;
            foreach (var door in doors)
                if (door == null || door.gameObject.scene != gameObject.scene || !door.CanSetOpen(true, user)) return false;
            if (user.State.Item(itemId) == ItemStatus.Owned && !user.State.Deliver(itemId)) return false;
            if (user.State.Item(keyId) == ItemStatus.Available) user.State.Acquire(keyId);
            user.State.CompletedPuzzles.Add(puzzleId);
            RefreshFromState(); user.Notify();
            user.Tell("Company key received. The entrance stays open; your console hand-in is recorded.");
            return true;
        }
    }
}
