using System;
using UnityEngine;

namespace MirrorOfLife
{
    [AddComponentMenu("Mirror Of Life/World/Adult Level Goal")]
    public sealed class AdultLevelGoal : SideInteractable
    {
        public string goalId = "adult_level_03";
        public AdultBossInteraction boss;
        public string[] requiredPuzzleIds = Array.Empty<string>();
        [Tooltip("Leave disabled until an explicit, safe elder arrival is authored in this scene.")]
        public bool advanceToElder;
        public string growthNodeId = "adult_level_03_complete";
        public Transform elderSpawn;
        [Tooltip("Optional elder scene in build settings. Empty preserves the same-scene arrival.")]
        public string nextSceneName = "";
        [Tooltip("Items that must remain owned when leaving for the elder scene. Empty preserves legacy scenes.")]
        public string[] requiredInventoryIds = Array.Empty<string>();

        public AdultLevelGoal() { ageMask = 4; displayName = "Complete the adult stage"; }
        public bool IsComplete { get { return session != null && session.State != null &&
            !string.IsNullOrWhiteSpace(goalId) && session.State.CompletedPuzzles.Contains(goalId); } }
        public bool RequirementsMet(GameSession user = null)
        {
            user = ResolveSession(user);
            if (user == null || user.State == null || !AgeAllowed(user) || string.IsNullOrWhiteSpace(goalId) ||
                boss == null || boss.gameObject.scene != gameObject.scene || !boss.IsComplete) return false;
            if (requiredPuzzleIds != null) foreach (var id in requiredPuzzleIds)
                if (string.IsNullOrWhiteSpace(id) || !user.State.CompletedPuzzles.Contains(id)) return false;
            if (requiredInventoryIds != null) foreach (var id in requiredInventoryIds)
                if (string.IsNullOrWhiteSpace(id) || !user.State.CanUse(id)) return false;
            return advanceToElder ? ElderDestinationReady(user) : string.IsNullOrWhiteSpace(nextSceneName);
        }
        private bool ElderDestinationReady(GameSession user)
        {
            if (!string.IsNullOrWhiteSpace(nextSceneName))
                return !string.IsNullOrWhiteSpace(growthNodeId) && !user.State.GrowthNodes.Contains(growthNodeId) &&
                    StageTransfer.CanLoad(nextSceneName);
            int elder = (int)LifeAge.Elder;
            return !string.IsNullOrWhiteSpace(growthNodeId) && !user.State.GrowthNodes.Contains(growthNodeId) &&
                user.checkpoints != null && user.checkpoints.stageSpawns != null && user.checkpoints.stageSpawns.Length > elder &&
                user.tuning != null && user.tuning.ages != null && user.tuning.ages.Length > elder && user.tuning.ages[elder] != null &&
                user.presentation != null && elderSpawn != null && elderSpawn.gameObject.activeInHierarchy &&
                elderSpawn.gameObject.scene == gameObject.scene && elderSpawn != user.checkpoints.stageSpawns[(int)LifeAge.Adult] &&
                AdultInteractionRules.SafeArrival(user, elderSpawn.position);
        }
        public override bool CanInteract(GameSession user) { return base.CanInteract(user) && !IsComplete; }
        public override string GetPrompt(GameSession user)
        {
            user = ResolveSession(user);
            if (user != null && user.State != null && requiredInventoryIds != null)
                foreach (var id in requiredInventoryIds)
                    if (!string.IsNullOrWhiteSpace(id) && !user.State.CanUse(id))
                        return "Before leaving, bring: " + id.Replace('_', ' ');
            return RequirementsMet(user) ? "E / Complete adult stage" : "E / Finish the route and help the boss first";
        }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (!CanInteract(user) || !AdultInteractionRules.InReach(this, user) || !RequirementsMet(user)) return false;
            if (!string.IsNullOrWhiteSpace(nextSceneName))
            {
                if (!advanceToElder) return false;
                var next = user.State.Clone();
                if (!next.TryGrow(LifeAge.Adult, growthNodeId)) return false;
                next.CompletedPuzzles.Add(goalId);
                return StageTransfer.TryLoad(user, nextSceneName, next);
            }
            if (advanceToElder)
            {
                var previous = user.checkpoints.stageSpawns[(int)LifeAge.Elder];
                user.checkpoints.stageSpawns[(int)LifeAge.Elder] = elderSpawn;
                user.State.CompletedPuzzles.Add(goalId);
                if (!user.Advance(LifeAge.Adult, growthNodeId))
                {
                    user.checkpoints.stageSpawns[(int)LifeAge.Elder] = previous;
                    user.State.CompletedPuzzles.Remove(goalId);
                    return false;
                }
            }
            else { user.State.CompletedPuzzles.Add(goalId); user.Notify(); }
            user.Tell(advanceToElder ? "Adult stage complete. You have reached the elder arrival." :
                "Adult stage complete. The elder chapter is not part of this level yet.");
            return true;
        }
    }

    internal static class AdultInteractionRules
    {
        public static bool InReach(SideInteractable target, GameSession user)
        {
            if (user == null || user.side == null || target.gameObject.scene != user.gameObject.scene ||
                (target.session != null && target.session != user) || target.interactionRadius <= 0 ||
                float.IsNaN(target.interactionRadius) || float.IsInfinity(target.interactionRadius)) return false;
            return (target.InteractionPosition - SideInteractor.InteractionOrigin(user)).sqrMagnitude <=
                target.interactionRadius * target.interactionRadius;
        }

        public static bool SafeArrival(GameSession user, Vector3 feet)
        {
            if (float.IsNaN(feet.x) || float.IsNaN(feet.y) || float.IsNaN(feet.z) ||
                float.IsInfinity(feet.x) || float.IsInfinity(feet.y) || float.IsInfinity(feet.z) || user.side == null) return false;
            var actor = user.side.GetComponent<CharacterController>();
            if (actor == null) return false;
            Vector3 scale = actor.transform.lossyScale;
            float radius = Mathf.Max(.01f, actor.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) - .02f);
            float half = Mathf.Max(0, actor.height * Mathf.Abs(scale.y) * .5f - radius - .02f);
            Vector3 centre = feet + actor.transform.TransformVector(actor.center);
            Physics.SyncTransforms();
            foreach (var obstacle in Physics.OverlapCapsule(centre - Vector3.up * half, centre + Vector3.up * half,
                radius, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (!obstacle.transform.IsChildOf(user.side.transform)) return false;
            foreach (var hit in Physics.RaycastAll(feet + Vector3.up * .1f, Vector3.down, .6f,
                Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(user.side.transform) && hit.normal.y > .5f) return true;
            return false;
        }
    }
}
