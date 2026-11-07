public static class DressingCompileOnly { public static object Run() {
// C#6 execute_code BODY. Add only the reviewed static dressing prefab to saved Level03.
var source="ArtSource/SharedRoom/Adult/WardrobeSportsCurtains_20261029/UnityExport";
var art="Assets/_MirrorOfLife/Art/AdultRoom/WardrobeSportsCurtains_20261029";
var doc="Documentation/Verification/RoomDressing_20261029";
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
System.Action<bool,string> need=(ok,msg)=>{if(!ok)throw new System.Exception(msg);};
need(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode&&!UnityEditor.EditorApplication.isCompiling&&!scene.isDirty,"Need clean settled Edit Mode");
need(scene.path=="Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity","Formal Level03 required");
need(!System.IO.Directory.Exists(art),"New art folder already exists; review before retry");
var parent=UnityEngine.GameObject.Find("_Room3D/_AdultRoom_Model").transform;
need(parent!=null&&parent.Find("_Dressing_20261029")==null,"Expected current room without patch");
need(parent.position.sqrMagnitude<1e-10f&&UnityEngine.Quaternion.Angle(parent.rotation,UnityEngine.Quaternion.identity)<.001f&&(parent.lossyScale-UnityEngine.Vector3.one).sqrMagnitude<1e-10f,"Existing room parent is not canonical identity");
var plan=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(source+"/Dressing_Patch.json"));
need((bool)plan["additive"]&&((Newtonsoft.Json.Linq.JArray)plan["existingObjectsChanged"]).Count==0,"Require additive source contract");
System.Func<UnityEngine.Object,string> stable=o=>{if(o==null)return "null";string guid;long id;if(UnityEditor.EditorUtility.IsPersistent(o)&&UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out guid,out id))return guid+":"+id;return UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(o).ToString();};
System.Func<UnityEngine.Object,Newtonsoft.Json.Linq.JObject> read=o=>{
 var raw=Newtonsoft.Json.Linq.JObject.Parse(UnityEditor.EditorJsonUtility.ToJson(o));var body=raw[o is UnityEngine.MonoBehaviour?"MonoBehaviour":o.GetType().Name] as Newtonsoft.Json.Linq.JObject??raw;
 if(o==parent)body.Remove("m_Children");
 foreach(var p in System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OfType<Newtonsoft.Json.Linq.JProperty>(raw.Descendants())))if(p.Name=="instanceID")p.Value=0;
 var refs=new Newtonsoft.Json.Linq.JObject();var it=new UnityEditor.SerializedObject(o).GetIterator();while(it.Next(true))if(it.propertyType==UnityEditor.SerializedPropertyType.ObjectReference&&!(o==parent&&it.propertyPath.StartsWith("m_Children",System.StringComparison.Ordinal)))refs[it.propertyPath]=stable(it.objectReferenceValue);
 return new Newtonsoft.Json.Linq.JObject{["raw"]=raw,["refs"]=refs};
};
var originals=new System.Collections.Generic.Dictionary<UnityEngine.Object,Newtonsoft.Json.Linq.JObject>();
foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<UnityEngine.Transform>(true)){originals[t.gameObject]=read(t.gameObject);foreach(var c in t.GetComponents<UnityEngine.Component>()){need(c!=null,"Existing missing script");originals[c]=read(c);}}
System.IO.Directory.CreateDirectory(doc+"/Backup");need(!System.IO.File.Exists(doc+"/Backup/Level03_BeforeDressing.unity.txt"),"Checkpoint already exists");
System.IO.File.Copy(scene.path,doc+"/Backup/Level03_BeforeDressing.unity.txt");
var beforeJson=new Newtonsoft.Json.Linq.JObject();foreach(var r in originals)beforeJson[stable(r.Key)]=r.Value;System.IO.File.WriteAllText(doc+"/Level03_Protected_Before.json",beforeJson.ToString());
System.Func<string,string> hash=p=>{using(var h=System.Security.Cryptography.SHA256.Create())return System.BitConverter.ToString(h.ComputeHash(System.IO.File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();};
var files=new Newtonsoft.Json.Linq.JObject();foreach(var f in System.IO.Directory.GetFiles("Assets/_MirrorOfLife","*",System.IO.SearchOption.AllDirectories)){var p=f.Replace('\\','/');if(p!=scene.path)files[p]=hash(p);}System.IO.File.WriteAllText(doc+"/Files_Before.json",files.ToString());
System.IO.Directory.CreateDirectory(art+"/Models");System.IO.Directory.CreateDirectory(art+"/Materials");System.IO.Directory.CreateDirectory(art+"/Prefabs");
System.IO.File.Copy(source+"/"+(string)plan["model"],art+"/Models/AdultRoom_Dressing_20261029.fbx");System.IO.File.Copy(source+"/Dressing_Patch.json",art+"/Dressing_Patch.json");
UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport);
var mats=new System.Collections.Generic.Dictionary<string,UnityEngine.Material>();int reused=0,created=0;
foreach(var row in plan["materials"]){string name=(string)row["name"];UnityEngine.Material m=null;
 foreach(var dir in new[]{"Assets/_MirrorOfLife/Art/AdultRoom/OfficeRevision_20261028/Materials","Assets/_MirrorOfLife/Art/AdultRoom/Materials"}){m=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(dir+"/"+name+".mat");if(m!=null)break;}
 if(m!=null){mats[name]=m;reused++;continue;}
 need((float)row["transmission"]<.5f&&(float)row["alpha"]>.999f,"Unexpected transparent dressing material");
 m=new UnityEngine.Material(UnityEngine.Shader.Find("Universal Render Pipeline/Lit"));m.name=name;var c=row["baseColorSrgb"];var color=new UnityEngine.Color((float)c[0],(float)c[1],(float)c[2],1);m.SetColor("_BaseColor",color);m.SetColor("_Color",color);m.SetFloat("_Metallic",(float)row["metallic"]);m.SetFloat("_Smoothness",1-(float)row["roughness"]);m.SetFloat("_Surface",0);m.SetFloat("_ZWrite",1);m.SetFloat("_Cull",2);m.renderQueue=2000;m.SetOverrideTag("RenderType","Opaque");m.enableInstancing=true;
 if((float)row["metallic"]<.1f){m.SetFloat("_SpecularHighlights",0);m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");}
 UnityEditor.AssetDatabase.CreateAsset(m,art+"/Materials/"+name+".mat");UnityEditor.AssetDatabase.SaveAssetIfDirty(m);mats[name]=m;created++;
}
string modelPath=art+"/Models/AdultRoom_Dressing_20261029.fbx";var importer=UnityEditor.AssetImporter.GetAtPath(modelPath) as UnityEditor.ModelImporter;
need(importer!=null,"Model import failed");importer.materialImportMode=UnityEditor.ModelImporterMaterialImportMode.ImportStandard;importer.preserveHierarchy=true;importer.bakeAxisConversion=true;importer.isReadable=true;importer.optimizeGameObjects=false;importer.globalScale=1;importer.useFileScale=true;importer.useFileUnits=true;importer.importCameras=false;importer.importLights=false;importer.importAnimation=false;importer.addCollider=false;
foreach(var m in mats)importer.AddRemap(new UnityEditor.AssetImporter.SourceAssetIdentifier(typeof(UnityEngine.Material),m.Key),m.Value);importer.SaveAndReimport();
var prefabScene=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();string prefabPath=art+"/Prefabs/PF_AdultRoom_Dressing_20261029.prefab";float worst=0;int meshes=0;
System.Func<Newtonsoft.Json.Linq.JToken,UnityEngine.Vector3> vec=t=>new UnityEngine.Vector3((float)t["x"],(float)t["y"],(float)t["z"]);
try{var wrapper=new UnityEngine.GameObject("_Dressing_20261029");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wrapper,prefabScene);var model=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(modelPath),wrapper.transform);model.name="Model";
 foreach(var t in model.GetComponentsInChildren<UnityEngine.Transform>(true))t.gameObject.layer=0;
 foreach(var row in plan["objects"]){var t=model.transform.Find((string)row["exportPath"]);need(t!=null,"Missing exact exported node");t.gameObject.SetActive(true);if((string)row["type"]!="MESH")continue;
  var f=t.GetComponent<UnityEngine.MeshFilter>();var r=t.GetComponent<UnityEngine.MeshRenderer>();need(f!=null&&r!=null&&f.sharedMesh.isReadable,"Missing mesh");var vs=f.sharedMesh.vertices;var b=new UnityEngine.Bounds(t.TransformPoint(vs[0]),UnityEngine.Vector3.zero);foreach(var v in vs)b.Encapsulate(t.TransformPoint(v));float e=UnityEngine.Mathf.Max((b.min-vec(row["boundsUnity"]["minimumUnity"])).magnitude,(b.max-vec(row["boundsUnity"]["maximumUnity"])).magnitude);worst=UnityEngine.Mathf.Max(worst,e);need(e<.003f,"Wrong canonical bounds: "+t.name);
  var names=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(row["materialSlots"],x=>(string)x));need(names.Length==r.sharedMaterials.Length,"Material slot count");for(int i=0;i<names.Length;i++)need(r.sharedMaterials[i]==mats[names[i]],"Material binding mismatch");r.renderingLayerMask|=4u;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;r.receiveShadows=true;meshes++;
 }
 need(wrapper.GetComponentsInChildren<UnityEngine.Collider>(true).Length==0&&wrapper.GetComponentsInChildren<UnityEngine.MonoBehaviour>(true).Length==0,"Static dressing should have no gameplay components");need(UnityEditor.PrefabUtility.SaveAsPrefabAsset(wrapper,prefabPath)!=null,"Prefab save failed");
}finally{UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(prefabScene);}
UnityEditor.Undo.IncrementCurrentGroup();int group=UnityEditor.Undo.GetCurrentGroup();UnityEditor.Undo.SetCurrentGroupName("Add clothes, racket bag and matching curtains");
try{var instance=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(prefabPath),parent);UnityEditor.Undo.RegisterCreatedObjectUndo(instance,"Add requested room dressing");instance.name="_Dressing_20261029";need(instance.transform.localPosition.sqrMagnitude<1e-10f&&UnityEngine.Quaternion.Angle(instance.transform.localRotation,UnityEngine.Quaternion.identity)<.001f&&(instance.transform.localScale-UnityEngine.Vector3.one).sqrMagnitude<1e-10f,"Patch must keep identity placement");
 var differences=new Newtonsoft.Json.Linq.JArray();foreach(var p in originals)if(p.Key==null||!Newtonsoft.Json.Linq.JToken.DeepEquals(p.Value,read(p.Key)))differences.Add(p.Key!=null?p.Key.name+"/"+p.Key.GetType().Name:"deleted");need(differences.Count==0,"Original scene serialization drift: "+differences.ToString());
 var fileChanges=new Newtonsoft.Json.Linq.JArray();foreach(var f in files.Properties())if(!System.IO.File.Exists(f.Name)||hash(f.Name)!=(string)f.Value)fileChanges.Add(f.Name);need(fileChanges.Count==0,"Original asset changes outside scope");
 var receipt=new Newtonsoft.Json.Linq.JObject{["passed"]=true,["originalObjectsProtected"]=originals.Count,["existingFilesProtected"]=files.Count,["meshes"]=meshes,["reusedMaterials"]=reused,["newMaterials"]=created,["maximumBoundsErrorMetres"]=worst,["prefab"]=prefabPath,["sceneSaved"]=false};System.IO.File.WriteAllText(doc+"/Integration_Receipt.json",receipt.ToString());UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);UnityEditor.Undo.CollapseUndoOperations(group);return receipt.ToString();
}catch{UnityEditor.Undo.RevertAllDownToGroup(group);throw;}

} }
