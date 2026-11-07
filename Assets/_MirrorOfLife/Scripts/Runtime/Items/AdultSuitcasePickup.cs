using UnityEngine;

namespace MirrorOfLife
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Mirror Of Life/Adult/Suitcase Room Pickup")]
    public sealed class AdultSuitcasePickup : MonoBehaviour
    {
        public enum PackingPhase { WorldClosed, Held, Opening, Open, Packing, Closing, Collected }
        public GameSession session;
        public AdultSuitcaseController owner;
        [Header("Adult room packing (opt-in; enable only in Level03)")]
        public bool enablePackingWorkflow;
        public string packedPuzzleId = "adult_suitcase_packed";
        [Tooltip("The existing solid room floor. Placement never accepts a table or another prop.")]
        public Collider placementFloor;
        [Tooltip("The new case's visual-only subtree; excludes the retained legacy greybox MeshFilter.")]
        public Transform caseVisual;
        [Tooltip("A real lid hinge beneath this pickup. Do not assign the whole case.")]
        public Transform lidPivot;
        [Tooltip("Optional connected-model telescoping handle. A separate branch from the lid; authored in its extended pose.")]
        public Transform handleSlide;
        [Tooltip("Retraction offset in handleSlide.parent local coordinates; derive from the actual Unity import.")]
        public Vector3 retractedLocalOffset = Vector3.zero;
        [Tooltip("A point inside the open case, beneath this pickup.")]
        public Transform packingTarget;
        [Tooltip("WorkDocuments' visual-only subtree; its original object is never moved.")]
        public Transform documentsVisual;
        public Vector3 heldLocalPosition = new Vector3(.28f, -.35f, .72f);
        public Vector3 heldLocalEuler = new Vector3(0, 180, 0);
        public Vector3 floorEulerOffset = Vector3.zero;
        public Vector3 lidOpenEuler = new Vector3(-105, 0, 0);
        [Tooltip("Source work papers lie in local XZ; tilt their top face toward the camera while entering the case.")]
        public Vector3 documentFlightStartEuler = new Vector3(-65, 0, 0);
        [Min(.05f)] public float openSeconds = .55f, packSeconds = .8f, closeSeconds = .45f;
        [Min(.2f)] public float placeDistance = 1f;
        [Min(.005f)] public float floorClearance = .015f;
        [Min(0)] public float documentFlightArc = .22f;
        [Range(.05f, 1f)] public float packedDocumentScale = .5f;
        public LayerMask placementMask = Physics.DefaultRaycastLayers;
        [Header("Safe cancellation")]
        [Range(.25f, 2f)] public float cancelSearchRadius = 1.5f;
        public bool WaitingForClearHome { get { return waitingForClearHome; } }
        public PackingPhase Phase { get { return phase; } }
        public bool IsCollected { get { return owner != null && owner.IsCollected; } }
        public bool IsPacked { get { return session != null && session.State != null &&
            !string.IsNullOrWhiteSpace(packedPuzzleId) && session.State.CompletedPuzzles.Contains(packedPuzzleId); } }
        public bool IsHeld { get { return enablePackingWorkflow && phase == PackingPhase.Held; } }
        public bool IsAnimating { get { return enablePackingWorkflow && (phase == PackingPhase.Opening ||
            phase == PackingPhase.Packing || phase == PackingPhase.Closing); } }
        public bool OwnsRoomInput { get { return IsHeld || IsAnimating; } }
        internal bool CanCommitPacking { get { return enablePackingWorkflow && phase == PackingPhase.Closing &&
            phaseTime >= Mathf.Max(.05f, closeSeconds) + HandleSlideDuration && HasDocuments && user != null; } }
        private bool HasDocuments { get { return session != null && session.State != null && owner != null &&
            !string.IsNullOrWhiteSpace(owner.documentsItemId) && session.State.CanUse(owner.documentsItemId); } }
        private PackingPhase phase;
        private LabInteractable interactable;
        private BoxCollider solid;
        private RoomInteractor user;
        private Transform homeParent;
        private Vector3 homePosition, homeScale, homeWorldScale;
        private Quaternion homeRotation, lidClosedRotation;
        private const float HandleSlideSeconds = .25f;
        private float HandleSlideDuration { get { return handleSlide != null ? HandleSlideSeconds : 0f; } }
        private Vector3 handleExtendedLocalPosition;
        private Bounds openingBounds;
        private float phaseTime;
        private bool initialized, cancelling;
        private bool waitingForClearHome, caseVisualWasActive;
        private float nextHomeRetry;
        private int releasedFrame = -1;
        private Transform flyingDocuments;
        private Vector3 flightStart;
        private Vector3 flightBaseScale;
        private Quaternion flightStartRotation;

        public string Prompt
        {
            get
            {
                if (!enablePackingWorkflow) return IsCollected ? "Suitcase collected / V deploys it in the mirror world"
                    : session != null && session.State != null && owner != null && session.State.CanUse(owner.suitcaseItemId)
                        ? "E / Pick up the work suitcase" : "Bring your suitcase from the student stage first";
                if (IsCollected) return "公文箱已装好，可在镜中按 V 取出";
                if (waitingForClearHome) return "公文箱原位置暂被占用，腾出空间后会自动放回";
                switch (phase)
                {
                    case PackingPhase.Held: return "左键 / 放到前方地面并打开    C / 放回原处";
                    case PackingPhase.Opening: return "正在打开公文箱…";
                    case PackingPhase.Open: return HasDocuments ? "E / 将工作文件装入公文箱" : "请先拾取书桌上的工作文件";
                    case PackingPhase.Packing: return "正在装入工作文件…";
                    case PackingPhase.Closing: return "正在合上公文箱…";
                    default: return "E / 拿起公文箱";
                }
            }
        }

        public bool ValidateConfiguration(out string reason)
        {
            reason = null;
            if (!enablePackingWorkflow) return true;
            if (session == null || owner == null || owner.session != session || owner.roomPickup != this ||
                gameObject.scene != session.gameObject.scene || owner.inventorySuitcase == null ||
                owner.inventorySuitcase.gameObject.scene != gameObject.scene)
                reason = "公文箱的房间与库存绑定尚未配置";
            else if (GetComponent<LabInteractable>() == null || GetComponent<BoxCollider>() == null ||
                GetComponent<Rigidbody>() != null || string.IsNullOrWhiteSpace(packedPuzzleId))
                reason = "公文箱的交互或碰撞绑定尚未配置";
            else if (placementFloor == null || placementFloor.gameObject.scene != gameObject.scene || placementFloor.isTrigger)
                reason = "公文箱的可摆放地面尚未配置";
            else if (caseVisual == null || caseVisual == transform || !caseVisual.IsChildOf(transform) ||
                lidPivot == null || lidPivot == caseVisual || !lidPivot.IsChildOf(caseVisual) ||
                lidPivot.GetComponentsInChildren<MeshFilter>(true).Length == 0 || packingTarget == null ||
                !packingTarget.IsChildOf(transform) || documentsVisual == null ||
                documentsVisual.gameObject.scene != gameObject.scene || documentsVisual.IsChildOf(transform) ||
                documentsVisual.GetComponentsInChildren<MeshFilter>(true).Length == 0)
                reason = "公文箱的独立箱盖、内腔或文件模型尚未配置";
            if (reason == null && handleSlide != null &&
                (handleSlide == caseVisual || !handleSlide.IsChildOf(caseVisual) ||
                 handleSlide.IsChildOf(lidPivot) || lidPivot.IsChildOf(handleSlide) ||
                 handleSlide.GetComponentsInChildren<MeshFilter>(true).Length == 0 ||
                 !Finite(retractedLocalOffset) || retractedLocalOffset.sqrMagnitude < .00000001f))
                reason = "公文箱拉杆须是独立于箱盖的可移动视觉分支，并配置有效的收杆位移";
            if (reason == null && documentsVisual != null)
            {
                var files = documentsVisual.GetComponentInParent<LabInteractable>();
                if (files == null || files.session != session || files.kind != InteractionKind.Acquire ||
                    files.itemId != owner.documentsItemId || !string.IsNullOrWhiteSpace(files.requiredItemId))
                    reason = "工作文件须绑定本关的独立拾取物，且不能依赖尚未装好的公文箱";
                else if (caseVisual.GetComponentsInChildren<Collider>(true).Length != 0)
                    reason = "公文箱视觉节点不能包含额外碰撞体，请保留功能根的碰撞体";
            }
            return reason == null;
        }
        private bool Initialize()
        {
            if (initialized) return true;
            string reason;
            if (!enablePackingWorkflow || !ValidateConfiguration(out reason)) return false;
            interactable = GetComponent<LabInteractable>(); solid = GetComponent<BoxCollider>();
            homeParent = transform.parent; homePosition = transform.position;
            homeRotation = transform.rotation; homeScale = transform.localScale; homeWorldScale = transform.lossyScale;
            caseVisualWasActive = caseVisual.gameObject.activeSelf;
            lidClosedRotation = lidPivot.localRotation;
            if (handleSlide != null) handleExtendedLocalPosition = handleSlide.localPosition;
            openingBounds = CalculateOpeningBounds();
            phase = IsCollected ? PackingPhase.Collected : PackingPhase.WorldClosed;
            initialized = true; return true;
        }
        private void Start() { if (enablePackingWorkflow) Initialize(); }
        public bool TryCollect(RoomInteractor candidate)
        {
            if (!isActiveAndEnabled || candidate == null || owner == null || session == null ||
                candidate.session != session || owner.session != session || gameObject.scene != session.gameObject.scene) return false;
            if (!enablePackingWorkflow) return owner.TryCollectFromRoom();
            if (!CanInteract(candidate)) return false;
            string reason;
            if (!ValidateConfiguration(out reason) || !Initialize())
            { session.Tell(reason ?? "公文箱尚未配置完成"); return false; }
            if (phase == PackingPhase.WorldClosed)
            {
                if (candidate.HeldProp != null || candidate.IsPlacing || owner.HasDeployed ||
                    session.State.Item(owner.suitcaseItemId) == ItemStatus.Delivered) return false;
                user = candidate; phase = PackingPhase.Held; interactable.IsHeld = true; solid.enabled = false;
                transform.SetParent(candidate.view.transform, false);
                transform.localPosition = heldLocalPosition;
                transform.localRotation = Quaternion.Euler(heldLocalEuler);
                transform.localScale = DivideScale(homeWorldScale, candidate.view.transform.lossyScale);
                SetLid(0); SetHandle(0); session.Tell(Prompt); session.Notify(); return true;
            }
            if (phase == PackingPhase.Open)
            {
                if (!HasDocuments) { session.Tell("请先拾取书桌上的工作文件，再回来装箱。"); return false; }
                if (candidate.HeldProp != null || candidate.IsPlacing) return false;
                user = candidate; CreateFlyingDocuments(candidate.view.transform);
                phase = PackingPhase.Packing; phaseTime = 0; session.Tell(Prompt); return true;
            }
            return false;
        }
        private bool CanInteract(RoomInteractor candidate)
        {
            return session.State != null && session.State.Age == LifeAge.Adult && session.RoomInputActive &&
                candidate.view != null && !IsCollected && !waitingForClearHome && releasedFrame != Time.frameCount &&
                !ShortcutPressed() && candidate.gameObject.scene == gameObject.scene;
        }
        private bool ShortcutPressed()
        {
            return session != null && session.input != null && (session.input.MenuPressed ||
                session.input.ResetPressed || session.input.RestartPressed || session.input.ReturnPressed);
        }
        public void HandleRoomInput(RoomInteractor candidate)
        {
            if (!OwnsRoomInput || candidate != user || !CanInteract(candidate) || session.input == null) return;
            if (session.input.CancelPressed)
            { CancelTemporaryInteraction(); session.Tell(CancellationNotice); return; }
            if (IsHeld && session.input.PlacementPressed) TryPlaceOnFloor(candidate);
        }
        public bool TryPlaceOnFloor(RoomInteractor candidate)
        {
            if (!IsHeld || candidate != user || !CanInteract(candidate)) return false;
            Vector3 position; Quaternion rotation;
            if (!FindPlacement(candidate, out position, out rotation))
            { session.Tell("前方地面空间不足，请远离家具和墙壁后再放下公文箱。"); return false; }
            transform.SetParent(homeParent, true); transform.localScale = homeScale;
            transform.SetPositionAndRotation(position, rotation);
            interactable.IsHeld = false; solid.enabled = true; SetLid(0); SetHandle(0);
            phase = PackingPhase.Opening; phaseTime = 0;
            Physics.SyncTransforms(); session.Tell(Prompt); session.Notify(); return true;
        }
        private bool FindPlacement(RoomInteractor candidate, out Vector3 position, out Quaternion rotation)
        {
            position = transform.position; rotation = homeRotation;
            if (placementFloor == null || !placementFloor.enabled || !placementFloor.gameObject.activeInHierarchy) return false;
            var actor = session.room != null ? session.room.GetComponent<CharacterController>() : null;
            if (actor == null || !actor.enabled) return false;
            Physics.SyncTransforms();
            Vector3 forward = Vector3.ProjectOnPlane(candidate.view.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .5f) forward = Vector3.ProjectOnPlane(actor.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .5f) return false;
            rotation = Quaternion.LookRotation(-forward, Vector3.up) * Quaternion.Euler(floorEulerOffset);
            Vector3 scale = Absolute(transform.lossyScale);
            Vector3 half = Vector3.Scale(openingBounds.extents, scale);
            Vector3 offset = rotation * Vector3.Scale(openingBounds.center, scale);
            float reach = Mathf.Abs(Vector3.Dot(rotation * Vector3.right, forward)) * half.x +
                Mathf.Abs(Vector3.Dot(rotation * Vector3.up, forward)) * half.y +
                Mathf.Abs(Vector3.Dot(rotation * Vector3.forward, forward)) * half.z;
            float actorReach = Mathf.Abs(forward.x) * actor.bounds.extents.x + Mathf.Abs(forward.z) * actor.bounds.extents.z;
            Vector3 basePoint = actor.bounds.center + forward * Mathf.Max(placeDistance,
                actorReach + reach + .12f - Vector3.Dot(offset, forward));
            basePoint.y = actor.bounds.max.y + .2f;
            RaycastHit floorHit;
            if (!placementFloor.Raycast(new Ray(basePoint, Vector3.down), out floorHit, actor.bounds.size.y + 1f) || floorHit.normal.y < .98f) return false;
            float lower = offset.y - Mathf.Abs((rotation * Vector3.right).y) * half.x -
                Mathf.Abs((rotation * Vector3.up).y) * half.y - Mathf.Abs((rotation * Vector3.forward).y) * half.z;
            position = new Vector3(basePoint.x, floorHit.point.y + floorClearance - lower, basePoint.z);
            // Full opening sweep must fit, including the player. Floor is the sole permitted support.
            // Explorer_Room is on Ignore Raycast; explicitly include that layer for placement clearance.
            int clearanceMask = placementMask.value | (1 << actor.gameObject.layer);
            foreach (var contact in Physics.OverlapBox(position + offset, half + Vector3.one * .005f,
                rotation, clearanceMask, QueryTriggerInteraction.Ignore))
                if (!IsSelf(contact) && contact != placementFloor) return false;
            // A full-size closed case cannot be placed through a wall or desk.
            Vector3 closedHalf = Vector3.Scale(solid.size * .5f, scale);
            Vector3 from = transform.TransformPoint(solid.center);
            Vector3 to = position + rotation * Vector3.Scale(solid.center, scale);
            Vector3 delta = to - from;
            if (delta.sqrMagnitude > .000001f)
                foreach (var hit in Physics.BoxCastAll(from, closedHalf, delta.normalized, rotation,
                    delta.magnitude, placementMask, QueryTriggerInteraction.Ignore))
                    if (!IsSelf(hit.collider) && !hit.collider.transform.IsChildOf(actor.transform) &&
                        hit.collider != placementFloor && hit.distance < delta.magnitude - .002f) return false;
            return true;
        }
        private bool IsSelf(Collider value) { return value != null && value.transform.IsChildOf(transform); }
        private static Vector3 Absolute(Vector3 v) { return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); }
        private static Vector3 DivideScale(Vector3 numerator, Vector3 denominator)
        { return new Vector3(numerator.x / denominator.x, numerator.y / denominator.y, numerator.z / denominator.z); }
        private static bool Finite(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
                !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
        }
        private Bounds CalculateOpeningBounds()
        {
            var result = new Bounds(solid.center, solid.size);
            var filters = caseVisual.GetComponentsInChildren<MeshFilter>(true);
            foreach (var filter in filters)
            {
                if (filter.sharedMesh == null) continue;
                bool moves = filter.transform.IsChildOf(lidPivot);
                bool movesHandle = handleSlide != null && filter.transform.IsChildOf(handleSlide);
                for (int sample = 0; sample <= (moves ? 24 : movesHandle ? 1 : 0); sample++)
                {
                    Matrix4x4 matrix = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    if (moves)
                    {
                        Quaternion q = Quaternion.Slerp(lidClosedRotation,
                            lidClosedRotation * Quaternion.Euler(lidOpenEuler), sample / 24f);
                        matrix = transform.worldToLocalMatrix * lidPivot.parent.localToWorldMatrix *
                            Matrix4x4.TRS(lidPivot.localPosition, q, lidPivot.localScale) *
                            lidPivot.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    }
                    else if (movesHandle)
                    {
                        // Linear translation is enclosed by its two endpoints, in the imported parent basis.
                        matrix = transform.worldToLocalMatrix * handleSlide.parent.localToWorldMatrix *
                            Matrix4x4.TRS(handleExtendedLocalPosition + retractedLocalOffset * sample,
                                handleSlide.localRotation, handleSlide.localScale) *
                            handleSlide.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    }
                    Bounds b = filter.sharedMesh.bounds;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        Vector3 point = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,
                            new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1)));
                        result.Encapsulate(point);
                    }
                }
            }
            // Conservative margin covers the arc between the 24 sampled lid poses.
            result.Expand(.04f); return result;
        }
        private void Update()
        {
            if (!enablePackingWorkflow || !initialized) return;
            if (waitingForClearHome)
            {
                if (session != null && session.State != null && session.State.Age == LifeAge.Adult &&
                    session.RoomInputActive && !ShortcutPressed() && Time.unscaledTime >= nextHomeRetry)
                {
                    nextHomeRetry = Time.unscaledTime + .25f;
                    Vector3 clearHome;
                    if (TryFindClearHome(out clearHome))
                    { RestoreAtClearHome(clearHome); session.Tell("公文箱已安全放回房间地面。"); }
                }
                return;
            }
            if (session == null || session.State == null || session.State.Age != LifeAge.Adult ||
                session.State.Mode != WorldMode.Room || session.IsChangingScene || session.IsTransitioning)
            { CancelTemporaryInteraction(); return; }
            // Menu freezes the exact animation phase. No unscaled time or coroutine commits while paused.
            if (!session.RoomInputActive || ShortcutPressed() || releasedFrame == Time.frameCount || !IsAnimating) return;
            // Cancellation wins even if this Update runs before RoomInteractor on the final close frame.
            if (session.input != null && session.input.CancelPressed)
            { CancelTemporaryInteraction(); session.Tell(CancellationNotice); return; }
            phaseTime += Time.deltaTime;
            if (phase == PackingPhase.Opening)
            {
                float lead = HandleSlideDuration;
                SetHandle(lead > 0 ? Smooth(Mathf.Clamp01(phaseTime / lead)) : 1f);
                float t = Mathf.Clamp01((phaseTime - lead) / Mathf.Max(.05f, openSeconds)); SetLid(Smooth(t));
                if (t >= 1) { phase = PackingPhase.Open; phaseTime = 0; session.Tell(Prompt); }
            }
            else if (phase == PackingPhase.Packing)
            {
                if (!HasDocuments || flyingDocuments == null) { CancelTemporaryInteraction(); return; }
                float t = Mathf.Clamp01(phaseTime / Mathf.Max(.05f, packSeconds)), u = Smooth(t);
                flyingDocuments.position = Vector3.Lerp(flightStart, packingTarget.position, u) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * documentFlightArc);
                flyingDocuments.rotation = Quaternion.Slerp(flightStartRotation, packingTarget.rotation, u);
                flyingDocuments.localScale = flightBaseScale * Mathf.Lerp(1f, packedDocumentScale, u);
                if (t >= 1) { phase = PackingPhase.Closing; phaseTime = 0; session.Tell(Prompt); }
            }
            else if (phase == PackingPhase.Closing)
            {
                float lidDuration = Mathf.Max(.05f, closeSeconds), tail = HandleSlideDuration;
                float t = Mathf.Clamp01(phaseTime / lidDuration); SetLid(1f - Smooth(t));
                float handleT = tail > 0 ? Mathf.Clamp01((phaseTime - lidDuration) / tail) : 1f;
                SetHandle(1f - Smooth(handleT));
                if (t < 1 || handleT < 1) return;
                if (!owner.TryCompletePackingFromRoom(this))
                { CancelTemporaryInteraction(); session.Tell("装箱未完成，文件已保留，请重试。"); return; }
                DestroyFlyingDocuments(); phase = PackingPhase.Collected; user = null;
                releasedFrame = Time.frameCount; interactable.IsHeld = false; interactable.Refresh();
                session.Tell("工作文件已装好，公文箱已放入物品栏。在镜中按 V 取出。");
            }
        }
        private static float Smooth(float value) { return value * value * (3f - 2f * value); }
        private void SetLid(float fraction)
        {
            if (lidPivot != null) lidPivot.localRotation = Quaternion.Slerp(lidClosedRotation,
                lidClosedRotation * Quaternion.Euler(lidOpenEuler), Mathf.Clamp01(fraction));
        }
        private void SetHandle(float retractedFraction)
        {
            if (handleSlide != null) handleSlide.localPosition = handleExtendedLocalPosition +
                retractedLocalOffset * Mathf.Clamp01(retractedFraction);
        }
        private void CreateFlyingDocuments(Transform view)
        {
            DestroyFlyingDocuments();
            flyingDocuments = new GameObject("WorkDocuments_Packing_Runtime").transform;
            flyingDocuments.SetParent(homeParent, false);
            flightBaseScale = DivideScale(documentsVisual.lossyScale, homeParent != null ? homeParent.lossyScale : Vector3.one);
            flyingDocuments.localScale = flightBaseScale;
            foreach (var source in documentsVisual.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = source.GetComponent<MeshRenderer>();
                if (source.sharedMesh == null || renderer == null) continue;
                var part = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.layer = source.gameObject.layer; part.transform.SetParent(flyingDocuments, false);
                part.transform.localPosition = documentsVisual.InverseTransformPoint(source.transform.position);
                part.transform.localRotation = Quaternion.Inverse(documentsVisual.rotation) * source.transform.rotation;
                var a = source.transform.lossyScale; var b = documentsVisual.lossyScale;
                part.transform.localScale = new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);
                part.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                var copy = part.GetComponent<MeshRenderer>(); copy.sharedMaterials = renderer.sharedMaterials;
                copy.renderingLayerMask = renderer.renderingLayerMask;
                copy.shadowCastingMode = renderer.shadowCastingMode; copy.receiveShadows = renderer.receiveShadows;
            }
            flightStart = view.TransformPoint(new Vector3(.18f, -.2f, .65f));
            flightStartRotation = view.rotation * Quaternion.Euler(documentFlightStartEuler);
            flyingDocuments.SetPositionAndRotation(flightStart, flightStartRotation);
        }
        private void DestroyFlyingDocuments()
        {
            if (flyingDocuments == null) return;
            flyingDocuments.gameObject.SetActive(false); Destroy(flyingDocuments.gameObject); flyingDocuments = null;
        }
        private string CancellationNotice { get { return waitingForClearHome
            ? "原位置暂被挡住。请腾出附近空间，公文箱会自动放回；文件仍然保留。"
            : "已取消当前公文箱操作，文件仍然保留。"; } }
        private bool TryFindClearHome(out Vector3 result)
        {
            result = homePosition;
            if (solid == null || placementFloor == null || !placementFloor.enabled ||
                !placementFloor.gameObject.activeInHierarchy) return false;
            Physics.SyncTransforms();
            Vector3 scale = Absolute(homeWorldScale), half = Vector3.Scale(solid.size * .5f, scale);
            Vector3 offset = homeRotation * Vector3.Scale(solid.center, scale);
            Vector3 origin = homePosition + offset;
            // Include Ignore Raycast: the room CharacterController lives on that layer.
            var occupiedHome = Physics.OverlapBox(origin, half + Vector3.one * .002f,
                homeRotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            if (TryHomeCandidate(homePosition, true, half, offset, occupiedHome, out result)) return true;
            int rings = Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp(cancelSearchRadius, .25f, 2f) / .25f), 1, 8);
            for (int ring = 1; ring <= rings; ring++)
                for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++)
                {
                    if (x == 0 && z == 0) continue;
                    Vector3 direction = new Vector3(x, 0, z).normalized;
                    float radius = Mathf.Min(ring * .25f, Mathf.Clamp(cancelSearchRadius, .25f, 2f));
                    if (TryHomeCandidate(homePosition + direction * radius, false, half, offset, occupiedHome, out result)) return true;
                }
            result = homePosition; return false;
        }
        private bool TryHomeCandidate(Vector3 candidate, bool keepAuthoredHeight, Vector3 half,
            Vector3 offset, Collider[] occupiedHome, out Vector3 result)
        {
            result = candidate;
            RaycastHit floorHit;
            Vector3 rayOrigin = new Vector3(candidate.x, placementFloor.bounds.max.y + 1f, candidate.z);
            if (!placementFloor.Raycast(new Ray(rayOrigin, Vector3.down), out floorHit,
                2f + placementFloor.bounds.size.y) || floorHit.normal.y < .98f) return false;
            float lower = offset.y - Mathf.Abs((homeRotation * Vector3.right).y) * half.x -
                Mathf.Abs((homeRotation * Vector3.up).y) * half.y - Mathf.Abs((homeRotation * Vector3.forward).y) * half.z;
            float gap = candidate.y + lower - floorHit.point.y;
            if (!keepAuthoredHeight || gap < -.001f || gap > .03f)
                candidate.y = floorHit.point.y + Mathf.Max(.005f, floorClearance) - lower;
            Vector3 center = candidate + offset;
            foreach (var contact in Physics.OverlapBox(center, half + Vector3.one * .002f,
                homeRotation, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (!IsSelf(contact) && contact != placementFloor) return false;
            Vector3 delta = candidate - homePosition;
            // Do not recover on the far side of a wall. Initial home occupants may be escaped,
            // but every other solid on the full closed-box route remains a blocker.
            if (delta.sqrMagnitude > .000001f)
                foreach (var hit in Physics.BoxCastAll(homePosition + offset, half, delta.normalized,
                    homeRotation, delta.magnitude, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                    if (!IsSelf(hit.collider) && hit.collider != placementFloor &&
                        System.Array.IndexOf(occupiedHome, hit.collider) < 0 && hit.distance < delta.magnitude - .002f) return false;
            result = candidate; return true;
        }
        private void RestoreAtClearHome(Vector3 position)
        {
            waitingForClearHome = false;
            transform.SetParent(homeParent, true); transform.localScale = homeScale;
            transform.SetPositionAndRotation(position, homeRotation); SetLid(0); SetHandle(0);
            phase = PackingPhase.WorldClosed;
            if (caseVisual != null) caseVisual.gameObject.SetActive(caseVisualWasActive);
            if (interactable != null)
            {
                interactable.IsHeld = false;
                if (session != null && session.State != null) interactable.Refresh();
            }
            Physics.SyncTransforms();
        }
        public void CancelTemporaryInteraction()
        {
            if (!enablePackingWorkflow || !initialized || cancelling || !OwnsRoomInput) return;
            cancelling = true;
            DestroyFlyingDocuments();
            if (phase == PackingPhase.Held || phase == PackingPhase.Opening)
            {
                transform.SetParent(homeParent, true); transform.localScale = homeScale;
                phase = PackingPhase.WorldClosed;
                Vector3 clearHome;
                if (TryFindClearHome(out clearHome)) RestoreAtClearHome(clearHome);
                else
                {
                    // Not inventory ownership: retain a recoverable room item with no physical overlap.
                    transform.SetPositionAndRotation(homePosition, homeRotation); SetLid(0); SetHandle(0);
                    waitingForClearHome = true; nextHomeRetry = Time.unscaledTime + .25f;
                    if (solid != null) solid.enabled = false;
                    if (caseVisual != null) caseVisual.gameObject.SetActive(false);
                }
            }
            else { phase = PackingPhase.Open; SetLid(1); SetHandle(1); }
            user = null; phaseTime = 0; releasedFrame = Time.frameCount;
            if (interactable != null)
            {
                // LabInteractable.Refresh also runs on inventory notifications. Its existing IsHeld
                // guard keeps a deferred home's collider disabled without locking the room interactor.
                interactable.IsHeld = waitingForClearHome;
                if (session != null && session.State != null) interactable.Refresh();
                else if (solid != null) solid.enabled = false;
            }
            Physics.SyncTransforms();
            cancelling = false;
        }
        private void OnDisable() { CancelTemporaryInteraction(); }
        private void OnDestroy() { DestroyFlyingDocuments(); }
    }
}
