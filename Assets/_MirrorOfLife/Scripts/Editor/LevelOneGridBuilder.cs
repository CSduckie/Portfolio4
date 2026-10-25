using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
namespace MirrorOfLife.Editor
{
    public static class LevelOneGridBuilder
    {
        const string Root=FoundationBuilder.Root;
        public const float DefaultProjectionWorldScale=80f/27f;
        [MenuItem("Mirror of Life/Apply Unit Grid to Level1TestScene")]
        public static void Apply()
        {
            if(Application.isPlaying) throw new InvalidOperationException("Stop Play Mode.");
            var session=UnityEngine.Object.FindFirstObjectByType<GameSession>();
            if(session==null || session.gameObject.scene.name!="Level1TestScene") throw new InvalidOperationException("Open Level1TestScene.");
            session.presentation.projectionWorldScale=DefaultProjectionWorldScale;
            foreach(string name in new[]{"Cube","Ramp"})
            {
                string path=Root+"/Prefabs/Items/PF_BuildingBlock_"+name+".prefab";
                var content=PrefabUtility.LoadPrefabContents(path);
                try { content.transform.localScale=Vector3.one/DefaultProjectionWorldScale; PrefabUtility.SaveAsPrefabAsset(content,path); }
                finally { PrefabUtility.UnloadPrefabContents(content); }
            }
            string childPath=Root+"/Data/AgeProfiles/Age_Child_Level01.asset";
            string tuningPath=Root+"/Data/Settings/GameTuning_Level01.asset";
            if(AssetDatabase.LoadAssetAtPath<AgeProfile>(childPath)==null)
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(session.tuning.ages[0]),childPath);
            if(AssetDatabase.LoadAssetAtPath<GameTuning>(tuningPath)==null)
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(session.tuning),tuningPath);
            var child=AssetDatabase.LoadAssetAtPath<AgeProfile>(childPath);
            var tuning=AssetDatabase.LoadAssetAtPath<GameTuning>(tuningPath);
            child.maxSlope=45f; child.limitHighFalls=false; tuning.ages[0]=child; session.tuning=tuning;
            EditorUtility.SetDirty(child);EditorUtility.SetDirty(tuning);
            var interactor=session.checkpoints.interactor;
            var grid=interactor.GetComponent<MirrorGridPlacement>();
            if(grid==null) grid=interactor.gameObject.AddComponent<MirrorGridPlacement>();
            grid.session=session; grid.interactor=interactor; grid.cellSize=1f;grid.gridOrigin=Vector2.zero;grid.planeDistance=1f;
            string materialPath=Root+"/Art/Materials/Level01/M_Level01_PlacementGrid.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(mat==null)
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                mat.name="M_Level01_PlacementGrid";mat.SetColor("_BaseColor",new Color(.3f,.8f,.9f,.3f));
                mat.SetFloat("_Surface",1);mat.SetFloat("_ZWrite",0);
                mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.renderQueue=3000;
                AssetDatabase.CreateAsset(mat,materialPath);
            }
            grid.gridMaterial=mat;interactor.gridPlacement=grid;
            // Supply is still exactly two squares and three wedges.
            for(int i=0;i<session.projection.blocks.Length;i++)
            {
                var block=session.projection.blocks[i];
                block.transform.localScale=Vector3.one/DefaultProjectionWorldScale;block.transform.rotation=Quaternion.identity;
                block.transform.position=new Vector3(-7.5f+(i%3)*1.3f,1.32f+.5f/DefaultProjectionWorldScale,2.05f+(i/3)*1.4f);
                var prop=block.GetComponent<LabInteractable>();prop.homePosition=block.transform.position;
                PrefabUtility.RecordPrefabInstancePropertyModifications(block.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(prop);
            }
            string levelPath=Root+"/Prefabs/Levels/Level01/PF_Level01_Child.prefab";
            var level=PrefabUtility.LoadPrefabContents(levelPath);
            try { ApplyTerrain(level.transform);PrefabUtility.SaveAsPrefabAsset(level,levelPath); }
            finally { PrefabUtility.UnloadPrefabContents(level); }
            var current=UnityEngine.Object.FindFirstObjectByType<LevelOneController>();
            ApplyTerrain(current.transform);
            foreach(var t in current.GetComponentsInChildren<Transform>(true))
                if(PrefabUtility.IsPartOfPrefabInstance(t)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            float width=Mathf.Abs(session.projection.mirrorSurface.lossyScale.x);
            float height=Mathf.Abs(session.projection.mirrorSurface.lossyScale.y);
            var crop=MirrorTransition.FitView(width/height,session.sideCamera.aspect);
            session.sideCamera.orthographicSize=height*DefaultProjectionWorldScale/(2f*crop.height);
            session.sideCamera.transform.position=new Vector3(Mathf.Clamp(current.spawn.position.x+2.4f,current.cameraMinX+6f,current.cameraMaxX-6f),Mathf.Max(3.2f,current.spawn.position.y+1.7f),20f);
            session.presentation.SyncMirrorView();
            EditorUtility.SetDirty(session);EditorUtility.SetDirty(interactor);EditorUtility.SetDirty(grid);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(session.gameObject.scene);EditorSceneManager.SaveScene(session.gameObject.scene);
            Debug.Log("Level 01 grid applied: original view scale, one metre projections and sockets, child 45 degree slopes.");
        }

        [MenuItem("Mirror of Life/Restore Level 01 Original View")]
        public static void RestoreOriginalView()
        {
            if(Application.isPlaying) throw new InvalidOperationException("Stop Play Mode.");
            var session=UnityEngine.Object.FindFirstObjectByType<GameSession>();
            if(session==null || session.gameObject.scene.name!="Level1TestScene") throw new InvalidOperationException("Open Level1TestScene.");
            var blocks=session.projection.blocks;
            var oldHeights=new float[blocks.Length];
            for(int i=0;i<blocks.Length;i++) oldHeights[i]=blocks[i].GetComponent<Renderer>().bounds.size.y;
            session.presentation.projectionWorldScale=DefaultProjectionWorldScale;
            float roomSize=1f/DefaultProjectionWorldScale;
            foreach(string name in new[]{"Cube","Ramp"})
            {
                string path=Root+"/Prefabs/Items/PF_BuildingBlock_"+name+".prefab";
                var content=PrefabUtility.LoadPrefabContents(path);
                try { content.transform.localScale=Vector3.one*roomSize;PrefabUtility.SaveAsPrefabAsset(content,path); }
                finally { PrefabUtility.UnloadPrefabContents(content); }
            }
            for(int i=0;i<blocks.Length;i++)
            {
                var block=blocks[i];var prop=block.GetComponent<LabInteractable>();
                block.transform.localScale=Vector3.one*roomSize;
                // Preserve each supply block's bottom and home location on its current support.
                float delta=(block.GetComponent<Renderer>().bounds.size.y-oldHeights[i])*.5f;
                block.transform.position+=Vector3.up*delta;prop.homePosition+=Vector3.up*delta;
                PrefabUtility.RecordPrefabInstancePropertyModifications(block.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(prop);
            }
            Vector3 actor=session.side.transform.position;
            session.sideCamera.transform.position=new Vector3(
                Mathf.Clamp(actor.x+2.4f,session.presentation.levelMinX+6f,session.presentation.levelMaxX-6f),
                Mathf.Max(3.2f,actor.y+1.7f),actor.z-20f);
            session.presentation.SyncMirrorView();
            EditorUtility.SetDirty(session.presentation);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
            EditorSceneManager.SaveScene(session.gameObject.scene);
            Debug.Log("Level 01 original framing restored; smaller room blocks still project into one metre grid cells.");
        }

        static void ApplyTerrain(Transform root)
        {
            var a=root.Find("Section_01");var b=root.Find("Section_02");
            Set(a,"Start",0,6,0);Set(a,"Step_01",6,9,1);Set(a,"Low_01",9,14,0);
            Set(a,"Step_02",14,16,1);Set(a,"Step_03",16,19,2);Set(a,"Middle_01",19,22,1);
            Set(a,"Notch_01",22,23,0);Set(a,"Middle_02",23,29,1);Set(a,"Notch_02",29,30,1);
            Set(a,"Step_04",30,32,2);Set(a,"Middle_03",32,35,1);Set(a,"SwitchApproach",35,38,0);
            Set(a,"HighPlatform",38,42,3);Set(a,"DescentStep",42,43,2);Set(a,"DescentBase",43,44,1);
            Set(a,"Low_02",44,48,0);Set(a,"FinalStep",48,50,1);Set(a,"End",50,52,0);
            Pose(a,"HighPlatformOverhang",new Vector3(37,2.5f,0),new Vector3(2,1,2));
            Pose(a,"Door_A",new Vector3(39,4,0));Pose(a,"Switch_A",new Vector3(37,.8f,-.05f));
            Set(root.Find("ContinuousConnector"),"WalkThrough",52,56,0);
            Pose(root.Find("ContinuousConnector"),"SectionBoundary",new Vector3(55,1,0));
            Set(b,"Start",56,62,0);Set(b,"DoorPlatform",62,66,1);
            Set(b,"BubbleIsland_01",70,72,1);Set(b,"BubbleIsland_02",80,82,1);
            Set(b,"WallApproach",82,86,0);Set(b,"HighWall",86,88,3);Set(b,"WallExit",88,91,1);
            Set(b,"StairApproach",91,95,0);Set(b,"StairBase",95,96,0);
            Set(b,"StairSupport_01",96,97,1);Set(b,"StairSupport_02",97,98,2);Set(b,"SchoolPlatform",98,104,3);
            Pose(b,"SwitchPerch",new Vector3(58,2.5f,0),new Vector3(2,1,2));
            Pose(b,"Door_B",new Vector3(64,2,0));Pose(b,"Switch_B",new Vector3(58,3.8f,-.05f));
            Pose(b,"SchoolNPC",new Vector3(103,3.9f,0));Pose(b,"SchoolHint",new Vector3(99,6,1));
            Pose(root,"Checkpoint_Upper",new Vector3(35.5f,.06f,0));
            Pose(root,"Checkpoint_BubbleIslands",new Vector3(81,1.06f,0));
            Pose(root,"Checkpoint_FinalStair",new Vector3(94,.06f,0));
            Pose(root,"LeftBoundary",new Vector3(-.5f,1.5f,0));
            Pose(root,"RightBoundary",new Vector3(104.5f,4.5f,0));
            var hint=a.Find("BuildHint").GetComponent<TextMesh>();
            hint.text="1 UNIT BLOCKS / 1 UNIT SLOTS\nTAB > ROOM > E PICK UP\nCLICK > WASD / Q Z > CLICK";
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
            { renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false; }
        }
        static void Set(Transform parent,string name,float left,float right,float top)
        {
            var t=parent.Find(name);
            if(t==null)
            {
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/World/PF_Block.prefab");
                t=((GameObject)PrefabUtility.InstantiatePrefab(asset,parent)).transform;t.name=name;
                t.GetComponent<Renderer>().sharedMaterial=parent.GetComponentInChildren<Renderer>().sharedMaterial;
            }
            t.localPosition=new Vector3((left+right)*.5f,(top-1)*.5f,0);
            t.localScale=new Vector3(right-left,top+1,2);
        }
        static void Pose(Transform parent,string name,Vector3 position)
        { var t=parent.Find(name);if(t!=null) t.localPosition=position; }
        static void Pose(Transform parent,string name,Vector3 position,Vector3 scale)
        { var t=parent.Find(name);if(t!=null) {t.localPosition=position;t.localScale=scale;} }
    }
}
