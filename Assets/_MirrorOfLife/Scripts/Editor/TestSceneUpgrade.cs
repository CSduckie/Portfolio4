using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace MirrorOfLife.Editor
{
    public static class TestSceneUpgrade
    {
        const string Root = FoundationBuilder.Root;
        [MenuItem("Mirror of Life/Open TestScene")]
        public static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(FoundationBuilder.ScenePath);
        }
        [MenuItem("Mirror of Life/Apply TestScene Mirror Update")]
        public static void UpgradeOpenScene()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before editing.");
            var scene = SceneManager.GetActiveScene();
            string previous = Root + "/Scenes/Prototype/M1_Foundation.unity";
            if (scene.path != previous && scene.path != FoundationBuilder.ScenePath)
                throw new InvalidOperationException("Open the existing foundation or TestScene before upgrading.");
            if (scene.path == previous)
            {
                var error = AssetDatabase.MoveAsset(previous, FoundationBuilder.ScenePath);
                if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            }
            Apply();
            EditorSceneManager.SaveScene(scene, FoundationBuilder.ScenePath);
            var entries = EditorBuildSettings.scenes.Where(s => s.path != previous && s.path != FoundationBuilder.ScenePath).ToList();
            entries.Insert(0, new EditorBuildSettingsScene(FoundationBuilder.ScenePath, true));
            EditorBuildSettings.scenes = entries.ToArray();
            AssetDatabase.SaveAssets();
        }
        // Shared by the migration and initial scene builder. Presence of FloorMirror prevents scaling twice.
        public static void Apply()
        {
            var session = UnityEngine.Object.FindFirstObjectByType<GameSession>();
            var room = GameObject.Find("_Room3D").transform;
            if (room.Find("FloorMirror") == null)
            {
                UpgradeRoom(room, session);
                WidenFloorMirror(room.Find("FloorMirror"));
            }
            var surface = room.Find("FloorMirror/Enter the mirror");
            session.mirrorCamera.orthographicSize=session.sideCamera.orthographicSize;
            session.presentation.mirrorSurfaceRenderer=surface.GetComponent<Renderer>();
            var rt = session.mirrorCamera.targetTexture;
            rt.Release(); rt.width = 1920; rt.height = 1080;
            EditorUtility.SetDirty(rt);
            Rect crop=MirrorTransition.FitView(surface.lossyScale.x/surface.lossyScale.y,16f/9f);
            var material=surface.GetComponent<Renderer>().sharedMaterial;
            material.SetTextureScale("_BaseMap",new Vector2(-crop.width,-crop.height));
            material.SetTextureOffset("_BaseMap",new Vector2(crop.xMax,crop.yMax));
            EditorUtility.SetDirty(material);
            session.roomCamera.farClipPlane = 40;
            IsolateMirrorText(session);
            session.presentation.roomTitle.transform.position=new Vector3(-1.9f,4.85f,8.28f);
            EditorUtility.SetDirty(session.tuning);
            if(session.transition==null) BuildTransition(session,surface);
            else if(session.transition.sheet==null) UpgradeTransition(session,surface);
            var hud=UnityEngine.Object.FindFirstObjectByType<LabHud>();
            if(hud.GetComponent<CanvasGroup>()==null) hud.gameObject.AddComponent<CanvasGroup>();
            foreach (var component in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            MirrorProjectionUpgrade.Apply(session);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }
        private static void IsolateMirrorText(GameSession session)
        {
            const string name="MirrorWorldText";
            int layer=LayerMask.NameToLayer(name);
            if(layer<0)
            {
                var tags=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
                var layers=tags.FindProperty("layers");
                for(int i=8;i<32;i++)
                    if(string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue))
                    { layers.GetArrayElementAtIndex(i).stringValue=name; layer=i; break; }
                if(layer<0) throw new InvalidOperationException("No free layer for mirror-world labels.");
                tags.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach(var label in GameObject.Find("_MirrorWorld").GetComponentsInChildren<TextMesh>(true)) label.gameObject.layer=layer;
            session.roomCamera.cullingMask &= ~(1<<layer);
            session.sideCamera.cullingMask |= 1<<layer;
            session.mirrorCamera.cullingMask |= 1<<layer;
        }
        private static void Pose(Transform root, string name, Vector3 p, Vector3 scale)
        {
            var t = root.Find(name); t.position = p; t.localScale = scale;
        }
        private static void UpgradeRoom(Transform room, GameSession session)
        {
            Pose(room,"Floor",new Vector3(0,-0.25f,0),new Vector3(24,0.5f,21));
            Pose(room,"Wall_Back",new Vector3(0,2.5f,10.2f),new Vector3(24,5,0.35f));
            Pose(room,"Wall_Front",new Vector3(0,2.5f,-10.5f),new Vector3(24,5,0.35f));
            Pose(room,"Wall_Left",new Vector3(-12,2.5f,0),new Vector3(0.35f,5,21));
            Pose(room,"Wall_Right",new Vector3(12,2.5f,0),new Vector3(0.35f,5,21));
            Pose(room,"AgeAccent",new Vector3(0,4.65f,9.95f),new Vector3(23.5f,0.09f,0.05f));
            string[] left = {"Desk_LinkedObjects","Move linked block","PlacementSocket","Rotate linked platform","Open linked lid","DeskLabel"};
            string[] right = {"Desk_State","Acquire test token","Delivery station","Cane","Read lab instructions","StateLabel"};
            foreach(string name in left) Shift(room.Find(name),new Vector3(-2,0,1));
            foreach(string name in right) Shift(room.Find(name),new Vector3(2,0,1));
            foreach(var dressing in session.presentation.ageDressing) dressing.transform.position += new Vector3(-3,0,2.8f);
            for(int i=0;i<5;i++)
            {
                var t=room.Find("FloorGuide_"+i); t.position=new Vector3(0,0.012f,i*1.45f+0.5f);
            }
            session.room.transform.position = new Vector3(0,0.05f,-2.25f);
            var root = new GameObject("FloorMirror").transform; root.SetParent(room); root.position = new Vector3(0,0,8.4f);
            var mirror = room.Find("Enter the mirror");
            var frame = room.Find("MirrorFrame");
            if(PrefabUtility.IsPartOfPrefabInstance(mirror)) PrefabUtility.UnpackPrefabInstance(mirror.gameObject,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            if(PrefabUtility.IsPartOfPrefabInstance(frame)) PrefabUtility.UnpackPrefabInstance(frame.gameObject,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            mirror.SetParent(root); mirror.localPosition=new Vector3(0,2,0); mirror.localScale=new Vector3(2.3f,3.7f,0.12f);
            frame.SetParent(root); frame.localPosition=new Vector3(0,2,0.16f); frame.localScale=new Vector3(2.6f,4,0.2f);
            var material=frame.GetComponent<Renderer>().sharedMaterial;
            Part("Foot_Left",root,new Vector3(-1.05f,0.12f,0.12f),new Vector3(0.32f,0.24f,1.1f),material);
            Part("Foot_Right",root,new Vector3(1.05f,0.12f,0.12f),new Vector3(0.32f,0.24f,1.1f),material);
            Part("BaseRail",root,new Vector3(0,0.16f,-0.08f),new Vector3(2.8f,0.32f,0.3f),material);
            var prop=mirror.GetComponent<LabInteractable>(); prop.homePosition=mirror.position;
            var label=room.Find("MirrorLabel"); label.SetParent(root); label.localPosition=new Vector3(-1.35f,4.4f,-0.12f);
            label.GetComponent<TextMesh>().text="01 / MIRROR  [ E ]"; label.GetComponent<TextMesh>().characterSize=0.026f;
            var title=room.Find("AgeTitle"); title.position=new Vector3(-1.9f,4.9f,9.94f);
            PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject,Root+"/Prefabs/Interactables/PF_FloorMirror.prefab",InteractionMode.AutomatedAction);
            prop.session=session; PrefabUtility.RecordPrefabInstancePropertyModifications(prop);
        }
        private static void Shift(Transform t, Vector3 delta)
        {
            t.position+=delta;
            var prop=t.GetComponent<LabInteractable>();
            if(prop!=null) { prop.homePosition+=delta; if(prop.kind==InteractionKind.Move) prop.placedPosition+=delta; }
        }
        private static void Part(string name,Transform parent,Vector3 p,Vector3 scale,Material material)
        {
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube); g.name=name; g.transform.SetParent(parent,false); g.transform.localPosition=p; g.transform.localScale=scale; g.GetComponent<Renderer>().sharedMaterial=material;
        }
        private static void WidenFloorMirror(Transform root)
        {
            Action<Transform> resize = r =>
            {
                r.Find("Enter the mirror").localScale=new Vector3(4.8f,3.7f,0.12f);
                r.Find("MirrorFrame").localScale=new Vector3(5.1f,4,0.2f);
                r.Find("Foot_Left").localPosition=new Vector3(-2.2f,0.12f,0.12f);
                r.Find("Foot_Right").localPosition=new Vector3(2.2f,0.12f,0.12f);
                r.Find("BaseRail").localScale=new Vector3(5.3f,0.32f,0.3f);
                r.Find("MirrorLabel").localPosition=new Vector3(-2.4f,4.4f,-0.12f);
            };
            string path=Root+"/Prefabs/Interactables/PF_FloorMirror.prefab";
            var content=PrefabUtility.LoadPrefabContents(path);
            try { resize(content.transform); PrefabUtility.SaveAsPrefabAsset(content,path); }
            finally { PrefabUtility.UnloadPrefabContents(content); }
            resize(root);
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
                if(PrefabUtility.IsPartOfPrefabInstance(t)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
        private static void BuildTransition(GameSession session,Transform surface)
        {
            var root=new GameObject("MirrorTransition"); root.transform.SetParent(session.presentation.transform);
            var transition=root.AddComponent<MirrorTransition>();
            var go=new GameObject("Camera_Transition"); go.transform.SetParent(root.transform);
            transition.transitCamera=go.AddComponent<Camera>(); transition.transitCamera.enabled=false;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            go.AddComponent<AudioListener>().enabled=false;
            ConfigureSheet(transition);
            SaveTransition(transition,session,surface);
        }
        private static void UpgradeTransition(GameSession session,Transform surface)
        {
            var transition=session.transition;
            if(PrefabUtility.IsPartOfPrefabInstance(transition))
                PrefabUtility.UnpackPrefabInstance(transition.gameObject,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            var previous=transition.transform.Find("TransitionVeil");
            if(previous!=null) UnityEngine.Object.DestroyImmediate(previous.gameObject);
            ConfigureSheet(transition);
            SaveTransition(transition,session,surface);
        }
        private static void SaveTransition(MirrorTransition transition,GameSession session,Transform surface)
        {
            transition.sheet.texture=session.mirrorCamera.targetTexture;
            PrefabUtility.SaveAsPrefabAssetAndConnect(transition.gameObject,Root+"/Prefabs/Systems/PF_MirrorTransition.prefab",InteractionMode.AutomatedAction);
            transition.session=session; transition.mirrorSurface=surface; session.transition=transition;
            PrefabUtility.RecordPrefabInstancePropertyModifications(transition);
        }
        private static void ConfigureSheet(MirrorTransition transition)
        {
            var overlay=new GameObject("PortalCanvas",typeof(RectTransform)); overlay.transform.SetParent(transition.transform,false);
            var canvas=overlay.AddComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=200;
            var panel=new GameObject("MirrorWorldSheet",typeof(RectTransform)); panel.transform.SetParent(overlay.transform,false);
            var rect=panel.GetComponent<RectTransform>(); rect.anchorMin=Vector2.zero; rect.anchorMax=Vector2.one; rect.offsetMin=rect.offsetMax=Vector2.zero;
            var image=panel.AddComponent<RawImage>(); image.color=Color.white; image.raycastTarget=false;
            transition.sheet=image;
panel.SetActive(false);
        }
    }
}
