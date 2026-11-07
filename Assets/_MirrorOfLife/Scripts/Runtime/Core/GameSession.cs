using System;
using UnityEngine;
namespace MirrorOfLife
{
    [DefaultExecutionOrder(-100)]
    public sealed class GameSession : MonoBehaviour
    {
        public GameTuning tuning;
        [Tooltip("Age at the start of a new run. Existing scenes start as a child.")]
        public LifeAge startingAge = LifeAge.Child;
        [Tooltip("Inherited inventory for direct scene entry only. Never applied to transferred progress.")]
        public string[] initialInventory = Array.Empty<string>();
        [Tooltip("Opt-in arrival rule: put carried items back into this room for physical collection. Delivered items and story progress are preserved.")]
        public bool returnOwnedItemsToRoomOnArrival;
        public GameInput input;
        public SideMotor side;
        public RoomMotor room;
        public Camera sideCamera;
        public Camera roomCamera;
        public Camera mirrorCamera;
        public CheckpointService checkpoints;
        public LabPresentation presentation;
        public MirrorTransition transition;
        public MirrorProjection projection;
        public BubbleController bubbles;
        public SideInteractor sideInteractor;
        public StudentConsoleController studentConsole;
        public SuitcaseController suitcase;
        public WeightInventoryController weights;
        public AdultMouseController adultMouse;
        public AdultSuitcaseController adultSuitcase;
        public ElderBookReader elderBookReader;
        public SessionState State { get; private set; }
        public bool MenuOpen { get; private set; }
        public bool IsChangingScene { get; private set; }
        public bool ReceivedStageTransfer { get; private set; }
        public bool HasStarted { get; private set; }
        public bool IsTransitioning { get { return transition != null && transition.IsActive; } }
        public string Message { get; private set; }
        public float MessageUntil { get; private set; }
        public event Action Changed;
        public AgeProfile Profile { get { return tuning.Profile(State.Age); } }
        public bool BookInputBlocked { get { return elderBookReader != null && elderBookReader.BlocksInput; } }
        public bool SideRunning { get { return !BookInputBlocked && !IsChangingScene && !MenuOpen && !IsTransitioning && !(studentConsole != null && studentConsole.BlocksPlayer) && (State.Mode == WorldMode.Side || !tuning.pauseSideWorldInRoom); } }
        public bool SideInputActive { get { return !BookInputBlocked && !IsChangingScene && !MenuOpen && !IsTransitioning && !(studentConsole != null && studentConsole.BlocksPlayer) && State.Mode == WorldMode.Side && !(suitcase != null && suitcase.BlocksPlayerInput) && !(weights != null && weights.BlocksPlayerInput) && !(adultMouse != null && adultMouse.BlocksPlayerInput) && !(adultSuitcase != null && adultSuitcase.BlocksPlayerInput); } }
        public bool RoomInputActive { get { return !IsChangingScene && State != null && State.Mode == WorldMode.Room &&
            !BookInputBlocked && !MenuOpen && !IsTransitioning && !AdultBookProjection.IsAdjustingFor(this); } }
        private void Awake()
        {
            State = StageTransfer.Consume(gameObject.scene);
            ReceivedStageTransfer = State != null;
            IsChangingScene = ReceivedStageTransfer && StageSceneTransition.Active != null;
            if (!ReceivedStageTransfer)
            {
                State = new SessionState(startingAge);
                if (initialInventory != null) foreach (var id in initialInventory)
                    if (!string.IsNullOrWhiteSpace(id)) State.Acquire(id);
            }
            else if (returnOwnedItemsToRoomOnArrival)
            {
                // Only run on arrival, never on mirror crossings or checkpoint resets.
                // ReturnToWorld leaves delivered quest items and completion records intact.
                for (int i = State.OwnedItems.Count - 1; i >= 0; i--)
                    State.ReturnToWorld(State.OwnedItems[i]);
                State.CaneEquipped = false;
            }
            Message = "Explore the room. Face the mirror and press E.";
        }
        internal void AcceptStageTransfer(SessionState nextState)
        {
            State = nextState;
            IsChangingScene = true;
        }
        internal void BeginSceneChange() { if (elderBookReader != null) elderBookReader.Close(); IsChangingScene = true; UpdateCursor(); }
        internal void EndSceneChange() { IsChangingScene = false; if (State != null) UpdateCursor(); }
        internal void RestoreSceneChangeState(SessionState previous) { State = previous; }
        private void Start() { side.ApplyProfile(); checkpoints.BeginStage(); RestoreWorldView(); Notify(); HasStarted = true; }
        private void Update()
        {
            // A crossing is atomic: repeated E/Tab and resets cannot interrupt it or reset airborne state.
            if (BookInputBlocked || IsChangingScene || IsTransitioning) return;
            if (input.MenuPressed) { MenuOpen = !MenuOpen; UpdateCursor(); }
            if (MenuOpen) return;
            bool portableHeld = (weights != null && weights.IsHolding) || (suitcase != null && suitcase.IsHolding) ||
                (adultMouse != null && adultMouse.BlocksPlayerInput) || (adultSuitcase != null && adultSuitcase.BlocksPlayerInput);
            if (portableHeld && (input.ReturnPressed || input.ResetPressed || input.RestartPressed))
            {
                // Cancellation shortcuts own this frame even if B/V/F is pressed with them.
                if (weights != null) weights.CancelHolding();
                if (suitcase != null) suitcase.CancelHolding();
                CancelAdultOperations();
                if (input.ReturnPressed && State.Mode == WorldMode.Side) EnterRoom();
                else if (input.ResetPressed) checkpoints.ResetCurrentPuzzle();
                else if (input.RestartPressed) checkpoints.Respawn("Returned to the checkpoint.");
                return;
            }
            if (weights != null && weights.HandleInput()) return;
            if (suitcase != null && suitcase.HandleInput()) return;
            if (studentConsole != null && studentConsole.HandleToggleInput()) return;
            if (studentConsole != null && studentConsole.IsActive) return;
            if (input.ReturnPressed && State.Mode == WorldMode.Side) { EnterRoom(); return; }
            if (input.ResetPressed) checkpoints.ResetCurrentPuzzle();
            if (input.RestartPressed) checkpoints.Respawn("Returned to the checkpoint.");
        }
        public void EnterSide() { RequestTransition(WorldMode.Side); }
        public void EnterRoom() { RequestTransition(WorldMode.Room); }
        public void CancelAdultOperations()
        {
            if (adultMouse != null) adultMouse.CancelDrag();
            if (adultSuitcase != null) adultSuitcase.CancelHolding();
            var book = AdultBookProjection.AdjustingFor(this);
            if (book != null) book.CancelAdjustment();
        }
        private void RequestTransition(WorldMode target)
        {
            if (BookInputBlocked || IsChangingScene || IsTransitioning || MenuOpen || State.Mode == target) return;
            if (studentConsole != null && studentConsole.IsActive)
            { Tell("Exit the handheld console before crossing the mirror."); return; }
            if (suitcase != null) suitcase.CancelHolding();
            if (weights != null) weights.CancelHolding();
            CancelAdultOperations();
            if (target == WorldMode.Side && projection != null && !projection.PrepareEntry()) return;
            if (transition != null && transition.isActiveAndEnabled) transition.Begin(target);
            else CompleteTransition(target);
        }
        public void CompleteTransition(WorldMode target)
        {
            if (elderBookReader != null) elderBookReader.Close();
            CancelAdultOperations();
            if (weights != null) weights.CancelHolding();
            if (studentConsole != null && studentConsole.IsActive) studentConsole.ForceExit();
            if (target == WorldMode.Side && projection != null) projection.CommitEntry();
            State.Mode = target;
            int ejectedWeights = 0;
            if(target == WorldMode.Room)
            {
                if(projection != null) projection.ClearOnRoomReturn();
                if(checkpoints.interactor != null) checkpoints.interactor.ReleaseForRoom();
                if(weights != null) ejectedWeights = weights.EjectPlacedWeights();
            }
            RestoreWorldView();
            string sideHelp = bubbles != null && bubbles.isActiveAndEnabled
                ? "Inside the mirror. A / D move; Space pops a carried bubble, or jumps if this age can jump; F uses the wand when ready; Tab returns."
                : "Inside the mirror. A / D move; " + (Profile.AllowedJumps > 0 ? "Space jumps" + (Profile.AllowedJumps == 2 ? " (twice)" : "") + "; " : "") + "Tab returns to the room.";
            bool hasBlocks = projection != null && projection.blocks != null && projection.blocks.Length > 0;
            string roomHelp = hasBlocks
                ? "2D paused. Projected platforms cleared; stored blocks eject back into the room. Position, jumps and inventory are kept."
                : "2D paused. Position, remaining jumps and inventory are kept. Face the mirror and press E to return.";
            if (ejectedWeights > 0) roomHelp += " Placed weights ejected into the room; pick them up with E to use them again.";
            Tell(target == WorldMode.Side ? sideHelp : roomHelp);
            Notify();
        }
        public void RestoreWorldView()
        {
            if (State == null || roomCamera == null || sideCamera == null) return;
            var grid=checkpoints!=null && checkpoints.interactor!=null ? checkpoints.interactor.gridPlacement : null;
            bool placement=grid!=null && grid.IsActive && grid.IsReady;
            roomCamera.enabled = State.Mode == WorldMode.Room && !placement;
            sideCamera.enabled = State.Mode == WorldMode.Side || placement;
            roomCamera.GetComponent<AudioListener>().enabled = roomCamera.enabled;
            sideCamera.GetComponent<AudioListener>().enabled = sideCamera.enabled;
            UpdateCursor();
        }
        public void UpdateCursor()
        {
            bool locked = State.Mode == WorldMode.Room && !BookInputBlocked && !MenuOpen && !IsTransitioning && !IsChangingScene;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked && !IsTransitioning && !IsChangingScene;
        }
        public void Tell(string text) { Message = text; MessageUntil = Time.unscaledTime + 5f; }
        public void Notify() { if (Changed != null) Changed(); }
        public bool Advance(LifeAge expected, string node)
        {
            if (!State.TryGrow(expected, node)) return false;
            if (elderBookReader != null) elderBookReader.Close();
            CancelAdultOperations();
            if (suitcase != null) suitcase.CancelHolding();
            if (weights != null) weights.CancelHolding();
            if (studentConsole != null && studentConsole.IsActive) studentConsole.ForceExit();
            side.ApplyProfile(); checkpoints.BeginStage(); presentation.ApplyAge(); Notify();
            Tell("Growth reached: " + Profile.displayName + ". The same room holds new meanings.");
            return true;
        }
        private void OnDestroy() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }
}
