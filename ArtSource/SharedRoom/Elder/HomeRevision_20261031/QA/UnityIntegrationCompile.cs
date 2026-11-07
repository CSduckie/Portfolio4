public static class ElderHomeIntegration { public static string Run() {
// C# 6 execute_code METHOD BODY. Root agent owns execution and final scene save.
// Full static room replacement; archive old model, preserve all gameplay roots.
string project=System.IO.Directory.GetParent(UnityEngine.Application.dataPath).FullName;
string source=System.IO.Path.Combine(project,"ArtSource/SharedRoom/Elder/HomeRevision_20261031/UnityExport");
string art="Assets/_MirrorOfLife/Art/ElderRoom/HomeRevision_20261031";
string doc=System.IO.Path.Combine(project,"Documentation/Verification/ElderHomeRevision_20261031");
string scenePath="Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity";
string modelName="ElderRoom_Static.fbx";
string archiveName="_ElderRoom_Model_ArchiveRev7";
string[] oldArtFolders={"Assets/_MirrorOfLife/Art/ElderRoom/Refinement_20261028","Assets/_MirrorOfLife/Art/ElderRoom/LifeDetails_20261029"};
float canePaddingPerSide=0; // Filled from reviewed Cane_WorldMesh.colliderPaddingMetres.
System.Action<bool,string> need=(ok,msg)=>{if(!ok)throw new System.InvalidOperationException(msg);};
System.Func<string,string> hash=p=>{using(var h=System.Security.Cryptography.SHA256.Create())return System.BitConverter.ToString(h.ComputeHash(System.IO.File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();};
System.Func<float,bool> finite=v=>!float.IsNaN(v)&&!float.IsInfinity(v);
System.Func<Newtonsoft.Json.Linq.JToken,UnityEngine.Vector3> vec=t=>t is Newtonsoft.Json.Linq.JArray?new UnityEngine.Vector3((float)t[0],(float)t[1],(float)t[2]):new UnityEngine.Vector3((float)t["x"],(float)t["y"],(float)t["z"]);
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
need(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode&&!UnityEditor.EditorApplication.isCompiling&&!UnityEditor.EditorApplication.isUpdating&&!scene.isDirty,"Need clean, settled Edit Mode");
need(scene.path==scenePath,"Formal Level04 required");
need(!System.IO.Directory.Exists(System.IO.Path.Combine(project,art)),"Revision asset folder exists; inspect its receipt before retrying");
need(!System.IO.File.Exists(System.IO.Path.Combine(doc,"Backup/Level04_BeforeHomeRevision.unity.txt")),"Checkpoint already exists; review before retry");
UnityEngine.Transform room=null;
foreach(var root in scene.GetRootGameObjects())if(root.name=="_Room3D"){need(room==null,"Ambiguous room root");room=root.transform;}
need(room!=null,"Missing _Room3D");
var oldModel=room.Find("_ElderRoom_Model");
need(oldModel!=null&&oldModel.gameObject.activeSelf&&room.Find(archiveName)==null,"Expected active revision7 room without archive");
need(room.position.sqrMagnitude<1e-10f&&UnityEngine.Quaternion.Angle(room.rotation,UnityEngine.Quaternion.identity)<.001f&&(room.lossyScale-UnityEngine.Vector3.one).sqrMagnitude<1e-10f,"_Room3D is not canonical identity");
need(oldModel.position.sqrMagnitude<1e-10f&&UnityEngine.Quaternion.Angle(oldModel.rotation,UnityEngine.Quaternion.identity)<.001f&&(oldModel.lossyScale-UnityEngine.Vector3.one).sqrMagnitude<1e-10f,"Old room model is not canonical identity");
foreach(var t in oldModel.GetComponentsInChildren<UnityEngine.Transform>(true))foreach(var c in t.GetComponents<UnityEngine.Component>())need(c is UnityEngine.Transform||c is UnityEngine.MeshFilter||c is UnityEngine.MeshRenderer||c is UnityEngine.MeshCollider||c is UnityEngine.BoxCollider,"Old room contains missing script/behavior/dynamic component; cannot deactivate: "+t.name);
var caneRoot=room.Find("ElderSupplies/InheritedBat_WalkingSupport");
need(caneRoot!=null&&!caneRoot.IsChildOf(oldModel),"Cane root must remain outside archived static model");
var caneBody=caneRoot.Find("Body");need(caneBody!=null,"Missing original cane Body");
var caneFilter=caneBody.GetComponent<UnityEngine.MeshFilter>();var caneRenderer=caneBody.GetComponent<UnityEngine.MeshRenderer>();var caneBox=caneRoot.GetComponent<UnityEngine.BoxCollider>();
need(caneFilter!=null&&caneRenderer!=null&&caneBox!=null&&caneRoot.GetComponents<UnityEngine.BoxCollider>().Length==1,"Expected existing cane mesh/renderer/root BoxCollider");
need((caneRoot.lossyScale-UnityEngine.Vector3.one).sqrMagnitude<1e-10f,"Cane collider padding expects the preserved metre-scale functional root");
need(caneBody.GetComponents<UnityEngine.MeshFilter>().Length==1&&caneBody.GetComponents<UnityEngine.MeshRenderer>().Length==1,"Ambiguous cane Body components");
var caneBodyWorldBefore=caneBody.localToWorldMatrix;var caneRootWorldBefore=caneRoot.localToWorldMatrix;
var oldCaneMesh=caneFilter.sharedMesh;var oldCaneMaterials=caneRenderer.sharedMaterials;var oldBoxCenter=caneBox.center;var oldBoxSize=caneBox.size;
var layoutPath=System.IO.Path.Combine(source,"Room_Layout.json");var materialsPath=System.IO.Path.Combine(source,"Materials.json");var sourceModelPath=System.IO.Path.Combine(source,"Models/"+modelName);var canePath=System.IO.Path.Combine(source,"Cane_WorldMesh.json");
foreach(var p in new[]{layoutPath,materialsPath,sourceModelPath,canePath})need(System.IO.File.Exists(p),"Incomplete package: "+p);
var plan=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(layoutPath));
var rows=plan["objects"] as Newtonsoft.Json.Linq.JArray;
var materialRows=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(materialsPath))["materials"] as Newtonsoft.Json.Linq.JArray;
var caneData=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(canePath));
var caneVertices=caneData["vertices"] as Newtonsoft.Json.Linq.JArray;var caneSubmeshes=caneData["submeshes"] as Newtonsoft.Json.Linq.JArray;
need(rows!=null&&rows.Count>0&&materialRows!=null&&materialRows.Count>0&&caneVertices!=null&&caneVertices.Count>2&&caneSubmeshes!=null&&caneSubmeshes.Count>0,"Empty source contracts");
need((int)plan["revision"]==8&&(bool)plan["fullStaticRoom"]&&(bool)plan["roofDefaultVisible"],"Expected complete revision8 static room with visible roof");
need((string)caneData["rootPath"]=="_Room3D/ElderSupplies/InheritedBat_WalkingSupport"&&(bool)caneData["preserveRootTRS"]&&(bool)caneData["preserveBodyTRS"]&&(bool)caneData["adaptOriginalRootCollider"]&&(string)caneData["itemId"]=="baseball_bat","Unexpected cane integration contract");
need(((string)caneData["coordinateSpace"]).StartsWith("Unity world",System.StringComparison.Ordinal),"Cane vertices must be canonical Unity world coordinates");
canePaddingPerSide=(float)caneData["colliderPaddingMetres"];need(finite(canePaddingPerSide)&&canePaddingPerSide>=0&&canePaddingPerSide<=.02f,"Cane padding outside reviewed small range");
if(plan["targetScene"]!=null)need((string)plan["targetScene"]==scenePath,"Wrong scene contract");
if(plan["staticModel"]!=null)need((string)plan["staticModel"]=="Models/"+modelName,"Wrong static model contract");
var paths=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
var materialNames=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
var newMaterialNames=new System.Collections.Generic.HashSet<string>(new[]{"ELDERHOME_Wood","ELDERHOME_DarkWood","ELDERHOME_TVBlack","ELDERHOME_Screen","ELDERHOME_Fruit","ELDERHOME_FruitLeaf"},System.StringComparer.Ordinal);
var seenNewMaterials=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
int expectedMeshes=0,expectedMeshColliders=0,expectedBoxes=0;
foreach(var row in rows){
 string p=(string)row["exportPath"],type=(string)row["type"],name=(string)row["sourceName"],mode=(string)row["collider"];
 need(!string.IsNullOrEmpty(p)&&p.StartsWith("AssetRoot/",System.StringComparison.Ordinal)&&!p.Contains("..")&&paths.Add(p),"Invalid/duplicate exportPath");
 need(type=="EMPTY"||type=="MESH","Static type required");need(mode=="mesh"||mode=="box"||mode=="none","Unknown collider policy");
 need(name!="Mirror_Surface"&&!name.StartsWith("Elder_Functional_",System.StringComparison.Ordinal)&&!name.StartsWith("Elder_Preview_ProjectionBlock",System.StringComparison.Ordinal)&&name!="ELDERHOME_WalkingCane","Functional visual included in full static package: "+name);
 if(type=="EMPTY"){need(mode=="none","Empty node cannot own generated collider");continue;}
 expectedMeshes++;need(row["boundsUnity"]!=null&&row["materialSlots"] is Newtonsoft.Json.Linq.JArray,"Missing mesh contract");
 if(name.StartsWith("Floor_",System.StringComparison.Ordinal))need(mode=="none","Visual floor must not gain a duplicate collider");
 if(mode=="mesh")expectedMeshColliders++;
 if(mode=="box"){need(name=="ELDERHOME_TVConsole_Case"||name=="ELDERHOME_Reading_Footstool","Box collider is only reviewed for TV cabinet/footstool");expectedBoxes++;}
}
need(expectedBoxes==2,"Expected the two reviewed new box colliders");
System.Func<string,string> existingMaterialPath=name=>{foreach(var folder in oldArtFolders){string p=folder+"/Materials/"+name+".mat";if(System.IO.File.Exists(System.IO.Path.Combine(project,p)))return p;}return null;};
foreach(var row in materialRows){string name=(string)row["name"];need(!string.IsNullOrEmpty(name)&&name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())<0&&materialNames.Add(name),"Unsafe/duplicate material name");if(newMaterialNames.Contains(name)){seenNewMaterials.Add(name);need(row["baseColorLinear"] is Newtonsoft.Json.Linq.JArray&&row["baseColorSrgb"] is Newtonsoft.Json.Linq.JArray&&row["roughness"]!=null&&row["metallic"]!=null,"New material_record fields missing");need(row["images"]==null||((Newtonsoft.Json.Linq.JArray)row["images"]).Count==0,"New textured material unsupported");need(row["alpha"]==null||(float)row["alpha"]>=.999f,"New transparent material unsupported");need(row["transmission"]==null||(float)row["transmission"]<.0001f,"New transmission unsupported");}else need(existingMaterialPath(name)!=null,"Missing existing material; only six ELDERHOME materials may be created: "+name);}
need(seenNewMaterials.SetEquals(newMaterialNames),"New six-material set changed");
foreach(var row in rows)if((string)row["type"]=="MESH")foreach(var n in row["materialSlots"])need(materialNames.Contains((string)n),"Unknown static material");
foreach(var sm in caneSubmeshes)need(materialNames.Contains((string)sm["material"])&&sm["triangles"] is Newtonsoft.Json.Linq.JArray,"Unknown cane submesh material/indices");
// The reviewed cane consists of closed outward-facing components. Swapping
// Blender Y/Z has determinant -1, so the exporter must reverse triangle order.
// Catch an uncorrected reflection before creating any project assets.
double signedCaneVolume=0;var caneOrigin=vec(caneData["boundsUnity"]["centerUnity"]);
foreach(var sm in caneSubmeshes){var ix=(Newtonsoft.Json.Linq.JArray)sm["triangles"];need(ix.Count>0&&ix.Count%3==0,"Invalid cane triangles");for(int j=0;j<ix.Count;j+=3){int ia=(int)ix[j],ib=(int)ix[j+1],ic=(int)ix[j+2];need(ia>=0&&ib>=0&&ic>=0&&ia<caneVertices.Count&&ib<caneVertices.Count&&ic<caneVertices.Count,"Cane index out of range");var a=vec(caneVertices[ia])-caneOrigin;var b=vec(caneVertices[ib])-caneOrigin;var c=vec(caneVertices[ic])-caneOrigin;signedCaneVolume+=UnityEngine.Vector3.Dot(a,UnityEngine.Vector3.Cross(b,c))/6.0;}}
need(signedCaneVolume>1e-9,"Cane world mesh has inward/reversed winding; fix Blender-to-Unity triangle order in source export first");
var shader=UnityEngine.Shader.Find("Universal Render Pipeline/Lit");need(shader!=null,"URP Lit unavailable");

// Exact allowed serialized fields. All other old objects/components/refs protected.
var allowed=new System.Collections.Generic.Dictionary<UnityEngine.Object,System.Collections.Generic.HashSet<string>>();
allowed[room]=new System.Collections.Generic.HashSet<string>(new[]{"m_Children"});
allowed[oldModel.gameObject]=new System.Collections.Generic.HashSet<string>(new[]{"m_Name","m_IsActive"});
allowed[caneFilter]=new System.Collections.Generic.HashSet<string>(new[]{"m_Mesh"});
allowed[caneRenderer]=new System.Collections.Generic.HashSet<string>(new[]{"m_Materials"});
allowed[caneBox]=new System.Collections.Generic.HashSet<string>(new[]{"m_Center","m_Size"});
System.Func<UnityEngine.Object,string> stable=o=>{if(o==null)return "null";string guid;long id;if(UnityEditor.EditorUtility.IsPersistent(o)&&UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out guid,out id))return guid+":"+id;return UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(o).ToString();};
System.Func<UnityEngine.Object,Newtonsoft.Json.Linq.JObject> read=o=>{
 var raw=Newtonsoft.Json.Linq.JObject.Parse(UnityEditor.EditorJsonUtility.ToJson(o));var body=raw[o is UnityEngine.MonoBehaviour?"MonoBehaviour":o.GetType().Name] as Newtonsoft.Json.Linq.JObject??raw;
 System.Collections.Generic.HashSet<string> exceptions;allowed.TryGetValue(o,out exceptions);if(exceptions!=null)foreach(var field in exceptions)body.Remove(field);
 foreach(var p in System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OfType<Newtonsoft.Json.Linq.JProperty>(raw.Descendants())))if(p.Name=="instanceID")p.Value=0;
 var refs=new Newtonsoft.Json.Linq.JObject();var it=new UnityEditor.SerializedObject(o).GetIterator();while(it.Next(true))if(it.propertyType==UnityEditor.SerializedPropertyType.ObjectReference){bool skip=false;if(exceptions!=null)foreach(var field in exceptions)if(it.propertyPath==field||it.propertyPath.StartsWith(field+".",System.StringComparison.Ordinal)){skip=true;break;}if(!skip)refs[it.propertyPath]=stable(it.objectReferenceValue);}
 return new Newtonsoft.Json.Linq.JObject{["raw"]=raw,["refs"]=refs};
};
var originals=new System.Collections.Generic.Dictionary<UnityEngine.Object,Newtonsoft.Json.Linq.JObject>();
foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<UnityEngine.Transform>(true)){originals[t.gameObject]=read(t.gameObject);foreach(var c in t.GetComponents<UnityEngine.Component>()){need(c!=null,"Existing missing script");originals[c]=read(c);}}
var oldChildren=new System.Collections.Generic.List<UnityEngine.Transform>();for(int i=0;i<room.childCount;i++)oldChildren.Add(room.GetChild(i));
var inputHashes=new Newtonsoft.Json.Linq.JObject();foreach(var p in new[]{layoutPath,materialsPath,sourceModelPath,canePath})inputHashes[p]=hash(p);
var oldAssets=new Newtonsoft.Json.Linq.JObject();foreach(var folder in oldArtFolders){need(System.IO.Directory.Exists(System.IO.Path.Combine(project,folder)),"Old material folder missing");foreach(var p in System.IO.Directory.GetFiles(System.IO.Path.Combine(project,folder),"*",System.IO.SearchOption.AllDirectories))oldAssets[p]=hash(p);string meta=System.IO.Path.Combine(project,folder+".meta");oldAssets[meta]=hash(meta);}
System.IO.Directory.CreateDirectory(System.IO.Path.Combine(doc,"Backup"));
System.IO.File.Copy(System.IO.Path.Combine(project,scenePath),System.IO.Path.Combine(doc,"Backup/Level04_BeforeHomeRevision.unity.txt"),false);
var beforeJson=new Newtonsoft.Json.Linq.JObject();foreach(var p in originals)beforeJson[stable(p.Key)]=p.Value;
System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Level04_Protected_Before.json"),beforeJson.ToString());System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Files_Before.json"),oldAssets.ToString());System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Source_Hashes.json"),inputHashes.ToString());
var caneBefore=new Newtonsoft.Json.Linq.JObject{["root"]=stable(caneRoot),["body"]=stable(caneBody),["meshFilter"]=stable(caneFilter),["renderer"]=stable(caneRenderer),["boxCollider"]=stable(caneBox),["oldMesh"]=stable(oldCaneMesh),["bodyTRS"]=UnityEditor.EditorJsonUtility.ToJson(caneBody),["rootTRS"]=UnityEditor.EditorJsonUtility.ToJson(caneRoot),["boxCenter"]=UnityEngine.JsonUtility.ToJson(oldBoxCenter),["boxSize"]=UnityEngine.JsonUtility.ToJson(oldBoxSize)};
System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Cane_Before.json"),caneBefore.ToString());
var maskCounts=new System.Collections.Generic.Dictionary<uint,int>();uint lightingMask=1;int maskCount=0;foreach(var r in oldModel.GetComponentsInChildren<UnityEngine.MeshRenderer>(true)){int c;maskCounts.TryGetValue(r.renderingLayerMask,out c);maskCounts[r.renderingLayerMask]=c+1;}foreach(var p in maskCounts)if(p.Value>maskCount){maskCount=p.Value;lightingMask=p.Key;}need(maskCount>0,"Old model has no renderers");

System.Action<string> folderCreate=p=>{string current="Assets";string[] parts=p.Split('/');for(int i=1;i<parts.Length;i++){string next=current+"/"+parts[i];if(!UnityEditor.AssetDatabase.IsValidFolder(next))UnityEditor.AssetDatabase.CreateFolder(current,parts[i]);current=next;}};
folderCreate(art+"/Models");folderCreate(art+"/Materials");folderCreate(art+"/FunctionalMeshes");folderCreate(art+"/Prefabs");
var mats=new System.Collections.Generic.Dictionary<string,UnityEngine.Material>(System.StringComparer.Ordinal);int created=0,reused=0;
var materialEvidence=new Newtonsoft.Json.Linq.JArray();
foreach(var row in materialRows){
 string name=(string)row["name"];string existing=existingMaterialPath(name);
 if(!newMaterialNames.Contains(name)){var reusedMat=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(existing);need(reusedMat!=null,"Cannot load existing material: "+name);mats.Add(name,reusedMat);reused++;materialEvidence.Add(new Newtonsoft.Json.Linq.JObject{["name"]=name,["asset"]=existing,["reused"]=true});continue;}
 var lin=(Newtonsoft.Json.Linq.JArray)row["baseColorLinear"];var srgb=(Newtonsoft.Json.Linq.JArray)row["baseColorSrgb"];need(lin.Count==4&&srgb.Count==4,"RGBA required");for(int i=0;i<4;i++)need(finite((float)lin[i])&&finite((float)srgb[i])&&(float)lin[i]>=0&&(float)srgb[i]>=0&&(float)srgb[i]<=1,"Invalid material RGBA");
 var lc=new UnityEngine.Color((float)lin[0],(float)lin[1],(float)lin[2],(float)lin[3]);var gamma=lc.gamma;var color=new UnityEngine.Color((float)srgb[0],(float)srgb[1],(float)srgb[2],(float)srgb[3]);float error=UnityEngine.Mathf.Max(UnityEngine.Mathf.Abs(gamma.r-color.r),UnityEngine.Mathf.Abs(gamma.g-color.g),UnityEngine.Mathf.Abs(gamma.b-color.b),UnityEngine.Mathf.Abs(lc.a-color.a));need(error<.0002f&&color.a>=.999f,"Linear/sRGB disagreement");
 float rough=(float)row["roughness"],metal=(float)row["metallic"];need(finite(rough)&&finite(metal)&&rough>=0&&rough<=1&&metal>=0&&metal<=1,"Invalid PBR values");
 var mat=new UnityEngine.Material(shader);mat.name=name;mat.SetColor("_BaseColor",color);if(mat.HasProperty("_Color"))mat.SetColor("_Color",color);mat.SetFloat("_Metallic",metal);mat.SetFloat("_Smoothness",1-rough);mat.SetFloat("_Surface",0);mat.SetFloat("_Blend",0);mat.SetFloat("_AlphaClip",0);mat.SetFloat("_SrcBlend",1);mat.SetFloat("_DstBlend",0);mat.SetFloat("_SrcBlendAlpha",1);mat.SetFloat("_DstBlendAlpha",0);mat.SetFloat("_ZWrite",1);mat.SetFloat("_Cull",2);mat.SetFloat("_ReceiveShadows",1);mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.DisableKeyword("_ALPHATEST_ON");mat.SetOverrideTag("RenderType","Opaque");mat.renderQueue=2000;mat.SetShaderPassEnabled("ShadowCaster",true);mat.SetShaderPassEnabled("DepthOnly",true);mat.SetShaderPassEnabled("DepthNormals",true);
 if(metal<.1f){mat.SetFloat("_SpecularHighlights",0);mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");}
 var em=row["emissionColorLinear"] as Newtonsoft.Json.Linq.JArray;float strength=row["emissionStrength"]!=null?(float)row["emissionStrength"]:0;need(finite(strength)&&strength>=0,"Invalid emission");if(em!=null&&em.Count>=3&&strength>0){mat.SetColor("_EmissionColor",new UnityEngine.Color((float)em[0],(float)em[1],(float)em[2],1)*strength);mat.EnableKeyword("_EMISSION");}else{mat.SetColor("_EmissionColor",UnityEngine.Color.black);mat.DisableKeyword("_EMISSION");}
 mat.enableInstancing=true;string mp=art+"/Materials/"+name+".mat";UnityEditor.AssetDatabase.CreateAsset(mat,mp);UnityEditor.AssetDatabase.SaveAssetIfDirty(mat);mats.Add(name,mat);created++;materialEvidence.Add(new Newtonsoft.Json.Linq.JObject{["name"]=name,["asset"]=mp,["reused"]=false,["linearToSrgbError"]=error});
}
need(created==6,"Unexpected material creation count");
string modelPath=art+"/Models/"+modelName;
System.IO.File.Copy(sourceModelPath,System.IO.Path.Combine(project,modelPath),false);foreach(var file in new[]{"Room_Layout.json","Materials.json","Cane_WorldMesh.json"})System.IO.File.Copy(System.IO.Path.Combine(source,file),System.IO.Path.Combine(project,art+"/"+file),false);
UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport);
var importer=UnityEditor.AssetImporter.GetAtPath(modelPath) as UnityEditor.ModelImporter;need(importer!=null,"Model import failed");importer.materialImportMode=UnityEditor.ModelImporterMaterialImportMode.ImportStandard;importer.preserveHierarchy=true;importer.bakeAxisConversion=true;importer.isReadable=true;importer.optimizeGameObjects=false;importer.globalScale=1;importer.useFileScale=true;importer.useFileUnits=true;importer.meshCompression=UnityEditor.ModelImporterMeshCompression.Off;importer.importNormals=UnityEditor.ModelImporterNormals.Import;importer.importCameras=false;importer.importLights=false;importer.importAnimation=false;importer.animationType=UnityEditor.ModelImporterAnimationType.None;importer.addCollider=false;foreach(var m in mats)importer.AddRemap(new UnityEditor.AssetImporter.SourceAssetIdentifier(typeof(UnityEngine.Material),m.Key),m.Value);importer.SaveAndReimport();
var imported=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(modelPath);need(imported!=null,"Imported model unavailable");
var preview=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();string prefabPath=art+"/Prefabs/PF_ElderRoom_Static.prefab";float worst=0;int meshes=0,meshColliders=0,boxes=0;
var meshEvidence=new Newtonsoft.Json.Linq.JArray();
try{
 var wrapper=new UnityEngine.GameObject("_ElderRoom_Model");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wrapper,preview);var model=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(imported,wrapper.transform);model.name="Model";
 var covered=new System.Collections.Generic.HashSet<UnityEngine.Transform>();covered.Add(model.transform);
 foreach(var row in rows){
  string p=(string)row["exportPath"];var t=model.transform.Find(p);need(t!=null,"Missing exact exportPath: "+p);t.gameObject.SetActive(row["defaultVisible"]==null||(bool)row["defaultVisible"]);for(var q=t;q!=null&&q!=wrapper.transform;q=q.parent)covered.Add(q);
  if((string)row["type"]!="MESH"){need(t.GetComponent<UnityEngine.Renderer>()==null&&t.GetComponent<UnityEngine.MeshFilter>()==null,"EMPTY row contains geometry");continue;}
  var f=t.GetComponent<UnityEngine.MeshFilter>();var r=t.GetComponent<UnityEngine.MeshRenderer>();need(f!=null&&r!=null&&f.sharedMesh!=null&&f.sharedMesh.isReadable,"Missing readable mesh: "+p);var vs=f.sharedMesh.vertices;need(vs.Length>0,"Empty mesh");var b=new UnityEngine.Bounds(t.TransformPoint(vs[0]),UnityEngine.Vector3.zero);foreach(var v in vs){need(finite(v.x)&&finite(v.y)&&finite(v.z),"Nonfinite vertex");b.Encapsulate(t.TransformPoint(v));}float e=UnityEngine.Mathf.Max((b.min-vec(row["boundsUnity"]["minimumUnity"])).magnitude,(b.max-vec(row["boundsUnity"]["maximumUnity"])).magnitude);worst=UnityEngine.Mathf.Max(worst,e);need(e<.003f,"Canonical bounds mismatch: "+p+" error="+e);
  var expected=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);foreach(var n in row["materialSlots"])expected.Add((string)n);var actual=new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);var unused=new Newtonsoft.Json.Linq.JArray();need(f.sharedMesh.subMeshCount==r.sharedMaterials.Length,"Submesh/material count mismatch: "+p);int triangles=0;
  for(int sm=0;sm<f.sharedMesh.subMeshCount;sm++){var mat=r.sharedMaterials[sm];need(mat!=null&&mats.ContainsKey(mat.name)&&mat==mats[mat.name],"Wrong material mapping: "+p);var ix=f.sharedMesh.GetTriangles(sm);triangles+=ix.Length/3;if(ix.Length>0){need(expected.Contains(mat.name),"Unexpected used material: "+p);actual.Add(mat.name);}else unused.Add(mat.name);}
  need(triangles>0&&actual.SetEquals(expected),"Used material set mismatch: "+p);r.renderingLayerMask=lightingMask;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;r.receiveShadows=true;
  string mode=(string)row["collider"];if(mode=="mesh"){var c=t.gameObject.AddComponent<UnityEngine.MeshCollider>();c.sharedMesh=f.sharedMesh;c.convex=false;c.isTrigger=false;meshColliders++;}else if(mode=="box"){var c=t.gameObject.AddComponent<UnityEngine.BoxCollider>();c.center=f.sharedMesh.bounds.center;c.size=f.sharedMesh.bounds.size;c.isTrigger=false;boxes++;}
  var used=new Newtonsoft.Json.Linq.JArray();foreach(var n in actual)used.Add(n);meshEvidence.Add(new Newtonsoft.Json.Linq.JObject{["sourceName"]=(string)row["sourceName"],["exportPath"]=p,["boundsErrorMetres"]=e,["triangles"]=triangles,["usedMaterialNames"]=used,["unusedImportedSlots"]=unused,["collider"]=mode});meshes++;
 }
 foreach(var t in wrapper.GetComponentsInChildren<UnityEngine.Transform>(true)){t.gameObject.layer=oldModel.gameObject.layer;if(t!=wrapper.transform)need(covered.Contains(t),"Unmanifested model node: "+t.name);foreach(var c in t.GetComponents<UnityEngine.Component>())need(c is UnityEngine.Transform||c is UnityEngine.MeshFilter||c is UnityEngine.MeshRenderer||c is UnityEngine.MeshCollider||c is UnityEngine.BoxCollider,"Unexpected behavior/dynamic component in static room");}
 need(meshes==expectedMeshes&&wrapper.GetComponentsInChildren<UnityEngine.MeshRenderer>(true).Length==expectedMeshes,"Unexpected mesh count");need(meshColliders==expectedMeshColliders&&boxes==expectedBoxes&&wrapper.GetComponentsInChildren<UnityEngine.Collider>(true).Length==meshColliders+boxes,"Collider count mismatch");need(wrapper.GetComponentsInChildren<UnityEngine.MonoBehaviour>(true).Length==0&&wrapper.GetComponentsInChildren<UnityEngine.Animator>(true).Length==0&&wrapper.GetComponentsInChildren<UnityEngine.Animation>(true).Length==0,"Unexpected animation/script");need(UnityEditor.PrefabUtility.SaveAsPrefabAsset(wrapper,prefabPath)!=null,"Prefab save failed");
}finally{UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);}

// Create the cane mesh in the EXISTING Body's local space. Its inherited scale
// (.17,.75,.17 in the saved baseline) is intentionally retained, never normalized.
var bodyVertices=new UnityEngine.Vector3[caneVertices.Count];var worldVertices=new UnityEngine.Vector3[caneVertices.Count];
var firstWorld=vec(caneVertices[0]);var caneWorldBounds=new UnityEngine.Bounds(firstWorld,UnityEngine.Vector3.zero);var rootBounds=new UnityEngine.Bounds(caneRoot.worldToLocalMatrix.MultiplyPoint3x4(firstWorld),UnityEngine.Vector3.zero);
float caneRoundtripError=0;
for(int i=0;i<caneVertices.Count;i++){var w=vec(caneVertices[i]);need(finite(w.x)&&finite(w.y)&&finite(w.z),"Nonfinite cane world vertex");worldVertices[i]=w;bodyVertices[i]=caneBody.worldToLocalMatrix.MultiplyPoint3x4(w);caneWorldBounds.Encapsulate(w);rootBounds.Encapsulate(caneRoot.worldToLocalMatrix.MultiplyPoint3x4(w));caneRoundtripError=UnityEngine.Mathf.Max(caneRoundtripError,(caneBody.TransformPoint(bodyVertices[i])-w).magnitude);}
need(caneRoundtripError<.00001f,"Cane local/world basis conversion failed");
need(UnityEngine.Mathf.Max((caneWorldBounds.min-vec(caneData["boundsUnity"]["minimumUnity"])).magnitude,(caneWorldBounds.max-vec(caneData["boundsUnity"]["maximumUnity"])).magnitude)<.00001f,"Cane declared world bounds disagree with actual vertices");
var caneMesh=new UnityEngine.Mesh();caneMesh.name="Elder_WalkingCane_BodyLocal";if(bodyVertices.Length>65535)caneMesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;caneMesh.vertices=bodyVertices;caneMesh.subMeshCount=caneSubmeshes.Count;
var caneMaterials=new UnityEngine.Material[caneSubmeshes.Count];int caneTriangleCount=0;
for(int sm=0;sm<caneSubmeshes.Count;sm++){var data=caneSubmeshes[sm];var ix=(Newtonsoft.Json.Linq.JArray)data["triangles"];need(ix.Count>0&&ix.Count%3==0,"Cane triangle indices invalid");var ii=new int[ix.Count];for(int i=0;i<ii.Length;i++){ii[i]=(int)ix[i];need(ii[i]>=0&&ii[i]<bodyVertices.Length,"Cane index out of range");}caneMesh.SetTriangles(ii,sm,false);caneMaterials[sm]=mats[(string)data["material"]];caneTriangleCount+=ii.Length/3;}
caneMesh.RecalculateNormals();caneMesh.RecalculateBounds();string caneMeshPath=art+"/FunctionalMeshes/Elder_WalkingCane_BodyLocal.asset";UnityEditor.AssetDatabase.CreateAsset(caneMesh,caneMeshPath);UnityEditor.AssetDatabase.SaveAssetIfDirty(caneMesh);
var desiredBoxCenter=rootBounds.center;var desiredBoxSize=rootBounds.size+UnityEngine.Vector3.one*(2*canePaddingPerSide);
for(int i=0;i<worldVertices.Length;i++){var v=caneRoot.worldToLocalMatrix.MultiplyPoint3x4(worldVertices[i]);need(new UnityEngine.Bounds(desiredBoxCenter,desiredBoxSize).Contains(v),"New root BoxCollider must enclose cane");}
need(!scene.isDirty,"Asset preparation unexpectedly dirtied active scene");
foreach(var f in oldAssets.Properties())need(hash(f.Name)==(string)f.Value,"Original asset changed before scene swap");
foreach(var f in inputHashes.Properties())need(hash(f.Name)==(string)f.Value,"Source changed during preparation");

UnityEditor.Undo.IncrementCurrentGroup();int group=UnityEditor.Undo.GetCurrentGroup();UnityEditor.Undo.SetCurrentGroupName("Update Elder room revision8 and inherited cane");
try{
 UnityEditor.Undo.RecordObjects(new UnityEngine.Object[]{oldModel.gameObject,caneFilter,caneRenderer,caneBox},"Archive prior room and update approved cane fields");
 var instance=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(prefabPath),room);UnityEditor.Undo.RegisterCreatedObjectUndo(instance,"Add revised Elder room");instance.name="_ElderRoom_Model";
 need(instance.transform.localPosition.sqrMagnitude<1e-10f&&UnityEngine.Quaternion.Angle(instance.transform.localRotation,UnityEngine.Quaternion.identity)<.001f&&(instance.transform.localScale-UnityEngine.Vector3.one).sqrMagnitude<1e-10f,"New model must remain canonical identity");
 oldModel.gameObject.name=archiveName;oldModel.gameObject.SetActive(false);
 caneFilter.sharedMesh=caneMesh;caneRenderer.sharedMaterials=caneMaterials;caneBox.center=desiredBoxCenter;caneBox.size=desiredBoxSize;
 foreach(var o in new UnityEngine.Object[]{oldModel.gameObject,caneFilter,caneRenderer,caneBox}){UnityEditor.EditorUtility.SetDirty(o);if(UnityEditor.PrefabUtility.IsPartOfPrefabInstance(o))UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(o);}
 need(room.childCount==oldChildren.Count+1&&room.GetChild(room.childCount-1)==instance.transform,"Exactly one root child must be appended");for(int i=0;i<oldChildren.Count;i++)need(room.GetChild(i)==oldChildren[i],"Original root child identity/order changed");
 need(room.Find("_ElderRoom_Model")==instance.transform&&room.Find(archiveName)==oldModel&&!oldModel.gameObject.activeSelf,"Room archive/swap failed");
 var differences=new Newtonsoft.Json.Linq.JArray();foreach(var p in originals)if(p.Key==null||!Newtonsoft.Json.Linq.JToken.DeepEquals(p.Value,read(p.Key)))differences.Add(p.Key!=null?p.Key.name+"/"+p.Key.GetType().Name:"deleted");need(differences.Count==0,"Protected scene serialization changed: "+differences.ToString());
 for(int r=0;r<4;r++)for(int c=0;c<4;c++){need(UnityEngine.Mathf.Abs(caneBody.localToWorldMatrix[r,c]-caneBodyWorldBefore[r,c])<1e-7f,"Cane Body TRS changed");need(UnityEngine.Mathf.Abs(caneRoot.localToWorldMatrix[r,c]-caneRootWorldBefore[r,c])<1e-7f,"Cane root TRS changed");}
 need(caneFilter.sharedMesh==caneMesh&&caneRenderer.sharedMaterials.Length==caneMaterials.Length,"Cane asset assignment failed");for(int i=0;i<caneMaterials.Length;i++)need(caneRenderer.sharedMaterials[i]==caneMaterials[i],"Cane material order changed");need((caneBox.center-desiredBoxCenter).sqrMagnitude<1e-12f&&(caneBox.size-desiredBoxSize).sqrMagnitude<1e-12f,"Cane collider fitting failed");
 foreach(var f in oldAssets.Properties())need(hash(f.Name)==(string)f.Value,"Old Elder asset overwritten: "+f.Name);foreach(var f in inputHashes.Properties())need(hash(f.Name)==(string)f.Value,"Source package changed during import");need(hash(System.IO.Path.Combine(project,scenePath))==hash(System.IO.Path.Combine(doc,"Backup/Level04_BeforeHomeRevision.unity.txt")),"Saved scene changed before visual review");
 var caneEvidence=new Newtonsoft.Json.Linq.JObject{["root"]=stable(caneRoot),["body"]=stable(caneBody),["meshFilter"]=stable(caneFilter),["renderer"]=stable(caneRenderer),["boxCollider"]=stable(caneBox),["mesh"]=caneMeshPath,["vertices"]=bodyVertices.Length,["triangles"]=caneTriangleCount,["maximumWorldRoundtripError"]=caneRoundtripError,["signedOutwardVolume"]=signedCaneVolume,["worldBoundsCenter"]=UnityEngine.JsonUtility.ToJson(caneWorldBounds.center),["worldBoundsSize"]=UnityEngine.JsonUtility.ToJson(caneWorldBounds.size),["rootBoxCenter"]=UnityEngine.JsonUtility.ToJson(desiredBoxCenter),["rootBoxSize"]=UnityEngine.JsonUtility.ToJson(desiredBoxSize),["paddingPerSideRootUnits"]=canePaddingPerSide,["rootAndBodyTRSPreserved"]=true};
 var receipt=new Newtonsoft.Json.Linq.JObject{["passed"]=true,["scene"]=scenePath,["newModelPath"]="_Room3D/_ElderRoom_Model",["archivePath"]="_Room3D/"+archiveName,["oldArchiveInactive"]=true,["prefab"]=prefabPath,["originalObjectsProtected"]=originals.Count,["existingAssetFilesProtected"]=oldAssets.Count,["meshes"]=meshes,["newMaterials"]=created,["reusedMaterials"]=reused,["staticMeshColliders"]=meshColliders,["staticBoxColliders"]=boxes,["newBehaviors"]=0,["animations"]=0,["maximumBoundsErrorMetres"]=worst,["renderingLayerMask"]=lightingMask,["caneColliderIdentityPreserved"]=stable(caneBox),["inputSHA256"]=inputHashes,["sceneSaved"]=false,["nextStep"]="Root reviews actual scene screenshots, then saves Level04 separately. Original archived model and assets remain."};
 System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Material_Verification.json"),materialEvidence.ToString());System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Mesh_Verification.json"),meshEvidence.ToString());System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Cane_Verification.json"),caneEvidence.ToString());System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Integration_Receipt.json"),receipt.ToString());UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);UnityEditor.Undo.FlushUndoRecordObjects();UnityEditor.Undo.CollapseUndoOperations(group);return receipt.ToString();
}catch(System.Exception ex){UnityEditor.Undo.FlushUndoRecordObjects();UnityEditor.Undo.RevertAllDownToGroup(group);System.IO.File.WriteAllText(System.IO.Path.Combine(doc,"Integration_Failed.txt"),ex.ToString()+"\nScene changes were undone; only new revision assets may remain. Inspect before retry.");throw;}

} }