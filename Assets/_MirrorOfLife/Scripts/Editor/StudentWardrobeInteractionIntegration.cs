using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor
{
    // Explicit one-time Level02 migration. No auto hooks, scene switching or scene save.
    public static class StudentWardrobeInteractionIntegration
    {
        const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity";
        const string PrefabPath = "Assets/_MirrorOfLife/Prefabs/Rooms/Student/PF_StudentRoom_Static.prefab";
        const string CabinetPath = "Model/AssetRoot/Child_Wardrobe_Root.001";
        const string Source = "Assets/_MirrorOfLife/Art/ChildhoodRoom/UnityIndependent/Generated";
        const string Output = "Assets/_MirrorOfLife/Art/StudentRoom/AnimatedWardrobe";
        const string Backup = "Documentation/Verification/StudentWardrobeChinese_20261023/InstallerBackup";
        static readonly string[] Sides = { "L", "R" }, Takes = { "Open", "Close", "ClosedPose", "OpenPose" };
        static readonly string[] RotationProperties = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };

        public static string Integrate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating, "Use idle Edit Mode.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.path == ScenePath && scene.isLoaded && !scene.isDirty, "Save and review formal Level02 first.");
            var room = scene.GetRootGameObjects().Single(g => g.name == "_Room3D").transform;
            var instance = room.Find("_StudentRoom_Model/StaticRoom");
            Require(instance != null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance.gameObject) == PrefabPath, "Preserve the existing static prefab instance.");
            var session = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameSession>(true)).Single();
            ValidateDoors(instance.Find(CabinetPath));
            var oldScene = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)).Where(c => c != null).ToDictionary(c => c, EditorJsonUtility.ToJson);
            var sources = new Dictionary<string, AnimationClip>();
            var sourceControllers = new Dictionary<string, AnimatorController>();
            foreach (string side in Sides)
            {
                foreach (string take in Takes)
                {
                    string id = "Child_Wardrobe_Door_" + side + "_" + take;
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Source + "/Animations/" + id + ".anim");
                    Require(clip != null && !clip.legacy && RotationBindings(clip).Length == 4, "Missing four quaternion curves: " + id);
                    Require(RotationBindings(clip).All(b => b.path == "Motion" && b.type == typeof(Transform)), "Unexpected source rotation binding: " + id);
                    Require(AnimationUtility.GetAnimationEvents(clip).Length == 0, "Do not copy animation events.");
                    sources.Add(side + "_" + take, clip);
                    Require(!File.Exists(ClipPath(side, take)), "Generated clip already exists; review before repeating migration.");
                }
                float sign = side == "L" ? -1f : 1f;
                var opened = new Quaternion(0, 0, sign * .7489557f, .662620f).normalized;
                Require(Quaternion.Angle(RotationAt(sources[side + "_Open"], 0), Quaternion.identity) < .1f && Quaternion.Angle(RotationAt(sources[side + "_Open"], sources[side + "_Open"].length), opened) < .1f && Quaternion.Angle(RotationAt(sources[side + "_Close"], 0), opened) < .1f && Quaternion.Angle(RotationAt(sources[side + "_Close"], sources[side + "_Close"].length), Quaternion.identity) < .1f, "Original 97-degree open/close endpoints differ.");
                Require(Quaternion.Angle(RotationAt(sources[side + "_ClosedPose"], 0), Quaternion.identity) < .1f && Quaternion.Angle(RotationAt(sources[side + "_OpenPose"], 0), opened) < .1f, "Original door hold pose differs.");
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Source + "/Controllers/Child_Wardrobe_Door_" + side + ".controller");
                Require(controller != null && controller.layers.Length == 1 && controller.parameters.Length == 1 && controller.parameters[0].name == "IsOpen" && controller.parameters[0].type == AnimatorControllerParameterType.Bool && !controller.parameters[0].defaultBool, "Unexpected source controller.");
                var machine = controller.layers[0].stateMachine;
                Require(machine.stateMachines.Length == 0 && machine.anyStateTransitions.Length == 0 && machine.states.Length == 4 && machine.defaultState != null && machine.defaultState.name == "Closed" && new HashSet<string>(machine.states.Select(s => s.state.name)).SetEquals(new[] { "Closed", "Opening", "OpenIdle", "Closing" }) && machine.states.All(s => Takes.Any(t => s.state.motion == sources[side + "_" + t])), "Expected original four-state wardrobe graph.");
                Require(!File.Exists(ControllerPath(side)), "Generated controller already exists; review before repeating migration.");
                sourceControllers.Add(side, controller);
            }
            var protectedFiles = sources.Values.Select(AssetDatabase.GetAssetPath).Concat(sourceControllers.Values.Select(AssetDatabase.GetAssetPath)).SelectMany(p => new[] { p, p + ".meta" }).ToDictionary(p => p, Hash);
            Require(!Directory.Exists(Backup), "Installer backup already exists; review prior attempt before retry.");
            Directory.CreateDirectory(Backup); File.Copy(PrefabPath, Backup + "/PF_StudentRoom_Static.prefab"); File.Copy(PrefabPath + ".meta", Backup + "/PF_StudentRoom_Static.prefab.meta"); File.Copy(ScenePath, Backup + "/Level02.unity");
            Folder(Output + "/Animations"); Folder(Output + "/Controllers");
            var controllers = new Dictionary<string, AnimatorController>();
            foreach (string side in Sides)
            {
                var replacements = new Dictionary<AnimationClip, AnimationClip>();
                foreach (string take in Takes)
                {
                    var original = sources[side + "_" + take];
                    var clip = new AnimationClip { name = "Student_Wardrobe_Door_" + side + "_" + take, frameRate = original.frameRate, legacy = false, wrapMode = original.wrapMode };
                    foreach (var binding in RotationBindings(original)) { var target = binding; target.path = ""; AnimationUtility.SetEditorCurve(clip, target, AnimationUtility.GetEditorCurve(original, binding)); }
                    AnimationUtility.SetAnimationClipSettings(clip, AnimationUtility.GetAnimationClipSettings(original));
                    Require(AnimationUtility.GetCurveBindings(clip).Length == 4 && AnimationUtility.GetCurveBindings(clip).All(b => b.path == "" && RotationProperties.Contains(b.propertyName)) && AnimationUtility.GetObjectReferenceCurveBindings(clip).Length == 0, "Only root quaternion curves may be generated.");
                    Require(Mathf.Abs(clip.length - original.length) < .0001f, "Animation duration changed.");
                    AssetDatabase.CreateAsset(clip, ClipPath(side, take)); replacements.Add(original, clip);
                }
                Require(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(sourceControllers[side]), ControllerPath(side)), "Controller copy failed.");
                var copy = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath(side));
                Require(copy != null, "Copied controller missing."); copy.name = "Student_Wardrobe_Door_" + side;
                foreach (var state in copy.layers[0].stateMachine.states) { state.state.motion = replacements[(AnimationClip)state.state.motion]; EditorUtility.SetDirty(state.state); }
                EditorUtility.SetDirty(copy); AssetDatabase.SaveAssetIfDirty(copy); controllers.Add(side, copy);
                Require(copy.animationClips.Length == 4 && copy.animationClips.All(c => replacements.Values.Contains(c)), "Controller still references a Level01 clip.");
            }
            var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var cabinet = prefab.transform.Find(CabinetPath); var doors = ValidateDoors(cabinet);
                var originalComponents = prefab.GetComponentsInChildren<Component>(true).Where(c => c != null).ToDictionary(c => c, EditorJsonUtility.ToJson);
                var pair = new AnimatedRoomFurniture[2];
                for (int i = 0; i < doors.Length; i++)
                {
                    var go = doors[i].gameObject; var animator = go.AddComponent<Animator>();
                    animator.runtimeAnimatorController = controllers[Sides[i]]; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    var prop = go.AddComponent<LabInteractable>(); prop.kind = InteractionKind.Open; prop.ageMask = 2; prop.displayName = "衣柜"; prop.description = "按 E 打开或关闭衣柜。"; prop.stageLinks = new WorldLink[0];
                    prop.visual = go.GetComponentsInChildren<Renderer>(true).FirstOrDefault(); prop.homePosition = doors[i].position; prop.session = null;
                    var furniture = go.AddComponent<AnimatedRoomFurniture>(); pair[i] = furniture; furniture.animator = animator; furniture.openParameter = "IsOpen"; furniture.displayName = "衣柜"; furniture.interactionAgeMask = 2;
                    furniture.doorRole = i == 0 ? ChildhoodCabinetDoor.WardrobeLeft : ChildhoodCabinetDoor.WardrobeRight; furniture.cabinetRoot = cabinet;
                    EditorUtility.SetDirty(animator); EditorUtility.SetDirty(prop); EditorUtility.SetDirty(furniture);
                }
                pair[0].pairedDoor = pair[1]; pair[1].pairedDoor = pair[0];
                foreach (var furniture in pair) { EditorUtility.SetDirty(furniture); PrefabUtility.RecordPrefabInstancePropertyModifications(furniture); }
                Require(originalComponents.All(p => p.Key != null && p.Value == EditorJsonUtility.ToJson(p.Key)), "An existing transform, mesh, material, collider or other component changed.");
                Require(PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath) != null, "Saving the two door component additions failed.");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            var sceneCabinet = instance.Find(CabinetPath);
            var installed = Sides.Select(s => sceneCabinet.Find("Child_Wardrobe_Door_" + s + ".001").GetComponent<AnimatedRoomFurniture>()).ToArray();
            Require(installed.All(f => f != null) && installed[0].pairedDoor == installed[1] && installed[1].pairedDoor == installed[0] && installed.All(f => f.cabinetRoot == sceneCabinet), "Paired door references did not propagate to the original instance.");
            foreach (var furniture in installed)
            {
                var prop = furniture.GetComponent<LabInteractable>(); Undo.RecordObject(prop, "Bind student wardrobe doors"); prop.session = session; prop.homePosition = prop.transform.position;
                EditorUtility.SetDirty(prop); PrefabUtility.RecordPrefabInstancePropertyModifications(prop);
                Require(furniture.IsConfigured && furniture.interactionAgeMask == 2 && prop.ageMask == 2, "Student wardrobe E binding is incomplete.");
            }
            Require(oldScene.All(p => p.Key != null && p.Value == EditorJsonUtility.ToJson(p.Key)), "An existing scene component changed; review installer backup.");
            Require(protectedFiles.All(p => Hash(p.Key) == p.Value), "Level01 source clip/controller changed.");
            EditorSceneManager.MarkSceneDirty(scene);
            return "{\"success\":true,\"sceneSaved\":false,\"doors\":2,\"clips\":8,\"controllers\":2,\"newColliders\":0,\"existingSceneComponentsPreserved\":true}";
        }

        static Transform[] ValidateDoors(Transform cabinet)
        {
            Require(cabinet != null, "Missing exact existing wardrobe root.");
            var doors = Sides.Select(s => cabinet.Find("Child_Wardrobe_Door_" + s + ".001")).ToArray();
            for (int i = 0; i < doors.Length; i++)
            {
                var door = doors[i]; Require(door != null && door.parent == cabinet, "Missing direct wardrobe door.");
                Require(Vector3.Distance(door.localPosition, new Vector3(i == 0 ? -.537f : .537f, -.321f, -1.37f)) < .001f && Quaternion.Angle(door.localRotation, Quaternion.identity) < .001f && Vector3.Distance(door.localScale, Vector3.one) < .0001f, "Original hinge pose differs.");
                Require(door.GetComponentsInChildren<Animator>(true).Length == 0 && door.GetComponentsInChildren<LabInteractable>(true).Length == 0 && door.GetComponentsInChildren<AnimatedRoomFurniture>(true).Length == 0, "Door already has interaction/animation; do not overwrite it.");
                Require(door.GetComponentsInChildren<Collider>(true).Length == 2 && door.GetComponentsInChildren<MeshCollider>(true).Length == 2 && door.GetComponentsInChildren<MeshCollider>(true).All(c => c.enabled && !c.isTrigger && c.sharedMesh != null), "Keep the two original mesh colliders per door.");
            }
            return doors;
        }
        static EditorCurveBinding[] RotationBindings(AnimationClip clip) { return AnimationUtility.GetCurveBindings(clip).Where(b => RotationProperties.Contains(b.propertyName)).ToArray(); }
        static Quaternion RotationAt(AnimationClip clip, float time) { var v = RotationProperties.Select(p => AnimationUtility.GetEditorCurve(clip, RotationBindings(clip).Single(b => b.propertyName == p)).Evaluate(time)).ToArray(); return new Quaternion(v[0], v[1], v[2], v[3]).normalized; }
        static string ClipPath(string side, string take) { return Output + "/Animations/Student_Wardrobe_Door_" + side + "_" + take + ".anim"; }
        static string ControllerPath(string side) { return Output + "/Controllers/Student_Wardrobe_Door_" + side + ".controller"; }
        static string Hash(string path) { using (var sha = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""); }
        static void Folder(string path) { if (AssetDatabase.IsValidFolder(path)) return; string parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path)); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
