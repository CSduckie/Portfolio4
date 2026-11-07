using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
namespace MirrorOfLife.Editor
{
    public static class CheckpointPrefabBuilder
    {
        public const string PrefabPath = "Assets/_MirrorOfLife/Prefabs/World/PF_Checkpoint.prefab";
        [MenuItem("Mirror of Life/Create or Update Checkpoint Prefab")]
        private static void CreateFromMenu()
        {
            GameObject asset = CreateOrUpdatePrefab();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }
        public static GameObject CreateOrUpdatePrefab()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before editing the checkpoint prefab.");
            EnsureFolder("Assets/_MirrorOfLife/Prefabs/World");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/_MirrorOfLife/Art/Materials/MirrorWorld/M_2D_Amber_b9ea18e5.mat");
            if (material == null) throw new InvalidOperationException("Checkpoint placeholder requires the existing 2D amber Unlit material.");
            bool existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            Scene preview = default(Scene);
            GameObject root = null;
            try
            {
                if (existing) root = PrefabUtility.LoadPrefabContents(PrefabPath);
                else
                {
                    preview = EditorSceneManager.NewPreviewScene();
                    root = new GameObject("PF_Checkpoint");
                    SceneManager.MoveGameObjectToScene(root, preview);
                }
                BoxCollider box = root.GetComponent<BoxCollider>();
                if (box == null)
                {
                    box = root.AddComponent<BoxCollider>();
                    box.center = new Vector3(0f, .9f, 0f);
                    box.size = new Vector3(1.8f, 2f, 1.4f);
                }
                box.isTrigger = true;
                CheckpointPoint checkpoint = root.GetComponent<CheckpointPoint>();
                if (checkpoint == null) checkpoint = root.AddComponent<CheckpointPoint>();
                checkpoint.session = null;
                Transform respawn = root.transform.Find("RespawnPoint");
                if (respawn == null)
                {
                    respawn = new GameObject("RespawnPoint").transform;
                    SceneManager.MoveGameObjectToScene(respawn.gameObject, root.scene);
                    respawn.SetParent(root.transform, false);
                    respawn.localPosition = new Vector3(0f, .06f, 0f);
                }
                if (checkpoint.respawnPoint == null) checkpoint.respawnPoint = respawn;
                EnsureVisual("BaseStrip", root.transform, new Vector3(0f, .025f, 0f), new Vector3(.5f, .05f, .9f), material);
                EnsureVisual("Pole", root.transform, new Vector3(0f, .65f, .25f), new Vector3(.055f, 1.3f, .055f), material);
                EnsureVisual("Flag", root.transform, new Vector3(.19f, 1.08f, .25f), new Vector3(.34f, .25f, .06f), material);
                checkpoint.indicators = root.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer visual in checkpoint.indicators)
                {
                    visual.shadowCastingMode = ShadowCastingMode.Off;
                    visual.receiveShadows = false;
                }
                checkpoint.HideVisuals();
                GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (asset == null) throw new InvalidOperationException("Failed to save checkpoint prefab.");
                AssetDatabase.SaveAssets();
                return asset;
            }
            finally
            {
                if (existing && root != null) PrefabUtility.UnloadPrefabContents(root);
                else if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
            }
        }
        private static void EnsureVisual(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            if (parent.Find(name) != null) return;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
        }
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
