using UnityEngine;

namespace MirrorOfLife
{
    // The physical book uses the normal block lifecycle; only its shadow magnification differs.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CarryableBlock))]
    public sealed class BookProjectionSource : MonoBehaviour
    {
        [Tooltip("Magnification along the book's local axes, applied before its current rotation.")]
        public Vector3 projectionScale = Vector3.one;
        [Min(.001f)] public float worldUnitsPerSourceUnit = 2.962963f;
        [Min(.1f)] public float previewOrthographicSize = 12.5f;
        [Tooltip("Fixed placement plane distance in front of the mirror. Books move only across this plane.")]
        [Min(.1f)] public float placementMirrorDistance = 1.5f;
        [Tooltip("Inset from each mirror edge for the book centre, as a fraction of the mirror size. Zero leaves aiming unrestricted.")]
        [Range(0f, .45f)] public float placementEdgeInset;
        public bool storeInMirror = true;
        [Tooltip("Optional low-detail projection mesh. Leave empty to use every active child mesh.")]
        public MeshFilter projectionShape;
        public string BlockId { get { return GetComponent<CarryableBlock>().blockId; } }
    }
}
