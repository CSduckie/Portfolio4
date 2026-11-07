using UnityEngine;

namespace MirrorOfLife
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/Adult/Suitcase Room Pickup")]
    public sealed class AdultSuitcasePickup : MonoBehaviour
    {
        public GameSession session;
        public AdultSuitcaseController owner;
        public bool IsCollected { get { return owner != null && owner.IsCollected; } }
        public string Prompt { get { return IsCollected ? "Suitcase collected / V deploys it in the mirror world"
            : session != null && session.State != null && owner != null && session.State.CanUse(owner.suitcaseItemId)
                ? "E / Pick up the work suitcase" : "Bring your suitcase from the student stage first"; } }
        public bool TryCollect(RoomInteractor user)
        {
            if (!isActiveAndEnabled || user == null || owner == null || session == null ||
                user.session != session || owner.session != session || gameObject.scene != session.gameObject.scene) return false;
            return owner.TryCollectFromRoom();
        }
    }
}
