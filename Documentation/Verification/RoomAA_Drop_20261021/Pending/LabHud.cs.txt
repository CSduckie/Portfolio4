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
        public bool showPlacementPreview=true;
        [Range(240,640)] public float placementPreviewWidth=432;
        private CanvasGroup visibility;
        private void Awake() { visibility=GetComponent<CanvasGroup>(); if(visibility==null) visibility=gameObject.AddComponent<CanvasGroup>(); }

        private InventoryHud inventory;
        private RectTransform promptBacking, controlsBacking;
        private Vector2 promptPosition, promptSize, messagePosition, messageSize, backingPosition, backingSize, controlsSize, controlsBackingSize;
        private bool cachedLayout;
        private void CacheLayout()
        {
            if (cachedLayout || prompt == null || message == null || controls == null) return;
            promptPosition=prompt.rectTransform.anchoredPosition; promptSize=prompt.rectTransform.sizeDelta;
            messagePosition=message.rectTransform.anchoredPosition; messageSize=message.rectTransform.sizeDelta;
            controlsSize=controls.rectTransform.sizeDelta;
            var backing=transform.Find("PromptBacking");
            if(backing!=null) { promptBacking=backing.GetComponent<RectTransform>(); backingPosition=promptBacking.anchoredPosition; backingSize=promptBacking.sizeDelta; }
            backing=transform.Find("ControlsBacking");
            if(backing!=null) { controlsBacking=backing.GetComponent<RectTransform>(); controlsBackingSize=controlsBacking.sizeDelta; }
            cachedLayout=true;
        }
        private void UpdateInventoryLayout(bool side)
        {
            CacheLayout();
            if(!cachedLayout) return;
            if(inventory==null) inventory=GetComponentInChildren<InventoryHud>(true);
            bool reserve=side && inventory!=null && inventory.DisplayedItemCount>0;
            if(reserve)
            {
                float canvasWidth=((RectTransform)transform).rect.width;
                float left=inventory.ReservedWidth;
                float width=Mathf.Max(320,canvasWidth-left-24);
                float center=left+width*.5f-canvasWidth*.5f;
                prompt.rectTransform.anchoredPosition=new Vector2(center,promptPosition.y);
                prompt.rectTransform.sizeDelta=new Vector2(width-32,promptSize.y);
                message.rectTransform.anchoredPosition=new Vector2(center,messagePosition.y);
                message.rectTransform.sizeDelta=new Vector2(width-32,messageSize.y);
                if(promptBacking!=null) { promptBacking.anchoredPosition=new Vector2(center,backingPosition.y); promptBacking.sizeDelta=new Vector2(width,backingSize.y); }
                controls.rectTransform.sizeDelta=new Vector2(controlsSize.x,Mathf.Max(controlsSize.y,220));
                if(controlsBacking!=null) controlsBacking.sizeDelta=new Vector2(controlsBackingSize.x,Mathf.Max(controlsBackingSize.y,246));
            }
            else
            {
                prompt.rectTransform.anchoredPosition=promptPosition; prompt.rectTransform.sizeDelta=promptSize;
                message.rectTransform.anchoredPosition=messagePosition; message.rectTransform.sizeDelta=messageSize;
                controls.rectTransform.sizeDelta=controlsSize;
                if(promptBacking!=null) { promptBacking.anchoredPosition=backingPosition; promptBacking.sizeDelta=backingSize; }
                if(controlsBacking!=null) controlsBacking.sizeDelta=controlsBackingSize;
            }
        }

        private PlacementMirrorPreview placementPreview;
        public bool PlacementPreviewVisible { get { return placementPreview != null && placementPreview.IsVisible; } }
        private void LateUpdate()
        {
            if (placementPreview == null)
            {
                placementPreview = gameObject.AddComponent<PlacementMirrorPreview>();
                placementPreview.session = session; placementPreview.interactor = interactor;
                placementPreview.font = title != null ? title.font : null;
            }
            placementPreview.showPreview = showPlacementPreview;
            placementPreview.width = placementPreviewWidth;
        }
        private void OnDisable() { if (placementPreview != null) placementPreview.showPreview = false; }
        private void Update()
        {
            visibility.alpha=Mathf.MoveTowards(visibility.alpha,session.IsTransitioning?0:1,8*Time.unscaledDeltaTime);
            bool level=session.presentation.useLevelBounds;
            title.text="MIRROR OF LIFE / "+session.Profile.displayName.ToUpperInvariant()+(level?" / LEVEL 01":"");
            ageLine.color=session.Profile.accent;
            bool side=session.State.Mode==WorldMode.Side;
            UpdateInventoryLayout(side);
            string wandState=session.State.Item("bubble_wand")==ItemStatus.Owned ? "Owned" : session.State.Item("bubble_wand")==ItemStatus.Delivered ? "Handed in" : "Not picked up";
            bool grid=interactor!=null && interactor.gridPlacement!=null && interactor.gridPlacement.IsActive;
            bool roomDrop=interactor!=null && interactor.allowBlockDrop && session.State.Age==LifeAge.Child;
            controls.text=grid ? "MIRROR GRID / PLACEMENT\nW / S  Up / Down one cell\nA / D  Left / Right one cell\nQ / Z  Rotate 90 degrees\nLEFT CLICK  Store block in mirror\nC  Return block to room\nESC  Pause" :
                side ? "MIRROR WORLD\nA / D  Move / Steer bubble\n"+(session.State.CanUse("bubble_wand") ? "F  Use bubble wand (cooldown)" : "F  Requires bubble wand")+"\nSPACE  Pop bubble / Jump\nE  Switch / NPC\nTAB  Return to room\nR  Reset current puzzle\nBACKSPACE  Checkpoint" :
                interactor!=null && interactor.gridPlacement!=null && interactor.gridPlacement.isActiveAndEnabled ? "THE ROOM\nWASD Move   MOUSE Aim\nE Interact / Pick up\nCLICK Open mirror grid\nGRID: WASD Move / Q Z Rotate\n"+(roomDrop ? "X Drop nearby / C Return home" : "C Return held block")+"\nESC Pause / Release cursor" :
                "THE ROOM\nWASD Move   MOUSE Aim\nE Interact / Pick up\nCLICK Place / Confirm\nWHEEL Placement distance\nQ/Z Roll T/G Pitch F/H Yaw\n"+(roomDrop ? "X Drop nearby / C Return home" : "C Return held block")+"\nESC Pause / Release cursor";
            string sidePrompt=sideInteractor!=null ? sideInteractor.Prompt : "";
            prompt.text=side ? (!string.IsNullOrEmpty(sidePrompt) ? sidePrompt :
                session.side.UphillBlocked ? "Uphill blocked. Return to the room and use the cane." :
                level ? (session.State.CanUse("bubble_wand") ? "F uses the bubble wand when ready. SPACE pops your bubble." : "Return to the room (TAB) and pick up the bubble wand (E).") : "Follow the acceptance route.") : interactor.Prompt;
            if(session.IsTransitioning) prompt.text=session.transition.IsPlacementTransition ? "Aligning view / Opening mirror placement..." : side ? "Leaving the mirror / Returning to the room..." : "Aligning view / Entering the mirror...";
            string fall=session.Profile.HasFallLimit ? session.Profile.safeDrop.ToString("0.00")+"m / checkpoint" : "Not restricted";
            int placed=0;
            if(session.projection.blocks!=null) foreach(var block in session.projection.blocks) if(block!=null && block.IsSuspended) placed++;
            string bubbleTime=session.bubbles!=null && session.bubbles.IsCarrying ? session.bubbles.ActiveBubble.RemainingSeconds.ToString("0.0")+"s" : "None";
            status.text=(level?"CHILD LEVEL 01 / PROTOTYPE":"M0 + M1 / ACCEPTANCE LAB")+"\nMode "+session.State.Mode+
                "\nJumps "+session.side.Air.JumpsUsed+" / "+session.Profile.AllowedJumps+
                "\nSafe drop "+fall+"\nSlope "+session.Profile.maxSlope.ToString("0")+" degrees"+
                "\nWand "+wandState+"\nBubble "+bubbleTime+
                "\nPlaced blocks "+placed+
                (grid ? "\nGrid cell "+interactor.gridPlacement.Cell+" / "+interactor.gridPlacement.cellSize.ToString("0.##")+"m" : "")+"\n2D clock "+clock.Elapsed.ToString("0.0")+"s"+
                "\nCompleted "+session.State.CompletedPuzzles.Count+
                (level ? "" : "\nToken "+session.State.Item("test_token")+"  Cane "+session.State.CaneEquipped);
            message.text=Time.unscaledTime<=session.MessageUntil ? session.Message : "";
            menu.gameObject.SetActive(session.MenuOpen);
            menu.text="PAUSED\n\nESC to resume\n\nConfirmed grid blocks stay inside the mirror.\nRoom return clears their platforms and ejects the blocks.\n\nBubble lifetime, cooldown, rise speed and size are editable\nin Bubble_Prototype. Movement values are prototype settings.";
        }
    }
}
