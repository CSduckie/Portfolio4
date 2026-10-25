using System;
using UnityEngine;

namespace MirrorOfLife
{
    [RequireComponent(typeof(BoxCollider))]
    [AddComponentMenu("Mirror Of Life/Items/Portable Suitcase")]
    public sealed class PortableSuitcase : SideInteractable
    {
        public SuitcaseController owner;
        public BoxCollider solid;
        public Vector3 closedSize = new Vector3(1.8f, .9f, 1.8f);
        public Vector3 openSize = new Vector3(4.5f, .16f, 1.8f);
        public GameObject[] closedVisuals = Array.Empty<GameObject>();
        public GameObject[] openVisuals = Array.Empty<GameObject>();
        public bool IsOpen { get; private set; }
        public Vector3 CurrentSize { get { return SizeFor(IsOpen); } }

        public PortableSuitcase() { ageMask = 2; interactionRadius = 2.2f; displayName = "Lift suitcase"; }
        private void Awake() { ConfigureCollider(); ApplyShape(IsOpen); }
        public Vector3 SizeFor(bool open)
        {
            Vector3 size = open ? openSize : closedSize;
            return new Vector3(Mathf.Max(.05f, size.x), Mathf.Max(.05f, size.y), Mathf.Max(.05f, size.z));
        }
        private void ConfigureCollider()
        {
            if (solid == null) solid = GetComponent<BoxCollider>();
            if (solid != null) { solid.isTrigger = false; solid.center = Vector3.zero; }
        }
        public void ConfigureOwner(SuitcaseController controller)
        {
            owner = controller; session = controller != null ? controller.session : null;
            ConfigureCollider(); ApplyShape(IsOpen);
        }
        internal void ApplyPose(Vector3 position, Quaternion rotation, bool open)
        {
            transform.SetPositionAndRotation(position, rotation); ApplyShape(open);
            Physics.SyncTransforms();
        }
        private void ApplyShape(bool open)
        {
            IsOpen = open; ConfigureCollider();
            if (solid != null) solid.size = CurrentSize;
            Show(closedVisuals, !open); Show(openVisuals, open);
        }
        private void Show(GameObject[] visuals, bool value)
        {
            if (visuals == null) return;
            foreach (var visual in visuals)
                if (visual != null && !transform.IsChildOf(visual.transform)) visual.SetActive(value);
        }
        public override bool CanInteract(GameSession user)
        {
            return base.CanInteract(user) && owner != null && owner.isActiveAndEnabled &&
                owner.CanBeginHold(this);
        }
        public override string GetPrompt(GameSession user)
        {
            return owner != null ? owner.liftKey + " / Lift suitcase" : "Suitcase controller is not configured";
        }
        public override bool TryInteract(GameSession user)
        {
            user = ResolveSession(user);
            return CanInteract(user) && owner.TryBeginHold(this);
        }
    }
}
