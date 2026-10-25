using UnityEngine;

namespace MirrorOfLife
{
    // Presentation only: the existing LevelSwitch owns interaction and door state.
    public sealed class ChildCourtyardSwitchVisual : MonoBehaviour
    {
        public LevelSwitch source;
        public GameObject offMark;
        public GameObject onMark;

        private void Awake() { RefreshVisual(); }
        private void OnEnable() { RefreshVisual(); }
        private void LateUpdate() { RefreshVisual(); }

        public void RefreshVisual()
        {
            if (source == null) return;
            bool isOn = source.IsOn;
            if (offMark != null && offMark.activeSelf != !isOn) offMark.SetActive(!isOn);
            if (onMark != null && onMark.activeSelf != isOn) onMark.SetActive(isOn);
        }
    }
}
