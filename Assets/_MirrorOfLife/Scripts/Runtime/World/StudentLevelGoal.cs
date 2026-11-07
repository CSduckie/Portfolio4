using System;
using UnityEngine;

namespace MirrorOfLife
{
    [AddComponentMenu("Mirror Of Life/World/Student Level Goal")]
    public sealed class StudentLevelGoal : SideInteractable
    {
        public string itemId = "game_console";
        public string goalId = "student_level_02";
        [Tooltip("Optional prerequisites. Every configured switch must be on before the console is accepted.")]
        public LevelSwitch[] requiredSwitches = Array.Empty<LevelSwitch>();
        public bool advanceToAdult;
        public string growthNodeId = "student_level_02_complete";
        [Tooltip("Optional explicit adult destination. Only the Adult stage-spawn slot is changed on successful completion.")]
        public Transform adultSpawn;
        [Tooltip("Optional build-settings scene to load after student completion. Empty preserves the existing same-scene handoff.")]
        public string nextSceneName = "";
        [Tooltip("Optional inherited items that must still be owned before leaving this stage. Empty keeps legacy test-scene behavior.")]
        public string[] requiredInventoryIds = Array.Empty<string>();
        [Tooltip("HUD action when the console can be handed in, without the E key prefix.")]
        public string handInAction = "Return game console";

        // Pure serialized defaults; no Unity object access occurs in the constructor.
        public StudentLevelGoal() { ageMask = 2; displayName = "Return game console"; }

        public bool IsComplete
        {
            get
            {
                var user = ResolveSession(null);
                return user != null && user.State != null && user.State.CompletedPuzzles.Contains(goalId);
            }
        }
        private bool SwitchesReady()
        {
            if (requiredSwitches == null) return true;
            foreach (var target in requiredSwitches) if (target == null || !target.IsOn) return false;
            return true;
        }
        private string MissingInventory(GameSession user)
        {
            if (requiredInventoryIds == null || requiredInventoryIds.Length == 0) return "";
            var missing = new System.Collections.Generic.List<string>();
            foreach (var id in requiredInventoryIds)
            {
                if (!string.IsNullOrWhiteSpace(id) && user.State.CanUse(id)) continue;
                string name = id == "baseball_bat" ? "baseball bat" : id == "lighter" ? "lighter" :
                    id == "suitcase" ? "suitcase" : string.IsNullOrWhiteSpace(id) ? "an unconfigured required item" : id.Replace('_', ' ');
                if (!missing.Contains(name)) missing.Add(name);
            }
            return string.Join(", ", missing);
        }
        private bool TryAdultDestination(GameSession user, out Transform destination)
        {
            destination = null;
            if (!advanceToAdult) return string.IsNullOrWhiteSpace(nextSceneName);
            if (!string.IsNullOrWhiteSpace(nextSceneName))
                return user.State.Age == LifeAge.Student && !string.IsNullOrWhiteSpace(growthNodeId) &&
                    !user.State.GrowthNodes.Contains(growthNodeId) && StageTransfer.CanLoad(nextSceneName);
            int adult = (int)LifeAge.Adult;
            if (user.State.Age != LifeAge.Student || string.IsNullOrWhiteSpace(growthNodeId) ||
                user.State.GrowthNodes.Contains(growthNodeId) || user.checkpoints == null ||
                user.checkpoints.stageSpawns == null || user.checkpoints.stageSpawns.Length <= adult ||
                user.side == null || user.presentation == null || user.tuning == null ||
                user.tuning.ages == null || user.tuning.ages.Length <= adult || user.tuning.ages[adult] == null)
                return false;
            destination = adultSpawn != null ? adultSpawn : user.checkpoints.stageSpawns[adult];
            if (destination == null || !destination.gameObject.activeInHierarchy ||
                destination.gameObject.scene != user.gameObject.scene) return false;
            // The original sandbox points every age at StudentSpawn. That is not an adult handoff.
            if (adultSpawn == null && destination == user.checkpoints.stageSpawns[(int)LifeAge.Student]) return false;
            var p = destination.position;
            return !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) &&
                !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z);
        }
        public bool RequirementsMet(GameSession user = null)
        {
            user = ResolveSession(user);
            Transform destination;
            return user != null && user.State != null && AgeAllowed(user) &&
                !string.IsNullOrWhiteSpace(itemId) && !string.IsNullOrWhiteSpace(goalId) &&
                user.State.CanUse(itemId) && string.IsNullOrEmpty(MissingInventory(user)) &&
                SwitchesReady() && TryAdultDestination(user, out destination);
        }
        public override string GetPrompt(GameSession user)
        {
            user = ResolveSession(user);
            if (user == null || user.State == null) return "E / Return game console";
            if (string.IsNullOrWhiteSpace(itemId) || string.IsNullOrWhiteSpace(goalId)) return "Student destination is not configured";
            if (IsComplete) return "Game console returned / Student level complete";
            if (user.State.Item(itemId) == ItemStatus.Delivered) return "Game console already returned";
            if (!user.State.CanUse(itemId)) return "E / Talk — bring the game console";
            string missing = MissingInventory(user);
            if (!string.IsNullOrEmpty(missing)) return "E / Before leaving, collect: " + missing;
            if (!SwitchesReady()) return "E / Talk — activate the remaining switches first";
            return "E / " + handInAction;
        }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (user == null || !CanInteract(user)) return false;
            if (string.IsNullOrWhiteSpace(itemId) || string.IsNullOrWhiteSpace(goalId))
            { user.Tell("The student destination is not configured. Keep the game console for now."); return false; }
            if (IsComplete || user.State.Item(itemId) == ItemStatus.Delivered)
            { user.Tell("The game console has already been returned. It cannot be handed in again."); return false; }
            if (!user.State.CanUse(itemId))
            { user.Tell("Bring the game console from the room before finishing this stage."); return false; }
            string missing = MissingInventory(user);
            if (!string.IsNullOrEmpty(missing))
            { user.Tell("Before leaving, collect " + missing + " from the room. These items are needed in the adult stage."); return false; }
            if (!SwitchesReady())
            { user.Tell("Activate all required switches first. Keep the game console to finish the route."); return false; }
            Transform destination;
            if (!TryAdultDestination(user, out destination))
            { user.Tell("The adult destination is not ready. Keep the game console for now."); return false; }

            if (!string.IsNullOrWhiteSpace(nextSceneName))
            {
                // Prepare a full copy before starting the load: failed configuration
                // cannot consume the console or leave the student stage half completed.
                var nextState = user.State.Clone();
                if (!nextState.Deliver(itemId) || !nextState.TryGrow(LifeAge.Student, growthNodeId)) return false;
                nextState.CompletedPuzzles.Add(goalId);
                if (!StageTransfer.TryLoad(user, nextSceneName, nextState))
                { user.Tell("The adult scene could not load. Your inventory is unchanged."); return false; }
                return true;
            }

            // Validate the complete handoff before the permanent inventory change. No notification
            // is sent between delivery and growth, so observers see a consistent completed state.
            if (!user.State.Deliver(itemId)) return false;
            user.State.CompletedPuzzles.Add(goalId);
            if (advanceToAdult)
            {
                if (adultSpawn != null) user.checkpoints.stageSpawns[(int)LifeAge.Adult] = destination;
                if (!user.Advance(LifeAge.Student, growthNodeId))
                {
                    user.Notify();
                    user.Tell("Game console returned. The student stage is complete, but adult growth could not start.");
                    return true;
                }
            }
            else user.Notify();
            user.Tell(advanceToAdult
                ? "Game console returned. Student stage complete; the adult stage begins."
                : "Game console returned. Student stage complete.");
            return true;
        }
    }
}
