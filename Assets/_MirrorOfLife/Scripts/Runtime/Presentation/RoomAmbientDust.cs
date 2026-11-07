using UnityEngine;

namespace MirrorOfLife
{
    /// <summary>Room-only dust: preserve particles while menus or the mirror world pause the room.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/Presentation/Room Ambient Dust")]
    public sealed class RoomAmbientDust : MonoBehaviour
    {
        [Tooltip("The session in this room. Assigned by the scene; resolved locally when using the prefab.")]
        public GameSession session;

        [Tooltip("Pause the dust while playing in the 2D world. Its cameras always exclude the dust layer.")]
        public bool pauseInMirrorWorld = true;

        private ParticleSystem[] emitters;

        private void Awake()
        {
            emitters = GetComponentsInChildren<ParticleSystem>(true);
            if (session == null)
            {
                foreach (var root in gameObject.scene.GetRootGameObjects())
                {
                    session = root.GetComponentInChildren<GameSession>(true);
                    if (session != null) break;
                }
            }

            // Camera.CopyFrom also carries this mask into the mirror transition camera.
            int dustLayer = LayerMask.NameToLayer("RoomAtmosphere");
            if (session != null && dustLayer >= 0)
            {
                int mask = 1 << dustLayer;
                if (session.roomCamera != null) session.roomCamera.cullingMask |= mask;
                if (session.sideCamera != null) session.sideCamera.cullingMask &= ~mask;
                if (session.mirrorCamera != null) session.mirrorCamera.cullingMask &= ~mask;
            }
        }

        private void Update()
        {
            if (session == null || session.State == null) return;
            bool paused = session.MenuOpen || session.IsChangingScene ||
                (pauseInMirrorWorld && session.State.Mode == WorldMode.Side && !session.IsTransitioning);

            foreach (var emitter in emitters)
            {
                if (emitter == null || !emitter.gameObject.activeInHierarchy) continue;
                if (paused && emitter.isPlaying) emitter.Pause(false);
                else if (!paused && emitter.isPaused) emitter.Play(false);
            }
        }
    }
}
