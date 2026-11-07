using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MirrorOfLife
{
    /// <summary>A selected childhood prop's silhouette, rendered only into its own room camera.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LabInteractable))]
    public sealed class ChildhoodRoomHighlight : MonoBehaviour
    {
        public GameSession session;
        public Shader outlineShader;
        [Range(1f, 1.5f)] public float widthPixels = 1.25f;
        [Tooltip("Explicit opt-in for furniture in the formal Level03 adult room.")]
        public bool includeAdultRoom;
        [Tooltip("Explicit opt-in for props in the formal Level02 student room.")]
        public bool includeStudentRoom;
        [Tooltip("Explicit opt-in for a copied childhood test scene; formal scenes keep their existing rules.")]
        public bool includeChildhoodTestScene;
        [Tooltip("Explicit opt-in for a copied student test scene; formal scenes keep their existing rules.")]
        public bool includeStudentTestScene;
        [Tooltip("Explicit opt-in for a copied adult test scene; formal scenes keep their existing rules.")]
        public bool includeAdultTestScene;
        [Tooltip("Explicit opt-in for Level4WallProjectionTestScene only; formal elder scenes keep their existing rules.")]
        public bool includeElderTestScene;
        [Tooltip("Select both doors of this AnimatedRoomFurniture pair. Enable on both doors; drawers and other props stay independent.")]
        public bool highlightPairedDoor;
        [Tooltip("Visible contents that should not receive the container's interaction outline.")]
        public Renderer[] excludedRenderers = System.Array.Empty<Renderer>();
        private bool selected;
        private ChildhoodRoomHighlight selectedPartner;
        private LabInteractable prop;
        private Material material;
        private MaterialPropertyBlock properties;
        private readonly List<Part> parts = new List<Part>();
        private readonly Dictionary<Mesh, Mesh> meshes = new Dictionary<Mesh, Mesh>();
        private static readonly int WidthId = Shader.PropertyToID("_OutlineWidth");

        private sealed class Part
        {
            public MeshFilter filter;
            public Renderer renderer;
            public Mesh source, outline;
        }

        public bool OwnsHighlight
        {
            get
            {
                if (!isActiveAndEnabled || session == null || session.State == null ||
                    gameObject.scene != session.gameObject.scene) return false;
                return (session.State.Age == LifeAge.Child && (gameObject.scene.name == "Level1TestScene" || includeChildhoodTestScene)) ||
                    (includeStudentRoom && session.State.Age == LifeAge.Student && (gameObject.scene.name == "Level02" || includeStudentTestScene)) ||
                    (includeAdultRoom && session.State.Age == LifeAge.Adult && (gameObject.scene.name == "Level03" || includeAdultTestScene)) ||
                    (includeElderTestScene && session.State.Age == LifeAge.Elder && gameObject.scene.name == "Level4WallProjectionTestScene");
            }
        }
        public bool IsSelected { get { return selected && OwnsHighlight && session.RoomInputActive; } }

        public void SetSelected(bool value)
        {
            ClearSelectionWithPartner();
            SetLocalSelection(value);
            if (!selected) return;
            var partner = ResolvePairedHighlight();
            if (partner == null) return;
            partner.ClearSelectionWithPartner();
            selectedPartner = partner;
            partner.selectedPartner = this;
            // Do not call SetSelected recursively: each component owns its mesh copy.
            partner.SetLocalSelection(true);
        }

        private void SetLocalSelection(bool value)
        {
            selected = value && OwnsHighlight;
            if (selected && parts.Count == 0) PrepareMeshes();
        }

        private void ClearSelectionWithPartner()
        {
            selected = false;
            var previous = selectedPartner;
            selectedPartner = null;
            if (previous != null && previous.selectedPartner == this)
            {
                previous.selectedPartner = null;
                previous.selected = false;
            }
        }

        private ChildhoodRoomHighlight ResolvePairedHighlight()
        {
            if (!highlightPairedDoor || !OwnsHighlight || !session.RoomInputActive) return null;
            var furniture = GetComponent<AnimatedRoomFurniture>();
            if (furniture == null || !furniture.isActiveAndEnabled) return null;
            var other = furniture.pairedDoor;
            if (other == null || other == furniture || !other.isActiveAndEnabled || other.pairedDoor != furniture ||
                furniture.cabinetRoot == null || other.cabinetRoot != furniture.cabinetRoot ||
                !furniture.transform.IsChildOf(furniture.cabinetRoot) || !other.transform.IsChildOf(furniture.cabinetRoot)) return null;
            bool oppositeRoles =
                (furniture.doorRole == ChildhoodCabinetDoor.WardrobeLeft && other.doorRole == ChildhoodCabinetDoor.WardrobeRight) ||
                (furniture.doorRole == ChildhoodCabinetDoor.WardrobeRight && other.doorRole == ChildhoodCabinetDoor.WardrobeLeft) ||
                (furniture.doorRole == ChildhoodCabinetDoor.ToyCabinetLeft && other.doorRole == ChildhoodCabinetDoor.ToyCabinetRight) ||
                (furniture.doorRole == ChildhoodCabinetDoor.ToyCabinetRight && other.doorRole == ChildhoodCabinetDoor.ToyCabinetLeft);
            if (!oppositeRoles) return null;
            if (prop == null) prop = GetComponent<LabInteractable>();
            var otherProp = other.GetComponent<LabInteractable>();
            var partner = other.GetComponent<ChildhoodRoomHighlight>();
            if (prop == null || prop.session != session || !prop.AgeAllowed || otherProp == null ||
                otherProp.session != session || !otherProp.AgeAllowed || partner == null ||
                !partner.highlightPairedDoor || partner.session != session || !partner.OwnsHighlight) return null;
            return partner;
        }

        private void LateUpdate()
        {
            if (selectedPartner != null && ResolvePairedHighlight() != selectedPartner) ClearSelectionWithPartner();
            if (!IsSelected || session.roomCamera == null || !session.roomCamera.isActiveAndEnabled) return;
            if (prop == null) prop = GetComponent<LabInteractable>();
            if (prop == null || prop.session != session || !prop.AgeAllowed || prop.IsHeld) return;
            if (material == null)
            {
                if (outlineShader == null || !outlineShader.isSupported) return;
                material = new Material(outlineShader) { name = "Childhood selected white silhouette", hideFlags = HideFlags.HideAndDontSave };
                properties = new MaterialPropertyBlock();
            }
            properties.SetFloat(WidthId, Mathf.Clamp(widthPixels, 1f, 1.5f));
            foreach (var part in parts)
            {
                if (part.filter == null || part.renderer == null || !part.renderer.enabled ||
                    !part.renderer.gameObject.activeInHierarchy || part.filter.sharedMesh != part.source) continue;
                for (int submesh = 0; submesh < part.outline.subMeshCount; submesh++)
                    Graphics.DrawMesh(part.outline, part.filter.transform.localToWorldMatrix, material,
                        part.filter.gameObject.layer, session.roomCamera, submesh, properties,
                        ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
            }
        }

        private void PrepareMeshes()
        {
            if (prop == null) prop = GetComponent<LabInteractable>();
            foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
            {
                var source = filter.sharedMesh;
                var renderer = filter.GetComponent<Renderer>();
                if (source == null || renderer == null || filter.GetComponentInParent<LabInteractable>() != prop ||
                    (excludedRenderers != null && System.Array.IndexOf(excludedRenderers, renderer) >= 0)) continue;
                if (!meshes.TryGetValue(source, out var outline))
                {
                    // Reuse source topology. Weld only the copied normals, avoiding gaps at low-poly hard edges.
                    // No source mesh/material or collider is altered.
                    if (!source.isReadable) continue;
                    outline = Instantiate(source);
                    outline.name = source.name + " (childhood outline)";
                    outline.hideFlags = HideFlags.HideAndDontSave;
                    var positions = outline.vertices;
                    var normals = outline.normals;
                    if (normals.Length != positions.Length) { outline.RecalculateNormals(); normals = outline.normals; }
                    var sums = new Dictionary<Vector3, Vector3>();
                    for (int i = 0; i < positions.Length; i++)
                    {
                        sums.TryGetValue(positions[i], out var sum);
                        sums[positions[i]] = sum + normals[i];
                    }
                    for (int i = 0; i < normals.Length; i++) normals[i] = sums[positions[i]].normalized;
                    outline.normals = normals;
                    // The visual extrusion is small, but keep frustum culling from trimming the expanded silhouette.
                    var bounds = outline.bounds; bounds.Expand(.1f); outline.bounds = bounds;
                    meshes.Add(source, outline);
                }
                parts.Add(new Part { filter = filter, renderer = renderer, source = source, outline = outline });
            }
        }

        private void OnDisable() { ClearSelectionWithPartner(); }
        private void OnDestroy()
        {
            if (material != null) Destroy(material);
            foreach (var mesh in meshes.Values) if (mesh != null) Destroy(mesh);
            meshes.Clear(); parts.Clear();
        }
    }
}
