using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    public sealed class ElderStageHud : MonoBehaviour
    {
        public GameSession session;
        public RoomInteractor roomInteractor;
        public SideInteractor sideInteractor;
        public Text title, controls, prompt, status, message, menu;
        public Image ageLine;
        public TextMesh roomTitle;
        public string sceneLabel = "ELDER / LEVEL 04";
        private CanvasGroup visibility;
        private RectTransform controlsBacking;
        private Vector2 controlsSize, controlsBackingSize;
        private bool cachedControlsLayout;

        private void UpdateControlsLayout()
        {
            if (controls == null) return;
            if (!cachedControlsLayout)
            {
                controlsSize = controls.rectTransform.sizeDelta;
                controlsBacking = transform.Find("ControlsBacking") as RectTransform;
                if (controlsBacking != null) controlsBackingSize = controlsBacking.sizeDelta;
                controls.horizontalOverflow = HorizontalWrapMode.Wrap;
                cachedControlsLayout = true;
            }
            float height = Mathf.Max(controlsSize.y, controls.preferredHeight + 4);
            controls.rectTransform.sizeDelta = new Vector2(controlsSize.x, height);
            if (controlsBacking != null)
                controlsBacking.sizeDelta = new Vector2(controlsBackingSize.x,
                    Mathf.Max(controlsBackingSize.y, height + Mathf.Max(26, controlsBackingSize.y - controlsSize.y)));
        }

        private void Awake()
        {
            visibility = GetComponent<CanvasGroup>();
            if (visibility == null) visibility = gameObject.AddComponent<CanvasGroup>();
            var preview = GetComponent<PlacementMirrorPreview>();
            if (preview == null) preview = gameObject.AddComponent<PlacementMirrorPreview>();
            preview.session = session; preview.interactor = roomInteractor;
            preview.font = title != null ? title.font : null;
        }
        private void Update()
        {
            if (session == null || session.State == null) return;
            bool side = session.State.Mode == WorldMode.Side;
            bool complete = session.State.CompletedPuzzles.Contains("elder_level_04");
            visibility.alpha = Mathf.MoveTowards(visibility.alpha, session.IsTransitioning ? 0 : 1, Time.unscaledDeltaTime * 8);
            Set(title, (complete ? "ELDER CHAPTER COMPLETE" : sceneLabel) + "\nMIRROR OF LIFE");
            if (ageLine != null) ageLine.color = session.Profile.accent;
            if (roomTitle != null) roomTitle.text = sceneLabel;
            Set(controls, side
                ? "MIRROR WORLD\nA / D  Walk\nE  Interact\nLEFT CLICK  Reveal marked passages\nMOUSE  Drag blue slopes\nC  Cancel drag\nTAB  Return to room\nBACKSPACE  Checkpoint\nR  Reset puzzle\nESC  Pause\n\nNo jumping\nUse the bat as walking support"
                : "THE ROOM\nWASD  Move\nMOUSE  Look / Aim\nE  Interact / Pick up\nLEFT CLICK  Place / Confirm\nQ/Z  Roll  T/G  Pitch  F/H  Yaw\nC  Return held block\nR  Reset puzzle\nESC  Pause / Release cursor");
            UpdateControlsLayout();
            string hint = side ? "Walk carefully. Return to the room to use your old belongings." :
                "Use the bat as a cane. Read the marked book. Place blocks to make a walkable shadow.";
            if (side && sideInteractor != null)
            {
                if (sideInteractor.RefreshTarget() != null) hint = sideInteractor.Prompt;
            }
            else if (!side && roomInteractor != null && !string.IsNullOrEmpty(roomInteractor.Prompt)) hint = roomInteractor.Prompt;
            if (side && session.adultMouse != null && session.adultMouse.IsDragging) hint = session.adultMouse.Prompt;
            if (complete) hint = "The elder chapter is complete.";
            if (session.IsTransitioning) hint = "Crossing the mirror...";
            Set(prompt, hint);
            Set(status, "ELDER YEARS\nWalking support  " + (session.State.CaneEquipped ? "Equipped" : "Use the bat in the room")
                + "\nJumping  Unavailable\nSafe drop  " + session.Profile.safeDrop.ToString("0.00") + " m"
                + "\nLighter  " + (session.State.Item("lighter") == ItemStatus.Delivered ? "Put away" : session.State.CanUse("lighter") ? "Carried" : "Missing")
                + "\nBook clue  " + (session.State.CompletedPuzzles.Contains("elder_book_clue") ? "Read" : "Unread")
                + "\nCheckpoint returns  " + session.checkpoints.RespawnCount);
            Set(message, Time.unscaledTime <= session.MessageUntil ? session.Message : "");
            // Leave the left inventory column clear at common desktop and narrow aspect ratios.
            var inventory = GetComponentInChildren<InventoryHud>(true);
            if (inventory != null && inventory.NeedsInventoryRefresh) inventory.Refresh();
            if (side && inventory != null && inventory.DisplayedItemCount > 0 && prompt != null)
            {
                var canvas = transform as RectTransform;
                float width = canvas != null ? canvas.rect.width : 1920;
                float left = inventory.ReservedWidth + 20;
                float available = Mathf.Max(200, width - left - 28);
                float centre = left + available * .5f - width * .5f;
                prompt.rectTransform.anchoredPosition = new Vector2(centre, 35);
                prompt.rectTransform.sizeDelta = new Vector2(available - 20, 60);
                var backing = transform.Find("PromptBacking") as RectTransform;
                if (backing != null) { backing.anchoredPosition = new Vector2(centre, 24); backing.sizeDelta = new Vector2(available, 84); }
                if (message != null) { message.rectTransform.anchoredPosition = new Vector2(centre, 108); message.rectTransform.sizeDelta = new Vector2(available, 72); }
            }
            if (menu != null) { menu.gameObject.SetActive(session.MenuOpen); menu.text = "PAUSED\n\nESC to resume\n\nELDER / LEVEL 04\n\nBACKSPACE returns to the checkpoint.\nR resets the current puzzle after resuming."; }
        }
        private static void Set(Text target, string value) { if (target != null) target.text = value; }
    }
}
