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
        [Tooltip("Total reach for eligible E interactions and the optional aimed G strike; not an additive range bonus.")]
        [Min(.1f)] public float range = 8f;
        [Min(0)] public float cooldown = .35f;
        [Min(.001f)] public float castRadius = .06f;
        public float strikeHeight = .8f;
        public LayerMask collisionMask = Physics.DefaultRaycastLayers;
        public LineRenderer strikeVisual;
        public Material strikeMaterial;
        public bool showStrike = true;
        [Min(.01f)] public float flashDuration = .08f;
        public float CooldownRemaining { get; private set; }
        public Collider LastHit { get; private set; }
        public Vector3 LastStrikeEnd { get; private set; }
        private bool resolvingHit;
        private Collider activeHit;
        private float flashRemaining;
        private Material runtimeMaterial;

        private bool CanOperate
        {
            get
            {
                return session != null && session.State != null && session.side != null &&
                    session.State.Mode == WorldMode.Side && session.SideInputActive &&
                    (allowedAgeMask & (1 << (int)session.State.Age)) != 0 && session.State.CanUse(itemId);
            }
        }
        public bool CanStrike { get { return CanOperate && CooldownRemaining <= 0; } }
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
                ShowStrike(SideInteractor.InteractionOrigin(session), target.InteractionPosition);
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
            if (session == null || session.State == null || !session.SideRunning ||
                session.State.Mode != WorldMode.Side || dt <= 0 || !Finite(dt)) return;
            CooldownRemaining = Mathf.Max(0, CooldownRemaining - dt);
            flashRemaining = Mathf.Max(0, flashRemaining - dt);
            if (strikeVisual != null && flashRemaining <= 0) strikeVisual.enabled = false;
        }

        /// <summary>Perform one immediate remote strike on the side plane. No projectile is created.</summary>
        public bool TryStrike(Vector3 worldTarget)
        {
            if (!CanStrike || !Finite(worldTarget.x) || !Finite(worldTarget.y) ||
                !Finite(range) || range <= 0 || !Finite(castRadius) || castRadius <= 0 || !Finite(strikeHeight)) return false;
            Vector3 origin = session.side.transform.position + Vector3.up * strikeHeight;
            worldTarget.z = origin.z;
            Vector3 direction = worldTarget - origin;
            if (direction.sqrMagnitude < .0001f) return false;
            direction.Normalize();
            CooldownRemaining = Mathf.Max(0, cooldown);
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
                }
                finally { resolvingHit = false; activeHit = null; }
            }
            return true;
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

        private void ShowStrike(Vector3 start, Vector3 end)
        {
            if (!showStrike) return;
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

        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
        private void OnDestroy() { if (runtimeMaterial != null) Destroy(runtimeMaterial); }
    }
}
