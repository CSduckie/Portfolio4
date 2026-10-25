using System;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace MirrorOfLife.Editor
{
    public static class CameraRigUpgradeBuilder
    {
        public const string PrefabPath=FoundationBuilder.Root+"/Prefabs/Systems/PF_CinemachineRig.prefab";
        [MenuItem("Mirror of Life/Upgrade Active Scene Cameras to Cinemachine")]
        public static void UpgradeActiveSceneMenu() { UpgradeActiveScene(true); }
        public static CinemachineRig UpgradeActiveScene(bool saveScene=true)
        {
            var scene=SceneManager.GetActiveScene();
            GameSession session=null;
            foreach(var root in scene.GetRootGameObjects())
            {
                session=root.GetComponentInChildren<GameSession>(true);
                if(session!=null) break;
            }
            if(session==null) throw new InvalidOperationException("The active scene needs a GameSession.");
            return Upgrade(session,saveScene);
        }
        public static CinemachineRig Upgrade(GameSession session,bool saveScene=true)
        {
            if(Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before upgrading scene cameras.");
            if(session==null || session.presentation==null || session.roomCamera==null ||
                session.sideCamera==null || session.transition==null) throw new InvalidOperationException("Scene camera references are incomplete.");
            var prefab=CreateOrUpdatePrefab();
            var rig=session.presentation.cameraRig;
            if(rig==null)
                foreach(var root in session.gameObject.scene.GetRootGameObjects())
                {
                    rig=root.GetComponentInChildren<CinemachineRig>(true);
                    if(rig!=null) break;
                }
            bool created=rig==null;
            if(created)
                rig=((GameObject)PrefabUtility.InstantiatePrefab(prefab,session.presentation.transform)).GetComponent<CinemachineRig>();
            rig.gameObject.SetActive(true);
            if(created)
            {
                rig.roomVirtualCamera.Lens=Lens(session.roomCamera,false);
                rig.sideVirtualCamera.Lens=Lens(session.sideCamera,true);
                rig.transitionVirtualCamera.Lens=Lens(session.transition.transitCamera,false);
                var follow=rig.sideVirtualCamera.GetComponent<CinemachineFollow>();
                var settings=follow.TrackerSettings;
                if(session.presentation.cameraFollowSharpness>0f)
                    settings.PositionDamping=Vector3.one/session.presentation.cameraFollowSharpness;
                follow.TrackerSettings=settings;
                rig.sideFollowTarget.position=session.sideCamera.transform.position-follow.FollowOffset;
            }
            rig.Bind(session);
            rig.SyncRoomView(true);
            rig.UpdateSideView(rig.sideFollowTarget.position,rig.sideVirtualCamera.Lens.OrthographicSize,false);
            foreach(var component in new Component[]{rig,session.presentation,session.room,rig.roomBrain,rig.sideBrain,
                rig.transitionBrain,rig.roomVirtualCamera,rig.sideVirtualCamera,rig.transitionVirtualCamera})
            {
                EditorUtility.SetDirty(component);
                if(PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
            AssetDatabase.SaveAssets();
            if(saveScene) EditorSceneManager.SaveScene(session.gameObject.scene);
            Debug.Log("Cinemachine controls room, side and mirror-transition cameras through independent channels.");
            return rig;
        }
        public static GameObject CreateOrUpdatePrefab()
        {
            EnsureFolder(FoundationBuilder.Root+"/Prefabs/Systems");
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            GameObject content=null;Scene preview=default;
            try
            {
                if(existing!=null) content=PrefabUtility.LoadPrefabContents(PrefabPath);
                else
                {
                    preview=EditorSceneManager.NewPreviewScene();
                    content=new GameObject("PF_CinemachineRig");content.SetActive(false);
                    SceneManager.MoveGameObjectToScene(content,preview);
                }
                var rig=content.GetComponent<CinemachineRig>();
                if(rig==null) rig=content.AddComponent<CinemachineRig>();
                rig.roomVirtualCamera=MakeCamera(content.transform,"CM_Room",OutputChannels.Channel01,false,Vector3.zero,Vector3.zero,true);
                rig.sideVirtualCamera=MakeCamera(content.transform,"CM_Side",OutputChannels.Channel02,true,Vector3.back*20f,new Vector3(.35f,.25f,0f),false);
                rig.transitionVirtualCamera=MakeCamera(content.transform,"CM_MirrorTransition",OutputChannels.Channel03,false,Vector3.zero,Vector3.zero,false,false);
                var target=content.transform.Find("SideFollowTarget");
                if(target==null)
                {
                    target=new GameObject("SideFollowTarget").transform;target.SetParent(content.transform,false);
                    target.localPosition=new Vector3(6,3.2f,40);
                }
                rig.sideFollowTarget=target;rig.sideVirtualCamera.Follow=target;
                // Only internal references belong to the reusable prefab; Bind resolves scene outputs and the eye anchor.
                rig.session=null;rig.roomBrain=null;rig.sideBrain=null;rig.transitionBrain=null;rig.roomViewTarget=null;
                content.SetActive(true);
                return PrefabUtility.SaveAsPrefabAsset(content,PrefabPath);
            }
            finally
            {
                if(existing!=null && content!=null) PrefabUtility.UnloadPrefabContents(content);
                else if(preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
            }
        }
        private static CinemachineCamera MakeCamera(Transform parent,string name,OutputChannels channel,bool orthographic,
            Vector3 offset,Vector3 damping,bool aim,bool body=true)
        {
            var t=parent.Find(name);bool created=t==null;
            if(created) { t=new GameObject(name).transform;t.SetParent(parent,false); }
            var camera=t.GetComponent<CinemachineCamera>();
            if(camera==null) camera=t.gameObject.AddComponent<CinemachineCamera>();
            camera.OutputChannel=channel;
            camera.StandbyUpdate=CinemachineVirtualCameraBase.StandbyUpdateMode.Always;
            if(created)
            {
                var lens=LensSettings.Default;
                lens.FieldOfView=65f;lens.OrthographicSize=5.6f;
                lens.NearClipPlane=orthographic ? .1f : .05f;lens.FarClipPlane=orthographic ? 35f : 32f;
                lens.ModeOverride=orthographic ? LensSettings.OverrideModes.Orthographic : LensSettings.OverrideModes.Perspective;
                camera.Lens=lens;
            }
            if(body && camera.GetComponent<CinemachineFollow>()==null)
            {
                var follow=camera.gameObject.AddComponent<CinemachineFollow>();
                var settings=TrackerSettings.Default;settings.BindingMode=BindingMode.WorldSpace;
                settings.PositionDamping=damping;settings.RotationDamping=Vector3.zero;settings.QuaternionDamping=0;
                follow.TrackerSettings=settings;follow.FollowOffset=offset;
            }
            if(aim && camera.GetComponent<CinemachineRotateWithFollowTarget>()==null)
                camera.gameObject.AddComponent<CinemachineRotateWithFollowTarget>().Damping=0;
            return camera;
        }
        private static LensSettings Lens(Camera source,bool orthographic)
        {
            var lens=LensSettings.FromCamera(source);
            lens.ModeOverride=orthographic ? LensSettings.OverrideModes.Orthographic : LensSettings.OverrideModes.Perspective;
            return lens;
        }
        private static void EnsureFolder(string folder)
        {
            if(AssetDatabase.IsValidFolder(folder)) return;
            int slash=folder.LastIndexOf('/');
            string parent=folder.Substring(0,slash);EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent,folder.Substring(slash+1));
        }
    }
}
