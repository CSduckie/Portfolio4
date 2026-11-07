using UnityEngine;
namespace MirrorOfLife
{
    public enum InteractionKind { Mirror, Move, Rotate, Open, Acquire, Deliver, Cane, Inspect }
    public sealed class LabInteractable : MonoBehaviour
    {
        public GameSession session;
        public InteractionKind kind;
        public string displayName;
        [TextArea] public string description;
        [Tooltip("Optional childhood inspection subtitle. On open animated furniture, E shows this description and keeps the lid open.")]
        public ChildhoodRoomSubtitle inspectSubtitle;
        public string itemId;
        [Tooltip("Acquire interactions require this owned item when configured.")]
        public string requiredItemId = "";
        [Tooltip("Age bitmask: Child=1, Student=2, Adult=4, Elder=8")] public int ageMask = 15;
        public WorldLink[] stageLinks;
        public Vector3 homePosition;
        public Vector3 placedPosition;
        public Renderer visual;
        public bool IsHeld { get; internal set; }
        private bool open;
        private MaterialPropertyBlock block;
        private readonly System.Collections.Generic.Dictionary<Collider, bool> pickupColliderDefaults =
            new System.Collections.Generic.Dictionary<Collider, bool>();
        private void Awake()
        {
            // Capture before session Start notifications can store a carried inventory object.
            if (kind != InteractionKind.Acquire && kind != InteractionKind.Cane) return;
            foreach (var collider in GetComponentsInChildren<Collider>(true))
                pickupColliderDefaults[collider] = collider.transform == transform || collider.enabled;
        }
        public WorldLink Link { get { return stageLinks != null && stageLinks.Length > (int)session.State.Age ? stageLinks[(int)session.State.Age] : null; } }
        public bool AgeAllowed { get { return (ageMask & (1 << (int)session.State.Age)) != 0; } }
        public string Prompt
        {
            get
            {
                if (!AgeAllowed) return displayName + " / Not available at this age";
                var furniture = GetComponent<AnimatedRoomFurniture>();
                if (furniture != null) return furniture.Prompt;
                var childhoodConsole = GetComponent<ChildhoodGameConsole>();
                if (childhoodConsole != null) return childhoodConsole.Prompt;
                var clue = GetComponent<ElderBookClue>();
                if (clue != null) return clue.Prompt;
                var elderCane = GetComponent<ElderCaneController>();
                if (elderCane != null) return elderCane.Prompt;
                var suitcasePickup = GetComponent<AdultSuitcasePickup>();
                if (suitcasePickup != null) return suitcasePickup.Prompt;
                var book = GetComponent<AdultBookProjection>();
                if (book != null) return book.Prompt;
                if (kind == InteractionKind.Acquire && !string.IsNullOrEmpty(requiredItemId) && !session.State.CanUse(requiredItemId))
                    return "Bring " + requiredItemId + " first / " + displayName;
                if (kind == InteractionKind.Acquire && session.State.Item(itemId) != ItemStatus.Available) return displayName + " / " + session.State.Item(itemId);
                var containedPickup = kind == InteractionKind.Acquire ? GetComponent<DrawerContainedPickup>() : null;
                if (containedPickup != null && !containedPickup.IsDrawerAccessible) return containedPickup.BlockedPrompt;
                if (kind == InteractionKind.Deliver) return "E / Deliver test token";
                if (kind == InteractionKind.Cane) return session.State.CaneEquipped ? "E / Put cane away" : "E / Use cane (elder only)";
                return "E / " + displayName;
            }
        }
        public bool Interact(RoomInteractor user)
        {
            if (session == null || session.State == null || session.IsChangingScene || session.IsTransitioning || session.MenuOpen) return false;
            if (!AgeAllowed) { session.Tell("This object has no defined use at this age."); return false; }
            var furniture = GetComponent<AnimatedRoomFurniture>();
            if (furniture != null) return furniture.TryInteract(user);
            var childhoodConsole = GetComponent<ChildhoodGameConsole>();
            if (childhoodConsole != null) return childhoodConsole.TryInteract(user);
            var clue = GetComponent<ElderBookClue>();
            if (clue != null) return clue.TryRead(user != null ? user.session : null);
            var elderCane = GetComponent<ElderCaneController>();
            if (elderCane != null) return elderCane.TryToggle(user);
            var suitcasePickup = GetComponent<AdultSuitcasePickup>();
            if (suitcasePickup != null) return suitcasePickup.TryCollect(user);
            var book = GetComponent<AdultBookProjection>();
            if (book != null) return book.TryBeginAdjustment();
            switch (kind)
            {
                case InteractionKind.Mirror: session.EnterSide(); break;
                case InteractionKind.Move: return user.PickUp(this);
                case InteractionKind.Rotate:
                case InteractionKind.Open:
                    if (Link != null && Link.TrySet(1 - Link.State)) { open = Link.State == 1; transform.rotation = Quaternion.Euler(0, open ? 45 : 0, 0); session.Tell(description); } break;
                case InteractionKind.Acquire:
                    var containedPickup = GetComponent<DrawerContainedPickup>();
                    if (containedPickup != null && !containedPickup.CanAcquire(user))
                    { session.Tell(containedPickup.BlockedPrompt); return false; }
                    if (!string.IsNullOrEmpty(requiredItemId) && !session.State.CanUse(requiredItemId))
                    { session.Tell("Bring " + requiredItemId + " before collecting " + displayName + "."); return false; }
                    if (session.State.Acquire(itemId)) session.Tell("Item acquired. Its inventory state survives switching and puzzle reset.");
                    else session.Tell("This item is already " + session.State.Item(itemId) + "."); break;
                case InteractionKind.Deliver:
                    session.Tell(session.State.Deliver(itemId) ? "Token delivered. It will not respawn after switching, reset or growth." : "Bring the test token first; a delivered item cannot be delivered again."); break;
                case InteractionKind.Cane:
                    if (session.State.Item("cane") == ItemStatus.Available) session.State.Acquire("cane");
                    if (session.State.CanUse("cane")) { session.State.CaneEquipped = !session.State.CaneEquipped; session.Tell(session.State.CaneEquipped ? "Cane equipped: configured slopes are now allowed. Jumping and fall limits are unchanged." : "Cane put away: uphill movement is blocked."); } break;
                case InteractionKind.Inspect when inspectSubtitle != null:
                    inspectSubtitle.Show(description, fadeOut: true);
                    return true;
                default: session.Tell(description); break;
            }
            session.Notify(); return true;
        }
        public void Refresh()
        {
            // Imported furniture owns its animated Motion pose and child colliders.
            // Legacy WorldLink's 45-degree root rotation must never overwrite it.
            if (GetComponent<AnimatedRoomFurniture>() != null) return;
            var carryable = GetComponent<CarryableBlock>();
            if (Link != null)
            {
                if (kind == InteractionKind.Move) { if (!IsHeld && carryable == null) transform.position = homePosition; }
                else transform.rotation = Quaternion.Euler(0, Link.State == 0 ? 0 : 45, 0);
            }
            var suitcasePickup = GetComponent<AdultSuitcasePickup>();
            var elderCane = GetComponent<ElderCaneController>();
            bool canePickup = elderCane != null && elderCane.collectOnInteract;
            bool inventoryPickup = kind == InteractionKind.Acquire || canePickup;
            bool available = canePickup ? session.State.Item(ElderCaneController.BatItemId) == ItemStatus.Available :
                suitcasePickup != null ? !suitcasePickup.IsCollected :
                kind != InteractionKind.Acquire || session.State.Item(itemId) == ItemStatus.Available;
            if (visual != null) visual.enabled = available;
            if (inventoryPickup || suitcasePickup != null)
                foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = available;
            if (inventoryPickup)
            {
                var containedPickup = kind == InteractionKind.Acquire ? GetComponent<DrawerContainedPickup>() : null;
                bool accessible = containedPickup == null || containedPickup.IsDrawerAccessible;
                foreach (var collider in GetComponentsInChildren<Collider>(true))
                {
                    // Keep intentionally disabled authored colliders disabled when returned to the room.
                    if (!pickupColliderDefaults.ContainsKey(collider))
                        pickupColliderDefaults.Add(collider, collider.transform == transform || collider.enabled);
                    collider.enabled = available && !IsHeld && accessible && pickupColliderDefaults[collider];
                }
            }
            else if (carryable != null && kind == InteractionKind.Move) carryable.RefreshColliderState();
            else
            {
                var containedPickup = kind == InteractionKind.Acquire ? GetComponent<DrawerContainedPickup>() : null;
                var c = GetComponent<Collider>();
                if (c != null) c.enabled = available && !IsHeld &&
                    (containedPickup == null || containedPickup.IsDrawerAccessible);
            }
        }
        public void Highlight(bool selected)
        {
            var childhoodHighlight = GetComponent<ChildhoodRoomHighlight>();
            if (childhoodHighlight != null)
            {
                childhoodHighlight.SetSelected(selected);
                if (childhoodHighlight.OwnsHighlight) return;
            }
            if (visual == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            visual.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", selected ? new Color(0.2f, 0.45f, 0.45f) : Color.black);
            visual.SetPropertyBlock(block);
        }
        private void Start() { session.Changed += Refresh; Refresh(); }
        private void OnDestroy() { if (session != null) session.Changed -= Refresh; }
    }
}
