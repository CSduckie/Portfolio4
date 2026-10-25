using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    public static class AdultMouseBlockPrefabBuilder
    {
        public const string AssetPath = "Assets/_MirrorOfLife/Prefabs/Levels/Level03/PF_MouseDraggableBlock.prefab";

        [MenuItem("Mirror Of Life/Adult/Create or Select Mouse Block Prefab")]
        private static void SelectFromMenu() { CreateOrSelect(); }

        public static GameObject CreateOrSelect()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play before creating the prefab.");
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(AssetPath);
            if (existing != null) { Selection.activeObject = existing; return existing; }
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            AssetDatabase.Refresh();
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("PF_MouseDraggableBlock");
                SceneManager.MoveGameObjectToScene(root, preview);
                var area = new GameObject("MovementBounds");
                area.transform.SetParent(root.transform, false); area.layer = 2;
                var bounds = area.AddComponent<BoxCollider>();
                bounds.isTrigger = true; bounds.center = new Vector3(0, 2, 0);
                bounds.size = new Vector3(12, 8, 4);

                var block = new GameObject("Block"); block.transform.SetParent(root.transform, false);
                block.transform.localPosition = new Vector3(0, .56f, 0);
                var solid = block.AddComponent<BoxCollider>(); solid.size = new Vector3(1.4f, 1.1f, 2);
                var body = block.AddComponent<Rigidbody>();
                body.useGravity = false; body.isKinematic = true;
                body.constraints = RigidbodyConstraints.FreezeAll;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var draggable = block.AddComponent<AdultDraggableBlock>();
                draggable.solid = solid; draggable.movementBounds = bounds;
                draggable.snapToSlots = false;
                var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.name = "Visual"; visual.transform.SetParent(block.transform, false);
                visual.transform.localScale = solid.size;
                UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
                var material = AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/_MirrorOfLife/Art/Materials/Level03/M_Level03_BookShadow.mat");
                if (material != null) visual.GetComponent<Renderer>().sharedMaterial = material;
                bool success;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, AssetPath, out success);
                if (!success || prefab == null) throw new InvalidOperationException("Mouse block prefab could not be saved.");
                Selection.activeObject = prefab; EditorGUIUtility.PingObject(prefab);
                return prefab;
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
    }
}
