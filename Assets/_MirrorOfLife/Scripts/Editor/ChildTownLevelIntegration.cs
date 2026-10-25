using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // A visual-only installation onto the original Level 1 route. Source kits stay untouched.
    public static class ChildTownLevelIntegration
    {
        public const string Art = "Assets/_MirrorOfLife/Art/ChildTown";
        public const string Output = "Documentation/Verification/ChildTownLevel1_20261022";
        const string Kit = "Assets/Synty/PolygonTown/Prefabs/";
        const string RootName = "_ChildTown_Level01";
        static Transform root, level;
        static readonly Dictionary<string,Material> materials = new Dictionary<string,Material>();
        static readonly List<string> sources = new List<string>();
        static readonly Color Teal = new Color(.17f,.35f,.34f), Cream = new Color(.98f,.91f,.73f);

        static void Record(Object o) { EditorUtility.SetDirty(o); if(PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o); }
        static GameObject Group(string name) { var g=new GameObject(name);g.transform.SetParent(root,false);return g; }
        static Bounds BoundsOf(GameObject go)
        {
            var rs=go.GetComponentsInChildren<Renderer>(false); if(rs.Length==0)throw new InvalidOperationException("No visible geometry: "+go.name);
            var b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);return b;
        }
        static Material MaterialFor(Material source,float haze=0)
        {
            string key=source.name+"_"+Mathf.RoundToInt(haze*100);
            if(materials.TryGetValue(key,out var cached))return cached;
            var m=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/"+key+".mat");
            if(!m){m=new Material(Shader.Find("MirrorOfLife/ChildTownPalette"));AssetDatabase.CreateAsset(m,Art+"/Materials/"+key+".mat");}
            m.shader=Shader.Find("MirrorOfLife/ChildTownPalette");
            string prop=source.HasProperty("_Albedo_Map")?"_Albedo_Map":source.HasProperty("_BaseMap")?"_BaseMap":"_MainTex";
            m.SetTexture("_BaseMap",source.HasProperty(prop)?source.GetTexture(prop):null);
            if(source.HasProperty(prop)){m.SetTextureScale("_BaseMap",source.GetTextureScale(prop));m.SetTextureOffset("_BaseMap",source.GetTextureOffset(prop));}
            m.SetColor("_BaseColor",source.name.IndexOf("Glass",StringComparison.OrdinalIgnoreCase)>=0?new Color(.52f,.75f,.78f):Color.white);
            m.SetFloat("_WorldBrick",source.name=="Generic_Brick"?1:0);
            if(source.name=="Generic_Brick")m.SetColor("_BaseColor",new Color(1.5f,1.45f,1.32f));
            m.SetFloat("_Haze",haze);Record(m);materials[key]=m;return m;
        }
        static Material Solid(string name,Color color)
        {
            var path=Art+"/Materials/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(Shader.Find("MirrorOfLife/ChildTownPalette"));AssetDatabase.CreateAsset(m,path);}
            m.SetColor("_BaseColor",color);m.SetFloat("_Haze",0);Record(m);return m;
        }
        static void Configure(GameObject go,float haze=0)
        {
            foreach(var t in go.GetComponentsInChildren<Transform>(true))t.gameObject.layer=level.gameObject.layer;
            foreach(var c in go.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);
            foreach(var l in go.GetComponentsInChildren<Light>(true))Object.DestroyImmediate(l);
            foreach(var r in go.GetComponentsInChildren<Renderer>(true)) {
                r.sharedMaterials=r.sharedMaterials.Select(m=>m?MaterialFor(m,haze):null).ToArray();
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
        }
        static GameObject Native(string path,string name,float haze=0)
        {
            if(!path.StartsWith("Assets/"))path=Kit+path+".prefab";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)throw new InvalidOperationException("Missing native prefab: "+path);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            go.name=name;go.transform.SetParent(root,false);Configure(go,haze);sources.Add(path);return go;
        }
        static GameObject Place(string path,string name,float x,float y,float front,float scale=1,float angle=180,float haze=.06f)
        {
            var go=Native(path,name,haze);go.transform.localScale=Vector3.one*scale;go.transform.rotation=Quaternion.Euler(0,angle,0);
            // The unchanged gameplay camera ends at world Z55. Distant layers use compressed depth.
            if(haze>=.3f){var depth=BoundsOf(go).size.z;var local=Quaternion.Inverse(go.transform.rotation)*new Vector3(1,1,.7f/depth);go.transform.localScale=Vector3.Scale(go.transform.localScale,new Vector3(Mathf.Abs(local.x),Mathf.Abs(local.y),Mathf.Abs(local.z)));}
            var b=BoundsOf(go);go.transform.position+=new Vector3(x-b.center.x,y-b.min.y,front-b.min.z);return go;
        }
        static GameObject Fit(string path,string name,Bounds bounds,Quaternion rotation)
        {
            var go=Native(path,name);go.transform.rotation=rotation;var b=BoundsOf(go);
            // All fitted kit pieces are aligned to principal axes, so scale in their local axes.
            var worldScale=new Vector3(bounds.size.x/b.size.x,bounds.size.y/b.size.y,bounds.size.z/b.size.z);
            var local=Quaternion.Inverse(rotation)*worldScale;go.transform.localScale=new Vector3(Mathf.Abs(local.x),Mathf.Abs(local.y),Mathf.Abs(local.z));
            b=BoundsOf(go);go.transform.position+=bounds.center-b.center;return go;
        }
        static GameObject Box(string name,Vector3 position,Vector3 size,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(root,false);go.transform.position=position;go.transform.localScale=size;
            Object.DestroyImmediate(go.GetComponent<Collider>());go.layer=level.gameObject.layer;var r=go.GetComponent<Renderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;return go;
        }
        static GameObject Label(string name,string text,float x,float y,float z,float size,Color color)
        {
            var go=Group(name);go.layer=level.gameObject.layer;go.transform.position=new Vector3(x,y,z);
            var tm=go.AddComponent<TextMesh>();tm.text=text;tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.fontSize=90;tm.characterSize=size;tm.color=color.linear;
            tm.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");go.GetComponent<Renderer>().sharedMaterial=tm.font.material;return go;
        }
        static void Sign(string text,float x,float y,float z,float width,float height=.5f,float textSize=.055f)
        {
            Box("Signboard_"+text,new Vector3(x,y,z),new Vector3(width,height,.06f),Solid("DeepTeal",Teal));
            var lettering=Label("Lettering_"+text,text,x,y,z-.04f,textSize,Cream);
            var b=BoundsOf(lettering);float factor=Mathf.Min(1,(width-.25f)/b.size.x,(height-.12f)/b.size.y);
            lettering.transform.localScale*=factor;
        }
        static void Palette(GameObject go,string variant,float haze)
        {
            var source=AssetDatabase.LoadAssetAtPath<Material>("Assets/Synty/PolygonTown/Materials/Alts/PolygonTown_"+variant+".mat");
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))r.sharedMaterials=r.sharedMaterials.Select(m=>m&&m.name.StartsWith("PolygonTown_01_A_")?MaterialFor(source,haze):m).ToArray();
        }
        static void P(string name,float x,float y,float z,float scale=1,float angle=180) {Place("Props/SM_Prop_"+name,name,x,y,z,scale,angle);}
        static void E(string name,float x,float y,float z,float scale=1,float angle=180) {Place("Environment/SM_Env_"+name,name,x,y,z,scale,angle);}

        static void HideOldArt()
        {
            var mirror=level.parent;
            foreach(var r in mirror.GetComponentsInChildren<Renderer>(true)) {
                var mf=r.GetComponent<MeshFilter>();var path=mf&&mf.sharedMesh?AssetDatabase.GetAssetPath(mf.sharedMesh):"";
                if(path.StartsWith(ChildCourtyardFullIntegration.Art,StringComparison.Ordinal)){r.enabled=false;Record(r);}
            }
            var old=mirror.Find("_ChildCourtyard_Full01");if(old){old.gameObject.SetActive(false);Record(old.gameObject);}
            foreach(var tm in level.GetComponentsInChildren<TextMesh>(true)){tm.GetComponent<Renderer>().enabled=false;Record(tm.GetComponent<Renderer>());}
        }
        static void Terrain()
        {
            var paths=(string[])typeof(ChildCourtyardFullIntegration).GetField("TerrainPaths",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            foreach(var path in paths) {
                var c=level.Find(path).GetComponent<BoxCollider>();var b=c.bounds;string n=path.Replace('/','_');
                Fit("Environment/SM_Env_Concrete_Base_01",n+"_Solid",b,Quaternion.identity);
                float h=b.size.y-.12f;
                for(float x=b.min.x;x<b.max.x-.01f;x+=2.5f){float w=Mathf.Min(2.5f,b.max.x-x);
                    Fit("Assets/Synty/PolygonGeneric/Prefabs/Base/SM_Bld_Base_Wall_01.prefab",n+"_RetainingWall",new Bounds(new Vector3(x+w*.5f,b.min.y+h*.5f,39.02f),new Vector3(w,h,.10f)),Quaternion.identity);}
                Fit("Environment/SM_Env_Concrete_Base_01",n+"_Coping",new Bounds(new Vector3(b.center.x,b.max.y-.06f,b.center.z),new Vector3(b.size.x,.12f,b.size.z)),Quaternion.identity);
                // Only a restrained front lip marks the collision height; it does not cover a gap.
                Box(n+"_WalkEdge",new Vector3(b.center.x,b.max.y-.035f,38.962f),new Vector3(b.size.x,.07f,.035f),Solid("WarmCoping",new Color(.85f,.77f,.59f)));
            }
        }
        static void Scenery()
        {
            Box("Sky_Backdrop",new Vector3(232,12,54.8f),new Vector3(160,65,.1f),Solid("Sky",new Color(.78f,.91f,.94f)));
            for(int i=0;i<4;i++)Place("Generic/SM_Generic_Mountains_Soft_01","Distant_Hills_"+i,185+i*30,-5,53,1.15f,180,.72f);
            for(int i=0;i<7;i++)Place("Generic/SM_Generic_Cloud_0"+(i%3+1),"Cloud_"+i,178+i*17,8.8f+(i%3)*1.1f,52,.8f,180,.35f);

            Palette(Place("Buildings/Presets/SM_Bld_House_Preset_01","Start_House",183.5f,0,44,.78f,98),"04_A",.06f);
            Palette(Place("Buildings/Presets/SM_Bld_House_Preset_10","Terrace_House",194.5f,0,46,.72f,184,.13f),"02_A",.13f);
            E("Tree_01",188.4f,1,44,.92f);E("Tree_Tall_01",198.4f,1,46,.95f);
            P("LetterBox_01",181.1f,0,41.6f,.85f);P("PotPlant_01",185.8f,0,42.3f,.8f);
            E("Fence_White_Straight_01",183,0,42.4f,1);E("Fence_White_Straight_01",193,0,43.5f,1);
            P("Streetlamp_01",190.5f,0,42.5f,.8f);P("ParkBench_01",200.1f,1,42.5f,.8f);

            var cafe=Place("Buildings/SM_Bld_Shop_01","Corner_Cafe",206.5f,1,44,.59f,184);var cb=BoundsOf(cafe);
            Sign("CORNER CAFE",206.5f,3.25f,cb.min.z-.07f,3.5f,.50f,.06f);
            P("Outdoor_Table_01",204.5f,1,42.5f,.7f);P("Chair_03",205.7f,1,42.6f,.7f);
            P("PotPlant_03",209.1f,1,42.2f,.8f);E("Tree_Tall_02",212.6f,1,46,.85f);
            P("Streetlamp_01",214.5f,1,42.2f,.8f);
            Palette(Place("Buildings/Presets/SM_Bld_House_Preset_01","Community_House",220.2f,3,46,.65f,94,.12f),"04_A",.12f);
            E("Tree_02",221.2f,3,42.7f,.8f);
            var shop=Place("Buildings/SM_Bld_Shop_01","Bookshop",226,0,46,.65f,180,.10f);
            Sign("BOOKS & TOYS",226,2.45f,BoundsOf(shop).min.z-.07f,3.7f,.52f,.064f);
            P("PotPlant_02",223.8f,1,42.5f,.8f);P("VendingMachine_01",228.4f,1,43,.8f);
            P("ParkBench_01",231,0,42,.85f);E("Tree_01",232.4f,0,45,1);
            P("Streetlamp_01",234.8f,0,42.5f,.9f);

            E("Tree_Tall_02",236.4f,0,46,.9f);P("Fountain_01",241.3f,0,44,.64f);
            E("Tree_01",245.0f,1,46,.75f);P("ParkBench_01",240.2f,0,42.3f,.75f);
            E("Fence_White_Straight_01",243.7f,1,43,.8f);
            // Island decorations remain inside the original two-metre landing silhouettes.
            E("Tree_02",251,1,42,.7f);P("PotPlant_03",260.8f,1,41.8f,.7f);
            E("Tree_Tall_01",264.1f,0,45,.95f);P("Streetlamp_01",265.5f,0,42.5f,.8f);
            Palette(Place("Buildings/Presets/SM_Bld_House_Preset_01","Campus_Cottage",270.7f,0,46,.65f,94,.12f),"02_A",.12f);
            P("ParkBench_01",272.2f,0,42.4f,.8f);E("Tree_01",275.1f,0,45,.9f);
            var school=Place("Buildings/Presets/SM_Bld_House_Preset_09","School",280.6f,3,45,.50f,270,.07f);
            Sign("LITTLE OAK SCHOOL",280.6f,5.1f,BoundsOf(school).min.z-.06f,4.5f,.52f,.065f);
            P("PotPlant_01",278.8f,3,42.6f,.8f);E("Tree_Tall_01",284.2f,3,46,.8f);
            E("Fence_White_Straight_01",279.6f,3,42.8f,.8f);
        }
        static void GameplayVisuals()
        {
            var doorColor=Solid("Gate_Coral",new Color(.82f,.32f,.22f));var gold=Solid("Checkpoint_Gold",new Color(.94f,.69f,.24f));
            string[] ds={"Section_01/Door_A","Section_02/Door_B"},ss={"Section_01/Switch_A","Section_02/Switch_B"};
            for(int i=0;i<2;i++){
                var d=level.Find(ds[i]).GetComponent<LockedDoor>();var b=d.solidCollider.bounds;
                var gate=Fit("Environment/SM_Env_Fence_White_Gate_01","Gate_"+(char)('A'+i),b,Quaternion.Euler(0,90,0));
                var edge=Box("Gate_Closed_Indicator_"+i,new Vector3(b.center.x,b.center.y,38.93f),new Vector3(b.size.x,b.size.y,.08f),doorColor);
                d.closedVisuals=gate.GetComponentsInChildren<Renderer>().Concat(new[]{edge.GetComponent<Renderer>()}).ToArray();Record(d);
                Sign("GATE "+(char)('A'+i),b.center.x,b.max.y+.32f,39.05f,1.25f,.34f,.045f);
                var sw=level.Find(ss[i]).GetComponent<LevelSwitch>();var p=sw.transform.position;
                var button=Fit("Assets/Synty/PolygonGeneric/Prefabs/Props/SM_Gen_Prop_Button_01.prefab","Switch_"+(char)('A'+i),new Bounds(new Vector3(p.x,p.y+.21f,38.91f),new Vector3(.42f,.42f,.12f)),Quaternion.Euler(-90,0,0));
                sw.visual=button.GetComponentsInChildren<Renderer>().Last();sw.offColor=new Color(1,.62f,.25f);sw.onColor=new Color(.35f,.9f,.65f);
                sw.visual.sharedMaterial=Solid("SwitchLens",sw.offColor);Record(sw);
                var off=Label("Switch_Off_"+i,"E / "+(char)('A'+i),p.x,p.y+.64f,38.8f,.048f,Teal);
                var on=Label("Switch_On_"+i,"OPEN",p.x,p.y+.64f,38.8f,.044f,Teal);on.SetActive(false);
                var binder=sw.GetComponent<ChildCourtyardSwitchVisual>();binder.source=sw;binder.offMark=off;binder.onMark=on;Record(binder);
            }
            foreach(string path in new[]{"Checkpoint_Upper","Checkpoint_BubbleIslands","Checkpoint_FinalStair"}){
                var cp=level.Find(path).GetComponent<CheckpointPoint>();var p=cp.transform.position;
                var marker=Box(path+"_Marker",new Vector3(p.x,p.y+.04f,38.88f),new Vector3(.22f,.1f,.08f),gold);
                cp.indicators=new[]{marker.GetComponent<Renderer>()};cp.inactiveColor=new Color(.95f,.67f,.22f);cp.activeColor=new Color(.36f,.9f,.65f);Record(cp);
            }
            var teacherMaterial=MaterialFor(AssetDatabase.LoadAssetAtPath<Material>("Assets/Synty/PolygonTown/Materials/Alts/PolygonTown_01_A.mat"));
            var teacher=ChildTownTeacher.Create(root,teacherMaterial);teacher.layer=level.gameObject.layer;
            Sign("01 / LITTLE OAK",183.5f,6.0f,39,4.8f,.65f,.075f);
            Label("Build_Guidance","1 UNIT BLOCKS / 1 UNIT SLOTS\nTAB > ROOM > E PICK UP\nCLICK > WASD / Q Z > CLICK",183.5f,5.1f,38.9f,.029f,Teal);
            Label("Bubble_Guidance","F / BUBBLE\nA / D STEER / 3 SECONDS",247.8f,5.7f,38.9f,.044f,Teal);
            Sign("E / HAND IN WAND",282.8f,5.8f,38.9f,2.2f,.33f,.033f);
            E("Tree_Tall_01",179.3f,0,44,.9f);
        }
        public static string Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Idle Edit Mode required.");
            var scene=EditorSceneManager.GetActiveScene();if(scene.path!=ChildCourtyardFullIntegration.ScenePath)throw new InvalidOperationException("Open the actual Level1TestScene first.");
            ChildTownProtection.CaptureBaseline();
            Directory.CreateDirectory(Art+"/Materials");Directory.CreateDirectory(Art+"/Meshes");Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            if(!Shader.Find("MirrorOfLife/ChildTownPalette"))throw new InvalidOperationException("Town palette shader not imported.");
            level=scene.GetRootGameObjects().Single(g=>g.name=="_MirrorWorld").transform.Find("Level01_Child");
            var old=level.parent.Find(RootName);if(old)Object.DestroyImmediate(old.gameObject);
            root=new GameObject(RootName).transform;root.SetParent(level.parent,false);root.position=Vector3.zero;root.rotation=Quaternion.identity;root.localScale=Vector3.one;
            materials.Clear();sources.Clear();HideOldArt();Terrain();Scenery();GameplayVisuals();
            if(root.GetComponentsInChildren<Collider>(true).Length!=0)throw new InvalidOperationException("New art must not introduce collisions.");
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
            File.WriteAllLines(Output+"/Native_Sources.txt",sources.Distinct().OrderBy(s=>s));
            var report=ChildTownProtection.ValidateCurrent();
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Scene save failed.");
            return report+"\n"+ChildTownProtection.ValidateSaved();
        }
        public static string Capture(string name,float x,float y,float size=5.6f,int width=1920,int height=1080)
        {
            var session=Object.FindFirstObjectByType<GameSession>();
            var go=new GameObject("TemporaryTownReviewCamera"){hideFlags=HideFlags.HideAndDontSave};
            var camera=go.AddComponent<Camera>();camera.CopyFrom(session.sideCamera);camera.enabled=false;
            camera.transform.SetPositionAndRotation(new Vector3(x,y,20),Quaternion.identity);camera.orthographic=true;
            camera.orthographicSize=size;camera.aspect=(float)width/height;camera.targetTexture=null;
            var data=go.AddComponent<UniversalAdditionalCameraData>();data.SetRenderer(1);data.renderShadows=false;data.renderPostProcessing=false;data.antialiasing=AntialiasingMode.None;
            var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);var texture=new Texture2D(width,height,TextureFormat.RGBA32,false);
            try {
                rt.Create();camera.targetTexture=rt;RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                var read=AsyncGPUReadback.Request(rt,0,TextureFormat.RGBA32);read.WaitForCompletion();if(read.hasError)throw new InvalidOperationException("Capture failed");
                texture.LoadRawTextureData(read.GetData<byte>());texture.Apply();Directory.CreateDirectory(Output);
                string path=Path.GetFullPath(Output+"/"+name+".png");File.WriteAllBytes(path,texture.EncodeToPNG());return path;
            } finally {camera.targetTexture=null;Object.DestroyImmediate(texture);rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(go);}
        }
        public static string CaptureAll()
        {
            Capture("01_Residential",189,3.2f);Capture("02_Cafe_And_Gate",209,3.2f);Capture("03_Bookshop",226.5f,3.2f);
            Capture("04_Park_Gate",243,3.2f);Capture("05_Broken_Path",258,3.2f);Capture("06_School",277,4.3f);
            Capture("00_Full_Route",232,3.5f,8.3f,8100,1200);return Output;
        }
    }
}
