using Unity.Cinemachine;
using UnityEngine;

namespace MirrorOfLife
{
    /// <summary>Confines this scene's orthographic side view without changing its lens or follow target.</summary>
    [DisallowMultipleComponent]
    public sealed class ChildTownCameraBounds : CinemachineExtension
    {
        public Camera outputCamera;
        public Vector2 horizontalBounds = new Vector2(168f, 284f);

        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }

        public float ClampCenterX(float center, float halfWidth)
        {
            if (!Finite(center) || !Finite(halfWidth) ||
                !Finite(horizontalBounds.x) || !Finite(horizontalBounds.y)) return center;

            halfWidth = Mathf.Max(0f, halfWidth);
            float minimum = horizontalBounds.x + halfWidth;
            float maximum = horizontalBounds.y - halfWidth;
            if (minimum > maximum) return (horizontalBounds.x + horizontalBounds.y) * .5f;
            return Mathf.Clamp(center, minimum, maximum);
        }

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
            CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            // Cinemachine can evaluate its pipeline in Edit Mode; leave the authored camera pose untouched.
            if (!Application.isPlaying || stage != CinemachineCore.Stage.Finalize ||
                !state.Lens.Orthographic || outputCamera == null) return;

            float aspect = outputCamera.aspect;
            float halfHeight = state.Lens.OrthographicSize;
            if (!Finite(aspect) || aspect <= 0f || !Finite(halfHeight) || halfHeight <= 0f) return;

            float halfWidth = halfHeight * aspect;
            float center = state.GetFinalPosition().x;
            if (!Finite(halfWidth) || !Finite(center)) return;

            state.PositionCorrection.x += ClampCenterX(center, halfWidth) - center;
        }
    }
}
