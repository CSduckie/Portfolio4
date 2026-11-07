using System;
using UnityEngine;

namespace MirrorOfLife
{
    [DisallowMultipleComponent, RequireComponent(typeof(LockedDoor))]
    public sealed class LockedDoorFade : MonoBehaviour
    {
        [Min(.01f)] public float fadeSeconds = .9f;
        [Tooltip("Opaque door materials, paired by index with their transparent equivalents.")]
        public Material[] opaqueMaterials;
        public Material[] fadeMaterials;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        LockedDoor door;
        Material[] instances;
        Color[] colors;
        float elapsed;

        internal void Apply(LockedDoor owner, bool opening)
        {
            door = owner;
            if (owner.IsOpen && instances != null) return;
            if (opening && BeginFade()) return;
            Finish();
        }

        bool BeginFade()
        {
            if (opaqueMaterials == null || fadeMaterials == null || opaqueMaterials.Length == 0 ||
                opaqueMaterials.Length != fadeMaterials.Length) return false;
            for (int i = 0; i < opaqueMaterials.Length; i++)
                if (opaqueMaterials[i] == null || fadeMaterials[i] == null || !fadeMaterials[i].HasProperty(BaseColor)) return false;

            // Each door controls only its own copies, even when both switches are used at once.
            instances = new Material[fadeMaterials.Length];
            colors = new Color[instances.Length];
            for (int i = 0; i < instances.Length; i++)
            {
                instances[i] = new Material(fadeMaterials[i]) { hideFlags = HideFlags.DontSave };
                colors[i] = instances[i].GetColor(BaseColor);
            }
            ReplaceSlots(opaqueMaterials, instances);
            elapsed = 0f;
            return true;
        }

        void Update()
        {
            if (instances == null) return;
            if (door.session != null && (door.session.State == null || !door.session.SideRunning)) return;
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(.01f, fadeSeconds));
            if (progress >= 1f) { Finish(); return; }
            float opacity = 1f - Mathf.SmoothStep(0f, 1f, progress);
            for (int i = 0; i < instances.Length; i++)
            {
                Color tint = colors[i];
                tint.a *= opacity;
                instances[i].SetColor(BaseColor, tint);
            }
        }

        void ReplaceSlots(Material[] from, Material[] to)
        {
            foreach (var visual in door.closedVisuals)
            {
                if (visual == null) continue;
                var slots = visual.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    int index = Array.IndexOf(from, slots[i]);
                    if (index >= 0) slots[i] = to[index];
                }
                visual.sharedMaterials = slots;
            }
        }

        void Finish()
        {
            if (door != null)
            {
                foreach (var visual in door.closedVisuals)
                    if (visual != null) visual.enabled = !door.IsOpen;
                if (instances != null) ReplaceSlots(instances, opaqueMaterials);
            }
            if (instances == null) return;
            foreach (var material in instances) Destroy(material);
            instances = null;
            colors = null;
        }

        void OnDisable() { if (instances != null) Finish(); }
    }
}
