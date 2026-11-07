using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Incremental, presentation-only. Does not call the original builder,
    // change any existing transform, modify a door or save the scene.
    public static class AdultOfficeDetailBuilder
    {
        const string ScenePath="Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
        const string OwnerName="_AdultOfficeSynty_Level03", DetailName="11_OfficeDetails";
        const string Art="Assets/_MirrorOfLife/Art/AdultOfficeSynty2D/Details";
        const string Prefabs="Assets/_MirrorOfLife/Prefabs/Levels/Level03/OfficeSynty/Details";
        const string Output="Documentation/Verification/AdultOfficeDetail_20261027";
        const string Catalog="Documentation/Verification/AdultOfficeSynty_20261027/OfficeAssetCatalog.json";
        static Transform owner,root;
        static readonly Dictionary<string,string> paths=new Dictionary<string,string>();
        static readonly Dictionary<string,GameObject> kit=new Dictionary<string,GameObject>();
        static readonly Dictionary<string,Material> mats=new Dictionary<string,Material>();
        static readonly HashSet<Object> created=new HashSet<Object>();
        static readonly List<object> placements=new List<object>();
        static int count;
        sealed class Zone
        {
            public string name;public float from,to,floor,top;
            public Zone(string n,float a,float b,float f,float t){name=n;from=a;to=b;floor=f;top=t;}
        }
        static readonly Zone[] zones={
            new Zone("01_Reception",180,201,0,7.4f),new Zone("02_Meeting",201,222,0,7.4f),
            new Zone("03_Workstations",222,238,0,8),new Zone("04_Records",238,250.5f,0,10.2f),
            new Zone("05_Connection",250.5f,256,0,10.2f),new Zone("06_Manager",256,280,.8f,8.6f),
            new Zone("07_UpperRecords",280,299.8f,2.5f,11.8f),new Zone("08_Atrium",299.8f,324.8f,0,12),
            new Zone("09_Departure",324.8f,328,.5f,9)
        };
        static void Need(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        static string PathOf(Transform t){return t.parent?PathOf(t.parent)+"/"+t.name:t.name;}
        static void Folder(string p){if(AssetDatabase.IsValidFolder(p))return;int n=p.LastIndexOf('/');Need(n>0,"Invalid folder");Folder(p.Substring(0,n));AssetDatabase.CreateFolder(p.Substring(0,n),p.Substring(n+1));}
        static void Dirty(Object o){EditorUtility.SetDirty(o);if(PrefabUtility.IsPartOfPrefabInstance(o))PrefabUtility.RecordPrefabInstancePropertyModifications(o);}
        static bool Active(Transform t,Transform stop){for(var p=t;p;p=p.parent){if(!p.gameObject.activeSelf)return false;if(p==stop)break;}return true;}
        static Transform Group(string n,Transform parent){var g=new GameObject(n);g.transform.SetParent(parent,false);return g.transform;}
        static void Configure(Renderer r){r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;}
        static Material Material(Material source)
        {
            Need(source,"Source material missing");string guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
            if(mats.TryGetValue(guid,out var cached))return cached;
            var shader=Shader.Find("MirrorOfLife/ChildTownPalette");Need(shader,"ChildTownPalette missing");
            string path=Art+"/Materials/M_Detail_"+source.name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}else m.shader=shader;
            m.shaderKeywords=Array.Empty<string>();string prop=new[]{"_Albedo_Map","_BaseMap","_MainTex"}.FirstOrDefault(p=>source.HasProperty(p)&&source.GetTexture(p));
            if(prop!=null){m.SetTexture("_BaseMap",source.GetTexture(prop));m.SetTextureScale("_BaseMap",source.GetTextureScale(prop));m.SetTextureOffset("_BaseMap",source.GetTextureOffset(prop));}
            else m.SetTexture("_BaseMap",null);
            m.SetColor("_BaseColor",source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):Color.white);m.SetFloat("_Haze",.025f);m.SetFloat("_WorldBrick",0);
            m.SetShaderPassEnabled("ShadowCaster",false);m.enableInstancing=true;created.Add(m);Dirty(m);mats.Add(guid,m);return m;
        }
        // Only MeshFilter/MeshRenderer data is copied: source prefab colliders,
        // animators, scripts, particle systems and lights never enter the scene.
        static GameObject Kit(string name)
        {
            if(kit.TryGetValue(name,out var existing))return existing;
            Need(paths.TryGetValue(name,out string path),"Unknown catalog asset "+name);var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);Need(source,"Missing source prefab "+path);
            var pieces=new List<CombineInstance>();var materials=new List<Material>();
            foreach(var f in source.GetComponentsInChildren<MeshFilter>(true))
            {
                var r=f.GetComponent<MeshRenderer>();if(!r||!r.enabled||!f.sharedMesh||!Active(f.transform,source.transform))continue;
                Need(r.sharedMaterials.Length>=f.sharedMesh.subMeshCount,"Source material slot mismatch "+name);
                for(int i=0;i<f.sharedMesh.subMeshCount;i++){pieces.Add(new CombineInstance{mesh=f.sharedMesh,subMeshIndex=i,transform=source.transform.worldToLocalMatrix*f.transform.localToWorldMatrix});materials.Add(Material(r.sharedMaterials[i]));}
            }
            Need(pieces.Count>0,"No active static source mesh "+name);var mesh=new Mesh{name="Detail_"+name,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(pieces.ToArray(),false,true);mesh.RecalculateBounds();
            string mp=Art+"/Meshes/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(mp);if(old){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);mesh=old;}else AssetDatabase.CreateAsset(mesh,mp);created.Add(mesh);
            var temp=new GameObject(name);
            try{temp.AddComponent<MeshFilter>().sharedMesh=mesh;var r=temp.AddComponent<MeshRenderer>();r.sharedMaterials=materials.ToArray();Configure(r);var result=PrefabUtility.SaveAsPrefabAsset(temp,Prefabs+"/Kit/PF_Detail_"+name+".prefab");Need(result,"Kit save failed "+name);created.Add(result);kit.Add(name,result);return result;}
            finally{Object.DestroyImmediate(temp);}
        }
        // World x/z center and rendered bottom y; model pivot conventions do not
        // affect the surface contact. All dimensions derive from actual meshes.
        static Renderer Put(string name,Transform parent,float x,float bottom,float z,float scale=.8f,float yaw=180)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(Kit(name),parent);go.name="D"+(++count).ToString("D3")+"_"+name;go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.Euler(0,yaw,0));go.transform.localScale=Vector3.one*scale;
            var r=go.GetComponent<MeshRenderer>();var b=r.bounds;go.transform.position=new Vector3(x-b.center.x,bottom-b.min.y,z-b.center.z);Dirty(go.transform);
            placements.Add(new{asset=name,objectPath=PathOf(go.transform),bottom,x,z,scale,yaw});return r;
        }
        static Renderer Face(string name,Transform parent,float x,float y,float frontZ,float width,float height,float yaw=180)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(Kit(name),parent);go.name="D"+(++count).ToString("D3")+"_"+name;go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.Euler(0,yaw,0));go.transform.localScale=Vector3.one;
            var r=go.GetComponent<MeshRenderer>();var b=r.bounds;Need(b.size.x>.001f&&b.size.y>.001f,"Cannot face-fit "+name);float sx=width/b.size.x,sy=height/b.size.y;
            go.transform.localScale=new Vector3(sx,sy,Mathf.Min(sx,sy));b=r.bounds;go.transform.position=new Vector3(x-b.center.x,y-b.center.y,frontZ-b.min.z);Dirty(go.transform);
            placements.Add(new{asset=name,objectPath=PathOf(go.transform),x,y,frontZ,width,height,yaw});return r;
        }
        static Renderer[] Existing(Transform zone,params string[] names){return zone.GetComponentsInChildren<MeshRenderer>(false).Where(r=>names.Contains(r.name)).ToArray();}
        static void DeskDetails(Transform zone,Transform details)
        {
            foreach(var desk in Existing(zone,"SM_Prop_Desk_01","SM_Prop_Desk_03","SM_Prop_Desk_05","SM_Prop_Desk_06"))
            {
                Bounds b=desk.bounds;bool counter=desk.name=="SM_Prop_Desk_06";float y=counter?b.min.y+b.size.y*(.75f/.9281243f):b.max.y;
                float scale=Mathf.Clamp(b.size.y/.75f,.60f,1.06f),z=Mathf.Lerp(b.min.z,b.max.z,.28f);
                // Left and right work surfaces leave the existing monitor clear.
                Put("SM_Prop_Cup_Coffee_Disposable_Closed_01",details,Mathf.Lerp(b.min.x,b.max.x,.16f),y,z,scale*.86f);
                Put("SM_Prop_Cup_Pens_01",details,Mathf.Lerp(b.min.x,b.max.x,.29f),y,z+.10f,scale*.85f);
                float right=Mathf.Lerp(b.min.x,b.max.x,.83f);
                for(int i=0;i<3;i++)Put("SM_Prop_Folder_Holder_0"+(1+i%2),details,right+(i-1)*.085f*scale,y,Mathf.Lerp(b.min.z,b.max.z,.68f),scale*.84f);
                Put(counter?"SM_Prop_NamePlate_01":"SM_Prop_NotePad_02",details,Mathf.Lerp(b.min.x,b.max.x,.72f),y,z-.08f,scale*.8f);
                Put("SM_Prop_Bin_01",details,b.max.x+.22f,b.min.y,b.center.z+.35f,.66f);
                if(desk.name=="SM_Prop_Desk_01"||desk.name=="SM_Prop_Desk_05")
                {
                    Put("SM_Prop_Computer_Tower_01",details,b.center.x-b.size.x*.31f,b.min.y,b.center.z+.15f,.70f);
                    Put("SM_Prop_Cord_Pile_01",details,b.center.x-.12f,b.min.y+.002f,b.center.z+.4f,.42f);
                    float back=b.max.z+.34f;var panel=Face("SM_Prop_CubicalWall_01",details,b.center.x,b.min.y+.60f,back,b.size.x*1.08f,1.20f);
                    Face("SM_Prop_Poster_01",details,b.center.x-b.size.x*.28f,b.min.y+.88f,panel.bounds.min.z-.045f,.35f,.43f);
                    Face("SM_Prop_WallDressing_01",details,b.center.x+b.size.x*.28f,b.min.y+.88f,panel.bounds.min.z-.05f,.34f,.42f);
                }
            }
            foreach(var table in Existing(zone,"SM_Prop_Table_Conference_02"))
            {
                var b=table.bounds;float y=b.max.y,z=b.min.z+.16f;
                foreach(float u in new[]{.13f,.84f}){float x=Mathf.Lerp(b.min.x,b.max.x,u);Put("SM_Prop_Cup_Coffee_Disposable_Closed_01",details,x,y,z,.70f);Put("SM_Prop_NotePad_01",details,x+.18f,y,z+.10f,.65f);Put("SM_Prop_Pen_01",details,x+.30f,y+.012f,z+.10f,.70f);}
                Put("SM_Prop_PaperTray_01_Full_01",details,Mathf.Lerp(b.min.x,b.max.x,.33f),y,b.center.z,.60f);Put("SM_Prop_Calculator_01",details,Mathf.Lerp(b.min.x,b.max.x,.70f),y,z,.70f);
            }
            foreach(var table in Existing(zone,"SM_Prop_CoffeeTable_01"))
            {var b=table.bounds;Put("SM_Prop_Book_Magazine_01",details,b.center.x-.13f,b.max.y,b.center.z,.8f);Put("SM_Prop_Cup_01",details,b.center.x+.20f,b.max.y,b.center.z-.08f,.70f);Put("SM_Prop_NotePad_01",details,b.center.x-.25f,b.max.y+.035f,b.center.z+.05f,.55f);}
            foreach(var shelf in Existing(zone,"SM_Prop_Shelf_03"))
            {
                var b=shelf.bounds;Put("SM_Prop_CardboardBox_01",details,b.center.x-.24f,b.max.y,b.center.z,.68f);var box=Put("SM_Prop_CardboardBox_02",details,b.center.x+.24f,b.max.y,b.center.z,.64f);Put("SM_Prop_Paper_Pile_03",details,b.center.x+.22f,box.bounds.max.y,b.center.z,.55f);
            }
            foreach(var printer in Existing(zone,"SM_Prop_Photocopier_01","SM_Prop_Photocopier_02"))
            {var b=printer.bounds;var box=Put("SM_Prop_CardboardBox_01",details,b.max.x+.22f,b.min.y,b.center.z,.75f);Put("SM_Prop_CardboardBox_01",details,b.max.x+.23f,box.bounds.max.y,b.center.z,.67f);Put("SM_Prop_Bin_02",details,b.min.x-.24f,b.min.y,b.center.z+.15f,.65f);}
        }
        static Bounds WindowOpening(Renderer r)
        {
            var f=r.GetComponent<MeshFilter>();var mesh=f.sharedMesh;var verts=mesh.vertices;bool any=false;var b=new Bounds();var ms=r.sharedMaterials;
            for(int i=0;i<mesh.subMeshCount&&i<ms.Length;i++)if(ms[i]&&ms[i].name.IndexOf("Glass",StringComparison.OrdinalIgnoreCase)>=0)
                foreach(int v in mesh.GetIndices(i)){var p=f.transform.TransformPoint(verts[v]);if(any)b.Encapsulate(p);else{b=new Bounds(p,Vector3.zero);any=true;}}
            if(any&&b.size.x>.2f&&b.size.y>.2f)return b;var all=r.bounds;return new Bounds(all.center+Vector3.up*all.size.y*.06f,new Vector3(all.size.x*.64f,all.size.y*.62f,all.size.z));
        }
        static void WallDetails(Zone z,Transform zone,Transform details)
        {
            float w=z.to-z.from;
            Face("SM_Prop_AirVent_Wall_01",details,z.from+w*.62f,z.top-.95f,49.32f,1.0f,.32f);
            Face("SM_Prop_Calender_01",details,z.from+w*.32f,z.floor+1.85f,49.28f,.33f,.26f);
            Face("SM_Prop_Poster_02",details,z.from+w*.71f,z.floor+1.50f,49.26f,.48f,.65f);
            Face("SM_Prop_CorkBoard_02",details,z.from+w*.47f,z.floor+1.60f,49.25f,1.05f,.89f);
            Face("SM_Prop_Socket_Wall_01",details,z.from+w*.80f,z.floor+.32f,49.25f,.13f,.14f);
            var windows=zone.GetComponentsInChildren<MeshRenderer>(false).Where(r=>r.name.Contains("_Window_")).OrderBy(r=>r.bounds.center.x).ToArray();
            foreach(var r in windows.Where((r,i)=>i%3==1).Take(2))
            {
                var b=WindowOpening(r);Face("SM_Bld_Wall_Window_Blinds_Open_01",details,b.center.x,b.center.y,b.min.z-.10f,b.size.x*.94f,b.size.y*.94f);
            }
        }
        static void CoffeePoint(Transform t,float x,float floor,float z=47.2f)
        {
            var a=Put("SM_Prop_Kitchen_Counter_01",t,x-.37f,floor,z,.72f);var b=Put("SM_Prop_Kitchen_Counter_01",t,x+.37f,floor,z,.72f);
            Put("SM_Prop_CoffeeMachine_Small_01",t,a.bounds.center.x,a.bounds.max.y,z,.52f);
            Put("SM_Prop_Kettle_01",t,b.bounds.center.x+.10f,b.bounds.max.y,z+.04f,.60f);
            Put("SM_Prop_Coffee_Tray_01_Full",t,b.bounds.center.x-.10f,b.bounds.max.y,z-.20f,.68f);
            Put("SM_Prop_Bin_01",t,x+.98f,floor,z+.10f,.7f);
            Put("SM_Prop_CardboardBox_01",t,x-.98f,floor,z+.1f,.8f);
            Face("SM_Prop_WallDressing_02",t,x,floor+1.35f,z+.64f,.75f,.48f);
        }
        static void Bespoke(Zone z,Transform t)
        {
            switch(z.name)
            {
                case "01_Reception":CoffeePoint(t,196.2f,0,47.4f);Put("SM_Prop_Briefcase_01",t,192.05f,0,45.0f,.75f);break;
                case "02_Meeting":Put("SM_Prop_Whiteboard_02",t,219.8f,0,47.0f,.76f);Put("SM_Prop_Bin_01",t,220.6f,0,47.2f,.65f);break;
                case "03_Workstations":
                    Put("SM_Prop_Cabinets_03",t,235.7f,0,47.8f,.85f);Put("SM_Prop_CardboardBox_Stack_01",t,232.3f,0,47.0f,.55f);break;
                case "04_Records":
                    for(int i=0;i<2;i++){var archiveCabinet=Put("SM_Prop_Cabinets_01",t,239.0f+i*.54f,0,47.8f,.92f);Put("SM_Prop_Book_Group_03",t,archiveCabinet.bounds.center.x,archiveCabinet.bounds.max.y,47.8f,.48f);}
                    Put("SM_Prop_CardboardBox_Stack_01",t,241.45f,0,47.3f,.65f);Put("SM_Prop_CardboardBox_03",t,244.35f,0,47.3f,.75f);
                    Face("SM_Prop_Poster_Stocks_01",t,244.0f,3.1f,49.20f,.90f,.68f);break;
                case "05_Connection":
                    Face("SM_Prop_FireAlarm_Switch_01",t,253.8f,2.1f,49.20f,.16f,.23f);Face("SM_Prop_Aircon_01",t,253.2f,5.6f,49.18f,1.3f,.49f);break;
                case "06_Manager":
                    Face("SM_Prop_Certificate_01",t,276.4f,3.0f,49.15f,.48f,.59f);Face("SM_Prop_Poster_Stocks_01",t,271.0f,2.8f,49.18f,.92f,.69f);
                    var managerCabinet=Put("SM_Prop_Cabinets_03",t,277.1f,.8f,47.7f,.86f);Put("SM_Prop_Plant_03",t,managerCabinet.bounds.center.x,managerCabinet.bounds.max.y,47.7f,.8f);break;
                case "07_UpperRecords":CoffeePoint(t,293.1f,2.5f,47.4f);Put("SM_Prop_CardboardBox_Stack_01",t,296.0f,2.5f,47.6f,.50f);break;
                case "08_Atrium":
                    var table=Put("SM_Prop_CoffeeTable_01",t,306.3f,.8f,46.2f,.78f);Put("SM_Prop_Book_Magazine_01",t,306.15f,table.bounds.max.y,46.2f,.7f);Put("SM_Prop_Cup_01",t,306.55f,table.bounds.max.y,46.15f,.65f);
                    Put("SM_Prop_Bin_01",t,310.3f,.8f,47.4f,.7f);Put("SM_Prop_Briefcase_02",t,317.3f,3.5f,46.5f,.72f);Put("SM_Prop_CardboardBox_01",t,323.4f,.5f,47.5f,.75f);break;
                case "09_Departure":
                    Face("SM_Prop_Certificate_01",t,326.6f,2.4f,49.14f,.44f,.56f);Put("SM_Prop_CardboardBox_Stack_01",t,327.5f,.5f,47.5f,.43f);break;
            }
        }
        static Dictionary<int,string> Snapshot(Scene scene)
        {
            var result=new Dictionary<int,string>();
            foreach(var t in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Where(t=>!root||(t!=root&&!t.IsChildOf(root))))
            {
                result[t.gameObject.GetInstanceID()]=EditorJsonUtility.ToJson(t.gameObject);
                foreach(var c in t.GetComponents<Component>())
                {Need(c,"Missing original component "+PathOf(t));var json=JObject.Parse(EditorJsonUtility.ToJson(c));if(c==owner){var b=json.Count==1&&json.Properties().First().Value is JObject?(JObject)json.Properties().First().Value:json;b.Remove("m_Children");}result[c.GetInstanceID()]=json.ToString(Formatting.None);}
            }
            return result;
        }
        static void ValidateNew()
        {
            Need(root.GetComponentsInChildren<Collider>(true).Length==0&&root.GetComponentsInChildren<Rigidbody>(true).Length==0,"Decorations added physics");
            Need(root.GetComponentsInChildren<MonoBehaviour>(true).Length==0&&root.GetComponentsInChildren<Animator>(true).Length==0&&root.GetComponentsInChildren<ParticleSystem>(true).Length==0&&root.GetComponentsInChildren<Light>(true).Length==0,"Decorations must be static");
            foreach(var r in root.GetComponentsInChildren<Renderer>(true)){Need(r.shadowCastingMode==ShadowCastingMode.Off&&!r.receiveShadows,"Unexpected shadow");Need(r.bounds.min.z>42&&r.bounds.max.z<54,"Decoration outside reserved depth "+PathOf(r.transform));Need(r.sharedMaterials.All(m=>m!=null),"Missing decoration material");}
        }
        public static string Build()
        {
            Need(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating,"Use settled Edit Mode");var scene=SceneManager.GetActiveScene();Need(scene.path==ScenePath&&SceneManager.sceneCount==1,"Open only formal Level03");Need(!scene.isDirty,"Save reviewed changes before installing details");
            var world=scene.GetRootGameObjects().Single(g=>g.name=="_MirrorWorld").transform;owner=world.Find(OwnerName);Need(owner,"Current Synty art missing");Need(!owner.Find(DetailName),"Details already installed; edit incrementally");
            Need(Vector3.Distance(owner.lossyScale,Vector3.one)<.001f&&Quaternion.Angle(owner.rotation,Quaternion.identity)<.01f,"Unexpected artwork basis");
            root=null;var before=Snapshot(scene);kit.Clear();mats.Clear();paths.Clear();created.Clear();placements.Clear();count=0;
            Folder(Art+"/Materials");Folder(Art+"/Meshes");Folder(Prefabs+"/Kit");Folder(Prefabs+"/Zones");foreach(var item in JArray.Parse(File.ReadAllText(Catalog))){string n=(string)item["name"];if(!paths.ContainsKey(n))paths.Add(n,(string)item["path"]);}
            root=Group(DetailName,owner);
            try
            {
                foreach(var z in zones){var existing=owner.Find(z.name);Need(existing,"Missing original art zone "+z.name);var detail=Group(z.name,root);DeskDetails(existing,detail);WallDetails(z,existing,detail);Bespoke(z,detail);}
                ValidateNew();Need(count>=150&&count<=250,"Expected 150–250 purposeful details; got "+count);
                foreach(Transform z in root){var prefab=PrefabUtility.SaveAsPrefabAssetAndConnect(z.gameObject,Prefabs+"/Zones/PF_OfficeDetails_"+z.name+".prefab",InteractionMode.AutomatedAction);Need(prefab,"Detail section save failed");created.Add(prefab);}
                var after=Snapshot(scene);var differences=before.Where(p=>!after.TryGetValue(p.Key,out var value)||value!=p.Value).Select(p=>p.Key).ToArray();Need(before.Count==after.Count&&differences.Length==0,"Existing scene changed: "+string.Join(",",differences.Take(10)));
                foreach(var asset in created){string p=AssetDatabase.GetAssetPath(asset);Need(p.StartsWith(Art+"/",StringComparison.Ordinal)||p.StartsWith(Prefabs+"/",StringComparison.Ordinal),"Refusing to save non-task asset");AssetDatabase.SaveAssetIfDirty(asset);}
                EditorSceneManager.MarkSceneDirty(scene);Directory.CreateDirectory(Output+"/Build");File.WriteAllText(Output+"/Build/OfficeDetailsAudit.json",JsonConvert.SerializeObject(new{scene=ScenePath,sceneSaved=false,newRoot=PathOf(root),parent=PathOf(owner),originalObjectsUnchanged=true,protectedRecords=before.Count,addedProps=count,addedColliders=0,addedScripts=0,addedLights=0,sourceAssets=kit.Keys.OrderBy(s=>s).ToArray(),zones=root.Cast<Transform>().Select(z=>new{name=z.name,props=z.GetComponentsInChildren<MeshRenderer>(true).Length}).ToArray(),placements},Formatting.Indented));
                return "Added "+count+" Synty background props across 9 zones. Existing scene objects unchanged. Scene unsaved. Receipt: "+Output+"/Build/OfficeDetailsAudit.json";
            }
            catch{if(root)Object.DestroyImmediate(root.gameObject);throw;}
        }
    }
}

