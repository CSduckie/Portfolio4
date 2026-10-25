using UnityEngine;
namespace MirrorOfLife
{
    [CreateAssetMenu(menuName = "Mirror of Life/Game Tuning")]
    public sealed class GameTuning : ScriptableObject
    {
        public AgeProfile[] ages;
        [Header("3D exploration - independent of age movement restrictions")]
        [Min(0.1f)] public float roomMoveSpeed=4f;
        [Min(0.01f)] public float mouseSensitivity=0.12f;
        [Min(1f)] public float interactionDistance=3.5f;
        [Header("Mirror image unfolds into the world")]
        [Tooltip("Time to align the view to the mirror on entry.")]
        [Min(0.01f)] public float mirrorAlignSeconds=0.32f;
        [Tooltip("Time for the live mirror image to expand / contract.")]
        [Min(0.01f)] public float mirrorTravelSeconds=0.62f;
        [Tooltip("Brief full-screen image hold before handing control back.")]
        [Min(0.01f)] public float mirrorRevealSeconds=0.12f;
        [Tooltip("Minimum alignment distance. Automatically increased to fit the full mirror.")]
        [Min(0.4f)] public float mirrorStandOff=3.8f;
        [Header("Scene change / player-centred iris")]
        public StageSceneTransition stageTransitionPrefab;
        [Tooltip("Seconds for the black iris to close around the outgoing player.")]
        [Min(.01f)] public float stageCloseSeconds=.55f;
        [Tooltip("Minimum full-black hold before loading. Loading stays covered until the new player and camera are ready.")]
        [Min(.01f)] public float stageBlackSeconds=.12f;
        [Tooltip("Seconds to reveal the destination around its player.")]
        [Min(.01f)] public float stageOpenSeconds=.7f;
        [Header("Held-object orthographic projection")]
        public Vector3 carryOffset=new Vector3(0.65f,-0.9f,1.6f);
        [Tooltip("Held rotation speed in degrees per second. Q/Z: Z, T/G: X, F/H: Y.")]
        [Min(1f)] public float heldRotationDegreesPerSecond=90f;
        [Header("Suspended placement - prototype values")]
        [Min(0.2f)] public float placementDistance=2.5f;
        [Min(0.1f)] public float placementMinDistance=0.6f;
        [Min(0.2f)] public float placementMaxDistance=5.5f;
        [Min(0.01f)] public float placementScrollSpeed=0.25f;
        [Min(0.5f)] public float projectionMaxDistance=6f;
        [Min(0.1f)] public float projectionDepth=0.6f;

        [Header("Simulation")]
        [Min(0.1f)] public float gravity=22f;
        [Tooltip("Maximum tiny grounded seam height in metres. Airborne movement and unaided elders do not auto step.")]
        [Range(0.001f,0.125f)] public float groundSeamHeight=0.05f;
        public float outOfBoundsY=-8f;
        public bool pauseSideWorldInRoom=true;
        [Header("Acceptance scene only")]
        public bool showDiagnostics=true;
        public AgeProfile Profile(LifeAge age) { return ages[(int)age]; }
    }
}
