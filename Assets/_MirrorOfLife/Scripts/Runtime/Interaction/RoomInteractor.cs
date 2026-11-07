using System.Collections.Generic;
using UnityEngine;
namespace MirrorOfLife
{
    public sealed class RoomInteractor : MonoBehaviour
    {
        public GameSession session;
        public Camera view;
        [Tooltip("Optional grid placement. Omit in scenes that use free positioning.")]
        public MirrorGridPlacement gridPlacement;
        [Header("Nearby block drop (opt-in)")]
        [Tooltip("Enable only in the child room that allows X to drop held building blocks nearby.")]
        public bool allowBlockDrop;
        [Min(.1f)] public float blockDropDistance = .9f;
        [Min(0f)] public float blockDropBelowEye = .55f;
        [Min(0f)] public float blockDropForwardSpeed = .6f;
        // Serialized compatibility references from the original single-block prototype.
        [HideInInspector] public Transform preview;
        [HideInInspector] public Renderer previewRenderer;
        public string Prompt { get; private set; }
        public LabInteractable HeldProp { get; private set; }
        // IsHolding remains the existing projection-prop contract. The case never enters that pipeline.
        public bool IsHolding { get { return HeldProp != null; } }
        private AdultSuitcasePickup RoomSuitcase { get { return session != null && session.adultSuitcase != null &&
            session.adultSuitcase.RequiresRoomPacking ? session.adultSuitcase.roomPickup : null; } }
        public bool IsCarryingRoomSuitcase { get { return RoomSuitcase != null && RoomSuitcase.IsHeld; } }
        public bool IsPlacing { get; private set; }
        public bool CanDropHeld
        {
            get
            {
                if (!allowBlockDrop || !IsHolding || IsPlacing || view == null || session == null ||
                    !session.RoomInputActive || session.State.Age != LifeAge.Child ||
                    (gridPlacement != null && gridPlacement.IsActive) ||
                    HeldProp.kind != InteractionKind.Move || HeldProp.GetComponent<BookProjectionSource>() != null ||
                    session.projection == null || session.projection.blocks == null) return false;
                var block = HeldProp.GetComponent<CarryableBlock>();
                return block != null && block.isActiveAndEnabled && block.State == CarryableBlockState.Held &&
                    System.Array.IndexOf(session.projection.blocks, block) >= 0;
            }
        }
        public bool BlocksRoomMovement
        {
            get { return IsPlacing || (RoomSuitcase != null && RoomSuitcase.IsAnimating) || ((IsHolding || IsCarryingRoomSuitcase) && session != null && session.input != null && session.input.PlacementPressed); }
        }
        public float PlacementDistance { get; private set; }
        private LabInteractable focus;
        private Quaternion heldHomeRotation;
        private Transform heldRoomParent;
        private bool bookPlacementLocked;
        private Plane bookPlacementPlane;

        private void Awake()
        {
            if(gridPlacement==null) gridPlacement=GetComponent<MirrorGridPlacement>();
            if(gridPlacement!=null) { gridPlacement.interactor=this; if(gridPlacement.session==null) gridPlacement.session=session; }
        }
        private void OnDisable()
        {
            if (RoomSuitcase != null) RoomSuitcase.CancelTemporaryInteraction();
            if ((gridPlacement != null && gridPlacement.IsActive) ||
                (HeldProp != null && HeldProp.GetComponent<BookProjectionSource>() != null)) ReturnHeld();
        }
        private void Update()
        {
            var adjustingBook = AdultBookProjection.AdjustingFor(session);
            if (adjustingBook != null) { Prompt = adjustingBook.Prompt; ClearFocus(); return; }
            if(gridPlacement!=null && gridPlacement.IsActive) gridPlacement.Tick();
            if (!session.RoomInputActive)
            { Prompt = ""; ClearFocus(); return; }
            if (RoomSuitcase != null && RoomSuitcase.OwnsRoomInput)
            {
                ClearFocus(); RoomSuitcase.HandleRoomInput(this); Prompt = RoomSuitcase.Prompt; return;
            }
            if (IsHolding && session.input.CancelPressed)
            { ReturnHeld(); session.Tell("Block returned to its home position."); return; }
            if (CanDropHeld && session.input.DropHeldPressed)
            {
                // Pause and resets win regardless of GameSession/RoomInteractor update order.
                if (!session.input.MenuPressed && !session.input.ResetPressed && !session.input.RestartPressed)
                    DropHeld();
                return;
            }
            if(IsPlacing && gridPlacement!=null && gridPlacement.IsActive)
            {
                ClearFocus();
                if(session.input.PlacementPressed) ConfirmPlacement();
                Prompt=gridPlacement.CanConfirm() ? "WASD / Move one cell   Q/Z / Rotate 90 degrees   LEFT CLICK / Confirm   C / Return" :
                    "Blocked placement / Move to clear cells   WASD / Move   Q/Z / Rotate   C / Return";
                return;
            }
            if (IsHolding)
            {
                RotateHeld(session.input.HeldRotation * session.tuning.heldRotationDegreesPerSecond * Time.deltaTime);
                if (IsPlacing)
                {
                    if (!bookPlacementLocked)
                        PlacementDistance = Mathf.Clamp(PlacementDistance + session.input.PlacementScroll * session.tuning.placementScrollSpeed,
                            session.tuning.placementMinDistance, session.tuning.placementMaxDistance);
                    UpdatePlacementPose();
                }
                if (session.input.PlacementPressed)
                {
                    if (IsPlacing) ConfirmPlacement();
                    else BeginPlacement(HeldProp);
                }
            }
            RaycastHit hit; LabInteractable next = null;
            if (!IsPlacing && Physics.Raycast(view.transform.position, view.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                next = hit.collider.GetComponentInParent<LabInteractable>();
            if (next != focus) { ClearFocus(); focus = next; if (focus != null) focus.Highlight(true); }
            Prompt = IsPlacing ? (HeldProp != null && HeldProp.GetComponent<BookProjectionSource>() != null
                    ? "MOUSE / Move book XY   Player and depth fixed   LEFT CLICK / Store   Q/Z T/G F/H / Rotate   C / Return"
                    : "LEFT CLICK / Confirm floating placement   WHEEL / Distance   Q/Z T/G F/H / Rotate   C / Return")
                : focus != null ? focus.Prompt
                : IsHolding ? "LEFT CLICK / Place block   Q/Z T/G F/H / Rotate   C / Return"
                : "E / Pick up    WASD / Explore    Mouse / Look";
            if (CanDropHeld) Prompt += "\nX / Drop nearby   C / Return home";
            if (focus != null && session.input.InteractPressed) focus.Interact(this);
        }
        private void ClearFocus() { if (focus != null) focus.Highlight(false); focus = null; }
        public bool PickUp(LabInteractable prop)
        {
            if (prop == null || session.State.Mode != WorldMode.Room || session.IsTransitioning || session.MenuOpen || IsHolding || (RoomSuitcase != null && RoomSuitcase.OwnsRoomInput)) return false;
            heldHomeRotation = prop.transform.rotation;
            var carryable = prop.GetComponent<CarryableBlock>();
            var book = prop.GetComponent<BookProjectionSource>();
            if (carryable != null && session.projection != null && !session.projection.CanRemoveBlock(carryable))
            { session.Tell("Move Jay onto safe ground before picking up this supporting book."); return false; }
            heldRoomParent = carryable != null ? carryable.RoomParent : prop.transform.parent;
            if(carryable!=null && session.projection!=null) session.projection.RemoveBlock(carryable);
            if (carryable != null) carryable.Hold();
            HeldProp = prop; prop.IsHeld = true; IsPlacing = false; bookPlacementLocked = false; ClearFocus();
            prop.transform.SetParent(view.transform, true);
            prop.transform.localPosition = session.tuning.carryOffset;
            prop.transform.localRotation = Quaternion.identity;
            if (carryable == null)
            {
                var collider = prop.GetComponent<Collider>();
                if (collider != null) collider.enabled = false;
            }
            if (book != null && book.isActiveAndEnabled) session.State.Acquire("book");
            session.Tell(CanDropHeld ? "Block held. Left click places it in the mirror; X drops it nearby; C returns it home." :
                gridPlacement!=null && gridPlacement.isActiveAndEnabled ? "Block held. Left click opens the mirror grid. WASD moves one cell; Q/Z rotates 90 degrees." :
                book != null ? "Book held. Left click to move it left, right, up or down at fixed depth. Preview on the right; Q/Z, T/G, F/H rotate." :
                "Block held. Left click to place, then click again to leave it floating. Rotation: Q/Z, T/G, F/H.");
            session.Notify(); return true;
        }
        public bool DropHeld()
        {
            if (!CanDropHeld || (session.input != null && (session.input.CancelPressed || session.input.MenuPressed ||
                session.input.ResetPressed || session.input.RestartPressed))) return false;
            var prop = HeldProp;
            var block = prop.GetComponent<CarryableBlock>();
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .0001f)
                forward = Vector3.ProjectOnPlane(session.room != null ? session.room.transform.forward : transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .0001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 releasePosition;
            if (!TryFindBlockDropPosition(block, forward, out releasePosition))
            {
                session.Tell("Not enough room to drop the block. Step back or face a clear space.");
                return false;
            }
            Quaternion releaseRotation = prop.transform.rotation;
            prop.transform.SetPositionAndRotation(releasePosition, releaseRotation);
            block.ReleaseToGravity();
            // Synchronize the newly dynamic body before interpolation or the next physics step.
            var body = block.Body;
            body.position = releasePosition; body.rotation = releaseRotation;
            body.linearVelocity = forward * Mathf.Max(0f, blockDropForwardSpeed);
            body.angularVelocity = Vector3.zero;
            prop.IsHeld = false; prop.Highlight(false);
            HeldProp = null; IsPlacing = false; bookPlacementLocked = false; ClearFocus();
            Prompt = "E / Pick up    WASD / Explore    Mouse / Look";
            Physics.SyncTransforms();
            // PickUp already removed this block's projection. Other confirmed blocks remain untouched.
            session.projection.UpdatePreview();
            session.Notify();
            session.Tell("Block dropped nearby. Aim at it and press E to pick it up again.");
            return true;
        }
        private bool IsBlockDropObstacle(Collider other, Transform block)
        {
            if (other == null || other.isTrigger || other.transform.IsChildOf(block)) return false;
            Transform actor = session.room != null ? session.room.transform : transform;
            return !other.transform.IsChildOf(actor);
        }
        private bool TryFindBlockDropPosition(CarryableBlock block, Vector3 forward, out Vector3 position)
        {
            position = Vector3.zero;
            Transform source = block.transform;
            Vector3 heldPosition = source.position;
            Quaternion heldRotation = source.rotation;
            float radius = .05f;
            // Held colliders are disabled; derive a conservative radius from the real world mesh.
            foreach (var filter in block.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null)
                    foreach (var vertex in filter.sharedMesh.vertices)
                        radius = Mathf.Max(radius, Vector3.Distance(heldPosition, filter.transform.TransformPoint(vertex)));
            var actor = session.room != null ? session.room.GetComponent<CharacterController>() : GetComponent<CharacterController>();
            float actorRadius = actor != null ? actor.radius * Mathf.Max(Mathf.Abs(actor.transform.lossyScale.x),
                Mathf.Abs(actor.transform.lossyScale.z)) : .3f;
            float nearest = actorRadius + radius + .04f;
            float farthest = Mathf.Max(.1f, blockDropDistance);
            if (farthest < nearest) return false;
            Vector3 eye = view.transform.position;
            float queryRadius = radius + .015f;
            try
            {
                Physics.SyncTransforms();
                // SphereCast ignores initial overlaps, so reject external obstacles at its origin first.
                foreach (var other in Physics.OverlapSphere(eye, queryRadius, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                    if (IsBlockDropObstacle(other, source)) return false;
                for (int sample = 0; sample < 4; sample++)
                {
                    float distance = Mathf.Lerp(farthest, nearest, sample / 3f);
                    Vector3 candidate = eye + forward * distance - Vector3.up * Mathf.Max(0f, blockDropBelowEye);
                    Vector3 delta = candidate - eye;
                    bool blocked = false;
                    foreach (var hit in Physics.SphereCastAll(eye, queryRadius, delta.normalized, delta.magnitude,
                        Physics.AllLayers, QueryTriggerInteraction.Ignore))
                        if (IsBlockDropObstacle(hit.collider, source)) { blocked = true; break; }
                    if (blocked) continue;
                    source.SetPositionAndRotation(candidate, heldRotation);
                    if (!block.CanOccupyCurrentPose()) continue;
                    position = candidate;
                    return true;
                }
                return false;
            }
            finally
            {
                // A rejected candidate must leave the held pose, parent, colliders and state unchanged.
                source.SetPositionAndRotation(heldPosition, heldRotation);
                Physics.SyncTransforms();
            }
        }
        public bool RotateHeld(Vector3 axisDegrees)
        {
            if (!IsHolding || session.State.Mode != WorldMode.Room || session.MenuOpen || session.IsTransitioning) return false;
            if(gridPlacement!=null && gridPlacement.IsActive) return false;
            HeldProp.transform.localRotation = HeldProp.transform.localRotation * Quaternion.Euler(axisDegrees);
            return true;
        }
        public bool BeginPlacement(LabInteractable prop = null)
        {
            if (session.State.Mode != WorldMode.Room || session.MenuOpen || session.IsTransitioning) return false;
            if (!IsHolding && !PickUp(prop)) return false;
            if (prop != null && HeldProp != prop) return false;
            if (IsPlacing) return true;
            var carryable = HeldProp.GetComponent<CarryableBlock>();
            if (carryable != null) carryable.BeginPlacement();
            else HeldProp.transform.SetParent(heldRoomParent, true);
            IsPlacing = true;
            PlacementDistance = Mathf.Clamp(session.tuning.placementDistance,
                session.tuning.placementMinDistance, session.tuning.placementMaxDistance);
            if(gridPlacement!=null && gridPlacement.isActiveAndEnabled)
            {
                if(!gridPlacement.Begin(HeldProp)) { ReturnHeld(); session.Tell("The block does not fit the visible mirror grid."); return false; }
                session.Tell("WASD moves one cell. Q/Z rotates 90 degrees. Left click confirms; C returns the block.");
                return true;
            }
            var book = HeldProp.GetComponent<BookProjectionSource>();
            if (book != null)
            {
                var mirror = session.projection != null ? session.projection.mirrorSurface : null;
                if (mirror == null) { ReturnHeld(); session.Tell("A mirror is needed to place this book."); return false; }
                bookPlacementPlane = new Plane(mirror.forward, mirror.position - mirror.forward * Mathf.Max(.1f, book.placementMirrorDistance));
                bookPlacementLocked = true;
                // Even if the view initially faces away, keep the source on its
                // fixed plane until the player aims back at a valid intersection.
                PositionBookOnPlane(HeldProp.transform.position);
            }
            UpdatePlacementPose();
            session.Tell(bookPlacementLocked
                ? "Stay in place and aim to move the book left, right, up or down. Q/Z, T/G, F/H rotate. Left click stores it; C returns it."
                : "Aim and use the wheel to position the block. Left click confirms; C returns it.");
            return true;
        }
        public bool UpdatePlacementPose()
        {
            if (!IsPlacing || HeldProp == null || session.State.Mode != WorldMode.Room ||
                session.MenuOpen || session.IsTransitioning || (gridPlacement != null && gridPlacement.IsActive)) return false;
            if (bookPlacementLocked)
            {
                var ray = new Ray(view.transform.position, view.transform.forward);
                float distance;
                if (!bookPlacementPlane.Raycast(ray, out distance)) return false;
                PositionBookOnPlane(ray.GetPoint(distance));
            }
            else HeldProp.transform.position = view.transform.position + view.transform.forward * PlacementDistance;
            return true;
        }
        private void PositionBookOnPlane(Vector3 point)
        {
            var book = HeldProp.GetComponent<BookProjectionSource>();
            if (book.placementEdgeInset > 0f)
            {
                var mirror = session.projection.mirrorSurface;
                Vector3 local = mirror.InverseTransformPoint(point);
                float limit = .5f - Mathf.Clamp(book.placementEdgeInset, 0f, .45f);
                local.x = Mathf.Clamp(local.x, -limit, limit);
                local.y = Mathf.Clamp(local.y, -limit, limit);
                local.z = 0f;
                point = mirror.TransformPoint(local);
            }
            HeldProp.transform.position = bookPlacementPlane.ClosestPointOnPlane(point);
        }
        public bool ConfirmPlacement()
        {
            if (!IsPlacing || HeldProp == null || session.State.Mode != WorldMode.Room || session.MenuOpen || session.IsTransitioning) return false;
            var prop = HeldProp; var carryable = prop.GetComponent<CarryableBlock>();
            if (carryable == null)
            { session.Tell("This block needs a CarryableBlock component before floating placement."); return false; }
            if(gridPlacement!=null && gridPlacement.IsActive && !gridPlacement.CanConfirm())
            { session.Tell("That grid cell overlaps terrain, Jay or another block. Move to clear cells before confirming."); return false; }
            if (!carryable.CanOccupyCurrentPose())
            { session.Tell("Placement overlaps the room, another block or the player. Aim at a clear space."); return false; }
            var book = prop.GetComponent<BookProjectionSource>();
            bool isBook = book != null && book.isActiveAndEnabled;
            if (isBook)
            {
                List<Vector2> hull;
                if (session.projection == null || !session.projection.TryGetProjectedHull(prop, out hull))
                { session.Tell("Move the book's centre in front of the mirror to create its projection."); return false; }
                string reason;
                if (!ProjectedPlacementValidator.CanPlace(session, prop, hull, out reason))
                { session.Tell(reason); return false; }
            }
            bool storeInMirror=(gridPlacement!=null && gridPlacement.isActiveAndEnabled) || (isBook && book.storeInMirror);
            if(storeInMirror) carryable.StoreInMirror(session.projection.mirrorSurface);
            else carryable.Suspend();
            if(session.projection!=null) session.projection.ConfirmBlock(carryable);
            if(gridPlacement!=null) gridPlacement.Stop();
            prop.IsHeld = false; HeldProp = null; IsPlacing = false; bookPlacementLocked = false; ClearFocus();
            session.Notify();
            session.Tell(storeInMirror ? "Block stored in the mirror. Place another block, or enter the mirror. Stored blocks eject when you return." : "Block placed. Pick up another block, or enter the mirror.");
            return true;
        }
        public void ReturnHeld()
        {
            if(gridPlacement!=null) gridPlacement.Stop();
            if (HeldProp == null) return;
            var prop = HeldProp; HeldProp = null; IsPlacing = false; bookPlacementLocked = false; prop.IsHeld = false; ClearFocus();
            var carryable = prop.GetComponent<CarryableBlock>();
            if (carryable != null) carryable.ReturnHome(prop.homePosition,
                (gridPlacement!=null && gridPlacement.isActiveAndEnabled) || prop.GetComponent<BookProjectionSource>() != null
                    ? carryable.HomeRotation : heldHomeRotation);
            else
            {
                prop.transform.SetParent(heldRoomParent, true);
                prop.transform.SetPositionAndRotation(prop.homePosition, heldHomeRotation);
                prop.Refresh();
            }
            if (session.projection != null) session.projection.CancelEntry();
            session.Notify();
        }
        public void ReleaseForRoom()
        {
            // Called only after the exit animation and room actor handoff have committed.
            if (session.State.Mode != WorldMode.Room || session.IsTransitioning) return;
            if(gridPlacement!=null) gridPlacement.Stop();
            var released = new HashSet<CarryableBlock>();
            if (session.projection != null && session.projection.blocks != null)
                foreach (var block in session.projection.blocks)
                    if (block != null && (block.IsSuspended || block.IsEntryFrozen))
                    { if(block.IsStoredInMirror) block.EjectFromMirror(); else block.ReleaseToGravity(); released.Add(block); }
            if (HeldProp != null)
            {
                var prop = HeldProp; HeldProp = null; prop.IsHeld = false;
                var block = prop.GetComponent<CarryableBlock>();
                if (block != null && !released.Contains(block)) block.ReleaseToGravity();
                else if (block == null)
                {
                    prop.transform.SetParent(heldRoomParent, true);
                    var collider = prop.GetComponent<Collider>(); if (collider != null) collider.enabled = true;
                }
            }
            IsPlacing = false; bookPlacementLocked = false; ClearFocus(); session.Notify();
        }
        public void CancelPlacement() { ReturnHeld(); if (preview != null) preview.gameObject.SetActive(false); }
    }
}


