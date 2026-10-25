using UnityEngine;
namespace MirrorOfLife
{
    // Explicit 3D-to-side-world binding. Rendering and collision share one target.
    public sealed class WorldLink : MonoBehaviour
    {
        public GameSession session;
        public string puzzleId;
        public Transform target;
        public Vector3 restingPosition;
        public Vector3 activePosition;
        public Vector3 restingEuler;
        public Vector3 activeEuler;
        public bool completesPuzzle = true;
        public int State { get; private set; }
        public bool IsCompleted { get { return session.State.CompletedPuzzles.Contains(puzzleId); } }
        public bool CanSet(int state)
        {
            Vector3 center = state == 0 ? restingPosition : activePosition;
            var cc = session.side.GetComponent<CharacterController>();
            Bounds proposed = new Bounds(center, target.lossyScale + Vector3.one * 0.04f);
            return !proposed.Intersects(cc.bounds);
        }
        public bool TrySet(int state)
        {
            state = state == 0 ? 0 : 1;
            if (!CanSet(state)) { session.Tell("Invalid placement: the block would overlap Jay. Original position kept."); return false; }
            State = state; Apply(); session.Notify(); return true;
        }
        public void Apply()
        {
            target.position = State == 0 ? restingPosition : activePosition;
            target.rotation = Quaternion.Euler(State == 0 ? restingEuler : activeEuler);
            Physics.SyncTransforms();
        }
        public void ResetUnfinished()
        {
            if (IsCompleted) return;
            State = 0; Apply();
        }
        // Roll back a captured reset state; this is not a new player placement.
        internal void RestoreResetState(int state) { State = state; Apply(); }
        public void Complete() { if (completesPuzzle) session.State.CompletedPuzzles.Add(puzzleId); }
    }
}
