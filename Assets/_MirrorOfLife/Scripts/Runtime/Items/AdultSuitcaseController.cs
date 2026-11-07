using UnityEngine;
using UnityEngine.InputSystem;

namespace MirrorOfLife
{
    [DefaultExecutionOrder(-75)]
    public sealed class AdultSuitcaseController : MonoBehaviour
    {
        public GameSession session;
        [Tooltip("The single reusable suitcase, initially inactive in the scene.")]
        public AdultWorkSuitcase inventorySuitcase;
        [Tooltip("Optional Level03-only physical packing workflow; omit for legacy scenes.")]
        public AdultSuitcasePickup roomPickup;
        public bool RequiresRoomPacking { get { return roomPickup != null && roomPickup.enablePackingWorkflow; } }
        public string pickupPuzzleId = "adult_suitcase_collected";
        public string suitcaseItemId = "suitcase", documentsItemId = "work_documents";
        [Min(.1f)] public float deployDistance = 1f;
        [Min(.001f)] public float deployClearance = .02f;
        public float maxHoldDistance = 6f, moveSpeed = 3f, gravity = 22f;
        public LayerMask collisionMask = Physics.DefaultRaycastLayers;
        public AdultWorkSuitcase Held { get; private set; }
        public bool BlocksPlayerInput { get { return Held != null || (RequiresRoomPacking && roomPickup.OwnsRoomInput) || (inventorySuitcase != null && releasedFrame == Time.frameCount); } }
        public bool IsCollected { get { return session != null && session.State != null &&
            !string.IsNullOrWhiteSpace(pickupPuzzleId) && session.State.CompletedPuzzles.Contains(pickupPuzzleId) && (!RequiresRoomPacking || roomPickup.IsPacked); } }
        public bool HasDeployed { get { return inventorySuitcase != null && inventorySuitcase.gameObject.activeInHierarchy; } }
        public bool CanDeploy { get { return Active && IsCollected && OwnedItemsReady && !HasDeployed && Held == null &&
            inventorySuitcase != null && session.SideInputActive && releasedFrame != Time.frameCount; } }
        public string Prompt { get { return Held != null
            ? "WASD / Move suitcase | LEFT CLICK / Place | V / Recall | C / Cancel. A filled case keeps its button pressed."
            : !IsCollected ? (RequiresRoomPacking ? "请在房间放下公文箱，并将工作文件装入后再使用。" : "Pick up the suitcase in the 3D room first.")
            : !OwnedItemsReady ? "Collect work documents in the room before deploying the suitcase."
            : HasDeployed ? "V / Recall suitcase to inventory | E / Lift nearby suitcase"
            : "V / Take the suitcase out of inventory"; } }
        private Vector3 originalPosition;
        private bool freshDeployment;
        private int releasedFrame = -1, facing = 1;
        private BoxCollider sourceReservation;
        internal Collider SourceReservation { get { return sourceReservation; } }
        private bool Active { get { return isActiveAndEnabled && session != null && session.State != null &&
            session.State.Age == LifeAge.Adult && session.State.Mode == WorldMode.Side &&
            session.SideRunning && !session.IsChangingScene; } }
        private bool OwnedItemsReady { get { return session != null && session.State != null &&
            !string.IsNullOrWhiteSpace(suitcaseItemId) && !string.IsNullOrWhiteSpace(documentsItemId) &&
            session.State.CanUse(suitcaseItemId) && session.State.CanUse(documentsItemId); } }
        internal bool TryCompletePackingFromRoom(AdultSuitcasePickup source)
        {
            if (!RequiresRoomPacking || source != roomPickup || !source.CanCommitPacking ||
                !isActiveAndEnabled || session == null || session.State == null || IsCollected ||
                session.State.Age != LifeAge.Adult || !session.RoomInputActive ||
                source.session != session || source.gameObject.scene != session.gameObject.scene ||
                string.IsNullOrWhiteSpace(pickupPuzzleId) || string.IsNullOrWhiteSpace(source.packedPuzzleId) ||
                string.IsNullOrWhiteSpace(suitcaseItemId) || string.IsNullOrWhiteSpace(documentsItemId) ||
                session.State.Item(suitcaseItemId) == ItemStatus.Delivered || !session.State.CanUse(documentsItemId) ||
                inventorySuitcase == null || inventorySuitcase.gameObject.scene != session.gameObject.scene || HasDeployed) return false;
            inventorySuitcase.ConfigureInventory(this);
            if (!session.State.CanUse(suitcaseItemId) && !session.State.Acquire(suitcaseItemId)) return false;
            // Documents remain owned: AdultWorkSuitcase.IsFilled uses this existing ID for its mass.
            session.State.CompletedPuzzles.Add(pickupPuzzleId);
            session.State.CompletedPuzzles.Add(source.packedPuzzleId);
            session.Notify(); return true;
        }
        public bool TryCollectFromRoom()
        {
            // An inherited item or the old immediate-collect API cannot bypass physical packing.
            if (RequiresRoomPacking) return false;
            if (!isActiveAndEnabled || session == null || session.State == null || IsCollected ||
                session.State.Age != LifeAge.Adult || session.State.Mode != WorldMode.Room ||
                session.MenuOpen || session.IsTransitioning || session.IsChangingScene ||
                string.IsNullOrWhiteSpace(pickupPuzzleId) || string.IsNullOrWhiteSpace(suitcaseItemId) ||
                !session.State.CanUse(suitcaseItemId) || inventorySuitcase == null ||
                inventorySuitcase.gameObject.scene != session.gameObject.scene || HasDeployed) return false;
            inventorySuitcase.ConfigureInventory(this);
            session.State.CompletedPuzzles.Add(pickupPuzzleId); session.Notify();
            session.Tell(OwnedItemsReady ? "Suitcase collected. Press V in the mirror world to take it out."
                : "Suitcase collected. Pack the work documents, then use V in the mirror world.");
            return true;
        }
        public bool TryDeploy()
        {
            if (!CanDeploy || inventorySuitcase.gameObject.scene != session.gameObject.scene) return false;
            var bag = inventorySuitcase; bag.ConfigureInventory(this);
            Physics.SyncTransforms();
            var actor = session.side.GetComponent<CharacterController>();
            Vector3 center = SideInteractor.InteractionOrigin(session), half = bag.HalfSize;
            float actorHalfY = actor != null ? actor.bounds.extents.y : .85f;
            float actorHalfX = actor != null ? actor.bounds.extents.x : .25f;
            float above = Mathf.Max(deployDistance, actorHalfY + half.y + deployClearance);
            float beside = actorHalfX + half.x + deployClearance;
            float low = session.side.transform.position.y + half.y + deployClearance;
            var candidates = new[] {
                center + Vector3.up * above,
                new Vector3(center.x + facing * beside, low, center.z),
                center + Vector3.right * facing * beside,
                new Vector3(center.x - facing * beside, low, center.z),
                center - Vector3.right * facing * beside
            };
            foreach (var position in candidates)
            {
                if (!Finite(position) || Vector3.Distance(center, position) > maxHoldDistance ||
                    !AdultPlacementGeometry.Clear(bag.solid, position, bag.transform.rotation, collisionMask, session) ||
                    !ClearDeploymentRoute(bag, center, position, actor)) continue;
                originalPosition = position; freshDeployment = true; Held = bag;
                bag.transform.position = position; bag.SetHeld(true); bag.gameObject.SetActive(true);
                Physics.SyncTransforms();
                if (session.sideInteractor != null) session.sideInteractor.RefreshTargets();
                session.Notify(); session.Tell("Suitcase taken out. Move it over the button and left click to place; C returns it to inventory.");
                return true;
            }
            session.Tell("There is no clear space to take out the suitcase here. Move away from walls or the low ceiling.");
            return false;
        }
        private bool ClearDeploymentRoute(AdultWorkSuitcase bag, Vector3 from, Vector3 to, CharacterController actor)
        {
            Physics.SyncTransforms();
            Vector3 half = bag.HalfSize;
            Vector3 probe = new Vector3(Mathf.Max(.001f, half.x - .002f), Mathf.Max(.001f, half.y - .002f), Mathf.Max(.001f, half.z - .002f));
            Vector3 start = AdultPlacementGeometry.Center(bag.solid, from, bag.transform.rotation);
            int mask = collisionMask.value & ~bag.solid.excludeLayers.value;
            foreach (var contact in Physics.OverlapBox(start, probe, bag.transform.rotation, mask, QueryTriggerInteraction.Ignore))
                if (!IsDeploymentSelf(contact, bag, actor)) return false;
            Vector3 delta = to - from; float length = delta.magnitude;
            if (length <= .00001f) return true;
            // The case emerges from the player. Endpoint and manipulation checks
            // use the suitcase collider's normal contact filters.
            probe = new Vector3(Mathf.Max(.001f, half.x - .015f), Mathf.Max(.001f, half.y - .015f), Mathf.Max(.001f, half.z - .015f));
            foreach (var hit in Physics.BoxCastAll(start, probe, delta / length, bag.transform.rotation,
                length, mask, QueryTriggerInteraction.Ignore))
                if (!IsDeploymentSelf(hit.collider, bag, actor) && hit.distance < length - .002f) return false;
            return true;
        }
        private static bool IsDeploymentSelf(Collider value, AdultWorkSuitcase bag, CharacterController actor)
        { return value != null && (value.transform.IsChildOf(bag.transform) ||
            (actor != null && value.transform.IsChildOf(actor.transform))); }
        public bool TryRecall()
        {
            if (!Active || !IsCollected || !HasDeployed ||
                (session.adultMouse != null && session.adultMouse.BlocksPlayerInput)) return false;
            StoreInventorySuitcase();
            session.Tell("Suitcase recalled to inventory. Its button releases; V takes the same suitcase out again.");
            return true;
        }
        private void StoreInventorySuitcase()
        {
            if (inventorySuitcase == null) return;
            if (Held == inventorySuitcase) Held = null;
            freshDeployment = false; releasedFrame = Time.frameCount;
            ClearReservation(); inventorySuitcase.StoreInInventory(); Physics.SyncTransforms();
            if (session != null && session.State != null) session.Notify();
        }
        internal bool RecoverLostSuitcase(AdultWorkSuitcase bag)
        {
            if (bag == null || bag != inventorySuitcase) return false;
            StoreInventorySuitcase(); session.Tell("The fallen suitcase returned to inventory. Use V to take it out again."); return true;
        }
        public bool CanLift(AdultWorkSuitcase bag)
        {
            if (!Active || Held != null || !session.SideInputActive || bag == null || bag.owner != this ||
                !bag.IsFilled || bag.IsHeld || bag.solid == null || !bag.solid.enabled || !bag.isActiveAndEnabled ||
                bag.solid.transform != bag.transform || bag.gameObject.scene != gameObject.scene) return false;
            if (inventorySuitcase != null && (bag != inventorySuitcase || !IsCollected || !OwnedItemsReady)) return false;
            Physics.SyncTransforms();
            Vector3 feet = session.side.transform.position;
            bool feetOnCase = Mathf.Abs(feet.y - bag.solid.bounds.max.y) < .16f &&
                Mathf.Abs(feet.x - bag.solid.bounds.center.x) < bag.solid.bounds.extents.x + .25f;
            if ((session.side.SupportCollider == bag.solid || feetOnCase) &&
                AdultPlacementGeometry.BlocksActor(bag.solid, session.side.GetComponent<CharacterController>())) return false;
            Vector3 origin = SideInteractor.InteractionOrigin(session), delta = bag.InteractionPosition - origin;
            if (delta.magnitude > bag.interactionRadius) return false;
            foreach (var hit in Physics.RaycastAll(origin, delta.normalized, delta.magnitude,
                collisionMask, QueryTriggerInteraction.Ignore))
                if (bag.IsObstacle(hit.collider) && !hit.transform.IsChildOf(session.side.transform)) return false;
            return true;
        }
        public bool TryLift(AdultWorkSuitcase bag)
        {
            if (!CanLift(bag)) return false;
            Held = bag; originalPosition = bag.transform.position; freshDeployment = false;
            // Reserve the original volume using the same contact filters as the placed case.
            var reserved = new GameObject("Suitcase source reservation");
            reserved.transform.SetPositionAndRotation(originalPosition, bag.transform.rotation);
            reserved.transform.localScale = bag.transform.lossyScale; reserved.layer = bag.gameObject.layer;
            sourceReservation = reserved.AddComponent<BoxCollider>();
            sourceReservation.center = bag.solid.center; sourceReservation.size = bag.solid.size;
            sourceReservation.excludeLayers = bag.solid.excludeLayers;
            bag.SetHeld(true);
            session.Tell(Prompt); return true;
        }
        public bool TryMoveTo(Vector3 position)
        {
            if (!Active || Held == null || !Finite(position)) return false;
            position.z = originalPosition.z;
            if (Vector3.Distance(position, SideInteractor.InteractionOrigin(session)) > maxHoldDistance) return false;
            if (!IsClear(position)) return false;
            if (!AdultPlacementGeometry.Sweep(Held.solid, Held.transform.position, position, Held.transform.rotation,
                collisionMask, session, sourceReservation)) return false;
            Held.transform.position = position; Physics.SyncTransforms(); return true;
        }
        private bool IsClear(Vector3 position)
        {
            return Held != null && AdultPlacementGeometry.Clear(Held.solid, position, Held.transform.rotation,
                collisionMask, session, sourceReservation);
        }
        public bool TryPlace()
        {
            if (!Active || Held == null || !IsClear(Held.transform.position)) return false;
            var bag = Held; Held = null; freshDeployment = false; releasedFrame = Time.frameCount; ClearReservation(); bag.SetHeld(false);
            session.Tell("Work suitcase placed. Its weight holds the button; lifting it closes the door."); return true;
        }
        public void CancelHolding()
        {
            if (RequiresRoomPacking) roomPickup.CancelTemporaryInteraction();
            if (Held == null) return;
            if (freshDeployment && Held == inventorySuitcase) { StoreInventorySuitcase(); return; }
            var bag = Held;
            Vector3 destination = originalPosition;
            if (!IsClear(destination))
            {
                // A scripted obstacle may bypass the reservation. Prefer the current
                // clear pose, then a bounded nearby fallback.
                destination = bag.transform.position;
                bool found = IsClear(destination);
                for (int ring = 1; ring <= 8 && !found; ring++)
                    for (int direction = -1; direction <= 1 && !found; direction++)
                    {
                        destination = originalPosition + new Vector3(direction * ring * .5f, ring * .5f, 0);
                        found = IsClear(destination);
                    }
                if (!found)
                {
                    // Cancellation must release input even if a scripted obstacle has
                    // occupied every fallback. Inventory is the safe, non-solid pose.
                    if (bag == inventorySuitcase) StoreInventorySuitcase();
                    else
                    {
                        Held = null; freshDeployment = false; releasedFrame = Time.frameCount;
                        ClearReservation(); bag.StoreInInventory();
                    }
                    if (session != null) session.Tell("The return area is blocked. The suitcase was safely stored.");
                    return;
                }
            }
            Held = null; freshDeployment = false; releasedFrame = Time.frameCount;
            bag.transform.position = destination; ClearReservation(); bag.SetHeld(false);
        }
        private void ClearReservation()
        {
            if (sourceReservation == null) return;
            sourceReservation.enabled = false; Destroy(sourceReservation.gameObject); sourceReservation = null;
        }
        private void Update()
        {
            if (session == null || session.State == null) { CancelHolding(); return; }
            // GameSession processes these shortcuts first; do not recreate a case
            // later in the same frame when V is pressed together with reset/return.
            if (session.input != null && (session.input.ReturnPressed || session.input.ResetPressed || session.input.RestartPressed)) return;
            if (inventorySuitcase != null && releasedFrame == Time.frameCount) return;
            var keys = Keyboard.current;
            if (Active && session.input != null && Mathf.Abs(session.input.Move.x) > .1f && Held == null)
                facing = session.input.Move.x < 0 ? -1 : 1;
            if (Active && inventorySuitcase != null && keys != null && keys.vKey.wasPressedThisFrame)
            {
                if (HasDeployed) TryRecall(); else TryDeploy();
                return;
            }
            if (Held == null) return;
            if (session == null || session.State == null || session.State.Mode != WorldMode.Side ||
                session.State.Age != LifeAge.Adult || session.IsTransitioning) { CancelHolding(); return; }
            if (!Active) return;
            if (keys != null && (keys.cKey.wasPressedThisFrame || (inventorySuitcase == null && keys.vKey.wasPressedThisFrame)))
            { CancelHolding(); return; }
            if (keys != null)
            {
                Vector3 input = new Vector3((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0),
                    (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0), 0);
                if (input.sqrMagnitude > 0) TryMoveTo(Held.transform.position + input.normalized * moveSpeed * Time.deltaTime);
            }
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) TryPlace();
        }
        private static bool Finite(Vector3 v)
        { return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
            !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z); }
        private void OnDisable() { CancelHolding(); }
        private void OnDestroy() { ClearReservation(); }
    }
}
