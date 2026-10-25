using System; using System.Linq; using System.Collections.Generic; public static class PendingEveningArtSync { public static object Execute() {
// Native Unity execute_code METHOD BODY. Final reviewed handoff, 32 additions / 14 removals.
// Run only after root has copied/imported the exact reviewed static FBX, suitcase FBX and layout.
// This does NOT copy source files, install the new drawer, write any .mat, or save the scene.
string staticSha="bf411101c38a7fe428db9b4a6efff250244b70f51deb44257eb8a4bd1d65ab73", suitcaseSha="4a0c043abcf74d24a5cf26eddb7304c26aa5f22d4f49d3c6bd5cbc6a8243cd97", layoutSha="8bd92787d4c3f0e88e4a31775f8d07b6b629cf9e76e94c8da4510ca77a3b1802";
string art="Assets/_MirrorOfLife/Art/StudentRoom", prefabPath="Assets/_MirrorOfLife/Prefabs/Rooms/Student/PF_StudentRoom_Static.prefab";
string evidence="E:/Portfolio4/Documentation/Verification/StudentRoomEvening_20261023";
System.Action<bool,string> require=(ok,msg)=>{if(!ok)throw new System.InvalidOperationException(msg);};
System.Func<string,string> sha=path=>{using(var h=System.Security.Cryptography.SHA256.Create())return System.BitConverter.ToString(h.ComputeHash(System.IO.File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();};
require(staticSha.Length==64 && suitcaseSha.Length==64 && layoutSha.Length==64,"Insert the final reviewed SHA256 values first.");
require(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode && !UnityEditor.EditorApplication.isCompiling && !UnityEditor.EditorApplication.isUpdating,"Use idle Edit Mode.");
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
require(scene.path=="Assets/_MirrorOfLife/Scenes/Prototype/Level02.unity" && scene.isLoaded,"Formal Level02 must be active.");
require(sha(art+"/Models/StudentRoom_Static.fbx")==staticSha && sha(art+"/Models/Pickup_suitcase.fbx")==suitcaseSha && sha(art+"/Room_Layout.json")==layoutSha,"Imported files differ from final reviewed handoff.");
var before=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(evidence+"/BeforeContentsRevision/Unity_Baseline.json"));
string handoffPath="E:/Portfolio4/Documentation/Verification/StudentRoomAdditions_20261023/Export_Handoff.json";
require(sha(handoffPath)=="061215a7b32be6eb913367e2653fb2316b0999958b942845d48ecc4185dc14f2","Reviewed handoff changed.");
var handoff=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(handoffPath));
var newLayoutJson=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(art+"/Room_Layout.json"));
var oldRows=before["layout"]["objects"].ToDictionary(o=>(string)o["sourceName"]);
var newRows=newLayoutJson["objects"].ToDictionary(o=>(string)o["sourceName"]);
var handoffAdded=handoff["addedStaticObjects"].ToDictionary(o=>(string)o["sourceName"]);
var handoffRemoved=handoff["removedStaticObjects"].ToDictionary(o=>(string)o["sourceName"]);
require(oldRows.Count==1490 && newRows.Count==1508 && handoffAdded.Count==32 && handoffRemoved.Count==14,"Unexpected reviewed static counts.");
require(newRows.Keys.Except(oldRows.Keys).OrderBy(n=>n).SequenceEqual(handoffAdded.Keys.OrderBy(n=>n)) && oldRows.Keys.Except(newRows.Keys).OrderBy(n=>n).SequenceEqual(handoffRemoved.Keys.OrderBy(n=>n)),"Static additions/removals differ from reviewed exact lists.");
foreach(var row in newRows){
 if(oldRows.ContainsKey(row.Key))require(Newtonsoft.Json.Linq.JToken.DeepEquals(oldRows[row.Key],row.Value),"Surviving static record changed: "+row.Key);
 else require(Newtonsoft.Json.Linq.JToken.DeepEquals(handoffAdded[row.Key],row.Value),"New static record differs from handoff: "+row.Key);
}
foreach(var row in handoffRemoved)require(Newtonsoft.Json.Linq.JToken.DeepEquals(oldRows[row.Key],row.Value),"Removed record differs from original baseline: "+row.Key);
var oldPickupRows=before["layout"]["pickups"].ToDictionary(p=>(string)p["itemId"]);var newPickupRows=newLayoutJson["pickups"].ToDictionary(p=>(string)p["itemId"]);
var changedPickupRows=handoff["pickupChanges"].ToDictionary(p=>(string)p["itemId"]);
require(oldPickupRows.Count==7 && newPickupRows.Count==7 && oldPickupRows.Keys.OrderBy(n=>n).SequenceEqual(newPickupRows.Keys.OrderBy(n=>n)) && changedPickupRows.Keys.OrderBy(n=>n).SequenceEqual(new[]{"lighter","suitcase"}),"Unexpected pickup identity or changed manifest set.");
foreach(var row in newPickupRows)require(Newtonsoft.Json.Linq.JToken.DeepEquals(row.Value,changedPickupRows.ContainsKey(row.Key)?changedPickupRows[row.Key]:oldPickupRows[row.Key]),"Pickup manifest differs outside reviewed change: "+row.Key);
var layout=UnityEngine.JsonUtility.FromJson<MirrorOfLife.Editor.StudentRoomModelIntegration.Layout>(System.IO.File.ReadAllText(art+"/Room_Layout.json"));
var oldLayout=UnityEngine.JsonUtility.FromJson<MirrorOfLife.Editor.StudentRoomModelIntegration.Layout>(before["layout"].ToString());
require(layout!=null && layout.schemaVersion==1 && layout.objects!=null && layout.pickups!=null && layout.pickups.Length==7,"Invalid reviewed layout.");
var oldByName=oldLayout.objects.ToDictionary(o=>o.sourceName);var newByName=layout.objects.ToDictionary(o=>o.sourceName);
var added=layout.objects.Where(o=>!oldByName.ContainsKey(o.sourceName)).ToArray();
var removed=oldLayout.objects.Where(o=>!newByName.ContainsKey(o.sourceName)).ToArray();
require(added.Length==32 && removed.Length==14 && added.All(o=>o.defaultVisible && o.collider=="none") && added.Count(o=>o.type=="MESH")==31 && added.Count(o=>o.type=="EMPTY")==1,"Expected 31 visible decorative meshes, one group and no new static collider.");
foreach(var o in layout.objects.Where(o=>oldByName.ContainsKey(o.sourceName)))require(o.exportPath==oldByName[o.sourceName].exportPath,"Unexpected old static hierarchy relocation: "+o.sourceName);
var chairRows=(Newtonsoft.Json.Linq.JArray)handoff["chairMaterialChanges"];
require(chairRows.Count==24,"Expected the reviewed 24 computer-chair material changes.");
foreach(var chairRow in chairRows)require(newByName[(string)chairRow["sourceName"]].exportPath==(string)chairRow["exportPath"],"Computer-chair export path differs from reviewed exact path.");
var suitcaseSpec=layout.pickups.Single(p=>p.itemId=="suitcase");
var oldSuitcaseSpec=oldLayout.pickups.Single(p=>p.itemId=="suitcase");
require(UnityEngine.Vector3.Distance(suitcaseSpec.positionUnity,oldSuitcaseSpec.positionUnity)<.0001f && UnityEngine.Quaternion.Angle(suitcaseSpec.rotationUnity,oldSuitcaseSpec.rotationUnity)<.001f && UnityEngine.Vector3.Distance(suitcaseSpec.scaleUnity,UnityEngine.Vector3.one)<.0001f,"Suitcase root pose must remain unchanged; scale is baked into FBX visual.");
var room=scene.GetRootGameObjects().Single(g=>g.name=="_Room3D").transform;
var staticRoom=room.Find("_StudentRoom_Model/StaticRoom");
require(staticRoom!=null && UnityEditor.PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(staticRoom.gameObject)==prefabPath,"Preserve the existing StaticRoom prefab instance.");
var prop=room.Find("StudentSupplies/SuitcasePickup").GetComponent<MirrorOfLife.LabInteractable>();
var box=prop.GetComponent<UnityEngine.BoxCollider>();var visual=prop.transform.Find("StudentVisual");
require(prop!=null && box!=null && visual!=null && prop.itemId=="suitcase" && prop.kind==MirrorOfLife.InteractionKind.Acquire && prop.ageMask==2,"Original suitcase pickup is not configured as expected.");
require(UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(prop.gameObject).ToString()==(string)before["pickupPersistentIdentity"]["suitcase"]["gameObject"] && UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(prop).ToString()==(string)before["pickupPersistentIdentity"]["suitcase"]["interactable"] && UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(box).ToString()==(string)before["pickupPersistentIdentity"]["suitcase"]["collider"],"Original suitcase persistent identities changed.");
require(UnityEngine.Vector3.Distance(prop.transform.position,suitcaseSpec.positionUnity)<.0001f && UnityEngine.Quaternion.Angle(prop.transform.rotation,suitcaseSpec.rotationUnity)<.001f && UnityEngine.Vector3.Distance(prop.transform.localScale,UnityEngine.Vector3.one)<.0001f && UnityEngine.Vector3.Distance(prop.homePosition,prop.transform.position)<.0001f,"Do not compensate for baked scale by changing pickup root/home pose.");
require(visual.GetComponentsInChildren<UnityEngine.Collider>(true).Length==0 && visual.GetComponentsInChildren<UnityEngine.MonoBehaviour>(true).Length==0 && visual.GetComponentsInChildren<UnityEngine.Camera>(true).Length==0 && visual.GetComponentsInChildren<UnityEngine.Light>(true).Length==0,"Suitcase visual must remain decoration-only.");
System.Func<System.Collections.Generic.IEnumerable<UnityEngine.MeshFilter>,UnityEngine.Matrix4x4,UnityEngine.Bounds> geometry=(filters,worldToTarget)=>{
 bool first=true;var result=new UnityEngine.Bounds();foreach(var filter in filters){require(filter!=null && filter.sharedMesh!=null && filter.sharedMesh.isReadable,"Readable mesh required.");var matrix=worldToTarget*filter.transform.localToWorldMatrix;foreach(var vertex in filter.sharedMesh.vertices){var point=matrix.MultiplyPoint3x4(vertex);if(first){result=new UnityEngine.Bounds(point,UnityEngine.Vector3.zero);first=false;}else result.Encapsulate(point);}}require(!first,"Empty geometry.");return result;
};
var suitcaseBounds=geometry(visual.GetComponentsInChildren<UnityEngine.MeshFilter>(true),prop.transform.worldToLocalMatrix);
require(UnityEngine.Vector3.Distance(suitcaseBounds.min,suitcaseSpec.localBoundsUnity.minimumUnity)<.002f && UnityEngine.Vector3.Distance(suitcaseBounds.max,suitcaseSpec.localBoundsUnity.maximumUnity)<.002f,"Updated suitcase vertices disagree with reviewed local bounds.");
require(UnityEngine.Vector3.Distance(suitcaseSpec.localBoundsUnity.sizeUnity,oldSuitcaseSpec.localBoundsUnity.sizeUnity*1.2f)<.002f,"Suitcase visual should be exactly 20 percent larger once.");
var oldProp=UnityEditor.EditorJsonUtility.ToJson(prop);var oldPose=UnityEditor.EditorJsonUtility.ToJson(prop.transform);
var materialPaths=UnityEditor.AssetDatabase.FindAssets("t:Material",new[]{art+"/Materials"}).Select(UnityEditor.AssetDatabase.GUIDToAssetPath).ToArray();
var materialHashes=materialPaths.ToDictionary(p=>p,sha);
// The chair introduces RubberCharcoal/RubberEdge to STATIC FBX; new decorations
// may use other already-existing .mats. Only fill missing external mappings.
var importer=UnityEditor.AssetImporter.GetAtPath(art+"/Models/StudentRoom_Static.fbx") as UnityEditor.ModelImporter;
require(importer!=null,"Missing static importer.");var remaps=importer.GetExternalObjectMap();int remapCount=0;
var sourceStatic=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(art+"/Models/StudentRoom_Static.fbx");require(sourceStatic!=null,"Missing imported static FBX.");
var sourceMaterials=sourceStatic.GetComponentsInChildren<UnityEngine.Renderer>(true).SelectMany(r=>r.sharedMaterials).ToArray();require(sourceMaterials.All(m=>m!=null),"Null imported source material.");
foreach(var name in sourceMaterials.Select(m=>m.name).Distinct()){
 var key=new UnityEditor.AssetImporter.SourceAssetIdentifier(typeof(UnityEngine.Material),name);UnityEngine.Object mapped;
 if(remaps.TryGetValue(key,out mapped)){require(mapped is UnityEngine.Material,"Broken existing source material mapping: "+name);continue;}
 var mat=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(art+"/Materials/"+name+".mat");require(mat!=null,"Missing existing material; do not auto-generate or overwrite: "+name);importer.AddRemap(key,mat);remapCount++;
}
if(remapCount>0)importer.SaveAndReimport();
var prefab=UnityEditor.PrefabUtility.LoadPrefabContents(prefabPath);int addedRenderers=0,addedColliders=0;
try{
 var model=prefab.transform.Find("Model");require(model!=null,"Missing nested static Model.");
 var oldRenderers=oldLayout.objects.Where(o=>newByName.ContainsKey(o.sourceName)).Select(o=>model.Find(o.exportPath)).Where(t=>t!=null).Select(t=>t.GetComponent<UnityEngine.Renderer>()).Where(r=>r!=null).Distinct().ToDictionary(r=>r,r=>UnityEditor.EditorJsonUtility.ToJson(r));
 var oldColliders=oldLayout.objects.Where(o=>newByName.ContainsKey(o.sourceName)).Select(o=>model.Find(o.exportPath)).Where(t=>t!=null).SelectMany(t=>t.GetComponents<UnityEngine.Collider>()).ToDictionary(c=>c,c=>UnityEditor.EditorJsonUtility.ToJson(c));
 var roof=model.Find(newByName[layout.optionalRoofSourceName].exportPath).GetComponent<UnityEngine.Renderer>();
 var roofMaterial=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(art+"/Materials/M_Student_CeilingMatte.mat");
 require(roof!=null && roof.sharedMaterials.Length==1 && roof.sharedMaterial==roofMaterial,"Ceiling matte override was lost on source import.");
 var monitor=model.Find(newByName["StudentV7_Monitor_MirrorFeed"].exportPath);
 require(monitor!=null && monitor.GetComponent<MirrorOfLife.MirrorFeedMonitor>()!=null && monitor.GetComponent<UnityEngine.Renderer>().sharedMaterial==UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(art+"/Materials/M_Student_MonitorMirrorFeed.mat"),"Monitor material or feed component override was lost on import.");
 var headphones=model.Find(newByName["StudentV8_ComputerDesk_Headphones"].exportPath);
 require(headphones!=null && headphones.GetComponent<UnityEngine.Renderer>().renderingLayerMask==5,"Existing headphone lighting override was lost.");
 foreach(var row in chairRows){var name=(string)row["sourceName"];var r=model.Find(newByName[name].exportPath).GetComponent<UnityEngine.Renderer>();require(r!=null,"Missing chair renderer "+name);foreach(var slot in row["materialSlots"]){int i=(int)slot["slot"];var expected=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(art+"/Materials/"+(string)slot["new"]+".mat");require(expected!=null && r.sharedMaterials.Length>i && r.sharedMaterials[i]==expected,"Chair material did not propagate; review only this existing slot override: "+name);}}
 foreach(var spec in removed)require(model.Find(spec.exportPath)==null,"Removed static object still exists: "+spec.sourceName);
 foreach(var spec in added){
  var t=model.Find(spec.exportPath);require(t!=null,"Missing new static object "+spec.exportPath);require(t.GetComponents<UnityEngine.MonoBehaviour>().Length==0 && t.GetComponents<UnityEngine.Rigidbody>().Length==0,"Unexpected gameplay on new decoration.");
  t.gameObject.layer=prefab.layer;t.gameObject.SetActive(spec.defaultVisible);
  UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
  if(spec.type!="MESH")continue;var filter=t.GetComponent<UnityEngine.MeshFilter>();var renderer=t.GetComponent<UnityEngine.MeshRenderer>();require(filter!=null && renderer!=null,"Missing new decorative mesh/renderer.");
  var b=geometry(new[]{filter},UnityEngine.Matrix4x4.identity);require(UnityEngine.Vector3.Distance(b.min,spec.boundsUnity.minimumUnity)<.003f && UnityEngine.Vector3.Distance(b.max,spec.boundsUnity.maximumUnity)<.003f,"New decoration geometry mismatch "+spec.sourceName);
  renderer.renderingLayerMask=5;UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
  addedRenderers++;require(t.GetComponents<UnityEngine.Collider>().Length==0,"New decoration already has unexpected collider; review before retry.");
  if(!spec.defaultVisible || spec.collider=="none")continue;
  if(spec.collider=="mesh"){var c=t.gameObject.AddComponent<UnityEngine.MeshCollider>();c.sharedMesh=filter.sharedMesh;c.convex=false;addedColliders++;}
  else if(spec.collider=="box"){var c=t.gameObject.AddComponent<UnityEngine.BoxCollider>();c.center=filter.sharedMesh.bounds.center;c.size=filter.sharedMesh.bounds.size;addedColliders++;}
  else require(false,"Unknown new collider policy "+spec.collider);
 }
 require(oldRenderers.All(p=>p.Value==UnityEditor.EditorJsonUtility.ToJson(p.Key)) && oldColliders.All(p=>p.Value==UnityEditor.EditorJsonUtility.ToJson(p.Key)),"Existing prefab renderer/collider override changed.");
 require(UnityEditor.PrefabUtility.SaveAsPrefabAsset(prefab,prefabPath)!=null,"Static prefab save failed.");
}finally{UnityEditor.PrefabUtility.UnloadPrefabContents(prefab);}
// Preserve the same functional root and visual; only the solid pickup envelope grows.
UnityEditor.Undo.RecordObject(box,"Fit existing suitcase collider to larger visual");box.center=suitcaseBounds.center;box.size=suitcaseBounds.size;UnityEditor.EditorUtility.SetDirty(box);
if(UnityEditor.PrefabUtility.IsPartOfPrefabInstance(box))UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(box);
UnityEngine.Physics.SyncTransforms();
require(oldProp==UnityEditor.EditorJsonUtility.ToJson(prop) && oldPose==UnityEditor.EditorJsonUtility.ToJson(prop.transform),"Suitcase identity/configuration/pose changed.");
require(materialHashes.All(p=>sha(p.Key)==p.Value),"An existing material asset changed.");
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
return Newtonsoft.Json.JsonConvert.SerializeObject(new{success=true,sceneSaved=false,remapsAdded=remapCount,staticAdded=added.Select(o=>o.sourceName).ToArray(),staticRemoved=removed.Select(o=>o.sourceName).ToArray(),addedRenderers,addedColliders,chairMeshesVerified=chairRows.Count,suitcaseColliderCenter=new[]{box.center.x,box.center.y,box.center.z},suitcaseColliderSize=new[]{box.size.x,box.size.y,box.size.z},suitcaseIdentityPreserved=true,materialsRewritten=0});

} }