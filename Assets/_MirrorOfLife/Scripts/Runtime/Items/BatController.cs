using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace MirrorOfLife
{
    [AddComponentMenu("Mirror Of Life/Items/Bat Controller")]
    public sealed class BatController : MonoBehaviour
    {
        public GameSession session;
        public string itemId = "baseball_bat";
        [Tooltip("Age bitmask. Student by default; adult scenes explicitly enable inherited bat use.")]
        public int allowedAgeMask = 2;
        public Key strikeKey = Key.G;
        [Tooltip("Opt-in: resolve E glass interactions and aimed strikes at the visible swing's contact frame. Requires AdultBatSwingVisual.")]
        public bool synchronizeHitsWithSwing;
        [Tooltip("Total reach for eligible E interactions and the optional aimed G strike; not an additive range bonus.")]
        [Min(.1f)] public float range = 8f;
        [Min(0)] public float cooldown = .35f;
        [Min(.001f)] public float castRadius = .06f;
        public float strikeHeight = .8f;
        public LayerMask collisionMask = Physics.DefaultRaycastLayers;
        public LineRenderer strikeVisual;
        public Material strikeMaterial;
        [Tooltip("Debug only: draw the instantaneous hit/reach query. Disabled for normal gameplay.")]
        public bool showStrike = false;
        [Min(.01f)] public float flashDuration = .08f;
        public float CooldownRemaining { get; private set; }
        public Collider LastHit { get; private set; }
        public Vector3 LastStrikeEnd { get; private set; }
        /// <summary>Starts the visible swing. Opt-in timed hits are committed separately at its contact frame.</summary>
        public event System.Action<Vector3> SwingPresented;
        private bool resolvingHit;
        private Collider activeHit;
        private float flashRemaining;
        private Material runtimeMaterial;
        private AdultBatSwingVisual timedSwing;
        private AdultBreakableGlass pendingGlass;
        private AdultBreakableGlass resolvingGlass;
        private SessionState swingState;
        private Vector3 pendingAim;
        private int timedSwingCount, swingRespawnCount;
        private bool pendingImpact, pendingWasGlass;
        public bool HasPendingSwingImpact { get { return pendingImpact; } }
        private bool TimedSwingBusy { get { return timedSwing != null; } }

        private void OnEnable() { HideStrikeVisual(); }
        private void OnDisable() { CancelTimedSwing(); HideStrikeVisual(); }
        private void OnValidate() { if (!showStrike) HideStrikeVisual(); }

        private bool CanOperate
        {
            get
            {
                return session != null && session.State != null && session.side != null &&
                    session.State.Mode == WorldMode.Side && session.SideInputActive &&
                    (allowedAgeMask & (1 << (int)session.State.Age)) != 0 && session.State.CanUse(itemId);
            }
        }
        public bool CanStrike { get { return CanOperate && CooldownRemaining <= 0 && !TimedSwingBusy; } }
        public bool ExtendsInteractionRange
        { get { return isActiveAndEnabled && CanOperate && Finite(range) && range > 0; } }

        /// <summary>The owned bat passively extends mechanism interactions, without an attack cooldown.</summary>
        public bool CanReachInteraction(SideInteractable target, Vector3 origin)
        {
            if (!ExtendsInteractionRange || target == null || !target.SupportsBatReach ||
                target.gameObject.scene != session.gameObject.scene ||
                (target.session != null && target.session != session) || !Finite(castRadius) || castRadius <= 0) return false;
            Vector3 delta = target.InteractionPosition - origin;
            float distance = delta.magnitude;
            float reach = Mathf.Max(target.interactionRadius, range);
            if (!Finite(distance) || !Finite(reach) || distance > reach) return false;
            Physics.SyncTransforms();
            foreach (var collider in Physics.OverlapSphere(origin, castRadius, collisionMask, QueryTriggerInteraction.Ignore))
                if (BlocksInteraction(collider, target)) return false;
            if (distance <= .0001f) return true;
            foreach (var hit in Physics.SphereCastAll(origin, castRadius, delta / distance, distance,
                collisionMask, QueryTriggerInteraction.Ignore))
                if (BlocksInteraction(hit.collider, target)) return false;
            return true;
        }

        private bool BlocksInteraction(Collider collider, SideInteractable target)
        {
            return collider != null && collider.enabled && !collider.isTrigger &&
                !collider.transform.IsChildOf(session.side.transform) && !collider.transform.IsChildOf(target.transform);
        }

        public void ShowInteractionReach(SideInteractable target)
        {
            if (ExtendsInteractionRange && target != null)
            {
                ShowStrike(SideInteractor.InteractionOrigin(session), target.InteractionPosition);
                PresentSwing(target.InteractionPosition);
            }
        }

        public void PresentSwing(Vector3 worldTarget)
        {
            if (!TimedSwingBusy && CanOperate && Finite(worldTarget.x) && Finite(worldTarget.y) && Finite(worldTarget.z))
                SwingPresented?.Invoke(worldTarget);
        }

        public bool TryQueueGlassSwing(AdultBreakableGlass target)
        {
            if (!synchronizeHitsWithSwing || !CanStrike || target == null || !target.CanInteract(session) ||
                !CanReachInteraction(target, SideInteractor.InteractionOrigin(session))) return false;
            return BeginTimedSwing(target.InteractionPosition, target);
        }

        private bool BeginTimedSwing(Vector3 target, AdultBreakableGlass glass)
        {
            if (!isActiveAndEnabled || !CanStrike) return false;
            var visual = session.side.GetComponent<AdultBatSwingVisual>();
            if (visual == null || !visual.isActiveAndEnabled || visual.IsSwinging) return false;
            int previous = visual.PlayedSwingCount;
            PresentSwing(target);
            // Never clear an obstacle invisibly when the configured animation cannot play.
            if (!visual.IsSwinging || visual.PlayedSwingCount != previous + 1) return false;
            timedSwing = visual; timedSwingCount = visual.PlayedSwingCount;
            pendingGlass = glass; pendingWasGlass = glass != null; pendingAim = target; pendingImpact = true;
            swingState = session.State;
            swingRespawnCount = session.checkpoints != null ? session.checkpoints.RespawnCount : 0;
            CooldownRemaining = Mathf.Max(0, cooldown); LastHit = null;
            return true;
        }

        private void LateUpdate()
        {
            if (timedSwing == null) { if (pendingImpact) CancelTimedSwing(); return; }
            // Pausing freezes the same attack; leaving its world, respawning, losing
            // the item or replacing its animation invalidates it permanently.
            if (!synchronizeHitsWithSwing || session == null || session.State == null || session.side == null ||
                !ReferenceEquals(swingState, session.State) || session.State.Mode != WorldMode.Side ||
                session.IsTransitioning || session.IsChangingScene || !session.State.CanUse(itemId) ||
                (allowedAgeMask & (1 << (int)session.State.Age)) == 0 ||
                (session.checkpoints != null && session.checkpoints.RespawnCount != swingRespawnCount) ||
                !timedSwing.isActiveAndEnabled || !timedSwing.IsSwinging || timedSwing.PlayedSwingCount != timedSwingCount)
            { CancelTimedSwing(); return; }
            if (!pendingImpact || !session.SideRunning || !CanOperate ||
                timedSwing.SwingElapsed < timedSwing.ImpactSeconds) return;
            pendingImpact = false;
            if (pendingWasGlass)
            {
                if (pendingGlass == null) return;
                resolvingGlass = pendingGlass; resolvingHit = true;
                try { pendingGlass.TryBreakOnSwing(this); }
                finally { resolvingHit = false; resolvingGlass = null; }
            }
            else ResolveStrike(pendingAim);
        }

        private void CancelTimedSwing()
        {
            pendingImpact = false; pendingWasGlass = false; pendingGlass = null; timedSwing = null; swingState = null;
            resolvingGlass = null;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
            if (!CanOperate || strikeKey == Key.None || Keyboard.current == null || Mouse.current == null ||
                !Keyboard.current[strikeKey].wasPressedThisFrame || session.sideCamera == null) return;
            var plane = new Plane(Vector3.forward, session.side.transform.position);
            var ray = session.sideCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            float distance;
            if (plane.Raycast(ray, out distance)) TryStrike(ray.GetPoint(distance));
        }

        public void Tick(float dt)
        {
            // A debug toggle must clear a previously drawn line even when the
            // side simulation is paused, in the room, or receiving no time step.
            if (!showStrike) HideStrikeVisual();
            if (session == null || session.State == null || !session.SideRunning ||
                session.State.Mode != WorldMode.Side || dt <= 0 || !Finite(dt)) return;
            CooldownRemaining = Mathf.Max(0, CooldownRemaining - dt);
            flashRemaining = Mathf.Max(0, flashRemaining - dt);
            if (strikeVisual != null && flashRemaining <= 0) strikeVisual.enabled = false;
        }

        /// <summary>Perform a side-plane strike, optionally timed to the visible swing. No projectile is created.</summary>
        public bool TryStrike(Vector3 worldTarget)
        {
            if (!CanStrike || !Finite(worldTarget.x) || !Finite(worldTarget.y) ||
                !Finite(range) || range <= 0 || !Finite(castRadius) || castRadius <= 0 || !Finite(strikeHeight)) return false;
            Vector3 origin = session.side.transform.position + Vector3.up * strikeHeight;
            worldTarget.z = origin.z;
            Vector3 direction = worldTarget - origin;
            if (direction.sqrMagnitude < .0001f) return false;
            if (synchronizeHitsWithSwing) return BeginTimedSwing(worldTarget, null);
            CooldownRemaining = Mathf.Max(0, cooldown);
            ResolveStrike(worldTarget);
            PresentSwing(LastStrikeEnd);
            return true;
        }

        private void ResolveStrike(Vector3 worldTarget)
        {
            Vector3 origin = session.side.transform.position + Vector3.up * strikeHeight;
            worldTarget.z = origin.z;
            Vector3 direction = worldTarget - origin;
            if (direction.sqrMagnitude < .0001f) return;
            direction.Normalize();
            LastHit = null;
            float contactDistance = range;
            Physics.SyncTransforms();

            // A wall overlapping the strike origin blocks the whole strike. This also
            // prevents a small cast radius from tunnelling out of an invalid origin.
            Collider overlappingTarget = null;
            foreach (var collider in Physics.OverlapSphere(origin, castRadius, collisionMask, QueryTriggerInteraction.Collide))
            {
                if (!Blocks(collider)) continue;
                if (collider.GetComponentInParent<HitSwitch>() == null)
                { LastHit = collider; contactDistance = 0; break; }
                if (overlappingTarget == null) overlappingTarget = collider;
            }
            if (LastHit == null && overlappingTarget != null) { LastHit = overlappingTarget; contactDistance = 0; }
            if (LastHit == null)
            {
                foreach (var hit in Physics.SphereCastAll(origin, castRadius, direction, range,
                    collisionMask, QueryTriggerInteraction.Collide))
                {
                    if (!Blocks(hit.collider)) continue;
                    if (LastHit == null || hit.distance < contactDistance - .0001f ||
                        (Mathf.Abs(hit.distance - contactDistance) <= .0001f && hit.collider.GetComponentInParent<HitSwitch>() == null))
                    { LastHit = hit.collider; contactDistance = hit.distance; }
                }
            }
            LastStrikeEnd = origin + direction * contactDistance;
            ShowStrike(origin, LastStrikeEnd);
            if (LastHit != null)
            {
                activeHit = LastHit;
                resolvingHit = true;
                try
                {
                    var target = activeHit.GetComponentInParent<HitSwitch>();
                    if (target != null) target.TryReceiveHit(this);
                    else if (synchronizeHitsWithSwing)
                    {
                        var glass = activeHit.GetComponentInParent<AdultBreakableGlass>();
                        if (glass != null) glass.TryBreakOnSwing(this);
                    }
                }
                finally { resolvingHit = false; activeHit = null; }
            }
        }

        private bool Blocks(Collider collider)
        {
            if (collider == null || !collider.enabled || collider.transform.IsChildOf(session.side.transform)) return false;
            // Checkpoint, wind and console-use trigger regions do not block strikes.
            return !collider.isTrigger || collider.GetComponentInParent<HitSwitch>() != null;
        }

        internal bool IsResolvingContact(HitSwitch target)
        {
            return CanOperate && resolvingHit && activeHit != null && target != null &&
                activeHit == target.targetCollider && activeHit.GetComponentInParent<HitSwitch>() == target;
        }

        internal bool IsResolvingGlassContact(AdultBreakableGlass target)
        {
            return CanOperate && resolvingHit && target != null &&
                (resolvingGlass == target || (activeHit != null && activeHit.GetComponentInParent<AdultBreakableGlass>() == target));
        }

        private void ShowStrike(Vector3 start, Vector3 end)
        {
            if (!showStrike) { HideStrikeVisual(); return; }
            if (strikeVisual == null)
            {
                var go = new GameObject("RemoteBatStrike");
                go.transform.SetParent(transform, false);
                strikeVisual = go.AddComponent<LineRenderer>();
                strikeVisual.widthMultiplier = .025f;
                strikeVisual.shadowCastingMode = ShadowCastingMode.Off;
                if (strikeMaterial != null) strikeVisual.sharedMaterial = strikeMaterial;
                else
                {
                    var shader = Shader.Find("Universal Render Pipeline/Unlit");
                    if (shader == null) shader = Shader.Find("Sprites/Default");
                    if (shader != null)
                    {
                        runtimeMaterial = new Material(shader);
                        runtimeMaterial.color = new Color(1f, .82f, .37f);
                        strikeVisual.sharedMaterial = runtimeMaterial;
                    }
                }
            }
            strikeVisual.useWorldSpace = true;
            strikeVisual.positionCount = 2;
            strikeVisual.SetPosition(0, start); strikeVisual.SetPosition(1, end);
            strikeVisual.enabled = true;
            flashRemaining = Mathf.Max(.01f, flashDuration);
        }

        private void HideStrikeVisual()
        {
            flashRemaining = 0f;
            if (strikeVisual == null) return;
            strikeVisual.enabled = false;
            strikeVisual.positionCount = 0;
        }

        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
        private void OnDestroy() { if (runtimeMaterial != null) Destroy(runtimeMaterial); }
    }
}
