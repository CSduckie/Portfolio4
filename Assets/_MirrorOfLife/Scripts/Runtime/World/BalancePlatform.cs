using System.Collections.Generic;
using UnityEngine;

namespace MirrorOfLife
{
    public interface IWeightSupport
    {
        bool IsSettled { get; }
        Collider SupportCollider { get; }
    }

    /// <summary>Counter-moving pans loaded by grounded players and supported student weights.</summary>
    [DefaultExecutionOrder(-20)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/World/Balance Platform")]
    public sealed class BalancePlatform : MonoBehaviour
    {
        public GameSession session;
        public Transform leftPan, rightPan;
        public Collider leftSurface, rightSurface;
        [Tooltip("Optional line connecting the pan centers. Its local/world-space setting is preserved.")]
        public LineRenderer jointLine;
        [Tooltip("Optional explicit weights. Empty: discover active weights in this scene.")]
        public StudentWeight[] weights = new StudentWeight[0];
        public bool includePlayer = true;
        [Min(0f)] public float playerMass = 1f;
        [Tooltip("Scale the target travel by the load difference; otherwise any unequal load uses full travel.")]
        public bool proportionalTravel;
        [Min(.001f)] public float massForMaximumTravel = 2f;
        [Min(0)] public float maximumTravel = 1.2f;
        [Min(.01f)] public float travelSpeed = .8f;
        [Min(0)] public float massTolerance = .01f;
        [Min(.01f)] public float supportTolerance = .16f;
        public float LeftMass { get; private set; }
        public float RightMass { get; private set; }
        public float Offset { get; private set; }
        private bool hasRestPose;
        private Vector3 leftRest, rightRest;
        private readonly HashSet<StudentWeight> candidates = new HashSet<StudentWeight>();
        private readonly Dictionary<StudentWeight, Vector2> resolvedLoads = new Dictionary<StudentWeight, Vector2>();
        private readonly HashSet<StudentWeight> resolvingLoads = new HashSet<StudentWeight>();

        private void Awake() { ResolveReferences(); }
        private void Update() { Tick(Time.deltaTime); }

        private void ResolveReferences()
        {
            if (session == null)
                session = System.Array.Find(FindObjectsByType<GameSession>(FindObjectsSortMode.None),
                    candidate => candidate.gameObject.scene == gameObject.scene);
            if (leftSurface == null && leftPan != null) leftSurface = leftPan.GetComponentInChildren<Collider>();
            if (rightSurface == null && rightPan != null) rightSurface = rightPan.GetComponentInChildren<Collider>();
        }

        private bool CaptureRestPose()
        {
            if (hasRestPose) return true;
            ResolveReferences();
            if (leftPan == null || rightPan == null || leftPan == rightPan || leftSurface == null || rightSurface == null) return false;
            leftRest = transform.InverseTransformPoint(leftPan.position);
            rightRest = transform.InverseTransformPoint(rightPan.position);
            hasRestPose = true;
            UpdateLine();
            return true;
        }

        public void Tick(float dt)
        {
            if (!CaptureRestPose() || session == null || session.State == null ||
                session.State.Mode != WorldMode.Side || !session.SideRunning || dt <= 0 ||
                float.IsNaN(dt) || float.IsInfinity(dt)) return;
            Physics.SyncTransforms();
            LeftMass = RightMass = 0;
            candidates.Clear(); resolvedLoads.Clear(); resolvingLoads.Clear();
            var configured = weights != null && weights.Length > 0 ? weights
                : FindObjectsByType<StudentWeight>(FindObjectsSortMode.None);
            foreach (var weight in configured)
                if (weight != null && weight.gameObject.scene == gameObject.scene && weight.ContributesWeight)
                    candidates.Add(weight);
            foreach (var weight in candidates)
            {
                Vector2 shares = WeightShares(weight);
                LeftMass += shares.x * weight.EffectiveMass;
                RightMass += shares.y * weight.EffectiveMass;
            }
            if (includePlayer && playerMass > 0 && !float.IsNaN(playerMass) && !float.IsInfinity(playerMass) &&
                session.side != null && session.side.Grounded && session.side.VerticalSpeed <= 0 &&
                HasPlayerContact(session.side.SupportCollider))
            {
                Vector2 shares = ColliderShares(session.side.SupportCollider);
                LeftMass += shares.x * playerMass;
                RightMass += shares.y * playerMass;
            }
            float difference = LeftMass - RightMass;
            float amount = proportionalTravel ? Mathf.Clamp01(Mathf.Abs(difference) / Mathf.Max(.001f, massForMaximumTravel)) : 1f;
            float target = Mathf.Abs(difference) <= massTolerance ? 0 : Mathf.Sign(difference) * Mathf.Max(0, maximumTravel) * amount;
            float next = Mathf.MoveTowards(Offset, target, Mathf.Max(.01f, travelSpeed) * dt);
            next = Offset + LimitPlayerLift(next - Offset);
            if (!Mathf.Approximately(next, Offset))
            {
                Offset = next;
                leftPan.position = transform.TransformPoint(leftRest) - Vector3.up * Offset;
                rightPan.position = transform.TransformPoint(rightRest) + Vector3.up * Offset;
                Physics.SyncTransforms();
            }
            UpdateLine();
        }

        private static bool Solid(Collider collider)
        {
            return collider != null && collider.enabled && !collider.isTrigger && collider.gameObject.activeInHierarchy;
        }

        private bool PanSupport(Collider collider, Transform pan, Collider surface)
        {
            return collider == surface || (pan != null && collider.transform.IsChildOf(pan) &&
                collider.GetComponentInParent<StudentWeight>() == null);
        }

        private Vector2 ColliderShares(Collider collider)
        {
            if (!Solid(collider)) return Vector2.zero;
            bool left = PanSupport(collider, leftPan, leftSurface);
            bool right = PanSupport(collider, rightPan, rightSurface);
            if (left || right) return left && right ? new Vector2(.5f, .5f) : left ? Vector2.right : Vector2.up;
            var weight = collider.GetComponentInParent<StudentWeight>();
            if (weight == null || !candidates.Contains(weight)) return Vector2.zero;
            foreach (var own in weight.WeightColliders)
                if (own == collider) return WeightShares(weight);
            return Vector2.zero;
        }

        private Vector2 WeightShares(StudentWeight weight)
        {
            Vector2 cached;
            if (resolvedLoads.TryGetValue(weight, out cached)) return cached;
            if (!candidates.Contains(weight) || !weight.ContributesWeight || !resolvingLoads.Add(weight)) return Vector2.zero;
            Vector2 shares = Vector2.zero;
            // Independently simulated weights report their actual landing collider.
            // An airborne/held weight cannot transmit a player's load to a nearby pan.
            var support = weight.GetComponent<IWeightSupport>();
            var projected = weight.GetComponent<ProjectedBlockGravity>();
            bool settled = projected == null || (projected.IsSettled && !projected.IsExpired);
            if (weight.body != null && !weight.body.isKinematic && Mathf.Abs(weight.body.linearVelocity.y) > .1f) settled = false;
            if (support != null)
            {
                if (settled && support.IsSettled) shares = ColliderShares(support.SupportCollider);
            }
            else if (settled)
            {
                bool left = IsSupportedBy(weight, leftSurface), right = IsSupportedBy(weight, rightSurface);
                if (left) shares += Vector2.right;
                if (right) shares += Vector2.up;
                // Static metadata and existing projected weights can also form a stack.
                // Descend only through real bottom/top contact, never a side overlap.
                foreach (var below in candidates)
                {
                    if (below == weight) continue;
                    foreach (var collider in below.WeightColliders)
                        if (IsSupportedBy(weight, collider)) { shares += WeightShares(below); break; }
                }
                float total = shares.x + shares.y;
                if (total > 1f) shares /= total;
            }
            resolvingLoads.Remove(weight);
            resolvedLoads[weight] = shares;
            return shares;
        }

        private bool HasPlayerContact(Collider support)
        {
            if (!Solid(support)) return false;
            var actor = session.side.GetComponent<CharacterController>();
            if (actor == null || !actor.enabled || !actor.gameObject.activeInHierarchy) return false;
            Vector3 feet = session.side.transform.position;
            float offset = actor.bounds.extents.x * .6f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 origin = feet + Vector3.right * ((i - 1) * offset) + Vector3.up * .12f;
                RaycastHit hit;
                if (support.Raycast(new Ray(origin, Vector3.down), out hit, .24f) &&
                    hit.normal.y > .2f && hit.point.y <= feet.y + .035f) return true;
            }
            return false;
        }

        private bool IsSupportedBy(StudentWeight weight, Collider surface)
        {
            if (!Solid(surface)) return false;
            Bounds pan = surface.bounds;
            // Clearance is for the gravity solver's millimetre gap, not hovering.
            float tolerance = Mathf.Min(.03f, Mathf.Max(.001f, supportTolerance));
            foreach (var collider in weight.WeightColliders)
            {
                if (!Solid(collider) || collider == surface) continue;
                Bounds item = collider.bounds;
                if (Mathf.Min(item.max.x, pan.max.x) - Mathf.Max(item.min.x, pan.min.x) <= .003f ||
                    Mathf.Min(item.max.z, pan.max.z) - Mathf.Max(item.min.z, pan.min.z) <= .003f) continue;
                float gap = item.min.y - pan.max.y;
                if (gap >= -tolerance && gap <= tolerance && item.center.y > pan.max.y) return true;
            }
            return false;
        }

        // Both pans share one offset, so a blocked passenger limits both before
        // either platform moves. This covers direct riders and supported weight chains.
        // This is not a general collision solver for unoccupied stacks or moving geometry.
        private float LimitPlayerLift(float change)
        {
            var side = session.side;
            if (Mathf.Abs(change) < .000001f || side == null || !side.Grounded ||
                side.VerticalSpeed > 0 || !HasPlayerContact(side.SupportCollider)) return change;
            Vector2 shares = ColliderShares(side.SupportCollider);
            if (shares.x <= 0 && shares.y <= 0) return change;
            // A single rider bridging both counter-moving pans has no unambiguous carrier.
            if (shares.x > 0 && shares.y > 0) return 0;
            float lift = shares.x > 0 ? -change : change;
            if (lift <= 0) return change;
            var actor = side.GetComponent<CharacterController>();
            Bounds bounds = actor.bounds;
            Vector3 scale = actor.transform.lossyScale;
            float radius = Mathf.Min(bounds.extents.y, actor.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            float half = Mathf.Max(0, bounds.extents.y - radius);
            float clearance = Mathf.Max(0f, actor.skinWidth) * Mathf.Max(Mathf.Abs(scale.y), Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z))) + .006f;
            float allowed = lift;
            int mask = Physics.DefaultRaycastLayers | side.groundMask.value;
            foreach (var hit in Physics.CapsuleCastAll(bounds.center + Vector3.up * half,
                bounds.center - Vector3.up * half, radius, Vector3.up, lift + clearance,
                mask, QueryTriggerInteraction.Ignore))
            {
                Collider other = hit.collider;
                if (other == null || other == actor || other.transform.IsChildOf(side.transform) ||
                    hit.normal.y >= -.05f) continue;
                // Parts already carried by the same pan do not approach the rider.
                if ((shares.x > 0 && PanSupport(other, leftPan, leftSurface)) ||
                    (shares.y > 0 && PanSupport(other, rightPan, rightSurface))) continue;
                var weight = other.GetComponentInParent<StudentWeight>();
                Vector2 weightShares;
                if (weight != null && resolvedLoads.TryGetValue(weight, out weightShares) &&
                    ((shares.x > 0 && weightShares.x > 0) || (shares.y > 0 && weightShares.y > 0))) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0, hit.distance - clearance));
            }
            return Mathf.Sign(change) * allowed;
        }

        private void UpdateLine()
        {
            if (jointLine == null || leftPan == null || rightPan == null) return;
            jointLine.positionCount = 2;
            Vector3 a = leftPan.position, b = rightPan.position;
            jointLine.SetPosition(0, jointLine.useWorldSpace ? a : jointLine.transform.InverseTransformPoint(a));
            jointLine.SetPosition(1, jointLine.useWorldSpace ? b : jointLine.transform.InverseTransformPoint(b));
        }
    }
}

