#if UNITY_EDITOR
// Rev3 -> rev4 incremental read-only guard. Root installs through Unity MCP.
// Reuses the accepted snapshot schema; never imports, saves, loads another scene or edits gameplay.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MirrorOfLife.Editor {
public static class AdultCornerVerification {
    const string Dir = "Documentation/Verification/AdultCorner_20261023/UnityPreparation/";
    const string Art = "Assets/_MirrorOfLife/Art/AdultRoom/";
    const string Freeze = "Documentation/Verification/AdultCorner_20261023/Export_Freeze_Rev4.json";
    const string Scene = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
    const string Static = "_Room3D/_AdultRoom_Model/StaticRoom";
    const string Furniture = "_Room3D/_AdultRoom_Model/AnimatedFurniture/";
    const string Case = "_Room3D/StudentSupplies/SuitcasePickup";
    static readonly string[] Roots = { "_Room3D/BookProjector_Climb", "_Room3D/BookProjector_Islands", "_Room3D/AdultSupplies/MousePickup", "_Room3D/AdultSupplies/WorkDocuments" };
    static readonly Vector3[] Positions = { new Vector3(-5.6f,.842f,-.29f), new Vector3(-4.4f,.842f,-.29f), new Vector3(-5.515f,1.04f,5.59f), new Vector3(-5.515f,1,7.69f) };
    static readonly string[] Drawers = { Furniture+"Adult_WorkDeskDrawers/Adult_WorkDesk_Drawer_Lower", Furniture+"Adult_WorkDeskDrawers/Adult_WorkDesk_Drawer_Upper" };
    static readonly Vector3[] DrawerPositions = { new Vector3(-4.0249991417f,.3050000072f,7.8299999237f), new Vector3(-4.0249991417f,.6750000119f,7.8299999237f) };
    static readonly string[] Ids = { "mouse", "work_documents", "suitcase" };
    static readonly string[] Pickups = { Roots[2], Roots[3], Case };
    static readonly string[] Generated = {
        "Assets/_MirrorOfLife/Prefabs/Rooms/Adult/PF_AdultRoom_Static.prefab",
        "Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals/PF_AdultVisual_mouse.prefab",
        "Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals/PF_AdultVisual_suitcase.prefab",
        "Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals/PF_AdultVisual_work_documents.prefab",
        "Assets/_MirrorOfLife/Prefabs/Rooms/Adult/AnimatedFurniture/PF_Adult_WorkDesk_Drawer_Lower.prefab",
        "Assets/_MirrorOfLife/Prefabs/Rooms/Adult/AnimatedFurniture/PF_Adult_WorkDesk_Drawer_Upper.prefab",
        "Assets/_MirrorOfLife/Prefabs/Rooms/Adult/AnimatedFurniture/PF_Adult_AnimatedFurniture.prefab"
    };

    // No mesh-rebind whitelist for furniture: fail and report first if reimport changed it.
    // Scene art geometry is checked against the frozen imported source; generated prefab checks
    // are separate mandatory calls below, not permission to change arbitrary prefab content.
    public static string ValidateCurrent(bool requireSaved = false) {
        Require(Hash(Freeze)=="76EDCD512DEC1B013C846B932C1A693F0031AE6EF55225CB290A29347E3A882C", "Frozen receipt changed.");
        Require(Hash(Dir+"Rev3_BeforeCore.json")=="AAC95DC3D339523EBC706CF810E773E6401BC3E20EB5550E5F16413FA937EEB3", "Fresh rev3 baseline changed.");
        Require(Hash("Documentation/Verification/AdultRoom_20261023/UnityPreparation/TemplateCore_Saved.json")=="8151DB9B62BF8B2E3574B155FD2F2A2F516B4645F88BF16C106A140B6D9B6DD3", "Accepted rev3 baseline changed.");
        Require(Hash("Documentation/Verification/AdultRoom_20261023/UnityPreparation/Core_Baseline.json")=="AD5825064FD9B6E826509804D4C77795792E330C406C1ECA6A689AD732320785", "Original baseline changed.");
        var baseline = Json(Dir+"Rev3_BeforeCore.json");
        var capture = typeof(AdultRoomTemplateVerification).GetMethod("Capture", BindingFlags.Static|BindingFlags.NonPublic);
        Require(capture != null, "Accepted capture helper missing.");
        var after = JObject.Parse(((JObject)capture.Invoke(null,new object[]{requireSaved?"Saved":"Current"})).ToString(Formatting.None));
        Require((string)after["scene"]==Scene && SceneManager.sceneCount==1, "Require formal Level03 alone.");
        var failures = new JArray(); var changes = new JArray(); var changedFiles = new JArray();
        var sourceModels = new Dictionary<string,Transform> {
            [Static+"/Model"] = Model("AdultRoom_Static")
        };
        for(int i=0;i<Ids.Length;i++) sourceModels.Add(Pickups[i]+"/AdultVisual/Model",Model("Pickup_"+Ids[i]));
        var all = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToDictionary(PathOf);
        var moves = Roots.Select((p,i)=>new{p,v=Positions[i]}).Concat(Drawers.Select((p,i)=>new{p,v=DrawerPositions[i]})).ToDictionary(x=>x.p,x=>x.v);
        Action<bool,string> check = (ok,msg)=>{if(!ok) failures.Add(msg);};
        foreach(var m in moves) check(Near(all[m.Key].position,m.Value),"Incorrect exact relocation: "+m.Key);
        foreach(var p in ((JObject)baseline["objects"]).Properties()) {
            var current = after["objects"][p.Name] as JObject;
            if(current==null){failures.Add("Missing object/component: "+p.Name);continue;}
            var expected=(JObject)p.Value.DeepClone(); var actual=(JObject)current.DeepClone();
            string path=p.Name.Substring(0,p.Name.IndexOf("::",StringComparison.Ordinal));
            string type=(string)actual["type"]; var eb=Body(expected); var ab=Body(actual);
            if(type=="UnityEngine.Transform" && moves.ContainsKey(path)) {
                check(Near(Vec(ab["m_LocalPosition"]),moves[path]),"Incorrect local relocation: "+path);
                eb["m_LocalPosition"]=ab["m_LocalPosition"].DeepClone();
            }
            if(type=="MirrorOfLife.LabInteractable" && Roots.Contains(path)) {
                check(Near(Vec(ab["homePosition"]),moves[path]),"Incorrect homePosition: "+path);
                eb["homePosition"]=ab["homePosition"].DeepClone();
            }
            if(type=="UnityEngine.BoxCollider" && path==Case) {
                check(Near(Vec(ab["m_Center"]),new Vector3(0,.04f,0)) && Near(Vec(ab["m_Size"]),new Vector3(.505f,.98f,.354f)),"Incorrect suitcase collider.");
                eb["m_Center"]=ab["m_Center"].DeepClone(); eb["m_Size"]=ab["m_Size"].DeepClone();
            }
            var imported=ImportedNode(path,sourceModels);
            if(imported!=null) {
                var live=all[path];
                if(type=="UnityEngine.Transform") {
                    check(Near(live.localPosition,imported.localPosition) && Quaternion.Angle(live.localRotation,imported.localRotation)<.001f && Near(live.localScale,imported.localScale),"Imported TRS mismatch: "+path);
                    foreach(string f in new[]{"m_LocalPosition","m_LocalRotation","m_LocalScale","m_LocalEulerAnglesHint"}) eb[f]=ab[f].DeepClone();
                }
                if(type=="UnityEngine.MeshFilter" || type=="UnityEngine.MeshCollider") {
                    Mesh mesh=type=="UnityEngine.MeshFilter"?live.GetComponent<MeshFilter>().sharedMesh:live.GetComponent<MeshCollider>().sharedMesh;
                    check(mesh!=null && imported.GetComponent<MeshFilter>()!=null && mesh==imported.GetComponent<MeshFilter>().sharedMesh,"Imported mesh reference mismatch: "+path);
                    expected["refs"]["m_Mesh"]=actual["refs"]["m_Mesh"].DeepClone();
                }
            }
            check(JToken.DeepEquals(expected,actual),"Protected record changed: "+p.Name);
            if(!JToken.DeepEquals(p.Value,current)) changes.Add(p.Name);
        }
        foreach(var p in ((JObject)after["objects"]).Properties()) check(baseline["objects"][p.Name]!=null,"Unexpected new object/component: "+p.Name);
        foreach(var p in ((JObject)baseline["poses"]).Properties()) {
            var current=after["poses"][p.Name] as JObject;
            if(current==null){failures.Add("Missing pose: "+p.Name);continue;}
            var expected=(JObject)p.Value.DeepClone();
            if(ImportedNode(p.Name,sourceModels)!=null) {
                // All local TRS were checked above against the exact source; all ancestors/wrappers
                // are protected. These world values are consequently derived, not free exceptions.
                foreach(string field in new[]{"localPosition","localRotation","localScale","worldPosition","worldRotation","worldScale"}) expected[field]=current[field].DeepClone();
            } else {
                if(moves.ContainsKey(p.Name)) expected["localPosition"]=current["localPosition"].DeepClone();
                string moved=moves.Keys.FirstOrDefault(k=>p.Name==k||p.Name.StartsWith(k+"/",StringComparison.Ordinal));
                if(moved!=null) {
                    var delta=moves[moved]-Arr(baseline["poses"][moved]["worldPosition"]);
                    check(Near(Arr(current["worldPosition"]),Arr(expected["worldPosition"])+delta,.00002f),"Descendant did not follow exact root translation: "+p.Name);
                    expected["worldPosition"]=current["worldPosition"].DeepClone();
                }
            }
            check(JToken.DeepEquals(expected,current),"Protected pose changed: "+p.Name);
        }
        foreach(string section in new[]{"books","renderSettings","savedRenderAndLightmapSettings"}) check(JToken.DeepEquals(baseline[section],after[section]),"Protected section changed: "+section);
        // Disk CM_Room pose must remain the unchanged saved pose. The fresh baseline already
        // captured the live Follow-derived output; all camera component records are exact above.
        string beforeScene=Dir+"Rev3AssetBackup/"+Scene;
        check(CameraYaml(File.ReadAllText(beforeScene))==CameraYaml(File.ReadAllText(Scene)),"Saved CM_Room Transform changed.");
        var freeze=Json(Freeze); var inputs=new Dictionary<string,string>(StringComparer.Ordinal);
        string sourcePrefix=Path.GetFullPath("ArtSource/SharedRoom/Adult/UnityExport").TrimEnd('\\','/')+Path.DirectorySeparatorChar;
        foreach(JObject f in freeze["files"]) {
            string src=Path.GetFullPath((string)f["path"]); Require(src.StartsWith(sourcePrefix,StringComparison.OrdinalIgnoreCase),"Frozen input path escaped source.");
            string dest=Art+src.Substring(sourcePrefix.Length).Replace('\\','/'); string sha=((string)f["sha256"]).ToUpperInvariant();
            inputs.Add(dest,sha); check(Hash(src)==sha && Hash(dest)==sha,"Frozen input mismatch: "+dest);
        }
        foreach(var p in ((JObject)baseline["protectedFiles"]).Properties()) {
            if(!File.Exists(p.Name)){failures.Add("Protected file missing: "+p.Name);continue;}
            string now=Hash(p.Name),was=((string)p.Value).ToUpperInvariant();
            if(now==was) continue;
            changedFiles.Add(new JObject{["path"]=p.Name,["before"]=was,["after"]=now});
            check(inputs.ContainsKey(p.Name) || Generated.Contains(p.Name),"Protected file changed: "+p.Name);
        }
        foreach(var p in ((JObject)after["protectedFiles"]).Properties()) check(baseline["protectedFiles"][p.Name]!=null,"Unexpected protected dependency/runtime/data/scene file: "+p.Name);
        // Mandatory source geometry checks for each scene visual and canonical visual prefab.
        // This method is read-only. It does not call ApplyAfterImport/Sync/Prepare.
        var geom=typeof(AdultRoomCornerIntegration).GetMethod("ValidateGeometry",BindingFlags.NonPublic|BindingFlags.Static);
        Require(geom!=null,"Read-only geometry helper missing."); var layout=Json(Art+"Room_Layout.json");
        try {
            geom.Invoke(null,new object[]{all[Static],layout,null,true});
            geom.Invoke(null,new object[]{AssetDatabase.LoadAssetAtPath<GameObject>(Generated[0]).transform,layout,null,false});
            for(int i=0;i<Ids.Length;i++) {
                geom.Invoke(null,new object[]{all[Pickups[i]+"/AdultVisual"],layout,Ids[i],true});
                geom.Invoke(null,new object[]{AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals/PF_AdultVisual_"+Ids[i]+".prefab").transform,layout,Ids[i],false});
            }
        } catch(Exception e){failures.Add("Frozen geometry validation: "+(e.InnerException??e).Message);}
        string furnitureResult="";
        try { furnitureResult=AdultCornerFurnitureProbe.Validate(all["_Room3D/_AdultRoom_Model"],true); }
        catch(Exception e){failures.Add("Furniture final probe: "+e.Message);}
        var result=new JObject{["passed"]=failures.Count==0,["requireSaved"]=requireSaved,["sceneSha256"]=after["savedSceneSha256"],
            ["baselineRecordCount"]=((JObject)baseline["objects"]).Count,["currentRecordCount"]=((JObject)after["objects"]).Count,
            ["changes"]=changes,["changedFiles"]=changedFiles,["furniture"]=furnitureResult,["failures"]=failures,
            ["scope"]="Strict scene/component/file delta plus frozen geometry and retained-animation probes. Static validation only; no gameplay/real-input claim."};
        string suffix=requireSaved?"Saved":"Current";
        File.WriteAllText(Dir+"Rev4_Core_"+suffix+".json",after.ToString());
        File.WriteAllText(Dir+"Rev4_Protection_"+suffix+".json",result.ToString());
        return result.ToString();
    }
    static JObject Body(JObject record)=> (JObject)((JObject)record["raw"]).Properties().Single().Value;
    static Transform Model(string name) { var g=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"Models/"+name+".fbx");Require(g!=null,"Missing imported model: "+name);return g.transform; }
    static Transform ImportedNode(string path,Dictionary<string,Transform> models) {
        foreach(var m in models) if(path.StartsWith(m.Key+"/",StringComparison.Ordinal)) {var n=m.Value.Find(path.Substring(m.Key.Length+1));Require(n!=null,"Unexpected imported hierarchy: "+path);return n;} return null;
    }
    static string CameraYaml(string text) {var m=Regex.Match(text.Replace("\r\n","\n"),@"(?ms)^--- !u!4 &3364004969250127145\n.*?(?=^--- !u!|\z)");Require(m.Success,"Saved camera transform absent.");return m.Value;}
    static Vector3 Vec(JToken t)=>new Vector3((float)t["x"],(float)t["y"],(float)t["z"]);
    static Vector3 Arr(JToken t)=>new Vector3((float)t[0],(float)t[1],(float)t[2]);
    static bool Near(Vector3 a,Vector3 b,float eps=.00001f)=>Vector3.Distance(a,b)<eps;
    static JObject Json(string p)=>JObject.Parse(File.ReadAllText(p));
    static string Hash(string p){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(p))).Replace("-","");}
    static string PathOf(Transform t){var names=new List<string>();for(;t!=null;t=t.parent)names.Add(t.name);names.Reverse();return string.Join("/",names);}
    static void Require(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
}
}
#endif
