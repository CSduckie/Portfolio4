using UnityEngine;

namespace MirrorOfLife
{
    // Keeps the inventory pickup separate from 2D placement, while sharing the
    // first level's collision-safe mirror ejection and room rigidbody motion.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LabInteractable))]
    public sealed class StudentWeightRoomPickup : MonoBehaviour
    {
        public LabInteractable Pickup { get; private set; }
        public CarryableBlock Motion { get; private set; }
        private GameSession session;
        private bool hasEjected;

        private void Awake()
        {
            Pickup = GetComponent<LabInteractable>();
            session = Pickup.session;
            // Initialize before LabInteractable.Start hides an owned pickup:
            // CarryableBlock caches its original renderer/collider visibility.
            Pickup.homePosition = transform.position;
            Motion = GetComponent<CarryableBlock>();
            if (Motion == null) Motion = gameObject.AddComponent<CarryableBlock>();
            FreezeBody();
            if (session != null) session.Changed += SyncInventory;
        }

        private void FreezeBody()
        {
            var body = Motion.Body;
            if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            body.interpolation = RigidbodyInterpolation.None;
            body.useGravity = false; body.isKinematic = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        private void SyncInventory()
        {
            if (session == null || session.State == null || session.State.Item(Pickup.itemId) == ItemStatus.Available) return;
            hasEjected = false;
            var surface = session.projection != null ? session.projection.mirrorSurface : null;
            if (surface != null) Motion.StoreInMirror(surface);
            else FreezeBody();
            Pickup.Refresh();
        }

        public bool TryEject(Vector3 sidePosition)
        {
            if (session == null || session.State == null || session.State.Mode != WorldMode.Room ||
                session.IsTransitioning || !gameObject.activeInHierarchy || !session.State.CanUse(Pickup.itemId)) return false;
            var surface = session.projection != null ? session.projection.mirrorSurface : null;
            if (surface == null) return false;
            var camera = session.mirrorCamera != null ? session.mirrorCamera : session.sideCamera;
            Vector3 local = Vector3.zero;
            if (camera != null)
            {
                Vector3 viewport = camera.WorldToViewportPoint(sidePosition);
                Rect crop = MirrorTransition.FitView(Mathf.Abs(surface.lossyScale.x / surface.lossyScale.y), camera.aspect);
                local.x = Mathf.Clamp01((viewport.x - crop.x) / crop.width) - .5f;
                local.y = Mathf.Clamp01((viewport.y - crop.y) / crop.height) - .5f;
            }
            if (!session.State.ReturnToWorld(Pickup.itemId)) return false;
            FreezeBody();
            transform.SetPositionAndRotation(surface.TransformPoint(local), Motion.HomeRotation);
            Motion.StoreInMirror(surface);
            Motion.EjectFromMirror();
            if (!Motion.CanOccupyCurrentPose())
            {
                // The first level's last-resort home position may now be occupied.
                // Keep ownership instead of creating an overlapping or lost pickup.
                session.State.Acquire(Pickup.itemId); SyncInventory(); return false;
            }
            hasEjected = true;
            return true;
        }

        private void Update()
        {
            // A finite inventory item must remain recoverable if it leaves the room floor.
            if (hasEjected && session != null && session.State != null &&
                session.State.Item(Pickup.itemId) == ItemStatus.Available &&
                transform.position.y < session.tuning.outOfBoundsY)
            {
                Motion.ResetHome();
                if (!Motion.CanOccupyCurrentPose())
                {
                    session.State.Acquire(Pickup.itemId);
                    SyncInventory(); session.Notify();
                }
            }
        }

        private void OnDestroy() { if (session != null) session.Changed -= SyncInventory; }
    }
}
