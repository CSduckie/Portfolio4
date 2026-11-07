using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MirrorOfLife
{
    [DefaultExecutionOrder(-75)]
    [DisallowMultipleComponent]
    public sealed class AdultMouseController : MonoBehaviour
    {
        public GameSession session;
        public string itemId = "mouse";
        [Tooltip("Age bitmask: Child=1, Student=2, Adult=4, Elder=8. Explicitly opt elder scenes in.")]
        public int allowedAgeMask = 4;
        public LayerMask obstacleMask = Physics.DefaultRaycastLayers;
        public AdultDraggableBlock[] targets = Array.Empty<AdultDraggableBlock>();
        public AdultDraggableBlock DraggedBlock { get; private set; }
        public bool IsDragging { get { return DraggedBlock != null; } }
        public bool BlocksPlayerInput { get { return IsDragging || releasedFrame == Time.frameCount; } }
        public bool PreviewValid { get; private set; }
        public bool PreviewPathClear { get; private set; }
        public bool PreviewOutsideMovementBounds { get; private set; }
        public Vector3 PreviewPosition { get; private set; }
        public string Prompt { get { return IsDragging ? (PreviewOutsideMovementBounds ? "Outside movement area / Move the whole block inside" :
            PreviewValid ? "Release mouse / Place here" : "Blocked path / Move clear of obstacles")
            + "   SHIFT / No snap   C / Cancel"
            : CanOperate ? "MOUSE / Drag outlined blocks; SHIFT disables snap" : ""; } }
        private readonly List<Vector3> path = new List<Vector3>();
        private Vector3 originalPosition, dragOffset, lastClearPosition;
        private Quaternion originalRotation;
        private Vector3 originalScale;
        private int dragRespawn, releasedFrame = -1;
        private LineRenderer preview;
        private Material previewMaterial;
        private bool CanOperate { get { return isActiveAndEnabled && session != null && session.State != null && session.side != null &&
            (allowedAgeMask & (1 << (int)session.State.Age)) != 0 && session.State.Mode == WorldMode.Side && session.SideRunning &&
            !(session.suitcase != null && session.suitcase.BlocksPlayerInput) && !(session.weights != null && session.weights.BlocksPlayerInput) &&
            !(session.adultSuitcase != null && session.adultSuitcase.BlocksPlayerInput) &&
            !string.IsNullOrEmpty(itemId) && session.State.CanUse(itemId); } }
        private void Awake() { ResolveSession(); }
        private void ResolveSession()
        {
            if (session != null) return;
            session = GetComponentInParent<GameSession>();
            if (session != null) return;
            GameSession found = null;
            foreach (var candidate in FindObjectsByType<GameSession>(FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene != gameObject.scene) continue;
                if (found != null) return;
                found = candidate;
            }
            session = found;
        }
        internal static AdultMouseController FindControllerFor(AdultDraggableBlock block)
        {
            if (block == null) return null;
            AdultMouseController found = null;
            foreach (var candidate in FindObjectsByType<AdultMouseController>(FindObjectsSortMode.None))
            {
                candidate.ResolveSession();
                if (candidate.gameObject.scene != block.gameObject.scene || candidate.session == null ||
                    candidate.session.gameObject.scene != block.gameObject.scene ||
                    (block.session != null && block.session != candidate.session)) continue;
                // Do not silently bind a prefab to one of several controllers.
                if (found != null) return null;
                found = candidate;
            }
            return found;
        }
        private void Start()
        {
            ResolveSession();
            foreach (var block in FindObjectsByType<AdultDraggableBlock>(FindObjectsSortMode.None)) RegisterTarget(block);
        }
        public bool RegisterTarget(AdultDraggableBlock block)
        {
            if (block == null || !block.gameObject.activeInHierarchy || FindControllerFor(block) != this ||
                (block.RegisteredController != null && block.RegisteredController != this)) return false;
            var registered = new List<AdultDraggableBlock>();
            if (targets != null)
                foreach (var target in targets)
                    if (target != null && !registered.Contains(target)) registered.Add(target);
            if (!registered.Contains(block)) registered.Add(block);
            targets = registered.ToArray(); block.RegisteredWith(this); return true;
        }
        public void UnregisterTarget(AdultDraggableBlock block)
        {
            if (block == null) return;
            if (DraggedBlock == block) CancelDrag();
            var registered = new List<AdultDraggableBlock>();
            if (targets != null)
                foreach (var target in targets)
                    if (target != null && target != block && !registered.Contains(target)) registered.Add(target);
            targets = registered.ToArray(); block.UnregisteredFrom(this);
        }
        private bool Supported(AdultDraggableBlock block)
        { return session.side.SupportCollider != null && session.side.SupportCollider.transform.IsChildOf(block.transform); }
        public bool CanBeginDrag(AdultDraggableBlock block)
        {
            if (!CanOperate || IsDragging || releasedFrame == Time.frameCount || block == null || !block.isActiveAndEnabled ||
                block.solid == null || !block.solid.enabled || block.solid.isTrigger || block.solid.transform != block.transform ||
                block.gameObject.scene != session.gameObject.scene || (block.session != null && block.session != session) ||
                (targets != null && targets.Length > 0 && Array.IndexOf(targets, block) < 0) || Supported(block) || block.RecoveryPending) return false;
            return true;
        }

        public bool TryGetHoveredBlock(out AdultDraggableBlock block)
        {
            block = null;
            if (!CanOperate || IsDragging || Mouse.current == null || session.sideCamera == null) return false;
            var point = Mouse.current.position.ReadValue();
            if (!session.sideCamera.pixelRect.Contains(point)) return false;
            RaycastHit hit;
            if (!Physics.Raycast(session.sideCamera.ScreenPointToRay(point), out hit, 1000, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            var candidate = hit.collider.GetComponentInParent<AdultDraggableBlock>();
            if (!CanBeginDrag(candidate)) return false;
            block = candidate; return true;
        }

        public bool TryBeginDrag(AdultDraggableBlock block)
        {
            if (!CanBeginDrag(block)) return false;
            block.PauseForDrag(session, obstacleMask);
            DraggedBlock = block; originalPosition = block.transform.position; originalRotation = block.transform.rotation;
            originalScale = block.transform.localScale; lastClearPosition = originalPosition; PreviewPosition = originalPosition;
            dragRespawn = session.checkpoints != null ? session.checkpoints.RespawnCount : 0;
            path.Clear(); path.Add(originalPosition);
            PreviewOutsideMovementBounds = !block.IsWithinMovementBounds(originalPosition, originalRotation);
            PreviewPathClear = true; PreviewValid = !PreviewOutsideMovementBounds;
            if (preview == null) preview = AdultPlacementGeometry.MakeOutline("Mouse placement preview", transform, out previewMaterial);
            preview.enabled = true; DrawPreview(); return true;
        }
        public bool UpdateDrag(Vector3 requested, bool allowSnap = true)
        {
            if (!IsDragging) return false;
            if (!CanOperate) { CancelDrag(); return false; }
            if (!AdultPlacementGeometry.Finite(requested))
            { PreviewValid = PreviewPathClear = PreviewOutsideMovementBounds = false; DrawPreview(); return false; }
            requested.z = originalPosition.z;
            // Resolve the slot before collision checks: a flush-fitting recess cannot
            // admit an unsnapped position, even when the pointer is within tolerance.
            Vector3 destination; bool snapped;
            bool resolved = DraggedBlock.ResolvePlacement(requested, out destination, out snapped, allowSnap);
            Vector3 candidate = resolved ? destination : requested;
            PreviewPosition = candidate;
            PreviewOutsideMovementBounds = !DraggedBlock.IsWithinMovementBounds(candidate, originalRotation);
            bool pathClear = resolved && !PreviewOutsideMovementBounds &&
                AdultPlacementGeometry.Sweep(DraggedBlock.solid, lastClearPosition, candidate, originalRotation, obstacleMask, session) &&
                AdultPlacementGeometry.Clear(DraggedBlock.solid, candidate, originalRotation, obstacleMask, session);
            if (!pathClear && snapped)
            {
                // Recesses are entered from above. A raised ledge is approached from the side.
                bool liftFirst = DraggedBlock.liftIntoRaisedSlots && candidate.y > lastClearPosition.y;
                Vector3 corner = liftFirst
                    ? new Vector3(lastClearPosition.x, candidate.y, originalPosition.z)
                    : new Vector3(candidate.x, lastClearPosition.y, originalPosition.z);
                bool cornerInside = DraggedBlock.IsWithinMovementBounds(corner, originalRotation);
                PreviewOutsideMovementBounds |= !cornerInside;
                pathClear = cornerInside && !PreviewOutsideMovementBounds &&
                    AdultPlacementGeometry.Sweep(DraggedBlock.solid, lastClearPosition, corner, originalRotation, obstacleMask, session) &&
                    AdultPlacementGeometry.Clear(DraggedBlock.solid, corner, originalRotation, obstacleMask, session) &&
                    AdultPlacementGeometry.Sweep(DraggedBlock.solid, corner, candidate, originalRotation, obstacleMask, session) &&
                    AdultPlacementGeometry.Clear(DraggedBlock.solid, candidate, originalRotation, obstacleMask, session);
                if (pathClear && (path[path.Count - 1] - corner).sqrMagnitude > .000001f) path.Add(corner);
            }
            PreviewPathClear = pathClear;
            if (pathClear)
            {
                lastClearPosition = candidate;
                if ((path[path.Count - 1] - candidate).sqrMagnitude > .000001f) path.Add(candidate);
            }
            PreviewValid = pathClear && resolved;
            DrawPreview(); return PreviewValid;
        }
        public bool TryRelease()
        {
            if (!IsDragging) return false;
            bool outsideArea = !DraggedBlock.IsWithinMovementBounds(PreviewPosition, originalRotation);
            bool valid = CanOperate && PreviewValid && DraggedBlock.isActiveAndEnabled && DraggedBlock.solid != null &&
                DraggedBlock.solid.enabled && !DraggedBlock.solid.isTrigger && !Supported(DraggedBlock) &&
                DraggedBlock.transform.position == originalPosition && DraggedBlock.transform.rotation == originalRotation &&
                DraggedBlock.transform.localScale == originalScale && AdultPlacementGeometry.Finite(PreviewPosition) && !outsideArea;
            if (valid)
            {
                // Only the starting pose may be outside: gravity can carry a block
                // beyond its drag area, and the next drag must be able to bring it back.
                for (int i = 1; i < path.Count && valid; i++)
                {
                    outsideArea = !DraggedBlock.IsWithinMovementBounds(path[i], originalRotation);
                    valid = !outsideArea && AdultPlacementGeometry.Sweep(DraggedBlock.solid, path[i - 1], path[i], originalRotation, obstacleMask, session);
                }
                valid = valid && AdultPlacementGeometry.Sweep(DraggedBlock.solid, lastClearPosition, PreviewPosition, originalRotation, obstacleMask, session) &&
                    AdultPlacementGeometry.Clear(DraggedBlock.solid, PreviewPosition, originalRotation, obstacleMask, session);
            }
            if (valid) DraggedBlock.CommitPlacement(PreviewPosition);
            CancelDrag(); Physics.SyncTransforms();
            if (session != null) session.Tell(valid ? "Block placed. It will fall until supported; drag it again to move it." :
                outsideArea ? "Outside movement area. Move the whole block inside before releasing." :
                "Blocked placement. The block stays at its original position.");
            return valid;
        }
        public void CancelDrag()
        {
            if (IsDragging)
            {
                DraggedBlock.ResumeAfterCancelledDrag();
                releasedFrame = Time.frameCount;
            }
            DraggedBlock = null; PreviewValid = PreviewPathClear = PreviewOutsideMovementBounds = false;
            path.Clear(); if (preview != null) preview.enabled = false;
        }
        public void Tick()
        {
            if (IsDragging && (!CanOperate || !DraggedBlock.isActiveAndEnabled || DraggedBlock.solid == null ||
                !DraggedBlock.solid.enabled || (session.checkpoints != null && session.checkpoints.RespawnCount != dragRespawn))) CancelDrag();
        }
        private bool MousePoint(out Vector3 point)
        {
            point = Vector3.zero;
            if (Mouse.current == null || session.sideCamera == null) return false;
            var ray = session.sideCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            float distance; var plane = new Plane(Vector3.forward, IsDragging ? originalPosition : session.side.transform.position);
            if (!plane.Raycast(ray, out distance)) return false;
            point = ray.GetPoint(distance); return true;
        }
        private void Update()
        {
            Tick(); if (!CanOperate) return;
            if (session.input != null && (session.input.CancelPressed || session.input.ResetPressed || session.input.RestartPressed || session.input.ReturnPressed))
            { CancelDrag(); return; }
            var mouse = Mouse.current; if (mouse == null) return;
            Vector3 point;
            if (!IsDragging && mouse.leftButton.wasPressedThisFrame && session.sideCamera != null)
            {
                RaycastHit hit; var ray = session.sideCamera.ScreenPointToRay(mouse.position.ReadValue());
                if (Physics.Raycast(ray, out hit, 1000, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    var block = hit.collider.GetComponentInParent<AdultDraggableBlock>();
                    if (TryBeginDrag(block) && MousePoint(out point)) dragOffset = originalPosition - point;
                    else if (block != null)
                        session.Tell(Supported(block) ? "Step off the block before dragging it." : "This block cannot be dragged right now.");
                }
            }
            bool allowSnap = Keyboard.current == null || !(Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
            if (IsDragging && MousePoint(out point)) UpdateDrag(point + dragOffset, allowSnap);
            if (IsDragging && mouse.leftButton.wasReleasedThisFrame) TryRelease();
        }
        private void DrawPreview()
        {
            if (preview != null && IsDragging) AdultPlacementGeometry.Draw(preview, DraggedBlock.solid, PreviewPosition, originalRotation,
                PreviewValid ? new Color(.3f, 1, .45f) : new Color(1, .22f, .2f));
        }
        private void OnDisable() { CancelDrag(); }
        private void OnDestroy()
        {
            if (targets != null)
                foreach (var block in targets) if (block != null) block.UnregisteredFrom(this);
            if (previewMaterial != null) Destroy(previewMaterial);
        }
    }
}
