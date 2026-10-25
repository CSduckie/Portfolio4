// DRAFT ONLY: intended for an Editor assembly or a temporary editor compilation.
// No MenuItem/InitializeOnLoad/runtime hook. Call Apply explicitly after Student art import.
// No asset creation, scene save, TagManager, camera, RenderSettings or pipeline writes.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.EditorDrafts
{
    public static class StudentRoomLighting
    {
        // Rendering-layer INDEX 2, mask 0x4: existing "Light Layer 2".
        // This is not GameObject layer 2 (Ignore Raycast), nor mask 0x2.
        public const uint RoomRenderingMask = 1u << 2;
        const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity";
        const string LightingName = "_StudentRoomLighting";

        static void Require(bool ok, string message)
        { if (!ok) throw new InvalidOperationException(message); }

        static string PathOf(Transform t)
        { return t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name; }

        static float[] V(Vector3 v) { return new[] { v.x,v.y,v.z }; }
        static float[] Q(Quaternion q) { return new[] { q.x,q.y,q.z,q.w }; }
        static float[] C(Color c) { return new[] { c.r,c.g,c.b,c.a }; }

        static string Canonical(string name)
        {
            return name.Length > 4 && name[name.Length-4] == '.' &&
                char.IsDigit(name[name.Length-3]) && char.IsDigit(name[name.Length-2]) && char.IsDigit(name[name.Length-1])
                ? name.Substring(0,name.Length-4) : name;
        }

        static string Snapshot(Scene scene, Transform room, GameObject created, HashSet<int> allowed)
        {
            var rows = new SortedDictionary<int,string>();
            foreach (var sceneRoot in scene.GetRootGameObjects())
            foreach (var t in sceneRoot.GetComponentsInChildren<Transform>(true))
            {
                if (created != null && (t == created.transform || t.IsChildOf(created.transform))) continue;
                if (!allowed.Contains(t.gameObject.GetInstanceID()))
                    rows[t.gameObject.GetInstanceID()] = EditorJsonUtility.ToJson(t.gameObject);
                foreach (var component in t.GetComponents<Component>())
                {
                    if (component == null || allowed.Contains(component.GetInstanceID())) continue;
                    // The existing room gets one new child; its own pose and parent stay fixed.
                    rows[component.GetInstanceID()] = component == room
                        ? JsonConvert.SerializeObject(new { parent = room.parent == null ? 0 : room.parent.GetInstanceID(),
                            position = V(room.localPosition), rotation = Q(room.localRotation), scale = V(room.localScale) })
                        : EditorJsonUtility.ToJson(component);
                }
            }
            return JsonConvert.SerializeObject(rows);
        }

        static string RenderSettingsSnapshot()
        {
            return JsonConvert.SerializeObject(new {
                ambientMode = RenderSettings.ambientMode, ambientIntensity = RenderSettings.ambientIntensity,
                ambientSky = C(RenderSettings.ambientSkyColor), ambientEquator = C(RenderSettings.ambientEquatorColor),
                ambientGround = C(RenderSettings.ambientGroundColor), ambientLight = C(RenderSettings.ambientLight),
                skybox = RenderSettings.skybox == null ? 0 : RenderSettings.skybox.GetInstanceID(),
                sun = RenderSettings.sun == null ? 0 : RenderSettings.sun.GetInstanceID(),
                fog = RenderSettings.fog, fogMode = RenderSettings.fogMode, fogColor = C(RenderSettings.fogColor),
                fogDensity = RenderSettings.fogDensity, fogStart = RenderSettings.fogStartDistance,
                fogEnd = RenderSettings.fogEndDistance, reflectionIntensity = RenderSettings.reflectionIntensity,
                reflectionMode = RenderSettings.defaultReflectionMode, reflectionBounces = RenderSettings.reflectionBounces
            });
        }

        static bool CouldAffectAny(Light light, Renderer[] renderers)
        {
            var additional = light.GetComponent<UniversalAdditionalLightData>();
            uint illuminationMask = additional == null ? (uint)light.renderingLayerMask : (uint)additional.renderingLayers;
            foreach (var r in renderers)
            {
                if ((light.cullingMask & (1 << r.gameObject.layer)) == 0 ||
                    (illuminationMask & r.renderingLayerMask) == 0) continue;
                // A sphere is conservative for Spot; outside its range means definitely unaffected.
                if (light.type == LightType.Point || light.type == LightType.Spot)
                {
                    if (r.bounds.SqrDistance(light.transform.position) > light.range * light.range) continue;
                }
                return true;
            }
            return false;
        }

        static Light AddLight(Transform parent, string name, LightType type, Vector3 position,
            Vector3 direction, Color color, float intensity, float range, int objectLayerMask,
            float outerAngle, float innerAngle, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent,false);
            go.transform.SetPositionAndRotation(position,Quaternion.LookRotation(direction.normalized,
                Mathf.Abs(Vector3.Dot(direction.normalized,Vector3.up)) > .99f ? Vector3.forward : Vector3.up));
            var light = go.AddComponent<Light>();
            light.type = type; light.color = color; light.intensity = intensity; light.range = range;
            light.lightmapBakeType = LightmapBakeType.Realtime; light.renderMode = LightRenderMode.ForcePixel;
            light.useColorTemperature = false; light.bounceIntensity = 1;
            light.cullingMask = objectLayerMask; light.spotAngle = outerAngle; light.innerSpotAngle = innerAngle;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (shadows)
            {
                light.shadowCustomResolution = 2048; light.shadowStrength = .94f;
                light.shadowBias = .03f; light.shadowNormalBias = .08f; light.shadowNearPlane = .5f;
            }
            var data = go.AddComponent<UniversalAdditionalLightData>();
            data.usePipelineSettings = false; data.customShadowLayers = false;
            data.renderingLayers = RoomRenderingMask;
            data.shadowRenderingLayers = RoomRenderingMask;
            if (shadows)
            {
                var serialized = new SerializedObject(data);
                serialized.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = -1;
                serialized.ApplyModifiedPropertiesWithoutUndo(); // custom 2048; Unity 6000 property is read-only
                data.softShadowQuality = SoftShadowQuality.High;
            }
            return light;
        }

        /// <summary>
        /// Apply only to the new Student art and the seven existing-pickup VISUAL subroots.
        /// studentArtRoot is the imported _StudentRoom visual container, not _Room3D.
        /// Pass the actual existing runtime mirror's Surface renderer explicitly; it stays untouched.
        /// Returns JSON evidence. Leaves the scene dirty for the caller's review/save.
        /// </summary>
        public static string Apply(Transform studentArtRoot, Transform[] pickupVisualRoots, Renderer runtimeMirrorSurface)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling,"Run in idle Edit Mode.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.path == ScenePath,"Only the formal Level02 scene is supported.");
            var roomObject = scene.GetRootGameObjects().SingleOrDefault(o => o.name == "_Room3D");
            var sideObject = scene.GetRootGameObjects().SingleOrDefault(o => o.name == "_MirrorWorld");
            Require(roomObject != null && sideObject != null,"Missing formal room or mirror world.");
            var room = roomObject.transform;
            Require(room.position.sqrMagnitude < 1e-8f && Quaternion.Angle(room.rotation,Quaternion.identity) < .001f &&
                Vector3.Distance(room.lossyScale,Vector3.one) < .0001f,"Expected the calibrated room world frame.");
            Require(studentArtRoot != null && studentArtRoot != room && studentArtRoot.IsChildOf(room) &&
                studentArtRoot.gameObject.activeInHierarchy,"Pass the active imported Student art root beneath _Room3D.");
            Require(pickupVisualRoots != null && pickupVisualRoots.Length == 7 && pickupVisualRoots.Distinct().Count() == 7,
                "Pass all seven independent pickup visual roots.");
            Require(pickupVisualRoots.All(t => t != null && t.IsChildOf(room) && t.gameObject.scene == scene),"A pickup visual lies outside this room.");
            Require(runtimeMirrorSurface != null && runtimeMirrorSurface.gameObject.scene == scene,"Pass the existing runtime mirror Surface renderer.");
            Require(room.Find(LightingName) == null,"Student lighting already exists; review/tune it instead of duplicating it.");
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Require(pipeline != null && pipeline.useRenderingLayers && pipeline.supportsAdditionalLightShadows,
                "The active existing URP configuration must already support light layers and additional-light shadows.");
            Require(pipeline.additionalLightsRenderingMode == LightRenderingMode.PerPixel,"Per-pixel additional lighting is required; pipeline is never modified here.");
            var sideRenderers = sideObject.GetComponentsInChildren<Renderer>(true);
            Require(sideRenderers.Length > 0 && sideRenderers.All(r => (r.renderingLayerMask & RoomRenderingMask) == 0),
                "Rendering-layer index 2 is already used by 2D; choose a truly unused bit before continuing.");
            var receivers = new HashSet<Renderer>(studentArtRoot.GetComponentsInChildren<Renderer>(true));
            foreach (var visual in pickupVisualRoots)
            {
                var meshes = visual.GetComponentsInChildren<Renderer>(true);
                Require(meshes.Length > 0,"Empty pickup visual: "+visual.name);
                foreach (var r in meshes) receivers.Add(r);
            }
            receivers.Remove(runtimeMirrorSurface);
            Require(receivers.Count > 0 && receivers.All(r => !r.transform.IsChildOf(sideObject.transform)),"Invalid receiver set.");
            var glass = receivers.Where(r => Canonical(r.name) == "Window_Glass_Closed").ToArray();
            Require(glass.Length <= 1,"Unexpected duplicate west-window glass renderers.");
            // Export deliberately omits the glass. Derive the aperture from the actual wall meshes;
            // this also remains correct if the imported model changes the window position.
            var lowerWindowWall = receivers.SingleOrDefault(r => Canonical(r.name) == "Wall_West_BelowWindow");
            var upperWindowWall = receivers.SingleOrDefault(r => Canonical(r.name) == "Wall_West_AboveWindow");
            Require(lowerWindowWall != null && upperWindowWall != null,"Expected the west-window wall opening.");
            var lowerBounds = lowerWindowWall.bounds;
            var upperBounds = upperWindowWall.bounds;
            Require(upperBounds.min.y > lowerBounds.max.y &&
                Mathf.Abs(lowerBounds.center.x-upperBounds.center.x) < .01f &&
                Mathf.Abs(lowerBounds.center.z-upperBounds.center.z) < .01f,"Invalid west-window wall opening bounds.");
            var windowCenter = new Vector3((lowerBounds.center.x+upperBounds.center.x)*.5f,
                (lowerBounds.max.y+upperBounds.min.y)*.5f,(lowerBounds.center.z+upperBounds.center.z)*.5f);
            var roof = receivers.Where(r => Canonical(r.name).StartsWith("Room_Roof",StringComparison.Ordinal)).ToArray();
            Require(roof.Length > 0,"The imported room roof must exist before lighting.");
            int objectLayerMask = 0;
            foreach (var r in receivers) objectLayerMask |= 1 << r.gameObject.layer;

            // Preserve the shared _Lighting/Key_Directional: it also lights the 2D world.
            // Only bounded, room-parented lights proven unable to reach any 2D renderer may be disabled.
            var oldRoomLights = room.GetComponentsInChildren<Light>(true).Where(l => l.enabled && l.gameObject.activeInHierarchy).ToArray();
            foreach (var light in oldRoomLights)
                Require((light.type == LightType.Point || light.type == LightType.Spot) && !CouldAffectAny(light,sideRenderers),
                    "Legacy room light may affect 2D and needs explicit review: "+PathOf(light.transform));
            var allowed = new HashSet<int>(receivers.Select(r => r.GetInstanceID()));
            foreach (var r in roof) allowed.Add(r.gameObject.GetInstanceID());
            foreach (var light in oldRoomLights) allowed.Add(light.GetInstanceID());
            string protectedBefore = Snapshot(scene,room,null,allowed);
            string settingsBefore = RenderSettingsSnapshot();
            string pipelineBefore = EditorJsonUtility.ToJson(pipeline);
            var materialSnapshots = receivers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct()
                .ToDictionary(m => m, m => EditorJsonUtility.ToJson(m));
            var previousMasks = receivers.ToDictionary(r => r, r => r.renderingLayerMask);
            var roofBefore = roof.Select(r => new { path=PathOf(r.transform),active=r.gameObject.activeSelf,enabled=r.enabled,shadows=r.shadowCastingMode }).ToArray();
            var glassBefore = glass.Select(r => new { path=PathOf(r.transform),shadows=r.shadowCastingMode }).ToArray();
            var oldLightBefore = oldRoomLights.Select(l => new { path=PathOf(l.transform),enabled=l.enabled,type=l.type,intensity=l.intensity,range=l.range }).ToArray();
            GameObject created = null;
            Undo.IncrementCurrentGroup();int undo = Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Light the Student 3D room only");
            try
            {
                foreach (var r in receivers)
                {
                    Undo.RecordObject(r,"Add Student room rendering layer");
                    r.renderingLayerMask |= RoomRenderingMask; // all existing bits, including Default, remain
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
                foreach (var r in roof)
                {
                    Undo.RecordObject(r.gameObject,"Show Student room roof");r.gameObject.SetActive(true);
                    r.enabled=true;r.shadowCastingMode=ShadowCastingMode.On;
                    Require(r.gameObject.activeInHierarchy,"A disabled roof ancestor must be reviewed by the importer.");
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r.gameObject);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
                // A transparent sheet must not become an opaque sun blocker; shared material is untouched.
                foreach (var r in glass) { r.shadowCastingMode=ShadowCastingMode.Off;PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
                foreach (var light in oldRoomLights)
                {
                    Undo.RecordObject(light,"Disable redundant bounded room-only light");light.enabled=false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(light);
                }
                created = new GameObject(LightingName);
                SceneManager.MoveGameObjectToScene(created,scene);
                Undo.RegisterCreatedObjectUndo(created,"Create Student room lighting");
                Undo.SetTransformParent(created.transform,room,"Create Student room lighting");
                created.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);created.transform.localScale=Vector3.one;
                var sunDirection = new Vector3(1,-.42f,-.5f);
                var sunPosition = windowCenter - sunDirection*26.25f;
                var lights = new[] {
                    AddLight(created.transform,"Sunlight_ThroughWestWindow",LightType.Spot,sunPosition,sunDirection,
                        new Color(1,.93f,.78f),4189.5f,63,objectLayerMask,22,20,true),
                    AddLight(created.transform,"SkyBounce_WindowSide",LightType.Point,new Vector3(-2.31f,3.55f,3.36f),Vector3.forward,
                        new Color(.88f,.93f,1),2.4f,9.5f,objectLayerMask,30,20,false),
                    AddLight(created.transform,"WarmBounce_DoorSide",LightType.Point,new Vector3(1.575f,3.5f,-3.36f),Vector3.forward,
                        new Color(1,.95f,.85f),2.8f,9.5f,objectLayerMask,30,20,false),
                    AddLight(created.transform,"Ceiling_SoftDownlight",LightType.Spot,new Vector3(0,4.59f,0),Vector3.down,
                        new Color(1,.96f,.88f),1.8f,9.975f,objectLayerMask,145,100,false)
                };
                Require(lights.All(l => l.cullingMask == objectLayerMask && (uint)l.GetComponent<UniversalAdditionalLightData>().renderingLayers == RoomRenderingMask),"Lighting isolation mask mismatch.");
                Require(lights.All(l => !CouldAffectAny(l,sideRenderers)),"A new light can affect the 2D world.");
                Require(previousMasks.All(p => p.Key.renderingLayerMask == (p.Value | RoomRenderingMask)),"Receiver masks lost an original bit.");
                Require(protectedBefore == Snapshot(scene,room,created,allowed),"A protected scene component changed: includes all cameras/CM, 2D, gameplay, mirror and global directional light.");
                Require(settingsBefore == RenderSettingsSnapshot() && pipelineBefore == EditorJsonUtility.ToJson(pipeline),"RenderSettings or pipeline changed.");
                Require(materialSnapshots.All(p => p.Value == EditorJsonUtility.ToJson(p.Key)),"A shared material changed.");
                EditorSceneManager.MarkSceneDirty(scene);Undo.CollapseUndoOperations(undo);
                return JsonConvert.SerializeObject(new {
                    success=true,scene=scene.path,sceneSaved=false,root=PathOf(created.transform),
                    renderingLayerIndex=2,renderingLayerMask=RoomRenderingMask,objectCullingMask=objectLayerMask,
                    receiverCount=receivers.Count,pickupVisualRootCount=pickupVisualRoots.Length,
                    windowCenter=V(windowCenter),windowCenterSource="Wall_West_BelowWindow / Wall_West_AboveWindow renderer bounds",
                    receiverMasks=previousMasks.Select(p => new {path=PathOf(p.Key.transform),before=p.Value,after=p.Key.renderingLayerMask}),
                    roofBefore=roofBefore,roofVisible=roof.All(r => r.enabled && r.gameObject.activeInHierarchy),
                    glassShadowBefore=glassBefore,legacyRoomLightsBefore=oldLightBefore,legacyRoomLightsDisabled=oldRoomLights.Length,
                    lights=lights.Select(l => new {name=l.name,type=l.type,position=V(l.transform.position),direction=V(l.transform.forward),
                        color=C(l.color),intensity=l.intensity,range=l.range,outer=l.spotAngle,inner=l.innerSpotAngle,shadows=l.shadows}),
                    mirrorWorldReceivesNewLights=false,allProtectedSceneComponentsUnchanged=true,
                    cameraAndCinemachineUnchanged=true,sharedDirectionalUnchanged=true,globalSettingsUnchanged=true,
                    sharedMaterialsUnchanged=true,postProcessVolumeAdded=false,
                    reference="PF_ChildhoodDaylight sun settings; bounded soft fills authored for the Student room"
                },Formatting.Indented);
            }
            catch { Undo.RevertAllDownToGroup(undo);throw; }
        }
    }
}
