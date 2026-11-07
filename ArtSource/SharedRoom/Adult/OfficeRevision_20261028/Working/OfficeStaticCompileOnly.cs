public static class OfficeStaticCompileOnly { public static object Run() {
// C#6 execute_code BODY. Reviewed helper proposal, NOT executed by its author.
// Root must have its fresh complete Level03 backup/protected snapshot before running.
// This only edits the original static prefab and its original active scene instance.
// No scene save, broad SaveAssets, asset imports, old builders, gameplay, pickup,
// animation, camera, lighting, mirror-surface, 2D or runtime changes.
var art="Assets/_MirrorOfLife/Art/AdultRoom";
var next=art+"/OfficeRevision_20261028";
var prefabPath="Assets/_MirrorOfLife/Prefabs/Rooms/Adult/PF_AdultRoom_Static.prefab";
var evidence="ArtSource/SharedRoom/Adult/OfficeRevision_20261028/QA/Unity_StaticSync.json";
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
System.Action<bool,string> need=(ok,msg)=>{if(!ok)throw new System.InvalidOperationException(msg);};
need(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode&&!UnityEditor.EditorApplication.isCompiling&&!UnityEditor.EditorApplication.isUpdating,"Require settled Edit Mode.");
need(scene.path=="Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity"&&UnityEngine.SceneManagement.SceneManager.sceneCount==1,"Formal Level03 alone required.");
var old=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(art+"/Room_Layout.json"));
var plan=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(next+"/Room_Layout.json"));
need((int)old["revision"]==8&&(int)plan["revision"]==9,"Expected installed rev8 and separate rev9 layouts.");
var oldByName=System.Linq.Enumerable.ToDictionary(old["objects"],v=>(string)v["sourceName"],v=>v,System.StringComparer.Ordinal);
var newByName=System.Linq.Enumerable.ToDictionary(plan["objects"],v=>(string)v["sourceName"],v=>v,System.StringComparer.Ordinal);
var newByPath=System.Linq.Enumerable.ToDictionary(plan["objects"],v=>(string)v["exportPath"],v=>v,System.StringComparer.Ordinal);
var kept=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Intersect(oldByName.Keys,newByName.Keys,System.StringComparer.Ordinal));
var added=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Except(newByName.Keys,oldByName.Keys,System.StringComparer.Ordinal));
var retired=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Except(oldByName.Keys,newByName.Keys,System.StringComparer.Ordinal));
need(oldByName.Count==943&&newByName.Count==1147&&kept.Length==809&&added.Length==338&&retired.Length==134,"Unexpected reviewed static topology delta.");
need(System.Linq.Enumerable.Count(plan["objects"],v=>(string)v["type"]=="MESH")==1106&&System.Linq.Enumerable.Count(plan["objects"],v=>(string)v["collider"]=="mesh")==103,"Unexpected reviewed new mesh/collider policy count.");
foreach(var n in kept){need((string)oldByName[n]["exportPath"]==(string)newByName[n]["exportPath"],"Retained path changed: "+n);need((string)oldByName[n]["type"]==(string)newByName[n]["type"]&&(string)oldByName[n]["collider"]==(string)newByName[n]["collider"],"Retained component/collider policy changed: "+n);}
var declaredRemoved=System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Select(plan["removedSourceNames"],v=>(string)v),x=>x);
need(System.Linq.Enumerable.SequenceEqual(System.Linq.Enumerable.OrderBy(retired,x=>x),declaredRemoved),"Retired nodes must exactly match explicit source removal list.");
var source=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(next+"/Models/AdultRoom_Static.fbx");need(source!=null,"Import/remap new FBX before static sync.");
System.Func<UnityEngine.Transform,string> pathOf=t=>{var a=new System.Collections.Generic.List<string>();for(var p=t;p!=null;p=p.parent)a.Add(p.name);a.Reverse();return string.Join("/",a.ToArray());};
var all=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.SelectMany(scene.GetRootGameObjects(),g=>g.GetComponentsInChildren<UnityEngine.Transform>(true)));
var activeWrapper=System.Linq.Enumerable.Single(all,t=>pathOf(t)=="_Room3D/_AdultRoom_Model/StaticRoom");
var activeModel=activeWrapper.Find("Model");need(activeModel!=null,"Original active Model missing.");
System.Func<UnityEngine.Transform,System.Collections.Generic.Dictionary<string,UnityEngine.Transform>> index=r=>System.Linq.Enumerable.ToDictionary(System.Linq.Enumerable.Where(r.GetComponentsInChildren<UnityEngine.Transform>(true),t=>t!=r),t=>UnityEditor.AnimationUtility.CalculateTransformPath(t,r),t=>t,System.StringComparer.Ordinal);
var incoming=index(source.transform);
need(incoming.Count==newByName.Count+1&&incoming.ContainsKey("AssetRoot"),"Unexpected imported intermediary hierarchy.");
foreach(var p in newByPath.Keys)need(incoming.ContainsKey(p),"Missing declared import path: "+p);
System.Func<UnityEngine.Vector3,Newtonsoft.Json.Linq.JObject> vjson=v=>new Newtonsoft.Json.Linq.JObject{["x"]=v.x,["y"]=v.y,["z"]=v.z};
System.Func<UnityEngine.Quaternion,Newtonsoft.Json.Linq.JObject> qjson=q=>new Newtonsoft.Json.Linq.JObject{["x"]=q.x,["y"]=q.y,["z"]=q.z,["w"]=q.w};
System.Func<UnityEngine.Vector3,UnityEngine.Vector3,bool> near=(a,b)=>(a-b).sqrMagnitude<1e-10f;
System.Func<Newtonsoft.Json.Linq.JToken,UnityEngine.Vector3> vec=v=>new UnityEngine.Vector3((float)v["x"],(float)v["y"],(float)v["z"]);
System.Func<UnityEngine.Object,string> assetId=o=>{if(o==null)return "null";string g;long id;if(UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out g,out id))return g+":"+id;return UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(o).ToString();};
System.Func<UnityEngine.Object,string[]> sourceChain=o=>{var list=new System.Collections.Generic.List<string>();var cursor=o;for(int i=0;i<12;i++){var n=UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(cursor);if(n==null||n==cursor)break;list.Add(UnityEditor.AssetDatabase.GetAssetPath(n)+"#"+assetId(n));cursor=n;}return list.ToArray();};
System.Action<UnityEngine.Object,bool> record=(o,undo)=>{if(undo)UnityEditor.Undo.RecordObject(o,"Adult rev9 static sync");};
System.Action<UnityEngine.Object> dirty=o=>{UnityEditor.EditorUtility.SetDirty(o);if(UnityEditor.PrefabUtility.IsPartOfPrefabInstance(o))UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(o);};
System.Func<UnityEngine.MeshFilter,UnityEngine.Matrix4x4,UnityEngine.Bounds> bounds=(f,space)=>{need(f!=null&&f.sharedMesh!=null&&f.sharedMesh.isReadable,"Readable mesh required: "+(f==null?"missing":f.name));var m=space*f.transform.localToWorldMatrix;bool first=true;var b=new UnityEngine.Bounds();foreach(var v in f.sharedMesh.vertices){var p=m.MultiplyPoint3x4(v);if(first){b=new UnityEngine.Bounds(p,UnityEngine.Vector3.zero);first=false;}else b.Encapsulate(p);}need(!first,"Empty geometry.");return b;};
System.Func<UnityEngine.Bounds,Newtonsoft.Json.Linq.JToken,float> error=(b,s)=>UnityEngine.Mathf.Max(UnityEngine.Vector3.Distance(b.min,vec(s["minimumUnity"])),UnityEngine.Vector3.Distance(b.max,vec(s["maximumUnity"])));
// Verify the incoming meshes/materials and all true canonical bounds BEFORE mutation.
float importMaxError=0;
foreach(var spec in plan["objects"]){var t=incoming[(string)spec["exportPath"]];var mf=t.GetComponent<UnityEngine.MeshFilter>();var mr=t.GetComponent<UnityEngine.MeshRenderer>();
    need(System.Linq.Enumerable.All(t.GetComponents<UnityEngine.Component>(),c=>c!=null&&(c is UnityEngine.Transform||c is UnityEngine.MeshFilter||c is UnityEngine.MeshRenderer)),"Incoming source is not pure static visual: "+t.name);
    if((string)spec["type"]=="EMPTY"){need(mf==null&&mr==null,"Unexpected mesh on EMPTY.");continue;}
    need(mf!=null&&mr!=null&&mf.sharedMesh!=null&&mf.sharedMesh.isReadable,"Missing imported mesh/renderer: "+t.name);
    need(mr.sharedMaterials.Length>0&&System.Linq.Enumerable.All(mr.sharedMaterials,m=>m!=null&&UnityEditor.AssetDatabase.GetAssetPath(m).StartsWith(next+"/Materials/",System.StringComparison.Ordinal)),"Incoming material escaped prepared rev9 Adult-only materials: "+t.name);
    float e=error(bounds(mf,UnityEngine.Matrix4x4.identity),spec["boundsUnity"]);importMaxError=UnityEngine.Mathf.Max(importMaxError,e);need(e<.004f,"Incoming true bounds mismatch: "+(string)spec["sourceName"]+" error="+e);
}
System.Action<UnityEngine.Transform> preflight=model=>{
    need(near(model.localPosition,UnityEngine.Vector3.zero)&&near(model.localScale,UnityEngine.Vector3.one)&&UnityEngine.Quaternion.Angle(model.localRotation,UnityEngine.Quaternion.identity)<.001f,"Existing Model wrapper must remain identity.");
    var chain=sourceChain(model.gameObject);need(chain.Length>0&&chain[chain.Length-1].StartsWith(art+"/Models/AdultRoom_Static.fbx#",System.StringComparison.Ordinal),"Original nested prefab source chain must terminate at old static FBX.");
    var map=index(model);need(map.ContainsKey("AssetRoot"),"Original AssetRoot absent.");
    foreach(var pair in oldByName){var p=(string)pair.Value["exportPath"];need(map.ContainsKey(p),"Original static object missing: "+p);var t=map[p];
        need(System.Linq.Enumerable.All(t.GetComponents<UnityEngine.Component>(),c=>c!=null&&(c is UnityEngine.Transform||c is UnityEngine.MeshFilter||c is UnityEngine.MeshRenderer||c is UnityEngine.MeshCollider)),"Existing static or retired node has unreviewed component: "+p);
        bool mesh=(string)pair.Value["type"]=="MESH";need((t.GetComponent<UnityEngine.MeshFilter>()!=null)==mesh&&(t.GetComponent<UnityEngine.MeshRenderer>()!=null)==mesh,"Original mesh topology mismatch: "+p);
        var cs=t.GetComponents<UnityEngine.Collider>();need(cs.Length==((string)pair.Value["collider"]=="mesh"?1:0)&&System.Linq.Enumerable.All(cs,c=>c is UnityEngine.MeshCollider),"Original collider count/type mismatch: "+p);
    }
    foreach(var n in added){var p=(string)newByName[n]["exportPath"];need(!map.ContainsKey(p),"New path already present: transaction is not an untouched baseline: "+p);}
    foreach(var p in map.Keys)need(p=="AssetRoot"||System.Linq.Enumerable.Any(oldByName.Values,s=>(string)s["exportPath"]==p),"Unmanifested original static object: "+p);
};
System.Func<UnityEngine.Transform,Newtonsoft.Json.Linq.JObject> capture=model=>{var result=new Newtonsoft.Json.Linq.JObject();foreach(var pair in index(model)){var t=pair.Value;var f=t.GetComponent<UnityEngine.MeshFilter>();var r=t.GetComponent<UnityEngine.MeshRenderer>();var cs=t.GetComponents<UnityEngine.MeshCollider>();
    result[pair.Key]=new Newtonsoft.Json.Linq.JObject{["id"]=assetId(t),["gameObjectId"]=assetId(t.gameObject),["parent"]=t.parent==model?"":UnityEditor.AnimationUtility.CalculateTransformPath(t.parent,model),["position"]=vjson(t.localPosition),["rotation"]=qjson(t.localRotation),["scale"]=vjson(t.localScale),["active"]=t.gameObject.activeSelf,["layer"]=t.gameObject.layer,["mesh"]=f==null?"none":assetId(f.sharedMesh),["filterId"]=f==null?"none":assetId(f),["rendererId"]=r==null?"none":assetId(r),["rendererEnabled"]=r!=null&&r.enabled,["renderingLayer"]=r==null?0:r.renderingLayerMask,["materials"]=new Newtonsoft.Json.Linq.JArray(r==null?new string[0]:System.Linq.Enumerable.Select(r.sharedMaterials,m=>assetId(m))),["colliders"]=new Newtonsoft.Json.Linq.JArray(System.Linq.Enumerable.Select(cs,c=>new Newtonsoft.Json.Linq.JObject{["id"]=assetId(c),["mesh"]=assetId(c.sharedMesh),["enabled"]=c.enabled,["convex"]=c.convex,["trigger"]=c.isTrigger}))};}return result;};
var prefabAsset=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(prefabPath);need(prefabAsset!=null,"Original static prefab missing.");
var prefabGuid=UnityEditor.AssetDatabase.AssetPathToGUID(prefabPath);need(prefabGuid=="53d6c0084686ae449bde3ccb65181d53","Unexpected original static prefab GUID.");
var persistentBefore=capture(prefabAsset.transform.Find("Model"));
var prefabChainBefore=sourceChain(prefabAsset.transform.Find("Model").gameObject);var sceneChainBefore=sourceChain(activeModel.gameObject);
preflight(activeModel);var activeBefore=capture(activeModel);
var staged=UnityEditor.PrefabUtility.LoadPrefabContents(prefabPath);
try{preflight(staged.transform.Find("Model"));}catch{UnityEditor.PrefabUtility.UnloadPrefabContents(staged);throw;}
var prefabBytes=System.IO.File.ReadAllBytes(prefabPath);var metaBytes=System.IO.File.ReadAllBytes(prefabPath+".meta");
var report=new Newtonsoft.Json.Linq.JObject{["utc"]=System.DateTime.UtcNow.ToString("O"),["importMaxBoundsError"]=importMaxError,["retiredSourceNames"]=new Newtonsoft.Json.Linq.JArray(retired),["addedSourceNames"]=new Newtonsoft.Json.Linq.JArray(added),["sceneBefore"]=activeBefore,["prefabBefore"]=persistentBefore};
var ordered=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.ThenBy(System.Linq.Enumerable.OrderBy(incoming,p=>p.Key.Split('/').Length),p=>p.Key,System.StringComparer.Ordinal));
System.Func<UnityEngine.Transform,bool,Newtonsoft.Json.Linq.JObject> apply=(model,undo)=>{
    var map=index(model);int made=0;int layer=System.Linq.Enumerable.First(System.Linq.Enumerable.OrderByDescending(System.Linq.Enumerable.GroupBy(model.GetComponentsInChildren<UnityEngine.MeshFilter>(true),f=>f.gameObject.layer),g=>System.Linq.Enumerable.Count(g))).Key;
    foreach(var pair in ordered){string path=pair.Key;var src=pair.Value;UnityEngine.Transform dst;bool isNew=!map.TryGetValue(path,out dst);
        if(isNew){need(newByPath.ContainsKey(path)&&System.Linq.Enumerable.Contains(added,(string)newByPath[path]["sourceName"]),"Undeclared addition: "+path);int slash=path.LastIndexOf('/');string pp=slash<0?"":path.Substring(0,slash);var parent=pp.Length==0?model:map[pp];
            var go=new UnityEngine.GameObject(src.name);if(undo)UnityEditor.Undo.RegisterCreatedObjectUndo(go,"Add adult static furniture detail");go.transform.SetParent(parent,false);go.layer=layer;dst=go.transform;map.Add(path,dst);made++;
        }
        record(dst,undo);dst.localPosition=src.localPosition;dst.localRotation=src.localRotation;dst.localScale=src.localScale;dirty(dst);
        var sf=src.GetComponent<UnityEngine.MeshFilter>();if(sf==null)continue;
        var f=dst.GetComponent<UnityEngine.MeshFilter>();var r=dst.GetComponent<UnityEngine.MeshRenderer>();
        if(isNew){f=undo?UnityEditor.Undo.AddComponent<UnityEngine.MeshFilter>(dst.gameObject):dst.gameObject.AddComponent<UnityEngine.MeshFilter>();r=undo?UnityEditor.Undo.AddComponent<UnityEngine.MeshRenderer>(dst.gameObject):dst.gameObject.AddComponent<UnityEngine.MeshRenderer>();dst.gameObject.SetActive((bool)newByPath[path]["defaultVisible"]);}
        need(f!=null&&r!=null,"Missing original static geometry components: "+path);record(f,undo);f.sharedMesh=sf.sharedMesh;dirty(f);
        var sr=src.GetComponent<UnityEngine.MeshRenderer>();record(r,undo);r.sharedMaterials=sr.sharedMaterials;r.renderingLayerMask|=4u;dirty(r); // Existing enabled flags deliberately retained.
        var cs=dst.GetComponents<UnityEngine.MeshCollider>();bool want=(string)newByPath[path]["collider"]=="mesh";
        if(want&&cs.Length==0){need(isNew,"Cannot invent a collider on a retained node.");var mc=undo?UnityEditor.Undo.AddComponent<UnityEngine.MeshCollider>(dst.gameObject):dst.gameObject.AddComponent<UnityEngine.MeshCollider>();mc.convex=false;mc.isTrigger=false;cs=new[]{mc};}
        need(cs.Length==(want?1:0),"Unexpected collider policy at "+path);foreach(var c in cs){record(c,undo);c.sharedMesh=sf.sharedMesh;dirty(c);}
    }
    foreach(var n in retired){var t=map[(string)oldByName[n]["exportPath"]];var r=t.GetComponent<UnityEngine.MeshRenderer>();if(r!=null){record(r,undo);r.enabled=false;dirty(r);}foreach(var c in t.GetComponents<UnityEngine.MeshCollider>()){record(c,undo);c.enabled=false;dirty(c);}}
    float maximum=0;var geometries=new Newtonsoft.Json.Linq.JArray();int solidCount=0;
    foreach(var spec in plan["objects"]){string p=(string)spec["exportPath"];var t=map[p];if((string)spec["type"]!="MESH")continue;var f=t.GetComponent<UnityEngine.MeshFilter>();var b=bounds(f,model.parent.worldToLocalMatrix);float e=error(b,spec["boundsUnity"]);maximum=UnityEngine.Mathf.Max(maximum,e);need(e<.004f,"Updated actual bounds differ: "+p+" error="+e);var sr=incoming[p].GetComponent<UnityEngine.MeshRenderer>();var ar=t.GetComponent<UnityEngine.MeshRenderer>();need(System.Linq.Enumerable.SequenceEqual(ar.sharedMaterials,sr.sharedMaterials),"Actual imported material-slot binding changed.");if((string)spec["collider"]=="mesh"){var c=t.GetComponent<UnityEngine.MeshCollider>();need(c!=null&&c.sharedMesh==f.sharedMesh&&!c.convex&&!c.isTrigger,"Collider binding invalid: "+p);solidCount++;}geometries.Add(new Newtonsoft.Json.Linq.JObject{["sourceName"]=(string)spec["sourceName"],["boundsMin"]=vjson(b.min),["boundsMax"]=vjson(b.max),["error"]=e});}
    need(geometries.Count==1106&&solidCount==103,"Final geometry/policy count incorrect.");
    return new Newtonsoft.Json.Linq.JObject{["createdThisPass"]=made,["newMeshCount"]=geometries.Count,["policyMeshColliders"]=solidCount,["maxBoundsError"]=maximum,["newNodeLayer"]=layer,["geometry"]=geometries};
};
UnityEditor.Undo.IncrementCurrentGroup();int undoGroup=UnityEditor.Undo.GetCurrentGroup();UnityEditor.Undo.SetCurrentGroupName("Adult rev9 static visuals only");
bool prefabSaved=false;bool stagedLoaded=true;
try{
    report["prefabApply"]=apply(staged.transform.Find("Model"),false);prefabSaved=true;need(UnityEditor.PrefabUtility.SaveAsPrefabAsset(staged,prefabPath)!=null,"Cannot save original static prefab.");
    UnityEditor.PrefabUtility.UnloadPrefabContents(staged);stagedLoaded=false;
    // Prefab changes can propagate the new nodes to the scene. Reindex inside apply,
    // update inherited/overridden existing geometry in place, never add duplicates.
    report["sceneApply"]=apply(activeModel,true);
    var persistentAfter=capture(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(prefabPath).transform.Find("Model"));var activeAfter=capture(activeModel);
    foreach(var p in persistentBefore.Properties())foreach(var field in new[]{"id","gameObjectId","parent","filterId","rendererId"})need(Newtonsoft.Json.Linq.JToken.DeepEquals(p.Value[field],persistentAfter[p.Name][field]),"Original prefab identity/parent changed: "+p.Name+"/"+field);
    foreach(var p in activeBefore.Properties())foreach(var field in new[]{"id","gameObjectId","parent","filterId","rendererId","active","layer"})need(Newtonsoft.Json.Linq.JToken.DeepEquals(p.Value[field],activeAfter[p.Name][field]),"Original scene identity/parent/active/layer changed: "+p.Name+"/"+field);
    foreach(var n in kept){string p=(string)newByName[n]["exportPath"];need(Newtonsoft.Json.Linq.JToken.DeepEquals(activeBefore[p]["rendererEnabled"],activeAfter[p]["rendererEnabled"]),"Existing renderer enabled state changed: "+p);var beforeCs=(Newtonsoft.Json.Linq.JArray)activeBefore[p]["colliders"];var afterCs=(Newtonsoft.Json.Linq.JArray)activeAfter[p]["colliders"];need(beforeCs.Count==afterCs.Count,"Original collider count changed.");for(int i=0;i<beforeCs.Count;i++)foreach(var f in new[]{"id","enabled","convex","trigger"})need(Newtonsoft.Json.Linq.JToken.DeepEquals(beforeCs[i][f],afterCs[i][f]),"Original collider identity/flags changed: "+p);}
    need(UnityEditor.AssetDatabase.AssetPathToGUID(prefabPath)==prefabGuid&&System.Linq.Enumerable.SequenceEqual(System.IO.File.ReadAllBytes(prefabPath+".meta"),metaBytes),"Original prefab GUID/meta changed.");
    need(System.Linq.Enumerable.SequenceEqual(sourceChain(activeModel.gameObject),sceneChainBefore),"Original active nested prefab source chain changed.");
    need(System.Linq.Enumerable.SequenceEqual(sourceChain(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(prefabPath).transform.Find("Model").gameObject),prefabChainBefore),"Original saved nested prefab source chain changed.");
    report["preservedSceneSourceChain"]=new Newtonsoft.Json.Linq.JArray(sceneChainBefore);report["preservedPrefabSourceChain"]=new Newtonsoft.Json.Linq.JArray(prefabChainBefore);
    report["sceneAfter"]=activeAfter;report["prefabAfter"]=persistentAfter;report["passed"]=true;report["sceneSaved"]=false;
    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(evidence));System.IO.File.WriteAllText(evidence,report.ToString());
    UnityEngine.Physics.SyncTransforms();UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);UnityEditor.Undo.CollapseUndoOperations(undoGroup);
    return "PASS: original static prefab/model retained; 809 nodes updated,338 new source nodes,134 retired render/collider nodes disabled.1106 mesh bounds within4mm;103 declared mesh solids. Scene UNSAVED. Report: "+evidence;
}catch(System.Exception e){
    if(stagedLoaded)UnityEditor.PrefabUtility.UnloadPrefabContents(staged);
    UnityEditor.Undo.RevertAllDownToGroup(undoGroup);
    if(prefabSaved){System.IO.File.WriteAllBytes(prefabPath,prefabBytes);System.IO.File.WriteAllBytes(prefabPath+".meta",metaBytes);UnityEditor.AssetDatabase.ImportAsset(prefabPath,UnityEditor.ImportAssetOptions.ForceSynchronousImport|UnityEditor.ImportAssetOptions.ForceUpdate);}
    report["passed"]=false;report["error"]=e.ToString();System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(evidence));System.IO.File.WriteAllText(evidence,report.ToString());throw;
}

} }