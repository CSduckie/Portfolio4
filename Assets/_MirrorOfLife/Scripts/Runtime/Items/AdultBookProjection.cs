using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MirrorOfLife
{
    [DefaultExecutionOrder(-80)]
    [AddComponentMenu("Mirror Of Life/Adult/Book Projection")]
    public sealed class AdultBookProjection : MonoBehaviour
    {
        public GameSession session;
        public string itemId = "book";
        public Transform roomBook, projectedPlatform, roomLamp, mirrorSurface;
        public BoxCollider solid;
        public LineRenderer lightBeam;
        public LayerMask obstacleMask = Physics.DefaultRaycastLayers;
        public float minAngle = -25, maxAngle = 25, angleDegrees;
        [Min(1)] public float rotationSpeed = 25;
        public bool lightEnabled = true;
        public bool IsAdjusting { get; private set; }
        public bool HasCommitted { get; private set; }
        public bool IsProjected { get { return HasCommitted && committedLight; } }
        public bool PreviewValid { get; private set; }
        public float PreviewAngle { get; private set; }
        public bool PreviewLight { get; private set; }
        public string Prompt { get { return IsAdjusting ? "BOOK / " + PreviewAngle.ToString("0.0") + " degrees / Light " + (PreviewLight ? "ON" : "OFF") +
            "\nQ / Z  Adjust angle   F  Light   LEFT CLICK  Commit   C  Cancel\n" + (PreviewValid ? "Projection clear" : "Blocked projection / Adjust angle") :
            Owned ? "E / Adjust book and light projection" : "Bring the book from the room shelf first"; } }
        private static readonly List<AdultBookProjection> stations = new List<AdultBookProjection>();
        private bool initialized, committedLight;
        private Quaternion roomRest, platformRest;
        private Renderer[] projectionRenderers;
        private LineRenderer preview;
        private Material previewMaterial;
        private bool Owned { get { return session != null && session.State != null && session.State.Age == LifeAge.Adult &&
            !string.IsNullOrEmpty(itemId) && session.State.CanUse(itemId); } }
        private bool RoomReady { get { return isActiveAndEnabled && Owned && session.State.Mode == WorldMode.Room &&
            !session.MenuOpen && !session.IsTransitioning && !session.IsChangingScene; } }
        private void OnEnable() { if (!stations.Contains(this)) stations.Add(this); }
        public static AdultBookProjection AdjustingFor(GameSession user)
        {
            foreach (var station in stations) if (station != null && station.IsAdjusting && station.session == user) return station;
            return null;
        }
        public static bool IsAdjustingFor(GameSession user) { return AdjustingFor(user) != null; }
        private bool Initialize()
        {
            if (initialized) return true;
            if (session == null || roomBook == null || projectedPlatform == null || solid == null ||
                solid.transform != projectedPlatform || solid.isTrigger || projectedPlatform.gameObject.scene != session.gameObject.scene) return false;
            roomRest = roomBook.localRotation; platformRest = projectedPlatform.rotation;
            projectionRenderers = projectedPlatform.GetComponentsInChildren<Renderer>(true);
            initialized = true; solid.enabled = false;
            foreach (var visual in projectionRenderers) visual.enabled = false;
            if (lightBeam != null) lightBeam.enabled = false;
            return true;
        }
        private void Start() { Initialize(); }
        public bool TryBeginAdjustment()
        {
            if (!RoomReady || IsAdjusting || IsAdjustingFor(session) || !Initialize() ||
                (session.checkpoints != null && session.checkpoints.interactor != null && session.checkpoints.interactor.IsHolding)) return false;
            IsAdjusting = true; PreviewAngle = angleDegrees; PreviewLight = HasCommitted ? committedLight : lightEnabled;
            if (preview == null) preview = AdultPlacementGeometry.MakeOutline("Book projection preview", transform, out previewMaterial);
            UpdatePreview(); session.Tell("Adjust the book with Q / Z. F changes the light. Left click commits the visible projection.");
            return true;
        }
        public bool TrySetAngle(float angle)
        {
            if (!IsAdjusting || !RoomReady || !AdultPlacementGeometry.Finite(angle)) return false;
            PreviewAngle = Mathf.Clamp(angle, Mathf.Min(minAngle, maxAngle), Mathf.Max(minAngle, maxAngle)); UpdatePreview(); return true;
        }
        public bool TrySetLight(bool value)
        {
            if (!IsAdjusting || !RoomReady) return false;
            PreviewLight = value; UpdatePreview(); return true;
        }
        private Quaternion Rotation(float angle) { return platformRest * Quaternion.AngleAxis(angle, Vector3.forward); }
        private bool SupportsPlayer()
        { return session.side != null && session.side.SupportCollider != null && session.side.SupportCollider.transform.IsChildOf(projectedPlatform); }
        private bool CandidateClear()
        {
            if (SupportsPlayer() && (!PreviewLight || Mathf.Abs(PreviewAngle - angleDegrees) > .001f)) return false;
            return !PreviewLight || AdultPlacementGeometry.Clear(solid, projectedPlatform.position, Rotation(PreviewAngle), obstacleMask, session);
        }
        private void UpdatePreview()
        {
            if (!initialized || !IsAdjusting) return;
            roomBook.localRotation = roomRest * Quaternion.AngleAxis(PreviewAngle, Vector3.forward);
            PreviewValid = CandidateClear();
            if (preview != null)
            {
                preview.enabled = PreviewLight;
                AdultPlacementGeometry.Draw(preview, solid, projectedPlatform.position, Rotation(PreviewAngle),
                    PreviewValid ? new Color(.35f, .95f, .55f) : new Color(1, .2f, .2f));
            }
            UpdateBeam(PreviewLight);
        }
        public bool TryCommit()
        {
            if (!IsAdjusting || !RoomReady || !Initialize()) return false;
            UpdatePreview();
            if (!PreviewValid) { session.Tell("Projection overlaps terrain or Jay. Adjust the angle before committing."); return false; }
            angleDegrees = PreviewAngle; committedLight = PreviewLight; lightEnabled = PreviewLight; HasCommitted = true;
            projectedPlatform.rotation = Rotation(angleDegrees);
            solid.enabled = committedLight;
            foreach (var visual in projectionRenderers) if (visual != null) visual.enabled = committedLight;
            IsAdjusting = false; preview.enabled = false; UpdateBeam(committedLight);
            Physics.SyncTransforms(); session.Notify();
            session.Tell(committedLight ? "Book projection fixed. The visible ramp and its collision share the same angle." : "Projection light switched off.");
            return true;
        }
        public void CancelAdjustment()
        {
            if (!IsAdjusting) return;
            IsAdjusting = false; PreviewValid = false;
            if (roomBook != null) roomBook.localRotation = roomRest * Quaternion.AngleAxis(angleDegrees, Vector3.forward);
            if (preview != null) preview.enabled = false;
            UpdateBeam(IsProjected);
        }
        private void UpdateBeam(bool lit)
        {
            if (lightBeam == null) return;
            lightBeam.enabled = lit;
            if (!lit || roomBook == null || roomLamp == null) return;
            lightBeam.useWorldSpace = true;
            lightBeam.positionCount = mirrorSurface != null ? 3 : 2;
            lightBeam.SetPosition(0, roomLamp.position); lightBeam.SetPosition(1, roomBook.position);
            if (mirrorSurface != null) lightBeam.SetPosition(2, mirrorSurface.position);
        }
        public void Tick(float dt)
        {
            if (!IsAdjusting) return;
            if (!RoomReady) { CancelAdjustment(); return; }
            if (!AdultPlacementGeometry.Finite(dt) || dt < 0) return;
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.cKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame || keys.tabKey.wasPressedThisFrame)
                { CancelAdjustment(); return; }
                float direction = (keys.qKey.isPressed ? 1 : 0) - (keys.zKey.isPressed ? 1 : 0);
                if (direction != 0) TrySetAngle(PreviewAngle + direction * rotationSpeed * dt);
                if (keys.fKey.wasPressedThisFrame) TrySetLight(!PreviewLight);
            }
            UpdatePreview();
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) TryCommit();
        }
        private void Update() { Tick(Time.deltaTime); }
        private void OnDisable() { CancelAdjustment(); stations.Remove(this); }
        private void OnDestroy() { stations.Remove(this); if (previewMaterial != null) Destroy(previewMaterial); }
    }
}
