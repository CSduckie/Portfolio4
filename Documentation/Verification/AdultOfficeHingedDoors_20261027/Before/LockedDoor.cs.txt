using UnityEngine;
namespace MirrorOfLife
{
    public sealed class LockedDoor : MonoBehaviour
    {
        public GameSession session;
        public Collider solidCollider;
        [Tooltip("Door leaf renderers hidden on opening. Keep frame renderers out of this list.")]
        public Renderer[] closedVisuals;
        public bool startOpen;
        public bool IsOpen { get; private set; }
        private void Awake() { EnsureReferences(); SetInitialState(); }
        private void EnsureReferences()
        {
            if (solidCollider == null) solidCollider = GetComponent<Collider>();
            if (closedVisuals == null || closedVisuals.Length == 0) closedVisuals = GetComponentsInChildren<Renderer>(true);
        }
        private void SetInitialState() { IsOpen = startOpen; ApplyVisuals(); }
        private void ApplyVisuals()
        {
            EnsureReferences();
            if (solidCollider != null) solidCollider.enabled = !IsOpen;
            foreach (Renderer visual in closedVisuals) if (visual != null) visual.enabled = !IsOpen;
        }
        private Bounds ClosedBounds()
        {
            BoxCollider box = solidCollider as BoxCollider;
            if (box != null)
            {
                Vector3 extents = box.size * 0.5f;
                Bounds bounds = new Bounds(box.transform.TransformPoint(box.center), Vector3.zero);
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                            bounds.Encapsulate(box.transform.TransformPoint(box.center + Vector3.Scale(extents, new Vector3(x, y, z))));
                return bounds;
            }
            if (solidCollider != null && solidCollider.enabled) return solidCollider.bounds;
            Bounds fallback = new Bounds(transform.position, Vector3.zero);
            foreach (Renderer visual in closedVisuals) if (visual != null) fallback.Encapsulate(visual.bounds);
            return fallback;
        }
        public bool CanSetOpen(bool value, GameSession user = null)
        {
            EnsureReferences();
            if (value || !IsOpen) return true;
            if (user == null) user = session;
            if (user == null) user = UnityEngine.Object.FindFirstObjectByType<GameSession>();
            if (user == null) return true;
            Bounds closed = ClosedBounds();
            closed.Expand(0.04f);
            var suitcase = user.adultSuitcase != null ? user.adultSuitcase.inventorySuitcase : null;
            if (suitcase != null && suitcase.gameObject.activeInHierarchy && !suitcase.IsHeld &&
                suitcase.solid != null && suitcase.solid.enabled && !suitcase.solid.isTrigger &&
                closed.Intersects(suitcase.solid.bounds)) return false;
            var blocks = user.adultMouse != null ? user.adultMouse.targets : null;
            if (blocks != null)
                foreach (var block in blocks)
                {
                    if (block == null || block.gameObject.scene != gameObject.scene ||
                        (block.session != null && block.session != user) || !block.gameObject.activeInHierarchy ||
                        block.solid == null || !block.solid.enabled || block.solid.isTrigger) continue;
                    // Dragging moves only an outline. Its real source still occupies
                    // the doorway until a valid release moves the solid clear.
                    if (closed.Intersects(block.solid.bounds)) return false;
                }
            if (user.projection != null && user.State != null)
                foreach (var platform in user.projection.GetPlatforms(user.State.Age))
                {
                    if (platform == null || platform.gameObject.scene != gameObject.scene ||
                        !platform.gameObject.activeInHierarchy || !platform.HasSnapshot ||
                        platform.solid == null || !platform.solid.enabled || platform.solid.isTrigger) continue;
                    // Only confirmed book shadows occupy the doorway; placement previews do not.
                    if (closed.Intersects(platform.solid.bounds)) return false;
                }
            if (user.side == null) return true;
            CharacterController actor = user.side.GetComponent<CharacterController>();
            if (actor == null || !actor.enabled) return true;
            // A conservative bounds test keeps closing leaves from trapping the player.
            return !closed.Intersects(actor.bounds);
        }
        public bool TrySetOpen(bool value, GameSession user = null)
        {
            if (!CanSetOpen(value, user)) return false;
            IsOpen = value; ApplyVisuals(); return true;
        }
    }
}
