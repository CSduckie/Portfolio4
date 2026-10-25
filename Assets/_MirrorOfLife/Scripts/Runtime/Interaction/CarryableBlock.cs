using UnityEngine;
namespace MirrorOfLife
{
    public enum CarryableBlockState { Dynamic, Held, Placing, Suspended }

    // A confirmed placement belongs to room space, never to the moving viewpoint.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(LabInteractable))]
    public sealed class CarryableBlock : MonoBehaviour
    {
        [Tooltip("Unique stable identifier used to bind this block to its projection.")]
        public string blockId = "block";
        [Tooltip("Checkpoint puzzle that restores this unfinished block on R.")]
        public string puzzleId = "bridge_0";

        [Header("Mirror ejection")]
        [Min(0f)] public float ejectOutwardSpeed=2.2f;
        [Min(0f)] public float ejectUpwardSpeed=1.4f;
        [Min(0f)] public float ejectSpinSpeed=2.5f;
        [Min(.01f)] public float ejectClearance=.08f;
        public bool IsStoredInMirror { get; private set; }
        public CarryableBlockState State { get; private set; }
        public bool IsSuspended { get { return State == CarryableBlockState.Suspended; } }
        public bool IsEntryFrozen { get { return entryFrozen; } }
        public Rigidbody Body { get { EnsureComponents(); return body; } }
        public Vector3 HomePosition { get; private set; }
        public Quaternion HomeRotation { get; private set; }
        public Transform RoomParent { get { EnsureComponents(); return roomParent; } }
        private Rigidbody body;
        private Collider[] colliders;
        private bool[] colliderDefaults;
        private LabInteractable prop;
        private Transform roomParent;
        private bool initialized;
        private bool entryFrozen;
        private Vector3 entryPosition;
        private Quaternion entryRotation;
        private Renderer[] renderers;
        private bool[] rendererDefaults;
        private Transform storedMirror;

        private void Awake()
        {
            EnsureComponents();
            State = CarryableBlockState.Dynamic;
            SetBodyFrozen(false);
            SetColliders(true);
        }
        private void EnsureComponents()
        {
            if (initialized) return;
            initialized = true;
            body = GetComponent<Rigidbody>();
            prop = GetComponent<LabInteractable>();
            colliders = GetComponentsInChildren<Collider>(true);
            renderers=GetComponentsInChildren<Renderer>(true);
            rendererDefaults=new bool[renderers.Length];
            for(int i=0;i<renderers.Length;i++) rendererDefaults[i]=renderers[i].enabled;
            colliderDefaults = new bool[colliders.Length];
            for (int i = 0; i < colliders.Length; i++) colliderDefaults[i] = colliders[i].enabled;
            roomParent = transform.parent;
            HomePosition = prop != null ? prop.homePosition : transform.position;
            HomeRotation = transform.rotation;
            if (body != null)
            {
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.maxDepenetrationVelocity = 3f;
            }
        }
        private void SetBodyFrozen(bool frozen)
        {
            EnsureComponents();
            if (body == null) return;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            // Interpolation must not overwrite a held camera-child pose or a frame-driven placement.
            body.interpolation = frozen ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            body.useGravity = !frozen;
            body.isKinematic = frozen;
            body.collisionDetectionMode = frozen ? CollisionDetectionMode.ContinuousSpeculative : CollisionDetectionMode.ContinuousDynamic;
            if (!frozen) body.WakeUp();
        }
        private void SetColliders(bool active)
        {
            EnsureComponents();
            for (int i = 0; i < colliders.Length; i++)
                if (colliders[i] != null) colliders[i].enabled = active && colliderDefaults[i];
        }

        private void SetRoomVisible(bool visible)
        {
            EnsureComponents();
            for(int i=0;i<renderers.Length;i++)
                if(renderers[i]!=null) renderers[i].enabled=visible && rendererDefaults[i];
        }
        private void RestoreFromMirror()
        {
            IsStoredInMirror=false; storedMirror=null;
            SetRoomVisible(true);
        }
        public void StoreInMirror(Transform surface)
        {
            Suspend();
            storedMirror=surface; IsStoredInMirror=true;
            // Keep the source transform and mesh for orthographic projection, but remove its room presence.
            SetRoomVisible(false); SetColliders(false);
            Physics.SyncTransforms();
        }
        public void EjectFromMirror()
        {
            EnsureComponents();
            Transform surface=storedMirror;
            if(!IsStoredInMirror || surface==null) { ReleaseToGravity(); return; }
            Vector3 local=surface.InverseTransformPoint(transform.position);
            Vector3 outward=-surface.forward;
            float radius=0f;
            foreach(var filter in GetComponentsInChildren<MeshFilter>(true))
                if(filter.sharedMesh!=null)
                    foreach(var vertex in filter.sharedMesh.vertices)
                        radius=Mathf.Max(radius,Vector3.Distance(transform.position,filter.transform.TransformPoint(vertex)));
            radius=Mathf.Max(.05f,radius);
            float marginX=Mathf.Min(.49f,radius/Mathf.Max(.01f,Mathf.Abs(surface.lossyScale.x)));
            float marginY=Mathf.Min(.49f,radius/Mathf.Max(.01f,Mathf.Abs(surface.lossyScale.y)));
            local.x=Mathf.Clamp(local.x,-.5f+marginX,.5f-marginX);
            local.y=Mathf.Clamp(local.y,-.5f+marginY,.5f-marginY);
            local.z=-.5f;
            Vector3 opening=surface.TransformPoint(local);
            SetBodyFrozen(true); entryFrozen=false;
            transform.SetParent(roomParent,true);
            bool clear=false;
            // Search just outside the opening, including the restored player and blocks already emitted.
            for(int lift=0;lift<4 && !clear;lift++)
                for(int step=0;step<6 && !clear;step++)
                {
                    transform.position=opening+outward*(radius+Mathf.Max(.01f,ejectClearance)+step*.2f)+Vector3.up*(lift*.2f);
                    clear=CanOccupyCurrentPose();
                }
            if(!clear) { ReturnHome(HomePosition,HomeRotation); return; }
            Vector3 releasePosition=transform.position;
            RestoreFromMirror();
            if(prop!=null) prop.IsHeld=false;
            State=CarryableBlockState.Dynamic;
            SetColliders(true); SetBodyFrozen(false);
            body.position=releasePosition; body.rotation=transform.rotation;
            body.linearVelocity=outward*Mathf.Max(0,ejectOutwardSpeed)+Vector3.up*Mathf.Max(0,ejectUpwardSpeed);
            body.angularVelocity=surface.right*Mathf.Max(0,ejectSpinSpeed);
            Physics.SyncTransforms();
        }
        public void Hold()
        {
            EnsureComponents(); entryFrozen = false;
            RestoreFromMirror();
            State = CarryableBlockState.Held;
            SetBodyFrozen(true); SetColliders(false);
        }
        public void BeginPlacement()
        {
            EnsureComponents(); entryFrozen = false;
            transform.SetParent(roomParent, true);
            RestoreFromMirror();
            State = CarryableBlockState.Placing;
            SetBodyFrozen(true); SetColliders(false);
        }
        public void Suspend()
        {
            EnsureComponents(); entryFrozen = false;
            transform.SetParent(roomParent, true);
            if (prop != null) prop.IsHeld = false;
            RestoreFromMirror();
            State = CarryableBlockState.Suspended;
            SetBodyFrozen(true); SetColliders(true);
            Physics.SyncTransforms();
        }
        public void FreezeForEntry()
        {
            EnsureComponents();
            entryPosition = transform.position; entryRotation = transform.rotation;
            entryFrozen = true;
            SetBodyFrozen(true);
        }
        public void CancelEntryFreeze()
        {
            // Cancellation leaves held and suspended blocks in their original states.
            entryFrozen = false;
        }
        public void ReleaseToGravity()
        {
            EnsureComponents();
            transform.SetParent(roomParent, true);
            if (entryFrozen) transform.SetPositionAndRotation(entryPosition, entryRotation);
            entryFrozen = false;
            if (prop != null) prop.IsHeld = false;
            RestoreFromMirror();
            State = CarryableBlockState.Dynamic;
            SetColliders(true); SetBodyFrozen(false);
            Physics.SyncTransforms();
        }
        public void ReturnHome(Vector3 position, Quaternion rotation)
        {
            EnsureComponents();
            transform.SetParent(roomParent, true);
            entryFrozen = false;
            if (prop != null) prop.IsHeld = false;
            SetBodyFrozen(true);
            transform.SetPositionAndRotation(position, rotation);
            RestoreFromMirror();
            State = CarryableBlockState.Dynamic;
            SetColliders(true); SetBodyFrozen(false);
            Physics.SyncTransforms();
        }
        public void ResetHome() { ReturnHome(HomePosition, HomeRotation); }
        public void RefreshColliderState()
        {
            // Notify/age changes must not restart gravity on a confirmed placement.
            SetRoomVisible(!IsStoredInMirror);
            SetColliders(!IsStoredInMirror && (State == CarryableBlockState.Dynamic || State == CarryableBlockState.Suspended));
        }
        public bool CanOccupyCurrentPose()
        {
            EnsureComponents();
            var originalEnabled = new bool[colliders.Length];
            for (int i = 0; i < colliders.Length; i++)
                originalEnabled[i] = colliders[i] != null && colliders[i].enabled;
            try
            {
                // ComputePenetration requires both colliders enabled. This synchronous query never
                // advances physics, and the finally block restores the non-colliding placement state.
                for (int i = 0; i < colliders.Length; i++)
                    if (colliders[i] != null && colliderDefaults[i] && !colliders[i].isTrigger)
                        colliders[i].enabled = true;
                Physics.SyncTransforms();
                Bounds bounds = new Bounds(transform.position, Vector3.zero);
                bool found = false;
                foreach (var own in colliders)
                {
                    if (own == null || !own.enabled || own.isTrigger || !own.gameObject.activeInHierarchy) continue;
                    if (!found) { bounds = own.bounds; found = true; }
                    else bounds.Encapsulate(own.bounds);
                }
                if (!found) return false;
                var neighbors = Physics.OverlapBox(bounds.center, bounds.extents + Vector3.one * 0.02f,
                    Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                foreach (var own in colliders)
                {
                    if (own == null || !own.enabled || own.isTrigger || !own.gameObject.activeInHierarchy) continue;
                    foreach (var other in neighbors)
                    {
                        if (other == null || other.transform.IsChildOf(transform)) continue;
                        Vector3 direction; float distance;
                        if (Physics.ComputePenetration(own, own.transform.position, own.transform.rotation,
                            other, other.transform.position, other.transform.rotation, out direction, out distance)
                            && distance > 0.003f) return false;
                    }
                }
                return true;
            }
            finally
            {
                for (int i = 0; i < colliders.Length; i++)
                    if (colliders[i] != null) colliders[i].enabled = originalEnabled[i];
                Physics.SyncTransforms();
            }
        }
    }
}
