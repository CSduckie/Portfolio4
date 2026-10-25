using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // A targeted migration. It never rebuilds levels or modifies the shared PF_Jay.
    public static class AgeCharacterPrefabBuilder
    {
        const string PlayerRoot = "Assets/_MirrorOfLife/Prefabs/Player/";
        const string SceneRoot = "Assets/_MirrorOfLife/Scenes/Prototype/";
        const string SourceRoot = "Assets/Synty/PolygonTown/Prefabs/Characters/";
        static readonly string[] Scenes = { "Level1TestScene", "Level02", "Level03" };
        static readonly string[] Models = { "Son", "SchoolBoy", "Father" };
        static readonly string[] Ages = { "Child", "Student", "Adult" };

        sealed class Reference
        {
            public Object owner, value;
            public string path;
        }

        [MenuItem("Tools/Mirror Of Life/Character/Create Three Age Prefabs and Apply")]
        public static void BuildAndApply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play before replacing characters.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save the open scene before this character migration.");
            string originalScene = SceneManager.GetActiveScene().path;
            for (int i = 0; i < Scenes.Length; i++)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRoot + "PF_Jay_" + Ages[i] + ".prefab") != null)
                    throw new InvalidOperationException("An age actor prefab already exists; edit it instead of rebuilding: " + Ages[i]);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourceRoot + "SM_Chr_" + Models[i] + "_01.prefab");
                if (source == null) throw new InvalidOperationException("Missing source model: " + Models[i]);
                var animator = source.GetComponentInChildren<Animator>(true);
                if (animator == null || animator.avatar == null || !animator.avatar.isHuman || !animator.avatar.isValid)
                    throw new InvalidOperationException("Invalid target Humanoid Avatar: " + Models[i]);
            }
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(SideCharacterVisualBuilder.ControllerPath);
            if (controller == null) throw new InvalidOperationException("Missing calibrated humanoid controller.");
            string backup = "Documentation/Verification/AgeCharacterPrefabs_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            Directory.CreateDirectory(backup);
            foreach (var scene in Scenes) File.Copy(SceneRoot + scene + ".unity", backup + "/" + scene + "_Before.unity");

            foreach (var model in Models) EnsureVisual(model, controller);
            var log = new List<string>();
            for (int i = 0; i < Scenes.Length; i++)
            {
                var scene = EditorSceneManager.OpenScene(SceneRoot + Scenes[i] + ".unity", OpenSceneMode.Single);
                var motor = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SideMotor>(true)).Single();
                var session = motor.session;
                var interactor = motor.GetComponent<SideInteractor>();
                var cc = motor.GetComponent<CharacterController>();
                Vector3 position = motor.transform.position, scale = motor.transform.localScale;
                Quaternion rotation = motor.transform.rotation;
                string colliderBefore = EditorJsonUtility.ToJson(cc);
                var originalRefs = CaptureReferences(scene, motor.transform);

                // Keep the same gameplay root and component objects so every scene reference survives.
                if (PrefabUtility.IsPartOfPrefabInstance(motor.gameObject))
                    PrefabUtility.UnpackPrefabInstance(motor.gameObject, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                ApplyVisual(motor, Models[i]);
                var actorRefs = CaptureActorSceneReferences(motor);
                bool success;
                string path = PlayerRoot + "PF_Jay_" + Ages[i] + ".prefab";
                var saved = PrefabUtility.SaveAsPrefabAssetAndConnect(motor.gameObject, path, InteractionMode.AutomatedAction, out success);
                if (!success || saved == null) throw new InvalidOperationException("Could not save " + path);
                // Scene dependencies belong to instance overrides, never to prefab assets.
                foreach (var reference in actorRefs)
                {
                    var serialized = new SerializedObject(reference.owner);
                    var property = serialized.FindProperty(reference.path);
                    if (property == null) throw new InvalidOperationException("Lost binding " + reference.path);
                    property.objectReferenceValue = reference.value;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(reference.owner);
                }
                foreach (var reference in originalRefs)
                {
                    var property = new SerializedObject(reference.owner).FindProperty(reference.path);
                    if (property == null || property.objectReferenceValue != reference.value)
                        throw new InvalidOperationException("Scene reference changed: " + reference.owner.name + "." + reference.path);
                }
                if (session.side != motor || session.sideInteractor != interactor || motor.session != session ||
                    position != motor.transform.position || scale != motor.transform.localScale || rotation != motor.transform.rotation ||
                    colliderBefore != EditorJsonUtility.ToJson(cc))
                    throw new InvalidOperationException("Gameplay actor changed during visual migration: " + Scenes[i]);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed: " + Scenes[i]);
                log.Add(Scenes[i] + " -> " + path + " / PF_" + Models[i] + "Visual.prefab; preserved scene references=" + originalRefs.Count + "; actor scene bindings=" + actorRefs.Count);
            }
            File.WriteAllLines(backup + "/migration.txt", log);
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(originalScene)) EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
            Selection.activeGameObject = Object.FindFirstObjectByType<SideMotor>().gameObject;
            Debug.Log("Age character migration saved. Evidence: " + backup + "\n" + string.Join("\n", log));
        }

        static List<Reference> CaptureReferences(Scene scene, Transform actor)
        {
            var result = new List<Reference>();
            foreach (var owner in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)))
            {
                if (owner == null || owner.transform.IsChildOf(actor)) continue;
                var iterator = new SerializedObject(owner).GetIterator();
                while (iterator.Next(true))
                    if (iterator.propertyType == SerializedPropertyType.ObjectReference && iterator.objectReferenceValue != null)
                        result.Add(new Reference { owner = owner, path = iterator.propertyPath, value = iterator.objectReferenceValue });
            }
            return result;
        }

        static List<Reference> CaptureActorSceneReferences(SideMotor motor)
        {
            var result = new List<Reference>();
            foreach (var owner in motor.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (owner == null) continue;
                var iterator = new SerializedObject(owner).GetIterator();
                while (iterator.Next(true))
                {
                    if (iterator.propertyType != SerializedPropertyType.ObjectReference) continue;
                    Object value = iterator.objectReferenceValue;
                    var component = value as Component;
                    var go = value as GameObject;
                    Transform target = component != null ? component.transform : go != null ? go.transform : null;
                    if (target != null && target.gameObject.scene == motor.gameObject.scene && !target.IsChildOf(motor.transform))
                        result.Add(new Reference { owner = owner, path = iterator.propertyPath, value = value });
                }
            }
            return result;
        }

        static void EnsureVisual(string modelName, RuntimeAnimatorController controller)
        {
            string path = PlayerRoot + "PF_" + modelName + "Visual.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("PF_" + modelName + "Visual");
                SceneManager.MoveGameObjectToScene(root, preview);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourceRoot + "SM_Chr_" + modelName + "_01.prefab");
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
                model.name = modelName;
                var animator = model.GetComponentInChildren<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var mesh = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.enabled && r.gameObject.activeInHierarchy);
                animator.transform.localPosition = Vector3.up * -mesh.sharedMesh.bounds.min.y;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                { renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; }
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                    if (PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                bool success;
                PrefabUtility.SaveAsPrefabAsset(root, path, out success);
                if (!success) throw new InvalidOperationException("Could not create " + path);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        static void ApplyVisual(SideMotor motor, string modelName)
        {
            var driver = motor.GetComponent<SideCharacterVisual>();
            if (driver == null) throw new InvalidOperationException("Actor has no visual driver.");
            if (driver.facingRoot != null) Object.DestroyImmediate(driver.facingRoot.gameObject);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRoot + "PF_" + modelName + "Visual.prefab");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, motor.transform);
            visual.name = modelName + "Visual";
            var root = visual.transform;
            var animator = root.GetComponentInChildren<Animator>();
            var skin = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.enabled && r.gameObject.activeInHierarchy);
            var cc = motor.GetComponent<CharacterController>();
            Vector3 parentScale = motor.transform.lossyScale;
            float modelScale = cc.height * Mathf.Abs(parentScale.y) / skin.sharedMesh.bounds.size.y;
            root.localPosition = new Vector3(cc.center.x, cc.center.y - cc.height * .5f, cc.center.z);
            root.localRotation = Quaternion.Euler(0, 90, 0);
            root.localScale = new Vector3(modelScale / Mathf.Abs(parentScale.x), modelScale / Mathf.Abs(parentScale.y), modelScale / Mathf.Abs(parentScale.z));
            animator.transform.localPosition = Vector3.up * -skin.sharedMesh.bounds.min.y;
            animator.applyRootMotion = false;
            driver.motor = motor; driver.animator = animator; driver.facingRoot = root;
            PrefabUtility.RecordPrefabInstancePropertyModifications(root);
            PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator.transform);
            EditorUtility.SetDirty(driver);
        }
    }
}
