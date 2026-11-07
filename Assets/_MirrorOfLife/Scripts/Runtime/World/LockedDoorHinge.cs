using UnityEngine;

namespace MirrorOfLife
{
    // Opt-in visual motion. The original, stationary gate remains the only physical collider.
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class LockedDoorHinge : MonoBehaviour
    {
        public LockedDoor door;
        public Transform pivot;
        public MeshFilter leaf;
        public float openDegrees = -90f;
        [Min(.05f)] public float openDuration = .55f, closeDuration = .55f;
        [Min(.001f)] public float safetyPadding = .02f;
        public float OpenFraction { get { return fraction; } }
        public bool IsFullyOpen { get { return initialized && fraction >= 1f; } }
        public bool IsMoving { get { return initialized && door != null &&
            fraction != (door.IsOpen ? 1f : 0f); } }
        public bool IsSafetyBlocked { get; private set; }
        public Bounds SweptWorldBounds { get { EnsureInitialized(); return SweepBounds(0f, 1f); } }
        private bool initialized;
        private float fraction;
        private Quaternion closedRotation;
        private Matrix4x4 leafToPivot;
        private Bounds leafBounds;

        public bool ValidateConfiguration(out string reason)
        {
            reason = null;
            if (door == null || door.hingeMotion != this || door.solidCollider == null ||
                !(door.solidCollider is BoxCollider) || door.gameObject.scene != gameObject.scene)
                reason = "Missing matching door and stationary BoxCollider.";
            else if (pivot == null || leaf == null || leaf.sharedMesh == null ||
                pivot.gameObject.scene != gameObject.scene || !leaf.transform.IsChildOf(pivot) ||
                door.solidCollider.transform.IsChildOf(pivot) ||
                pivot.GetComponentsInChildren<Collider>(true).Length != 0)
                reason = "The independent hinge must own a visual leaf and no physical colliders.";
            else if ((pivot.lossyScale - Vector3.one).sqrMagnitude > .00001f ||
                Vector3.Dot(pivot.up.normalized, Vector3.up) < .999f ||
                Mathf.Abs(openDegrees) < 1f || Mathf.Abs(openDegrees) > 180f ||
                float.IsNaN(openDegrees) || float.IsInfinity(openDegrees))
                reason = "The hinge must stay upright, use world unit scale, and have a finite opening angle.";
            else if (leaf.sharedMesh.bounds.size.sqrMagnitude < .00001f)
                reason = "The door leaf has no measurable geometry.";
            return reason == null;
        }
        private bool EnsureInitialized()
        {
            if (initialized) return true;
            string reason;
            if (!ValidateConfiguration(out reason)) return false;
            closedRotation = pivot.localRotation;
            leafToPivot = pivot.worldToLocalMatrix * leaf.transform.localToWorldMatrix;
            leafBounds = leaf.sharedMesh.bounds;
            fraction = door.startOpen ? 1f : 0f;
            initialized = true; ApplyPose(); return true;
        }
        internal void RefreshRequest()
        {
            if (!EnsureInitialized())
            {
                // A broken opt-in binding fails closed rather than bypassing its visible animation.
                if (door != null && door.solidCollider != null) door.solidCollider.enabled = true;
                return;
            }
            // Repeated plate commands never reset the hinge pose or its progress.
            foreach (var renderer in door.closedVisuals) if (renderer != null) renderer.enabled = true;
            UpdateGate();
        }
        internal bool CanClose(GameSession user)
        {
            return EnsureInitialized() && door.ClosedVolumeClear(user) &&
                door.OccupancyClear(SweepBounds(fraction, 0f), user);
        }
        private void LateUpdate()
        {
            if (door == null || door.hingeMotion != this || !door.isActiveAndEnabled || !EnsureInitialized()) return;
            var session = door.session;
            if (session == null || session.State == null || !session.SideRunning) return;
            Physics.SyncTransforms();
            IsSafetyBlocked = false;
            if (!door.IsOpen && fraction > .00001f && !CanClose(session))
            {
                // A new occupant can arrive after the close request. Undo the request, not the pose.
                // The plate will keep retrying closure only when the whole remaining sweep is clear.
                IsSafetyBlocked = true; door.solidCollider.enabled = false; door.CancelUnsafeClose(this);
            }
            float target = door.IsOpen ? 1f : 0f;
            // MoveTowards must reach the exact endpoint required by IsFullyOpen.
            // A tolerance here can strand a .55 s animation at 0.9999995 with its gate still solid.
            if (fraction != target)
            {
                if (!door.OccupancyClear(SweepBounds(fraction, target), session)) IsSafetyBlocked = true;
                else
                {
                    float duration = Mathf.Max(.05f, door.IsOpen ? openDuration : closeDuration);
                    fraction = Mathf.MoveTowards(fraction, target, Mathf.Max(0f, Time.deltaTime) / duration);
                    ApplyPose();
                }
            }
            UpdateGate();
        }
        private void ApplyPose()
        {
            if (pivot != null) pivot.localRotation = closedRotation * Quaternion.AngleAxis(openDegrees * fraction, Vector3.up);
        }
        private void UpdateGate()
        {
            if (door == null || door.solidCollider == null) return;
            // A locked, fully closed door remains a barrier even when the player touches it.
            // During opening keep an existing barrier until the visible leaf is fully clear.
            // Only an aborted unsafe close explicitly releases it before then.
            if (!door.IsOpen && fraction <= .00001f) door.solidCollider.enabled = true;
            else if (door.IsOpen && IsFullyOpen) door.solidCollider.enabled = false;
            else if (!door.IsOpen && !door.solidCollider.enabled && CanClose(door.session))
                door.solidCollider.enabled = true;
        }
        private Bounds SweepBounds(float from, float to)
        {
            if (!initialized || pivot == null) return new Bounds(transform.position, Vector3.zero);
            Matrix4x4 parent = pivot.parent != null ? pivot.parent.localToWorldMatrix : Matrix4x4.identity;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(openDegrees * (to - from)) / 3f));
            var result = new Bounds(); bool first = true;
            for (int step = 0; step <= steps; step++)
            {
                float pose = Mathf.Lerp(from, to, (float)step / steps);
                Quaternion rotation = closedRotation * Quaternion.AngleAxis(openDegrees * pose, Vector3.up);
                Matrix4x4 matrix = parent * Matrix4x4.TRS(pivot.localPosition, rotation, pivot.localScale) * leafToPivot;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = matrix.MultiplyPoint3x4(leafBounds.center + Vector3.Scale(leafBounds.extents,
                        new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1)));
                    if (first) { result = new Bounds(point, Vector3.zero); first = false; }
                    else result.Encapsulate(point);
                }
            }
            // Covers the small arc between the <=3 degree samples as well as contact precision.
            result.Expand(2f * Mathf.Max(.002f, safetyPadding)); return result;
        }
    }
}
