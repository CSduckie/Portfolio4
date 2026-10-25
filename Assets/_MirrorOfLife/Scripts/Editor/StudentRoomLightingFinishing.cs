// DRAFT ONLY. Explicit Editor call after StudentRoomLighting.Apply; does not rerun it.
// Creates one Student-owned material and one scene card, edits only the window bounce Light/Transform.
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
    public static class StudentRoomLightingFinishing
    {
        const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity";
        const string Folder = "Assets/_MirrorOfLife/Art/StudentRoom/Lighting";
        const string MaterialPath = Folder+"/STUDENT_WindowSky_Unlit.mat";
        const string CardName = "Student_WindowSkyCard";
        static void Require(bool ok,string message) { if (!ok) throw new InvalidOperationException(message); }
        static float[] V(Vector3 v) { return new[] {v.x,v.y,v.z}; }
        static float[] Q(Quaternion q) { return new[] {q.x,q.y,q.z,q.w}; }
        static float[] C(Color c) { return new[] {c.r,c.g,c.b,c.a}; }
        static string PathOf(Transform t) { return t.parent == null ? t.name : PathOf(t.parent)+"/"+t.name; }
        static string Canonical(string n)
        {
            return n.Length>4 && n[n.Length-4]=='.' && char.IsDigit(n[n.Length-3]) &&
                char.IsDigit(n[n.Length-2]) && char.IsDigit(n[n.Length-1]) ? n.Substring(0,n.Length-4) : n;
        }
        static string Snapshot(Scene scene,Transform lighting,HashSet<int> allowed,GameObject card)
        {
            var values = new SortedDictionary<int,string>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (card!=null && (t==card.transform || t.IsChildOf(card.transform))) continue;
                values[t.gameObject.GetInstanceID()]=EditorJsonUtility.ToJson(t.gameObject);
                foreach (var c in t.GetComponents<Component>())
                {
                    if (c==null || allowed.Contains(c.GetInstanceID())) continue;
                    values[c.GetInstanceID()]=c==lighting
                        ? JsonConvert.SerializeObject(new {parent=lighting.parent.GetInstanceID(),p=V(lighting.localPosition),
                            q=Q(lighting.localRotation),s=V(lighting.localScale)})
                        : EditorJsonUtility.ToJson(c);
                }
            }
            return JsonConvert.SerializeObject(values);
        }
        static string SettingsSnapshot()
        {
            return JsonConvert.SerializeObject(new {
                mode=RenderSettings.ambientMode,ambientIntensity=RenderSettings.ambientIntensity,
                sky=C(RenderSettings.ambientSkyColor),equator=C(RenderSettings.ambientEquatorColor),
                ground=C(RenderSettings.ambientGroundColor),ambient=C(RenderSettings.ambientLight),
                skybox=RenderSettings.skybox==null?0:RenderSettings.skybox.GetInstanceID(),
                sun=RenderSettings.sun==null?0:RenderSettings.sun.GetInstanceID(),
                fog=RenderSettings.fog,fogMode=RenderSettings.fogMode,fogColor=C(RenderSettings.fogColor),
                density=RenderSettings.fogDensity,start=RenderSettings.fogStartDistance,end=RenderSettings.fogEndDistance,
                reflectionIntensity=RenderSettings.reflectionIntensity,reflectionMode=RenderSettings.defaultReflectionMode,
                reflectionBounces=RenderSettings.reflectionBounces
            });
        }

        public static string ApplyFinishing()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling,"Run in idle Edit Mode.");
            var scene=SceneManager.GetActiveScene();
            Require(scene.path==ScenePath,"Only formal Level02 is supported.");
            var room=scene.GetRootGameObjects().Single(o=>o.name=="_Room3D").transform;
            var side=scene.GetRootGameObjects().Single(o=>o.name=="_MirrorWorld").transform;
            var lighting=room.Find("_StudentRoomLighting");
            Require(lighting!=null && lighting.gameObject.activeInHierarchy,"Apply the base Student lighting first.");
            Require(lighting.Find(CardName)==null,"Finishing already exists; review its settings instead of duplicating it.");
            var skyTransform=lighting.Find("SkyBounce_WindowSide");
            Require(skyTransform!=null,"Missing SkyBounce_WindowSide.");
            var sky=skyTransform.GetComponent<Light>();
            Require(sky!=null && sky.type==LightType.Point && sky.enabled,"Expected the original active window-side Point light.");
            var extra=sky.GetComponent<UniversalAdditionalLightData>();
            Require(extra!=null && (uint)extra.renderingLayers==4u && sky.shadows==LightShadows.None,
                "Expected the isolated, non-shadowing window fill.");

            var renderers=room.GetComponentsInChildren<Renderer>(true);
            var lower=renderers.Single(r=>Canonical(r.name)=="Wall_West_BelowWindow").bounds;
            var upper=renderers.Single(r=>Canonical(r.name)=="Wall_West_AboveWindow").bounds;
            Require(upper.min.y>lower.max.y,"Invalid window aperture.");
            var windowCenter=new Vector3((lower.center.x+upper.center.x)*.5f,
                (lower.max.y+upper.min.y)*.5f,(lower.center.z+upper.center.z)*.5f);
            // Very close to the exterior face to cover steep indoor views without changing any camera.
            var cardPosition=new Vector3(Mathf.Min(lower.min.x,upper.min.x)-.08f,windowCenter.y,windowCenter.z);
            var cardSize=new Vector3(.002f,18,24); // YZ plane, 18 m high and 24 m wide
            var plannedBounds=new Bounds(cardPosition,cardSize);
            Require(side.GetComponentsInChildren<Renderer>(true).All(r=>!r.bounds.Intersects(plannedBounds)),
                "Sky card would intersect 2D content.");
            var sideCameras=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Camera>(true))
                .Where(c=>c.name=="Camera_Side" || c.name=="Camera_MirrorFeed").ToArray();
            Require(sideCameras.Length==2 && sideCameras.All(c=>!GeometryUtility.TestPlanesAABB(
                GeometryUtility.CalculateFrustumPlanes(c),plannedBounds)),"Sky card would enter an existing 2D camera frustum.");
            Require(AssetDatabase.LoadAssetAtPath<Material>(MaterialPath)==null &&
                string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(MaterialPath)),"Dedicated material already exists; inspect it first.");
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            Require(shader!=null && shader.isSupported,"Existing URP Unlit shader is unavailable.");
            Require(AssetDatabase.IsValidFolder("Assets/_MirrorOfLife/Art/StudentRoom"),"Missing Student-only art folder.");

            var allowed=new HashSet<int> {sky.GetInstanceID(),sky.transform.GetInstanceID()};
            string protectedBefore=Snapshot(scene,lighting,allowed,null);
            string settingsBefore=SettingsSnapshot();
            var pipeline=GraphicsSettings.currentRenderPipeline;
            string pipelineBefore=EditorJsonUtility.ToJson(pipeline);
            var oldMaterials=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Renderer>(true))
                .SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Distinct().ToDictionary(m=>m,m=>EditorJsonUtility.ToJson(m));
            var skyBefore=new {type=sky.type,position=V(sky.transform.position),direction=V(sky.transform.forward),
                color=C(sky.color),intensity=sky.intensity,range=sky.range,outer=sky.spotAngle,inner=sky.innerSpotAngle,
                culling=sky.cullingMask,renderingLayerMask=(uint)extra.renderingLayers,shadows=sky.shadows};
            GameObject card=null; Material material=null; bool ownsMaterial=false;
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Finish Student window and bounce light");
            try
            {
                // Downward cone excludes every roof point above the emitter, so it cannot make a ceiling hotspot.
                // Preserve the original light's position, colour, intensity, range, layer isolation and no-shadow setting.
                Undo.RecordObject(sky,"Direct window bounce into the room");
                Undo.RecordObject(sky.transform,"Direct window bounce downward");
                sky.type=LightType.Spot;sky.spotAngle=150;sky.innerSpotAngle=110;
                sky.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
                PrefabUtility.RecordPrefabInstancePropertyModifications(sky);
                PrefabUtility.RecordPrefabInstancePropertyModifications(sky.transform);

                if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_MirrorOfLife/Art/StudentRoom","Lighting");
                material=new Material(shader);material.name="STUDENT_WindowSky_Unlit";
                material.SetColor("_BaseColor",new Color(.72f,.84f,.92f,1));
                material.SetFloat("_Surface",0);material.SetFloat("_Cull",(float)CullMode.Off);
                material.SetFloat("_ZWrite",1);material.SetOverrideTag("RenderType","Opaque");
                material.renderQueue=(int)RenderQueue.Geometry;material.doubleSidedGI=false;
                material.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
                AssetDatabase.CreateAsset(material,MaterialPath);ownsMaterial=true;

                card=GameObject.CreatePrimitive(PrimitiveType.Quad);card.name=CardName;
                SceneManager.MoveGameObjectToScene(card,scene);Undo.RegisterCreatedObjectUndo(card,"Create Student exterior sky card");
                foreach (var collider in card.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(collider);
                Undo.SetTransformParent(card.transform,lighting,"Parent Student exterior sky card");
                card.transform.SetPositionAndRotation(cardPosition,Quaternion.Euler(0,90,0));
                card.transform.localScale=new Vector3(24,18,1);
                card.layer=0;
                var renderer=card.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                renderer.renderingLayerMask=5u;renderer.allowOcclusionWhenDynamic=false;
                GameObjectUtility.SetStaticEditorFlags(card,0);

                Require(card.GetComponentsInChildren<Collider>(true).Length==0,"Sky card must have no collider.");
                Require(sideCameras.All(c=>!GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(c),renderer.bounds)),
                    "Created sky card is visible to a 2D camera.");
                Require(protectedBefore==Snapshot(scene,lighting,allowed,card),"A protected scene component changed.");
                Require(settingsBefore==SettingsSnapshot() && pipelineBefore==EditorJsonUtility.ToJson(pipeline),"Global rendering settings changed.");
                Require(oldMaterials.All(p=>p.Value==EditorJsonUtility.ToJson(p.Key)),"An existing material changed.");
                AssetDatabase.SaveAssetIfDirty(material);EditorSceneManager.MarkSceneDirty(scene);Undo.CollapseUndoOperations(undo);
                return JsonConvert.SerializeObject(new {
                    success=true,scene=scene.path,sceneSaved=false,skyLightBefore=skyBefore,
                    skyLightAfter=new {name=sky.name,type=sky.type,position=V(sky.transform.position),direction=V(sky.transform.forward),
                        color=C(sky.color),intensity=sky.intensity,range=sky.range,outer=sky.spotAngle,inner=sky.innerSpotAngle,
                        culling=sky.cullingMask,renderingLayerMask=(uint)extra.renderingLayers,shadows=sky.shadows},
                    card=new {path=PathOf(card.transform),position=V(card.transform.position),size=V(renderer.bounds.size),
                        windowCenter=V(windowCenter),material=MaterialPath,shader=shader.name,
                        color=C(material.GetColor("_BaseColor")),castsShadows=false,receivesShadows=false,colliderCount=0},
                    twoDCamerasCannotSeeCard=true,protectedSceneComponentsUnchanged=true,
                    camerasAndCinemachineUnchanged=true,mirrorAndGameplayUnchanged=true,
                    globalSettingsUnchanged=true,existingMaterialsUnchanged=true,
                    note="Only window-side fill became a downward spot; other three Student lights are unchanged."
                },Formatting.Indented);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                if (ownsMaterial) AssetDatabase.DeleteAsset(MaterialPath);
                else if (material!=null) UnityEngine.Object.DestroyImmediate(material);
                throw;
            }
        }
    }
}
