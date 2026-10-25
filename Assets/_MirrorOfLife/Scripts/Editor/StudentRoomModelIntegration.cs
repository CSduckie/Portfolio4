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
    // Explicit Level02 migration. The caller owns scene backup, runtime QA and saving.
    // This draft deliberately lives outside Assets until the parent agent reviews it.
    public static class StudentRoomModelIntegration
    {
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity";
        public const string RoomRootName = "_StudentRoom_Model";
        const string Art = "Assets/_MirrorOfLife/Art/StudentRoom";
        const string LayoutPath = Art + "/Room_Layout.json";
        const string MaterialsPath = Art + "/Materials.json";
        const string RoomPrefabPath = "Assets/_MirrorOfLife/Prefabs/Rooms/Student/PF_StudentRoom_Static.prefab";
        const string PickupPrefabFolder = "Assets/_MirrorOfLife/Prefabs/Levels/Level02/StudentVisuals";
        const string UndoLabel = "Integrate student room in Level02";
        // Reuse Level01's actual materials, including its world-space grain shader.
        // These shared assets are read-only here; never regenerate or modify them.
        static readonly Dictionary<string,string> SharedFloorMaterials = new Dictionary<string,string> {
            {"CHILD_Redwood_00","4a3efaeb496a1e046a5edb6b77ad6b78"},
            {"CHILD_Redwood_01","8bf3ddafe35352641a634d9117c50b5e"},
            {"CHILD_Redwood_02","283911f70c1d4524693d40689c698289"},
            {"CHILD_Redwood_03","210a210cb08fd0c4ea77b01e66a530da"},
            {"CHILD_Redwood_04","03bb971c8cea08541bfccc61d7ab8f54"},
            {"CHILD_Redwood_Edge","549e038fbc2e501488cfac618ca69a8b"}
        };
        static readonly Vector3 MirrorPosition = new Vector3(4.66325f, 2.015f, -.45f);
        static readonly Vector3 SpawnPosition = new Vector3(0f, .095f, -5.41625f);
        static readonly string[] ItemIds = { "game_console", "lighter", "baseball_bat", "suitcase",
            "student_weight_1", "student_weight_2", "student_weight_3" };
        static readonly HashSet<string> GrayboxNames = new HashSet<string>(StringComparer.Ordinal) {
            "Floor", "Wall_Left", "Wall_Right", "Wall_Front", "Wall_Back", "AgeAccent", "AgeLine",
            "Desk_LinkedObjects", "Desk_State", "PlacementSocket", "DeskLabel", "StateLabel", "AgeTitle",
            "Dressing_Child", "Dressing_Student", "Dressing_Adult", "Dressing_Elder" };

        [Serializable] public sealed class Layout {
            public int schemaVersion;
            public string staticModel, mirrorPreviewSourceName, optionalRoofSourceName;
            public bool roofDefaultVisible;
            public ModelObject[] objects;
            public PickupSpec[] pickups;
        }
        [Serializable] public sealed class BoundsSpec {
            public Vector3 minimumUnity, maximumUnity, centerUnity, sizeUnity;
        }
        [Serializable] public sealed class ModelObject {
            public string sourceName, exportName, exportPath, type, collider;
            public bool defaultVisible;
            public BoundsSpec boundsUnity;
        }
        [Serializable] public sealed class PickupSpec {
            public string itemId, model, sourceRoot;
            public Vector3 positionUnity, scaleUnity;
            public Quaternion rotationUnity;
            public BoundsSpec localBoundsUnity;
        }
        [Serializable] sealed class MaterialEnvelope { public MaterialSpec[] materials; }
        [Serializable] sealed class MaterialSpec {
            public string name;
            public float[] baseColorLinear, baseColorSrgb, diffuseColorLinear;
            public float[] emissionColorLinear;
            public float emissionStrength;
            public float metallic, roughness, alpha = 1f, transmission;
            public bool baseColorUsesNodeNetwork, flatColorFallback;
        }
        [Serializable] public sealed class PickupReport {
            public string itemId, rootName, visualPrefab;
            public int rootInstanceId, interactableInstanceId, colliderInstanceId, visualRenderers, clearedOldMeshes;
            public Vector3 position, colliderCenter, colliderSize;
        }
        [Serializable] public sealed class Report {
            public bool success, sceneSaved, mirrorWorldPreserved, cameraSettingsPreserved, gameplayRootsPreserved;
            public string scene, roomPrefab;
            public int materialCount, staticMeshColliders, windowBarrierColliders, disabledGrayboxObjects;
            public Vector3 playerPosition, mirrorPosition, mirrorScale;
            public PickupReport[] pickups;
            public string[] notes;
        }
        sealed class PickupBefore {
            public LabInteractable prop;
            public BoxCollider collider;
            public int rootId, propId, colliderId, ageMask;
            public Transform parent;
            public string itemId, requiredItemId, description, displayName;
            public GameSession session;
            public WorldLink[] links;
            public Dictionary<MonoBehaviour,string> otherBehaviours;
        }

        public static string Integrate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating, "Use Edit Mode after imports and compilation finish.");
            var scene = SceneManager.GetActiveScene();
            Require(scene.IsValid() && scene.isLoaded && scene.path == ScenePath,
                "Open formal Level02 as the active scene. This method never opens, switches or saves scenes.");
            var layout = ReadJson<Layout>(LayoutPath);
            var materialData = ReadJson<MaterialEnvelope>(MaterialsPath);
            ValidateManifest(layout, materialData);
            var session = Unique<GameSession>(scene);
            Require(session.room != null && session.presentation != null && session.transition != null &&
                session.projection != null && session.room.view != null, "Missing current Level02 bindings.");
            var room = Root(scene, "_Room3D");
            var world2D = Root(scene, "_MirrorWorld");
            Require(Identity(room), "_Room3D must retain identity world transform.");
            Require(session.room.transform.parent == room && Vector3.Distance(session.room.transform.localScale,Vector3.one)<.0001f,
                "Room player must be a direct, unscaled _Room3D child.");
            var capsule = session.room.GetComponent<CharacterController>();
            Require(capsule != null && capsule.enabled && capsule.detectCollisions &&
                Mathf.Abs(capsule.height-1.75f)<.001f && Mathf.Abs(session.room.view.localPosition.y-1.65f)<.001f,
                "Keep the existing 1.75m controller and 1.65m local eye height.");
            var surface = session.projection.mirrorSurface;
            Require(surface != null && surface == session.transition.mirrorSurface &&
                session.presentation.mirrorSurfaceRenderer != null && session.presentation.mirrorSurfaceRenderer.transform == surface &&
                surface.parent != null && surface.parent.name == "FloorMirror" && surface.parent.parent == room,
                "Projection, transition and presentation must share the existing _Room3D/FloorMirror surface.");
            var mirrorMesh = surface.GetComponent<MeshFilter>();
            var mirrorCollider = surface.GetComponent<BoxCollider>();
            var mirrorProp = surface.GetComponent<LabInteractable>();
            Require(mirrorMesh != null && mirrorMesh.sharedMesh != null &&
                Vector3.Distance(mirrorMesh.sharedMesh.bounds.size,Vector3.one)<.001f &&
                mirrorMesh.sharedMesh.bounds.center.sqrMagnitude<.000001f && mirrorCollider != null &&
                mirrorProp != null && mirrorProp.kind == InteractionKind.Mirror, "Keep the original unit-cube functional mirror.");
            var originalMirrorMesh = mirrorMesh.sharedMesh;
            var originalMirrorMaterial = session.presentation.mirrorSurfaceRenderer.sharedMaterial;
            var oldPickups = ItemIds.Select(id => CapturePickup(room,session,id)).ToArray();
            var protectedTargets = oldPickups.Select(p=>p.prop.transform).Concat(new[]{surface,session.room.transform}).ToArray();
            var graybox = room.Cast<Transform>().Where(t=>GrayboxNames.Contains(t.name) || t.name.StartsWith("FloorGuide_",StringComparison.Ordinal)).ToArray();
            foreach (var target in graybox)
                Require(!protectedTargets.Any(p=>p==target || p.IsChildOf(target)), "Legacy dressing contains live gameplay: "+target.name);
            foreach (var dressing in session.presentation.ageDressing ?? Array.Empty<GameObject>())
                if(dressing!=null) Require(dressing.transform.IsChildOf(room) &&
                    !protectedTargets.Any(p=>p==dressing.transform || p.IsChildOf(dressing.transform)), "Unexpected ageDressing binding.");
            string worldBefore = SnapshotHierarchy(world2D);
            string cameraBefore = CameraSnapshot(scene);
            string sessionBefore = EditorJsonUtility.ToJson(session);
            string capsuleBefore = EditorJsonUtility.ToJson(capsule);
            string motorBefore = EditorJsonUtility.ToJson(session.room);
            var viewLocalPosition = session.room.view.localPosition;
            var viewLocalRotation = session.room.view.localRotation;
            float projectionScale = session.presentation.projectionWorldScale;
            // Build only newly dedicated StudentRoom assets before scene mutation.
            // Asset writes are idempotent; Undo below covers scene changes, not generated assets.
            var materials = PrepareMaterials(materialData.materials);
            foreach (var path in new[]{layout.staticModel}.Concat(layout.pickups.Select(p=>p.model)))
                PrepareModel(ModelPath(path),materials);
            var roomPrefab = BuildRoomPrefab(layout,room.gameObject.layer);
            var visuals = layout.pickups.ToDictionary(p=>p.itemId,p=>BuildPickupPrefab(p,room.gameObject.layer));

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoLabel);
            try
            {
                var art = Container(room,RoomRootName);
                var oldStatic = art.Find("StaticRoom");
                if(oldStatic!=null) {
                    Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(oldStatic.gameObject)==RoomPrefabPath,
                        "Existing StaticRoom is not the dedicated student prefab.");
                    Undo.DestroyObjectImmediate(oldStatic.gameObject);
                }
                var staticRoom = Instantiate(roomPrefab,art,"StaticRoom");
                var rows = new List<PickupReport>();
                foreach(var before in oldPickups)
                    rows.Add(ReplacePickup(before,layout.pickups.Single(p=>p.itemId==before.itemId),visuals[before.itemId]));
                SetPose(surface.parent,Vector3.zero,Quaternion.identity,Vector3.one);
                SetActive(surface.parent.gameObject,true);
                foreach(Transform child in surface.parent) if(child!=surface) SetActive(child.gameObject,false);
                SetPose(surface,MirrorPosition,Quaternion.Euler(0,90,0),new Vector3(6.72f,3.70f,.02f));
                SetActive(surface.gameObject,true);
                Record(mirrorCollider); mirrorCollider.center=Vector3.zero; mirrorCollider.size=Vector3.one;
                mirrorCollider.enabled=true; mirrorCollider.isTrigger=false; Dirty(mirrorCollider);
                Record(session.presentation.mirrorSurfaceRenderer); session.presentation.mirrorSurfaceRenderer.enabled=true;
                Dirty(session.presentation.mirrorSurfaceRenderer);
                Record(mirrorProp); mirrorProp.homePosition=surface.position; Dirty(mirrorProp);
                var ageDressing = session.presentation.ageDressing ?? Array.Empty<GameObject>();
                foreach(var dressing in ageDressing) if(dressing!=null) SetActive(dressing,false);
                Record(session.presentation);
                session.presentation.roomAccents=Array.Empty<Renderer>();
                session.presentation.ageDressing=Array.Empty<GameObject>();
                session.presentation.roomTitle=null;
                Dirty(session.presentation);
                foreach(var item in graybox) SetActive(item.gameObject,false);
                Record(session.transition); session.transition.groundAlignedView=true; Dirty(session.transition);
                SetPose(session.room.transform,SpawnPosition,Quaternion.identity,Vector3.one);
                Physics.SyncTransforms();
                ValidateSceneGeometry(layout,staticRoom,surface,session.room.transform);
                foreach(var before in oldPickups) ValidatePickupIdentity(before);
                Require(worldBefore==SnapshotHierarchy(world2D), "2D hierarchy or serialized state changed.");
                Require(cameraBefore==CameraSnapshot(scene), "Camera/Cinemachine settings changed.");
                Require(sessionBefore==EditorJsonUtility.ToJson(session) && motorBefore==EditorJsonUtility.ToJson(session.room) &&
                    capsuleBefore==EditorJsonUtility.ToJson(capsule), "Session/player/controller configuration changed.");
                Require(viewLocalPosition==session.room.view.localPosition && viewLocalRotation==session.room.view.localRotation &&
                    session.presentation.projectionWorldScale==projectionScale, "Eye target or projection scale changed.");
                Require(surface==session.projection.mirrorSurface && surface==session.transition.mirrorSurface &&
                    session.presentation.mirrorSurfaceRenderer.transform==surface && mirrorMesh.sharedMesh==originalMirrorMesh &&
                    session.presentation.mirrorSurfaceRenderer.sharedMaterial==originalMirrorMaterial, "Mirror references or feed material changed.");
                Require(protectedTargets.All(t=>t.gameObject.activeInHierarchy), "A gameplay target became inactive.");
                EditorSceneManager.MarkSceneDirty(scene);
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(group);
                return JsonUtility.ToJson(new Report{ success=true,sceneSaved=false,scene=scene.path,roomPrefab=RoomPrefabPath,
                    materialCount=materials.Count,staticMeshColliders=staticRoom.GetComponentsInChildren<MeshCollider>(true).Length,
                    windowBarrierColliders=1,disabledGrayboxObjects=graybox.Length,mirrorWorldPreserved=true,
                    cameraSettingsPreserved=true,gameplayRootsPreserved=true,playerPosition=session.room.transform.position,
                    mirrorPosition=surface.position,mirrorScale=surface.lossyScale,pickups=rows.ToArray(),
                    notes=new[]{"No scene save, lighting changes, 2D edits, child binder calls or runtime script edits.",
                        "Dedicated generated assets persist if scene Undo is used; validate runtime pickup/return before saving."}},true);
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }

        static void ValidateManifest(Layout layout,MaterialEnvelope materials)
        {
            Require(layout!=null && layout.schemaVersion==1 && layout.objects!=null && layout.pickups!=null,
                "Incomplete Room_Layout.json schemaVersion 1.");
            Require(layout.staticModel=="Models/StudentRoom_Static.fbx" && layout.objects.Length>0 &&
                layout.objects.Select(o=>o.sourceName).Distinct().Count()==layout.objects.Length,"Unexpected static model or duplicate source names.");
            Require(layout.pickups.Length==7 && ItemIds.All(id=>layout.pickups.Count(p=>p.itemId==id)==1),"Expected the seven exact student item IDs.");
            Require(materials!=null && materials.materials!=null && materials.materials.Length>0 &&
                materials.materials.Select(m=>m.name).Distinct().Count()==materials.materials.Length,"Missing/duplicate material records.");
            foreach(var o in layout.objects) {
                Require(!string.IsNullOrEmpty(o.exportName) && !string.IsNullOrEmpty(o.exportPath),"Missing export path: "+o.sourceName);
                Require(o.collider=="none" || o.collider=="mesh" || o.collider=="box","Unknown collider mode: "+o.sourceName);
                if(o.type=="MESH") Require(o.boundsUnity!=null,"Missing mesh bounds: "+o.sourceName);
                if(o.sourceName.StartsWith("Mirror_",StringComparison.Ordinal)) Require(o.collider=="none","Mirror decoration must not block the functional surface.");
            }
            Require(layout.roofDefaultVisible && layout.objects.Any(o=>o.sourceName==layout.optionalRoofSourceName && o.defaultVisible),"Expected visible roof.");
            foreach(var p in layout.pickups) {
                Require(p.model=="Models/Pickup_"+p.itemId+".fbx" && p.localBoundsUnity!=null &&
                    Vector3.Distance(p.scaleUnity,Vector3.one)<.0001f,"Pickup must have a unit wrapper and local bounds: "+p.itemId);
                Require(p.localBoundsUnity.sizeUnity.x>0 && p.localBoundsUnity.sizeUnity.y>0 && p.localBoundsUnity.sizeUnity.z>0,
                    "Invalid pickup dimensions: "+p.itemId);
                Require(Mathf.Abs(Quaternion.Dot(p.rotationUnity,p.rotationUnity)-1f)<.001f,"Invalid pickup rotation: "+p.itemId);
            }
            foreach(var path in new[]{layout.staticModel}.Concat(layout.pickups.Select(p=>p.model)))
                Require(File.Exists(Absolute(ModelPath(path))),"Missing FBX: "+path);
        }

        static PickupBefore CapturePickup(Transform room,GameSession session,string id)
        {
            var matches=room.GetComponentsInChildren<LabInteractable>(true).Where(p=>p.itemId==id && p.kind==InteractionKind.Acquire).ToArray();
            Require(matches.Length==1,"Expected one original Acquire root for "+id);
            var prop=matches[0]; var root=prop.transform;
            var collider=prop.GetComponent<BoxCollider>();
            Require(prop.session==session && prop.ageMask==2 && root.parent!=null && Identity(root.parent),"Unexpected parent/session/age mask: "+id);
            Require(collider!=null && prop.GetComponents<Collider>().Length==1 &&
                prop.GetComponentsInChildren<Collider>(true).All(c=>c==collider),"Preserve one existing root BoxCollider: "+id);
            return new PickupBefore{prop=prop,collider=collider,rootId=prop.gameObject.GetInstanceID(),propId=prop.GetInstanceID(),
                colliderId=collider.GetInstanceID(),parent=root.parent,ageMask=prop.ageMask,itemId=id,session=prop.session,
                requiredItemId=prop.requiredItemId,description=prop.description,displayName=prop.displayName,links=prop.stageLinks,
                otherBehaviours=prop.GetComponentsInChildren<MonoBehaviour>(true).Where(c=>c!=null && c!=prop)
                    .ToDictionary(c=>c,c=>EditorJsonUtility.ToJson(c))};
        }
        static PickupReport ReplacePickup(PickupBefore before,PickupSpec spec,GameObject prefab)
        {
            var target=before.prop.transform;
            var old=target.Find("StudentVisual");
            if(old!=null) {
                Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(old.gameObject)==PickupPrefabPath(spec.itemId),"Unrecognized old visual.");
                Undo.DestroyObjectImmediate(old.gameObject);
            }
            int cleared=0;
            // Keep prefab component identity/references; null geometry cannot reappear
            // when LabInteractable.Refresh re-enables every descendant Renderer.
            foreach(var filter in target.GetComponentsInChildren<MeshFilter>(true)) {
                Record(filter); if(filter.sharedMesh!=null) cleared++; filter.sharedMesh=null; Dirty(filter);
            }
            foreach(var renderer in target.GetComponentsInChildren<Renderer>(true)) {
                Record(renderer);
                var skinned=renderer as SkinnedMeshRenderer;
                if(skinned!=null) { if(skinned.sharedMesh!=null) cleared++; skinned.sharedMesh=null; }
                renderer.enabled=false; renderer.sharedMaterials=Array.Empty<Material>(); Dirty(renderer);
            }
            SetPose(target,spec.positionUnity,spec.rotationUnity,Vector3.one);
            SetActive(target.gameObject,true);
            var visual=Instantiate(prefab,target,"StudentVisual");
            Require(visual.GetComponentsInChildren<Collider>(true).Length==0 && visual.GetComponentsInChildren<MonoBehaviour>(true).Length==0,
                "Pickup visual contains physics or behavior: "+spec.itemId);
            var local=GeometryBounds(visual.GetComponentsInChildren<MeshFilter>(true),target.worldToLocalMatrix);
            CheckBounds(local,spec.localBoundsUnity,.002f,spec.itemId+" local geometry");
            Record(before.collider); before.collider.center=local.center; before.collider.size=local.size;
            before.collider.enabled=true; before.collider.isTrigger=false; Dirty(before.collider);
            var renderers=visual.GetComponentsInChildren<Renderer>(true);
            Require(renderers.Length>0,"Pickup has no visual Renderer.");
            Record(before.prop); before.prop.homePosition=target.position;
            before.prop.visual=renderers.OrderByDescending(r=>r.bounds.size.sqrMagnitude).First(); Dirty(before.prop);
            return new PickupReport{itemId=spec.itemId,rootName=target.name,rootInstanceId=before.rootId,
                interactableInstanceId=before.propId,colliderInstanceId=before.colliderId,visualPrefab=PickupPrefabPath(spec.itemId),
                visualRenderers=renderers.Length,clearedOldMeshes=cleared,position=target.position,colliderCenter=local.center,colliderSize=local.size};
        }
        static void ValidatePickupIdentity(PickupBefore old)
        {
            var p=old.prop;
            Require(p!=null && p.gameObject.GetInstanceID()==old.rootId && p.GetInstanceID()==old.propId &&
                p.GetComponent<BoxCollider>()==old.collider && old.collider.GetInstanceID()==old.colliderId && p.transform.parent==old.parent &&
                p.itemId==old.itemId && p.kind==InteractionKind.Acquire && p.session==old.session && p.ageMask==old.ageMask &&
                p.requiredItemId==old.requiredItemId && p.description==old.description && p.displayName==old.displayName &&
                p.stageLinks==old.links,"Pickup identity/behavior changed: "+old.itemId);
            foreach(var pair in old.otherBehaviours) Require(pair.Key!=null && EditorJsonUtility.ToJson(pair.Key)==pair.Value,
                "An existing pickup behavior changed: "+old.itemId);
            Require(p.visual!=null && p.visual.transform.IsChildOf(p.transform.Find("StudentVisual")),"Pickup visual reference escaped its root.");
        }

        static Dictionary<string,Material> PrepareMaterials(MaterialSpec[] specs)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            Require(shader!=null,"URP Lit is required.");
            EnsureFolder(Art+"/Materials");
            var result=new Dictionary<string,Material>(StringComparer.Ordinal);
            foreach(var spec in specs) {
                Require(!string.IsNullOrWhiteSpace(spec.name) && spec.name.IndexOfAny(Path.GetInvalidFileNameChars())<0,"Unsafe material name.");
                string sharedGuid;
                if(SharedFloorMaterials.TryGetValue(spec.name,out sharedGuid)) {
                    var shared=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(sharedGuid));
                    Require(shared!=null && shared.name==spec.name,"Missing original Level01 floor material: "+spec.name);
                    result.Add(spec.name,shared);
                    continue;
                }
                string path=Art+"/Materials/"+spec.name+".mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(material==null) { material=new Material(shader){name=spec.name}; AssetDatabase.CreateAsset(material,path); }
                material.shader=shader;
                var color=spec.baseColorSrgb!=null ? ColorOf(spec.baseColorSrgb) : ColorOf(spec.baseColorLinear??spec.diffuseColorLinear).gamma;
                bool transparent=spec.transmission>.5f || spec.alpha<.999f;
                color.a=spec.transmission>.5f ? Mathf.Clamp(1-spec.transmission,.10f,.30f) : Mathf.Clamp01(spec.alpha);
                material.shaderKeywords=Array.Empty<string>();
                bool matte=spec.metallic<.1f && !transparent;
                SetFloat(material,"_SpecularHighlights",matte?0:1);
                if(matte)material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                SetColor(material,"_BaseColor",color); SetColor(material,"_Color",color);
                var emission=spec.emissionColorLinear!=null && spec.emissionColorLinear.Length>=3
                    ? ColorOf(spec.emissionColorLinear)*Mathf.Max(0f,spec.emissionStrength) : Color.black;
                emission.a=1f;
                SetColor(material,"_EmissionColor",emission);
                if(emission.r>0f || emission.g>0f || emission.b>0f) material.EnableKeyword("_EMISSION");
                SetFloat(material,"_Metallic",Mathf.Clamp01(spec.metallic)); SetFloat(material,"_Smoothness",1-Mathf.Clamp01(spec.roughness));
                SetFloat(material,"_Surface",transparent?1:0); SetFloat(material,"_Blend",0); SetFloat(material,"_AlphaClip",0);
                SetFloat(material,"_SrcBlend",(float)(transparent?BlendMode.SrcAlpha:BlendMode.One));
                SetFloat(material,"_DstBlend",(float)(transparent?BlendMode.OneMinusSrcAlpha:BlendMode.Zero));
                SetFloat(material,"_SrcBlendAlpha",(float)BlendMode.One);
                SetFloat(material,"_DstBlendAlpha",(float)(transparent?BlendMode.OneMinusSrcAlpha:BlendMode.Zero));
                SetFloat(material,"_ZWrite",transparent?0:1); SetFloat(material,"_Cull",(float)(transparent?CullMode.Off:CullMode.Back));
                if(transparent) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType",transparent?"Transparent":"Opaque");
                material.renderQueue=(int)(transparent?RenderQueue.Transparent:RenderQueue.Geometry);
                material.SetShaderPassEnabled("ShadowCaster",!transparent);
                material.SetShaderPassEnabled("DepthOnly",!transparent);
                material.SetShaderPassEnabled("DepthNormals",!transparent);
                material.enableInstancing=true; material.doubleSidedGI=transparent;
                material.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(material); result.Add(spec.name,material);
            }
            AssetDatabase.SaveAssets(); return result;
        }
        static void PrepareModel(string path,Dictionary<string,Material> materials)
        {
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(path) as ModelImporter;
            Require(importer!=null,"Missing ModelImporter: "+path);
            importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            importer.preserveHierarchy=true; importer.bakeAxisConversion=true; importer.isReadable=true;
            importer.optimizeGameObjects=false; importer.globalScale=1; importer.useFileScale=true; importer.useFileUnits=true;
            importer.importAnimation=false; importer.addCollider=false; importer.importCameras=false; importer.importLights=false;
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(asset!=null,"Missing imported FBX: "+path);
            var names=asset.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials)
                .Where(m=>m!=null).Select(m=>m.name).Concat(AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m=>m.name)).Distinct();
            foreach(var name in names) {
                Require(materials.ContainsKey(name),"Missing material metadata: "+name+" in "+path);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),name),materials[name]);
            }
            importer.SaveAndReimport();
            asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(asset.GetComponentsInChildren<MonoBehaviour>(true).Length==0 && asset.GetComponentsInChildren<Collider>(true).Length==0,
                "FBX contains unexpected behavior/colliders.");
            foreach(var renderer in asset.GetComponentsInChildren<Renderer>(true))
                foreach(var material in renderer.sharedMaterials) Require(material!=null && materials.ContainsKey(material.name) && materials[material.name]==material,
                    "Material remap failed: "+path+"/"+renderer.name);
        }

        static GameObject BuildRoomPrefab(Layout layout,int layer)
        {
            EnsureFolder(Path.GetDirectoryName(RoomPrefabPath).Replace('\\','/'));
            var preview=EditorSceneManager.NewPreviewScene();
            try {
                var wrapper=new GameObject("StudentRoom_Static"); SceneManager.MoveGameObjectToScene(wrapper,preview);
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(layout.staticModel));
                var model=(GameObject)PrefabUtility.InstantiatePrefab(asset,wrapper.transform);
                model.name="Model";
                foreach(var t in wrapper.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=layer;
                foreach(var spec in layout.objects) {
                    var obj=Resolve(model.transform,spec);
                    bool visible=spec.defaultVisible && spec.sourceName!=layout.mirrorPreviewSourceName && spec.sourceName!="Presentation_Ground";
                    obj.gameObject.SetActive(visible);
                    if(spec.type!="MESH") continue;
                    var filter=obj.GetComponent<MeshFilter>(); Require(filter!=null && filter.sharedMesh!=null,"Missing mesh "+spec.sourceName);
                    CheckBounds(GeometryBounds(new[]{filter},Matrix4x4.identity),spec.boundsUnity,.003f,spec.sourceName);
                    if(!visible || spec.collider=="none") continue;
                    if(spec.collider=="mesh") { var c=obj.gameObject.AddComponent<MeshCollider>(); c.sharedMesh=filter.sharedMesh; c.convex=false; }
                    else { var c=obj.gameObject.AddComponent<BoxCollider>(); c.center=filter.sharedMesh.bounds.center; c.size=filter.sharedMesh.bounds.size; }
                }
                // The glass render mesh is intentionally omitted for daylight. Its
                // invisible physical barrier fills only the existing west-wall opening.
                var low=layout.objects.Single(o=>o.sourceName=="Wall_West_BelowWindow").boundsUnity;
                var high=layout.objects.Single(o=>o.sourceName=="Wall_West_AboveWindow").boundsUnity;
                float bottom=low.maximumUnity.y,top=high.minimumUnity.y;
                Require(top>bottom && Vector3.Distance(new Vector3(low.centerUnity.x,0,low.centerUnity.z),
                    new Vector3(high.centerUnity.x,0,high.centerUnity.z))<.001f,"Window aperture metadata mismatch.");
                var window=new GameObject("Student_WindowSafetyCollider"); window.transform.SetParent(wrapper.transform,false); window.layer=layer;
                var barrier=window.AddComponent<BoxCollider>();
                barrier.center=new Vector3(high.centerUnity.x,(bottom+top)*.5f,high.centerUnity.z);
                barrier.size=new Vector3(high.sizeUnity.x,top-bottom,high.sizeUnity.z);
                var roof=Resolve(model.transform,layout.objects.Single(o=>o.sourceName==layout.optionalRoofSourceName));
                Require(roof.gameObject.activeInHierarchy && roof.GetComponent<Collider>()!=null,"Roof must be visible and solid.");
                Require(wrapper.GetComponentsInChildren<MeshCollider>(true).Length==layout.objects.Count(o=>o.defaultVisible && o.collider=="mesh"),
                    "Static collider manifest count mismatch.");
                var saved=PrefabUtility.SaveAsPrefabAsset(wrapper,RoomPrefabPath); Require(saved!=null,"Cannot save student room prefab."); return saved;
            } finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        static GameObject BuildPickupPrefab(PickupSpec spec,int layer)
        {
            EnsureFolder(PickupPrefabFolder);
            var preview=EditorSceneManager.NewPreviewScene();
            try {
                var wrapper=new GameObject("StudentVisual_"+spec.itemId); SceneManager.MoveGameObjectToScene(wrapper,preview);
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(spec.model));
                var model=(GameObject)PrefabUtility.InstantiatePrefab(asset,wrapper.transform); model.name="Model";
                foreach(var t in wrapper.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=layer;
                Require(wrapper.GetComponentsInChildren<Collider>(true).Length==0 && wrapper.GetComponentsInChildren<MonoBehaviour>(true).Length==0,
                    "Visual-only pickup asset required: "+spec.itemId);
                CheckBounds(GeometryBounds(wrapper.GetComponentsInChildren<MeshFilter>(true),wrapper.transform.worldToLocalMatrix),spec.localBoundsUnity,.002f,spec.itemId);
                var saved=PrefabUtility.SaveAsPrefabAsset(wrapper,PickupPrefabPath(spec.itemId)); Require(saved!=null,"Cannot save pickup prefab."); return saved;
            } finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        static void ValidateSceneGeometry(Layout layout,Transform staticRoom,Transform mirror,Transform player)
        {
            var model=staticRoom.Find("Model"); Require(model!=null,"Missing static Model node.");
            foreach(var spec in layout.objects.Where(o=>o.type=="MESH"))
                CheckBounds(GeometryBounds(new[]{Resolve(model,spec).GetComponent<MeshFilter>()},Matrix4x4.identity),spec.boundsUnity,.003f,spec.sourceName);
            var floor=layout.objects.Single(o=>o.sourceName=="Floor_OakPlanks").boundsUnity;
            Require(Mathf.Abs(floor.maximumUnity.y-.015f)<.001f,"Finished floor elevation changed.");
            Require(Mathf.Abs(mirror.position.y-mirror.lossyScale.y*.5f-floor.maximumUnity.y-.15f)<.001f,"Mirror lower edge must clear finished floor by .15m.");
            Require(!staticRoom.GetComponentsInChildren<Transform>(true).Any(t=>t.gameObject.activeInHierarchy &&
                (t.name==layout.mirrorPreviewSourceName || t.name.StartsWith(layout.mirrorPreviewSourceName+".",StringComparison.Ordinal))),
                "A second mirror preview surface is visible.");
            // Ignore the player's own capsule when probing down from above its head.
            var floorHits=Physics.RaycastAll(player.position+Vector3.up*2,Vector3.down,3f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                .Where(h=>h.transform!=player && !h.transform.IsChildOf(player)).OrderBy(h=>h.distance).ToArray();
            Require(floorHits.Length>0 && floorHits[0].transform.IsChildOf(staticRoom) &&
                Mathf.Abs(floorHits[0].point.y-.015f)<.002f,"Spawn is not above the imported floor.");
        }

        static Transform Resolve(Transform model,ModelObject spec)
        {
            var exact=model.Find(spec.exportPath); if(exact!=null)return exact;
            var matches=model.GetComponentsInChildren<Transform>(true).Where(t=>t.name==spec.exportName).ToArray();
            Require(matches.Length==1,"Cannot resolve exported object uniquely: "+spec.exportPath); return matches[0];
        }
        static Bounds GeometryBounds(IEnumerable<MeshFilter> filters,Matrix4x4 worldToTarget)
        {
            bool first=true; var b=new Bounds();
            foreach(var f in filters) {
                Require(f!=null && f.sharedMesh!=null && f.sharedMesh.isReadable,"Readable mesh required for geometry checks.");
                Matrix4x4 matrix=worldToTarget*f.transform.localToWorldMatrix;
                foreach(var point in f.sharedMesh.vertices) { var p=matrix.MultiplyPoint3x4(point); if(first){b=new Bounds(p,Vector3.zero);first=false;} else b.Encapsulate(p); }
            }
            Require(!first,"Empty geometry."); return b;
        }
        static void CheckBounds(Bounds actual,BoundsSpec expected,float epsilon,string name)
        { Require(expected!=null && Vector3.Distance(actual.min,expected.minimumUnity)<epsilon &&
            Vector3.Distance(actual.max,expected.maximumUnity)<epsilon,"Geometry bounds/axis mismatch: "+name+" actual="+actual); }
        static T ReadJson<T>(string path) { Require(File.Exists(Absolute(path)),"Missing "+path); return JsonUtility.FromJson<T>(File.ReadAllText(Absolute(path))); }
        static string ModelPath(string relative) { Require(relative!=null && relative.StartsWith("Models/",StringComparison.Ordinal) && !relative.Contains(".."),"Invalid student model path."); return Art+"/"+relative; }
        static string PickupPrefabPath(string id) { Require(ItemIds.Contains(id),"Unknown pickup ID."); return PickupPrefabFolder+"/PF_StudentVisual_"+id+".prefab"; }
        static T Unique<T>(Scene scene) where T:Component { var a=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray(); Require(a.Length==1,"Expected one "+typeof(T).Name); return a[0]; }
        static Transform Root(Scene scene,string name) { var a=scene.GetRootGameObjects().Where(o=>o.name==name).ToArray(); Require(a.Length==1,"Expected one root "+name); return a[0].transform; }
        static bool Identity(Transform t) { return t.position.sqrMagnitude<.000001f && Quaternion.Angle(t.rotation,Quaternion.identity)<.001f && Vector3.Distance(t.lossyScale,Vector3.one)<.0001f; }
        static Transform Container(Transform parent,string name) { var t=parent.Find(name); if(t==null){var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,UndoLabel);t=go.transform;Undo.SetTransformParent(t,parent,UndoLabel);} SetPose(t,Vector3.zero,Quaternion.identity,Vector3.one);SetActive(t.gameObject,true);return t; }
        static Transform Instantiate(GameObject prefab,Transform parent,string name) { var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);Require(go!=null,"Prefab instantiation failed.");Undo.RegisterCreatedObjectUndo(go,UndoLabel);go.name=name;SetPose(go.transform,Vector3.zero,Quaternion.identity,Vector3.one);return go.transform; }
        static string SnapshotHierarchy(Transform root) { return string.Join("\n",root.GetComponentsInChildren<Transform>(true).SelectMany(t=>new Object[]{t.gameObject}.Concat(t.GetComponents<Component>().Where(c=>c!=null).Cast<Object>())).OrderBy(o=>o.GetInstanceID()).Select(o=>o.GetInstanceID()+":"+EditorJsonUtility.ToJson(o))); }
        static string CameraSnapshot(Scene scene) { return string.Join("\n",scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Component>(true)).Where(c=>c!=null && (c is Camera || c.GetType().Namespace=="Unity.Cinemachine" || c is CinemachineRig)).OrderBy(c=>c.GetInstanceID()).Select(c=>c.GetInstanceID()+":"+EditorJsonUtility.ToJson(c))); }
        static void SetPose(Transform t,Vector3 position,Quaternion rotation,Vector3 scale) { Record(t); t.SetLocalPositionAndRotation(position,rotation.normalized);t.localScale=scale;Dirty(t); }
        static void SetActive(GameObject go,bool active) { if(go.activeSelf==active)return;Record(go);go.SetActive(active);Dirty(go); }
        static void Record(Object value) { if(value!=null)Undo.RecordObject(value,UndoLabel); }
        static void Dirty(Object value) { EditorUtility.SetDirty(value);if(PrefabUtility.IsPartOfPrefabInstance(value))PrefabUtility.RecordPrefabInstancePropertyModifications(value); }
        static void EnsureFolder(string path) { if(AssetDatabase.IsValidFolder(path))return;EnsureFolder(Path.GetDirectoryName(path).Replace('\\','/'));AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\','/'),Path.GetFileName(path)); }
        static Color ColorOf(float[] v) { Require(v!=null && v.Length>=3,"Missing material color.");return new Color(v[0],v[1],v[2],v.Length>3?v[3]:1); }
        static void SetFloat(Material m,string p,float v) { if(m.HasProperty(p))m.SetFloat(p,v); }
        static void SetColor(Material m,string p,Color v) { if(m.HasProperty(p))m.SetColor(p,v); }
        static string Absolute(string path) { return Path.Combine(Directory.GetParent(Application.dataPath).FullName,path); }
        static void Require(bool condition,string message) { if(!condition)throw new InvalidOperationException(message); }
    }
}
