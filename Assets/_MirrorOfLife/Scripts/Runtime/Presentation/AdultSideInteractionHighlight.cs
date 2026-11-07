using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MirrorOfLife
{
    // Visual feedback for the existing E selection and eligible mouse pick.
    // This component never selects a different gameplay target or starts an interaction.
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class AdultSideInteractionHighlight : MonoBehaviour
    {
        public GameSession session;
        public Shader outlineShader;
        [Range(1f, 1.5f)] public float widthPixels = 1.25f;
        [Tooltip("Explicit opt-in for a copied adult test scene; formal scenes keep their existing rules.")]
        public bool includeAdultTestScene;
        [Tooltip("Explicit opt-in for Level4WallProjectionTestScene only; formal elder scenes keep their existing rules.")]
        public bool includeElderTestScene;
        public SideInteractable SelectedInteraction { get; private set; }
        public AdultDraggableBlock HoveredBlock { get; private set; }
        public int VisibleMeshCount { get; private set; }
        private Material material;
        private MaterialPropertyBlock properties;
        private readonly Dictionary<Component, List<Part>> targets = new Dictionary<Component, List<Part>>();
        private readonly Dictionary<Mesh, Mesh> meshes = new Dictionary<Mesh, Mesh>();
        private static readonly int WidthId = Shader.PropertyToID("_OutlineWidth");
        private sealed class Part { public MeshFilter filter; public Renderer renderer; public Mesh source, outline; }

        public bool Active
        {
            get { return isActiveAndEnabled && session != null && session.State != null &&
                gameObject.scene == session.gameObject.scene &&
                ((session.State.Age == LifeAge.Adult && (gameObject.scene.name == "Level03" || includeAdultTestScene)) ||
                 (includeElderTestScene && session.State.Age == LifeAge.Elder && gameObject.scene.name == "Level4WallProjectionTestScene")) &&
                session.State.Mode == WorldMode.Side &&
                session.SideInputActive && session.sideCamera != null && session.sideCamera.isActiveAndEnabled; }
        }
        public void RefreshSelection()
        {
            SelectedInteraction = null; HoveredBlock = null; VisibleMeshCount = 0;
            if (!Active) return;
            if (session.sideInteractor != null && session.sideInteractor.isActiveAndEnabled)
            {
                var target = session.sideInteractor.CurrentTarget;
                if (target != null && target.gameObject.scene == session.gameObject.scene && target.CanInteract(session)) SelectedInteraction = target;
            }
            AdultDraggableBlock hovered;
            if (session.adultMouse != null && session.adultMouse.TryGetHoveredBlock(out hovered)) HoveredBlock = hovered;
        }
        private void LateUpdate()
        {
            RefreshSelection();
            if (!Active || (SelectedInteraction == null && HoveredBlock == null)) return;
            if (material == null)
            {
                if (outlineShader == null || !outlineShader.isSupported) return;
                material = new Material(outlineShader) { name = "Adult selected white silhouette", hideFlags = HideFlags.HideAndDontSave };
                properties = new MaterialPropertyBlock();
            }
            properties.SetFloat(WidthId, Mathf.Clamp(widthPixels, 1f, 1.5f));
            Draw(SelectedInteraction);
            int beforeHover = VisibleMeshCount;
            Draw(HoveredBlock);
            // Do not hide the blue availability box unless this frame actually
            // submitted a visible white silhouette for the same hovered source.
            if (HoveredBlock != null && VisibleMeshCount > beforeHover)
                HoveredBlock.SuppressAvailabilityOutlineForFrame();
        }
        private void Draw(Component target)
        {
            if (target == null) return;
            List<Part> parts;
            if (!targets.TryGetValue(target, out parts)) { parts = Prepare(target); targets.Add(target, parts); }
            foreach (var part in parts)
            {
                if (part.filter == null || part.renderer == null || !part.renderer.enabled ||
                    !part.renderer.gameObject.activeInHierarchy || part.filter.sharedMesh != part.source) continue;
                VisibleMeshCount++;
                DrawCamera(part, session.sideCamera);
                if (session.mirrorCamera != session.sideCamera) DrawCamera(part, session.mirrorCamera);
            }
        }
        private void DrawCamera(Part part, Camera camera)
        {
            if (camera == null || !camera.isActiveAndEnabled) return;
            for (int submesh = 0; submesh < part.outline.subMeshCount; submesh++)
                Graphics.DrawMesh(part.outline, part.filter.transform.localToWorldMatrix, material,
                    part.filter.gameObject.layer, camera, submesh, properties,
                    ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
        }
        private List<Part> Prepare(Component target)
        {
            var parts = new List<Part>();
            foreach (var filter in target.GetComponentsInChildren<MeshFilter>(true))
            {
                var source = filter.sharedMesh; var renderer = filter.GetComponent<Renderer>();
                if (source == null || renderer == null || !source.isReadable) continue;
                if (target is SideInteractable && filter.GetComponentInParent<SideInteractable>() != target) continue;
                if (target is AdultDraggableBlock && filter.GetComponentInParent<AdultDraggableBlock>() != target) continue;
                Mesh outline;
                if (!meshes.TryGetValue(source, out outline))
                {
                    outline = Instantiate(source); outline.name = source.name + " (adult outline)";
                    outline.hideFlags = HideFlags.HideAndDontSave;
                    var vertices = outline.vertices; var normals = outline.normals;
                    if (normals.Length != vertices.Length) { outline.RecalculateNormals(); normals = outline.normals; }
                    var sums = new Dictionary<Vector3, Vector3>();
                    for (int i = 0; i < vertices.Length; i++) { Vector3 sum; sums.TryGetValue(vertices[i], out sum); sums[vertices[i]] = sum + normals[i]; }
                    for (int i = 0; i < normals.Length; i++) normals[i] = sums[vertices[i]].normalized;
                    outline.normals = normals;
                    var bounds = outline.bounds; bounds.Expand(.1f); outline.bounds = bounds;
                    meshes.Add(source, outline);
                }
                parts.Add(new Part { filter = filter, renderer = renderer, source = source, outline = outline });
            }
            return parts;
        }
        private void OnDisable() { SelectedInteraction = null; HoveredBlock = null; VisibleMeshCount = 0; }
        private void OnDestroy()
        {
            if (material != null) Destroy(material);
            foreach (var mesh in meshes.Values) if (mesh != null) Destroy(mesh);
            meshes.Clear(); targets.Clear();
        }
    }
}
