using UnityEngine;

namespace MirrorOfLife
{
    [RequireComponent(typeof(BoxCollider))]
    [AddComponentMenu("Mirror Of Life/Items/Console Use Zone")]
    public sealed class ConsoleUseZone : MonoBehaviour
    {
        public GameSession session;
        public TetrominoBoard board;
        [Tooltip("Edit this BoxCollider's center and size to set the console use area.")]
        public BoxCollider useVolume;
        [Tooltip("Optional floor marker, parented to the use volume, follows its X/Z center and size.")]
        public Transform areaMarker;
        public string displayName = "Construction console";

        private void Reset() { ConfigureVolume(); }
        private void Awake() { ConfigureVolume(); }
        private void OnValidate() { ConfigureVolume(); }

        private void ConfigureVolume()
        {
            if (useVolume == null) useVolume = GetComponent<BoxCollider>();
            if (useVolume != null) useVolume.isTrigger = true;
            UpdateAreaMarker();
        }

        private void LateUpdate() { UpdateAreaMarker(); }

        public void UpdateAreaMarker()
        {
            if (areaMarker == null || useVolume == null) return;
            areaMarker.localPosition = new Vector3(useVolume.center.x, .012f, useVolume.center.z);
            areaMarker.localRotation = Quaternion.identity;
            areaMarker.localScale = new Vector3(useVolume.size.x, .024f, useVolume.size.z);
        }

        public bool Contains(Vector3 feetPosition)
        {
            if (!isActiveAndEnabled) return false;
            if (useVolume == null) useVolume = GetComponent<BoxCollider>();
            if (useVolume == null || !useVolume.enabled || !useVolume.gameObject.activeInHierarchy) return false;
            Vector3 point = useVolume.transform.InverseTransformPoint(feetPosition) - useVolume.center;
            Vector3 half = useVolume.size * .5f;
            return Mathf.Abs(point.x) <= half.x && Mathf.Abs(point.y) <= half.y && Mathf.Abs(point.z) <= half.z;
        }

        private void OnDrawGizmosSelected()
        {
            var volume = useVolume != null ? useVolume : GetComponent<BoxCollider>();
            if (volume == null) return;
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = volume.transform.localToWorldMatrix;
            Gizmos.color = new Color(.3f, .9f, .82f, .13f);
            Gizmos.DrawCube(volume.center, volume.size);
            Gizmos.color = new Color(.3f, .9f, .82f, .9f);
            Gizmos.DrawWireCube(volume.center, volume.size);
            Gizmos.matrix = previous;
        }
    }
}
