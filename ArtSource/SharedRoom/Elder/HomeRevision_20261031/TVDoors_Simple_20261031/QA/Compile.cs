public static class ElderDoorPatch { public static string Run() {
// C# 6 execute_code METHOD BODY. Execute only under the lighting coordinator's
// ownership. Existing dirty Level04 is allowed. No scene load/save/refresh,
// no prefab write/apply, no renderer/TRS/collider changes. MeshFilter override only.
string project=System.IO.Directory.GetParent(UnityEngine.Application.dataPath).FullName;
string patch=System.IO.Path.Combine(project,"ArtSource/SharedRoom/Elder/HomeRevision_20261031/TVDoors_Simple_20261031");
string sourcePath=System.IO.Path.Combine(patch,"TVConsole_Case_WorldMesh.json");
string assetPath="Assets/_MirrorOfLife/Art/ElderRoom/HomeRevision_20261031/FunctionalMeshes/Elder_TVConsole_SimpleDoors.asset";
string targetPath="_Room3D/_ElderRoom_Model/Model/AssetRoot/Elder_HomeRevision_Root.001/ELDERHOME_TVConsole_Case.001";
string expectedScene="Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity";
System.Action<bool,string> need=(ok,msg)=>{if(!ok)throw new System.InvalidOperationException(msg);};
System.Func<float,bool> finite=v=>!float.IsNaN(v)&&!float.IsInfinity(v);
System.Func<string,string> hash=p=>{using(var h=System.Security.Cryptography.SHA256.Create())return System.BitConverter.ToString(h.ComputeHash(System.IO.File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();};
System.Func<Newtonsoft.Json.Linq.JToken,UnityEngine.Vector3> vec=t=>t is Newtonsoft.Json.Linq.JArray?new UnityEngine.Vector3((float)t[0],(float)t[1],(float)t[2]):new UnityEngine.Vector3((float)t["x"],(float)t["y"],(float)t["z"]);
System.Func<UnityEngine.Vector3,Newtonsoft.Json.Linq.JObject> jsonVec=v=>new Newtonsoft.Json.Linq.JObject{["x"]=v.x,["y"]=v.y,["z"]=v.z};
need(System.IO.File.Exists(sourcePath),"Final TVConsole_Case_WorldMesh.json is not ready");
need(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode&&!UnityEditor.EditorApplication.isCompiling&&!UnityEditor.EditorApplication.isUpdating,"Use settled Edit Mode; dirty lighting edits are allowed");
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
need(scene.path==expectedScene,"Keep the current formal Level04 open; this patch must not load another scene");
bool dirtyBefore=scene.isDirty;
need(!System.IO.File.Exists(System.IO.Path.Combine(project,assetPath))&&UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(assetPath)==null,"New mesh asset already exists; inspect the receipt before retrying");
need(UnityEditor.AssetDatabase.IsValidFolder("Assets/_MirrorOfLife/Art/ElderRoom/HomeRevision_20261031/FunctionalMeshes"),"Expected existing FunctionalMeshes folder");
UnityEngine.Transform room=null;foreach(var r in scene.GetRootGameObjects())if(r.name=="_Room3D"){need(room==null,"Ambiguous _Room3D");room=r.transform;}
need(room!=null,"Missing current room");var target=room.Find(targetPath.Substring("_Room3D/".Length));need(target!=null&&target.gameObject.activeInHierarchy,"Exact active television cabinet target missing");
var mf=target.GetComponent<UnityEngine.MeshFilter>();var renderer=target.GetComponent<UnityEngine.MeshRenderer>();var box=target.GetComponent<UnityEngine.BoxCollider>();
need(mf!=null&&mf.sharedMesh!=null&&renderer!=null&&box!=null,"Expected original cabinet MeshFilter, Renderer and BoxCollider");
need(target.GetComponents<UnityEngine.MeshFilter>().Length==1&&target.GetComponents<UnityEngine.MeshRenderer>().Length==1&&target.GetComponents<UnityEngine.BoxCollider>().Length==1&&target.GetComponent<UnityEngine.MeshCollider>()==null,"Unexpected cabinet component layout");
var originalMesh=mf.sharedMesh;var originalMaterials=renderer.sharedMaterials;var originalWorld=target.localToWorldMatrix;
var originalBoxCenter=box.center;var originalBoxSize=box.size;bool originalBoxEnabled=box.enabled;
need(originalMaterials.Length>0&&UnityEngine.Mathf.Abs(originalWorld.determinant)>1e-10f,"Invalid target material slots or singular transform");
var data=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(sourcePath));
need((string)data["targetPath"]==targetPath,"JSON targetPath differs from reviewed target");
var positions=data["vertices"] as Newtonsoft.Json.Linq.JArray;var normals=data["normals"] as Newtonsoft.Json.Linq.JArray;var submeshes=data["submeshes"] as Newtonsoft.Json.Linq.JArray;
need(positions!=null&&positions.Count>2&&normals!=null&&normals.Count==positions.Count&&submeshes!=null&&submeshes.Count>0&&data["boundsUnity"]!=null,"Incomplete world mesh contract");
string inputHash=hash(sourcePath);string sceneDiskPath=System.IO.Path.Combine(project,scene.path);string sceneDiskHash=hash(sceneDiskPath);

// Source material order may differ from Unity's imported renderer order. Build
// indices in the EXISTING renderer's slot order. Never assign sharedMaterials.
var slotByName=new System.Collections.Generic.Dictionary<string,int>(System.StringComparer.Ordinal);
var trianglesBySlot=new System.Collections.Generic.List<int>[originalMaterials.Length];
var slotEvidence=new Newtonsoft.Json.Linq.JArray();
for(int i=0;i<originalMaterials.Length;i++){
 var material=originalMaterials[i];need(material!=null,"Existing renderer has a null material");
 int previous;if(slotByName.TryGetValue(material.name,out previous))need(originalMaterials[previous]==material,"Distinct material assets share a name; cannot map safely: "+material.name);else slotByName.Add(material.name,i);
 trianglesBySlot[i]=new System.Collections.Generic.List<int>();
}
int triangleCount=0;var sourceMaterialNames=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
foreach(var row in submeshes){
 string name=(string)row["material"];need(!string.IsNullOrEmpty(name)&&slotByName.ContainsKey(name),"New source material absent from current renderer: "+name);
 var ix=row["triangles"] as Newtonsoft.Json.Linq.JArray;need(ix!=null&&ix.Count%3==0,"Invalid triangle array");
 int targetSlot=slotByName[name];foreach(var token in ix){int index=(int)token;need(index>=0&&index<positions.Count,"Vertex index outside array");trianglesBySlot[targetSlot].Add(index);}triangleCount+=ix.Count/3;if(ix.Count>0)sourceMaterialNames.Add(name);
}
need(triangleCount>0,"No source triangles");
var localVertices=new UnityEngine.Vector3[positions.Count];var localNormals=new UnityEngine.Vector3[positions.Count];var sourceWorldVertices=new UnityEngine.Vector3[positions.Count];
var toLocal=target.worldToLocalMatrix;var worldNormalToLocal=target.localToWorldMatrix.transpose;var localNormalToWorld=target.worldToLocalMatrix.transpose;
var worldBounds=new UnityEngine.Bounds(vec(positions[0]),UnityEngine.Vector3.zero);
float worstVertexError=0,worstNormalError=0;int enclosed=0;var half=originalBoxSize*.5f;
for(int i=0;i<positions.Count;i++){
 var world=vec(positions[i]);var normal=vec(normals[i]);need(finite(world.x)&&finite(world.y)&&finite(world.z)&&finite(normal.x)&&finite(normal.y)&&finite(normal.z)&&normal.sqrMagnitude>1e-12f,"Invalid source position/normal");normal.Normalize();
 sourceWorldVertices[i]=world;localVertices[i]=toLocal.MultiplyPoint3x4(world);localNormals[i]=worldNormalToLocal.MultiplyVector(normal).normalized;
 var reconstructed=target.localToWorldMatrix.MultiplyPoint3x4(localVertices[i]);var reconstructedNormal=localNormalToWorld.MultiplyVector(localNormals[i]).normalized;
 worstVertexError=UnityEngine.Mathf.Max(worstVertexError,(reconstructed-world).magnitude);worstNormalError=UnityEngine.Mathf.Max(worstNormalError,(reconstructedNormal-normal).magnitude);worldBounds.Encapsulate(reconstructed);
 var d=localVertices[i]-originalBoxCenter;if(UnityEngine.Mathf.Abs(d.x)<=half.x+.00001f&&UnityEngine.Mathf.Abs(d.y)<=half.y+.00001f&&UnityEngine.Mathf.Abs(d.z)<=half.z+.00001f)enclosed++;
}
need(worstVertexError<.00001f&&worstNormalError<.00001f,"World/local position or normal roundtrip failed");
float boundsError=UnityEngine.Mathf.Max((worldBounds.min-vec(data["boundsUnity"]["minimumUnity"])).magnitude,(worldBounds.max-vec(data["boundsUnity"]["maximumUnity"])).magnitude);
need(boundsError<.00001f,"World bounds disagree with source");need(enclosed==positions.Count,"Simplified cabinet must remain inside the unchanged original BoxCollider");

// Snapshot all current objects/components, including UNSAVED lighting edits.
// The only serialization exception is this existing MeshFilter.m_Mesh.
System.Func<UnityEngine.Object,string> stable=o=>{if(o==null)return "null";string guid;long id;if(UnityEditor.EditorUtility.IsPersistent(o)&&UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out guid,out id))return guid+":"+id;return UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(o).ToString();};
System.Func<UnityEngine.Object,Newtonsoft.Json.Linq.JObject> read=o=>{
 var raw=Newtonsoft.Json.Linq.JObject.Parse(UnityEditor.EditorJsonUtility.ToJson(o));var body=raw[o is UnityEngine.MonoBehaviour?"MonoBehaviour":o.GetType().Name] as Newtonsoft.Json.Linq.JObject??raw;
 if(o==mf)body.Remove("m_Mesh");foreach(var property in System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OfType<Newtonsoft.Json.Linq.JProperty>(raw.Descendants())))if(property.Name=="instanceID")property.Value=0;
 var refs=new Newtonsoft.Json.Linq.JObject();var it=new UnityEditor.SerializedObject(o).GetIterator();while(it.Next(true))if(it.propertyType==UnityEditor.SerializedPropertyType.ObjectReference&&!(o==mf&&it.propertyPath=="m_Mesh"))refs[it.propertyPath]=stable(it.objectReferenceValue);
 return new Newtonsoft.Json.Linq.JObject{["raw"]=raw,["refs"]=refs};
};
var originals=new System.Collections.Generic.Dictionary<UnityEngine.Object,Newtonsoft.Json.Linq.JObject>();
foreach(var r in scene.GetRootGameObjects())foreach(var t in r.GetComponentsInChildren<UnityEngine.Transform>(true)){originals[t.gameObject]=read(t.gameObject);foreach(var c in t.GetComponents<UnityEngine.Component>()){need(c!=null,"Existing missing script");originals[c]=read(c);}}
var protectedFiles=new Newtonsoft.Json.Linq.JObject();var oldAssetPaths=new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
oldAssetPaths.Add(UnityEditor.AssetDatabase.GetAssetPath(originalMesh));oldAssetPaths.Add("Assets/_MirrorOfLife/Art/ElderRoom/HomeRevision_20261031/Prefabs/PF_ElderRoom_Static.prefab");foreach(var material in originalMaterials)oldAssetPaths.Add(UnityEditor.AssetDatabase.GetAssetPath(material));
foreach(string path in oldAssetPaths){need(!string.IsNullOrEmpty(path),"Expected persistent original mesh/material assets");foreach(string suffix in new[]{"",".meta"}){string absolute=System.IO.Path.Combine(project,path+suffix);need(System.IO.File.Exists(absolute),"Missing original asset file: "+path+suffix);protectedFiles[absolute]=hash(absolute);}}
var mesh=new UnityEngine.Mesh();mesh.name="Elder_TVConsole_SimpleDoors";if(localVertices.Length>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.vertices=localVertices;mesh.normals=localNormals;mesh.subMeshCount=originalMaterials.Length;
for(int i=0;i<trianglesBySlot.Length;i++){mesh.SetTriangles(trianglesBySlot[i].ToArray(),i,false);slotEvidence.Add(new Newtonsoft.Json.Linq.JObject{["slot"]=i,["material"]=originalMaterials[i].name,["materialAsset"]=stable(originalMaterials[i]),["triangles"]=trianglesBySlot[i].Count/3});}
mesh.RecalculateBounds(); // Keep source normals; do not recalculate or smooth them.
need(hash(sourcePath)==inputHash,"Input JSON changed while preparing patch");
UnityEditor.AssetDatabase.CreateAsset(mesh,assetPath);UnityEditor.AssetDatabase.SaveAssetIfDirty(mesh);
need(scene.isDirty==dirtyBefore,"Asset creation unexpectedly changed the scene dirty state");

UnityEditor.Undo.IncrementCurrentGroup();int group=UnityEditor.Undo.GetCurrentGroup();UnityEditor.Undo.SetCurrentGroupName("Simplify Elder TV cabinet door decoration");
try{
 UnityEditor.Undo.RecordObject(mf,"Replace only television cabinet mesh");mf.sharedMesh=mesh;UnityEditor.EditorUtility.SetDirty(mf);
 if(UnityEditor.PrefabUtility.IsPartOfPrefabInstance(mf))UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(mf);
 need(mf.sharedMesh==mesh&&renderer.sharedMaterials.Length==originalMaterials.Length,"Mesh replacement or renderer slot count invalid");for(int i=0;i<originalMaterials.Length;i++)need(renderer.sharedMaterials[i]==originalMaterials[i],"Existing renderer material reference changed");
 for(int row=0;row<4;row++)for(int col=0;col<4;col++)need(UnityEngine.Mathf.Abs(target.localToWorldMatrix[row,col]-originalWorld[row,col])<1e-7f,"Target world transform changed");
 need((box.center-originalBoxCenter).sqrMagnitude<1e-12f&&(box.size-originalBoxSize).sqrMagnitude<1e-12f&&box.enabled==originalBoxEnabled,"Original BoxCollider changed");
 var differences=new Newtonsoft.Json.Linq.JArray();foreach(var original in originals)if(original.Key==null||!Newtonsoft.Json.Linq.JToken.DeepEquals(original.Value,read(original.Key)))differences.Add(original.Key!=null?original.Key.name+"/"+original.Key.GetType().Name:"deleted");need(differences.Count==0,"Original scene state/reference drift: "+differences.ToString());
 int currentCount=0;foreach(var r in scene.GetRootGameObjects())foreach(var t in r.GetComponentsInChildren<UnityEngine.Transform>(true))currentCount+=1+t.GetComponents<UnityEngine.Component>().Length;need(currentCount==originals.Count,"Scene objects/components added or removed");
 // Verify the actual assigned asset, not only the intermediate vertex array.
 var actualVertices=mf.sharedMesh.vertices;var actualNormals=mf.sharedMesh.normals;need(actualVertices.Length==positions.Count&&actualNormals.Length==normals.Count,"Assigned mesh arrays changed");
 float assignedVertexError=0,assignedNormalError=0;for(int i=0;i<actualVertices.Length;i++){assignedVertexError=UnityEngine.Mathf.Max(assignedVertexError,(target.TransformPoint(actualVertices[i])-sourceWorldVertices[i]).magnitude);assignedNormalError=UnityEngine.Mathf.Max(assignedNormalError,(target.worldToLocalMatrix.transpose.MultiplyVector(actualNormals[i]).normalized-vec(normals[i]).normalized).magnitude);}need(assignedVertexError<.00001f&&assignedNormalError<.00001f,"Assigned mesh world reconstruction failed");
 for(int i=0;i<trianglesBySlot.Length;i++){var actual=mf.sharedMesh.GetTriangles(i);need(actual.Length==trianglesBySlot[i].Count,"Assigned submesh triangle count mismatch");for(int j=0;j<actual.Length;j++)need(actual[j]==trianglesBySlot[i][j],"Assigned material triangle order mismatch");}
 foreach(var f in protectedFiles.Properties())need(hash(f.Name)==(string)f.Value,"Original prefab/mesh/material asset changed: "+f.Name);need(hash(sceneDiskPath)==sceneDiskHash,"Scene file was saved/changed during patch");need(hash(sourcePath)==inputHash,"Source JSON changed during patch");
 UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);UnityEditor.Undo.FlushUndoRecordObjects();UnityEditor.Undo.CollapseUndoOperations(group);
 need(!dirtyBefore||scene.isDirty,"Unsaved lighting state was incorrectly cleared");
 var receipt=new Newtonsoft.Json.Linq.JObject{["passed"]=true,["targetPath"]=targetPath,["meshFilterId"]=stable(mf),["rendererId"]=stable(renderer),["boxColliderId"]=stable(box),["oldMesh"]=stable(originalMesh),["newMesh"]=assetPath,["newMeshId"]=stable(mesh),["sourceSHA256"]=inputHash,["vertices"]=actualVertices.Length,["triangles"]=triangleCount,["materialSlotMapping"]=slotEvidence,["maximumWorldVertexError"]=assignedVertexError,["maximumWorldNormalError"]=assignedNormalError,["boundsErrorMetres"]=boundsError,["worldBoundsMin"]=jsonVec(worldBounds.min),["worldBoundsMax"]=jsonVec(worldBounds.max),["originalBoxContainsVertices"]=enclosed,["protectedSceneObjectsAndComponents"]=originals.Count,["protectedAssetFiles"]=protectedFiles.Count,["allowedChange"]="Only existing target MeshFilter.m_Mesh; instance override",["sceneDirtyBefore"]=dirtyBefore,["sceneDirtyAfter"]=scene.isDirty,["sceneSaved"]=false,["sceneLoadedOrRefreshed"]=false,["prefabSavedOrApplied"]=false,["rendererMaterialsPreserved"]=true,["allTRSPreserved"]=true,["colliderPreserved"]=true};
 System.IO.File.WriteAllText(System.IO.Path.Combine(patch,"Unity_Receipt.json"),receipt.ToString());return receipt.ToString();
}catch(System.Exception ex){UnityEditor.Undo.FlushUndoRecordObjects();UnityEditor.Undo.RevertAllDownToGroup(group);var failed=new Newtonsoft.Json.Linq.JObject{["passed"]=false,["error"]=ex.ToString(),["sceneSaved"]=false,["sceneDirtyBefore"]=dirtyBefore,["sceneDirtyAfter"]=scene.isDirty,["note"]="MeshFilter patch undone; newly created mesh asset may remain. Existing lighting was not intentionally changed. Inspect before retry."};System.IO.File.WriteAllText(System.IO.Path.Combine(patch,"Unity_Receipt.json"),failed.ToString());throw;}

} }
