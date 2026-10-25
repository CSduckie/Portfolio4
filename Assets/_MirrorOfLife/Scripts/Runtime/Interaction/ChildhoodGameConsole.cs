using UnityEngine;

namespace MirrorOfLife
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LabInteractable))]
    [AddComponentMenu("Mirror Of Life/Childhood/Game Console Reminder")]
    public sealed class ChildhoodGameConsole : MonoBehaviour
    {
        public const string DenialMessage = "你现在没做完作业，不可以玩。";
        public GameSession session;
        public ChildhoodRoomSubtitle subtitle;
        public string displayName = "游戏机";
        [Min(.1f)] public float messageSeconds = 4f;
        public string Prompt { get { return "E / 查看" + displayName; } }

        public bool TryInteract(RoomInteractor user)
        {
            var prop = GetComponent<LabInteractable>();
            var owner = session != null ? session : prop.session;
            if (!isActiveAndEnabled || owner == null || owner.State == null || user == null ||
                user.session != owner || prop.session != owner || !owner.RoomInputActive ||
                owner.State.Age != LifeAge.Child || !prop.AgeAllowed || user.IsPlacing) return false;
            if (subtitle == null || subtitle.session != owner) subtitle = ChildhoodRoomSubtitle.For(owner);
            subtitle.Show(DenialMessage, messageSeconds);
            // This is a room prop, not the student-stage collectible game_console.
            return true;
        }
    }
}
