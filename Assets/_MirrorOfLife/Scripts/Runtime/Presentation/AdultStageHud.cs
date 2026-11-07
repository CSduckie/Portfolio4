using UnityEngine;
using UnityEngine.UI;
namespace MirrorOfLife
{
    public sealed class AdultStageHud : MonoBehaviour
    {
        public GameSession session;
        public RoomInteractor roomInteractor;
        public SideInteractor sideInteractor;
        public Text title, controls, prompt, status, message, menu;
        public Image ageLine;
        public TextMesh roomTitle;
        public string sceneLabel = "ADULT / LEVEL 03";
        private void Awake()
        {
            var preview = GetComponent<PlacementMirrorPreview>();
            if (preview == null) preview = gameObject.AddComponent<PlacementMirrorPreview>();
            preview.session = session; preview.interactor = roomInteractor;
            preview.font = title != null ? title.font : null;
        }
        private void Update()
        {
            ContextualControlsHud.Bind(this, session, roomInteractor, sideInteractor, title, controls, prompt, status, message, menu, ageLine);
        }
    }
}
