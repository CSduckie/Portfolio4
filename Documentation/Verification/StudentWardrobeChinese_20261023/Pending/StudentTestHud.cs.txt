using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>Student movement and shared-world diagnostics for the isolated M2 sandbox.</summary>
    public sealed class StudentTestHud : MonoBehaviour
    {
        public GameSession session;
        public RoomInteractor interactor;
        public SideInteractor sideInteractor;
        public SideClock clock;
        public Text title, controls, prompt, status, message, menu;
        public Image ageLine;
        public TextMesh roomTitle;
        [Header("Scene labels")]
        public string sceneTitle = "STUDENT / LEVEL 2 TEST";
        public string roomTitleText = "STUDENT / LEVEL 2 TEST";
        public string routeStatusLabel = "M2 / STUDENT FUNCTION TEST";
        private CanvasGroup visibility;
        private GameObject promptBacking;


        private InventoryHud inventory;
        private RectTransform promptRectBacking, controlsBacking;
        private Vector2 promptPosition, promptSize, messagePosition, messageSize;
        private Vector2 backingPosition, backingSize, controlsSize, controlsBackingSize;
        private bool cachedLayout;
        private float originalTitleHeight;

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

        private string SuitcaseControls(SuitcaseController bag)
        {
            string confirm = bag.useMouseConfirm
                ? (bag.confirmMouseButton == 1 ? "RIGHT CLICK" : bag.confirmMouseButton == 2 ? "MIDDLE CLICK" : "LEFT CLICK") : "";
            if (bag.confirmKey != UnityEngine.InputSystem.Key.None)
                confirm += (confirm.Length > 0 ? " / " : "") + bag.confirmKey.ToString().ToUpperInvariant();
            string action = bag.Suitcase != null && bag.Suitcase.IsOpen ? "Close suitcase" : "Unfold suitcase";
            return "SUITCASE / HOLDING\n" + bag.leftKey + " / " + bag.rightKey + "  Move left / right\n"
                + bag.upKey + " / " + bag.downKey + "  Move up / down\n"
                + bag.rotateLeftKey + " / " + bag.rotateRightKey + "  Rotate\n"
                + bag.openKey + "  " + action + "\n" + confirm + "  Place\n"
                + bag.deployKey + "  Recall\nTAB  Return / Cancel hold\nESC  Pause";
        }

        private void Awake()
        {
            if (title != null) originalTitleHeight = title.rectTransform.sizeDelta.y;
            visibility = GetComponent<CanvasGroup>();
            if (visibility == null) visibility = gameObject.AddComponent<CanvasGroup>();
            var backing = transform.Find("PromptBacking");
            promptBacking = backing != null ? backing.gameObject : null;
        }

        private void Update()
        {
            if (session == null || session.State == null) return;
            visibility.alpha = Mathf.MoveTowards(visibility.alpha,
                session.IsTransitioning ? 0 : 1, 8 * Time.unscaledDeltaTime);
            bool side = session.State.Mode == WorldMode.Side;
            var console = session.studentConsole;
            string useKey = console != null ? console.useKey.ToString().ToUpperInvariant() : "F";
            bool operating = console != null && console.IsActive;
            prompt.gameObject.SetActive(!operating);
            message.gameObject.SetActive(!operating);
            if (promptBacking != null) promptBacking.SetActive(!operating);
            bool student = session.State.Age == LifeAge.Student;
            title.text = (student ? sceneTitle : session.Profile.displayName.ToUpperInvariant() + " / STUDENT STAGE COMPLETE") + "\nMIRROR OF LIFE";
            ageLine.color = session.Profile.accent;
            if (roomTitle != null) roomTitle.text = student ? roomTitleText : session.Profile.displayName.ToUpperInvariant() + " / THE NEXT CHAPTER";
            controls.text = operating
                ? "CONSTRUCTION CONSOLE\n" + console.leftKey.ToString().ToUpperInvariant() + " / " + console.rightKey.ToString().ToUpperInvariant()
                    + "  Move piece\n" + console.rotateKey.ToString().ToUpperInvariant()
                    + "  Rotate piece\n" + console.cycleKey.ToString().ToUpperInvariant() + "  Next piece\n"
                    + console.dropKey.ToString().ToUpperInvariant() + "  Drop piece\n" + useKey + "  Exit console\nR  Reset board\nESC  Pause"
                : side
                ? "MIRROR WORLD\nA / D  Move\nSPACE  Jump / Double jump\n" + useKey
                    + "  Console (use zone)\nE  Interact / Bat extends switch reach\nV  Deploy / Recall suitcase\nG  Aim bat (optional)\nTAB  Return to room\nR  Reset / BACKSPACE Checkpoint\nESC  Pause"
                : "THE ROOM\nWASD  Move\nMOUSE  Look\nE  Interact / Enter mirror\nESC  Pause / Release cursor";
            if (student && side && !operating && session.weights != null)
                controls.text = controls.text.Replace("G  Aim bat (optional)", "B  Place weight / E  Recover\nG  Aim bat (optional)");
            if (!student && side && !operating)
                controls.text = "ADULT / NEXT CHAPTER\nA / D  Move\nSPACE  Jump\nTAB  Return to room\nBACKSPACE  Checkpoint\nESC  Pause";
            string interaction = "";
            if (side && !operating && sideInteractor != null && sideInteractor.isActiveAndEnabled)
            {
                // Use the interactor's own age, range, and mode checks rather than a stale
                // previous-frame target when HUD and interaction Update order differs.
                var target = sideInteractor.RefreshTarget();
                if (target != null) interaction = sideInteractor.Prompt;
            }
            prompt.text = side
                ? !string.IsNullOrEmpty(interaction) ? interaction
                    : "SPACE once to jump; SPACE again in the air. Land to restore both jumps."
                : interactor != null && !string.IsNullOrEmpty(interactor.Prompt)
                    ? interactor.Prompt : "Find the game console on the right table. E picks it up.";
            if (side && (operating || string.IsNullOrEmpty(interaction)) && console != null && !string.IsNullOrEmpty(console.Prompt))
                prompt.text = console.Prompt;
            if (side && session.suitcase != null && session.suitcase.IsHolding)
            {
                var bag = session.suitcase;
                string action = bag.Suitcase != null && bag.Suitcase.IsOpen ? "close" : "unfold";
                prompt.text = bag.openKey + " / " + action + " suitcase. Confirm to place; " + bag.deployKey + " recalls it.";
                controls.text = SuitcaseControls(bag);
            }
            if (side && session.weights != null && session.weights.IsHolding)
            {
                var weight = session.weights;
                prompt.text = weight.Prompt;
                controls.text = "WEIGHT / PLACING\n" + weight.leftKey + " / " + weight.rightKey + "  Move left / right\n"
                    + weight.upKey + " / " + weight.downKey + "  Move up / down\n"
                    + weight.rotateLeftKey + " / " + weight.rotateRightKey + "  Rotate\n" + weight.ConfirmLabel + "  Place / Start falling\n"
                    + weight.deployKey + "  Cancel\nTAB  Return / Cancel placement\nESC  Pause";
            }
            if (!student && side) prompt.text = "Game console returned. The adult stage has begun.";
            if (session.IsTransitioning)
                prompt.text = side ? "Returning to the room..." : "Entering the mirror...";
            status.text = (student ? routeStatusLabel : "ADULT / NEXT CHAPTER") + "\nMode  " + session.State.Mode
                + "\n" + (session.side.Grounded ? "Grounded" : "Airborne")
                + "\nJumps used  " + session.side.Air.JumpsUsed + " / " + session.Profile.AllowedJumps
                + "\nVertical speed  " + session.side.VerticalSpeed.ToString("0.0") + " m/s"
                + "\nLast landing  " + session.side.LastLandingDrop.ToString("0.0") + " m"
                + "\nHigh falls  Allowed"
                + "\nCheckpoint returns  " + session.checkpoints.RespawnCount
                + (clock != null ? "\n2D clock  " + clock.Elapsed.ToString("0.0") + " s" : "");
            if (student && session.weights != null)
                status.text += "\nWeights ready  " + session.weights.AvailableCount + " / Placed  " + session.weights.DeployedCount;
            if (operating && console.Board != null)
                status.text = "M2 / CONSTRUCTION CONSOLE\n" + (console.IsBlending ? "Adjusting view" : "Operating")
                    + "\nSelected  " + console.Board.SelectedName
                    + "\nLocked cells  " + console.Board.LockedCellCount
                    + "\n" + (console.Board.IsBlocked ? "Board blocked" : console.Board.IsFalling ? "Piece falling" : "Ready to drop")
                    + "\n" + useKey + "  Return to Jay";
            message.text = Time.unscaledTime <= session.MessageUntil ? session.Message : "";
            menu.gameObject.SetActive(session.MenuOpen);
            menu.text = "PAUSED\n\nESC to resume\n\n" + sceneTitle + "\n\n"
                + "Jump twice before landing.\nReturning to the room keeps airborne state.\n"
                + useKey + " uses the game console inside its marked use area.\n"
                + "R resets the current test; BACKSPACE returns to the checkpoint.";
            // Translate before preferred-height layout; the late display pass also catches console/inventory refreshes.
            var chinese = session.GetComponent<ChildhoodRoomChinese>();
            if (chinese != null && chinese.includeStudentStage) chinese.RefreshPresentation();
            if (title != null && originalTitleHeight > 0)
            {
                bool localizedTitle = student && chinese != null && chinese.isActiveAndEnabled && chinese.includeStudentStage;
                var size = title.rectTransform.sizeDelta;
                size.y = localizedTitle ? Mathf.Max(originalTitleHeight, Mathf.Ceil(title.preferredHeight + 1f)) : originalTitleHeight;
                title.rectTransform.sizeDelta = size;
            }
            UpdateInventoryLayout(side);
        }
    }
}
