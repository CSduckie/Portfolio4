using UnityEngine;
using UnityEngine.UI;
namespace MirrorOfLife
{
    public sealed class LabHud : MonoBehaviour
    {
        public GameSession session;
        public RoomInteractor interactor;
        public SideInteractor sideInteractor;
        public SideClock clock;
        public Text title, controls, prompt, status, message, menu;
        public Image ageLine;
        [Header("Placement assistance")]
        public bool showPlacementPreview = true;
        [Range(240, 640)] public float placementPreviewWidth = 432;
        private PlacementMirrorPreview placementPreview;
        public bool PlacementPreviewVisible { get { return placementPreview != null && placementPreview.IsVisible; } }
        private void Update()
        {
            ContextualControlsHud.Bind(this, session, interactor, sideInteractor, title, controls, prompt, status, message, menu, ageLine);
        }
        private void LateUpdate()
        {
            if (placementPreview == null)
            {
                placementPreview = GetComponent<PlacementMirrorPreview>();
                if (placementPreview == null) placementPreview = gameObject.AddComponent<PlacementMirrorPreview>();
                placementPreview.session = session; placementPreview.interactor = interactor;
                placementPreview.font = title != null ? title.font : null;
            }
            placementPreview.showPreview = showPlacementPreview;
            placementPreview.width = placementPreviewWidth;
        }
        private void OnDisable() { if (placementPreview != null) placementPreview.showPreview = false; }
    }
}
