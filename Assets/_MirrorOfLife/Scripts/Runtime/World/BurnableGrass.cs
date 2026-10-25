using System;
using UnityEngine;

namespace MirrorOfLife
{
    [DefaultExecutionOrder(-5)]
    [RequireComponent(typeof(BoxCollider))]
    [AddComponentMenu("Mirror Of Life/World/Burnable Grass")]
    public sealed class BurnableGrass : SideInteractable
    {
        public string itemId = "lighter";
        [Tooltip("Trigger volume containing the player's centre while the updraft is active. May be a separate child box.")]
        public BoxCollider updraftVolume;
        [Min(.05f)] public float duration = 8f;
        [Min(0f)] public float liftSpeed = 6f;
        public bool reusable = true;
        [Min(0f)] public float cooldown = 2f;
        [Tooltip("Optional non-solid flames/wind visuals, enabled only while burning. No materials or effects are created automatically.")]
        public GameObject[] burningVisuals = Array.Empty<GameObject>();
        public float RemainingSeconds { get; private set; }
        public float CooldownRemaining { get; private set; }
        public bool IsBurning { get { return RemainingSeconds > 0f; } }
        public bool HasBurned { get; private set; }
        private bool visualsInitialized, visualsActive, visualsRunning;

        public BurnableGrass() { ageMask = 2; displayName = "Light grass pile"; }
        private void Reset()
        {
            ConfigureVolumes();
            if (updraftVolume != null)
            { updraftVolume.center = new Vector3(0, 4, 0); updraftVolume.size = new Vector3(3, 8, 2); }
        }
        private void Awake() { ConfigureVolumes(); RefreshVisuals(); }
        private void OnValidate() { ConfigureVolumes(); }
        private void ConfigureVolumes()
        {
            var local = GetComponent<BoxCollider>();
            if (local != null) local.isTrigger = true;
            if (updraftVolume == null) updraftVolume = local;
            if (updraftVolume != null) updraftVolume.isTrigger = true;
        }
        public bool ContainsPlayer()
        {
            var user = ResolveSession(null);
            if (!isActiveAndEnabled || user == null || user.side == null || updraftVolume == null ||
                !updraftVolume.enabled || !updraftVolume.gameObject.activeInHierarchy) return false;
            var actor = user.side.GetComponent<CharacterController>();
            if (actor == null || !actor.enabled) return false;
            Vector3 local = updraftVolume.transform.InverseTransformPoint(actor.bounds.center) - updraftVolume.center;
            Vector3 half = updraftVolume.size * .5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }
        public override string GetPrompt(GameSession user)
        {
            if (IsBurning) return "Updraft active / " + RemainingSeconds.ToString("0.0") + "s";
            if (HasBurned && !reusable) return "Grass pile burned out";
            if (CooldownRemaining > 0) return "Grass pile cooling / " + CooldownRemaining.ToString("0.0") + "s";
            user = ResolveSession(user);
            return user != null && user.State != null && !string.IsNullOrWhiteSpace(itemId) && user.State.CanUse(itemId)
                ? "E / Light grass pile — ride the updraft" : "E / Light grass pile — bring the lighter";
        }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            if (user == null || !CanInteract(user) || IsBurning) return false;
            if (HasBurned && !reusable)
            { user.Tell("This grass pile has burned out."); return false; }
            if (CooldownRemaining > 0)
            { user.Tell("Wait for the grass pile to cool before lighting it again."); return false; }
            if (string.IsNullOrWhiteSpace(itemId) || !user.State.CanUse(itemId))
            { user.Tell("Bring the lighter from the room to light this grass pile."); return false; }
            ConfigureVolumes();
            if (updraftVolume == null || !updraftVolume.enabled || !updraftVolume.gameObject.activeInHierarchy)
            { user.Tell("This grass pile has no active updraft volume."); return false; }
            RemainingSeconds = Mathf.Max(.05f, duration);
            CooldownRemaining = 0; HasBurned = true;
            RefreshVisuals();
            user.Notify();
            user.Tell("Grass lit. Step into the updraft; it lasts " + RemainingSeconds.ToString("0.0") + " seconds. The lighter stays with you.");
            return true;
        }
        private void Update() { Tick(Time.deltaTime); }
        public void Tick(float dt)
        {
            var user = ResolveSession(null);
            if (!isActiveAndEnabled || user == null || user.State == null || !user.SideRunning ||
                dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt))
            { RefreshVisuals(); return; }
            if (IsBurning)
            {
                float burningTime = Mathf.Min(RemainingSeconds, dt);
                RemainingSeconds = Mathf.Max(0, RemainingSeconds - burningTime);
                if (IsBurning)
                {
                    if (ContainsPlayer() && liftSpeed > 0) user.side.ApplyUpdraft(liftSpeed);
                }
                else CooldownRemaining = Mathf.Max(0, cooldown - (dt - burningTime));
            }
            else CooldownRemaining = Mathf.Max(0, CooldownRemaining - dt);
            RefreshVisuals();
        }
        public void ResetEffect()
        {
            RemainingSeconds = 0; CooldownRemaining = 0; HasBurned = false;
            visualsInitialized = false;
            ConfigureVolumes(); RefreshVisuals();
        }
        private void RefreshVisuals()
        {
            bool active = isActiveAndEnabled && IsBurning;
            bool running = active && session != null && session.State != null && session.SideRunning;
            if (visualsInitialized && active == visualsActive && running == visualsRunning) return;
            visualsInitialized = true; visualsActive = active; visualsRunning = running;
            if (burningVisuals == null) return;
            foreach (var visual in burningVisuals)
            {
                // An incorrect visual reference must never disable this component or its parents.
                if (visual == null || transform.IsChildOf(visual.transform)) continue;
                visual.SetActive(active);
                if (!active) continue;
                foreach (var particles in visual.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (running) particles.Play(false);
                    else particles.Pause(false);
                }
            }
        }
        private void OnDisable() { ResetEffect(); }
    }
}
