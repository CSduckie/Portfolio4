public static class ElderDraftBodies { public static object Prepare() {
// C# 6 execute_code METHOD BODY. Asset preparation only; no live scene edits.
// Execute only under the root agent's exclusive Unity ownership, after reviewing.
string art = "Assets/_MirrorOfLife/Art/ElderRoom/Refinement_20261028";
string project = System.IO.Directory.GetParent(UnityEngine.Application.dataPath).FullName;
string source = System.IO.Path.Combine(project, "ArtSource/SharedRoom/Elder/Refinement_20261028/UnityExport");
string working = System.IO.Path.Combine(project, "ArtSource/SharedRoom/Elder/Refinement_20261028/Working");
System.Action<bool,string> require = (ok,msg) => { if (!ok) throw new System.InvalidOperationException(msg); };
require(!UnityEditor.EditorApplication.isPlaying && !UnityEditor.EditorApplication.isCompiling, "Stop Play/compilation first.");
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
require(scene.path == "Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity", "Open formal Level04 first.");
require(!scene.isDirty, "Save or preserve existing edits before preparing assets.");
require(!System.IO.Directory.Exists(System.IO.Path.Combine(project,art)), "New revision asset folder already exists; inspect its receipt before any retry.");
var layout = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(source,"Room_Layout.json")));
require((int)layout["revision"] == 6, "Expected final Elder revision6.");
var materialList = (Newtonsoft.Json.Linq.JArray)Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(source,"Materials.json")))["materials"];
System.Func<string,string> hash = p => { using (var h = System.Security.Cryptography.SHA256.Create()) return System.BitConverter.ToString(h.ComputeHash(System.IO.File.ReadAllBytes(p))).Replace("-", "").ToLowerInvariant(); };
var sourceHashes = new Newtonsoft.Json.Linq.JObject();
foreach (string p in System.IO.Directory.GetFiles(source,"*",System.IO.SearchOption.AllDirectories)) sourceHashes[p] = hash(p);
System.Action<string> folder = p => { string current="Assets"; string[] pieces=p.Split('/'); for(int i=1;i<pieces.Length;i++){ string next=current+"/"+pieces[i]; if(!UnityEditor.AssetDatabase.IsValidFolder(next)) UnityEditor.AssetDatabase.CreateFolder(current,pieces[i]); current=next; } };
folder(art+"/Models"); folder(art+"/Materials"); folder(art+"/FunctionalMeshes"); folder(art+"/Prefabs");
var materials = new System.Collections.Generic.Dictionary<string,UnityEngine.Material>(System.StringComparer.Ordinal);
var created = new Newtonsoft.Json.Linq.JArray();
var shader = UnityEngine.Shader.Find("Universal Render Pipeline/Lit"); require(shader != null,"URP Lit unavailable.");
foreach (Newtonsoft.Json.Linq.JObject rec in materialList)
{
    string name=(string)rec["name"]; require(name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())<0,"Unsafe material filename.");
    var c=(Newtonsoft.Json.Linq.JArray)(rec["baseColorSrgb"] ?? rec["baseColorLinear"]);
    var color=new UnityEngine.Color((float)c[0],(float)c[1],(float)c[2],c.Count>3?(float)c[3]:1);
    if(rec["baseColorSrgb"]==null) color=color.gamma;
    float transmission=rec["transmission"]!=null?(float)rec["transmission"]:0;
    float alpha=rec["alpha"]!=null?(float)rec["alpha"]:1;
    bool transparent=transmission>.5f || alpha<.999f;
    color.a=transmission>.5f?UnityEngine.Mathf.Clamp(1-transmission,.10f,.30f):UnityEngine.Mathf.Clamp01(alpha);
    var mat=new UnityEngine.Material(shader);mat.name=name;
    mat.SetColor("_BaseColor",color); if(mat.HasProperty("_Color")) mat.SetColor("_Color",color);
    float metallic=rec["metallic"]!=null?(float)rec["metallic"]:0;
    mat.SetFloat("_Metallic",UnityEngine.Mathf.Clamp01(metallic));mat.SetFloat("_Smoothness",1-UnityEngine.Mathf.Clamp01((float)rec["roughness"]));
    mat.SetFloat("_Surface",transparent?1:0);mat.SetFloat("_Blend",0);mat.SetFloat("_AlphaClip",0);
    mat.SetFloat("_SrcBlend",(float)(transparent?UnityEngine.Rendering.BlendMode.SrcAlpha:UnityEngine.Rendering.BlendMode.One));
    mat.SetFloat("_DstBlend",(float)(transparent?UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha:UnityEngine.Rendering.BlendMode.Zero));
    mat.SetFloat("_SrcBlendAlpha",(float)UnityEngine.Rendering.BlendMode.One);
    mat.SetFloat("_DstBlendAlpha",(float)(transparent?UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha:UnityEngine.Rendering.BlendMode.Zero));
    mat.SetFloat("_ZWrite",transparent?0:1);mat.SetFloat("_Cull",(float)(transparent?UnityEngine.Rendering.CullMode.Off:UnityEngine.Rendering.CullMode.Back));
    if(transparent) mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
    mat.SetOverrideTag("RenderType",transparent?"Transparent":"Opaque");mat.renderQueue=(int)(transparent?UnityEngine.Rendering.RenderQueue.Transparent:UnityEngine.Rendering.RenderQueue.Geometry);
    mat.SetShaderPassEnabled("ShadowCaster",!transparent);mat.SetShaderPassEnabled("DepthOnly",!transparent);mat.SetShaderPassEnabled("DepthNormals",!transparent);
    if(metallic<.1f && !transparent){mat.SetFloat("_SpecularHighlights",0);mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");}
    var emission=rec["emissionColorLinear"] as Newtonsoft.Json.Linq.JArray;
    if(emission!=null && emission.Count>=3){float strength=rec["emissionStrength"]!=null?(float)rec["emissionStrength"]:0;var ec=new UnityEngine.Color((float)emission[0],(float)emission[1],(float)emission[2])*strength;mat.SetColor("_EmissionColor",ec);if(ec.maxColorComponent>0)mat.EnableKeyword("_EMISSION");}
    // This frozen revision currently has no image-node materials. Refuse a future
    // image-bearing revision rather than silently replacing its texture with tint.
    require(rec["images"]==null || ((Newtonsoft.Json.Linq.JArray)rec["images"]).Count==0,"New texture material requires an explicit texture binding implementation: "+name);
    mat.enableInstancing=true;
    string path=art+"/Materials/"+name+".mat";UnityEditor.AssetDatabase.CreateAsset(mat,path);UnityEditor.AssetDatabase.SaveAssetIfDirty(mat);materials.Add(name,mat);created.Add(path);
}
foreach(string file in new[]{"ElderRoom_Static.fbx","BookAnnotations.fbx","InheritedBat_WalkingSupport.fbx"})
{
    string path=art+"/Models/"+file;System.IO.File.Copy(System.IO.Path.Combine(source,"Models/"+file),System.IO.Path.Combine(project,path),false);
    UnityEditor.AssetDatabase.ImportAsset(path,UnityEditor.ImportAssetOptions.ForceSynchronousImport);
    var importer=UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.ModelImporter;require(importer!=null,"Missing ModelImporter.");
    importer.materialImportMode=UnityEditor.ModelImporterMaterialImportMode.ImportStandard;importer.preserveHierarchy=true;importer.bakeAxisConversion=true;
    importer.isReadable=true;importer.optimizeGameObjects=false;importer.globalScale=1;importer.useFileScale=true;importer.useFileUnits=true;
    importer.addCollider=false;importer.importCameras=false;importer.importLights=false;importer.importAnimation=false;importer.animationType=UnityEditor.ModelImporterAnimationType.None;
    importer.SaveAndReimport();
    var names=new System.Collections.Generic.HashSet<string>();
    foreach(var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path)) if(asset is UnityEngine.Material) names.Add(asset.name);
    var model=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);require(model!=null,"Missing imported model.");
    foreach(var r in model.GetComponentsInChildren<UnityEngine.Renderer>(true))foreach(var m in r.sharedMaterials)if(m!=null)names.Add(m.name);
    foreach(string name in names){require(materials.ContainsKey(name),"Unknown FBX material "+name);importer.AddRemap(new UnityEditor.AssetImporter.SourceAssetIdentifier(typeof(UnityEngine.Material),name),materials[name]);}
    importer.SaveAndReimport();created.Add(path);
}
foreach(Newtonsoft.Json.Linq.JObject visual in (Newtonsoft.Json.Linq.JArray)layout["functionalVisuals"])
{
    var data=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(source,(string)visual["normalizedMesh"])));
    var v=(Newtonsoft.Json.Linq.JArray)data["vertices"];var n=(Newtonsoft.Json.Linq.JArray)data["normals"];var uv=(Newtonsoft.Json.Linq.JArray)data["uv"];
    var mesh=new UnityEngine.Mesh();mesh.name=(string)data["name"];if(v.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
    var vv=new UnityEngine.Vector3[v.Count];var nn=new UnityEngine.Vector3[n.Count];var uu=new UnityEngine.Vector2[uv.Count];
    for(int i=0;i<v.Count;i++)vv[i]=new UnityEngine.Vector3((float)v[i][0],(float)v[i][1],(float)v[i][2]);
    for(int i=0;i<n.Count;i++)nn[i]=new UnityEngine.Vector3((float)n[i][0],(float)n[i][1],(float)n[i][2]);
    for(int i=0;i<uv.Count;i++)uu[i]=new UnityEngine.Vector2((float)uv[i][0],(float)uv[i][1]);
    mesh.vertices=vv;mesh.normals=nn;mesh.uv=uu;var sm=(Newtonsoft.Json.Linq.JArray)data["submeshes"];mesh.subMeshCount=sm.Count;
    for(int i=0;i<sm.Count;i++){require(materials.ContainsKey((string)sm[i]["materialName"]),"Normalized material missing.");var a=(Newtonsoft.Json.Linq.JArray)sm[i]["triangles"];var ii=new int[a.Count];for(int j=0;j<a.Count;j++)ii[j]=(int)a[j];mesh.SetTriangles(ii,i,false);}
    mesh.RecalculateBounds();string path=art+"/FunctionalMeshes/"+(string)data["name"]+".asset";UnityEditor.AssetDatabase.CreateAsset(mesh,path);UnityEditor.AssetDatabase.SaveAssetIfDirty(mesh);created.Add(path);
}
var roomRoots=scene.GetRootGameObjects();UnityEngine.Transform room=null;foreach(var root in roomRoots)if(root.name=="_Room3D")room=root.transform;require(room!=null,"Missing _Room3D.");
var preview=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();int colliderCount=0;float worstBounds=0;
try
{
    var wrapper=new UnityEngine.GameObject("ElderRoom_Static");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wrapper,preview);
    var model=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(art+"/Models/ElderRoom_Static.fbx"),wrapper.transform);model.name="Model";
    foreach(var t in wrapper.GetComponentsInChildren<UnityEngine.Transform>(true))t.gameObject.layer=room.Find("Floor").gameObject.layer;
    foreach(Newtonsoft.Json.Linq.JObject row in (Newtonsoft.Json.Linq.JArray)layout["objects"])
    {
        string path=(string)row["exportPath"];var node=model.transform.Find(path);require(node!=null,"Missing exact FBX path: "+path);node.gameObject.SetActive((bool)row["defaultVisible"]);
        if((string)row["type"]!="MESH")continue;
        var mf=node.GetComponent<UnityEngine.MeshFilter>();require(mf!=null && mf.sharedMesh!=null,"Missing static mesh.");
        var points=mf.sharedMesh.vertices;require(points.Length>0,"Empty mesh.");var b=new UnityEngine.Bounds(node.TransformPoint(points[0]),UnityEngine.Vector3.zero);foreach(var p in points)b.Encapsulate(node.TransformPoint(p));
        var lo=row["boundsUnity"]["minimumUnity"];var hi=row["boundsUnity"]["maximumUnity"];
        var min=new UnityEngine.Vector3((float)lo["x"],(float)lo["y"],(float)lo["z"]);var max=new UnityEngine.Vector3((float)hi["x"],(float)hi["y"],(float)hi["z"]);
        float error=UnityEngine.Mathf.Max((b.min-min).magnitude,(b.max-max).magnitude);worstBounds=UnityEngine.Mathf.Max(worstBounds,error);require(error<.005f,"Imported world bounds mismatch: "+path+" error="+error);
        string mode=(string)row["collider"];if(mode=="none")continue;require(mode=="mesh" || mode=="box","Unknown collider mode.");
        if(mode=="mesh"){var mc=node.gameObject.AddComponent<UnityEngine.MeshCollider>();mc.sharedMesh=mf.sharedMesh;mc.convex=false;}else{var bc=node.gameObject.AddComponent<UnityEngine.BoxCollider>();bc.center=mf.sharedMesh.bounds.center;bc.size=mf.sharedMesh.bounds.size;}
        colliderCount++;
    }
    require(colliderCount==184,"Expected184 reviewed static colliders.");require(wrapper.GetComponentsInChildren<UnityEngine.MonoBehaviour>(true).Length==0 && wrapper.GetComponentsInChildren<UnityEngine.Rigidbody>(true).Length==0,"Static art acquired scripts or rigidbodies.");
    string prefabPath=art+"/Prefabs/PF_ElderRoom_Static.prefab";require(UnityEditor.PrefabUtility.SaveAsPrefabAsset(wrapper,prefabPath)!=null,"Prefab save failed.");created.Add(prefabPath);
}
finally{UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);}
foreach(var property in sourceHashes.Properties())require(hash(property.Name)==(string)property.Value,"Source package changed during import.");
require(!scene.isDirty,"Asset-only preparation unexpectedly dirtied active scene.");
var result=new Newtonsoft.Json.Linq.JObject();result["status"]="PREPARED";result["artFolder"]=art;result["sourceHashes"]=sourceHashes;result["createdAssets"]=created;result["colliders"]=colliderCount;result["maximumWorldBoundsErrorMetres"]=worstBounds;
System.IO.File.WriteAllText(System.IO.Path.Combine(working,"Unity_Prepared_Receipt.json"),result.ToString(Newtonsoft.Json.Formatting.Indented));
return result.ToString(Newtonsoft.Json.Formatting.None);

} public static object Apply() {
// C# 6 execute_code METHOD BODY. First Elder art integration in formal Level04.
// Requires Unity_01_Prepare.cs.txt successful receipt. Does NOT save the scene;
// root owner reviews the returned guard/physics report, then explicitly saves.
string art="Assets/_MirrorOfLife/Art/ElderRoom/Refinement_20261028";
string project=System.IO.Directory.GetParent(UnityEngine.Application.dataPath).FullName;
string source=System.IO.Path.Combine(project,"ArtSource/SharedRoom/Elder/Refinement_20261028/UnityExport");
string working=System.IO.Path.Combine(project,"ArtSource/SharedRoom/Elder/Refinement_20261028/Working");
System.Action<bool,string> require=(ok,msg)=>{if(!ok)throw new System.InvalidOperationException(msg);};
require(!UnityEditor.EditorApplication.isPlaying && !UnityEditor.EditorApplication.isCompiling,"Stop Play/compilation first.");
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
require(scene.path=="Assets/_MirrorOfLife/Scenes/Prototype/Level04.unity" && !scene.isDirty,"Open clean formal Level04 first.");
var layout=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(source,"Room_Layout.json")));
var receipt=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(working,"Unity_Prepared_Receipt.json")));
System.Func<string,string> hash=p=>{using(var h=System.Security.Cryptography.SHA256.Create())return System.BitConverter.ToString(h.ComputeHash(System.IO.File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();};
foreach(var row in ((Newtonsoft.Json.Linq.JObject)receipt["sourceHashes"]).Properties())require(hash(row.Name)==(string)row.Value,"Source delivery changed after preparation.");
var roots=scene.GetRootGameObjects();UnityEngine.Transform room=null;
foreach(var root in roots)if(root.name=="_Room3D")room=root.transform;
require(room!=null && room.Find("_ElderRoom_Model")==null,"Missing room or Elder art already integrated.");
System.Func<string,UnityEngine.Transform> find=p=>{require(p.StartsWith("_Room3D/",System.StringComparison.Ordinal),"Path escaped Room3D: "+p);var t=room.Find(p.Substring(8));require(t!=null,"Missing reviewed path: "+p);return t;};
System.Func<Newtonsoft.Json.Linq.JToken,UnityEngine.Vector3> vec=t=>new UnityEngine.Vector3((float)t["x"],(float)t["y"],(float)t["z"]);
var mirror=find("_Room3D/FloorMirror");var surface=find("_Room3D/FloorMirror/Enter the mirror");
require((mirror.position-new UnityEngine.Vector3(0,0,8.4f)).sqrMagnitude<.0001f && UnityEngine.Quaternion.Angle(mirror.rotation,UnityEngine.Quaternion.identity)<.01f,"Mirror is not the reviewed historical pose; inspect live state, do not migrate twice.");
require((mirror.localScale-new UnityEngine.Vector3(1.4f,1,1)).sqrMagnitude<.0001f,"Mirror root scale changed.");
var floor=find("_Room3D/Floor");var floorCollider=floor.GetComponent<UnityEngine.BoxCollider>();require(floorCollider!=null && floorCollider.enabled && UnityEngine.Mathf.Abs(floorCollider.bounds.max.y)<.001f,"Unexpected floor.");
var player=find("_Room3D/Explorer_Room");var controller=player.GetComponent<UnityEngine.CharacterController>();require(controller!=null,"Missing room controller.");
var surfaceRenderer=surface.GetComponent<UnityEngine.Renderer>();var oldSurfaceMaterial=surfaceRenderer.sharedMaterial;var oldSurfaceMesh=surface.GetComponent<UnityEngine.MeshFilter>().sharedMesh;
var allowed=new System.Collections.Generic.Dictionary<UnityEngine.Object,System.Collections.Generic.HashSet<string>>();
System.Action<UnityEngine.Object,string[]> allow=(obj,fields)=>{require(obj!=null,"Missing allowlisted component.");System.Collections.Generic.HashSet<string> set;if(!allowed.TryGetValue(obj,out set)){set=new System.Collections.Generic.HashSet<string>();allowed.Add(obj,set);}foreach(string f in fields)set.Add(f);};
allow(room,new[]{"m_Children"});allow(mirror,new[]{"m_LocalPosition","m_LocalRotation","m_LocalEulerAnglesHint"});allow(floor,new[]{"m_LocalPosition"});allow(player,new[]{"m_LocalPosition","m_LocalRotation","m_LocalEulerAnglesHint"});
var relocations=(Newtonsoft.Json.Linq.JArray)layout["relocations"];
foreach(Newtonsoft.Json.Linq.JObject row in relocations)
{
    var t=find((string)row["rootPath"]);var body=t.Find("Body");require(body!=null,"Missing original Body.");
    require(UnityEngine.Quaternion.Angle(t.rotation,UnityEngine.Quaternion.identity)<.01f && (t.localScale-UnityEngine.Vector3.one).sqrMagnitude<.00001f,"Unexpected pre-existing functional pose: "+t.name);
    require((body.localScale-vec(row["preserveBodyScale"])).sqrMagnitude<.00001f,"Original Body scale changed.");
    var box=t.GetComponent<UnityEngine.BoxCollider>();require(box!=null && (box.size-vec(row["preserveBoxColliderSize"])).sqrMagnitude<.00001f,"Original collider size changed.");
    allow(t,new[]{"m_LocalPosition","m_LocalRotation","m_LocalEulerAnglesHint"});
    if((bool)row["updateHomePosition"])allow(t.GetComponent("LabInteractable"),new[]{"homePosition"});
    allow(body.GetComponent<UnityEngine.Renderer>(),new[]{"m_Materials"});
    if(!(bool)row["materialOnly"])allow(body.GetComponent<UnityEngine.MeshFilter>(),new[]{"m_Mesh"});
}
foreach(var row in (Newtonsoft.Json.Linq.JArray)layout["retireRendererAndColliderPaths"])
{
    var t=find((string)row);var r=t.GetComponent<UnityEngine.Renderer>();var c=t.GetComponent<UnityEngine.Collider>();
    if(r!=null)allow(r,new[]{"m_Enabled"});if(c!=null)allow(c,new[]{"m_Enabled"});
}
foreach(var row in (Newtonsoft.Json.Linq.JArray)layout["retireRendererOnlyPaths"])allow(find((string)row).GetComponent<UnityEngine.Renderer>(),new[]{"m_Enabled"});
System.Func<UnityEngine.Object,Newtonsoft.Json.Linq.JObject> read=obj=>
{
    var json=Newtonsoft.Json.Linq.JObject.Parse(UnityEditor.EditorJsonUtility.ToJson(obj));System.Collections.Generic.HashSet<string> fields;
    if(allowed.TryGetValue(obj,out fields)){string key=obj is UnityEngine.MonoBehaviour?"MonoBehaviour":obj.GetType().Name;var body=json[key] as Newtonsoft.Json.Linq.JObject ?? json;foreach(string f in fields)body.Remove(f);}
    return json;
};
var snapshots=new System.Collections.Generic.Dictionary<UnityEngine.Object,Newtonsoft.Json.Linq.JObject>();
foreach(var root in roots)foreach(var t in root.GetComponentsInChildren<UnityEngine.Transform>(true))
{
    snapshots.Add(t.gameObject,read(t.gameObject));foreach(var c in t.GetComponents<UnityEngine.Component>()){require(c!=null,"Existing missing script on "+t.name);snapshots.Add(c,read(c));}
}
// Save an exact on-disk checkpoint before first scene mutation.
string backup=System.IO.Path.Combine(working,"Level04_BeforeFirstElderImport.unity.txt");require(!System.IO.File.Exists(backup),"First-import backup already exists; inspect before retry.");
System.IO.File.Copy(System.IO.Path.Combine(project,scene.path),backup,false);
int undo;UnityEditor.Undo.IncrementCurrentGroup();undo=UnityEditor.Undo.GetCurrentGroup();UnityEditor.Undo.SetCurrentGroupName("Integrate canonical Elder room art");
UnityEngine.GameObject instance=null;
var result=new Newtonsoft.Json.Linq.JObject();
try
{
    foreach(var obj in allowed.Keys)UnityEditor.Undo.RecordObject(obj,"Integrate canonical Elder room art");
    var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(art+"/Prefabs/PF_ElderRoom_Static.prefab");require(prefab!=null,"Prepared prefab missing.");
    instance=(UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab,room);instance.name="_ElderRoom_Model";UnityEditor.Undo.RegisterCreatedObjectUndo(instance,"Integrate canonical Elder room art");
    require(instance.transform.localPosition.sqrMagnitude<1e-10f && UnityEngine.Quaternion.Angle(instance.transform.localRotation,UnityEngine.Quaternion.identity)<.001f && (instance.transform.localScale-UnityEngine.Vector3.one).sqrMagnitude<1e-10f,"Static wrapper must remain identity; model already includes canonical transform.");
    var materialMap=new System.Collections.Generic.Dictionary<string,UnityEngine.Material>();
    var materials=(Newtonsoft.Json.Linq.JArray)Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(source,"Materials.json")))["materials"];
    foreach(var m in materials){string name=(string)m["name"];var asset=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(art+"/Materials/"+name+".mat");require(asset!=null,"Prepared material missing.");materialMap.Add(name,asset);}
    foreach(Newtonsoft.Json.Linq.JObject row in relocations)
    {
        var t=find((string)row["rootPath"]);t.SetPositionAndRotation(vec(row["positionUnity"]),UnityEngine.Quaternion.Euler(0,90,0));
        if((bool)row["updateHomePosition"]){var prop=t.GetComponent("LabInteractable");var serial=new UnityEditor.SerializedObject(prop);serial.FindProperty("homePosition").vector3Value=t.position;serial.ApplyModifiedProperties();}
        if((bool)row["materialOnly"])t.Find("Body").GetComponent<UnityEngine.Renderer>().sharedMaterials=new[]{materialMap[(string)row["materialName"]]};
    }
    foreach(Newtonsoft.Json.Linq.JObject row in (Newtonsoft.Json.Linq.JArray)layout["functionalVisuals"])
    {
        var body=find((string)row["bodyPath"]);var data=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(source,(string)row["normalizedMesh"])));
        var mesh=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(art+"/FunctionalMeshes/"+(string)data["name"]+".asset");require(mesh!=null,"Normalized visual missing.");
        body.GetComponent<UnityEngine.MeshFilter>().sharedMesh=mesh;var sm=(Newtonsoft.Json.Linq.JArray)data["submeshes"];var mm=new UnityEngine.Material[sm.Count];for(int i=0;i<sm.Count;i++)mm[i]=materialMap[(string)sm[i]["materialName"]];body.GetComponent<UnityEngine.Renderer>().sharedMaterials=mm;
    }
    mirror.SetPositionAndRotation(vec(layout["mirrorIntegration"]["rootPositionUnity"]),UnityEngine.Quaternion.Euler(0,90,0));
    floor.position+=UnityEngine.Vector3.up*((float)layout["roomInteriorBoundsUnity"]["floorY"]-floorCollider.bounds.max.y);
    player.SetPositionAndRotation(vec(layout["playerStartProposal"]["positionUnity"]),UnityEngine.Quaternion.Euler(0,90,0));
    // Retire exact old visual leaves. Do not deactivate any parent used by gameplay.
    foreach(var row in (Newtonsoft.Json.Linq.JArray)layout["retireRendererAndColliderPaths"]){var t=find((string)row);var r=t.GetComponent<UnityEngine.Renderer>();var c=t.GetComponent<UnityEngine.Collider>();if(r!=null)r.enabled=false;if(c!=null)c.enabled=false;}
    foreach(var row in (Newtonsoft.Json.Linq.JArray)layout["retireRendererOnlyPaths"])find((string)row).GetComponent<UnityEngine.Renderer>().enabled=false;
    foreach(var obj in allowed.Keys)UnityEditor.EditorUtility.SetDirty(obj);
    UnityEngine.Physics.SyncTransforms();
    require(instance.GetComponentsInChildren<UnityEngine.Collider>(true).Length==184,"Imported static collider count mismatch.");
    require(surfaceRenderer.sharedMaterial==oldSurfaceMaterial && surface.GetComponent<UnityEngine.MeshFilter>().sharedMesh==oldSurfaceMesh,"Mirror surface/material identity changed.");
    require((surface.position-vec(layout["mirrorIntegration"]["surfaceCenterUnity"])).magnitude<.001f,"Mirror surface center mismatch.");
    require(UnityEngine.Mathf.Abs(surface.lossyScale.x-6.72f)<.001f && UnityEngine.Mathf.Abs(surface.lossyScale.y-3.70f)<.001f,"Mirror size mismatch.");
    require(UnityEngine.Mathf.Abs(floorCollider.bounds.max.y-.015f)<.001f,"Floor top mismatch.");
    var physicsRows=new Newtonsoft.Json.Linq.JArray();
    System.Func<UnityEngine.Vector3,bool> capsuleClear=pos=>
    {
        var center=pos+controller.center;float half=UnityEngine.Mathf.Max(0,controller.height*.5f-controller.radius);
        var hits=UnityEngine.Physics.OverlapCapsule(center+UnityEngine.Vector3.up*half,center-UnityEngine.Vector3.up*half,controller.radius-.015f,UnityEngine.Physics.DefaultRaycastLayers,UnityEngine.QueryTriggerInteraction.Ignore);
        foreach(var c in hits)if(c!=controller && c.enabled && c.gameObject.activeInHierarchy && !c.transform.IsChildOf(player))return false;return true;
    };
    require(capsuleClear(player.position),"Authored spawn is obstructed.");
    foreach(Newtonsoft.Json.Linq.JObject row in relocations)
    {
        var target=find((string)row["rootPath"]);var stance=vec(row["standingRootUnity"]);var eye=vec(row["standingEyeUnity"]);var aim=vec(row["aimUnity"]);
        require(capsuleClear(stance),"Interaction stance obstructed: "+target.name);
        var hits=UnityEngine.Physics.RaycastAll(eye,(aim-eye).normalized,(aim-eye).magnitude+.15f,UnityEngine.Physics.DefaultRaycastLayers,UnityEngine.QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));UnityEngine.Collider first=null;foreach(var h in hits)if(!h.transform.IsChildOf(player)){first=h.collider;break;}
        require(first!=null && (first.transform==target || first.transform.IsChildOf(target)),"First physics ray misses functional target: "+target.name+" hit="+(first!=null?first.name:"none"));
        var entry=new Newtonsoft.Json.Linq.JObject();entry["root"]=(string)row["rootPath"];entry["standingCapsuleClear"]=true;entry["firstRayTarget"]=first.name;
        if((bool)row["materialOnly"])
        {
            var p=new UnityEditor.SerializedObject(target.GetComponent("BookProjectionSource"));var scale=p.FindProperty("projectionScale").vector3Value;float units=p.FindProperty("worldUnitsPerSourceUnit").floatValue;float min=float.PositiveInfinity,max=float.NegativeInfinity;
            foreach(var filter in target.GetComponentsInChildren<UnityEngine.MeshFilter>())foreach(var vertex in filter.sharedMesh.vertices){var local=target.InverseTransformPoint(filter.transform.TransformPoint(vertex));var offset=target.TransformVector(UnityEngine.Vector3.Scale(local,scale));float x=UnityEngine.Vector3.Dot(offset,surface.right)*units;min=UnityEngine.Mathf.Min(min,x);max=UnityEngine.Mathf.Max(max,x);}
            float expected=target.name=="ProjectionBlock_Long"?5f:6.25f;require(UnityEngine.Mathf.Abs(max-min-expected)<.001f,"Canonical projection length changed.");entry["projectionLengthMetres"]=max-min;
        }
        physicsRows.Add(entry);
    }
    var differences=new Newtonsoft.Json.Linq.JArray();
    foreach(var pair in snapshots)if(pair.Key==null || !Newtonsoft.Json.Linq.JToken.DeepEquals(pair.Value,read(pair.Key)))differences.Add(pair.Key!=null?pair.Key.name+"/"+pair.Key.GetType().Name:"deleted original object");
    require(differences.Count==0,"Protected serialization drift: "+differences.ToString(Newtonsoft.Json.Formatting.None));
    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);UnityEditor.Undo.CollapseUndoOperations(undo);
    result["status"]="APPLIED_UNSAVED";result["existingSerializedObjectsVerified"]=snapshots.Count;result["protectedDifferenceCount"]=0;result["staticColliders"]=184;result["functionalPhysicsChecks"]=physicsRows;result["mirrorWidth"]=surface.lossyScale.x;result["mirrorHeight"]=surface.lossyScale.y;result["floorTop"]=floorCollider.bounds.max.y;result["originalSceneBackup"]=backup;
    result["nextStep"]="Root owner review, explicit SaveScene, then real interaction/transition/cane/book tests and actual screenshots. No Unity gameplay validation is claimed by this Edit Mode operation.";
    System.IO.File.WriteAllText(System.IO.Path.Combine(working,"Unity_Applied_EditMode_Receipt.json"),result.ToString(Newtonsoft.Json.Formatting.Indented));
}
catch{UnityEditor.Undo.RevertAllDownToGroup(undo);UnityEngine.Physics.SyncTransforms();throw;}
return result.ToString(Newtonsoft.Json.Formatting.None);

} }