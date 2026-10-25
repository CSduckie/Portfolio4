using UnityEngine;
namespace MirrorOfLife
{
    public sealed class LevelGoal : SideInteractable
    {
        public string itemId = "bubble_wand";
        public string goalId = "child_level_01";
        public LevelSwitch[] requiredSwitches;
        [Header("Student stage handoff")]
        [Tooltip("When enabled, handing in the wand starts the existing iris transition to the student scene. Disabled with an empty destination preserves the sandbox completion behavior.")]
        public bool advanceToStudent;
        public string growthNodeId = "child_level_01_complete";
        [Tooltip("Enabled Build Settings scene for the student stage. Level1TestScene uses Level02.")]
        public string nextSceneName = "";
        private bool UsesStageTransfer { get { return advanceToStudent || !string.IsNullOrWhiteSpace(nextSceneName); } }
        public bool IsComplete
        {
            get
            {
                GameSession user = ResolveSession(null);
                return user != null && user.State != null && user.State.CompletedPuzzles.Contains(goalId);
            }
        }
        public bool RequirementsMet(GameSession user = null)
        {
            user = ResolveSession(user);
            return AgeAllowed(user) && user.State.Item(itemId) == ItemStatus.Delivered && LinkedDoorsReady();
        }
        private bool LinkedDoorsReady()
        {
            if (requiredSwitches == null || requiredSwitches.Length == 0) return false;
            foreach (LevelSwitch target in requiredSwitches) if (target == null || !target.IsOn) return false;
            return true;
        }
        public bool TryComplete(GameSession user = null)
        {
            user = ResolveSession(user);
            if (!RequirementsMet(user) || IsComplete) return false;
            if (UsesStageTransfer) return TryStartStudentScene(user);
            if (!user.State.CompletedPuzzles.Add(goalId)) return false;
            user.Notify(); user.Tell("Child level complete. The bubble wand has been handed in.");
            return true;
        }
        private bool TryStartStudentScene(GameSession user)
        {
            if (!CanInteract(user) || IsComplete || !LinkedDoorsReady()) return false;
            if (!advanceToStudent || user.State.Age != LifeAge.Child || string.IsNullOrWhiteSpace(itemId) ||
                string.IsNullOrWhiteSpace(goalId) || string.IsNullOrWhiteSpace(growthNodeId) ||
                user.State.GrowthNodes.Contains(growthNodeId) || !StageTransfer.CanLoad(nextSceneName))
            { user.Tell("The student scene is not ready. Your inventory and progress are unchanged."); return false; }
            // Only the destination copy grows and consumes the wand. Keep the current
            // child and inventory intact throughout the close, and on cancellation/load failure.
            var nextState = user.State.Clone();
            if (nextState.Item(itemId) != ItemStatus.Delivered && !nextState.Deliver(itemId)) return false;
            if (!nextState.TryGrow(LifeAge.Child, growthNodeId)) return false;
            nextState.CompletedPuzzles.Add(goalId);
            if (!StageTransfer.TryLoad(user, nextSceneName, nextState))
            { user.Tell("The student scene could not load. Your inventory and progress are unchanged."); return false; }
            return true;
        }
        public override string GetPrompt(GameSession user)
        {
            user = ResolveSession(user);
            if (user == null || user.State == null) return "E / " + displayName;
            if (user.IsChangingScene) return displayName + " / Entering the student stage";
            if (IsComplete) return displayName + " / Complete";
            if (user.State.Item(itemId) == ItemStatus.Delivered) return displayName + " / Bubble wand handed in";
            if (user.State.CanUse(itemId) && !LinkedDoorsReady()) return "E / Ask about the locked doors";
            return user.State.CanUse(itemId) ? "E / Hand in bubble wand" : "E / Talk to " + displayName;
        }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (!CanInteract(user)) return false;
            if (UsesStageTransfer)
            {
                if (IsComplete) return false;
                if (!user.State.CanUse(itemId) && user.State.Item(itemId) != ItemStatus.Delivered)
                { user.Tell("Bring the bubble wand from the room first."); return false; }
                if (!LinkedDoorsReady())
                { user.Tell("Open both linked doors before handing in the bubble wand. Keep it for the remaining route."); return false; }
                return TryStartStudentScene(user);
            }
            if (user.State.Item(itemId) == ItemStatus.Delivered)
            {
                if (!TryComplete(user)) user.Tell("The bubble wand is already handed in. Open the remaining linked doors.");
                return false;
            }
            if (user.State.CanUse(itemId) && !LinkedDoorsReady())
            { user.Tell("Open both linked doors before handing in the bubble wand. Keep it for the remaining route."); return false; }
            if (!user.State.Deliver(itemId))
            { user.Tell("Bring the bubble wand from the room first."); return false; }
            user.Notify();
            if (!TryComplete(user)) user.Tell("Bubble wand handed in. Open both linked doors to complete this level.");
            return true;
        }
        private void Update()
        {
            GameSession user = ResolveSession(null);
            if (user != null && user.State != null && !IsComplete) TryComplete(user);
        }
    }
}
