using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MirrorOfLife
{
    // Runs after balance pans (-20), before the player's rendered-frame motor (0).
    [DefaultExecutionOrder(-10)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/Items/Weight Inventory Controller")]
    public sealed class WeightInventoryController : MonoBehaviour
    {
        public GameSession session;
        public PortableWeight weightPrefab;
        public string[] itemIds = { "student_weight_1", "student_weight_2", "student_weight_3" };
        [Header("Controls")]
        public Key deployKey = Key.B, recallKey = Key.E;
        public Key leftKey = Key.A, rightKey = Key.D, upKey = Key.W, downKey = Key.S;
        public Key rotateLeftKey = Key.Q, rotateRightKey = Key.E;
        public Key confirmKey = Key.None;
        public bool useMouseConfirm = true;
        [Range(0, 2)] public int confirmMouseButton;
        [Header("Placement")]
        [Min(.1f)] public float maxHoldDistance = 5.5f;
        [Min(0)] public float moveSpeed = 2.5f, rotateSpeed = 60f;
        [Tooltip("Vertical distance above the player capsule centre. Automatically increased to clear the head.")]
        [Min(.1f)] public float deployDistance = 1.8f;
        [Min(0)] public float deployClearance = .04f;
        public LayerMask obstacleMask = Physics.DefaultRaycastLayers;
        [Header("Falling after confirmation")]
        [Min(0)] public float gravity = 22f;
        [Min(.1f)] public float maximumFallSpeed = 14f;
        [Min(.0005f)] public float groundClearance = .002f;

        public PortableWeight HeldWeight { get; private set; }
        public bool IsHolding { get { return HeldWeight != null && HeldWeight.IsHeld && HeldWeight.gameObject.activeInHierarchy; } }
        public bool BlocksPlayerInput { get { return IsHolding || releasedFrame == Time.frameCount; } }
        public int DeployedCount { get { CleanReferences(); return deployed.Count; } }
        public IReadOnlyList<PortableWeight> DeployedWeights { get { return deployed.AsReadOnly(); } }
        public int AvailableCount
        {
            get
            {
                ResolveSession(); CleanReferences(); int count = 0;
                if (session == null || session.State == null || itemIds == null) return 0;
                uniqueIds.Clear();
                foreach (string id in itemIds)
                    if (!string.IsNullOrWhiteSpace(id) && uniqueIds.Add(id) && session.State.CanUse(id) && !IsDeployed(id)) count++;
                return count;
            }
        }
        public bool GravityRunning
        {
            get { return session != null && session.State != null && session.side != null &&
                session.State.Mode == WorldMode.Side && session.SideRunning; }
        }
        internal float GroundClearance { get { return Mathf.Max(.0005f, groundClearance); } }
        internal int CollisionMask { get { return obstacleMask.value | (session != null && session.side != null ? 1 << session.side.gameObject.layer : 0); } }
        private readonly Dictionary<string, PortableWeight> instances = new Dictionary<string, PortableWeight>();
        private readonly List<PortableWeight> deployed = new List<PortableWeight>();
        private readonly List<PortableWeight> simulation = new List<PortableWeight>();
        private readonly HashSet<string> uniqueIds = new HashSet<string>();
        private readonly Collider[] overlaps = new Collider[64];
        private readonly RaycastHit[] sweeps = new RaycastHit[64];
        private readonly List<PortableWeight> carrierGroup = new List<PortableWeight>();
        private int releasedFrame = -1, handledFrame = -1, heldRespawnCount;
        private bool handledResult;

        private void Awake() { ResolveSession(); RegisterRoomPickups(); }
        private void RegisterRoomPickups()
        {
            if (session == null || itemIds == null) return;
            foreach (var pickup in FindObjectsByType<LabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (pickup.gameObject.scene == gameObject.scene && pickup.session == session &&
                    pickup.kind == InteractionKind.Acquire && System.Array.IndexOf(itemIds, pickup.itemId) >= 0 &&
                    pickup.GetComponent<StudentWeightRoomPickup>() == null)
                    pickup.gameObject.AddComponent<StudentWeightRoomPickup>();
        }
        private void ResolveSession()
        {
            if (session != null) return;
            session = GetComponent<GameSession>();
            if (session == null)
                session = System.Array.Find(FindObjectsByType<GameSession>(FindObjectsSortMode.None),
                    candidate => candidate.gameObject.scene == gameObject.scene);
        }
        private bool CanOperate
        {
            get
            {
                return isActiveAndEnabled && session != null && session.State != null && session.side != null &&
                    session.State.Age == LifeAge.Student && session.State.Mode == WorldMode.Side &&
                    !session.MenuOpen && !session.IsTransitioning &&
                    !(session.studentConsole != null && session.studentConsole.BlocksPlayer) &&
                    !(session.suitcase != null && session.suitcase.BlocksPlayerInput);
            }
        }
        private Vector3 PlayerCenter
        {
            get
            {
                var actor = session.side.GetComponent<CharacterController>();
                return actor != null ? actor.bounds.center : session.side.transform.position + Vector3.up * .8f;
            }
        }
        public string Prompt
        {
            get
            {
                if (IsHolding) return leftKey + "/" + rightKey + "/" + upKey + "/" + downKey + " / Move weight   " +
                    rotateLeftKey + "/" + rotateRightKey + " / Rotate   " + ConfirmLabel + " / Place and drop   " + deployKey + " / Cancel";
                if (!CanOperate) return "";
                return AvailableCount > 0 ? deployKey + " / Take out weight (" + AvailableCount + " available)"
                    : DeployedCount > 0 ? recallKey + " / Recover a nearby weight" : "Pick up a weight in the room first";
            }
        }
        public string ConfirmLabel
        {
            get
            {
                string label = useMouseConfirm ? (confirmMouseButton == 1 ? "RIGHT CLICK" : confirmMouseButton == 2 ? "MIDDLE CLICK" : "LEFT CLICK") : "";
                if (confirmKey != Key.None) label += (label.Length > 0 ? " / " : "") + confirmKey;
                return label;
            }
        }
        private static bool Pressed(Keyboard keyboard, Key key) { return keyboard != null && key != Key.None && keyboard[key].wasPressedThisFrame; }
        private static bool Held(Keyboard keyboard, Key key) { return keyboard != null && key != Key.None && keyboard[key].isPressed; }
        private bool ConfirmPressed(Keyboard keyboard)
        {
            if (Pressed(keyboard, confirmKey)) return true;
            var mouse = Mouse.current;
            return useMouseConfirm && mouse != null && (confirmMouseButton == 1 ? mouse.rightButton.wasPressedThisFrame
                : confirmMouseButton == 2 ? mouse.middleButton.wasPressedThisFrame : mouse.leftButton.wasPressedThisFrame);
        }
        public bool HandleInput()
        {
            ResolveSession(); MaintainHolding();
            if (handledFrame == Time.frameCount) return handledResult;
            handledFrame = Time.frameCount; handledResult = false;
            // GameSession owns cancellation/reset shortcuts; the controller's later Update
            // must not redeploy from a simultaneous item key after that cancellation.
            if (session != null && session.input != null &&
                (session.input.ReturnPressed || session.input.ResetPressed || session.input.RestartPressed)) return false;
            if (releasedFrame == Time.frameCount) return handledResult = true;
            if (!CanOperate) return false;
            var keyboard = Keyboard.current;
            if (Pressed(keyboard, deployKey))
            {
                if (IsHolding) CancelHolding(); else TryDeploy();
                return handledResult = true;
            }
            if (!IsHolding)
            {
                if (!Pressed(keyboard, recallKey) || session.sideInteractor == null) return false;
                var target = session.sideInteractor.RefreshTarget() as PortableWeight;
                return handledResult = target != null && target.owner == this && TryRecall(target);
            }
            handledResult = true;
            if (ConfirmPressed(keyboard)) { TryPlace(); return true; }
            Vector2 movement = new Vector2((Held(keyboard, rightKey) ? 1 : 0) - (Held(keyboard, leftKey) ? 1 : 0),
                (Held(keyboard, upKey) ? 1 : 0) - (Held(keyboard, downKey) ? 1 : 0));
            if (movement.sqrMagnitude > 0) TryMoveHeld(Vector2.ClampMagnitude(movement, 1) * moveSpeed * Time.deltaTime);
            float turn = (Held(keyboard, rotateLeftKey) ? 1 : 0) - (Held(keyboard, rotateRightKey) ? 1 : 0);
            if (turn != 0) TryRotateHeld(turn * rotateSpeed * Time.deltaTime);
            return true;
        }
        private void Update() { HandleInput(); Tick(Time.deltaTime); }
        private void LateUpdate() { MaintainHolding(); }
        private void MaintainHolding()
        {
            if (HeldWeight == null) return;
            if (!HeldWeight.gameObject.activeInHierarchy || session == null || session.State == null || session.side == null ||
                session.State.Mode != WorldMode.Side || session.State.Age != LifeAge.Student || session.IsTransitioning ||
                !session.State.CanUse(HeldWeight.ItemId) ||
                (session.checkpoints != null && session.checkpoints.RespawnCount != heldRespawnCount) ||
                Vector3.Distance(PlayerCenter, HeldWeight.transform.position) > maxHoldDistance + .1f)
                CancelHolding();
        }
        private void CleanReferences() { deployed.RemoveAll(value => value == null || !value.gameObject.activeInHierarchy); }
        public PortableWeight GetWeight(string id)
        { PortableWeight value; return id != null && instances.TryGetValue(id, out value) ? value : null; }
        public bool IsDeployed(string id)
        { var value = GetWeight(id); return value != null && value.gameObject.activeInHierarchy; }
        private string NextAvailableId()
        {
            if (itemIds == null) return null;
            foreach (string id in itemIds)
                if (!string.IsNullOrWhiteSpace(id) && session.State.CanUse(id) && !IsDeployed(id)) return id;
            return null;
        }
        public bool TryDeploy()
        {
            ResolveSession(); CleanReferences();
            if (!CanOperate || IsHolding || weightPrefab == null) return false;
            string id = NextAvailableId();
            if (id == null) { session.Tell("No weight available. Pick one up in the room or recover a deployed weight nearby."); return false; }
            PortableWeight value = GetWeight(id);
            if (value == null)
            {
                value = Instantiate(weightPrefab); value.name = "Weight_" + id;
                value.gameObject.SetActive(false); instances[id] = value;
            }
            // Configure while inactive, so failed placement never leaves a mass or obstacle in the world.
            Vector3 scale = value.transform.lossyScale;
            Vector3 half = Vector3.Scale(value.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) * .5f;
            var actor = session.side.GetComponent<CharacterController>();
            float distance = Mathf.Max(deployDistance, half.y + (actor != null ? actor.bounds.extents.y : .8f) + deployClearance);
            Vector3 position = PlayerCenter + Vector3.up * distance;
            position.x = session.side.transform.position.x;
            position.z = session.side.transform.position.z;
            value.BeginPlacement(this, id, position);
            if (Vector3.Distance(PlayerCenter, position) > Mathf.Max(.1f, maxHoldDistance) ||
                !ClearBox(value, position, Quaternion.identity, value.HalfSize) ||
                !ClearBox(value, PlayerCenter, Quaternion.identity, value.HalfSize, true) ||
                !CanTravel(value, PlayerCenter, position, Quaternion.identity, value.HalfSize, true))
            {
                value.Store(); session.Tell("There is not enough clear space to take out a weight here."); return false;
            }
            value.gameObject.SetActive(true); Physics.SyncTransforms();
            deployed.Add(value); HeldWeight = value;
            heldRespawnCount = session.checkpoints != null ? session.checkpoints.RespawnCount : 0;
            if (session.sideInteractor != null) session.sideInteractor.RefreshTargets();
            session.Notify(); session.Tell("Position and rotate the weight, then confirm to let it fall. " + deployKey + " cancels.");
            return true;
        }
        private bool RiderOnHeldWeight
        { get { return IsHolding && session.side.SupportCollider != null && session.side.SupportCollider.transform.IsChildOf(HeldWeight.transform); } }
        public bool TryMoveHeld(Vector2 displacement)
        {
            if (!CanOperate || !IsHolding || RiderOnHeldWeight || !Finite(displacement.x) || !Finite(displacement.y)) return false;
            Vector3 from = HeldWeight.transform.position;
            Vector3 target = PlayerCenter + Vector3.ClampMagnitude(from + new Vector3(displacement.x, displacement.y, 0) - PlayerCenter,
                Mathf.Max(.1f, maxHoldDistance));
            target.z = session.side.transform.position.z;
            if ((target - from).sqrMagnitude < .00000001f ||
                !CanOccupyPose(target, HeldWeight.transform.rotation) ||
                !CanTravel(HeldWeight, from, target, HeldWeight.transform.rotation, HeldWeight.HalfSize)) return false;
            HeldWeight.ApplyPose(target, HeldWeight.transform.rotation); return true;
        }
        public bool TryRotateHeld(float degrees)
        {
            if (!CanOperate || !IsHolding || RiderOnHeldWeight || !Finite(degrees) || Mathf.Abs(degrees) < .00001f) return false;
            degrees = Mathf.Clamp(degrees, -360, 360);
            Quaternion original = HeldWeight.transform.rotation; Vector3 half = HeldWeight.HalfSize;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(degrees) / 2f));
            float expansion = 2 * half.magnitude * Mathf.Sin(Mathf.Abs(degrees) * Mathf.Deg2Rad / (steps * 4f));
            for (int i = 0; i < steps; i++)
                if (!ClearBox(HeldWeight, HeldWeight.transform.position,
                    Quaternion.AngleAxis(degrees * (i + .5f) / steps, Vector3.forward) * original,
                    half + Vector3.one * expansion)) return false;
            Quaternion rotation = Quaternion.AngleAxis(degrees, Vector3.forward) * original;
            if (!CanOccupyPose(HeldWeight.transform.position, rotation)) return false;
            HeldWeight.ApplyPose(HeldWeight.transform.position, rotation); return true;
        }
        public bool TryPlace()
        {
            if (!CanOperate || !IsHolding || !CanOccupyPose(HeldWeight.transform.position, HeldWeight.transform.rotation)) return false;
            HeldWeight.Release(); ReleaseInput(); session.Notify(); session.Tell("Weight released. It falls onto the surface below; recover it nearby with " + recallKey + ".");
            return true;
        }
        public bool CanRecall(PortableWeight value)
        {
            ResolveSession();
            return CanOperate && !IsHolding && value != null && value.owner == this && !value.IsHeld &&
                value.gameObject.activeInHierarchy && GetWeight(value.ItemId) == value &&
                !string.IsNullOrWhiteSpace(value.ItemId) && session.State.CanUse(value.ItemId) &&
                Vector3.Distance(PlayerCenter, value.InteractionPosition) <= value.interactionRadius &&
                ClearReach(value, PlayerCenter, value.InteractionPosition);
        }
public bool TryRecall(PortableWeight value)
        {
            if (!CanRecall(value)) return false;
            RecallUnchecked(value);
            // E is consumed for the whole rendered frame, including SideInteractor.Update.
            releasedFrame = Time.frameCount;
            session.Tell("Weight returned to your inventory. " + deployKey + " takes it out again."); return true;
        }
        private void ReleaseInput() { HeldWeight = null; releasedFrame = Time.frameCount; }
        private void RecallUnchecked(PortableWeight value)
        {
            if (value == null) return;
            bool wasHeld = HeldWeight == value;
            value.Store(); deployed.Remove(value);
            if (wasHeld) ReleaseInput();
            if (session != null && session.State != null) session.Notify();
        }
        public void CancelHolding() { if (HeldWeight != null) RecallUnchecked(HeldWeight); }
        internal void RecoverLostWeight(PortableWeight value)
        {
            RecallUnchecked(value);
            if (session != null) session.Tell("The fallen weight was recovered into your inventory.");
        }
        public void Tick(float dt)
        {
            ResolveSession(); MaintainHolding();
            if (!GravityRunning || dt <= 0 || !Finite(dt)) return;
            CleanReferences(); float remaining = Mathf.Min(dt, 1f);
            while (remaining > .000001f)
            {
                float step = Mathf.Min(.02f, remaining);
                simulation.Clear(); simulation.AddRange(deployed);
                simulation.Sort((a, b) => a.solid.bounds.min.y.CompareTo(b.solid.bounds.min.y));
                foreach (var value in simulation) if (value != null && !value.IsHeld) value.TickGravity(step);
                remaining -= step;
            }
        }
        // Move a pan-supported stack and its rider as one group. Upward rider head
        // clearance limits the entire stack; descending supports move before their rider.
        internal float CarryStack(PortableWeight root, Vector3 delta)
        {
            float requested = delta.magnitude;
            if (requested <= .000001f) return 0;
            carrierGroup.Clear(); carrierGroup.Add(root);
            for (int i = 0; i < carrierGroup.Count; i++)
                foreach (var value in deployed)
                    if (value != null && !value.IsHeld && value.IsSettled && value.SupportCollider == carrierGroup[i].solid &&
                        !carrierGroup.Contains(value)) carrierGroup.Add(value);
            Vector3 direction = delta / requested; float allowed = requested;
            var side = session.side;
            bool hasRider = side.Grounded && carrierGroup.Exists(value => value.solid == side.SupportCollider);
            var passenger = hasRider ? side.GetComponent<CharacterController>() : null;
            Collider riderSupport = hasRider ? side.SupportCollider : null;
            foreach (var member in carrierGroup)
            {
                foreach (var hit in member.body.SweepTestAll(direction, requested + GroundClearance, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider == root.SupportCollider || hit.collider == passenger || !member.Obstacle(hit.collider) ||
                        carrierGroup.Exists(value => value.solid == hit.collider) || Vector3.Dot(hit.normal, direction) >= -.05f) continue;
                    allowed = Mathf.Min(allowed, Mathf.Max(0, hit.distance - GroundClearance));
                }
                Collider player;
                allowed = member.PlayerClearance(direction, allowed, passenger != null ? passenger : root.SupportCollider, out player);
            }
            if (hasRider && direction.y > 0 && allowed > 0)
            {
                Vector3 before = side.transform.position; side.ApplyExternalDisplacement(direction * allowed);
                allowed = Mathf.Min(allowed, Mathf.Max(0, Vector3.Dot(side.transform.position - before, direction)));
            }
            if (allowed > 0) foreach (var member in carrierGroup) member.Translate(direction * allowed);
            if (hasRider)
            {
                if (direction.y <= 0 && allowed > 0) side.ApplyExternalDisplacement(direction * allowed);
                side.SyncSupportPose(riderSupport);
            }
            foreach (var member in carrierGroup) member.SyncSupportPose();
            return allowed;
        }
        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
        private static Vector3 Probe(Vector3 half)
        { return new Vector3(Mathf.Max(.001f, half.x - .003f), Mathf.Max(.001f, half.y - .003f), Mathf.Max(.001f, half.z - .003f)); }
        private bool Obstacle(PortableWeight own, Collider other, bool ignorePlayer)
        {
            return other != null && !other.transform.IsChildOf(own.transform) &&
                !(ignorePlayer && session.side != null && other.transform.IsChildOf(session.side.transform));
        }
        public bool CanOccupyPose(Vector3 position, Quaternion rotation)
        {
            return IsHolding && Finite(position.x) && Finite(position.y) && Finite(position.z) &&
                ClearBox(HeldWeight, position, rotation, HeldWeight.HalfSize);
        }
        private bool ClearBox(PortableWeight own, Vector3 position, Quaternion rotation, Vector3 half, bool ignorePlayer = false)
        {
            // The terrain probe allows a tiny contact tolerance. Never use that tolerance
            // to confirm a solid weight inside the character, even on Ignore Raycast.
            var actor = session.side.GetComponent<CharacterController>();
            int count;
            if (!ignorePlayer && actor != null && actor.enabled && actor.gameObject.activeInHierarchy)
            {
                // Query the controller in the scene: ComputePenetration does not expose
                // reliable CharacterController geometry on this Unity version.
                count = Physics.OverlapBoxNonAlloc(position, half, overlaps, rotation,
                    1 << actor.gameObject.layer, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++) if (overlaps[i] == actor) return false;
                if (count == overlaps.Length) return false;
            }
            count = Physics.OverlapBoxNonAlloc(position, Probe(half), overlaps, rotation, CollisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (Obstacle(own, overlaps[i], ignorePlayer)) return false;
            return count < overlaps.Length;
        }
        private bool CanTravel(PortableWeight own, Vector3 from, Vector3 to, Quaternion rotation, Vector3 half, bool ignorePlayer = false)
        {
            Vector3 delta = to - from;
            int count = Physics.BoxCastNonAlloc(from, Probe(half), delta.normalized, sweeps, rotation,
                delta.magnitude, CollisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (Obstacle(own, sweeps[i].collider, ignorePlayer)) return false;
            return count < sweeps.Length;
        }
        private bool ClearReach(PortableWeight own, Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            int count = Physics.RaycastNonAlloc(from, delta.normalized, sweeps, delta.magnitude, CollisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (Obstacle(own, sweeps[i].collider, true)) return false;
            return count < sweeps.Length;
        }
        // Called at the committed room handoff, after the room actor adopts the exit pose.
        public int EjectPlacedWeights()
        {
            ResolveSession();
            if (session == null || session.State == null || session.State.Mode != WorldMode.Room ||
                session.IsTransitioning || session.State.Age != LifeAge.Student) return 0;
            CancelHolding(); CleanReferences();
            var pickups = FindObjectsByType<StudentWeightRoomPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int ejected = 0;
            foreach (var value in new List<PortableWeight>(deployed))
            {
                if (value == null || value.IsHeld) continue;
                StudentWeightRoomPickup receiver = System.Array.Find(pickups, pickup =>
                    pickup.gameObject.scene == gameObject.scene && pickup.Pickup != null &&
                    pickup.Pickup.session == session && pickup.Pickup.itemId == value.ItemId);
                if (receiver != null && receiver.TryEject(value.transform.position)) ejected++;
                // Missing/blocked room sources safely return their item to inventory.
                value.Store(); deployed.Remove(value);
            }
            if (session.sideInteractor != null) session.sideInteractor.RefreshTargets();
            session.Notify();
            return ejected;
        }
        private void OnDisable() { CancelHolding(); }
        private void OnDestroy() { foreach (var value in instances.Values) if (value != null) Destroy(value.gameObject); }
    }
}

