using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Incremental migration for the authored 6.72 x 3.70 m mirror. Keeps the existing
    // animated furniture, gameplay references, materials, and 2D hierarchy intact.
    public static class ChildhoodRoomRefinementSync
    {
        const string Art = "Assets/_MirrorOfLife/Art/ChildhoodRoom";
        const string Output = "Documentation/Verification/ChildhoodRefinement_20261022";
        const string Label = "Synchronize expanded childhood room";
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        static void Dirty(Object obj) { EditorUtility.SetDirty(obj); if (PrefabUtility.IsPartOfPrefabInstance(obj)) PrefabUtility.RecordPrefabInstancePropertyModifications(obj); }
        static string Snapshot(Transform root) { return string.Join("\n", root.GetComponentsInChildren<Transform>(true).SelectMany(t => t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetInstanceID() + ":" + EditorJsonUtility.ToJson(c))).OrderBy(v => v)); }
        static Transform Find(Transform root, string name) { return root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name); }
        static void Move(Transform t, Vector3 delta) { Undo.RecordObject(t, Label); t.position += delta; Dirty(t); }
        public static string Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Stop Play Mode first.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.path == ChildhoodRoomModelIntegration.ScenePath, "Expected Level1TestScene.");
            var session = Object.FindFirstObjectByType<GameSession>();
            var room = GameObject.Find("_Room3D").transform;
            var art = room.Find("_ChildhoodRoom_Model");
            var world = GameObject.Find("_MirrorWorld").transform;
            var mirror = session.projection.mirrorSurface;
            Require(Mathf.Abs(mirror.lossyScale.x - 3.36f) < .001f, "Migration already applied or mirror baseline changed.");
            string worldBefore = Snapshot(world);
            var originalFurniture = art.GetComponentsInChildren<AnimatedRoomFurniture>(true);
            Require(originalFurniture.Length == 14, "Unexpected original furniture count.");
            var bindingsBefore = originalFurniture.Select(f => f.GetInstanceID() + ":" + EditorJsonUtility.ToJson(f)).ToArray();
            var layout = JsonUtility.FromJson<ChildhoodRoomModelIntegration.Layout>(File.ReadAllText(Art + "/UnityFullRoom/Room_Layout.json"));
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/UnityFullRoom/Models/ChildhoodRoom_Static.fbx");
            Require(model != null && layout.objects.Length > 0, "Missing updated static model.");
            Directory.CreateDirectory(Output);
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName(Label);
            try
            {
                var previous = art.Find("StaticRoom");
                Require(previous != null, "Existing static room missing.");
                Undo.DestroyObjectImmediate(previous.gameObject);
                var fresh = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
                Undo.RegisterCreatedObjectUndo(fresh, Label); fresh.name = "StaticRoom";
                Undo.SetTransformParent(fresh.transform, art, Label);
                fresh.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); fresh.transform.localScale = Vector3.one;
                foreach (var row in layout.objects)
                {
                    var t = Find(fresh.transform, row.exportName);
                    if (!row.defaultVisible || row.sourceName == "Mirror_Surface" || row.sourceName == "Presentation_Ground")
                    { Undo.RecordObject(t.gameObject, Label); t.gameObject.SetActive(false); Dirty(t.gameObject); }
                }
                foreach (var spec in layout.groups.Where(g => g.instantiateAsRoomRoot))
                {
                    var t = art.Find(spec.id); Require(t != null, "Missing existing furniture " + spec.id);
                    Undo.RecordObject(t, Label); t.SetPositionAndRotation(spec.positionUnity, spec.rotationUnity); t.localScale = spec.scaleUnity; Dirty(t);
                }
                var flags = BindingFlags.Static | BindingFlags.NonPublic;
                int colliderCount = (int)typeof(ChildhoodRoomModelIntegration).GetMethod("AddStaticColliders", flags).Invoke(null, new object[] { art, fresh.transform, layout });
                foreach (var block in session.projection.blocks)
                {
                    Move(block.transform, new Vector3(0, 0, 1.7f));
                    var prop = block.GetComponent<LabInteractable>(); Undo.RecordObject(prop, Label); prop.homePosition = block.transform.position; Dirty(prop);
                }
                var wand = room.GetComponentsInChildren<LabInteractable>(true).Single(p => p.itemId == "bubble_wand");
                Move(wand.transform, new Vector3(0, 0, 1.7f)); Undo.RecordObject(wand, Label); wand.homePosition = wand.transform.position; Dirty(wand);
                Undo.RecordObject(mirror, Label); mirror.position = new Vector3(4.4295f, 2.23f, -.45f); mirror.localScale = new Vector3(6.72f, 3.70f, .02f); Dirty(mirror);
                var mirrorProp = mirror.GetComponent<LabInteractable>(); Undo.RecordObject(mirrorProp, Label); mirrorProp.homePosition = mirror.position; Dirty(mirrorProp);
                Undo.RecordObject(session.presentation, Label); session.presentation.projectionWorldScale /= 2f; Dirty(session.presentation);
                Undo.RecordObject(session.projection, Label); session.projection.blockGeometryScale = 2f; Dirty(session.projection);
                Undo.RecordObject(session.transition, Label); session.transition.groundAlignedView = true; Dirty(session.transition);
                Move(session.room.transform, new Vector3(0, 0, -1.7f));
                var rig = session.presentation.cameraRig;
                Undo.RecordObject(rig.roomVirtualCamera.transform, Label); Undo.RecordObject(session.roomCamera.transform, Label);
                rig.roomVirtualCamera.ForceCameraPosition(session.room.view.position, session.room.view.rotation);
                rig.roomVirtualCamera.CancelDamping(true); session.roomCamera.transform.SetPositionAndRotation(session.room.view.position, session.room.view.rotation);
                Dirty(rig.roomVirtualCamera.transform); Dirty(session.roomCamera.transform);
                foreach (var light in room.Find("_DaylightLighting").GetComponentsInChildren<Light>(true))
                {
                    Vector3 offset = Vector3.zero;
                    switch (light.name)
                    {
                        case "Sunlight_ThroughWestWindow": case "WarmBounce_WindowSide": offset.z = 1.7f; break;
                        case "WarmBounce_DoorSide": case "Fill_AwardsAndCertificates": case "Fill_ViolinCase": offset.z = -1.7f; break;
                        case "Fill_StudyDesk": offset = new Vector3(-.22f, 0, 1.7f); break;
                        case "CeilingTube_Downlight": offset.y = 1.3f; break;
                    }
                    Move(light.transform, offset);
                }
                Physics.SyncTransforms();
                Require(worldBefore == Snapshot(world), "2D world changed unexpectedly.");
                Require(bindingsBefore.SequenceEqual(originalFurniture.Select(f => f.GetInstanceID() + ":" + EditorJsonUtility.ToJson(f))), "Existing animation bindings changed.");
                var missing = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
                Require(missing == 0, "Missing scripts found.");
                EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(group);
                var report = new JObject { ["success"] = true, ["mirrorSize"] = "6.72 x 3.70 m", ["roomSize"] = "9.35 x 11.65 x 4.50 m", ["mirrorWorldPreserved"] = true, ["originalAnimationsPreserved"] = 14, ["structuralColliders"] = colliderCount, ["missingScripts"] = missing, ["standingEyeY"] = session.room.view.position.y, ["projectionWorldScale"] = session.presentation.projectionWorldScale, ["blockGeometryScale"] = session.projection.blockGeometryScale };
                File.WriteAllText(Output + "/Sync_Report.json", report.ToString());
                return report.ToString();
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }
    }
}
