public static class LifeDetailsIntegration { public static string Run() {
// C# 6 execute_code METHOD BODY. Additive Level04 art only; never saves the scene.
// Run under the root agent's exclusive Unity ownership after export QA passes.
// Contract: Room_Layout.objects + Materials.materials from Adult material_record.
string project=System.IO.Directory.GetParent(UnityEngine.Application.dataPath).FullName;
string source=System.IO.Path.Combine(project,"ArtSource/SharedRoom/Elder/LifeDetails_20261029/UnityExport");
string art="Assets/_MirrorOfLife/Art/ElderRoom/LifeDetails_20261029";
string previousArt="Assets/_MirrorOfLife/Art/ElderRoom/Refinement_20261028";
string doc=System.IO.Path.Combine(project,"Documentation/Verification/ElderLifeDetails_20261029");
string scenePath="Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity";
string childName="_LifeDetails_20261029";
string modelName="ElderRoom_LifeDetails.fbx";
System.Action<bool,string> need=(ok,msg)=>{if(!ok)throw new System.InvalidOperationException(msg);};
System.Func<string,string> hash=p=>{using(var h=System.Security.Cryptography.SHA256.Create())return System.BitConverter.ToString(h.ComputeHash(System.IO.File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();};
System.Func<Newtonsoft.Json.Linq.JToken,UnityEngine.Vector3> vec=t=>new UnityEngine.Vector3((float)t["x"],(float)t["y"],(float)t["z"]);
System.Func<float,bool> finite=v=>!float.IsNaN(v)&&!float.IsInfinity(v);
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
need(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode&&!UnityEditor.EditorApplication.isCompiling&&!UnityEditor.EditorApplication.isUpdating&&!scene.isDirty,"Need clean, settled Edit Mode");
need(scene.path==scenePath,"Formal Level04 required");
need(!System.IO.Directory.Exists(System.IO.Path.Combine(project,art)),"New art folder exists; inspect its receipt before retrying");
need(!System.IO.File.Exists(System.IO.Path.Combine(doc,"Backup/Level04_BeforeLifeDetails.unity.txt")),"Existing checkpoint; inspect before retry");
UnityEngine.Transform room=null;
foreach(var r in scene.GetRootGameObjects())if(r.name=="_Room3D"){need(room==null,"Ambiguous _Room3D root");room=r.transform;}
need(room!=null,"Missing _Room3D");
var parent=room.Find("_ElderRoom_Model");
need(parent!=null&&parent.Find(childName)==null,"Expected current Elder room without this patch");
need(parent.position.sqrMagnitude<1e-10f&&UnityEngine.Quaternion.Angle(parent.rotation,UnityEngine.Quaternion.identity)<.001f&&(parent.lossyScale-UnityEngine.Vector3.one).sqrMagnitude<1e-10f,"Existing room parent must be canonical identity; do not migrate it again");
var currentPrefab=UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(parent.gameObject);
need(UnityEditor.AssetDatabase.GetAssetPath(currentPrefab)==previousArt+"/Prefabs/PF_ElderRoom_Static.prefab","Unexpected existing Elder prefab source");
var layoutPath=System.IO.Path.Combine(source,"Room_Layout.json");
var materialsPath=System.IO.Path.Combine(source,"Materials.json");
var sourceModelPath=System.IO.Path.Combine(source,"Models/"+modelName);
need(System.IO.File.Exists(layoutPath)&&System.IO.File.Exists(materialsPath)&&System.IO.File.Exists(sourceModelPath),"Source export is incomplete");
var plan=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(layoutPath));
need((string)plan["targetScene"]==scenePath&&(string)plan["staticModel"]=="Models/"+modelName,"Unexpected target scene/model contract");
var rows=plan["objects"] as Newtonsoft.Json.Linq.JArray;
var materialRows=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(materialsPath))["materials"] as Newtonsoft.Json.Linq.JArray;
need(rows!=null&&rows.Count>0&&materialRows!=null&&materialRows.Count>0,"Empty additive manifest");
if(plan["additive"]!=null)need((bool)plan["additive"],"Nonadditive export rejected");
if(plan["existingObjectsChanged"]!=null)need(((Newtonsoft.Json.Linq.JArray)plan["existingObjectsChanged"]).Count==0,"Existing source object changes are outside this import");
var paths=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
var materialNames=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
int expectedMeshes=0;
foreach(var row in rows){string p=(string)row["exportPath"];string type=(string)row["type"];need(!string.IsNullOrEmpty(p)&&p.StartsWith("AssetRoot/",System.StringComparison.Ordinal)&&!p.Contains("..")&&paths.Add(p),"Invalid/duplicate exported path");need(type=="EMPTY"||type=="MESH","Only static EMPTY/MESH nodes are supported");if(row["collider"]!=null)need((string)row["collider"]=="none","Decoration must not request colliders");if(type=="MESH"){expectedMeshes++;need(row["boundsUnity"]!=null&&row["materialSlots"] is Newtonsoft.Json.Linq.JArray,"Missing mesh bounds/material slots");}}
foreach(var row in materialRows){string n=(string)row["name"];need(!string.IsNullOrEmpty(n)&&n.StartsWith("ELDERLIFE_",System.StringComparison.Ordinal)&&n.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())<0&&materialNames.Add(n),"Expected unique new ELDERLIFE_ materials");need(row["baseColorLinear"] is Newtonsoft.Json.Linq.JArray&&row["baseColorSrgb"] is Newtonsoft.Json.Linq.JArray&&row["roughness"]!=null&&row["metallic"]!=null,"Expected Adult material_record schema");need(row["images"]==null||((Newtonsoft.Json.Linq.JArray)row["images"]).Count==0,"Textured materials need explicit handling");need(row["alpha"]==null||(float)row["alpha"]>=.999f,"Transparent material not part of this patch");need(row["transmission"]==null||(float)row["transmission"]<.0001f,"Transmissive material not part of this patch");need(row["baseColorUsesNodeNetwork"]==null||!(bool)row["baseColorUsesNodeNetwork"],"Procedural color needs an explicit bake");}
foreach(var row in rows)if((string)row["type"]=="MESH")foreach(var slot in row["materialSlots"])need(materialNames.Contains((string)slot),"Source slot has no material record");
var shader=UnityEngine.Shader.Find("Universal Render Pipeline/Lit");need(shader!=null,"URP Lit unavailable");

// Capture every original scene object/component, including 2D, gameplay and refs.
// Only the target parent Transform's child list may grow.
System.Func<UnityEngine.Object,string> stable=o=>{if(o==null)return "null";string guid;long id;if(UnityEditor.EditorUtility.IsPersistent(o)&&UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out guid,out id))return guid+":"+id;return UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(o).ToString();};
System.Func<UnityEngine.Object,Newtonsoft.Json.Linq.JObject> read=o=>{
 var raw=Newtonsoft.Json.Linq.JObject.Parse(UnityEditor.EditorJsonUtility.ToJson(o));
 var body=raw[o is UnityEngine.MonoBehaviour?"MonoBehaviour":o.GetType().Name] as Newtonsoft.Json.Linq.JObject??raw;
 if(o==parent)body.Remove("m_Children");
 foreach(var p in System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OfType<Newtonsoft.Json.Linq.JProperty>(raw.Descendants())))if(p.Name=="instanceID")p.Value=0;
 var refs=new Newtonsoft.Json.Linq.JObject();var it=new UnityEditor.SerializedObject(o).GetIterator();
 while(it.Next(true))if(it.propertyType==UnityEditor.SerializedPropertyType.ObjectReference&&!(o==parent&&it.propertyPath.StartsWith("m_Children",System.StringComparison.Ordinal)))refs[it.propertyPath]=stable(it.objectReferenceValue);
 return new Newtonsoft.Json.Linq.JObject{["raw"]=raw,["refs"]=refs};
};
var originals=new System.Collections.Generic.Dictionary<UnityEngine.Object,Newtonsoft.Json.Linq.JObject>();
var oldChildren=new System.Collections.Generic.List<UnityEngine.Transform>();for(int i=0;i<parent.childCount;i++)oldChildren.Add(parent.GetChild(i));
foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<UnityEngine.Transform>(true)){originals[t.gameObject]=read(t.gameObject);foreach(var c in t.GetComponents<UnityEngine.Component>()){need(c!=null,"Existing missing script");originals[c]=read(c);}}
var inputHashes=new Newtonsoft.Json.Linq.JObject();foreach(var p in new[]{layoutPath,materialsPath,sourceModelPath})inputHashes[p]=hash(p);
var oldAssetHashes=new Newtonsoft.Json.Linq.JObject();foreach(var p in System.IO.Directory.GetFiles(System.IO.Path.Combine(project,previousArt),"*",System.IO.SearchOption.AllDirectories))oldAssetHashes[p]=hash(p);
oldAssetHashes[System.IO.Path.Combine(project,previousArt+".meta")]=hash(System.IO.Path.Combine(project,previousArt+".meta"));
System.IO.Directory.CreateDirectory(System.IO.Path.Combine(doc,"Backup"));
System.IO.File.Copy(System.IO.Path.Combine(project,scenePath),System.IO.Path.Combine(doc,"Backup/Level04_BeforeLifeDetails.unity.txt"),false);
var beforeJson=new Newtonsoft.Json.Linq.JObject();foreach(var p in originals)beforeJson[stable(p.Key)]=p.Value;
System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Level04_Protected_Before.json"),beforeJson.ToString());
System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Files_Before.json"),oldAssetHashes.ToString());
System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Source_Hashes.json"),inputHashes.ToString());
// Match the existing model's dominant rendering-layer mask instead of inventing
// a new lighting setup or changing any existing renderer/light.
var maskCounts=new System.Collections.Generic.Dictionary<uint,int>();uint lightingMask=1;int maskCount=0;
foreach(var r in parent.GetComponentsInChildren<UnityEngine.MeshRenderer>(true)){int c;maskCounts.TryGetValue(r.renderingLayerMask,out c);maskCounts[r.renderingLayerMask]=c+1;}
foreach(var p in maskCounts)if(p.Value>maskCount){maskCount=p.Value;lightingMask=p.Key;}need(maskCount>0,"Existing room has no renderers");

System.Action<string> folder=p=>{string current="Assets";string[] pieces=p.Split('/');for(int i=1;i<pieces.Length;i++){string next=current+"/"+pieces[i];if(!UnityEditor.AssetDatabase.IsValidFolder(next))UnityEditor.AssetDatabase.CreateFolder(current,pieces[i]);current=next;}};
folder(art+"/Models");folder(art+"/Materials");folder(art+"/Prefabs");
var mats=new System.Collections.Generic.Dictionary<string,UnityEngine.Material>(System.StringComparer.Ordinal);
var materialEvidence=new Newtonsoft.Json.Linq.JArray();
foreach(var row in materialRows){
 string name=(string)row["name"];var lin=(Newtonsoft.Json.Linq.JArray)row["baseColorLinear"];var srgb=(Newtonsoft.Json.Linq.JArray)row["baseColorSrgb"];
 need(lin.Count==4&&srgb.Count==4,"RGBA records required");
 for(int i=0;i<4;i++)need(finite((float)lin[i])&&finite((float)srgb[i])&&(float)lin[i]>=0&&(float)srgb[i]>=0&&(float)srgb[i]<=1,"Invalid material RGBA");
 var lc=new UnityEngine.Color((float)lin[0],(float)lin[1],(float)lin[2],(float)lin[3]);var converted=lc.gamma;
 var color=new UnityEngine.Color((float)srgb[0],(float)srgb[1],(float)srgb[2],(float)srgb[3]);
 float colorError=UnityEngine.Mathf.Max(UnityEngine.Mathf.Abs(converted.r-color.r),UnityEngine.Mathf.Abs(converted.g-color.g),UnityEngine.Mathf.Abs(converted.b-color.b),UnityEngine.Mathf.Abs(lc.a-color.a));
 need(colorError<.0002f&&color.a>=.999f,"Linear/sRGB material records disagree");
 float rough=(float)row["roughness"],metal=(float)row["metallic"];need(finite(rough)&&finite(metal)&&rough>=0&&rough<=1&&metal>=0&&metal<=1,"Invalid PBR values");
 var mat=new UnityEngine.Material(shader);mat.name=name;mat.SetColor("_BaseColor",color);if(mat.HasProperty("_Color"))mat.SetColor("_Color",color);
 mat.SetFloat("_Metallic",metal);mat.SetFloat("_Smoothness",1-rough);mat.SetFloat("_Surface",0);mat.SetFloat("_Blend",0);mat.SetFloat("_AlphaClip",0);
 mat.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.One);mat.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.Zero);mat.SetFloat("_SrcBlendAlpha",1);mat.SetFloat("_DstBlendAlpha",0);mat.SetFloat("_ZWrite",1);mat.SetFloat("_Cull",(float)UnityEngine.Rendering.CullMode.Back);
 mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.DisableKeyword("_ALPHATEST_ON");mat.SetOverrideTag("RenderType","Opaque");mat.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Geometry;
 mat.SetFloat("_ReceiveShadows",1);mat.SetShaderPassEnabled("ShadowCaster",true);mat.SetShaderPassEnabled("DepthOnly",true);mat.SetShaderPassEnabled("DepthNormals",true);
 if(metal<.1f){mat.SetFloat("_SpecularHighlights",0);mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");}
 var em=row["emissionColorLinear"] as Newtonsoft.Json.Linq.JArray;float strength=row["emissionStrength"]!=null?(float)row["emissionStrength"]:0;
 need(finite(strength)&&strength>=0,"Invalid emission strength");
 if(em!=null&&em.Count>=3&&strength>0){var ec=new UnityEngine.Color((float)em[0],(float)em[1],(float)em[2],1)*strength;mat.SetColor("_EmissionColor",ec);mat.EnableKeyword("_EMISSION");}else{mat.SetColor("_EmissionColor",UnityEngine.Color.black);mat.DisableKeyword("_EMISSION");}
 mat.enableInstancing=true;string mp=art+"/Materials/"+name+".mat";UnityEditor.AssetDatabase.CreateAsset(mat,mp);UnityEditor.AssetDatabase.SaveAssetIfDirty(mat);mats.Add(name,mat);
 materialEvidence.Add(new Newtonsoft.Json.Linq.JObject{["name"]=name,["asset"]=mp,["linearToSrgbError"]=colorError,["colorPolicy"]="Use recorded baseColorSrgb; verify against baseColorLinear.gamma once, preserve alpha"});
}
string modelPath=art+"/Models/"+modelName;
System.IO.File.Copy(sourceModelPath,System.IO.Path.Combine(project,modelPath),false);
System.IO.File.Copy(layoutPath,System.IO.Path.Combine(project,art+"/Room_Layout.json"),false);
System.IO.File.Copy(materialsPath,System.IO.Path.Combine(project,art+"/Materials.json"),false);
UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport);
var importer=UnityEditor.AssetImporter.GetAtPath(modelPath) as UnityEditor.ModelImporter;need(importer!=null,"Model import failed");
importer.materialImportMode=UnityEditor.ModelImporterMaterialImportMode.ImportStandard;importer.preserveHierarchy=true;importer.bakeAxisConversion=true;importer.isReadable=true;importer.optimizeGameObjects=false;importer.globalScale=1;importer.useFileScale=true;importer.useFileUnits=true;importer.meshCompression=UnityEditor.ModelImporterMeshCompression.Off;importer.importNormals=UnityEditor.ModelImporterNormals.Import;
importer.importCameras=false;importer.importLights=false;importer.importAnimation=false;importer.animationType=UnityEditor.ModelImporterAnimationType.None;importer.addCollider=false;
foreach(var m in mats)importer.AddRemap(new UnityEditor.AssetImporter.SourceAssetIdentifier(typeof(UnityEngine.Material),m.Key),m.Value);importer.SaveAndReimport();
var imported=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(modelPath);need(imported!=null,"Imported model unavailable");
var preview=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
string prefabPath=art+"/Prefabs/PF_ElderRoom_LifeDetails.prefab";float worst=0;int meshes=0;
var meshEvidence=new Newtonsoft.Json.Linq.JArray();
try{
 var wrapper=new UnityEngine.GameObject(childName);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wrapper,preview);
 var model=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(imported,wrapper.transform);model.name="Model";
 var covered=new System.Collections.Generic.HashSet<UnityEngine.Transform>();covered.Add(model.transform);
 foreach(var row in rows){
  string p=(string)row["exportPath"];var t=model.transform.Find(p);need(t!=null,"Missing exact exportPath: "+p);t.gameObject.SetActive(true);
  for(var q=t;q!=null&&q!=wrapper.transform;q=q.parent)covered.Add(q);
  if((string)row["type"]!="MESH"){need(t.GetComponent<UnityEngine.Renderer>()==null&&t.GetComponent<UnityEngine.MeshFilter>()==null,"EMPTY row contains geometry");continue;}
  var f=t.GetComponent<UnityEngine.MeshFilter>();var r=t.GetComponent<UnityEngine.MeshRenderer>();need(f!=null&&r!=null&&f.sharedMesh!=null&&f.sharedMesh.isReadable,"Missing readable mesh: "+p);
  var vs=f.sharedMesh.vertices;need(vs.Length>0,"Empty exported mesh");var b=new UnityEngine.Bounds(t.TransformPoint(vs[0]),UnityEngine.Vector3.zero);foreach(var v in vs){need(finite(v.x)&&finite(v.y)&&finite(v.z),"Nonfinite imported vertex");b.Encapsulate(t.TransformPoint(v));}
  float e=UnityEngine.Mathf.Max((b.min-vec(row["boundsUnity"]["minimumUnity"])).magnitude,(b.max-vec(row["boundsUnity"]["maximumUnity"])).magnitude);worst=UnityEngine.Mathf.Max(worst,e);need(e<.003f,"Canonical bounds mismatch: "+p+" error="+e);
  var expected=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);foreach(var n in row["materialSlots"])expected.Add((string)n);
  var actual=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);need(f.sharedMesh.subMeshCount==r.sharedMaterials.Length,"Submesh/material count mismatch: "+p);
  var unusedImported=new Newtonsoft.Json.Linq.JArray();
  int triangles=0;for(int sm=0;sm<f.sharedMesh.subMeshCount;sm++){var mat=r.sharedMaterials[sm];need(mat!=null&&mats.ContainsKey(mat.name)&&mat==mats[mat.name],"Incorrect material mapping: "+p);var ix=f.sharedMesh.GetTriangles(sm);need(ix.Length%3==0,"Nontriangle submesh");triangles+=ix.Length/3;if(ix.Length>0){need(expected.Contains(mat.name),"Unexpected used material: "+p+"/"+mat.name);actual.Add(mat.name);}else unusedImported.Add(mat.name);}
  need(triangles>0&&actual.Count>0,"No rendered triangles");
  // Unity may prune unused source slots or reorder slots with the submeshes.
  // This manifest already lists USED source material names, so their set must
  // match exactly. Extra zero-triangle imported slots are harmless and logged.
  // Do not overwrite sharedMaterials with the original Blender slot sequence.
  need(actual.SetEquals(expected),"Used material set mismatch: "+p);
  var used=new Newtonsoft.Json.Linq.JArray();foreach(var n in actual)used.Add(n);
  meshEvidence.Add(new Newtonsoft.Json.Linq.JObject{["sourceName"]=(string)row["sourceName"],["exportPath"]=p,["boundsErrorMetres"]=e,["triangles"]=triangles,["usedMaterialNames"]=used,["unusedImportedMaterialSlots"]=unusedImported});
  r.renderingLayerMask=lightingMask;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;r.receiveShadows=true;meshes++;
 }
 foreach(var t in wrapper.GetComponentsInChildren<UnityEngine.Transform>(true)){t.gameObject.layer=parent.gameObject.layer;if(t!=wrapper.transform)need(covered.Contains(t),"Unmanifested model node: "+t.name);foreach(var c in t.GetComponents<UnityEngine.Component>())need(c is UnityEngine.Transform||c is UnityEngine.MeshFilter||c is UnityEngine.MeshRenderer,"Unexpected component in static patch");}
 need(meshes==expectedMeshes&&wrapper.GetComponentsInChildren<UnityEngine.MeshRenderer>(true).Length==expectedMeshes,"Unexpected mesh count");
 need(wrapper.GetComponentsInChildren<UnityEngine.Collider>(true).Length==0&&wrapper.GetComponentsInChildren<UnityEngine.MonoBehaviour>(true).Length==0,"No new colliders/scripts allowed");
 need(UnityEditor.PrefabUtility.SaveAsPrefabAsset(wrapper,prefabPath)!=null,"Prefab save failed");
}finally{UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);}

// Only now mutate the scene, after the standalone prefab has passed validation.
need(!scene.isDirty,"Asset preparation unexpectedly dirtied the active scene");
UnityEditor.Undo.IncrementCurrentGroup();int group=UnityEditor.Undo.GetCurrentGroup();UnityEditor.Undo.SetCurrentGroupName("Add Elder room life details");
try{
 var instance=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(prefabPath),parent);
 UnityEditor.Undo.RegisterCreatedObjectUndo(instance,"Add requested Elder life details");instance.name=childName;
 need(instance.transform.localPosition.sqrMagnitude<1e-10f&&UnityEngine.Quaternion.Angle(instance.transform.localRotation,UnityEngine.Quaternion.identity)<.001f&&(instance.transform.localScale-UnityEngine.Vector3.one).sqrMagnitude<1e-10f,"Patch must have identity placement");
 need(parent.childCount==oldChildren.Count+1&&parent.GetChild(parent.childCount-1)==instance.transform,"Expected exactly one appended child");for(int i=0;i<oldChildren.Count;i++)need(parent.GetChild(i)==oldChildren[i],"Original child identity/order changed");
 var differences=new Newtonsoft.Json.Linq.JArray();foreach(var p in originals)if(p.Key==null||!Newtonsoft.Json.Linq.JToken.DeepEquals(p.Value,read(p.Key)))differences.Add(p.Key!=null?p.Key.name+"/"+p.Key.GetType().Name:"deleted");need(differences.Count==0,"Original scene serialization drift: "+differences.ToString());
 foreach(var f in oldAssetHashes.Properties())need(System.IO.File.Exists(f.Name)&&hash(f.Name)==(string)f.Value,"Old Elder asset changed: "+f.Name);
 foreach(var f in inputHashes.Properties())need(hash(f.Name)==(string)f.Value,"Source export changed during import: "+f.Name);
 need(hash(System.IO.Path.Combine(project,scenePath))==hash(System.IO.Path.Combine(doc,"Backup/Level04_BeforeLifeDetails.unity.txt")),"Saved Level04 changed unexpectedly before review");
 var receipt=new Newtonsoft.Json.Linq.JObject{["passed"]=true,["scene"]=scenePath,["parentPath"]="_Room3D/_ElderRoom_Model",["child"]=childName,["prefab"]=prefabPath,["originalObjectsProtected"]=originals.Count,["existingAssetFilesProtected"]=oldAssetHashes.Count,["originalChildCount"]=oldChildren.Count,["appendedChildCount"]=1,["sourceManifestNodes"]=rows.Count,["meshes"]=meshes,["newMaterials"]=mats.Count,["newColliders"]=0,["newScripts"]=0,["maximumBoundsErrorMetres"]=worst,["renderingLayerMask"]=lightingMask,["inputSHA256"]=inputHashes,["sceneSaved"]=false,["nextStep"]="Inspect actual scene/screenshots, then save Level04 separately; no existing prefab was overwritten."};
 System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Material_Verification.json"),materialEvidence.ToString());
 System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Mesh_Verification.json"),meshEvidence.ToString());
 System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Integration_Receipt.json"),receipt.ToString());
 UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);UnityEditor.Undo.CollapseUndoOperations(group);return receipt.ToString();
}catch(System.Exception ex){UnityEditor.Undo.RevertAllDownToGroup(group);System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Integration_Failed.txt"),ex.ToString()+"\nOnly new art assets may remain; review them before retry. Original scene mutation was undone.");throw;}

} }