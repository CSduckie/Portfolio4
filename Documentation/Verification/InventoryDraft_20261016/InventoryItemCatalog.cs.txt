using System.Collections.Generic;

namespace MirrorOfLife
{
    // Ownership remains per physical item. Only explicitly equivalent items share a HUD slot.
    public static class InventoryItemCatalog
    {
        public const string StudentWeightType = "student_weight";

        public static string TypeId(string itemId)
        {
            switch (itemId)
            {
                case "student_weight_1":
                case "student_weight_2":
                case "student_weight_3": return StudentWeightType;
                default: return itemId;
            }
        }

        public static string IconId(string typeId)
        { return typeId == StudentWeightType ? "student_weight_1" : typeId; }
    }

    public sealed class InventoryStack
    {
        private readonly List<string> itemIds = new List<string>();
        public string TypeId { get; private set; }
        public IReadOnlyList<string> ItemIds { get; private set; }
        public int Count { get { return itemIds.Count; } }
        internal InventoryStack(string typeId) { TypeId = typeId; ItemIds = itemIds.AsReadOnly(); }
        internal void Add(string itemId) { itemIds.Add(itemId); }
        public bool Contains(string itemId) { return itemIds.Contains(itemId); }
    }

    // Rebuild only when owned identities change; placement and cooldown remain live HUD state.
    public sealed class InventoryStackCollection
    {
        private readonly List<string> sourceIds = new List<string>();
        private readonly List<InventoryStack> stacks = new List<InventoryStack>();
        private readonly Dictionary<string, InventoryStack> byType = new Dictionary<string, InventoryStack>();
        private readonly HashSet<string> seenIds = new HashSet<string>();
        public IReadOnlyList<InventoryStack> Items { get; private set; }
        public InventoryStackCollection() { Items = stacks.AsReadOnly(); }

        public bool Matches(IReadOnlyList<string> ownedItems)
        {
            int count = ownedItems != null ? ownedItems.Count : 0;
            if (sourceIds.Count != count) return false;
            for (int i = 0; i < count; i++) if (sourceIds[i] != ownedItems[i]) return false;
            return true;
        }

        public bool Refresh(IReadOnlyList<string> ownedItems)
        {
            if (Matches(ownedItems)) return false;
            sourceIds.Clear(); stacks.Clear(); byType.Clear(); seenIds.Clear();
            if (ownedItems == null) return true;
            foreach (var itemId in ownedItems)
            {
                sourceIds.Add(itemId);
                if (string.IsNullOrWhiteSpace(itemId) || !seenIds.Add(itemId)) continue;
                string typeId = InventoryItemCatalog.TypeId(itemId);
                InventoryStack stack;
                if (!byType.TryGetValue(typeId, out stack))
                {
                    stack = new InventoryStack(typeId); byType.Add(typeId, stack); stacks.Add(stack);
                }
                stack.Add(itemId);
            }
            return true;
        }
    }
}
