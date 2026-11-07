using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MirrorOfLife
{
    /// <summary>Baked pieces of the original model. Visual motion never participates in gameplay physics.</summary>
    [AddComponentMenu("Mirror Of Life/Effects/Visual Shatter Burst")]
    public sealed class VisualShatterBurst : MonoBehaviour
    {
        [Header("碎片运动")]
        [Min(0)] public float scatterSpeed = 2.1f;
        [Min(0)] public float upwardSpeed = 1.7f;
        [Min(0)] public float gravity = 8f;
        [Min(0)] public float spinSpeed = 260f;
        [Min(0)] public float airDrag = 1.2f;
        [Range(0, 1)] public float bounce = .2f;
        [Header("清理")]
        [Min(.1f)] public float lifetime = 2.6f;
        [Min(.01f)] public float shrinkSeconds = .65f;
        public LayerMask sceneryMask = Physics.DefaultRaycastLayers;

        private struct Piece
        {
            public Transform transform;
            public Vector3 velocity;
            public Vector3 scale;
            public float spin;
            public float radius;
        }
        private Piece[] pieces = new Piece[0];
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private GameSession session;
        private Transform source;
        private bool initialized;
        public float Elapsed { get; private set; }
        public int FragmentCount { get { return pieces.Length; } }

        public VisualShatterBurst Spawn(GameSession user, Transform origin, Vector3 impact)
        {
            if (user == null || origin == null) return null;
            var burst = Instantiate(this, origin.position, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(burst.gameObject, origin.gameObject.scene);
            burst.name = origin.parent.name + "_Shards";
            burst.Initialize(user, origin, impact);
            return burst;
        }

        private void Initialize(GameSession user, Transform origin, Vector3 impact)
        {
            session = user; source = origin;
            var renderers = GetComponentsInChildren<MeshRenderer>(true);
            pieces = new Piece[renderers.Length];
            var random = new System.Random(GetInstanceID());
            float push = user.side == null || user.side.transform.position.x <= origin.position.x ? 1 : -1;
            for (int i = 0; i < pieces.Length; i++)
            {
                var r = renderers[i];
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.gameObject.layer = origin.gameObject.layer;
                float sideways = (float)random.NextDouble() * 2 - 1;
                float height = Mathf.Clamp(r.bounds.center.y - impact.y, -1, 1);
                pieces[i] = new Piece
                {
                    transform = r.transform, scale = r.transform.localScale,
                    velocity = new Vector3((push * .6f + sideways * .8f) * scatterSpeed,
                        upwardSpeed * (.5f + (float)random.NextDouble() * .7f) + height * .6f, 0),
                    spin = sideways * spinSpeed,
                    radius = Mathf.Clamp(Mathf.Min(r.bounds.extents.x, r.bounds.extents.y), .015f, .08f)
                };
            }
            initialized = true;
        }

        private void Update() { Tick(Time.deltaTime); }

        public void Tick(float dt)
        {
            if (!initialized || dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            if (session == null || source == null) { Clear(); return; }
            if (session.State == null || !session.SideRunning) return;
            // Bound work after a stall while retaining normal frame-rate independent motion.
            dt = Mathf.Min(dt, .1f);
            int steps = Mathf.CeilToInt(dt / .02f);
            float step = dt / steps;
            for (int n = 0; n < steps; n++)
            {
                Elapsed += step;
                if (Elapsed >= Mathf.Max(.1f, lifetime)) { Clear(); return; }
                float scale = Mathf.Clamp01((lifetime - Elapsed) / Mathf.Max(.01f, shrinkSeconds));
                for (int i = 0; i < pieces.Length; i++)
                {
                    var p = pieces[i];
                    if (p.transform == null) continue;
                    p.velocity.y -= gravity * step;
                    p.velocity.x *= Mathf.Exp(-airDrag * step);
                    Vector3 displacement = p.velocity * step;
                    float distance = displacement.magnitude;
                    if (distance > .00001f)
                    {
                        Vector3 direction = displacement / distance;
                        int count = Physics.RaycastNonAlloc(p.transform.position, direction, hits,
                            distance + p.radius, sceneryMask, QueryTriggerInteraction.Ignore);
                        float closest = float.PositiveInfinity;
                        int contact = -1;
                        for (int j = 0; j < count; j++)
                        {
                            var c = hits[j].collider;
                            if (c == null || c.gameObject.scene != gameObject.scene ||
                                c.transform.IsChildOf(source.parent) ||
                                (session.side != null && c.transform.IsChildOf(session.side.transform)) ||
                                (session.room != null && c.transform.IsChildOf(session.room.transform))) continue;
                            if (hits[j].distance < closest) { closest = hits[j].distance; contact = j; }
                        }
                        if (contact >= 0)
                        {
                            p.transform.position += direction * Mathf.Max(0, closest - p.radius);
                            p.velocity = Vector3.Reflect(p.velocity, hits[contact].normal) * bounce;
                            p.velocity.z = 0; p.spin *= .5f;
                        }
                        else p.transform.position += displacement;
                    }
                    // The source door is deep: screen-plane spin avoids swinging long bars across the route.
                    p.transform.Rotate(0, 0, p.spin * step, Space.World);
                    p.transform.localScale = p.scale * scale;
                    pieces[i] = p;
                }
            }
        }

        public void Clear()
        {
            if (!initialized) return;
            initialized = false;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
