using System;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.EditorTools
{
    // Explicit scene-only setup. Does not change shared directional light, pipeline or RenderSettings.
    public static class AdultRoomLighting
    {
        const uint RoomMask = 4u;
        static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        static Light Add(Transform parent, string name, Vector3 position, Vector3 direction,
            Color color, float intensity, float range, float angle, bool shadows, int objectMask)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Adult room light");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction.normalized,
                Mathf.Abs(Vector3.Dot(direction.normalized, Vector3.up)) > .99f ? Vector3.forward : Vector3.up));
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot; light.color = color; light.intensity = intensity;
            light.range = range; light.spotAngle = angle; light.innerSpotAngle = angle * .72f;
            light.cullingMask = objectMask; light.lightmapBakeType = LightmapBakeType.Realtime;
            light.renderMode = LightRenderMode.ForcePixel; light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowBias = .025f; light.shadowNormalBias = .06f; light.shadowNearPlane = .1f;
            var data = go.AddComponent<UniversalAdditionalLightData>();
            data.renderingLayers = RoomMask; data.shadowRenderingLayers = RoomMask;
            data.customShadowLayers = false; data.usePipelineSettings = false;
            return light;
        }

        public static string Apply(Transform artRoot, Transform[] pickupVisuals, Renderer[] originalBookRenderers)
        {
            var scene = SceneManager.GetActiveScene();
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                scene.path == "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity", "Idle formal Level03 required.");
            var room = scene.GetRootGameObjects().Single(g => g.name == "_Room3D").transform;
            var side = scene.GetRootGameObjects().Single(g => g.name == "_MirrorWorld").transform;
            Require(artRoot != null && artRoot.IsChildOf(room) && artRoot.Find("_AdultRoomLighting") == null,
                "Provide the new adult visual root without existing lighting.");
            Require(pickupVisuals.Length == 3 && pickupVisuals.All(t => t != null && t.IsChildOf(room)), "Three original pickup visual roots required.");
            Require(originalBookRenderers.Length == 2 && originalBookRenderers.All(r => r != null && r.GetComponentInParent<BookProjectionSource>() != null),
                "Two original book renderers required.");
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Require(pipeline != null && pipeline.useRenderingLayers && pipeline.supportsAdditionalLightShadows,
                "Existing URP light layers and additional shadows required; pipeline will not be edited.");
            var sideRenderers = side.GetComponentsInChildren<Renderer>(true);
            Require(sideRenderers.All(r => (r.renderingLayerMask & RoomMask) == 0), "Room light layer must not be used by 2D.");
            var receivers = artRoot.GetComponentsInChildren<Renderer>(true)
                .Concat(pickupVisuals.SelectMany(t => t.GetComponentsInChildren<Renderer>(true)))
                .Concat(originalBookRenderers).Distinct().ToArray();
            Require(receivers.All(r => r.transform.IsChildOf(room)), "All receivers must be room visuals.");
            int objectMask = receivers.Aggregate(0, (mask, r) => mask | (1 << r.gameObject.layer));
            var glazing = artRoot.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name == "Window_Glass_Closed.001" &&
                    r.sharedMaterials.Any(m => m != null && m.name == "MOL_Window_Glass")).ToArray();
            Require(glazing.Length == 1, "Expected the single frozen template window glazing.");
            var windowBounds = glazing[0].bounds;
            foreach (var r in glazing.Skip(1)) windowBounds.Encapsulate(r.bounds);
            var existingGlobalLight = scene.GetRootGameObjects().Where(g => g.name == "_Lighting")
                .SelectMany(g => g.GetComponentsInChildren<Light>(true)).ToArray();
            string globalsBefore = JsonConvert.SerializeObject(existingGlobalLight.Select(l => EditorJsonUtility.ToJson(l)).ToArray());
            var previousMasks = receivers.ToDictionary(r => r, r => r.renderingLayerMask);
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Adult office local lighting");
            try
            {
                foreach (var r in receivers)
                {
                    Undo.RecordObject(r, "Adult room rendering layer"); r.renderingLayerMask |= RoomMask;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
                var go = new GameObject("_AdultRoomLighting");
                Undo.RegisterCreatedObjectUndo(go, "Adult room lighting"); go.transform.SetParent(artRoot, false);
                Vector3 inward = new Vector3(-.45f - windowBounds.center.x, 0, 3.73675f - windowBounds.center.z).normalized;
                Vector3 direction = (inward + Vector3.down * .5f).normalized;
                Add(go.transform, "Window_Daylight", windowBounds.center - direction * 20f, direction,
                    new Color(1f, .94f, .82f), 2100f, 48f, 34f, true, objectMask);
                Add(go.transform, "Office_Ceiling_Left", new Vector3(-3.5f, 4.25f, 2.5f), Vector3.down,
                    new Color(1f, .97f, .9f), 10f, 10f, 135f, false, objectMask);
                Add(go.transform, "Office_Ceiling_Right", new Vector3(3.4f, 4.25f, 2.5f), Vector3.down,
                    new Color(1f, .97f, .9f), 8f, 10f, 135f, false, objectMask);
                Add(go.transform, "Office_Ceiling_Back", new Vector3(0f, 4.25f, 6.5f), Vector3.down,
                    new Color(1f, .97f, .9f), 7f, 9f, 130f, false, objectMask);
                Require(globalsBefore == JsonConvert.SerializeObject(existingGlobalLight.Select(l => EditorJsonUtility.ToJson(l)).ToArray()), "Shared light changed.");
                Require(sideRenderers.All(r => (r.renderingLayerMask & RoomMask) == 0), "2D lighting isolation lost.");
                Require(previousMasks.All(p => p.Key.renderingLayerMask == (p.Value | RoomMask)), "Original rendering bits lost.");
                EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(group);
                return JsonConvert.SerializeObject(new { receiverCount = receivers.Length, roomLayer = RoomMask,
                    lightCount = 4, windowCenter = new[] { windowBounds.center.x, windowBounds.center.y, windowBounds.center.z }, sceneSaved = false });
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }
    }
}
