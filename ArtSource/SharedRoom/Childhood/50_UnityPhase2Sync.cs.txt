// DRAFT ONLY. This .txt file is not compiled or executed by Unity.
// Install as an Editor script only while the parent task owns the Editor.
// After copying/reimporting the existing FBXs + manifests WITHOUT replacing their .meta files:
//   MirrorOfLife.Editor.ChildhoodRoomPhase2Sync.Preview()
//   MirrorOfLife.Editor.ChildhoodRoomPhase2Sync.Apply()
// Apply saves ONLY changed existing furniture/additive prefabs, leaves Level1TestScene dirty, and returns JSON.
// It does not rebuild/import animation controllers, recreate objects, change meshes/materials,
// change ModelImporter settings, or touch gameplay mirrors, player/spawn, projection, or lights.
// Main StaticRoom remains a unit-scale live model-prefab instance; its FBX is updated separately.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    public static class ChildhoodRoomPhase2Sync
    {
        const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level1TestScene.unity";
        const string RoomArt = "Assets/_MirrorOfLife/Art/ChildhoodRoom";
        const string AddArt = "Assets/_MirrorOfLife/Art/ChildhoodAdditions";
        const string Label = "Sync childhood phase 2 furniture placement";
        static readonly string[] FurnitureIds = { "BedsideTable", "GameStorage", "Wardrobe", "ToyCabinet" };
        static readonly string[] AdditionIds = { "AwardsDisplay", "ViolinCase", "StudyDesk", "Decorations" };

        sealed class Pose
        {
            public Vector3 position, scale;
            public Quaternion rotation;
            public static Pose Local(Transform t) => new Pose { position=t.localPosition, rotation=t.localRotation, scale=t.localScale };
            public static Pose Manifest(JObject row) => new Pose { position=V(row["positionUnity"]), rotation=Q(row["rotationUnity"]), scale=V(row["scaleUnity"]) };
            public bool EqualsLocal(Transform t) => Vector3.Distance(position,t.localPosition)<.000001f &&
                Quaternion.Angle(rotation,t.localRotation)<.0001f && Vector3.Distance(scale,t.localScale)<.000001f;
            public Matrix4x4 Matrix => Matrix4x4.TRS(position,rotation,scale);
        }
        sealed class Addition
        {
            public string id, modelPath, prefabPath;
            public bool independent;
            public JObject spec;
            public Pose placement;
            public readonly Dictionary<string,Pose> clonePoses = new Dictionary<string,Pose>(StringComparer.Ordinal);
            public int prefabChanges, sceneChanges, oldSceneTrsOverrides;
        }
        sealed class Plan
        {
            public Scene scene;
            public Transform room, art, additions;
            public readonly List<Addition> models = new List<Addition>();
            // Boxes precede ToyCabinet so nested prefab source transforms are current when it is saved.
            public readonly List<Addition> independent = new List<Addition>();
            public readonly Dictionary<string,Pose> furniture = new Dictionary<string,Pose>(StringComparer.Ordinal);
            public Dictionary<string,JObject> groups;
        }

        public static string Preview() => Execute(false);
        public static string Apply() => Execute(true);

        static void Require(bool condition,string message) { if(!condition) throw new InvalidOperationException(message); }
        static string Absolute(string path) => Path.Combine(Directory.GetParent(Application.dataPath).FullName,path);
        static string S(JToken token) => token == null ? "" : (string)token;
        static Vector3 V(JToken token)
        {
            Require(token!=null,"Manifest vector is missing.");
            return new Vector3((float)token["x"],(float)token["y"],(float)token["z"]);
        }
        static Quaternion Q(JToken token)
        {
            Require(token!=null,"Manifest quaternion is missing.");
            return new Quaternion((float)token["x"],(float)token["y"],(float)token["z"],(float)token["w"]).normalized;
        }
        static JObject VectorJson(Vector3 value) => new JObject { ["x"]=value.x,["y"]=value.y,["z"]=value.z };
        static void Uniform(Pose pose,float expected,string name)
        {
            Require(Vector3.Distance(pose.scale,Vector3.one*expected)<.0002f,
                name+": expected absolute source scale "+expected+", got "+pose.scale+". Check the freshly copied phase 2 manifests.");
        }
        static Transform Unique(Transform root,string name)
        {
            var matches=root.GetComponentsInChildren<Transform>(true).Where(t=>t.name==name).ToArray();
            Require(matches.Length==1,"Expected one "+name+" under "+root.name+", found "+matches.Length);
            return matches[0];
        }
        static Transform Child(Transform root,string name)
        {
            var result=root.Find(name);Require(result!=null,"Missing "+root.name+"/"+name);return result;
        }
        static string Relative(Transform item,Transform root)
        {
            if(item==root)return "";
            var names=new List<string>();
            for(var t=item;t!=root;t=t.parent){Require(t!=null,"Object is outside expected root.");names.Add(t.name);}
            names.Reverse();return string.Join("/",names);
        }
        static Transform At(Transform root,string path)
        {
            var value=path.Length==0?root:root.Find(path);Require(value!=null,"Missing exported path: "+root.name+"/"+path);return value;
        }
        static Transform Clone(Transform wrapper,string modelName)
        {
            var matches=new List<Transform>();foreach(Transform child in wrapper)if(child.name==modelName)matches.Add(child);
            Require(matches.Count==1,"Expected one existing model clone "+modelName+" under "+wrapper.name);return matches[0];
        }
        static Transform ModelClone(Addition plan,Transform wrapper)
        {
            if(plan.independent)return wrapper;
            return Clone(wrapper,AssetDatabase.LoadAssetAtPath<GameObject>(plan.modelPath).name);
        }
        static IEnumerable<Transform> Targets(Addition item,Transform wrapper)
        {
            var clone=ModelClone(item,wrapper);return item.clonePoses.Keys.Select(path=>At(clone,path));
        }
        static Transform LiveIndependent(Plan plan,string id) => id=="BlockBox" || id=="BubbleBox" ?
            Unique(Child(plan.art,"ToyCabinet"),id) : Child(plan.art,id);
        static bool IsTrs(string path) => path=="m_LocalPosition" || path.StartsWith("m_LocalPosition.",StringComparison.Ordinal) ||
            path=="m_LocalRotation" || path.StartsWith("m_LocalRotation.",StringComparison.Ordinal) ||
            path=="m_LocalScale" || path.StartsWith("m_LocalScale.",StringComparison.Ordinal) ||
            path=="m_LocalEulerAnglesHint" || path.StartsWith("m_LocalEulerAnglesHint.",StringComparison.Ordinal);
        static void IdentityWorld(Transform t)
        {
            Require(t.position.sqrMagnitude<.000001f && Quaternion.Angle(t.rotation,Quaternion.identity)<.001f &&
                Vector3.Distance(t.lossyScale,Vector3.one)<.0001f,"Expected identity placement container: "+t.name);
        }
        static void Dirty(Object target)
        {
            EditorUtility.SetDirty(target);
            if(PrefabUtility.IsPartOfPrefabInstance(target))PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
        static int ApplyLocal(Transform target,Pose pose,bool sceneUndo)
        {
            if(pose.EqualsLocal(target))return 0;
            if(sceneUndo)Undo.RecordObject(target,Label);
            target.SetLocalPositionAndRotation(pose.position,pose.rotation);target.localScale=pose.scale;Dirty(target);return 1;
        }
        static string Snapshot(Transform root,HashSet<int> mutableTransforms)
        {
            var entries=new List<string>();
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
            {
                string path=Relative(t,root);entries.Add(path+"|GameObject|"+EditorJsonUtility.ToJson(t.gameObject));
                int index=0;foreach(var component in t.GetComponents<Component>())
                {
                    Require(component!=null,"Missing script at "+path);
                    if(component is Transform && mutableTransforms.Contains(component.GetInstanceID()))continue;
                    entries.Add(path+"|"+(index++)+"|"+component.GetType().FullName+"|"+EditorJsonUtility.ToJson(component));
                }
            }
            entries.Sort(StringComparer.Ordinal);return string.Join("\n",entries);
        }
        static HashSet<int> TransformIds(Transform root) => new HashSet<int>(root.GetComponentsInChildren<Transform>(true).Select(t=>t.GetInstanceID()));
        static int ValidateClone(Addition plan,Transform wrapper)
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(plan.modelPath);Require(model!=null,"Missing imported model: "+plan.modelPath);
            var clone=ModelClone(plan,wrapper);
            if(!plan.independent)Require(clone.GetComponentsInChildren<Transform>(true).Length==plan.clonePoses.Count,plan.id+": model hierarchy changed; incremental transform-only sync is not sufficient.");
            int changed=0;
            foreach(var entry in plan.clonePoses)
            {
                var src=At(model.transform,entry.Key);var dst=At(clone,entry.Key);if(!entry.Value.EqualsLocal(dst))changed++;
                var sourceMesh=src.GetComponent<MeshFilter>();if(sourceMesh==null)continue;
                var targetMesh=dst.GetComponent<MeshFilter>();
                Require(targetMesh!=null && sourceMesh.sharedMesh!=null && targetMesh.sharedMesh==sourceMesh.sharedMesh,
                    plan.id+"/"+entry.Key+": sharedMesh identity changed or is missing; preserve/reconcile FBX subasset references before this transform-only sync.");
                var collider=dst.GetComponent<MeshCollider>();
                if(collider!=null)Require(collider.sharedMesh==targetMesh.sharedMesh,plan.id+"/"+entry.Key+": MeshCollider and MeshFilter differ.");
            }
            return changed;
        }
        static int CloneTrsOverrides(Transform wrapper,IEnumerable<Transform> targets,bool remove,bool sceneUndo=true)
        {
            Require(PrefabUtility.GetNearestPrefabInstanceRoot(wrapper.gameObject)==wrapper.gameObject,
                "Expected an independent additive prefab instance: "+wrapper.name);
            var sources=new HashSet<Object>();
            var targetArray=targets.ToArray();
            foreach(var t in targetArray)
            {
                Object source=PrefabUtility.GetCorrespondingObjectFromSource(t);Require(source!=null,"Missing prefab source: "+t.name);
                // Nested scene overrides can target either the enclosing prefab or its original
                // box asset. Include the corresponding-source chain, but only for approved nodes.
                while(source!=null && sources.Add(source))source=PrefabUtility.GetCorrespondingObjectFromSource(source);
            }
            var mods=PrefabUtility.GetPropertyModifications(wrapper.gameObject) ?? Array.Empty<PropertyModification>();
            var kept=mods.Where(m=>!(m.target is Transform && sources.Contains(m.target) && IsTrs(m.propertyPath))).ToArray();
            int count=mods.Length-kept.Length;
            if(remove && count>0)
            {
                // Only these copied model transforms become authoritative. Keep wrapper placement,
                // activation, renderer/material, collider, Animator and all gameplay component overrides.
                if(sceneUndo){Undo.RecordObject(wrapper.gameObject,Label);foreach(var t in targetArray)Undo.RecordObject(t,Label);}
                PrefabUtility.SetPropertyModifications(wrapper.gameObject,kept);
            }
            return count;
        }
        static void NestedBoxes(Plan plan)
        {
            var toy=Child(plan.art,"ToyCabinet");var desired=plan.furniture["ToyCabinet"];
            foreach(string id in new[]{"BlockBox","BubbleBox"})
            {
                var box=Unique(toy,id);MountedFrame(box);
                var row=plan.groups[id];Require(!(bool)row["instantiateAsRoomRoot"] && S(row["parentGroupId"])=="ToyCabinet",id+": attachment metadata changed.");
                var wanted=Pose.Manifest(row);Require(Vector3.Distance(wanted.scale,desired.scale)<.0002f,id+": child and parent were not scaled together in Blender.");
                Vector3 predicted=desired.Matrix.MultiplyPoint3x4(toy.InverseTransformPoint(box.position));
                Require(Vector3.Distance(predicted,wanted.position)<.003f,id+": relative socket placement changed; do not silently scale or rebuild the nested assembly.");
            }
        }
        static void MountedFrame(Transform box)
        {
            Require(Vector3.Distance(box.localScale,Vector3.one)<.0001f,box.name+": nested wrapper must remain local scale 1.");
            var frame=Child(box,"AssetRoot");
            Require(frame.localPosition.sqrMagnitude<.000001f && Quaternion.Angle(frame.localRotation,Quaternion.identity)<.001f &&
                Vector3.Distance(frame.localScale,Vector3.one)<.0001f,box.name+": mounted AssetRoot must retain its normalized identity frame.");
        }
        static int SyncNestedBoxSources(Plan plan,Transform toy,bool apply,bool sceneUndo)
        {
            int changed=0;
            foreach(string id in new[]{"BlockBox","BubbleBox"})
            {
                var item=plan.independent.Single(p=>p.id==id);var box=Unique(toy,id);MountedFrame(box);
                changed+=ValidateClone(item,box);
                changed+=CloneTrsOverrides(box,Targets(item,box),apply,sceneUndo);
                if(apply)foreach(var pose in item.clonePoses)ApplyLocal(At(box,pose.Key),pose.Value,sceneUndo);
                MountedFrame(box);
            }
            return changed;
        }
        static Plan Build()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating,"Editor must be idle in Edit mode.");
            var scene=SceneManager.GetActiveScene();Require(scene.path==ScenePath && scene.isLoaded,"Open Level1TestScene first.");
            var room=scene.GetRootGameObjects().SingleOrDefault(g=>g.name=="_Room3D");Require(room!=null,"Missing scene root _Room3D.");
            var plan=new Plan {scene=scene,room=room.transform,art=Child(room.transform,"_ChildhoodRoom_Model"),additions=Child(room.transform,"_ChildhoodAdditions")};
            IdentityWorld(plan.art);IdentityWorld(plan.additions);
            Require(room.GetComponentsInChildren<AnimatedRoomFurniture>(true).Length==15,"Expected the existing 15 furniture animation bindings.");
            var staticRoom=Child(plan.art,"StaticRoom");IdentityWorld(staticRoom);
            Require(PrefabUtility.GetPrefabAssetType(staticRoom.gameObject)==PrefabAssetType.Model,"StaticRoom must remain a live model prefab instance.");
            var staticSource=PrefabUtility.GetCorrespondingObjectFromSource(staticRoom);
            var staticMods=PrefabUtility.GetPropertyModifications(staticRoom.gameObject) ?? Array.Empty<PropertyModification>();
            Require(!staticMods.Any(m=>m.target is Transform && m.target!=staticSource && IsTrs(m.propertyPath)),
                "StaticRoom contains child transform overrides. Review/resolve them before relying on the reexported room geometry.");
            var layout=JObject.Parse(File.ReadAllText(Absolute(RoomArt+"/UnityFullRoom/Room_Layout.json")));
            plan.groups=((JArray)layout["groups"]).Cast<JObject>().ToDictionary(r=>S(r["id"]),StringComparer.Ordinal);
            foreach(string id in FurnitureIds)
            {
                var row=plan.groups[id];Require((bool)row["instantiateAsRoomRoot"],id+": expected room-root furniture.");
                var pose=Pose.Manifest(row);Uniform(pose,1.10f,id);Child(plan.art,id);plan.furniture.Add(id,pose);
            }
            NestedBoxes(plan);
            foreach(string id in new[]{"BedsideTable","GameStorage","Wardrobe","BlockBox","BubbleBox","ToyCabinet"})
            {
                var item=new Addition {id=id,independent=true,modelPath=RoomArt+"/UnityIndependent/Models/"+id+".fbx",
                    prefabPath=RoomArt+"/UnityIndependent/Generated/Prefabs/"+id+".prefab"};
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(item.modelPath);Require(model!=null,"Missing static furniture model "+item.modelPath);
                var frame=Child(model.transform,"AssetRoot");
                Require(frame.localPosition.sqrMagnitude<.000001f && Vector3.Distance(frame.localScale,Vector3.one)<.0001f,id+": unexpected source AssetRoot units.");
                foreach(var t in model.GetComponentsInChildren<Transform>(true))
                {
                    // The existing prefabs add animated component and box instances below sockets.
                    // Only static FBX nodes are copied. Never restore a second axis conversion.
                    if(t==model.transform || t==frame)continue;
                    item.clonePoses.Add(Relative(t,model.transform),Pose.Local(t));
                }
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(item.prefabPath);Require(prefab!=null,"Missing existing prefab "+item.prefabPath);
                item.prefabChanges=ValidateClone(item,prefab.transform);
                var live=LiveIndependent(plan,id);item.sceneChanges=ValidateClone(item,live);
                item.oldSceneTrsOverrides=CloneTrsOverrides(live,Targets(item,live),false);
                plan.independent.Add(item);
                if(id=="ToyCabinet")item.prefabChanges+=SyncNestedBoxSources(plan,prefab.transform,false,false);
            }
            var manifest=JObject.Parse(File.ReadAllText(Absolute(AddArt+"/Additions_Manifest.json")));
            var rows=((JArray)manifest["models"]).Cast<JObject>().ToDictionary(r=>S(r["id"]),StringComparer.Ordinal);
            Require(rows.Count==AdditionIds.Length && AdditionIds.All(rows.ContainsKey),"Unexpected additive model set.");
            foreach(string id in AdditionIds)
            {
                var row=rows[id];string relative=S(row["model"]);Require(relative=="Models/"+id+".fbx","Unexpected additive model path: "+relative);
                var item=new Addition {id=id,spec=row,modelPath=AddArt+"/"+relative,prefabPath=AddArt+"/Prefabs/"+id+".prefab",placement=Pose.Manifest(row)};
                Uniform(item.placement,id=="AwardsDisplay"?1.10f:1f,id);
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(item.modelPath);Require(model!=null,"Missing model "+item.modelPath);
                foreach(var t in model.GetComponentsInChildren<Transform>(true))item.clonePoses.Add(Relative(t,model.transform),Pose.Local(t));
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(item.prefabPath);Require(prefab!=null,"Missing existing prefab "+item.prefabPath);
                item.prefabChanges=ValidateClone(item,prefab.transform);
                var live=Child(plan.additions,id);item.sceneChanges=ValidateClone(item,live);
                item.oldSceneTrsOverrides=CloneTrsOverrides(live,Targets(item,live),false);
                plan.models.Add(item);
            }
            return plan;
        }
        static void CheckBounds(Addition plan,Transform wrapper)
        {
            bool first=true;var bounds=new Bounds();
            foreach(var filter in wrapper.GetComponentsInChildren<MeshFilter>(true))
            {
                Require(filter.sharedMesh!=null && filter.sharedMesh.isReadable,"Mesh is missing or unreadable: "+filter.name);
                var matrix=wrapper.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                foreach(var vertex in filter.sharedMesh.vertices)
                {var p=matrix.MultiplyPoint3x4(vertex);if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);}
            }
            var expected=plan.spec["expectedBounds"];Require(!first && expected!=null,"Missing bounds for "+plan.id);
            Require(Vector3.Distance(bounds.center,V(expected["centerUnity"]))<.003f && Vector3.Distance(bounds.size,V(expected["sizeUnity"]))<.003f,
                plan.id+": synchronized geometry does not match Blender local bounds. Actual "+bounds.center+" / "+bounds.size);
        }
        static JObject Report(Plan plan,bool applied)
        {
            return new JObject {
                ["applied"]=applied,["sceneSaved"]=false,["scene"]=ScenePath,["animationBindings"]=15,
                ["independentStaticCopies"]=new JArray(plan.independent.Select(m=>new JObject {
                    ["id"]=m.id,["prefabTransformChanges"]=m.prefabChanges,["sceneTransformChangesBeforeSync"]=m.sceneChanges,
                    ["oldStaticTrsOverrideProperties"]=m.oldSceneTrsOverrides,["syncedStaticNodes"]=m.clonePoses.Count})),
                ["additions"]=new JArray(plan.models.Select(m=>new JObject {
                    ["id"]=m.id,["prefabTransformChanges"]=m.prefabChanges,["sceneTransformChangesBeforeSync"]=m.sceneChanges,
                    ["oldCloneTrsOverrideProperties"]=m.oldSceneTrsOverrides,["positionUnity"]=VectorJson(m.placement.position),["scaleUnity"]=VectorJson(m.placement.scale)})),
                ["furniture"]=new JArray(plan.furniture.Select(p=>new JObject { ["id"]=p.Key,["positionUnity"]=VectorJson(p.Value.position),["scaleUnity"]=VectorJson(p.Value.scale)})),
                ["nestedBoxLocalScale"]=1,["mainStaticRoomScale"]=1,
                ["handoff"]=new JArray("Static room FBX/colliders inspection","Gameplay blocks/wand and home positions","Mirror source/runtime surface and exit","Spawn/eye height","Room lighting and bake")};
        }
        static string Execute(bool apply)
        {
            var plan=Build();if(!apply)return Report(plan,false).ToString();
            var mutable=new HashSet<int>();foreach(var model in plan.models)mutable.UnionWith(TransformIds(Child(plan.additions,model.id)));
            foreach(var id in FurnitureIds)mutable.Add(Child(plan.art,id).GetInstanceID());
            foreach(var item in plan.independent)mutable.UnionWith(Targets(item,LiveIndependent(plan,item.id)).Select(t=>t.GetInstanceID()));
            string protectedScene=Snapshot(plan.room,mutable);
            var originalPrefabBytes=new Dictionary<string,byte[]>();
            var originalMetas=new Dictionary<string,byte[]>();
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName(Label);
            try
            {
                foreach(var item in plan.independent.Concat(plan.models))
                {
                    if(item.prefabChanges==0)continue;
                    originalPrefabBytes.Add(item.prefabPath,File.ReadAllBytes(Absolute(item.prefabPath)));
                    originalMetas.Add(item.prefabPath,File.ReadAllBytes(Absolute(item.prefabPath+".meta")));
                    var loaded=PrefabUtility.LoadPrefabContents(item.prefabPath);
                    try
                    {
                        var allowed=new HashSet<int>(Targets(item,loaded.transform).Select(t=>t.GetInstanceID()));
                        if(item.independent && item.id=="ToyCabinet")foreach(string id in new[]{"BlockBox","BubbleBox"})
                        {
                            var childPlan=plan.independent.Single(p=>p.id==id);
                            allowed.UnionWith(Targets(childPlan,Unique(loaded.transform,id)).Select(t=>t.GetInstanceID()));
                        }
                        string protectedPrefab=Snapshot(loaded.transform,allowed);
                        var clone=ModelClone(item,loaded.transform);
                        foreach(var pose in item.clonePoses)ApplyLocal(At(clone,pose.Key),pose.Value,false);
                        if(item.independent && item.id=="ToyCabinet")SyncNestedBoxSources(plan,loaded.transform,true,false);
                        if(!item.independent)CheckBounds(item,loaded.transform);
                        Require(protectedPrefab==Snapshot(loaded.transform,allowed),item.id+": a protected prefab property changed.");
                        bool saved;var result=PrefabUtility.SaveAsPrefabAsset(loaded,item.prefabPath,out saved);Require(saved && result!=null,"Could not save "+item.prefabPath);
                    }
                    finally {PrefabUtility.UnloadPrefabContents(loaded);}
                    Require(originalMetas[item.prefabPath].SequenceEqual(File.ReadAllBytes(Absolute(item.prefabPath+".meta"))),item.id+": prefab .meta unexpectedly changed.");
                }
                // Re-resolve scene transforms after saving prefab assets, then remove only clone TRS
                // overrides. This prevents old StudyDesk/Decorations moves from masking the new source.
                foreach(var item in plan.models)
                {
                    var live=Child(plan.additions,item.id);var model=AssetDatabase.LoadAssetAtPath<GameObject>(item.modelPath);var clone=Clone(live,model.name);
                    CloneTrsOverrides(live,Targets(item,live),true);
                    foreach(var pose in item.clonePoses)ApplyLocal(At(clone,pose.Key),pose.Value,true);
                    ApplyLocal(live,item.placement,true);CheckBounds(item,live);
                    Require(ValidateClone(item,live)==0,item.id+": some copied model transforms remain stale.");
                }
                foreach(var item in plan.independent.Where(p=>p.id!="BlockBox" && p.id!="BubbleBox"))
                {
                    var live=LiveIndependent(plan,item.id);CloneTrsOverrides(live,Targets(item,live),true);
                    foreach(var pose in item.clonePoses)ApplyLocal(At(live,pose.Key),pose.Value,true);
                    Require(ValidateClone(item,live)==0,item.id+": some static furniture transforms remain stale.");
                }
                SyncNestedBoxSources(plan,Child(plan.art,"ToyCabinet"),true,true);
                foreach(var pair in plan.furniture)ApplyLocal(Child(plan.art,pair.Key),pair.Value,true);
                NestedBoxes(plan);Physics.SyncTransforms();
                Require(plan.room.GetComponentsInChildren<AnimatedRoomFurniture>(true).Length==15,"Animation binding count changed.");
                Require(protectedScene==Snapshot(plan.room,mutable),"A protected scene object/component changed. Rolling back this sync.");
                EditorSceneManager.MarkSceneDirty(plan.scene);Undo.CollapseUndoOperations(undo);
                return Report(plan,true).ToString();
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                foreach(var pair in originalPrefabBytes)
                {
                    File.WriteAllBytes(Absolute(pair.Key),pair.Value);
                    File.WriteAllBytes(Absolute(pair.Key+".meta"),originalMetas[pair.Key]);
                    AssetDatabase.ImportAsset(pair.Key,ImportAssetOptions.ForceSynchronousImport);
                }
                throw;
            }
        }
    }
}
