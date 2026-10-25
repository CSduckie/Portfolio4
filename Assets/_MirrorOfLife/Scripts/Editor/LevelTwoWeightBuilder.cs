using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    public static partial class LevelTwoBuilder
    {
        // Targeted upgrade: preserves terrain, camera setup and authored mechanism links.
        [MenuItem("Mirror of Life/Upgrade Level 02 Inventory Weights")]
        public static void UpgradeInventoryWeights()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before upgrading.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scenes before upgrading.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            session = Components<GameSession>(scene).Single();
            CreateMaterials();
            var room = scene.GetRootGameObjects().Single(o => o.name == "_Room3D").transform;
            BuildWeights(room);
            foreach (var balance in Components<BalancePlatform>(scene))
            {
                balance.includePlayer = true;
                balance.playerMass = 1;
                EditorUtility.SetDirty(balance);
            }
            foreach (var component in Components<Component>(scene))
                if (component != null && PrefabUtility.IsPartOfPrefabInstance(component))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Level02.");
            Debug.Log("Level02 upgraded: inventory weights and player-aware balances.");
        }

        static partial void BuildWeights(Transform room)
        {
            EnsureFolder(PrefabFolder);
            var supplies = room.Find("StudentSupplies");
            if (supplies == null) supplies = Point("StudentSupplies", room, Vector3.zero);
            var controller = session.GetComponent<WeightInventoryController>();
            if (controller == null) controller = session.gameObject.AddComponent<WeightInventoryController>();
            controller.session = session;
            controller.itemIds = new[] { "student_weight_1", "student_weight_2", "student_weight_3" };
            session.weights = controller;

            string portablePath = PrefabFolder + "/PF_PortableWeight.prefab";
            var portableAsset = AssetDatabase.LoadAssetAtPath<PortableWeight>(portablePath);
            if (portableAsset == null)
            {
                var root = new GameObject("PortableWeight");
                var collider = root.AddComponent<BoxCollider>();
                collider.size = new Vector3(.96f, .52f, 1.12f);
                var body = root.AddComponent<Rigidbody>();
                body.isKinematic = true; body.useGravity = false;
                var metadata = root.AddComponent<StudentWeight>(); metadata.mass = 2; metadata.body = body;
                var portable = root.AddComponent<PortableWeight>();
                portable.solid = collider; portable.weight = metadata;
                portable.displayName = "Recover weight"; portable.interactionRadius = 2;
                Cube("WeightBody", root.transform, Vector3.zero, collider.size, pink, false);
                var saved = PrefabUtility.SaveAsPrefabAsset(root, portablePath);
                UnityEngine.Object.DestroyImmediate(root);
                portableAsset = saved.GetComponent<PortableWeight>();
            }
            controller.weightPrefab = portableAsset;

            for (int i = 0; i < controller.itemIds.Length; i++)
            {
                string objectName = "WeightPickup_" + (i + 1);
                var old = supplies.Find(objectName);
                if (old == null) old = supplies.Find("ProjectionWeight_" + (i + 1));
                bool legacy = old != null && old.name.StartsWith("ProjectionWeight_");
                GameObject go = old != null ? old.gameObject :
                    Cube(objectName, supplies, new Vector3(4.7f + i * .62f, 1.41f, 2.55f),
                        new Vector3(.52f, .22f, .3f), pink);
                if (PrefabUtility.IsPartOfPrefabInstance(go))
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = objectName;
                if (legacy) go.transform.position = new Vector3(go.transform.position.x, 1.41f, 2.55f);
                var carry = go.GetComponent<CarryableBlock>();
                if (carry != null) UnityEngine.Object.DestroyImmediate(carry);
                var weight = go.GetComponent<StudentWeight>();
                if (weight != null) UnityEngine.Object.DestroyImmediate(weight);
                var body = go.GetComponent<Rigidbody>();
                if (body != null) UnityEngine.Object.DestroyImmediate(body);
                var prop = go.GetComponent<LabInteractable>();
                if (prop == null) prop = go.AddComponent<LabInteractable>();
                prop.session = session; prop.ageMask = 2; prop.kind = InteractionKind.Acquire;
                prop.itemId = controller.itemIds[i]; prop.displayName = "Pick up weight " + (i + 1);
                prop.stageLinks = Array.Empty<WorldLink>(); prop.visual = go.GetComponentInChildren<Renderer>();
                if (i == 0) PrefabUtility.SaveAsPrefabAsset(go, PrefabFolder + "/PF_StudentWeight.prefab");
            }
            if (session.projection != null)
            {
                session.projection.blocks = Array.Empty<CarryableBlock>();
                session.projection.source = null;
            }
            var interactor = session.checkpoints.interactor;
            if (interactor != null)
            {
                interactor.gridPlacement = null;
                foreach (var grid in interactor.GetComponents<MirrorGridPlacement>())
                    UnityEngine.Object.DestroyImmediate(grid);
            }
        }
    }
}
