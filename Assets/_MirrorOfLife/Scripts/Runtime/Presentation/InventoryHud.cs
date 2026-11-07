using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace MirrorOfLife
{
    [RequireComponent(typeof(RectTransform),typeof(CanvasGroup))]
    [AddComponentMenu("Mirror Of Life/UI/Inventory HUD")]
    public sealed class InventoryHud : MonoBehaviour
    {
        public GameSession session;
        [Header("Layout (reference Canvas pixels)")]
        public Vector2 screenMargin = new Vector2(24,24);
        [Min(1)] public int columns = 4;
        [Min(40)] public float slotSize = 72;
        [Min(0)] public float slotGap = 8;
        [Range(0,1)] public float pausedAlpha = .4f;
        [Header("Colors")]
        public Color slotColor = new Color(.055f,.09f,.12f,.92f);
        public Color iconColor = Color.white;
        public Color cooldownColor = new Color(.01f,.025f,.04f,.8f);
        public Color timerColor = new Color(.95f,.97f,.98f,1);
        [SerializeField] private List<SlotView> slots = new List<SlotView>();
        private readonly InventoryStackCollection inventoryStacks = new InventoryStackCollection();
        private readonly List<string> visibleOwnedItems = new List<string>();
        private IReadOnlyList<string> VisibleOwnedItems()
        {
            var state = session != null ? session.State : null;
            if (state == null) return null;
            var adultCase = session.adultSuitcase;
            if (state.Age != LifeAge.Adult || adultCase == null || !adultCase.RequiresRoomPacking) return state.OwnedItems;
            visibleOwnedItems.Clear();
            foreach (var id in state.OwnedItems)
            {
                if (id == adultCase.suitcaseItemId && !adultCase.IsCollected) continue;
                // Packed files are inside the case; retain their underlying ID for existing weight semantics.
                if (id == adultCase.documentsItemId && adultCase.IsCollected) continue;
                visibleOwnedItems.Add(id);
            }
            return visibleOwnedItems;
        }
        private CanvasGroup visibility;
        private int displayedCount;
        public bool IsVisible { get; private set; }
        // Number of visible types, rather than the number of individually owned instances.
        public int DisplayedItemCount { get { return displayedCount; } }
        public bool NeedsInventoryRefresh
        { get { return !inventoryStacks.Matches(VisibleOwnedItems()); } }
        public float ReservedWidth
        {
            get { return displayedCount > 0 ? screenMargin.x + ((RectTransform)transform).sizeDelta.x + 20 : 0; }
        }

        [Serializable]
        private sealed class SlotView
        {
            public RectTransform root;
            public Image frame;
            public InventoryItemIcon icon;
            public Image cooldown;
            public Text timer;
            public Text quantity;
            public string itemId;
            public int quantityCount, deployedCount;
            public float remainingFraction;
        }
        private void Awake() { Build(); Refresh(); }
        private void OnEnable() { Refresh(); }
        private void LateUpdate() { Refresh(); }
        private void OnDisable()
        {
            IsVisible = false;
            if (visibility != null) visibility.alpha = 0;
        }
        private void ResolveSession()
        {
            if (session != null) return;
            var lab = GetComponentInParent<LabHud>();
            if (lab != null) session = lab.session;
        }
        // The reusable prefab is intentionally empty until an item is owned.
        public void Build()
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = screenMargin;
            visibility = GetComponent<CanvasGroup>();
            visibility.blocksRaycasts = false;
            visibility.interactable = false;
            Layout(displayedCount);
        }
        public void Refresh()
        {
            if (visibility == null) Build();
            ResolveSession();
            IsVisible = isActiveAndEnabled && session != null && session.State != null &&
                session.State.Mode == WorldMode.Side && !session.IsTransitioning && !session.IsChangingScene && !session.BookInputBlocked;
            visibility.alpha = IsVisible ? (session.MenuOpen ? pausedAlpha : 1) : 0;
            visibility.blocksRaycasts = false;
            visibility.interactable = false;
            inventoryStacks.Refresh(VisibleOwnedItems());
            displayedCount = inventoryStacks.Items.Count;
            EnsureSlots(displayedCount);
            for (int i = 0; i < slots.Count; i++)
            {
                SlotView slot = slots[i];
                bool owned = i < displayedCount;
                slot.root.gameObject.SetActive(owned);
                if (!owned)
                {
                    slot.itemId = "";
                    slot.remainingFraction = 0;
                    slot.quantityCount = slot.deployedCount = 0;
                    slot.timer.text = "";
                    slot.quantity.text = "";
                    continue;
                }
                var stack = inventoryStacks.Items[i];
                string id = stack.TypeId;
                slot.itemId = id;
                string iconId = InventoryItemCatalog.IconId(id);
                if (id == "suitcase" && session != null && session.State != null && session.State.Age == LifeAge.Adult)
                    iconId = "work_suitcase";
                slot.icon.SetItem(iconId);
                slot.icon.color = iconColor;
                slot.frame.color = slotColor;
                slot.quantityCount = stack.Count;
                slot.quantity.text = "×" + stack.Count;
                slot.quantity.color = timerColor;
                bool wand = id == "bubble_wand";
                float remaining = wand && session.bubbles != null ? session.bubbles.CooldownRemaining : 0;
                float fraction = wand && session.bubbles != null ? session.bubbles.CooldownNormalized : 0;
                bool cooling = remaining > 0;
                slot.remainingFraction = Mathf.Clamp01(fraction);
                slot.cooldown.gameObject.SetActive(cooling);
                slot.cooldown.color = cooldownColor;
                slot.timer.gameObject.SetActive(cooling);
                slot.timer.text = cooling ? remaining.ToString("0.0")+"s" : "";
                slot.timer.color = timerColor;
                slot.deployedCount = 0;
                bool placing = false;
                if (session.weights != null) foreach (var instanceId in stack.ItemIds)
                {
                    if (!session.weights.IsDeployed(instanceId)) continue;
                    slot.deployedCount++;
                    if (session.weights.HeldWeight != null && session.weights.HeldWeight.ItemId == instanceId) placing = true;
                }
                if (slot.deployedCount > 0)
                {
                    if (slot.deployedCount == stack.Count)
                        slot.icon.color = new Color(iconColor.r, iconColor.g, iconColor.b, iconColor.a * .35f);
                    slot.timer.gameObject.SetActive(true);
                    slot.timer.fontSize = stack.Count > 1 ? 12 : 13;
                    int placed = slot.deployedCount - (placing ? 1 : 0);
                    slot.timer.text = stack.Count == 1 ? (placing ? "PLACING" : "PLACED") :
                        placing ? (placed > 0 ? "PLACED " + placed + "/" + stack.Count + "\nPLACING 1" : "PLACING 1/" + stack.Count) :
                        "PLACED " + placed + "/" + stack.Count;
                }
                else slot.timer.fontSize = 22;
            }
            Layout(displayedCount);
        }
        public string DisplayedItemId(int index)
        {
            return index >= 0 && index < displayedCount && index < slots.Count ? slots[index].itemId : null;
        }
        public bool IsDisplaying(string id)
        { return FindSlot(id) >= 0; }
        public int DisplayedQuantity(string id)
        { int index = FindSlot(id); return index >= 0 ? slots[index].quantityCount : 0; }
        public string QuantityText(string id)
        { int index = FindSlot(id); return index >= 0 ? slots[index].quantity.text : ""; }
        public string PlacementText(string id)
        { int index = FindSlot(id); return index >= 0 && slots[index].deployedCount > 0 ? slots[index].timer.text : ""; }
        public string CooldownText(string id)
        {
            int index = FindSlot(id); return index >= 0 ? slots[index].timer.text : "";
        }
        public float CooldownFill(string id)
        {
            int index = FindSlot(id); return index >= 0 ? slots[index].remainingFraction : 0;
        }
        private int FindSlot(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < displayedCount && i < inventoryStacks.Items.Count; i++)
                if (inventoryStacks.Items[i].TypeId == id || inventoryStacks.Items[i].Contains(id)) return i;
            return -1;
        }
        private void EnsureSlots(int amount)
        {
            while (slots.Count < amount)
            {
                var slot = new SlotView();
                slot.frame = CreateImage("Item_"+slots.Count,transform,slotColor);
                slot.root = slot.frame.rectTransform;
                slot.icon = CreateRect("Icon",slot.root).gameObject.AddComponent<InventoryItemIcon>();
                slot.icon.raycastTarget = false;
                slot.cooldown = CreateImage("CooldownMask",slot.root,cooldownColor);
                slot.timer = CreateRect("Cooldown",slot.root).gameObject.AddComponent<Text>();
                slot.timer.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                slot.timer.fontSize = 22;
                slot.timer.alignment = TextAnchor.MiddleCenter;
                slot.timer.horizontalOverflow = HorizontalWrapMode.Overflow;
                slot.timer.verticalOverflow = VerticalWrapMode.Truncate;
                slot.timer.raycastTarget = false;
                slots.Add(slot);
            }
            // Old serialized HUD slots gain the badge without requiring a prefab or scene rewrite.
            foreach (var slot in slots) if (slot.quantity == null)
            {
                slot.quantity = CreateRect("Quantity", slot.root).gameObject.AddComponent<Text>();
                slot.quantity.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                slot.quantity.fontSize = 17;
                slot.quantity.fontStyle = FontStyle.Bold;
                slot.quantity.alignment = TextAnchor.LowerRight;
                slot.quantity.horizontalOverflow = HorizontalWrapMode.Overflow;
                slot.quantity.verticalOverflow = VerticalWrapMode.Overflow;
                slot.quantity.raycastTarget = false;
                var outline = slot.quantity.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0, 0, 0, .9f);
                outline.effectDistance = new Vector2(1, -1);
            }
        }
        private void Layout(int cells)
        {
            var rect = (RectTransform)transform;
            rect.anchoredPosition = screenMargin;
            if (cells <= 0) { rect.sizeDelta = Vector2.zero; return; }
            int cols = Mathf.Clamp(cells,1,Mathf.Max(1,columns));
            int rows = Mathf.CeilToInt((float)cells/cols);
            float size = Mathf.Max(40,slotSize);
            float gap = Mathf.Max(0,slotGap);
            rect.sizeDelta = new Vector2(cols*size+(cols-1)*gap,rows*size+(rows-1)*gap);
            for (int i = 0; i < cells && i < slots.Count; i++)
            {
                SlotView slot = slots[i];
                slot.root.anchoredPosition = new Vector2((i%cols)*(size+gap),(rows-1-i/cols)*(size+gap));
                slot.root.sizeDelta = Vector2.one*size;
                float iconSize = size*.72f;
                slot.icon.rectTransform.anchoredPosition = Vector2.one*(size-iconSize)*.5f;
                slot.icon.rectTransform.sizeDelta = Vector2.one*iconSize;
                slot.cooldown.rectTransform.anchoredPosition = Vector2.zero;
                slot.cooldown.rectTransform.sizeDelta = new Vector2(size,size*slot.remainingFraction);
                slot.timer.rectTransform.anchoredPosition = Vector2.zero;
                slot.timer.rectTransform.sizeDelta = Vector2.one*size;
                slot.quantity.rectTransform.anchoredPosition = new Vector2(5, 2);
                slot.quantity.rectTransform.sizeDelta = new Vector2(size - 10, 24);
            }
        }
        private static RectTransform CreateRect(string name,Transform parent)
        {
            var go = new GameObject(name,typeof(RectTransform));
            go.transform.SetParent(parent,false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            return rect;
        }
        private static Image CreateImage(string name,Transform parent,Color color)
        {
            var image = CreateRect(name,parent).gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = false; return image;
        }
    }
}
