using UnityEngine;
using UnityEngine.UI;
namespace MirrorOfLife
{
    public sealed class StudentTestHud : MonoBehaviour
    {
        public GameSession session;
        public RoomInteractor interactor;
        public SideInteractor sideInteractor;
        public SideClock clock;
        public Text title, controls, prompt, status, message, menu;
        public Image ageLine;
        public TextMesh roomTitle;
        public string sceneTitle = "STUDENT / LEVEL 2 TEST";
        public string roomTitleText = "STUDENT / LEVEL 2 TEST";
        public string routeStatusLabel = "M2 / STUDENT FUNCTION TEST";
        private void Update()
        {
            ContextualControlsHud.Bind(this, session, interactor, sideInteractor, title, controls, prompt, status, message, menu, ageLine);
        }
    }
}
