using UnityEngine;
using UnityEngine.InputSystem;

namespace MirrorOfLife
{
    [DefaultExecutionOrder(-75)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/Items/Suitcase Controller")]
    public sealed class SuitcaseController : MonoBehaviour
    {
        public GameSession session;
        public PortableSuitcase suitcasePrefab;
        public string itemId = "suitcase";
        [Header("Controls")]
        public Key deployKey = Key.V, liftKey = Key.E, openKey = Key.F;
        public Key leftKey = Key.A, rightKey = Key.D, upKey = Key.W, downKey = Key.S;
        public Key rotateLeftKey = Key.Q, rotateRightKey = Key.E;
        public Key confirmKey = Key.None;
        public bool useMouseConfirm = true;
        [Range(0, 2), Tooltip("0: left mouse button; 1: right; 2: middle.")]
        public int confirmMouseButton;
        [Header("Manipulation")]
        [Min(.1f)] public float maxHoldDistance = 5.5f;
        [Min(0f)] public float moveSpeed = 2.5f, rotateSpeed = 60f;
        [Min(.1f)] public float deployDistance = 2f;
        [Min(0f)] public float deployClearance = .02f;
        public LayerMask obstacleMask = Physics.DefaultRaycastLayers;

        public PortableSuitcase Suitcase { get; private set; }
        public bool IsHolding { get; private set; }
        public bool HasDeployed { get { return Suitcase != null && Suitcase.gameObject.activeInHierarchy; } }
        public bool BlocksPlayerInput { get { return IsHolding || releasedFrame == Time.frameCount; } }
        private int releasedFrame = -1, handledFrame = -1, facing = 1, heldRespawnCount;
        private bool handledResult, hasPlacedPose;
        private Vector3 placedPosition;
        private Quaternion placedRotation;
        private bool placedOpen;
        private Key suppressEntryKey = Key.None;
        private readonly Collider[] overlaps = new Collider[64];
        private readonly RaycastHit[] sweeps = new RaycastHit[64];

        private void Awake() { ResolveSession(); }
        private void ResolveSession()
        {
            if (session != null) return;
            session = GetComponent<GameSession>();
            if (session == null)
                session = System.Array.Find(FindObjectsByType<GameSession>(FindObjectsSortMode.None),
                    value => value.gameObject.scene == gameObject.scene);
        }
        private bool CanOperate
        {
            get
            {
                return isActiveAndEnabled && session != null && session.State != null && session.side != null &&
                    session.State.Mode == WorldMode.Side && session.State.Age == LifeAge.Student &&
                    !session.MenuOpen && !session.IsTransitioning &&
                    !(session.studentConsole != null && session.studentConsole.BlocksPlayer) &&
                    !(session.weights != null && session.weights.BlocksPlayerInput) &&
                    !string.IsNullOrWhiteSpace(itemId) && session.State.CanUse(itemId);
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
                if (IsHolding)
                    return leftKey + "/" + rightKey + "/" + upKey + "/" + downKey + " / Move suitcase   " + rotateLeftKey + "/" + rotateRightKey + " / Rotate   " +
                        openKey + " / Open or close   " + (useMouseConfirm ? "MOUSE / Place" : confirmKey + " / Place") +
                        "   " + deployKey + " / Recall";
                if (!CanOperate) return "";
                return HasDeployed ? deployKey + " / Recall suitcase" : deployKey + " / Deploy suitcase in front of Jay";
            }
        }
        private static bool Pressed(Keyboard keys, Key key) { return keys != null && key != Key.None && keys[key].wasPressedThisFrame; }
        private static bool Held(Keyboard keys, Key key) { return keys != null && key != Key.None && keys[key].isPressed; }
        private bool ConfirmPressed(Keyboard keys)
        {
            if (Pressed(keys, confirmKey)) return true;
            var mouse = Mouse.current;
            if (!useMouseConfirm || mouse == null) return false;
            return confirmMouseButton == 1 ? mouse.rightButton.wasPressedThisFrame :
                confirmMouseButton == 2 ? mouse.middleButton.wasPressedThisFrame : mouse.leftButton.wasPressedThisFrame;
        }
        // Call before the session's console/global shortcuts. Repeated calls in one frame are harmless.
        public bool HandleInput()
        {
            ResolveSession(); MaintainHolding();
            if (handledFrame == Time.frameCount) return IsHolding && handledResult;
            handledFrame = Time.frameCount; handledResult = false;
            // GameSession owns cancellation/reset shortcuts; the controller's later Update
            // must not redeploy from a simultaneous item key after that cancellation.
            if (session != null && session.input != null &&
                (session.input.ReturnPressed || session.input.ResetPressed || session.input.RestartPressed)) return false;
            if (releasedFrame == Time.frameCount) return handledResult = true;
            if (!CanOperate) return false;
            var keys = Keyboard.current;
            if (!IsHolding && session.input != null && Mathf.Abs(session.input.Move.x) > .1f)
                facing = session.input.Move.x < 0 ? -1 : 1;
            if (Pressed(keys, deployKey))
            {
                if (HasDeployed) TryRecall(); else TryDeploy();
                return handledResult = true;
            }
            if (!IsHolding)
            {
                if (!Pressed(keys, liftKey) || !HasDeployed) return false;
                var nearest = session.sideInteractor != null ? session.sideInteractor.RefreshTarget() : Suitcase;
                if (nearest == Suitcase && TryBeginHold(Suitcase)) return handledResult = true;
                return false;
            }
            handledResult = true;
            if (ConfirmPressed(keys)) { TryPlace(); return true; }
            if (Pressed(keys, openKey)) TryToggleOpen();
            Vector2 movement = new Vector2((Held(keys, rightKey) ? 1 : 0) - (Held(keys, leftKey) ? 1 : 0),
                (Held(keys, upKey) ? 1 : 0) - (Held(keys, downKey) ? 1 : 0));
            if (movement.sqrMagnitude > 0) TryMoveHeld(Vector2.ClampMagnitude(movement, 1) * moveSpeed * Time.deltaTime);
            if (suppressEntryKey != Key.None && !Held(keys, suppressEntryKey)) suppressEntryKey = Key.None;
            float turn = ((rotateLeftKey != suppressEntryKey && Held(keys, rotateLeftKey)) ? 1 : 0) -
                ((rotateRightKey != suppressEntryKey && Held(keys, rotateRightKey)) ? 1 : 0);
            if (turn != 0) TryRotateHeld(turn * rotateSpeed * Time.deltaTime);
            return true;
        }
        private void Update() { HandleInput(); }
        private void LateUpdate() { ResolveSession(); MaintainHolding(); }
        private void MaintainHolding()
        {
            if (!IsHolding) return;
            if (Suitcase == null || session == null || session.State == null || session.side == null ||
                session.State.Mode != WorldMode.Side || session.State.Age != LifeAge.Student || session.IsTransitioning ||
                !session.State.CanUse(itemId) || (session.checkpoints != null && session.checkpoints.RespawnCount != heldRespawnCount) ||
                (Suitcase != null && Vector3.Distance(PlayerCenter, Suitcase.transform.position) > maxHoldDistance + .1f))
                CancelHolding();
        }
        public bool TryDeploy()
        {
            ResolveSession();
            if (!CanOperate || HasDeployed || suitcasePrefab == null) return false;
            if (Suitcase == null)
            {
                Suitcase = Instantiate(suitcasePrefab);
                Suitcase.name = "Suitcase_Active";
                Suitcase.ConfigureOwner(this);
                Suitcase.gameObject.SetActive(false);
            }
            var size = Suitcase.SizeFor(false);
            Vector3 scale = Suitcase.transform.lossyScale;
            var actor = session.side.GetComponent<CharacterController>();
            float actorRadius = actor != null ? actor.bounds.extents.x : .25f;
            float distance = Mathf.Max(deployDistance, size.x * Mathf.Abs(scale.x) * .5f + actorRadius + .2f);
            Vector3 position = session.side.transform.position + new Vector3(facing * distance,
                size.y * Mathf.Abs(scale.y) * .5f + deployClearance, 0);
            if (!CanOccupyPose(position, Quaternion.identity, false) ||
                !ClearBox(PlayerCenter, Quaternion.identity, HalfSize(false), true) ||
                !CanTravel(PlayerCenter, position, Quaternion.identity, HalfSize(false), true))
            { session.Tell("There is not enough clear space to deploy the suitcase. Move to an open area."); return false; }
            Suitcase.ApplyPose(position, Quaternion.identity, false);
            Suitcase.gameObject.SetActive(true); Physics.SyncTransforms(); SavePlacedPose();
            if (session.sideInteractor != null) session.sideInteractor.RefreshTargets();
            session.Notify(); session.Tell("Suitcase deployed. Move close and lift it to position or unfold it.");
            return true;
        }
        public bool TryRecall()
        {
            ResolveSession();
            if (!CanOperate || !HasDeployed) return false;
            RecallUnchecked();
            session.Tell("Suitcase recalled. It stays in your inventory and can be deployed again.");
            return true;
        }
        private void RecallUnchecked()
        {
            if (Suitcase != null) Suitcase.gameObject.SetActive(false);
            hasPlacedPose = false; ReleaseInput();
            if (session != null && session.State != null) session.Notify();
        }
        private readonly System.Collections.Generic.HashSet<Collider> supportChain =
            new System.Collections.Generic.HashSet<Collider>();

        private bool PlayerSupportedBySuitcase()
        {
            if (Suitcase == null || session == null || session.side == null || !session.side.Grounded) return false;
            var support = session.side.SupportCollider;
            supportChain.Clear();
            while (support != null && support.enabled && !support.isTrigger &&
                support.gameObject.activeInHierarchy && supportChain.Add(support))
            {
                if (support.transform.IsChildOf(Suitcase.transform)) return true;
                var load = support.GetComponentInParent<IWeightSupport>();
                if (load == null || !load.IsSettled) return false;
                support = load.SupportCollider;
            }
            return false;
        }

        public bool CanBeginHold(PortableSuitcase target)
        {
            ResolveSession();
            return CanOperate && !IsHolding && target != null && target == Suitcase && HasDeployed &&
                !PlayerSupportedBySuitcase() &&
                Vector3.Distance(PlayerCenter, target.InteractionPosition) <= target.interactionRadius &&
                ClearReach(PlayerCenter, target.InteractionPosition);
        }

        public bool TryBeginHold(PortableSuitcase target)
        {
            if (!CanBeginHold(target)) return false;
            SavePlacedPose(); IsHolding = true;
            heldRespawnCount = session.checkpoints != null ? session.checkpoints.RespawnCount : 0;
            suppressEntryKey = Held(Keyboard.current, liftKey) ? liftKey : Key.None;
            session.Notify(); session.Tell("Move and rotate the suitcase within reach. Open or close it, then confirm its position.");
            return true;
        }
        public bool TryMoveHeld(Vector2 displacement)
        {
            if (!CanOperate || !IsHolding || !HasDeployed || PlayerSupportedBySuitcase() || !Finite(displacement.x) || !Finite(displacement.y)) return false;
            Vector3 from = Suitcase.transform.position;
            Vector3 target = from + new Vector3(displacement.x, displacement.y, 0);
            Vector3 anchor = PlayerCenter;
            target = anchor + Vector3.ClampMagnitude(target - anchor, Mathf.Max(.1f, maxHoldDistance));
            target.z = session.side.transform.position.z;
            Vector3 delta = target - from;
            if (delta.sqrMagnitude < .00000001f) return false;
            if (!CanOccupyPose(target, Suitcase.transform.rotation, Suitcase.IsOpen) ||
                !CanTravel(from, target, Suitcase.transform.rotation, HalfSize(Suitcase.IsOpen))) return false;
            Suitcase.ApplyPose(target, Suitcase.transform.rotation, Suitcase.IsOpen); return true;
        }
        public bool TryRotateHeld(float degrees)
        {
            if (!CanOperate || !IsHolding || !HasDeployed || PlayerSupportedBySuitcase() || !Finite(degrees) || Mathf.Abs(degrees) < .00001f) return false;
            degrees = Mathf.Clamp(degrees, -360f, 360f);
            Quaternion original = Suitcase.transform.rotation;
            Vector3 half = HalfSize(Suitcase.IsOpen);
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(degrees) / 2f));
            float expansion = 2f * half.magnitude * Mathf.Sin(Mathf.Abs(degrees) * Mathf.Deg2Rad / (steps * 4f));
            for (int i = 0; i < steps; i++)
            {
                Quaternion middle = Quaternion.AngleAxis(degrees * (i + .5f) / steps, Vector3.forward) * original;
                if (!ClearBox(Suitcase.transform.position, middle, half + Vector3.one * expansion)) return false;
            }
            Quaternion target = Quaternion.AngleAxis(degrees, Vector3.forward) * original;
            if (!CanOccupyPose(Suitcase.transform.position, target, Suitcase.IsOpen)) return false;
            Suitcase.ApplyPose(Suitcase.transform.position, target, Suitcase.IsOpen); return true;
        }
        public bool TryToggleOpen()
        {
            if (!CanOperate || !IsHolding || !HasDeployed || PlayerSupportedBySuitcase()) return false;
            Vector3 oldSize = HalfSize(Suitcase.IsOpen), nextSize = HalfSize(!Suitcase.IsOpen);
            Vector3 swept = Vector3.Max(oldSize, nextSize);
            if (!ClearBox(Suitcase.transform.position, Suitcase.transform.rotation, swept))
            { session.Tell("There is not enough room to unfold or close the suitcase here."); return false; }
            Suitcase.ApplyPose(Suitcase.transform.position, Suitcase.transform.rotation, !Suitcase.IsOpen); return true;
        }
        public bool TryPlace()
        {
            if (!CanOperate || !IsHolding || !HasDeployed ||
                !CanOccupyPose(Suitcase.transform.position, Suitcase.transform.rotation, Suitcase.IsOpen)) return false;
            SavePlacedPose(); ReleaseInput(); session.Notify();
            session.Tell("Suitcase placed. It remains a solid platform; lift it again to adjust it."); return true;
        }
        private void SavePlacedPose()
        {
            placedPosition = Suitcase.transform.position; placedRotation = Suitcase.transform.rotation;
            placedOpen = Suitcase.IsOpen; hasPlacedPose = true;
        }
        private void ReleaseInput() { IsHolding = false; releasedFrame = Time.frameCount; suppressEntryKey = Key.None; }
        // Call before world/age changes or checkpoint teleport. An obstructed old pose recalls safely.
        public void CancelHolding()
        {
            if (!IsHolding) return;
            if (Suitcase != null && hasPlacedPose && CanOccupyPose(placedPosition, placedRotation, placedOpen))
            { Suitcase.ApplyPose(placedPosition, placedRotation, placedOpen); ReleaseInput(); }
            else RecallUnchecked();
            if (session != null && session.State != null) session.Notify();
        }
        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
        private int CollisionMask { get { return obstacleMask.value | (session != null && session.side != null ? 1 << session.side.gameObject.layer : 0); } }
        private bool External(Collider other) { return other != null && (Suitcase == null || !other.transform.IsChildOf(Suitcase.transform)); }
        private Vector3 HalfSize(bool open)
        {
            Vector3 scale = Suitcase.transform.lossyScale;
            return Vector3.Scale(Suitcase.SizeFor(open), new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) * .5f;
        }
        private static Vector3 Probe(Vector3 half)
        { return new Vector3(Mathf.Max(.001f, half.x - .003f), Mathf.Max(.001f, half.y - .003f), Mathf.Max(.001f, half.z - .003f)); }
        public bool CanOccupyPose(Vector3 position, Quaternion rotation, bool open)
        {
            return Suitcase != null && Finite(position.x) && Finite(position.y) && Finite(position.z) &&
                ClearBox(position, rotation, HalfSize(open));
        }
        private bool Obstacle(Collider other, bool ignorePlayer)
        {
            return External(other) && !(ignorePlayer && session != null && session.side != null &&
                other.transform.IsChildOf(session.side.transform));
        }
        private bool ClearBox(Vector3 position, Quaternion rotation, Vector3 half, bool ignorePlayer = false)
        {
            int count = Physics.OverlapBoxNonAlloc(position, Probe(half), overlaps, rotation, CollisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (Obstacle(overlaps[i], ignorePlayer)) return false;
            return count < overlaps.Length;
        }
        private bool CanTravel(Vector3 from, Vector3 to, Quaternion rotation, Vector3 half, bool ignorePlayer = false)
        {
            Vector3 delta = to - from;
            int count = Physics.BoxCastNonAlloc(from, Probe(half), delta.normalized, sweeps, rotation,
                delta.magnitude, CollisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (Obstacle(sweeps[i].collider, ignorePlayer)) return false;
            return count < sweeps.Length;
        }
        private bool ClearReach(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            int count = Physics.RaycastNonAlloc(from, delta.normalized, sweeps, delta.magnitude,
                CollisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (Obstacle(sweeps[i].collider, true)) return false;
            return count < sweeps.Length;
        }
        private void OnDisable() { CancelHolding(); }
        private void OnDestroy() { if (Suitcase != null) Destroy(Suitcase.gameObject); }
    }
}
