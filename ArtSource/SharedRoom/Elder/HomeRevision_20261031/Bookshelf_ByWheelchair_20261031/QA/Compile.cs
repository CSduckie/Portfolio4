public static class ElderBookshelfMove { public static string Run() {
// C# 6 execute_code METHOD BODY. Coordinator executes in current dirty Level04.
// Move three existing top-level transforms, then four decorative book groups.
// No scene load/save/refresh, asset writes, or functional projection block edits.
string project=System.IO.Directory.GetParent(UnityEngine.Application.dataPath).FullName;
string folder=System.IO.Path.Combine(project,"ArtSource/SharedRoom/Elder/HomeRevision_20261031/Bookshelf_ByWheelchair_20261031");
string manifestPath=System.IO.Path.Combine(folder,"Move_Manifest.json");
System.Action<bool,string> need=(ok,message)=>{if(!ok)throw new System.InvalidOperationException(message);};
System.Func<Newtonsoft.Json.Linq.JToken,UnityEngine.Vector3> vec=t=>t is Newtonsoft.Json.Linq.JArray?new UnityEngine.Vector3((float)t[0],(float)t[1],(float)t[2]):new UnityEngine.Vector3((float)t["x"],(float)t["y"],(float)t["z"]);
System.Func<UnityEngine.Vector3,Newtonsoft.Json.Linq.JArray> jvec=v=>new Newtonsoft.Json.Linq.JArray(v.x,v.y,v.z);
System.Func<UnityEngine.Quaternion,Newtonsoft.Json.Linq.JArray> jquat=q=>new Newtonsoft.Json.Linq.JArray(q.x,q.y,q.z,q.w);
System.Func<string,string> sha=p=>{using(var hash=System.Security.Cryptography.SHA256.Create())return System.BitConverter.ToString(hash.ComputeHash(System.IO.File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();};
need(System.IO.File.Exists(manifestPath),"Final Move_Manifest.json is not ready");
need(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode&&!UnityEditor.EditorApplication.isCompiling&&!UnityEditor.EditorApplication.isUpdating,"Use settled Edit Mode; unsaved lighting edits are allowed");
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
need(scene.path=="Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity","Keep formal Level04 open; this body never loads a scene");
bool dirtyBefore=scene.isDirty;string scenePath=System.IO.Path.Combine(project,scene.path);string sceneSHA=sha(scenePath);string inputSHA=sha(manifestPath);
var data=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(manifestPath));
var moves=data["topLevelMoves"] as Newtonsoft.Json.Linq.JArray;var affected=data["affectedObjects"] as Newtonsoft.Json.Linq.JArray;
need(moves!=null&&moves.Count==3&&affected!=null&&affected.Count==14,"Expected three independent moves and fourteen affected nodes");
var expectedTopNames=new System.Collections.Generic.HashSet<string>(new[]{"Elder_Bookshelf","ELDERLIFE_Storage_FamilyAlbums","ELDERLIFE_Storage_KeepsakeBox"},System.StringComparer.Ordinal);
var seenTopNames=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
var delta=UnityEngine.Matrix4x4.identity;var rows=data["deltaMatrixUnity"] as Newtonsoft.Json.Linq.JArray;need(rows!=null&&rows.Count==4,"Missing Unity world delta matrix");
for(int row=0;row<4;row++){need(rows[row] is Newtonsoft.Json.Linq.JArray&&((Newtonsoft.Json.Linq.JArray)rows[row]).Count==4,"Expected four matrix columns");for(int col=0;col<4;col++){float value=(float)rows[row][col];need(!float.IsNaN(value)&&!float.IsInfinity(value),"Nonfinite delta matrix");delta[row,col]=value;}}
need(UnityEngine.Mathf.Abs(delta[3,0])+UnityEngine.Mathf.Abs(delta[3,1])+UnityEngine.Mathf.Abs(delta[3,2])+UnityEngine.Mathf.Abs(delta[3,3]-1)<1e-6f,"Delta must be affine");
var dx=delta.MultiplyVector(UnityEngine.Vector3.right);var dy=delta.MultiplyVector(UnityEngine.Vector3.up);var dz=delta.MultiplyVector(UnityEngine.Vector3.forward);
need(UnityEngine.Mathf.Abs(dx.magnitude-1)<1e-5f&&UnityEngine.Mathf.Abs(dy.magnitude-1)<1e-5f&&UnityEngine.Mathf.Abs(dz.magnitude-1)<1e-5f&&UnityEngine.Mathf.Abs(UnityEngine.Vector3.Dot(dx,dy))+UnityEngine.Mathf.Abs(UnityEngine.Vector3.Dot(dx,dz))+UnityEngine.Mathf.Abs(UnityEngine.Vector3.Dot(dy,dz))<1e-5f&&UnityEngine.Mathf.Abs(delta.determinant-1)<1e-5f,"Delta must be a proper rigid transform without scale or reflection");
UnityEngine.Transform room=null;foreach(var root in scene.GetRootGameObjects())if(root.name=="_Room3D"){need(room==null,"Ambiguous _Room3D");room=root.transform;}need(room!=null,"Missing _Room3D");
System.Func<string,UnityEngine.Transform> find=path=>{need(path!=null&&path.StartsWith("_Room3D/_ElderRoom_Model/Model/",System.StringComparison.Ordinal),"Unexpected target path: "+path);var result=room.Find(path.Substring("_Room3D/".Length));need(result!=null&&result.gameObject.activeInHierarchy,"Missing active target: "+path);return result;};
var targets=new System.Collections.Generic.List<UnityEngine.Transform>();var oldPositions=new System.Collections.Generic.List<UnityEngine.Vector3>();var oldRotations=new System.Collections.Generic.List<UnityEngine.Quaternion>();var oldScales=new System.Collections.Generic.List<UnityEngine.Vector3>();var deltaRotations=new System.Collections.Generic.List<UnityEngine.Quaternion>();var beforeWorlds=new System.Collections.Generic.List<UnityEngine.Matrix4x4>();
foreach(var move in moves){
 string name=(string)move["sourceName"];need(expectedTopNames.Contains(name)&&seenTopNames.Add(name),"Unexpected or duplicated top-level move: "+name);
 var t=find((string)move["targetPath"]);need(t.name==name+".001","Target/sourceName mismatch");
 need((t.position-vec(move["beforeWorldPositionUnity"])).magnitude<.0001f,"Stale/already-moved transform: "+name);
 var rotationArray=move["deltaRotationUnity"] as Newtonsoft.Json.Linq.JArray;need(rotationArray!=null&&rotationArray.Count==4,"Missing delta quaternion");var q=new UnityEngine.Quaternion((float)rotationArray[0],(float)rotationArray[1],(float)rotationArray[2],(float)rotationArray[3]);
 need(UnityEngine.Mathf.Abs(UnityEngine.Quaternion.Dot(q,q)-1)<1e-5f,"Delta quaternion must be normalized");
 need((q*UnityEngine.Vector3.right-dx).magnitude<1e-5f&&(q*UnityEngine.Vector3.up-dy).magnitude<1e-5f&&(q*UnityEngine.Vector3.forward-dz).magnitude<1e-5f,"Per-object quaternion disagrees with common delta matrix");
 need((delta.MultiplyPoint3x4(t.position)-vec(move["afterWorldPositionUnity"])).magnitude<.0001f,"Expected destination disagrees with common world delta: "+name);
 targets.Add(t);oldPositions.Add(t.position);oldRotations.Add(t.rotation);oldScales.Add(t.localScale);deltaRotations.Add(q);beforeWorlds.Add(t.localToWorldMatrix);
}
need(seenTopNames.SetEquals(expectedTopNames),"Incomplete top-level move set");for(int i=0;i<targets.Count;i++)for(int j=0;j<targets.Count;j++)if(i!=j)need(!targets[i].IsChildOf(targets[j]),"A descendant would move twice");

// These four children receive translation ONLY after following the common move.
// projectionSuggestions in the manifest are intentionally not applied here.
var adjustments=data["decorationAdjustments"] as Newtonsoft.Json.Linq.JArray;need(adjustments!=null&&adjustments.Count==4,"Expected four reviewed decorative book translations");
var expectedDecorNames=new System.Collections.Generic.HashSet<string>(new[]{"Elder_Reuse_Child_Library_Books_00_A","Elder_Reuse_Child_Library_Books_01_B","Elder_Reuse_Child_Library_Books_00_B","Elder_Reuse_Child_Library_Books_01_A"},System.StringComparer.Ordinal);
var seenDecorNames=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);var decorationTargets=new System.Collections.Generic.List<UnityEngine.Transform>();var decorationDeltas=new System.Collections.Generic.List<UnityEngine.Vector3>();var decorationBeforeWorlds=new System.Collections.Generic.List<UnityEngine.Matrix4x4>();var decorationBeforeLocalRotations=new System.Collections.Generic.List<UnityEngine.Quaternion>();var decorationBeforeLocalScales=new System.Collections.Generic.List<UnityEngine.Vector3>();
UnityEngine.Transform bookshelf=null;foreach(var t in targets)if(t.name=="Elder_Bookshelf.001")bookshelf=t;need(bookshelf!=null,"Missing reviewed bookshelf root");
foreach(var adjustment in adjustments){
 string name=(string)adjustment["sourceName"];need(expectedDecorNames.Contains(name)&&seenDecorNames.Add(name),"Unexpected or duplicated decorative adjustment: "+name);var t=find((string)adjustment["targetPath"]);
 need(t.name==name+".001"&&t.IsChildOf(bookshelf)&&!targets.Contains(t),"Decoration must be an existing bookshelf child");var translation=vec(adjustment["worldTranslationAfterCommonMove"]);
 need(!float.IsNaN(translation.x)&&!float.IsNaN(translation.y)&&!float.IsNaN(translation.z)&&!float.IsInfinity(translation.x)&&!float.IsInfinity(translation.y)&&!float.IsInfinity(translation.z),"Nonfinite decorative translation");
 need((delta.MultiplyPoint3x4(t.position)+translation-vec(adjustment["afterWorldPositionUnity"])).magnitude<.0001f,"Decorative destination disagrees with common move plus translation: "+name);
 decorationTargets.Add(t);decorationDeltas.Add(translation);decorationBeforeWorlds.Add(t.localToWorldMatrix);decorationBeforeLocalRotations.Add(t.localRotation);decorationBeforeLocalScales.Add(t.localScale);
}
need(seenDecorNames.SetEquals(expectedDecorNames),"Incomplete decorative move set");

// Mesh vertices provide precise bounds, including the two props whose geometry
// is baked in world coordinates even though their transforms have position zero.
System.Func<UnityEngine.Transform,UnityEngine.Bounds> meshBounds=t=>{var mf=t.GetComponent<UnityEngine.MeshFilter>();need(mf!=null&&mf.sharedMesh!=null,"Expected mesh: "+t.name);var vertices=mf.sharedMesh.vertices;need(vertices.Length>0,"Empty mesh: "+t.name);var b=new UnityEngine.Bounds(t.TransformPoint(vertices[0]),UnityEngine.Vector3.zero);foreach(var v in vertices)b.Encapsulate(t.TransformPoint(v));return b;};
System.Func<UnityEngine.Bounds,Newtonsoft.Json.Linq.JToken,float> boundsError=(b,expected)=>UnityEngine.Mathf.Max((b.min-vec(expected["minimumUnity"])).magnitude,(b.max-vec(expected["maximumUnity"])).magnitude);
var affectedTransforms=new System.Collections.Generic.HashSet<UnityEngine.Transform>();var affectedNames=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);int meshCount=0;
foreach(var item in affected){
 string name=(string)item["sourceName"];var t=find((string)item["targetPath"]);need(t.name==name+".001"&&affectedTransforms.Add(t)&&affectedNames.Add(name),"Duplicate or mismatched affected node");
 bool follows=false;foreach(var top in targets)if(t==top||t.IsChildOf(top))follows=true;need(follows,"Affected object is outside the three moved branches: "+name);
 var before=item["boundsBeforeUnity"];var after=item["boundsAfterUnity"];bool hasBounds=before!=null&&before.Type!=Newtonsoft.Json.Linq.JTokenType.Null;
 if(hasBounds){need(after!=null&&after.Type!=Newtonsoft.Json.Linq.JTokenType.Null,"Missing destination bounds");need(boundsError(meshBounds(t),before)<.003f,"Current mesh bounds differ from manifest: "+name);meshCount++;}else need(t.GetComponent<UnityEngine.MeshFilter>()==null&&(after==null||after.Type==Newtonsoft.Json.Linq.JTokenType.Null),"Unexpected empty/mesh contract");
}
need(meshCount==13,"Expected thirteen affected meshes");var actualAffected=new System.Collections.Generic.HashSet<UnityEngine.Transform>();foreach(var t in targets)foreach(var descendant in t.GetComponentsInChildren<UnityEngine.Transform>(true))actualAffected.Add(descendant);need(actualAffected.SetEquals(affectedTransforms),"Manifest omits or adds a moved descendant");
var touched=data["touchedSourceObjectNames"] as Newtonsoft.Json.Linq.JArray;need(touched!=null&&touched.Count==14,"Missing source touched-name list");var touchedNames=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);foreach(var name in touched)touchedNames.Add((string)name);need(touchedNames.SetEquals(affectedNames),"Touched source names differ from affected objects");

// Protect every current scene object/component, including unsaved lighting.
// Except only the three top-level local positions/quaternions and four child
// local positions. All child rotations, scales and Euler hints stay protected.
System.Func<UnityEngine.Object,string> stable=o=>{if(o==null)return "null";string guid;long id;if(UnityEditor.EditorUtility.IsPersistent(o)&&UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out guid,out id))return guid+":"+id;return UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(o).ToString();};
System.Func<UnityEngine.Object,Newtonsoft.Json.Linq.JObject> read=o=>{
 var raw=Newtonsoft.Json.Linq.JObject.Parse(UnityEditor.EditorJsonUtility.ToJson(o));var body=raw[o is UnityEngine.MonoBehaviour?"MonoBehaviour":o.GetType().Name] as Newtonsoft.Json.Linq.JObject??raw;
 if(o is UnityEngine.Transform&&targets.Contains((UnityEngine.Transform)o)){body.Remove("m_LocalPosition");body.Remove("m_LocalRotation");}
 if(o is UnityEngine.Transform&&decorationTargets.Contains((UnityEngine.Transform)o))body.Remove("m_LocalPosition");
 foreach(var property in System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OfType<Newtonsoft.Json.Linq.JProperty>(raw.Descendants())))if(property.Name=="instanceID")property.Value=0;
 var refs=new Newtonsoft.Json.Linq.JObject();var iterator=new UnityEditor.SerializedObject(o).GetIterator();while(iterator.Next(true))if(iterator.propertyType==UnityEditor.SerializedPropertyType.ObjectReference)refs[iterator.propertyPath]=stable(iterator.objectReferenceValue);
 return new Newtonsoft.Json.Linq.JObject{["raw"]=raw,["refs"]=refs};
};
var originals=new System.Collections.Generic.Dictionary<UnityEngine.Object,Newtonsoft.Json.Linq.JObject>();foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<UnityEngine.Transform>(true)){originals[t.gameObject]=read(t.gameObject);foreach(var c in t.GetComponents<UnityEngine.Component>()){need(c!=null,"Existing missing script");originals[c]=read(c);}}
need(sha(manifestPath)==inputSHA,"Manifest changed before applying move");
UnityEditor.Undo.IncrementCurrentGroup();int group=UnityEditor.Undo.GetCurrentGroup();UnityEditor.Undo.SetCurrentGroupName("Move Elder bookshelf beside wheelchair");
try{
 for(int i=0;i<targets.Count;i++){
  var t=targets[i];UnityEditor.Undo.RecordObject(t,"Move existing bookshelf branch");
  t.position=delta.MultiplyPoint3x4(oldPositions[i]);t.rotation=deltaRotations[i]*oldRotations[i];
  need((t.localScale-oldScales[i]).sqrMagnitude<1e-14f,"Local scale changed");UnityEditor.EditorUtility.SetDirty(t);
  if(UnityEditor.PrefabUtility.IsPartOfPrefabInstance(t))UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(t);
 }
 for(int i=0;i<decorationTargets.Count;i++){
  var t=decorationTargets[i];UnityEditor.Undo.RecordObject(t,"Translate decorative books on relocated bookshelf");t.position=t.position+decorationDeltas[i];
  need((t.localScale-decorationBeforeLocalScales[i]).sqrMagnitude<1e-14f&&UnityEngine.Mathf.Abs(UnityEngine.Quaternion.Dot(t.localRotation,decorationBeforeLocalRotations[i]))>1-1e-6f,"Decoration rotation/scale changed");UnityEditor.EditorUtility.SetDirty(t);
  if(UnityEditor.PrefabUtility.IsPartOfPrefabInstance(t))UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(t);
 }
 var moveEvidence=new Newtonsoft.Json.Linq.JArray();for(int i=0;i<targets.Count;i++){
  var t=targets[i];need((t.position-vec(moves[i]["afterWorldPositionUnity"])).magnitude<.0001f,"Destination position mismatch");var expectedMatrix=delta*beforeWorlds[i];float matrixError=0;for(int row=0;row<4;row++)for(int col=0;col<4;col++)matrixError=UnityEngine.Mathf.Max(matrixError,UnityEngine.Mathf.Abs(t.localToWorldMatrix[row,col]-expectedMatrix[row,col]));need(matrixError<.00001f,"World matrix is not the intended rigid delta: "+t.name);
  moveEvidence.Add(new Newtonsoft.Json.Linq.JObject{["targetPath"]=(string)moves[i]["targetPath"],["transformId"]=stable(t),["beforePositionUnity"]=jvec(oldPositions[i]),["afterPositionUnity"]=jvec(t.position),["beforeRotationUnity"]=jquat(oldRotations[i]),["afterRotationUnity"]=jquat(t.rotation),["localScale"]=jvec(t.localScale),["maximumWorldMatrixError"]=matrixError});
 }
 var decorationEvidence=new Newtonsoft.Json.Linq.JArray();for(int i=0;i<decorationTargets.Count;i++){
  var t=decorationTargets[i];need((t.position-vec(adjustments[i]["afterWorldPositionUnity"])).magnitude<.0001f,"Decoration final position mismatch");var expectedMatrix=UnityEngine.Matrix4x4.Translate(decorationDeltas[i])*delta*decorationBeforeWorlds[i];float matrixError=0;for(int row=0;row<4;row++)for(int col=0;col<4;col++)matrixError=UnityEngine.Mathf.Max(matrixError,UnityEngine.Mathf.Abs(t.localToWorldMatrix[row,col]-expectedMatrix[row,col]));need(matrixError<.00001f,"Decorative world matrix differs from rigid move plus translation: "+t.name);
  decorationEvidence.Add(new Newtonsoft.Json.Linq.JObject{["targetPath"]=(string)adjustments[i]["targetPath"],["transformId"]=stable(t),["translationAfterCommonMoveUnity"]=jvec(decorationDeltas[i]),["afterPositionUnity"]=jvec(t.position),["localRotationPreserved"]=true,["localScalePreserved"]=true,["maximumWorldMatrixError"]=matrixError});
 }
 var meshEvidence=new Newtonsoft.Json.Linq.JArray();float worstBounds=0;foreach(var item in affected){var expected=item["boundsAfterUnity"];if(expected==null||expected.Type==Newtonsoft.Json.Linq.JTokenType.Null)continue;var actual=meshBounds(find((string)item["targetPath"]));float error=boundsError(actual,expected);worstBounds=UnityEngine.Mathf.Max(worstBounds,error);need(error<.003f,"Moved mesh bounds disagree: "+(string)item["sourceName"]);meshEvidence.Add(new Newtonsoft.Json.Linq.JObject{["sourceName"]=(string)item["sourceName"],["maximumBoundsErrorMetres"]=error,["minimumUnity"]=jvec(actual.min),["maximumUnity"]=jvec(actual.max)});}
 var drift=new Newtonsoft.Json.Linq.JArray();foreach(var old in originals)if(old.Key==null||!Newtonsoft.Json.Linq.JToken.DeepEquals(old.Value,read(old.Key)))drift.Add(old.Key!=null?old.Key.name+"/"+old.Key.GetType().Name:"deleted");need(drift.Count==0,"Unexpected scene component/reference change: "+drift.ToString());
 int currentCount=0;foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<UnityEngine.Transform>(true))currentCount+=1+t.GetComponents<UnityEngine.Component>().Length;need(currentCount==originals.Count,"Scene object/component count changed");
 need(sha(scenePath)==sceneSHA,"Saved scene file changed during move");need(sha(manifestPath)==inputSHA,"Manifest changed during move");
 UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);UnityEditor.Undo.FlushUndoRecordObjects();UnityEditor.Undo.CollapseUndoOperations(group);need(scene.isDirty,"Scene must retain its unsaved state");
 var receipt=new Newtonsoft.Json.Linq.JObject{["passed"]=true,["manifestSHA256"]=inputSHA,["topLevelMoves"]=moveEvidence,["decorationAdjustments"]=decorationEvidence,["meshBounds"]=meshEvidence,["topLevelTransformCount"]=targets.Count,["decorativeTranslationCount"]=decorationTargets.Count,["affectedMeshCount"]=meshCount,["maximumBoundsErrorMetres"]=worstBounds,["protectedSceneObjectsAndComponents"]=originals.Count,["allowedChanges"]="Three existing top-level Transform localPosition/localRotation; four decorative child Transform localPosition only",["projectionSuggestionsApplied"]=false,["sceneDirtyBefore"]=dirtyBefore,["sceneDirtyAfter"]=scene.isDirty,["sceneSaved"]=false,["sceneLoadedOrRefreshed"]=false,["assetsModified"]=false,["prefabSavedOrApplied"]=false,["meshMaterialColliderComponentsPreserved"]=true};
 System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"Unity_Receipt.json"),receipt.ToString());return receipt.ToString();
}catch(System.Exception ex){UnityEditor.Undo.FlushUndoRecordObjects();UnityEditor.Undo.RevertAllDownToGroup(group);var failure=new Newtonsoft.Json.Linq.JObject{["passed"]=false,["error"]=ex.ToString(),["ownMovesUndone"]=true,["sceneSaved"]=false,["sceneDirtyBefore"]=dirtyBefore,["sceneDirtyAfter"]=scene.isDirty};System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"Unity_Receipt.json"),failure.ToString());throw;}

} }
