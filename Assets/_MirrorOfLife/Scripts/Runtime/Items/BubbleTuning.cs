using UnityEngine;
namespace MirrorOfLife
{
    [CreateAssetMenu(menuName="Mirror of Life/Bubble Tuning")]
    public sealed class BubbleTuning : ScriptableObject
    {
        [Header("Prototype values - editable")]
        [Min(0.1f)] public float lifetimeSeconds=3f;
        [Min(0f)] public float riseSpeed=0.65f;
        [Min(0f)] public float horizontalSpeed=3f;
        [Tooltip("Minimum bubble radius. Automatically enlarged to enclose the player's capsule.")]
        [Min(0.15f)] public float radius=0.9f;
        [Tooltip("Seconds between successful bubble creations. Uses the side-world clock: pause and transitions freeze it; room counting follows pauseSideWorldInRoom. Zero allows immediate replacement.")]
        [Min(0f)] public float useCooldown=4f;
        public bool popOnTerrain=true;
        [Header("Player envelope")]
        [Tooltip("Extra space around the player. The bubble center follows the CharacterController bounds center.")]
        [Min(0f)] public float shellPadding=0.06f;
        [Tooltip("Clearance above a supporting floor when creating a bubble on the ground.")]
        [Min(0.005f)] public float terrainClearance=0.025f;
        public float RadiusFor(CharacterController controller)
        {
            float envelope=controller!=null?controller.bounds.extents.magnitude:0f;
            return Mathf.Max(0.15f,radius,envelope+Mathf.Max(0,shellPadding));
        }
    }
}
