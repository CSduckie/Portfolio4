using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MirrorOfLife
{
    [DefaultExecutionOrder(-80)]
    [DisallowMultipleComponent]
    public sealed class StudentConsoleController : MonoBehaviour
    {
        public GameSession session;
        public string itemId = "game_console";
        [Tooltip("Each use volume references its own board. Empty: discover zones in this scene at Start.")]
        public ConsoleUseZone[] zones = new ConsoleUseZone[0];
        [Header("Controls")]
        public Key useKey = Key.F;
        public Key cycleKey = Key.Q;
        public Key rotateKey = Key.W;
        public Key dropKey = Key.Space;
        public Key leftKey = Key.A;
        public Key rightKey = Key.D;
        [Min(.05f)] public float moveRepeatDelay = .24f;
        [Min(.03f)] public float moveRepeatInterval = .10f;
        [Header("Board camera")]
        [Min(.01f)] public float cameraBlendSeconds = .5f;
        [Min(1f)] public float cameraDistance = 20f;

        public bool IsActive { get; private set; }
        public bool IsBlending { get; private set; }
        public bool IsOperating { get { return IsActive && !IsBlending && !exiting; } }
        public bool BlocksPlayer { get { return IsActive || releasedFrame == Time.frameCount; } }
        public ConsoleUseZone ActiveZone { get; private set; }
        public TetrominoBoard Board { get { return ActiveZone != null ? ActiveZone.board : null; } }
        private bool exiting;
        private int releasedFrame = -1, moveDirection;
        private float repeatTimer, blendElapsed, originalSize, blendFromSize, blendToSize;
        private Vector3 originalPosition, blendFromPosition, blendToPosition;
        private Quaternion originalRotation, blendFromRotation, blendToRotation;
        private CinemachineFollow suspendedFollow;
        private bool followWasEnabled;
        private Vector3 renderedPosition;
        private Quaternion renderedRotation;
        private float renderedSize;

        private void Awake()
        {
            if (session == null) session = GetComponent<GameSession>();
            if (session != null) session.studentConsole = this;
        }
        private void Start()
        {
            if (zones == null || zones.Length == 0)
                zones = System.Array.FindAll(FindObjectsByType<ConsoleUseZone>(FindObjectsSortMode.None),
                    zone => zone.gameObject.scene == gameObject.scene);
            foreach (var zone in zones)
                if (zone != null && zone.board != null) zone.board.SetPreviewVisible(false);
        }
        public ConsoleUseZone FindZone()
        {
            if (session == null || session.side == null || zones == null) return null;
            ConsoleUseZone nearest = null;
            float distance = float.PositiveInfinity;
            foreach (var zone in zones)
            {
                if (zone == null || !zone.isActiveAndEnabled || zone.board == null ||
                    !zone.board.isActiveAndEnabled || !zone.Contains(session.side.transform.position)) continue;
                float candidate = (zone.transform.position - session.side.transform.position).sqrMagnitude;
                if (candidate < distance) { nearest = zone; distance = candidate; }
            }
            return nearest;
        }
        public string Prompt
        {
            get
            {
                if (session == null || session.State == null) return "";
                if (IsBlending) return exiting ? "Returning to Jay..." : "Aligning the console board...";
                if (IsOperating) return Board != null && Board.IsFalling
                    ? "Move and rotate the falling piece. " + useKey + " exits; the board is kept."
                    : cycleKey + " selects a piece. " + dropKey + " starts normal falling. " + useKey + " exits.";
                if (session.State.Mode != WorldMode.Side || session.State.Age != LifeAge.Student) return "";
                if (!session.State.CanUse(itemId)) return "Pick up the handheld console from the room supply table.";
                if (FindZone() == null) return "Console owned. Walk into a marked console-use zone.";
                if (!session.side.Grounded) return "Land in the console-use zone first.";
                return useKey + " / Use handheld console";
            }
        }
        public bool TryBegin(ConsoleUseZone zone = null)
        {
            if (!isActiveAndEnabled || session == null || session.State == null || session.side == null ||
                session.sideCamera == null || session.presentation == null || IsActive ||
                session.MenuOpen || session.IsTransitioning || session.State.Mode != WorldMode.Side ||
                session.State.Age != LifeAge.Student ||
                (session.weights != null && session.weights.BlocksPlayerInput) ||
                (session.suitcase != null && session.suitcase.BlocksPlayerInput)) return false;
            if (!session.State.CanUse(itemId)) { session.Tell("Pick up the handheld console in the room first."); return false; }
            zone = zone != null ? zone : FindZone();
            if (zone == null || !zone.isActiveAndEnabled || zone.board == null || !zone.board.isActiveAndEnabled ||
                zone.gameObject.scene != gameObject.scene || !zone.Contains(session.side.transform.position))
            { session.Tell("Use the console inside a configured console-use zone."); return false; }
            if (!session.side.Grounded || (session.bubbles != null && session.bubbles.IsCarrying))
            { session.Tell("Land inside the console-use zone before using the console."); return false; }

            ActiveZone = zone;
            var camera = session.sideCamera;
            originalPosition = renderedPosition = camera.transform.position;
            originalRotation = renderedRotation = camera.transform.rotation;
            originalSize = renderedSize = camera.orthographicSize;
            var rig = session.presentation.cameraRig;
            if (rig != null && rig.IsConfigured)
            {
                suspendedFollow = rig.sideVirtualCamera.GetComponent<CinemachineFollow>();
                followWasEnabled = suspendedFollow != null && suspendedFollow.enabled;
                if (suspendedFollow != null) suspendedFollow.enabled = false;
            }
            IsActive = true;
            exiting = false;
            moveDirection = 0;
            Board.SetPreviewVisible(true);
            Vector3 target; Quaternion rotation; float size;
            BoardCamera(out target, out rotation, out size);
            BeginBlend(target, rotation, size);
            session.Tell("Console ready. Select a piece, move and rotate it, then start its normal fall.");
            session.Notify();
            return true;
        }
        public bool TryToggle() { return IsActive ? TryExit() : TryBegin(); }
        // GameSession calls this before its global shortcuts so an entry key owns the frame.
        public bool HandleToggleInput()
        {
            if (!isActiveAndEnabled || session == null || session.State == null || session.MenuOpen ||
                session.IsTransitioning || session.State.Mode != WorldMode.Side || session.State.Age != LifeAge.Student)
                return false;
            var keys = Keyboard.current;
            if (keys == null || !Pressed(keys, useKey)) return false;
            TryToggle(); return true;
        }
        public bool TryExit()
        {
            if (!IsActive || exiting || session == null || session.MenuOpen) return false;
            exiting = true;
            if (Board != null) Board.SetPreviewVisible(false);
            BeginBlend(ReturnPosition(), originalRotation, originalSize);
            session.Tell("Returning to Jay. Placed blocks and the unfinished piece are kept.");
            return true;
        }
        private Vector3 ReturnPosition()
        {
            if (session == null || session.presentation == null || session.side == null) return originalPosition;
            var presentation = session.presentation;
            var rig = presentation.cameraRig;
            if (rig == null || !rig.IsConfigured || suspendedFollow == null || !followWasEnabled) return originalPosition;
            Vector3 actor = session.side.transform.position;
            float origin = (int)session.State.Age * 36f;
            float x = presentation.useLevelBounds
                ? Mathf.Clamp(actor.x + 2.4f, presentation.levelMinX + 6f, presentation.levelMaxX - 6f)
                : Mathf.Clamp(actor.x + 2.4f, origin + 6f, origin + 24f);
            return new Vector3(x, Mathf.Max(3.2f, actor.y + 1.7f), actor.z) + suspendedFollow.FollowOffset;
        }
        private void BeginBlend(Vector3 position, Quaternion rotation, float size)
        {
            blendFromPosition = renderedPosition;
            blendFromRotation = renderedRotation;
            blendFromSize = renderedSize;
            blendToPosition = position; blendToRotation = rotation; blendToSize = size;
            blendElapsed = 0; IsBlending = true;
        }
        private void BoardCamera(out Vector3 position, out Quaternion rotation, out float size)
        {
            var board = Board;
            float aspect = Mathf.Max(.1f, session.sideCamera.aspect);
            // Reserve the bottom for the selected-piece tray and both sides for instructions.
            size = Mathf.Max(board.ViewHeight / (2f * .56f), board.ViewWidth / (2f * aspect * .56f));
            rotation = Quaternion.LookRotation(board.transform.forward, board.transform.up);
            position = board.ViewCenter - board.transform.forward * cameraDistance - board.transform.up * (size * .14f);
        }
        private static bool Pressed(Keyboard keys, Key key) { return key != Key.None && keys[key].wasPressedThisFrame; }
        private static bool Held(Keyboard keys, Key key) { return key != Key.None && keys[key].isPressed; }
        private void Update()
        {
            if (session == null || session.State == null) return;
            if (IsActive && (session.State.Mode != WorldMode.Side || session.State.Age != LifeAge.Student ||
                !session.State.CanUse(itemId) || ActiveZone == null || !ActiveZone.isActiveAndEnabled ||
                Board == null || !Board.isActiveAndEnabled || !ActiveZone.Contains(session.side.transform.position)))
            { ForceExit(); return; }
            if (session.MenuOpen || session.IsTransitioning) return;
            var keys = Keyboard.current;
            if (IsOperating && keys != null)
            {
                if (Pressed(keys, cycleKey)) Board.TryCyclePiece();
                if (Pressed(keys, rotateKey)) Board.TryRotate();
                int direction = (Held(keys, rightKey) ? 1 : 0) - (Held(keys, leftKey) ? 1 : 0);
                if (direction == 0) { moveDirection = 0; repeatTimer = 0; }
                else if (direction != moveDirection)
                { Board.TryMove(direction); moveDirection = direction; repeatTimer = moveRepeatDelay; }
                else
                {
                    repeatTimer -= Time.deltaTime;
                    if (repeatTimer <= 0) { Board.TryMove(direction); repeatTimer = moveRepeatInterval; }
                }
                if (Pressed(keys, dropKey) && !Board.TryDrop() && !Board.IsFalling)
                    session.Tell("Spawn is blocked. Move, rotate or select another piece; R clears this test board.");
                if (session.input.ResetPressed)
                { Board.ResetBoard(); session.Tell("Console board cleared. The console stays in your inventory."); }
            }
            Tick(Time.deltaTime);
        }
        public void Tick(float dt)
        {
            if (!IsActive || dt <= 0 || session == null || session.MenuOpen || session.IsTransitioning) return;
            if (IsBlending)
            {
                blendElapsed += dt;
                float t = Mathf.Clamp01(blendElapsed / Mathf.Max(.01f, cameraBlendSeconds));
                float smooth = t * t * (3f - 2f * t);
                renderedPosition = Vector3.Lerp(blendFromPosition, blendToPosition, smooth);
                renderedRotation = Quaternion.Slerp(blendFromRotation, blendToRotation, smooth);
                renderedSize = Mathf.Lerp(blendFromSize, blendToSize, smooth);
                if (t >= 1)
                {
                    IsBlending = false;
                    if (exiting) { ApplyCamera(); FinishExit(); }
                }
                return;
            }
            if (Board != null) Board.Tick(dt);
        }
        // Called by LabPresentation before copying the final view into the mirror feed.
        public void ApplyCamera()
        {
            if (!IsActive || session == null || session.sideCamera == null || session.presentation == null) return;
            if (IsOperating && Board != null) BoardCamera(out renderedPosition, out renderedRotation, out renderedSize);
            var rig = session.presentation.cameraRig;
            if (rig != null && rig.isActiveAndEnabled && rig.IsConfigured)
            {
                rig.SetSideLens(renderedSize);
                rig.sideVirtualCamera.ForceCameraPosition(renderedPosition, renderedRotation);
                rig.sideVirtualCamera.CancelDamping(true);
                rig.sideBrain.ManualUpdate(Time.frameCount, 0f);
            }
            else
            {
                session.sideCamera.orthographic = true;
                session.sideCamera.orthographicSize = renderedSize;
                session.sideCamera.transform.SetPositionAndRotation(renderedPosition, renderedRotation);
            }
        }
        public void ForceExit()
        {
            if (!IsActive) return;
            if (Board != null) Board.SetPreviewVisible(false);
            renderedPosition = session != null ? ReturnPosition() : originalPosition;
            renderedRotation = originalRotation; renderedSize = originalSize;
            exiting = true; ApplyCamera(); FinishExit();
        }
        private void FinishExit()
        {
            if (suspendedFollow != null) suspendedFollow.enabled = followWasEnabled;
            if (session != null && session.presentation != null && session.presentation.cameraRig != null)
            {
                var rig = session.presentation.cameraRig;
                rig.SetSideLens(originalSize);
                if (rig.sideVirtualCamera != null) rig.sideVirtualCamera.PreviousStateIsValid = false;
            }
            IsActive = false; IsBlending = false; exiting = false; ActiveZone = null;
            suspendedFollow = null; releasedFrame = Time.frameCount;
            if (session != null) session.Notify();
        }
        private void OnDisable() { ForceExit(); }
    }
}
