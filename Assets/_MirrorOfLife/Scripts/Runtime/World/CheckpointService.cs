using System.Collections.Generic;
using UnityEngine;
namespace MirrorOfLife
{
    public sealed class CheckpointService : MonoBehaviour
    {
        public GameSession session;
        public Transform[] stageSpawns;
        public WorldLink[] links;
        public RoomInteractor interactor;
        public Vector3 CurrentPosition { get; private set; }
        public string CurrentPuzzle { get; private set; }
        public int RespawnCount { get; private set; }
        public event System.Action CheckpointReached;
        public event System.Action CheckpointPresentationReset;
        private Object lastArrivalSource;
        private Vector3 lastArrivalPosition;
        private string lastArrivalPuzzle;
        private bool hasAnnouncedArrival;
        public void BeginStage()
        {
            hasAnnouncedArrival = false;
            lastArrivalSource = null;
            CheckpointPresentationReset?.Invoke();
            int age = (int)session.State.Age;
            CurrentPosition = stageSpawns[age].position;
            CurrentPuzzle = "bridge_" + age;
            session.side.Teleport(CurrentPosition);
        }
        public void SetCheckpoint(Vector3 position, string puzzle)
        {
            CurrentPosition = position; CurrentPuzzle = puzzle;
        }
        // Setup and restoration use SetCheckpoint silently. Only a real map arrival
        // calls this method, so entering a scene does not announce a checkpoint.
        public bool ArriveAtCheckpoint(Vector3 position, string puzzle, Object source)
        {
            bool repeated = hasAnnouncedArrival && lastArrivalSource == source &&
                lastArrivalPuzzle == puzzle && (lastArrivalPosition - position).sqrMagnitude < .000001f;
            SetCheckpoint(position, puzzle);
            if (repeated) return false;
            lastArrivalSource = source;
            lastArrivalPosition = position;
            lastArrivalPuzzle = puzzle;
            hasAnnouncedArrival = true;
            CheckpointReached?.Invoke();
            return true;
        }
        public void Respawn(string message)
        {
            session.CancelAdultOperations();
            if (session.studentConsole != null) session.studentConsole.ForceExit();
            if (session.suitcase != null) session.suitcase.CancelHolding();
            if (session.weights != null) session.weights.CancelHolding();
            Vector3 position;
            bool usedStageStart; string failure;
            if (!TryCheckpointReturnPosition(out position, out usedStageStart, out failure))
            {
                session.Tell(failure); return;
            }
            if (usedStageStart)
                message = "Checkpoint blocked. Returned to the safe stage start; your saved checkpoint is kept. " + message;
            RespawnCount++; TeleportCheckpointReturn(position, usedStageStart); session.Tell(message);
        }
        private void TeleportCheckpointReturn(Vector3 position, bool usedStageStart)
        {
            session.side.Teleport(position);
            if (!usedStageStart) return;
            foreach (var point in Object.FindObjectsByType<CheckpointPoint>(FindObjectsSortMode.None))
                if (point.gameObject.scene == session.gameObject.scene &&
                    (point.session == null || point.session == session)) point.SuppressCurrentEntry(session);
        }
        private bool TryCheckpointReturnPosition(out Vector3 position, out bool usedStageStart, out string failure)
        {
            usedStageStart = false; failure = null;
            if (TryResolveRespawnPosition(CurrentPosition, out position)) return true;
            int age = (int)session.State.Age;
            Transform stageSpawn = stageSpawns != null && age >= 0 && age < stageSpawns.Length
                ? stageSpawns[age] : null;
            if (stageSpawn == null || Mathf.Abs(stageSpawn.position.z - CurrentPosition.z) > .003f)
            {
                failure = "Checkpoint blocked: no safe stage start exists on this side-world plane.";
                return false;
            }
            Vector3 stagePosition = stageSpawn.position; stagePosition.z = CurrentPosition.z;
            // This bounded fallback never changes the saved checkpoint.
            if (!TryResolveRespawnPosition(stagePosition, out position))
            {
                failure = "Checkpoint blocked: the stage start is blocked too. Move the blocks or reset.";
                return false;
            }
            usedStageStart = true; return true;
        }
        // Checkpoint returns share the collision resolver. The authored checkpoint
        // and the general-purpose SideMotor.Teleport contract remain unchanged.
        private bool IsRespawnObstacle(Collider collider, CharacterController actor)
        {
            if (collider == null || collider == actor || !collider.enabled || collider.isTrigger ||
                !collider.gameObject.activeInHierarchy || collider.transform.IsChildOf(actor.transform) ||
                collider.GetComponentInParent<CheckpointPoint>() != null) return false;
            var marker = collider.GetComponentInParent<ProgressMarker>();
            if (marker != null && marker.kind == MarkerKind.Checkpoint) return false;
            var platform = collider.GetComponentInParent<ProjectedPlatform>();
            if (platform != null)
                return platform.HasSnapshot && platform.solid == collider && platform.solid.enabled;
            // A carried bubble is removed by the successful Teleport, so it is not
            // persistent respawn geometry. Ignore its collider while resolving.
            if (session.bubbles != null && session.bubbles.ActiveBubble != null &&
                collider.transform.IsChildOf(session.bubbles.ActiveBubble.transform)) return false;
            return (session.side.groundMask.value & (1 << collider.gameObject.layer)) != 0;
        }
        private bool RespawnCapsuleClear(CapsuleCollider shape, CharacterController actor,
            Vector3 feet, Vector3 centreOffset, HashSet<Collider> blockers = null)
        {
            Vector3 centre = feet + centreOffset;
            float lineHalf = Mathf.Max(0f, shape.height * .5f - shape.radius);
            bool clear = true;
            Collider[] innerContacts = null;
            foreach (var collider in Physics.OverlapCapsule(centre + Vector3.up * lineHalf,
                centre - Vector3.up * lineHalf, shape.radius, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                if (!IsRespawnObstacle(collider, actor)) continue;
                Vector3 direction; float depth;
                bool hasDirection = Physics.ComputePenetration(collider, collider.transform.position, collider.transform.rotation,
                    shape, centre, Quaternion.identity, out direction, out depth);
                if (hasDirection)
                {
                    if (depth <= .003f) continue;
                }
                else
                {
                    // At some convex face boundaries PhysX detects contact but cannot
                    // produce an MTD. The actual capsule query still identifies the overlap.
                    if (innerContacts == null) innerContacts = Physics.OverlapCapsule(
                        centre + Vector3.up * lineHalf, centre - Vector3.up * lineHalf,
                        Mathf.Max(.001f, shape.radius - .003f), Physics.AllLayers, QueryTriggerInteraction.Ignore);
                    if (System.Array.IndexOf(innerContacts, collider) < 0) continue;
                }
                if (blockers == null) return false;
                blockers.Add(collider); clear = false;
            }
            return clear;
        }
        private float RespawnCeilingLimit(Vector3 requested, Vector3 centreOffset,
            CapsuleCollider shape, CharacterController actor, HashSet<Collider> blockers)
        {
            float limit = requested.y + 8f;
            float bottom = requested.y + centreOffset.y - shape.height * .5f;
            foreach (var blocker in blockers)
                // An already intersecting overhead solid is not a floor to escape
                // upwards through. Resolve sideways/below instead of above its roof.
                if (blocker.bounds.min.y > bottom + .035f) limit = Mathf.Min(limit, requested.y - .004f);
            Vector3 centre = requested + centreOffset;
            float lineHalf = Mathf.Max(0f, shape.height * .5f - shape.radius);
            foreach (var hit in Physics.CapsuleCastAll(centre + Vector3.up * lineHalf,
                centre - Vector3.up * lineHalf, shape.radius, Vector3.up, 8f,
                Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (IsRespawnObstacle(hit.collider, actor) && !blockers.Contains(hit.collider) && hit.normal.y < -.05f)
                    limit = Mathf.Min(limit, requested.y + hit.distance - .004f);
            return limit;
        }
        private bool TryRespawnColumn(Vector3 requested, float x, float minimumY, float maximumY,
            CapsuleCollider shape, CharacterController actor, Vector3 centreOffset, bool nearestHeight, out Vector3 result)
        {
            result = requested;
            if (maximumY < minimumY) return false;
            float bottomOffset = centreOffset.y - shape.height * .5f;
            Vector3 rayOrigin = new Vector3(x, maximumY + bottomOffset + .25f, requested.z);
            var hits = Physics.RaycastAll(rayOrigin, Vector3.down, maximumY - minimumY + .5f,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => nearestHeight
                ? Mathf.Abs(a.point.y - bottomOffset - requested.y).CompareTo(
                    Mathf.Abs(b.point.y - bottomOffset - requested.y))
                : a.point.y.CompareTo(b.point.y));
            float minimumNormal = Mathf.Cos(Mathf.Clamp(session.Profile.maxSlope + .5f, 0f, 89f) * Mathf.Deg2Rad);
            foreach (var hit in hits)
            {
                if (!IsRespawnObstacle(hit.collider, actor) || hit.normal.y < minimumNormal) continue;
                // Stay within SideMotor's real support probe: feet+0.10, down 0.22.
                // This admits the .25-radius capsule's clearance above a 45-degree slope.
                float low = Mathf.Max(minimumY, hit.point.y - bottomOffset + .004f);
                float high = Mathf.Min(maximumY, hit.point.y - bottomOffset + .115f);
                if (low > high) continue;
                Vector3 candidate = new Vector3(x, low, requested.z);
                if (RespawnCapsuleClear(shape, actor, candidate, centreOffset)) { result = candidate; return true; }
                float previous = low;
                while (previous < high - .00001f)
                {
                    float next = Mathf.Min(previous + .02f, high);
                    candidate.y = next;
                    if (RespawnCapsuleClear(shape, actor, candidate, centreOffset))
                    {
                        // Refine the first clear interval, retaining the original
                        // X/Z and avoiding a visibly oversized vertical displacement.
                        float blocked = previous, clear = next;
                        for (int i = 0; i < 8; i++)
                        {
                            float middle = (blocked + clear) * .5f; candidate.y = middle;
                            if (RespawnCapsuleClear(shape, actor, candidate, centreOffset)) clear = middle;
                            else blocked = middle;
                        }
                        candidate.y = Mathf.Min(high, clear + .001f);
                        if (!RespawnCapsuleClear(shape, actor, candidate, centreOffset)) candidate.y = clear;
                        result = candidate; return true;
                    }
                    previous = next;
                }
            }
            return false;
        }
        private bool TryResolveRespawnPosition(Vector3 requested, out Vector3 result)
        {
            result = requested;
            var actor = session.side.GetComponent<CharacterController>();
            if (actor == null || !actor.enabled) return true;
            Physics.SyncTransforms();
            Bounds bounds = actor.bounds; Vector3 scale = actor.transform.lossyScale;
            Vector3 centreOffset = bounds.center - session.side.transform.position;
            var queryObject = new GameObject("RespawnCapsuleQuery_Runtime");
            queryObject.hideFlags = HideFlags.DontSave; queryObject.layer = 2;
            queryObject.transform.position = new Vector3(0, -10000, 0);
            var shape = queryObject.AddComponent<CapsuleCollider>();
            shape.isTrigger = true; shape.center = Vector3.zero; shape.direction = 1;
            shape.height = bounds.size.y;
            shape.radius = Mathf.Min(bounds.extents.y, actor.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            try
            {
                Physics.SyncTransforms();
                var blockers = new HashSet<Collider>();
                // Keep every already-clear checkpoint exact, including customised
                // safe children and the existing empty-ground coordinate contract.
                if (RespawnCapsuleClear(shape, actor, requested, centreOffset, blockers)) return true;
                float ceiling = RespawnCeilingLimit(requested, centreOffset, shape, actor, blockers);
                if (TryRespawnColumn(requested, requested.x, requested.y, ceiling,
                    shape, actor, centreOffset, false, out result)) return true;
                // Finite nearby ground search on the same side-world Z plane.
                // The ceiling cap prevents escaping a sealed roof via a teleport.
                for (int step = 1; step <= 16; step++)
                {
                    float offset = step * .25f;
                    if (TryRespawnColumn(requested, requested.x - offset, requested.y - 8f, ceiling,
                        shape, actor, centreOffset, true, out result) ||
                        TryRespawnColumn(requested, requested.x + offset, requested.y - 8f, ceiling,
                        shape, actor, centreOffset, true, out result)) return true;
                }
                result = requested; return false;
            }
            finally
            {
                shape.enabled = false;
                if (Application.isPlaying) Object.Destroy(queryObject);
                else Object.DestroyImmediate(queryObject);
            }
        }
        public void ResetCurrentPuzzle()
        {
            session.CancelAdultOperations();
            if (session.studentConsole != null) session.studentConsole.ForceExit();
            if (session.suitcase != null) session.suitcase.CancelHolding();
            if (session.weights != null) session.weights.CancelHolding();
            if (interactor != null && !session.State.CompletedPuzzles.Contains(CurrentPuzzle)) interactor.CancelPlacement();
            Vector3 previousPosition = session.side.transform.position;
            var resetLinks = new List<KeyValuePair<WorldLink, int>>();
            foreach (WorldLink link in links)
                if (link != null && link.puzzleId == CurrentPuzzle && !link.IsCompleted)
                {
                    resetLinks.Add(new KeyValuePair<WorldLink, int>(link, link.State));
                    link.ResetUnfinished();
                }
            if (session.projection != null) session.projection.ResetUnfinished(CurrentPuzzle);
            // Resolve against the final reset geometry, including the player's
            // persistent suitcase. A puzzle reset does not count as a death.
            Vector3 position; bool usedStageStart; string failure;
            if (!TryCheckpointReturnPosition(out position, out usedStageStart, out failure) &&
                !TryResolveRespawnPosition(previousPosition, out position))
            {
                // A reset link may have occupied Jay's previous position as well.
                // Restore those links before abandoning a completely blocked return.
                foreach (var entry in resetLinks) entry.Key.RestoreResetState(entry.Value);
                if (TryResolveRespawnPosition(previousPosition, out position)) session.side.Teleport(position);
                session.Notify(); session.Tell(failure); return;
            }
            TeleportCheckpointReturn(position, usedStageStart);
            session.Notify(); session.Tell("Current unfinished puzzle reset. Growth, completed puzzles and delivery are preserved.");
        }
    }
}
