using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Incremental revision 3 -> 4 only. Never replaces a scene object or component.
    // Root copies the eleven frozen inputs after CaptureBefore; no copy occurs here.
    public static class AdultRoomCornerIntegration
    {
        const string Art = "Assets/_MirrorOfLife/Art/AdultRoom";
        const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
        const string Evidence = "Documentation/Verification/AdultCorner_20261023/UnityPreparation";
        const string BeforePath = Evidence + "/Corner_Before.json";
        const string FreezePath = "Documentation/Verification/AdultCorner_20261023/Export_Freeze_Rev4.json";
        const string FreezeSHA = "76EDCD512DEC1B013C846B932C1A693F0031AE6EF55225CB290A29347E3A882C";
        const string StaticPrefab = "Assets/_MirrorOfLife/Prefabs/Rooms/Adult/PF_AdultRoom_Static.prefab";
        const string ModelScene = "_Room3D/_AdultRoom_Model/StaticRoom";
        static readonly string[] Ids = { "mouse", "work_documents", "suitcase" };
        static readonly string[] Roots = { "_Room3D/AdultSupplies/MousePickup", "_Room3D/AdultSupplies/WorkDocuments", "_Room3D/StudentSupplies/SuitcasePickup" };
        static readonly string[] MoveRoots = { "_Room3D/BookProjector_Climb", "_Room3D/BookProjector_Islands", "_Room3D/AdultSupplies/MousePickup", "_Room3D/AdultSupplies/WorkDocuments" };
        static readonly Vector3[] OldPos = { new Vector3(-4.6f,.842f,-.29f), new Vector3(-3.4f,.842f,-.29f), new Vector3(-5.515f,1.04f,3.325f), new Vector3(-5.515f,1,5.425f) };
        static readonly Vector3[] NewPos = { new Vector3(-5.6f,.842f,-.29f), new Vector3(-4.4f,.842f,-.29f), new Vector3(-5.515f,1.04f,5.59f), new Vector3(-5.515f,1,7.69f) };
        static string PickupPrefab(string id) => "Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals/PF_AdultVisual_" + id + ".prefab";
        static string[] Prefabs => new[] { StaticPrefab }.Concat(Ids.Select(PickupPrefab)).ToArray();

        public static string CaptureBefore()
        {
            Scene scene = RequireScene(); Require(!scene.isDirty, "Save/review existing scene edits before capture.");
            Require(!File.Exists(Abs(BeforePath)), "Immutable Corner_Before already exists; do not overwrite it.");
            JObject next = ReadSource(); JObject prior = Json(Art + "/Room_Layout.json");
            Require((int)prior["revision"] == 3 && (string)prior["layoutRevision"] == "template-inherited-room", "Expected installed revision 3.");
            var oldFreeze = Json("Documentation/Verification/AdultTemplate_20261023/Export_Freeze.json");
            foreach (JObject f in oldFreeze["files"]) Require(Hash(InputPath(f)) == ((string)f["sha256"]).ToUpperInvariant(), "Installed rev3 input changed: " + InputPath(f));
            Require(Hash(Art + "/Materials.json") == "E40A71D01AA2A3577D34AE490AA23C997E4BF869FECCA12C97BF0F73C7B9BAAF", "Material manifest changed.");
            var oldObjects = prior["objects"].ToDictionary(o => (string)o["exportPath"]);
            foreach (var o in next["objects"]) Require(oldObjects.ContainsKey((string)o["exportPath"]) &&
                (string)o["type"] == (string)oldObjects[(string)o["exportPath"]]["type"] &&
                (string)o["collider"] == (string)oldObjects[(string)o["exportPath"]]["collider"], "Static hierarchy/collider policy changed.");
            for (int i=0;i<MoveRoots.Length;i++) { var t = Node(MoveRoots[i]); Require(Near(t.position,OldPos[i]) && Near(t.GetComponent<LabInteractable>().homePosition,OldPos[i]), "Wrong rev3 prop pose: " + MoveRoots[i]); }
            var box = Node(Roots[2]).GetComponent<BoxCollider>(); Require(box != null && Near(box.center,Vector3.zero) && Near(box.size,new Vector3(1.2f,.8f,.7f)), "Suitcase collider baseline changed.");
            var files = new JObject();
            var inputPaths = Json(FreezePath)["files"].Select(f => InputPath((JObject)f)).ToArray();
            string[] owned = inputPaths.Concat(Prefabs).Concat(Directory.GetFiles(Abs(Art + "/Materials"),"*.mat").Select(Relative)).ToArray();
            foreach (string p in owned) foreach (string f in new[] { p, p+".meta" }) {
                Require(File.Exists(Abs(f)), "Missing owned file: " + f);
                if (f == p) Require(AssetDatabase.LoadAllAssetsAtPath(p).Where(a=>a!=null).All(a=>!EditorUtility.IsDirty(a)), "Unsaved asset edits: " + p);
                files.Add(f,new JObject { ["sha256"] = Hash(f), ["guid"] = AssetDatabase.AssetPathToGUID(p) });
            }
            var before = new JObject { ["freezeSHA"] = FreezeSHA, ["sceneSHA"] = Hash(ScenePath), ["files"] = files, ["scene"] = Snapshot(scene),
                ["prefabIds"] = PrefabIdentities() };
            Directory.CreateDirectory(Abs(Evidence)); File.WriteAllText(Abs(BeforePath),before.ToString());
            return "Captured immutable revision-3 scene/asset identity and hashes. Root may now copy the 11 frozen rev4 inputs, preserving meta.";
        }

        public static string ApplyAfterImport()
        {
            Scene scene = RequireScene(); JObject next = ReadSource(); JObject before = Json(BeforePath);
            Require((string)before["freezeSHA"] == FreezeSHA && Hash(ScenePath) == (string)before["sceneSHA"], "Wrong baseline or saved scene changed.");
            ValidateInputs(); ValidateFiles(before, false); ValidateSnapshot(scene,before);
            var bytes = Prefabs.ToDictionary(p=>p,p=>File.ReadAllBytes(Abs(p)));
            int group; Undo.IncrementCurrentGroup(); group=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Adult room corner revision 4");
            try {
                SyncPrefab(StaticPrefab, Art + "/Models/AdultRoom_Static.fbx", next, null);
                foreach (string id in Ids) SyncPrefab(PickupPrefab(id),Art+"/Models/Pickup_"+id+".fbx",next,id);
                Require(JToken.DeepEquals(before["prefabIds"],PrefabIdentities()), "Prefab object/component identities changed.");
                SyncVisual(Node(ModelScene), AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/AdultRoom_Static.fbx").transform, true);
                foreach (string id in Ids) SyncVisual(Node(Roots[Array.IndexOf(Ids,id)]+"/AdultVisual"),AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/Pickup_"+id+".fbx").transform,true);
                for (int i=0;i<MoveRoots.Length;i++) { Transform t=Node(MoveRoots[i]); Require(Near(t.position,OldPos[i]),"Already moved or wrong prop: "+MoveRoots[i]);
                    Undo.RecordObject(t,"Move original adult prop"); t.position=NewPos[i]; Dirty(t);
                    var prop=t.GetComponent<LabInteractable>(); Undo.RecordObject(prop,"Update adult prop home"); prop.homePosition=NewPos[i]; Dirty(prop); }
                var box=Node(Roots[2]).GetComponent<BoxCollider>(); Undo.RecordObject(box,"Fit adult suitcase collider"); box.center=new Vector3(0,.04f,0); box.size=new Vector3(.505f,.98f,.354f); Dirty(box);
                Physics.SyncTransforms(); ValidateGeometry(Node(ModelScene),next,null,true);
                foreach(string id in Ids) ValidateGeometry(Node(Roots[Array.IndexOf(Ids,id)]+"/AdultVisual"),next,id,true);
                for(int i=0;i<MoveRoots.Length;i++) Require(Near(Node(MoveRoots[i]).position,NewPos[i]) && Near(Node(MoveRoots[i]).GetComponent<LabInteractable>().homePosition,NewPos[i]),"Prop relocation failed.");
                Require(Near(Node(Roots[2]).localScale,Vector3.one) && Near(Node(Roots[2]+"/AdultVisual").localScale,Vector3.one),"Suitcase must not be scaled twice.");
                ValidateSnapshot(scene,before); ValidateFiles(before,true); ValidateInputs();
                EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(group);
                return "Revision 4 incrementally applied: same 936 static paths/910 meshes/90 MeshColliders, original 3 visual wrappers, 4 prop roots/home moved, original suitcase BoxCollider fitted. No material/lighting/furniture/camera changes; scene not saved.";
            } catch {
                Undo.RevertAllDownToGroup(group);
                foreach(var p in bytes) File.WriteAllBytes(Abs(p.Key),p.Value);
                foreach(var p in bytes.Keys) AssetDatabase.ImportAsset(p,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                throw; // Frozen model inputs are deliberately not rolled back here.
            }
        }

        static void SyncPrefab(string prefab,string model,JObject layout,string id)
        {
            GameObject root=PrefabUtility.LoadPrefabContents(prefab);
            try { bool changed=SyncVisual(root.transform,AssetDatabase.LoadAssetAtPath<GameObject>(model).transform,false);
                ValidateGeometry(root.transform,layout,id,false);
                if(changed) Require(PrefabUtility.SaveAsPrefabAsset(root,prefab)!=null,"Could not save same prefab.");
            } finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        // Nested model import normally updates everything already. Only stale existing
        // node transforms/meshes/collider meshes are synchronized; no add/remove calls.
        static bool SyncVisual(Transform wrapper,Transform imported,bool undo)
        {
            Require(wrapper!=null && imported!=null,"Missing original visual/model."); Transform model=wrapper.Find("Model"); Require(model!=null,"Missing nested Model.");
            bool changed=false;
            var from=imported.GetComponentsInChildren<Transform>(true).Where(t=>t!=imported).ToDictionary(t=>AnimationUtility.CalculateTransformPath(t,imported));
            var to=model.GetComponentsInChildren<Transform>(true).Where(t=>t!=model).ToDictionary(t=>AnimationUtility.CalculateTransformPath(t,model));
            Require(from.Count==to.Count && from.Keys.All(to.ContainsKey),"Imported visual hierarchy changed.");
            foreach(var pair in from) { Transform a=pair.Value,b=to[pair.Key];
                if(!Near(a.localPosition,b.localPosition)||Quaternion.Angle(a.localRotation,b.localRotation)>.001f||!Near(a.localScale,b.localScale)) {
                    if(undo)Undo.RecordObject(b,"Synchronize imported visual pose"); b.SetLocalPositionAndRotation(a.localPosition,a.localRotation); b.localScale=a.localScale; Dirty(b); changed=true; }
                MeshFilter af=a.GetComponent<MeshFilter>(),bf=b.GetComponent<MeshFilter>(); Require((af==null)==(bf==null),"Mesh component topology changed.");
                if(af==null)continue; Require(af.sharedMesh!=null,"Missing imported mesh.");
                if(bf.sharedMesh!=af.sharedMesh) { if(undo)Undo.RecordObject(bf,"Synchronize imported mesh"); bf.sharedMesh=af.sharedMesh; Dirty(bf); changed=true; }
                foreach(MeshCollider c in b.GetComponents<MeshCollider>()) if(c.sharedMesh!=af.sharedMesh) { if(undo)Undo.RecordObject(c,"Synchronize existing mesh collider"); c.sharedMesh=af.sharedMesh; Dirty(c); changed=true; }
            }
            return changed;
        }
        static void ValidateGeometry(Transform wrapper,JObject layout,string id,bool scene)
        {
            Transform model=wrapper.Find("Model"); Require(model!=null,"Missing original Model wrapper.");
            if(id==null) {
                Require(wrapper.GetComponentsInChildren<MeshFilter>(true).Length==910 && wrapper.GetComponentsInChildren<Collider>(true).Length==90,"Static component count changed.");
                foreach(JObject spec in layout["objects"]) { Transform t=model.Find((string)spec["exportPath"]); Require(t!=null,"Missing static path.");
                    if((string)spec["type"]!="MESH")continue;
                    var filter=t.GetComponent<MeshFilter>(); BoundsMatch(BoundsOf(new[]{filter},wrapper.worldToLocalMatrix),spec["boundsUnity"],.004f,(string)spec["sourceName"]);
                    Collider[] cs=t.GetComponents<Collider>(); Require((string)spec["collider"]=="none" ? cs.Length==0 : cs.Length==1&&cs[0] is MeshCollider&&((MeshCollider)cs[0]).sharedMesh==filter.sharedMesh,"Collider manifest mismatch.");
                }
            } else {
                var spec=layout["pickups"].Single(p=>(string)p["itemId"]==id);
                Require(wrapper.GetComponentsInChildren<Component>(true).All(c=>c is Transform||c is MeshFilter||c is MeshRenderer),"Pickup visual gained behavior.");
                BoundsMatch(BoundsOf(wrapper.GetComponentsInChildren<MeshFilter>(true),wrapper.worldToLocalMatrix),spec["localBoundsUnity"],.004f,id);
            }
            foreach(Renderer r in wrapper.GetComponentsInChildren<Renderer>(true)) {
                Require(r.sharedMaterials.All(m=>m!=null && AssetDatabase.GetAssetPath(m).StartsWith(Art+"/Materials/",StringComparison.Ordinal)),"Material escaped dedicated adult assets.");
                if(scene)Require((r.renderingLayerMask & 4u)!=0,"Adult rendering layer missing: "+r.name);
            }
        }

        static JObject Snapshot(Scene scene)
        {
            var result=new JObject(); foreach(Transform t in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true))) {
                string path=PathOf(t); result.Add(path+"::GameObject",Entry(t.gameObject,path));
                var seen=new Dictionary<Type,int>(); foreach(Component c in t.GetComponents<Component>()) { Require(c!=null,"Existing missing script."); Type type=c.GetType(); int i=seen.ContainsKey(type)?seen[type]:0; seen[type]=i+1; result.Add(path+"::"+type.FullName+"["+i+"]",Entry(c,path)); }
            } return result;
        }
        static JObject Entry(Object value,string path)
        {
            JObject raw=JObject.Parse(EditorJsonUtility.ToJson(value)); string key=value is MonoBehaviour?"MonoBehaviour":value.GetType().Name; JObject body=raw[key] as JObject??raw;
            bool visual=path.StartsWith(ModelScene+"/Model/",StringComparison.Ordinal)||Roots.Any(p=>path.StartsWith(p+"/AdultVisual/Model/",StringComparison.Ordinal));
            if(value is Transform && (visual||MoveRoots.Contains(path))) foreach(string f in visual?new[]{"m_LocalPosition","m_LocalRotation","m_LocalScale","m_LocalEulerAnglesHint"}:new[]{"m_LocalPosition"})body.Remove(f);
            if(visual && (value is MeshFilter||value is MeshCollider))body.Remove("m_Mesh");
            if(value is LabInteractable && MoveRoots.Contains(path))body.Remove("homePosition");
            if(value is BoxCollider && path==Roots[2]) {body.Remove("m_Center");body.Remove("m_Size");}
            // EditorJsonUtility's numeric instanceID values are transient across
            // an FBX import/domain reload. Compare stable references separately.
            foreach(JProperty p in raw.Descendants().OfType<JProperty>().Where(p=>p.Name=="instanceID").ToArray())p.Value=0;
            var refs=new JObject(); var serialized=new SerializedObject(value); var iterator=serialized.GetIterator();
            while(iterator.Next(true)) if(iterator.propertyType==SerializedPropertyType.ObjectReference) {
                if(visual&&(value is MeshFilter||value is MeshCollider)&&iterator.propertyPath=="m_Mesh")continue;
                refs[iterator.propertyPath]=StableReference(iterator.objectReferenceValue);
            }
            return new JObject { ["id"]=GlobalObjectId.GetGlobalObjectIdSlow(value).ToString(), ["raw"]=raw, ["refs"]=refs };
        }
        static string StableReference(Object value)
        {
            if(value==null)return "null";
            if(EditorUtility.IsPersistent(value)) {string guid;long local;Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value,out guid,out local),"Missing persistent reference identity.");return "asset:"+guid+":"+local;}
            if(value is GameObject g)return "scene:"+PathOf(g.transform)+"::GameObject";
            if(value is Component c) {Type type=c.GetType();int index=Array.IndexOf(c.GetComponents<Component>().Where(x=>x!=null&&x.GetType()==type).ToArray(),c);return "scene:"+PathOf(c.transform)+"::"+type.FullName+"["+index+"]";}
            return "global:"+GlobalObjectId.GetGlobalObjectIdSlow(value);
        }
        static void ValidateSnapshot(Scene scene,JObject before)
        {
            JObject current=Snapshot(scene), old=(JObject)before["scene"];
            Require(old.Properties().Count()==current.Properties().Count(),"Scene objects/components were added or removed.");
            foreach(var p in old.Properties())Require(current[p.Name]!=null&&JToken.DeepEquals(p.Value,current[p.Name]),"Protected identity/data changed: "+p.Name);
        }
        static JObject PrefabIdentities()
        {
            var result=new JObject(); foreach(string p in Prefabs) { GameObject g=AssetDatabase.LoadAssetAtPath<GameObject>(p); Require(g!=null,"Missing prefab: "+p); var entries=new JObject();
                foreach(Transform t in g.GetComponentsInChildren<Transform>(true)) { string path=AnimationUtility.CalculateTransformPath(t,g.transform); var all=new Object[]{t.gameObject}.Concat(t.GetComponents<Component>()); int i=0;
                    foreach(Object o in all) { string guid; long local; Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out guid,out local),"Missing prefab local ID."); entries.Add(path+"::"+o.GetType().FullName+"["+(i++)+"]",guid+":"+local); } }
                result.Add(p,entries);
            } return result;
        }
        static void ValidateFiles(JObject before,bool allowPrefabChanges)
        {
            var inputs=Json(FreezePath)["files"].Select(f=>InputPath((JObject)f)).ToHashSet();
            foreach(var p in ((JObject)before["files"]).Properties()) {
                string path=p.Name,asset=path.EndsWith(".meta",StringComparison.Ordinal)?path.Substring(0,path.Length-5):path;
                Require(File.Exists(Abs(path))&&AssetDatabase.AssetPathToGUID(asset)==(string)p.Value["guid"],"Owned file/GUID missing: "+path);
                bool modelMeta=path.EndsWith(".fbx.meta",StringComparison.OrdinalIgnoreCase);
                if(!inputs.Contains(path)&&!modelMeta&&!(allowPrefabChanges&&Prefabs.Contains(path)))Require(Hash(path)==(string)p.Value["sha256"],"Untargeted asset/meta changed: "+path);
            }
        }
        static JObject ReadSource()
        {
            Require(Hash(FreezePath)==FreezeSHA,"Frozen rev4 receipt changed."); JObject freeze=Json(FreezePath);
            Require((int)freeze["revision"]==4 && (int)freeze["fileCount"]==11 && freeze["files"].Count()==11,"Unexpected frozen schema.");
            foreach(JObject f in freeze["files"])Require(Hash((string)f["path"])==((string)f["sha256"]).ToUpperInvariant(),"Frozen source changed.");
            JObject l=Json("ArtSource/SharedRoom/Adult/UnityExport/Room_Layout.json");
            Require((int)l["revision"]==4&&(string)l["layoutRevision"]=="template-desks-in-corners"&&l["objects"].Count()==936&&l["objects"].Count(o=>(string)o["type"]=="MESH")==910&&l["objects"].Count(o=>(string)o["collider"]=="mesh")==90,"Unexpected rev4 layout.");
            for(int i=0;i<MoveRoots.Length;i++){var m=l["relocations"].Single(r=>(string)r["rootPath"]==MoveRoots[i]);Require(Near(Vec(m["previousVersionPositionUnity"]),OldPos[i])&&Near(Vec(m["positionUnity"]),NewPos[i]),"Unexpected prop relocation.");}
            return l;
        }
        static void ValidateInputs(){foreach(JObject f in Json(FreezePath)["files"])Require(Hash(InputPath(f))==((string)f["sha256"]).ToUpperInvariant(),"Frozen input not installed: "+InputPath(f));}
        static string InputPath(JObject file){string source=Abs("ArtSource/SharedRoom/Adult/UnityExport")+Path.DirectorySeparatorChar;string path=Path.GetFullPath((string)file["path"]);Require(path.StartsWith(source,StringComparison.OrdinalIgnoreCase),"Input escaped frozen export.");return Art+"/"+path.Substring(source.Length).Replace('\\','/');}
        static Bounds BoundsOf(IEnumerable<MeshFilter> filters,Matrix4x4 target){bool first=true;Bounds b=new Bounds();foreach(var f in filters){Require(f!=null&&f.sharedMesh!=null&&f.sharedMesh.isReadable,"Readable mesh required.");var m=target*f.transform.localToWorldMatrix;foreach(var v in f.sharedMesh.vertices){var p=m.MultiplyPoint3x4(v);if(first){b=new Bounds(p,Vector3.zero);first=false;}else b.Encapsulate(p);}}Require(!first,"Empty geometry.");return b;}
        static void BoundsMatch(Bounds actual,JToken spec,float epsilon,string label){Require(Vector3.Distance(actual.min,Vec(spec["minimumUnity"]))<epsilon&&Vector3.Distance(actual.max,Vec(spec["maximumUnity"]))<epsilon,"Frozen geometry mismatch: "+label+" "+actual);}
        static Vector3 Vec(JToken v)=>new Vector3((float)v["x"],(float)v["y"],(float)v["z"]);
        static bool Near(Vector3 a,Vector3 b)=>Vector3.Distance(a,b)<.0001f;
        static void Dirty(Object o){EditorUtility.SetDirty(o);if(PrefabUtility.IsPartOfPrefabInstance(o))PrefabUtility.RecordPrefabInstancePropertyModifications(o);}
        static Scene RequireScene(){Require(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating,"Use settled Edit Mode.");Scene s=SceneManager.GetActiveScene();Require(s.path==ScenePath&&s.isLoaded&&SceneManager.sceneCount==1,"Open formal Level03 alone.");Require(Node(ModelScene)!=null,"Existing rev3 adult model required.");return s;}
        static Transform Node(string path){var first=path.Split('/')[0];var root=SceneManager.GetActiveScene().GetRootGameObjects().Single(g=>g.name==first).transform;var t=path.Length==first.Length?root:root.Find(path.Substring(first.Length+1));Require(t!=null,"Missing "+path);return t;}
        static string PathOf(Transform t)
        {
            Transform[] same=t.parent==null?t.gameObject.scene.GetRootGameObjects().Where(g=>g.name==t.name).Select(g=>g.transform).ToArray():t.parent.Cast<Transform>().Where(x=>x.name==t.name).ToArray();
            string part=t.name+(same.Length>1?"#"+Array.IndexOf(same,t):"");return t.parent==null?part:PathOf(t.parent)+"/"+part;
        }
        static string Relative(string p)=>Path.GetFullPath(p).Substring(Path.GetFullPath(Directory.GetParent(Application.dataPath).FullName).Length+1).Replace('\\','/');
        static string Abs(string p)=>Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName,p));
        static JObject Json(string p){Require(File.Exists(Abs(p)),"Missing "+p);return JObject.Parse(File.ReadAllText(Abs(p)));}
        static string Hash(string p){using(var sha=SHA256.Create())using(var f=File.OpenRead(Abs(p)))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
        static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}
