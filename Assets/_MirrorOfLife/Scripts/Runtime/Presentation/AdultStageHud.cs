using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>Shared movement and interaction HUD for the isolated adult development scene.</summary>
    public sealed class AdultStageHud : MonoBehaviour
    {
        public GameSession session;
        public RoomInteractor roomInteractor;
        public SideInteractor sideInteractor;
        public Text title, controls, prompt, status, message, menu;
        public Image ageLine;
        public TextMesh roomTitle;
        public string sceneLabel = "ADULT / LEVEL 03";
        private CanvasGroup visibility;

        private InventoryHud inventory;
        private RectTransform promptRectBacking, controlsBacking;
        private Vector2 promptPosition, promptSize, messagePosition, messageSize;
        private Vector2 backingPosition, backingSize, controlsSize, controlsBackingSize;
        private bool cachedLayout;

        private void CacheLayout()
        {
            if (cachedLayout || prompt == null || message == null || controls == null) return;
            promptPosition = prompt.rectTransform.anchoredPosition; promptSize = prompt.rectTransform.sizeDelta;
            messagePosition = message.rectTransform.anchoredPosition; messageSize = message.rectTransform.sizeDelta;
            controlsSize = controls.rectTransform.sizeDelta;
            var backing = transform.Find("PromptBacking");
            if (backing != null)
            {
                promptRectBacking = backing.GetComponent<RectTransform>();
                backingPosition = promptRectBacking.anchoredPosition; backingSize = promptRectBacking.sizeDelta;
            }
            backing = transform.Find("ControlsBacking");
            if (backing != null)
            {
                controlsBacking = backing.GetComponent<RectTransform>();
                controlsBackingSize = controlsBacking.sizeDelta;
            }
            prompt.horizontalOverflow = message.horizontalOverflow = controls.horizontalOverflow = HorizontalWrapMode.Wrap;
            cachedLayout = true;
        }

        private void UpdateInventoryLayout(bool side)
        {
            CacheLayout();
            if (!cachedLayout) return;
            if (inventory == null) inventory = GetComponentInChildren<InventoryHud>(true);
            if (inventory != null && inventory.NeedsInventoryRefresh) inventory.Refresh();
            bool reserve = side && inventory != null && inventory.isActiveAndEnabled && inventory.DisplayedItemCount > 0;
            float center = promptPosition.x, width = backingSize.x, bottom = promptPosition.y;
            if (reserve)
            {
                float canvasWidth = ((RectTransform)transform).rect.width;
                float left = inventory.ReservedWidth;
                width = canvasWidth - left - 24;
                if (width >= 360)
                    center = left + width * .5f - canvasWidth * .5f;
                else
                {
                    // On narrow views put the hint above the inventory rather than over its slots.
                    width = Mathf.Max(160, canvasWidth - 48); center = 0;
                    bottom = Mathf.Max(bottom, inventory.screenMargin.y + ((RectTransform)inventory.transform).rect.height + 24);
                }
            }
            else if (width <= 0) width = promptSize.x + 32;
            prompt.rectTransform.anchoredPosition = new Vector2(center, bottom);
            prompt.rectTransform.sizeDelta = new Vector2(reserve ? width - 32 : promptSize.x, promptSize.y);
            float promptHeight = Mathf.Max(promptSize.y, prompt.preferredHeight + 2);
            prompt.rectTransform.sizeDelta = new Vector2(prompt.rectTransform.sizeDelta.x, promptHeight);
            if (promptRectBacking != null)
            {
                promptRectBacking.anchoredPosition = new Vector2(reserve ? center : backingPosition.x,
                    bottom - (promptPosition.y - backingPosition.y));
                promptRectBacking.sizeDelta = new Vector2(reserve ? width : backingSize.x,
                    Mathf.Max(backingSize.y, promptHeight + backingSize.y - promptSize.y));
            }
            message.rectTransform.anchoredPosition = new Vector2(reserve ? center : messagePosition.x,
                Mathf.Max(messagePosition.y, bottom + promptHeight + 12));
            message.rectTransform.sizeDelta = new Vector2(reserve ? width - 32 : messageSize.x, messageSize.y);
            message.rectTransform.sizeDelta = new Vector2(message.rectTransform.sizeDelta.x,
                Mathf.Max(messageSize.y, message.preferredHeight + 2));
            float controlsHeight = Mathf.Max(controlsSize.y, controls.preferredHeight + 4);
            controls.rectTransform.sizeDelta = new Vector2(controlsSize.x, controlsHeight);
            if (controlsBacking != null)
                controlsBacking.sizeDelta = new Vector2(controlsBackingSize.x,
                    Mathf.Max(controlsBackingSize.y, controlsHeight + controlsBackingSize.y - controlsSize.y));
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
            visibility.alpha = Mathf.MoveTowards(visibility.alpha,
                session.IsTransitioning ? 0f : 1f, Time.unscaledDeltaTime * 8f);
            bool side = session.State.Mode == WorldMode.Side;
            int jumps = session.Profile.AllowedJumps;
            bool complete = session.State.CompletedPuzzles.Contains("adult_level_03");
            SetText(title, (complete ? "ADULT CHAPTER COMPLETE" : sceneLabel) + "\nMIRROR OF LIFE");
            if (ageLine != null) ageLine.color = session.Profile.accent;
            if (roomTitle != null) roomTitle.text = sceneLabel;
            string jumpHelp = jumps == 0 ? "" : jumps == 1 ? "SPACE  Jump\n" : "SPACE  Jump / Double jump\n";
            SetText(controls, side
                ? "MIRROR WORLD\nA / D  Move\n" + jumpHelp
                    + "E  Interact / Bat breaks glass\nMOUSE  Drag outlined blocks\nSHIFT  Disable block snap\nV  Take out / Recall suitcase\nE  Lift placed suitcase\nTAB  Return to room\nBACKSPACE  Checkpoint\nESC  Pause"
                : "THE ROOM\nWASD  Move (locked while placing)\nMOUSE  Look / Aim book\nE  Interact / Pick up book\nLEFT CLICK  Place / Confirm\nBook: left / right / up / down\nBook depth fixed\nQ/Z Roll  T/G Pitch  F/H Yaw\nC  Return held book\nESC  Pause / Release cursor");

            string interaction = "";
            if (side && sideInteractor != null && sideInteractor.isActiveAndEnabled)
            {
                var target = sideInteractor.RefreshTarget();
                if (target != null) interaction = sideInteractor.Prompt;
            }
            else if (!side && roomInteractor != null) interaction = roomInteractor.Prompt;
            if (string.IsNullOrEmpty(interaction))
                interaction = side && session.adultSuitcase != null ? session.adultSuitcase.Prompt
                    : "Pick up the suitcase, work files, mouse and book. Face the mirror and press E to enter the route.";
            if (complete) interaction = "Adult chapter complete. Your inventory, including the lighter, continues into the next chapter.";
            if (side && session.adultMouse != null && session.adultMouse.IsDragging)
                interaction = session.adultMouse.Prompt;
            if (side && session.adultSuitcase != null && session.adultSuitcase.BlocksPlayerInput)
            {
                interaction = session.adultSuitcase.Prompt;
                SetText(controls, "WORK SUITCASE\nWASD  Move suitcase\nLEFT CLICK  Place\nV  Recall to inventory\nC  Cancel placement\nTAB  Return / Cancel\nESC  Pause");
            }
            if (session.IsTransitioning)
                interaction = side ? "Returning to the room..." : "Entering the mirror...";
            SetText(prompt, interaction);

            string fall = session.Profile.HasFallLimit ? session.Profile.safeDrop.ToString("0.00") + " m" : "Allowed";
            SetText(status, sceneLabel + "\nMode  " + session.State.Mode
                + "\n" + (session.side.Grounded ? "Grounded" : "Airborne")
                + "\nJumps used  " + session.side.Air.JumpsUsed + " / " + jumps
                + "\nVertical speed  " + session.side.VerticalSpeed.ToString("0.0") + " m/s"
                + "\nHigh falls  " + fall
                + "\nCheckpoint returns  " + session.checkpoints.RespawnCount
                + "\nMouse  " + ItemLabel("mouse") + "  /  Book  " + ItemLabel("book")
                + "\nWork documents  " + ItemLabel("work_documents")
                + "\nSuitcase  " + SuitcaseLabel()
                + "\nLighter  " + ItemLabel("lighter")
                + (session.State.CompletedPuzzles.Contains("adult_level_03") ? "\nROUTE COMPLETE" : ""));
            SetText(message, Time.unscaledTime <= session.MessageUntil ? session.Message : "");
            UpdateInventoryLayout(side);
            if (menu != null)
            {
                menu.gameObject.SetActive(session.MenuOpen);
                menu.text = "PAUSED\n\nESC to resume\n\n" + sceneLabel
                    + "\n\nReturning to the room keeps movement and inventory state."
                    + "\nBACKSPACE returns to the checkpoint.";
            }
        }

        private string ItemLabel(string id)
        { return session.State.Item(id) == ItemStatus.Delivered ? "Used" : session.State.CanUse(id) ? "Ready" : "Missing"; }

        private string SuitcaseLabel()
        {
            var suitcase = session.adultSuitcase;
            if (suitcase == null || !suitcase.IsCollected) return "Pick up in room";
            if (suitcase.Held != null) return "Placing";
            return suitcase.HasDeployed ? "Placed / V to recall" : "Carried / V to take out";
        }

        private static void SetText(Text target, string value)
        {
            if (target != null) target.text = value;
        }
    }
}
