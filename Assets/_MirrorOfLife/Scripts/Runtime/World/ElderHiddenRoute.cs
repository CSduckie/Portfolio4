using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace MirrorOfLife
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/Elder/Hidden Route")]
    public sealed class ElderHiddenRoute : MonoBehaviour
    {
        public GameSession session;
        [Tooltip("The completed book clue discovers this passage; it does not open it.")]
        public string requiredClueId = "";
        [Tooltip("Unique, stable completion ID for this passage, different from the book clue ID.")]
        public string routeId = "";
        [Tooltip("Marks or geometry shown only after the passage opens. Keep this observer outside this hierarchy.")]
        public GameObject routeRoot;
        [Tooltip("Solid walls to fade and remove. Keep them separate from the observer and revealed route root.")]
        public GameObject[] closedBlockers = Array.Empty<GameObject>();
        [Min(.1f)] public float fadeSeconds = 1.2f;
        public Color outlineColor = new Color(1f, .72f, .18f, 1f);
        public bool IsDiscovered { get; private set; }
        public bool IsFading { get; private set; }
        // Revealed means the click and fade have completed, not merely that the book was read.
        public bool IsRevealed { get; private set; }

        private GameSession subscribedSession;
        private SessionState fadingState;
        private float fadeElapsed;
        private readonly List<WallOutline> outlines = new List<WallOutline>();
        private readonly List<FadingRenderer> fadingRenderers = new List<FadingRenderer>();

        private sealed class WallOutline
        {
            public Collider collider;
            public LineRenderer line;
            public Material material;
        }
        private sealed class FadingRenderer
        {
            public Renderer renderer;
            public Material[] original, instances;
            public Color[] baseColors, colors;
            public ShadowCastingMode shadows;
        }

        private void OnEnable() { Refresh(); }
        private void Start() { Refresh(); }
        private void OnDisable() { Unsubscribe(); CancelFade(); ShowOutlines(false); }
        private void OnDestroy()
        {
            Unsubscribe(); CancelFade();
            foreach (var outline in outlines)
            {
                if (outline.line != null) Destroy(outline.line.gameObject);
                if (outline.material != null) Destroy(outline.material);
            }
            outlines.Clear();
        }

        private bool OwnSession { get { return session != null && session.State != null && session.gameObject.scene == gameObject.scene; } }
        private bool SafeRoot { get { return routeRoot != null && routeRoot.scene == gameObject.scene &&
            !transform.IsChildOf(routeRoot.transform) && (session == null || !session.transform.IsChildOf(routeRoot.transform)); } }
        private bool SafeBlocker(GameObject wall)
        {
            return wall != null && wall.scene == gameObject.scene && !transform.IsChildOf(wall.transform) &&
                (session == null || !session.transform.IsChildOf(wall.transform)) &&
                (routeRoot == null || (!wall.transform.IsChildOf(routeRoot.transform) && !routeRoot.transform.IsChildOf(wall.transform)));
        }

        public void Refresh()
        {
            BindSession();
            IsDiscovered = OwnSession && !string.IsNullOrWhiteSpace(requiredClueId) &&
                session.State.CompletedPuzzles.Contains(requiredClueId);
            IsRevealed = OwnSession && SafeRoot && !string.IsNullOrWhiteSpace(routeId) && routeId != requiredClueId &&
                session.State.CompletedPuzzles.Contains(routeId);
            if (IsFading && (!OwnSession || fadingState != session.State || !IsDiscovered || IsRevealed)) CancelFade();
            // Never hide an observer, its session, or foreign scene objects through a bad reference.
            if (SafeRoot)
            {
                routeRoot.SetActive(IsRevealed);
                if (closedBlockers != null) foreach (var wall in closedBlockers)
                    if (SafeBlocker(wall)) wall.SetActive(!IsRevealed);
            }
            ShowOutlines(isActiveAndEnabled && SafeRoot && IsDiscovered && !IsRevealed && session.State.Mode == WorldMode.Side);
        }

        private void Update()
        {
            // Input handlers for the mouse ramp run earlier and own their entire drag/release frame.
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                TryReveal(session, Mouse.current.position.ReadValue());
            AdvanceFade(Time.deltaTime);
            ShowOutlines(isActiveAndEnabled && SafeRoot && IsDiscovered && !IsRevealed && OwnSession && session.State.Mode == WorldMode.Side);
        }

        private bool CanOperate(GameSession actor)
        {
            return isActiveAndEnabled && actor == session && OwnSession && session.State.Age == LifeAge.Elder &&
                session.State.Mode == WorldMode.Side && session.SideInputActive && SafeRoot;
        }
        private static bool ConflictingShortcut()
        {
            var keys = Keyboard.current;
            return keys != null && (keys.escapeKey.wasPressedThisFrame || keys.tabKey.wasPressedThisFrame ||
                keys.rKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame || keys.cKey.wasPressedThisFrame);
        }

        /// <summary>Begin a discovered passage's fade only when the current Side camera really hits its solid wall.</summary>
        public bool TryReveal(GameSession actor, Vector2 screenPosition)
        {
            Refresh();
            if (!CanOperate(actor) || !IsDiscovered || IsRevealed || IsFading ||
                string.IsNullOrWhiteSpace(routeId) || routeId == requiredClueId || closedBlockers == null ||
                ConflictingShortcut() || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) return false;
            var camera = session.sideCamera;
            if (camera == null || !camera.isActiveAndEnabled || camera.gameObject.scene != gameObject.scene ||
                float.IsNaN(screenPosition.x) || float.IsInfinity(screenPosition.x) ||
                float.IsNaN(screenPosition.y) || float.IsInfinity(screenPosition.y) || !camera.pixelRect.Contains(screenPosition)) return false;
            RaycastHit hit;
            if (!Physics.Raycast(camera.ScreenPointToRay(screenPosition), out hit, camera.farClipPlane,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                (camera.cullingMask & (1 << hit.collider.gameObject.layer)) == 0 ||
                hit.collider.GetComponentInParent<AdultDraggableBlock>() != null) return false;
            bool matches = false;
            foreach (var wall in closedBlockers)
            {
                if (!SafeBlocker(wall)) return false;
                if (hit.collider.transform.IsChildOf(wall.transform)) matches = true;
            }
            if (!matches) return false;
            CaptureMaterials();
            fadeElapsed = 0f; fadingState = session.State; IsFading = true;
            session.Tell("The marked wall is fading. Wait until the passage clears.");
            return true;
        }

        // Side time only: pausing, returning to the room, and placement operations retain the solid wall.
        private void AdvanceFade(float seconds)
        {
            if (!IsFading) return;
            if (!OwnSession || fadingState != session.State || !IsDiscovered) { CancelFade(); Refresh(); return; }
            if (!CanOperate(session)) return;
            fadeElapsed += Mathf.Max(0f, seconds);
            float duration = float.IsNaN(fadeSeconds) || float.IsInfinity(fadeSeconds) ? 1.2f : Mathf.Max(.1f, fadeSeconds);
            float fraction = Mathf.Clamp01(fadeElapsed / duration);
            foreach (var entry in fadingRenderers)
                for (int i = 0; i < entry.instances.Length; i++)
                {
                    var material = entry.instances[i];
                    if (material == null) continue;
                    if (material.HasProperty("_BaseColor")) { var color = entry.baseColors[i]; color.a *= 1f - fraction; material.SetColor("_BaseColor", color); }
                    if (material.HasProperty("_Color")) { var color = entry.colors[i]; color.a *= 1f - fraction; material.SetColor("_Color", color); }
                }
            if (fraction < 1f) return;
            bool changed = session.State.CompletedPuzzles.Add(routeId);
            CancelFade(); Refresh();
            if (changed) { session.Tell("The hidden passage is open."); session.Notify(); }
        }

        private void CaptureMaterials()
        {
            var seen = new HashSet<Renderer>();
            foreach (var wall in closedBlockers)
                foreach (var renderer in wall.GetComponentsInChildren<Renderer>(true))
                {
                    if (!seen.Add(renderer)) continue;
                    var original = renderer.sharedMaterials;
                    var entry = new FadingRenderer { renderer = renderer, original = original,
                        instances = new Material[original.Length], baseColors = new Color[original.Length],
                        colors = new Color[original.Length], shadows = renderer.shadowCastingMode };
                    for (int i = 0; i < original.Length; i++)
                    {
                        if (original[i] == null) continue;
                        var material = entry.instances[i] = new Material(original[i]);
                        if (material.HasProperty("_BaseColor")) entry.baseColors[i] = material.GetColor("_BaseColor");
                        if (material.HasProperty("_Color")) entry.colors[i] = material.GetColor("_Color");
                        ConfigureTransparent(material);
                    }
                    renderer.sharedMaterials = entry.instances;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    fadingRenderers.Add(entry);
                }
        }

        private static void ConfigureTransparent(Material material)
        {
            SetFloat(material, "_Surface", 1f); SetFloat(material, "_Blend", 0f); SetFloat(material, "_Mode", 2f);
            SetFloat(material, "_AlphaClip", 0f); SetFloat(material, "_AlphaToMask", 0f);
            SetFloat(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
            SetFloat(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            SetFloat(material, "_SrcBlendAlpha", (float)BlendMode.One);
            SetFloat(material, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            SetFloat(material, "_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_ALPHAMODULATE_ON");
        }
        private static void SetFloat(Material material, string property, float value)
        { if (material.HasProperty(property)) material.SetFloat(property, value); }

        private void CancelFade()
        {
            IsFading = false; fadingState = null; fadeElapsed = 0;
            foreach (var entry in fadingRenderers)
            {
                if (entry.renderer != null)
                { entry.renderer.sharedMaterials = entry.original; entry.renderer.shadowCastingMode = entry.shadows; }
                foreach (var material in entry.instances) if (material != null) Destroy(material);
            }
            fadingRenderers.Clear();
        }

        private void ShowOutlines(bool visible)
        {
            if (visible && closedBlockers != null)
                foreach (var wall in closedBlockers)
                {
                    if (!SafeBlocker(wall)) continue;
                    foreach (var collider in wall.GetComponentsInChildren<Collider>(true))
                    {
                        if (collider.isTrigger || outlines.Exists(value => value.collider == collider)) continue;
                        Material material;
                        var line = AdultPlacementGeometry.MakeOutline("Discovered passage outline", transform, out material);
                        outlines.Add(new WallOutline { collider = collider, line = line, material = material });
                    }
                }
            foreach (var outline in outlines)
            {
                if (outline.line == null) continue;
                bool show = visible && outline.collider != null && outline.collider.enabled && outline.collider.gameObject.activeInHierarchy;
                outline.line.enabled = show;
                if (!show) continue;
                var box = outline.collider as BoxCollider;
                if (box != null) AdultPlacementGeometry.Draw(outline.line, box, box.transform.position, box.transform.rotation, outlineColor);
                else
                {
                    var bounds = outline.collider.bounds;
                    var lo = bounds.min; var hi = bounds.max;
                    outline.line.positionCount = 5;
                    outline.line.SetPositions(new[] { new Vector3(lo.x, lo.y, lo.z - .025f), new Vector3(lo.x, hi.y, lo.z - .025f),
                        new Vector3(hi.x, hi.y, lo.z - .025f), new Vector3(hi.x, lo.y, lo.z - .025f), new Vector3(lo.x, lo.y, lo.z - .025f) });
                    outline.line.startColor = outline.line.endColor = outlineColor;
                }
            }
        }

        private void BindSession()
        {
            var next = isActiveAndEnabled && OwnSession ? session : null;
            if (subscribedSession == next) return;
            Unsubscribe(); subscribedSession = next;
            if (subscribedSession != null) subscribedSession.Changed += Refresh;
        }
        private void Unsubscribe()
        {
            if (subscribedSession != null) subscribedSession.Changed -= Refresh;
            subscribedSession = null;
        }
    }
}
