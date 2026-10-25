using UnityEngine;

namespace MirrorOfLife
{
    /// <summary>Offsets background artwork after the playable and mirror camera poses are synchronized.</summary>
    [DefaultExecutionOrder(15000)]
    [DisallowMultipleComponent]
    public sealed class ChildTownParallaxLayer : MonoBehaviour
    {
        public Transform cameraTransform;
        [Tooltip("Camera displacement followed on each world axis: 0 stays in the world; 1 stays on screen.")]
        public Vector2 followFactor = new Vector2(.35f, .15f);
        public Vector3 referenceCameraPosition = new Vector3(186f, 3.2f, 20f);
        public Vector3 referenceWorldPosition = Vector3.zero;

        private void LateUpdate() { ApplyParallax(); }

        public void ApplyParallax()
        {
            if (cameraTransform == null) return;
            Vector3 cameraDelta = cameraTransform.position - referenceCameraPosition;
            Vector3 position = transform.position;
            position.x = referenceWorldPosition.x + cameraDelta.x * Mathf.Clamp01(followFactor.x);
            position.y = referenceWorldPosition.y + cameraDelta.y * Mathf.Clamp01(followFactor.y);
            // Keep authored depth; calculate X/Y from their reference instead of accumulating offsets.
            transform.position = position;
        }
    }
}
