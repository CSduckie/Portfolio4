using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
namespace MirrorOfLife.Editor
{
    public static class MirrorProjectionUpgrade
    {
        const string Root=FoundationBuilder.Root;
        [MenuItem("Mirror of Life/Upgrade held-object projection in TestScene")]
        public static void UpgradeCurrentScene()
        {
            if(Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before upgrading.");
            if(SceneManager.GetActiveScene().name!="TestScene") throw new InvalidOperationException("Open TestScene.");
            Apply(UnityEngine.Object.FindFirstObjectByType<GameSession>());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }
        public static void Apply(GameSession session)
        {
            if(Application.isPlaying || session==null) throw new InvalidOperationException("An editable TestScene is required.");
            EnsureFolder(Root+"/Prefabs/Projection"); EnsureFolder(Root+"/Art/Materials/MirrorWorld");
            var world=GameObject.Find("_MirrorWorld").transform;
            var room=GameObject.Find("_Room3D").transform;
            var source=room.GetComponentsInChildren<LabInteractable>(true).First(p=>p.kind==InteractionKind.Move);
            bool first=session.projection==null;
            if(first)
            {
                foreach(var link in session.checkpoints.links.Where(l=>l.puzzleId.StartsWith("bridge_")).ToArray())
                    link.gameObject.SetActive(false);
                session.checkpoints.links=session.checkpoints.links.Where(l=>l!=null && !l.puzzleId.StartsWith("bridge_")).ToArray();
                var old=room.Find("PlacementSocket"); if(old!=null) old.gameObject.SetActive(false);
                old=room.Find("PlacementPreview"); if(old!=null) old.gameObject.SetActive(false);
                session.checkpoints.interactor.preview=null; session.checkpoints.interactor.previewRenderer=null;
                if(PrefabUtility.IsPartOfPrefabInstance(source))
                    PrefabUtility.UnpackPrefabInstance(source.gameObject,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                source.stageLinks=new WorldLink[0]; source.displayName="Pick up projection block";
                source.description="Carry this block to the mirror. Its orthographic silhouette becomes a platform when entering.";
                source.transform.localScale=new Vector3(1.15f,0.22f,0.6f);
                source.homePosition=new Vector3(source.transform.position.x,1.41f,source.transform.position.z);
                source.transform.position=source.homePosition;
                PrefabUtility.SaveAsPrefabAssetAndConnect(source.gameObject,Root+"/Prefabs/Interactables/PF_CarryableBlock.prefab",InteractionMode.AutomatedAction);
                source.session=session;
                var systemTemplate=new GameObject("PF_MirrorProjection"); systemTemplate.AddComponent<MirrorProjection>();
                var systemAsset=PrefabUtility.SaveAsPrefabAsset(systemTemplate,Root+"/Prefabs/Systems/PF_MirrorProjection.prefab");
                UnityEngine.Object.DestroyImmediate(systemTemplate);
                var system=(GameObject)PrefabUtility.InstantiatePrefab(systemAsset,session.transform);
                system.name="MirrorProjection"; session.projection=system.GetComponent<MirrorProjection>();
                var material=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Art/Materials/MirrorWorld/M_Projection.mat");
                if(material==null)
                {
                    material=new Material(Shader.Find("Universal Render Pipeline/Unlit")); material.name="M_Projection";
                    material.SetColor("_BaseColor",new Color(0.96f,0.68f,0.30f));
                    AssetDatabase.CreateAsset(material,Root+"/Art/Materials/MirrorWorld/M_Projection.mat");
                }
                var template=new GameObject("PF_ProjectedPlatform",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider),typeof(ProjectedPlatform));
                var platform=template.GetComponent<ProjectedPlatform>();
                platform.meshFilter=template.GetComponent<MeshFilter>(); platform.solid=template.GetComponent<MeshCollider>(); platform.solid.enabled=false;
                var renderer=template.GetComponent<MeshRenderer>(); renderer.sharedMaterial=material; renderer.enabled=false;
                renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
                var asset=PrefabUtility.SaveAsPrefabAsset(template,Root+"/Prefabs/Projection/PF_ProjectedPlatform.prefab");
                UnityEngine.Object.DestroyImmediate(template);
                session.projection.platforms=new ProjectedPlatform[4];
                for(int age=0;age<4;age++)
                {
                    var stage=world.Find("Stage_"+((LifeAge)age));
                    var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,stage);
                    go.name="ProjectedPlatform"; go.transform.position=Vector3.zero;
                    var p=go.GetComponent<ProjectedPlatform>();p.puzzleId="bridge_"+age;session.projection.platforms[age]=p;
                    var hint=stage.Find("BridgeHint"); if(hint!=null) hint.GetComponent<TextMesh>().text="GAP\nCARRY BLOCK TO MIRROR\nALIGN PROJECTION > ENTER";
                }
                var preview=(GameObject)PrefabUtility.InstantiatePrefab(asset,world);
                preview.name="ProjectionPreview";session.projection.preview=preview.GetComponent<ProjectedPlatform>();
            }
            session.projection.session=session;session.projection.source=source;session.projection.mirrorSurface=session.transition.mirrorSurface;
            RemoveBorder(session.transition);
            var desk=room.Find("DeskLabel");if(desk!=null) desk.GetComponent<TextMesh>().text="02 / LINKED OBJECTS\nCARRY   ROTATE   OPEN";
            var instructions=room.GetComponentsInChildren<LabInteractable>().FirstOrDefault(p=>p.kind==InteractionKind.Inspect);
            if(instructions!=null) instructions.description="Pick up the long block with E. Carry it to the mirror, move/aim to align its orthographic silhouette across the gap, then enter with E. C returns it to the table. R resets the unfinished projection.";
            MirrorPresentationUpgrade.Apply(session);
            SideActorUpgrade.Apply(session);
            foreach(var component in UnityEngine.Object.FindObjectsByType<Component>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(component!=null && PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);AssetDatabase.SaveAssets();
        }
        private static void RemoveBorder(MirrorTransition transition)
        {
            string path=Root+"/Prefabs/Systems/PF_MirrorTransition.prefab";
            var content=PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach(var edge in content.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Edge_")).ToArray())
                    edge.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(content,path);
            }
            finally {PrefabUtility.UnloadPrefabContents(content);}
            foreach(var edge in transition.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Edge_")).ToArray())
                edge.gameObject.SetActive(false);
        }
        private static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path)) return;
            int split=path.LastIndexOf('/');string parent=path.Substring(0,split);
            EnsureFolder(parent);AssetDatabase.CreateFolder(parent,path.Substring(split+1));
        }
    }
}
