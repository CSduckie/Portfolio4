using System;
using UnityEngine;

namespace MirrorOfLife
{
    [Serializable]
    public sealed class ElderBookPage
    {
        public Texture2D screenshot;
        public string title = "A hidden passage";
        [TextArea(3, 8)] public string caption = "";
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/Elder/Book Clue")]
    public sealed class ElderBookClue : MonoBehaviour
    {
        public GameSession session;
        [Tooltip("Stable completion ID shared with the corresponding hidden route. Configure a unique ID per clue.")]
        public string clueId = "";
        public string displayName = "Book annotations";
        [TextArea(3, 8), Tooltip("The actual annotation, bookmark or folded-page clue. Empty until authored.")]
        public string clueText = "";
        [Tooltip("Actual scene screenshots, ordered along the route. Every page needs an image.")]
        public ElderBookPage[] pages = Array.Empty<ElderBookPage>();
        public Font readerFont;

        public bool IsRead
        {
            get { return session != null && session.State != null && !string.IsNullOrWhiteSpace(clueId) &&
                session.State.CompletedPuzzles.Contains(clueId); }
        }

        public string Prompt
        {
            get
            {
                if (!IsConfigured) return displayName + " / Reading pages not configured";
                if (session == null || session.State == null || session.State.Age != LifeAge.Elder)
                    return displayName + " / Not available at this age";
                return (IsRead ? "E / Read again: " : "E / Read: ") + displayName;
            }
        }

        public bool IsConfigured
        {
            get
            {
                if (string.IsNullOrWhiteSpace(clueId) || string.IsNullOrWhiteSpace(clueText) || pages == null || pages.Length == 0)
                    return false;
                foreach (var page in pages) if (page == null || page.screenshot == null) return false;
                return true;
            }
        }

        public bool TryRead(GameSession actor)
        {
            if (!isActiveAndEnabled || !IsConfigured || actor == null || actor != session ||
                actor.State == null || actor.State.Age != LifeAge.Elder || !actor.RoomInputActive ||
                gameObject.scene != actor.gameObject.scene || actor.tuning == null) return false;

            var user = actor.checkpoints != null ? actor.checkpoints.interactor : null;
            if (user == null || user.session != actor || user.view == null || user.IsHolding || user.IsPlacing ||
                user.gameObject.scene != gameObject.scene || user.view.gameObject.scene != gameObject.scene)
                return false;

            // Match RoomInteractor's focus ray, including solid occlusion and ignored triggers.
            // This also protects calls made outside the normal E-key interaction path.
            RaycastHit hit;
            if (!Physics.Raycast(user.view.transform.position, user.view.transform.forward, out hit,
                actor.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            var focused = hit.collider.GetComponentInParent<LabInteractable>();
            if (focused == null || focused.GetComponent<ElderBookClue>() != this) return false;

            var reader = actor.elderBookReader;
            if (reader == null) reader = actor.gameObject.AddComponent<ElderBookReader>();
            return reader.TryOpen(this);
        }

        internal bool CompleteReading(ElderBookReader reader)
        {
            if (!isActiveAndEnabled || !IsConfigured || session == null || session.State == null ||
                session.State.Age != LifeAge.Elder || session.State.Mode != WorldMode.Room ||
                reader == null || reader != session.elderBookReader || reader.Source != this || !reader.CanFinish)
                return false;
            bool firstRead = session.State.CompletedPuzzles.Add(clueId);
            session.Tell(clueText);
            if (firstRead) session.Notify();
            return true;
        }

        private void OnDisable()
        {
            if (session != null && session.elderBookReader != null && session.elderBookReader.Source == this)
                session.elderBookReader.Close();
        }
    }
}
