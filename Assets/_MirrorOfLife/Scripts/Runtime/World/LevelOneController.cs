using UnityEngine;
namespace MirrorOfLife
{
    [DefaultExecutionOrder(-90)]
    public sealed class LevelOneController : MonoBehaviour
    {
        public GameSession session;
        public Transform spawn;
        public Transform legacyChildSpawn;
        public GameObject[] legacyStages;
        public GameObject legacyRoomItems;
        public float cameraMinX=180f, cameraMaxX=268f;
        private void Start()
        {
            if(session==null) session=FindFirstObjectByType<GameSession>();
            if(session==null || spawn==null) return;
            foreach(var stage in legacyStages) if(stage!=null) stage.SetActive(false);
            if(legacyRoomItems!=null) legacyRoomItems.SetActive(false);
            if(session.projection!=null) foreach(var block in session.projection.blocks) if(block!=null) block.puzzleId="level1_blocks";
            session.checkpoints.stageSpawns[0]=spawn;
            session.checkpoints.BeginStage();
            session.checkpoints.SetCheckpoint(spawn.position,"level1_blocks");
            session.presentation.useLevelBounds=true;
            session.presentation.levelMinX=cameraMinX;
            session.presentation.levelMaxX=cameraMaxX;
        }
        public void UseLegacyAcceptance()
        {
            if(session==null) session=FindFirstObjectByType<GameSession>();
            if(session==null) return;
            if(session.bubbles!=null) session.bubbles.ClearBubble();
            foreach(var stage in legacyStages) if(stage!=null) stage.SetActive(true);
            if(legacyRoomItems!=null) legacyRoomItems.SetActive(true);
            if(session.projection!=null) foreach(var block in session.projection.blocks) if(block!=null) block.puzzleId="bridge_0";
            if(legacyChildSpawn!=null) session.checkpoints.stageSpawns[0]=legacyChildSpawn;
            session.presentation.useLevelBounds=false;
            session.checkpoints.BeginStage();
            session.checkpoints.SetCheckpoint(session.checkpoints.stageSpawns[(int)session.State.Age].position,"bridge_"+(int)session.State.Age);
            gameObject.SetActive(false);
        }
    }
}