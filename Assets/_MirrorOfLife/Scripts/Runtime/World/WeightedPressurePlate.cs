using System.Collections.Generic;
using UnityEngine;

namespace MirrorOfLife
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WeightedPressurePlate : MonoBehaviour
    {
        public GameSession session;
        [Tooltip("A shallow trigger just above the plate's supporting surface.")]
        public BoxCollider sensor;
        [Tooltip("Optional: accept only this weight. Empty accepts any StudentWeight.")]
        public StudentWeight weight;
        public LockedDoor[] doors = new LockedDoor[0];
        [Min(.001f)] public float requiredMass = 1f;
        [Tooltip("Keep linked doors open after the first successful press. Explicit TryReset clears this state.")]
        public bool latch = true;
        public bool allowPlayer;
        [Min(.001f)] public float playerMass = 1f;
        public Renderer[] indicators = new Renderer[0];
        public Color releasedColor = new Color(1f, .25f, .28f);
        public Color pressedColor = new Color(.24f, .9f, .4f);

        public bool IsPressed { get; private set; }
        public bool IsLatched { get; private set; }
        public float DetectedMass { get; private set; }
        private readonly HashSet<StudentWeight> countedWeights = new HashSet<StudentWeight>();
        private readonly Collider[] overlaps = new Collider[32];
        private MaterialPropertyBlock visualProperties;

        private void Awake() { EnsureReferences(); ApplyVisual(); }
        private void Reset() { EnsureReferences(); }
        private void OnValidate()
        {
            if (sensor == null) sensor = GetComponent<BoxCollider>();
            if (sensor != null) sensor.isTrigger = true;
            requiredMass = Mathf.Max(.001f, requiredMass);
            playerMass = Mathf.Max(.001f, playerMass);
        }
        private void EnsureReferences()
        {
            if (session == null) session = FindFirstObjectByType<GameSession>();
            if (sensor == null) sensor = GetComponent<BoxCollider>();
            if (sensor != null) sensor.isTrigger = true;
            if (indicators == null || indicators.Length == 0)
                indicators = GetComponentsInChildren<Renderer>(true);
        }
        private void LateUpdate() { Evaluate(); }

        public void Evaluate()
        {
            EnsureReferences();
            if (!isActiveAndEnabled || session == null || session.State == null || !session.SideRunning) return;
            bool wasPressed = IsPressed, wasLatched = IsLatched;
            DetectedMass = MeasureMass();
            IsPressed = DetectedMass >= Mathf.Max(.001f, requiredMass);
            if (!latch) IsLatched = false;
            bool shouldOpen = IsPressed || IsLatched;
            bool doorsChanged = false;
            // A permanent plate may share a door with another permanent switch.
            // An unpressed plate must never undo an opening performed by that switch.
            if ((!latch || shouldOpen) && ApplyDoors(shouldOpen, out doorsChanged) && IsPressed && latch) IsLatched = true;
            if (wasPressed != IsPressed || wasLatched != IsLatched || doorsChanged)
            {
                ApplyVisual();
                session.Notify();
            }
        }

        private float MeasureMass()
        {
            if (sensor == null || !sensor.enabled || !sensor.gameObject.activeInHierarchy) return 0;
            Vector3 scale = sensor.transform.lossyScale;
            Vector3 half = Vector3.Scale(sensor.size * .5f,
                new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            Vector3 center = sensor.transform.TransformPoint(sensor.center);
            Physics.SyncTransforms();
            int count = Physics.OverlapBoxNonAlloc(center, half, overlaps, sensor.transform.rotation,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            Collider[] found = overlaps;
            // A crowded sensor must not silently lose the specified weight to a full buffer.
            if (count == overlaps.Length)
            {
                found = Physics.OverlapBox(center, half, sensor.transform.rotation,
                    Physics.AllLayers, QueryTriggerInteraction.Ignore);
                count = found.Length;
            }
            countedWeights.Clear();
            float total = 0;
            bool countedPlayer = false;
            var player = allowPlayer && session.side != null
                ? session.side.GetComponent<CharacterController>() : null;
            for (int i = 0; i < count; i++)
            {
                Collider contact = found[i];
                if (contact == null || !RestsOnSensor(contact.bounds, center, half.y)) continue;
                if (player != null && contact == player && session.side.Grounded && !countedPlayer)
                {
                    total += Mathf.Max(0, playerMass);
                    countedPlayer = true;
                }
                var candidate = contact.GetComponentInParent<StudentWeight>();
                if (candidate == null || (weight != null && candidate != weight) ||
                    !candidate.ContributesWeight || countedWeights.Contains(candidate)) continue;
                bool isWeightCollider = false;
                foreach (var ownCollider in candidate.WeightColliders)
                    if (ownCollider == contact) { isWeightCollider = true; break; }
                if (!isWeightCollider) continue;
                countedWeights.Add(candidate);
                total += Mathf.Max(0, candidate.EffectiveMass);
            }
            return total;
        }

        private bool RestsOnSensor(Bounds bounds, Vector3 center, float halfHeight)
        {
            Vector3 up = sensor.transform.up.normalized;
            float middle = Vector3.Dot(bounds.center - center, up);
            float extent = Vector3.Dot(bounds.extents,
                new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
            float bottom = middle - extent;
            // Brushing the side of the shallow sensor must not count as resting on it.
            return middle >= 0 && bottom >= -halfHeight - .02f && bottom <= halfHeight + .02f;
        }

        private bool ApplyDoors(bool open, out bool changed)
        {
            changed = false;
            if (doors == null || doors.Length == 0) return false;
            foreach (var door in doors)
                if (door == null || !door.CanSetOpen(open, session)) return false;
            foreach (var door in doors)
            {
                if (door.IsOpen == open) continue;
                door.TrySetOpen(open, session);
                changed = true;
            }
            return true;
        }

        // Intended for an explicit puzzle retry. Ordinary deaths/resets do not call this.
        public bool TryReset()
        {
            EnsureReferences();
            bool changed;
            if (!ApplyDoors(false, out changed)) return false;
            IsPressed = false;
            IsLatched = false;
            DetectedMass = 0;
            ApplyVisual();
            if (session != null) session.Notify();
            return true;
        }

        private void ApplyVisual()
        {
            if (indicators == null) return;
            if (visualProperties == null) visualProperties = new MaterialPropertyBlock();
            Color color = IsPressed || IsLatched ? pressedColor : releasedColor;
            foreach (var indicator in indicators)
            {
                if (indicator == null) continue;
                indicator.GetPropertyBlock(visualProperties);
                visualProperties.SetColor("_BaseColor", color);
                visualProperties.SetColor("_Color", color);
                indicator.SetPropertyBlock(visualProperties);
            }
        }
    }
}
