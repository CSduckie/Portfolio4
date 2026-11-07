using UnityEngine;
namespace MirrorOfLife
{
    public enum MarkerKind { Checkpoint, CompletePuzzle, Grow, Finish }
    public sealed class ProgressMarker : MonoBehaviour
    {
        public GameSession session;
        public MarkerKind kind;
        public LifeAge age;
        public string stableId;
        public string puzzleId;
        public Transform checkpoint;
        private bool visited;
        private bool visualsHidden;
        private void Start() { HideCheckpointVisuals(); }
        public void HideCheckpointVisuals()
        {
            if (kind != MarkerKind.Checkpoint) return;
            CheckpointPoint.HideVisualsUnder(transform);
            visualsHidden = true;
        }
        private void Update()
        {
            if (kind == MarkerKind.Checkpoint && !visualsHidden) HideCheckpointVisuals();
            if (!session.SideRunning || session.State.Age != age) return;
            Vector3 d = session.side.transform.position - transform.position;
            if (Mathf.Abs(d.x) > 0.8f || Mathf.Abs(d.y) > 2f || Mathf.Abs(d.z) > 1f) return;
            if (kind == MarkerKind.Grow)
            {
                if (!session.State.CompletedPuzzles.Contains(puzzleId)) { session.Tell("Complete the bridge test before reaching the growth node."); return; }
                session.Advance(age, stableId); return;
            }
            if (visited) return; visited = true;
            if (kind == MarkerKind.Checkpoint) session.checkpoints.ArriveAtCheckpoint(checkpoint.position, puzzleId, this);
            else if (kind == MarkerKind.CompletePuzzle)
            {
                session.State.CompletedPuzzles.Add(puzzleId);
                session.checkpoints.SetCheckpoint(checkpoint.position, "slope_" + (int)age);
                session.Notify(); session.Tell("Bridge test complete. Its state will survive puzzle resets.");
            }
            else session.Tell("M1 acceptance route complete. Full story puzzles and the ending belong to later milestones.");
        }
    }
}
