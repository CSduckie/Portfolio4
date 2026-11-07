public static class ElderHomeQA { public static string Run() {
// C# 6 execute_code METHOD BODY. Read-only Unity QA; writes only a JSON receipt.
// Run after integration and an editor update. No save/render/scene/asset mutation.
string project=System.IO.Directory.GetParent(UnityEngine.Application.dataPath).FullName;
string source=System.IO.Path.Combine(project,"ArtSource/SharedRoom/Elder/HomeRevision_20261031/UnityExport");
string doc=System.IO.Path.Combine(project,"Documentation/Verification/ElderHomeRevision_20261031");
string art="Assets/_MirrorOfLife/Art/ElderRoom/HomeRevision_20261031";
string scenePath="Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity";
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();bool dirtyBefore=scene.isDirty;
System.Func<string,string> hash=p=>{using(var h=System.Security.Cryptography.SHA256.Create())return System.BitConverter.ToString(h.ComputeHash(System.IO.File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();};
System.Func<Newtonsoft.Json.Linq.JToken,UnityEngine.Vector3> vec=t=>t is Newtonsoft.Json.Linq.JArray?new UnityEngine.Vector3((float)t[0],(float)t[1],(float)t[2]):new UnityEngine.Vector3((float)t["x"],(float)t["y"],(float)t["z"]);
System.Func<UnityEngine.Vector3,Newtonsoft.Json.Linq.JObject> jsonVec=v=>new Newtonsoft.Json.Linq.JObject{["x"]=v.x,["y"]=v.y,["z"]=v.z};
System.Func<UnityEngine.Object,string> stable=o=>UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(o).ToString();
System.Action<bool,string> need=(ok,msg)=>{if(!ok)throw new System.InvalidOperationException(msg);};
var checks=new Newtonsoft.Json.Linq.JArray();var failures=new Newtonsoft.Json.Linq.JArray();
System.Action<string,bool,string> check=(name,ok,detail)=>{checks.Add(new Newtonsoft.Json.Linq.JObject{["name"]=name,["passed"]=ok,["detail"]=detail});if(!ok)failures.Add(name+": "+detail);};
var result=new Newtonsoft.Json.Linq.JObject{["scope"]="Read-only active revision8 model, functional support and furniture size QA",["scene"]=scene.path,["sceneSaved"]=false,["sceneDirtyBefore"]=dirtyBefore};
string savedSceneHash=System.IO.File.Exists(System.IO.Path.Combine(project,scenePath))?hash(System.IO.Path.Combine(project,scenePath)):null;
try{
 need(scene.path==scenePath&&!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode&&!UnityEditor.EditorApplication.isCompiling,"Formal Level04 in settled Edit Mode required");
 var integration=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(doc,"Integration_Receipt.json")));need((bool)integration["passed"],"Integration receipt did not pass");
 var layout=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(source,"Room_Layout.json")));
 var caneData=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(source,"Cane_WorldMesh.json")));
 need((int)layout["revision"]==8&&(bool)layout["fullStaticRoom"],"Revision8 full-room manifest required");
 var rows=(Newtonsoft.Json.Linq.JArray)layout["objects"];
 bool inputsStable=true;foreach(var p in ((Newtonsoft.Json.Linq.JObject)integration["inputSHA256"]).Properties())if(!System.IO.File.Exists(p.Name)||hash(p.Name)!=(string)p.Value)inputsStable=false;
 check("source_package_matches_import",inputsStable,"All four export files compared to integration inputSHA256");
 UnityEngine.Transform room=null;foreach(var r in scene.GetRootGameObjects())if(r.name=="_Room3D")room=r.transform;need(room!=null,"Missing _Room3D");
 var active=room.Find("_ElderRoom_Model");var archive=room.Find("_ElderRoom_Model_ArchiveRev7");need(active!=null&&archive!=null,"Expected new model and retained revision7 archive");
 check("archive_retained_inactive",!archive.gameObject.activeSelf&&!archive.gameObject.activeInHierarchy,"Old model remains in scene, inactive");
 check("new_model_active_identity",active.gameObject.activeInHierarchy&&active.localPosition.sqrMagnitude<1e-10f&&UnityEngine.Quaternion.Angle(active.localRotation,UnityEngine.Quaternion.identity)<.001f&&(active.localScale-UnityEngine.Vector3.one).sqrMagnitude<1e-10f,"New model canonical identity");
 check("new_prefab_reference",UnityEditor.AssetDatabase.GetAssetPath(UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(active.gameObject))==art+"/Prefabs/PF_ElderRoom_Static.prefab","Expected revision8 prefab source");
 var model=active.Find("Model");need(model!=null,"Missing Model child");
 var byName=new System.Collections.Generic.Dictionary<string,UnityEngine.Transform>(System.StringComparer.Ordinal);
 var boundsByName=new System.Collections.Generic.Dictionary<string,UnityEngine.Bounds>(System.StringComparer.Ordinal);
 var failedMeshes=new Newtonsoft.Json.Linq.JArray();float worst=0;string worstName="";int meshCount=0,activeCount=0;
 System.Func<UnityEngine.MeshFilter,UnityEngine.Bounds> worldBounds=f=>{need(f!=null&&f.sharedMesh!=null,"Missing mesh for bounds");var vv=f.sharedMesh.vertices;need(vv.Length>0,"Empty mesh");var bb=new UnityEngine.Bounds(f.transform.TransformPoint(vv[0]),UnityEngine.Vector3.zero);foreach(var v in vv)bb.Encapsulate(f.transform.TransformPoint(v));return bb;};
 foreach(var row in rows){
  string name=(string)row["sourceName"],path=(string)row["exportPath"];var t=model.Find(path);need(t!=null,"Missing exported path: "+path);byName.Add(name,t);if((string)row["type"]!="MESH")continue;
  var f=t.GetComponent<UnityEngine.MeshFilter>();var r=t.GetComponent<UnityEngine.MeshRenderer>();need(f!=null&&r!=null&&f.sharedMesh!=null&&f.sharedMesh.isReadable,"Missing readable static mesh: "+name);
  var b=worldBounds(f);boundsByName.Add(name,b);float error=UnityEngine.Mathf.Max((b.min-vec(row["boundsUnity"]["minimumUnity"])).magnitude,(b.max-vec(row["boundsUnity"]["maximumUnity"])).magnitude);if(error>worst){worst=error;worstName=name;}
  bool shown=r.enabled&&t.gameObject.activeInHierarchy;if(shown)activeCount++;if(error>=.003f||!shown)failedMeshes.Add(new Newtonsoft.Json.Linq.JObject{["name"]=name,["boundsErrorMetres"]=error,["activeVisible"]=shown});meshCount++;
 }
 check("651_active_static_meshes",meshCount==651&&activeCount==651&&active.GetComponentsInChildren<UnityEngine.MeshRenderer>(true).Length==651,"Manifest="+meshCount+", active visible="+activeCount);
 check("all_static_mesh_bounds",failedMeshes.Count==0,"Worst "+worst+"m at "+worstName+"; threshold <0.003m");
 check("static_colliders",active.GetComponentsInChildren<UnityEngine.MeshCollider>(true).Length==170&&active.GetComponentsInChildren<UnityEngine.BoxCollider>(true).Length==2,"170 MeshColliders plus 2 BoxColliders");
 check("no_new_behaviors_or_animation",active.GetComponentsInChildren<UnityEngine.MonoBehaviour>(true).Length==0&&active.GetComponentsInChildren<UnityEngine.Animator>(true).Length==0&&active.GetComponentsInChildren<UnityEngine.Animation>(true).Length==0&&active.GetComponentsInChildren<UnityEngine.Rigidbody>(true).Length==0,"New model is static only");
 result["maximumMeshBoundsErrorMetres"]=worst;result["failedMeshes"]=failedMeshes;

 var cabinet=byName["ELDERHOME_TVConsole_Case"];var cabinetBox=cabinet.GetComponent<UnityEngine.BoxCollider>();need(cabinetBox!=null&&cabinetBox.enabled&&cabinet.gameObject.activeInHierarchy,"Active TV cabinet BoxCollider required");
 var cabinetBounds=boundsByName["ELDERHOME_TVConsole_Case"];
 check("tv_support_top",UnityEngine.Mathf.Abs(cabinetBounds.max.y-.815f)<.003f,"Actual cabinet mesh top="+cabinetBounds.max.y);
 var supportEvidence=new Newtonsoft.Json.Linq.JArray();int supportPasses=0;
 foreach(string blockName in new[]{"ProjectionBlock_Long","ProjectionBlock_Longer"}){
  var block=room.Find("ElderSupplies/"+blockName);need(block!=null,"Missing original functional block: "+blockName);var body=block.Find("Body");need(body!=null,"Missing projection Body");var b=worldBounds(body.GetComponent<UnityEngine.MeshFilter>());
  // CabinetCollider.Raycast bypasses every other object, including the block's
  // own collider; no Physics.SyncTransforms or scene mutation is performed.
  float inset=.01f;var points=new[]{new UnityEngine.Vector3(b.center.x,1.20f,b.center.z),new UnityEngine.Vector3(b.min.x+inset,1.20f,b.min.z+inset),new UnityEngine.Vector3(b.max.x-inset,1.20f,b.min.z+inset),new UnityEngine.Vector3(b.min.x+inset,1.20f,b.max.z-inset),new UnityEngine.Vector3(b.max.x-inset,1.20f,b.max.z-inset)};
  var rays=new Newtonsoft.Json.Linq.JArray();bool all=true;
  foreach(var start in points){UnityEngine.RaycastHit hit;bool hitOk=cabinetBox.Raycast(new UnityEngine.Ray(start,UnityEngine.Vector3.down),out hit,1.0f);bool ok=hitOk&&hit.collider==cabinetBox&&hit.normal.y>.99f&&UnityEngine.Mathf.Abs(hit.point.y-.815f)<.003f&&UnityEngine.Mathf.Abs(b.min.y-hit.point.y)<.003f;if(!ok)all=false;rays.Add(new Newtonsoft.Json.Linq.JObject{["origin"]=jsonVec(start),["hit"]=hitOk,["supportY"]=hitOk?(Newtonsoft.Json.Linq.JToken)hit.point.y:Newtonsoft.Json.Linq.JValue.CreateNull(),["bottomGapMetres"]=hitOk?(Newtonsoft.Json.Linq.JToken)(b.min.y-hit.point.y):Newtonsoft.Json.Linq.JValue.CreateNull(),["passed"]=ok});}
  bool footprint=b.min.x>=cabinetBounds.min.x-.001f&&b.max.x<=cabinetBounds.max.x+.001f&&b.min.z>=cabinetBounds.min.z-.001f&&b.max.z<=cabinetBounds.max.z+.001f;all=all&&footprint&&block.gameObject.activeInHierarchy;if(all)supportPasses++;
  check("support_"+blockName,all,"5 cabinet-only downward rays; block bottom="+b.min.y+", complete footprint="+footprint);supportEvidence.Add(new Newtonsoft.Json.Linq.JObject{["block"]=blockName,["worldBoundsMin"]=jsonVec(b.min),["worldBoundsMax"]=jsonVec(b.max),["rays"]=rays});
 }
 result["projectionSupport"]=supportEvidence;result["supportedProjectionBlocks"]=supportPasses;

 var caneRoot=room.Find("ElderSupplies/InheritedBat_WalkingSupport");need(caneRoot!=null,"Missing cane root");var caneBody=caneRoot.Find("Body");need(caneBody!=null,"Missing cane Body");var cf=caneBody.GetComponent<UnityEngine.MeshFilter>();var cr=caneBody.GetComponent<UnityEngine.MeshRenderer>();var cb=caneRoot.GetComponent<UnityEngine.BoxCollider>();need(cf!=null&&cr!=null&&cb!=null,"Missing original cane components");
 var expectedCane=(Newtonsoft.Json.Linq.JArray)caneData["vertices"];var actualCane=cf.sharedMesh.vertices;need(actualCane.Length==expectedCane.Count,"Cane vertex count differs from accepted world mesh");
 var caneBounds=worldBounds(cf);float caneError=0,minColliderMargin=float.PositiveInfinity;int enclosed=0;var half=cb.size*.5f;
 for(int i=0;i<actualCane.Length;i++){var w=caneBody.TransformPoint(actualCane[i]);caneError=UnityEngine.Mathf.Max(caneError,(w-vec(expectedCane[i])).magnitude);var p=caneRoot.InverseTransformPoint(w)-cb.center;float margin=UnityEngine.Mathf.Min(half.x-UnityEngine.Mathf.Abs(p.x),half.y-UnityEngine.Mathf.Abs(p.y),half.z-UnityEngine.Mathf.Abs(p.z));minColliderMargin=UnityEngine.Mathf.Min(minColliderMargin,margin);if(margin>=-.00001f)enclosed++;}
 check("cane_ground_contact",UnityEngine.Mathf.Abs(caneBounds.min.y-.015f)<.001f,"Actual cane bottom="+caneBounds.min.y+", ground=.015");
 check("cane_world_mesh_alignment",caneError<.00001f,"Maximum world vertex error="+caneError);
 check("original_cane_collider_contains_all",cb.enabled&&enclosed==actualCane.Length,"Contains "+enclosed+"/"+actualCane.Length+" world vertices, smallest root-space margin="+minColliderMargin);
 check("cane_padding",UnityEngine.Mathf.Abs(minColliderMargin-(float)caneData["colliderPaddingMetres"])<.00002f,"Expected per-side padding="+(float)caneData["colliderPaddingMetres"]);
 check("cane_collider_identity",stable(cb)==(string)integration["caneColliderIdentityPreserved"],"Original BoxCollider GlobalObjectId preserved");
 result["cane"]=new Newtonsoft.Json.Linq.JObject{["minimumY"]=caneBounds.min.y,["maximumWorldVertexError"]=caneError,["vertices"]=actualCane.Length,["enclosedVertices"]=enclosed,["minimumColliderMargin"]=minColliderMargin,["colliderGlobalObjectId"]=stable(cb)};

 var tea=boundsByName["Elder_TeaTable_Top"];var desk=boundsByName["Elder_ComputerDesk_Top"];
 check("tea_table_dimensions",UnityEngine.Mathf.Abs(tea.size.x-1.10f)<.003f&&UnityEngine.Mathf.Abs(tea.size.z-1.10f)<.003f&&UnityEngine.Mathf.Abs(tea.max.y-.635f)<.003f,"Top diameter X/Z="+tea.size.x+"/"+tea.size.z+", height="+tea.max.y);
 check("computer_desk_dimensions",UnityEngine.Mathf.Abs(desk.size.x-2.90f)<.003f&&UnityEngine.Mathf.Abs(desk.size.z-1.00f)<.003f&&UnityEngine.Mathf.Abs(desk.max.y-.795f)<.003f,"Top X/Z="+desk.size.x+"/"+desk.size.z+", height="+desk.max.y);
 result["furnitureDimensions"]=new Newtonsoft.Json.Linq.JObject{["teaTopSize"]=jsonVec(tea.size),["teaTopY"]=tea.max.y,["computerTopSize"]=jsonVec(desk.size),["computerTopY"]=desk.max.y};
}catch(System.Exception ex){failures.Add(ex.ToString());result["fatalError"]=ex.Message;}
check("read_only_scene_dirty_state",scene.isDirty==dirtyBefore,"Dirty state preserved");
check("read_only_saved_scene",savedSceneHash!=null&&hash(System.IO.Path.Combine(project,scenePath))==savedSceneHash,"Saved scene bytes unchanged by QA");
result["checks"]=checks;result["failures"]=failures;result["passed"]=failures.Count==0;result["sceneDirtyAfter"]=scene.isDirty;
System.IO.Directory.CreateDirectory(doc);System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Unity_QA_Receipt.json"),result.ToString());return result.ToString();

} }