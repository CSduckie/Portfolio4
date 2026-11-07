#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
namespace MirrorOfLife.Editor
{
    public static class AdultOfficeHingedDoorBuilder
    {
        const string Art = "Assets/_MirrorOfLife/Art/AdultOfficeSynty2D";
        const string Meshes = Art + "/HingedDoors/Meshes";
        const string Prefabs = "Assets/_MirrorOfLife/Prefabs/Levels/Level03/OfficeSynty/HingedDoors";
        const string Output = "Documentation/Verification/AdultOfficeHingedDoors_20261027/Build";
        static string PathOf(Transform t) { return t.parent ? PathOf(t.parent) + "/" + t.name : t.name; }
        static void Changed(Object value)
        {
            EditorUtility.SetDirty(value);
            if (PrefabUtility.IsPartOfPrefabInstance(value)) PrefabUtility.RecordPrefabInstancePropertyModifications(value);
        }
        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/'); Folder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
        static Bounds Turned(Bounds value, Quaternion turn)
        {
            var result = new Bounds(turn * value.center, Vector3.zero);
            for (int i = 0; i < 8; i++) result.Encapsulate(turn * new Vector3((i & 1) == 0 ? value.min.x : value.max.x,
                (i & 2) == 0 ? value.min.y : value.max.y, (i & 4) == 0 ? value.min.z : value.max.z));
            return result;
        }
        static Mesh Fit(Mesh source, Bounds box, Quaternion turn, Matrix4x4 worldToLocal, string name)
        {
            var b = Turned(source.bounds, turn);
            var matrix = worldToLocal * Matrix4x4.Translate(box.center) * Matrix4x4.Scale(new Vector3(
                box.size.x / b.size.x, box.size.y / b.size.y, box.size.z / b.size.z)) * Matrix4x4.Translate(-b.center) * Matrix4x4.Rotate(turn);
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            var pieces = new List<CombineInstance>();
            for (int i = 0; i < source.subMeshCount; i++) pieces.Add(new CombineInstance { mesh = source, subMeshIndex = i, transform = matrix });
            mesh.CombineMeshes(pieces.ToArray(), false, true); mesh.RecalculateBounds();
            string path = Meshes + "/" + name + ".asset";
            if (AssetDatabase.LoadMainAssetAtPath(path)) throw new Exception("Generated mesh already exists: " + path);
            AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
        public static string Install()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity" || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new Exception("Require clean formal Level03 in Edit Mode");
            var world = GameObject.Find("_MirrorWorld").transform;
            var architecture = world.Find("_AdultOfficeDoorFrames_Level03");
            var doors = world.Find("Level03_Adult").GetComponentsInChildren<LockedDoor>(true).OrderBy(x => x.name).ToArray();
            if (!architecture || doors.Length != 5 || doors.Any(x => x.hingeMotion != null || x.GetComponent<LockedDoorHinge>() != null))
                throw new Exception("Expected original five doors and unmodified architecture");
            var source = AssetDatabase.LoadAssetAtPath<Mesh>(Art + "/Meshes/SM_Bld_Door_02.asset");
            var pillar = AssetDatabase.LoadAssetAtPath<Mesh>(Art + "/Meshes/SM_Bld_Pillar_Interior_01.asset");
            if (!source || !pillar || !source.isReadable || !pillar.isReadable) throw new Exception("Door sources must be readable");
            foreach (var d in doors)
            {
                if (!(d.solidCollider is BoxCollider) || !d.GetComponent<MeshFilter>() || !d.GetComponent<MeshRenderer>()) throw new Exception("Unexpected door components");
                var group = architecture.Find(d.name + "_Architecture");
                foreach (string kind in new[] { "Left", "Right", "Top" })
                    if (!group || !group.Find("OfficeFrame" + kind + "_" + d.name)) throw new Exception("Missing original frame " + d.name);
            }
            if (AssetDatabase.IsValidFolder(Meshes) || AssetDatabase.LoadMainAssetAtPath(Prefabs + "/PF_OfficeHingedDoor_Visual.prefab"))
                throw new Exception("Hinged door revision already exists");
            Folder(Meshes); Folder(Prefabs); Directory.CreateDirectory(Output);
            Mesh leafMesh = Fit(source, new Bounds(new Vector3(.425f, .925f, 0), new Vector3(.85f, 1.85f, .20f)),
                Quaternion.Euler(0, 180, 0), Matrix4x4.identity, "OfficeHingedLeaf");
            string visualPrefab = Prefabs + "/PF_OfficeHingedDoor_Visual.prefab";
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("OfficeDoorPivot"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
                var leaf = new GameObject("OfficeDoorLeaf"); leaf.transform.SetParent(root.transform, false);
                leaf.AddComponent<MeshFilter>().sharedMesh = leafMesh;
                var r = leaf.AddComponent<MeshRenderer>(); r.sharedMaterials = doors[0].GetComponent<Renderer>().sharedMaterials;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                PrefabUtility.SaveAsPrefabAsset(root, visualPrefab);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            int undo = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Level03 hinged office doors");
            var changes = new List<object>();
            try
            {
                foreach (var d in doors)
                {
                    float floor = d.name == "Door_D" ? 3.7f : d.name == "Door_E" ? 4.9f : 0;
                    float x = d.solidCollider.bounds.center.x;
                    var group = architecture.Find(d.name + "_Architecture");
                    var oldFilter = d.GetComponent<MeshFilter>(); var oldRenderer = d.GetComponent<MeshRenderer>();
                    var beforeDoor = EditorJsonUtility.ToJson(d); var beforeBox = EditorJsonUtility.ToJson(d.solidCollider);
                    var beforeGameObject = EditorJsonUtility.ToJson(d.gameObject); var beforeGroup = EditorJsonUtility.ToJson(group);
                    var beforeFilter = EditorJsonUtility.ToJson(oldFilter); var beforeRenderer = EditorJsonUtility.ToJson(oldRenderer);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(visualPrefab), scene);
                    Undo.RegisterCreatedObjectUndo(instance, "Create hinge visual");
                    instance.transform.SetParent(group, false); instance.transform.SetPositionAndRotation(new Vector3(x, floor, 40.425f), Quaternion.Euler(0, 90, 0));
                    instance.transform.localScale = Vector3.one;
                    if ((instance.transform.lossyScale - Vector3.one).sqrMagnitude > .000001f) throw new Exception("Hinge requires uniform world scale");
                    var filter = instance.GetComponentInChildren<MeshFilter>(); var leafRenderer = filter.GetComponent<Renderer>();
                    var hinge = Undo.AddComponent<LockedDoorHinge>(d.gameObject);
                    hinge.door = d; hinge.pivot = instance.transform; hinge.leaf = filter;
                    hinge.openDegrees = -90; hinge.openDuration = .55f; hinge.closeDuration = .55f; hinge.safetyPadding = .02f;
                    Undo.RecordObjects(new Object[] { d, oldFilter, oldRenderer }, "Bind hinge visual");
                    oldFilter.sharedMesh = null; oldRenderer.enabled = false;
                    d.hingeMotion = hinge; d.closedVisuals = new[] { leafRenderer };
                    Changed(hinge); Changed(d); Changed(oldFilter); Changed(oldRenderer); Changed(instance.transform);
                    var frames = new List<object>();
                    foreach (string kind in new[] { "Left", "Right", "Top" })
                    {
                        var frame = group.Find("OfficeFrame" + kind + "_" + d.name).GetComponent<MeshFilter>();
                        string originalMesh = AssetDatabase.GetAssetPath(frame.sharedMesh);
                        string beforeFrame = EditorJsonUtility.ToJson(frame);
                        Bounds box = kind == "Top" ? new Bounds(new Vector3(x, floor + 1.885f, 40), new Vector3(.28f, .07f, .99f)) :
                            new Bounds(new Vector3(x, floor + .925f, 40 + (kind == "Left" ? -.46f : .46f)), new Vector3(.28f, 1.85f, .07f));
                        Undo.RecordObject(frame, "Turn office frame across path");
                        frame.sharedMesh = Fit(pillar, box, Quaternion.Euler(0, 90, 0), frame.transform.worldToLocalMatrix,
                            "OfficeHingedFrame_" + kind + "_" + d.name); Changed(frame);
                        frames.Add(new { path = PathOf(frame.transform), beforeFrame, afterFrame = EditorJsonUtility.ToJson(frame),
                            oldMesh = originalMesh, newMesh = AssetDatabase.GetAssetPath(frame.sharedMesh) });
                    }
                    if (EditorJsonUtility.ToJson(d.solidCollider) != beforeBox) throw new Exception("Original closed collider changed");
                    changes.Add(new { path = PathOf(d.transform), floor, x, beforeDoor, afterDoor = EditorJsonUtility.ToJson(d), beforeBox,
                        beforeGameObject, afterGameObject = EditorJsonUtility.ToJson(d.gameObject), groupPath = PathOf(group),
                        beforeGroup, afterGroup = EditorJsonUtility.ToJson(group),
                        beforeFilter, afterFilter = EditorJsonUtility.ToJson(oldFilter), beforeRenderer, afterRenderer = EditorJsonUtility.ToJson(oldRenderer),
                        hinge = EditorJsonUtility.ToJson(hinge), pivotPath = PathOf(instance.transform), leafPath = PathOf(filter.transform), frames,
                        direction = "Upright YZ closed plane; hinge at z=40.425; opens towards +X away from pressure plates" });
                }
                string architecturePrefab = Prefabs + "/PF_OfficeDoorArchitecture_Hinged_Visual.prefab";
                PrefabUtility.SaveAsPrefabAsset(architecture.gameObject, architecturePrefab);
                EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(undo);
                File.WriteAllText(Output + "/HingedDoorInstall.json", JsonConvert.SerializeObject(new { scene = scene.path,
                    leafMesh = AssetDatabase.GetAssetPath(leafMesh), visualPrefab, architecturePrefab, doors = changes }, Formatting.Indented));
                return "Five upright transverse doors installed with hinge motion; scene unsaved for visual review.";
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
        }
    }
}
#endif
