using System.Collections.Generic;
namespace MirrorOfLife
{
    // Run-time progress is deliberately separate from resettable puzzle transforms.
    public sealed class SessionState
    {
        public LifeAge Age { get; private set; }
        public WorldMode Mode { get; set; }
        public bool CaneEquipped { get; set; }
        public readonly HashSet<string> CompletedPuzzles = new HashSet<string>();
        public readonly HashSet<string> GrowthNodes = new HashSet<string>();
        private readonly Dictionary<string, ItemStatus> items = new Dictionary<string, ItemStatus>();
        private readonly List<string> ownedItems = new List<string>();
        public IReadOnlyList<string> OwnedItems { get; private set; }
        public SessionState() : this(LifeAge.Child) { }
        public SessionState(LifeAge initialAge)
        {
            Age = initialAge; Mode = WorldMode.Room;
            OwnedItems = ownedItems.AsReadOnly();
        }
        public SessionState Clone()
        {
            var copy = new SessionState(Age) { Mode = Mode, CaneEquipped = CaneEquipped };
            foreach (var pair in items) copy.items.Add(pair.Key, pair.Value);
            copy.ownedItems.AddRange(ownedItems);
            copy.CompletedPuzzles.UnionWith(CompletedPuzzles);
            copy.GrowthNodes.UnionWith(GrowthNodes);
            return copy;
        }
        public ItemStatus Item(string id) { ItemStatus s; return items.TryGetValue(id, out s) ? s : ItemStatus.Available; }
        public bool Acquire(string id) { if (Item(id) != ItemStatus.Available) return false; items[id] = ItemStatus.Owned; ownedItems.Add(id); return true; }
        public bool Deliver(string id) { if (Item(id) != ItemStatus.Owned) return false; items[id] = ItemStatus.Delivered; ownedItems.Remove(id); if (id == "cane") CaneEquipped = false; return true; }
        // A dropped item can be collected again; delivered quest items stay permanent.
        public bool ReturnToWorld(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || Item(id) != ItemStatus.Owned) return false;
            items[id] = ItemStatus.Available; ownedItems.Remove(id);
            if (id == "cane") CaneEquipped = false;
            return true;
        }
        public bool CanUse(string id) { return Item(id) == ItemStatus.Owned; }
        public bool TryGrow(LifeAge expected, string nodeId)
        {
            if (Age != expected || Age == LifeAge.Elder || GrowthNodes.Contains(nodeId)) return false;
            GrowthNodes.Add(nodeId); Age = (LifeAge)((int)Age + 1); CaneEquipped = false; return true;
        }
    }

    public sealed class AirborneState
    {
        public int JumpsUsed { get; private set; }
        public bool IsAirborne { get; private set; }
        public float PeakFeetY { get; private set; }
        public bool TryJump(bool grounded, int allowed)
        {
            if (allowed <= 0 || (!grounded && JumpsUsed == 0) || JumpsUsed >= allowed) return false;
            JumpsUsed++; IsAirborne = true; return true;
        }
        public void Observe(float feetY) { if (!IsAirborne) { IsAirborne = true; PeakFeetY = feetY; } else PeakFeetY = UnityEngine.Mathf.Max(PeakFeetY, feetY); }
        public float Land(float feetY) { float drop = IsAirborne ? UnityEngine.Mathf.Max(0, PeakFeetY - feetY) : 0; Reset(feetY); return drop; }
        public void Reset(float feetY) { JumpsUsed = 0; IsAirborne = false; PeakFeetY = feetY; }
    }
}
