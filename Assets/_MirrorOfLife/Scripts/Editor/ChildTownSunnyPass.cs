using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Revision requested by the user: grounded buildings/actor, roads, a left extension and sunny dressing.
    public static class ChildTownSunnyPass
    {
        public const string Output="Documentation/Verification/ChildTownSunny_20261022";
        const string Art=ChildTownLevelIntegration.Art;
        const BindingFlags Flags=BindingFlags.Static|BindingFlags.NonPublic;
        static Transform town,root,level;
        [Serializable] class Row {public string name;public int index;public Vector3 position,scale;public Quaternion rotation;}
        [Serializable] class Layout {public Row[] rows;public Vector3 playerVisualLocal;public float footDelta;}
        static void Record(Object o){EditorUtility.SetDirty(o);if(PrefabUtility.IsPartOfPrefabInstance(o))PrefabUtility.RecordPrefabInstancePropertyModifications(o);}
        static object Call(string name,params object[] args){try{return typeof(ChildTownLevelIntegration).GetMethod(name,Flags).Invoke(null,args);}catch(TargetInvocationException e){throw e.InnerException??e;}}
        static Bounds BoundsOf(GameObject g){var rs=g.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();var b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);return b;}
        static Material Mat(string name,Color c)=>(Material)Call("Solid","Sunny_"+name,c);
        static GameObject Box(string name,Vector3 p,Vector3 s,Material m)=>(GameObject)Call("Box",name,p,s,m);
        static GameObject Native(string path,string name,float haze=0)=>(GameObject)Call("Native",path,name,haze);
        static GameObject Place(string path,string name,float x,float y,float z,float scale=1,float angle=180,float haze=.05f)=>(GameObject)Call("Place",path,name,x,y,z,scale,angle,haze);
        static GameObject Fit(string path,string name,Bounds b)=>(GameObject)Call("Fit",path,name,b,Quaternion.identity);
        static void Recolor(GameObject go,Color tint,float haze=-1)
        {
            foreach(var r in go.GetComponentsInChildren<Renderer>()){
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++){
                    var source=mats[i];var tex=source.GetTexture("_BaseMap");float h=haze>=0?haze:source.GetFloat("_Haze");
                    string key=Art+"/Materials/Sunny_Tint_"+(tex?tex.name:"Solid")+"_"+ColorUtility.ToHtmlStringRGB(tint)+"_"+Mathf.RoundToInt(h*100)+".mat";
                    var copy=AssetDatabase.LoadAssetAtPath<Material>(key);if(!copy){copy=new Material(source);AssetDatabase.CreateAsset(copy,key);}
                    if(copy!=source)copy.CopyPropertiesFromMaterial(source);copy.SetColor("_BaseColor",tint);if(haze>=0)copy.SetFloat("_Haze",haze);Record(copy);mats[i]=copy;
                }r.sharedMaterials=mats;
            }
        }
        static void Ground(GameObject go,float height){var b=BoundsOf(go);go.transform.position+=Vector3.up*(height-b.min.y);}
        static void Foundation(GameObject house,float bottom,float leftClamp=-999,float rightClamp=999,float roofHeight=-1,float scaleMultiplier=1)
        {
            bool residential=house.name.Contains("House")||house.name=="School"||house.name=="Campus_Cottage";
            // Residential kit meshes include a tall grey skirt. Bury it into the lawn to meet the doorstep.
            Ground(house,bottom+(residential?-.60f:.02f));var b=BoundsOf(house);float front=b.min.z;
            float factor=roofHeight>0?roofHeight/(b.max.y-bottom):scaleMultiplier;
            if(Mathf.Abs(factor-1)>.00001f){
                house.transform.localScale*=factor;
                Ground(house,bottom+(residential?-.60f*factor:.02f));
                b=BoundsOf(house);house.transform.position+=Vector3.forward*(front-b.min.z);b=BoundsOf(house);
            }
            float left=Mathf.Max(leftClamp,b.min.x-.12f),right=Mathf.Min(rightClamp,b.max.x+.12f);
            Fit("Assets/Synty/PolygonGeneric/Prefabs/Base/SM_Bld_Base_Wall_01.prefab",house.name+"_GroundedFoundation",new Bounds(new Vector3((left+right)/2,bottom-.48f,47),new Vector3(right-left,1,6)));
            // Lawn and road are horizontal at the gameplay floor, even when their tops are edge-on.
            Box(house.name+"_LawnLip",new Vector3((left+right)/2,bottom-.03f,43.62f),new Vector3(right-left,.10f,.15f),Mat("Lawn",new Color(.45f,.72f,.27f)));
        }
        static void Road(float left,float right,float top,string name)
        {
            int tile=0;
            for(float x=left;x<right-.001f;x+=5){float w=Mathf.Min(5,right-x);
                var go=Native("Environment/SM_Env_Road_01",name+"_Road_"+tile++);var b=BoundsOf(go);
                // Preserve the native atlas UVs on a genuinely horizontal XZ surface.
                foreach(var mf in go.GetComponentsInChildren<MeshFilter>()){
                    var copy=Object.Instantiate(mf.sharedMesh);var v=copy.vertices;
                    for(int i=0;i<v.Length;i++){
                        var p=mf.transform.TransformPoint(v[i]);float u=(p.x-b.min.x)/b.size.x,t=(p.z-b.min.z)/b.size.z;
                        v[i]=mf.transform.InverseTransformPoint(new Vector3(x+u*w,top+.012f,40.6f+t*3));
                    }
                    copy.vertices=v;copy.RecalculateNormals();copy.RecalculateBounds();
                    string path=Art+"/Meshes/"+go.name+"_"+mf.name+".asset";
                    copy.name=Path.GetFileNameWithoutExtension(path);
                    var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(saved){EditorUtility.CopySerialized(copy,saved);Object.DestroyImmediate(copy);Record(saved);}else{AssetDatabase.CreateAsset(copy,path);saved=copy;}
                    // CopySerialized updates CPU geometry; explicitly refresh the live render buffer too.
                    saved.vertices=saved.vertices;saved.RecalculateBounds();saved.UploadMeshData(false);Record(saved);mf.sharedMesh=saved;
                }
            }
            // Small road markings and pale curbs stop at every real step or gap.
            var white=Mat("RoadPaint",new Color(.98f,.94f,.76f));
            for(float x=left+.45f;x<right-.3f;x+=1.7f)Box(name+"_Dash",new Vector3(x,top+.018f,41.9f),new Vector3(Mathf.Min(.65f,right-x-.12f),.008f,.08f),white);
            Box(name+"_BackCurb",new Vector3((left+right)/2,top+.0375f,43.58f),new Vector3(right-left,.075f,.08f),Mat("Curb",new Color(.93f,.87f,.71f)));
        }
        static void StreetsAndGround()
        {
            var names=(string[])typeof(ChildCourtyardFullIntegration).GetField("TerrainPaths",Flags).GetValue(null);
            foreach(string n in names){var b=level.Find(n).GetComponent<Collider>().bounds;Road(b.min.x,b.max.x,b.max.y,n.Replace('/','_'));}
            Road(168,180,0,"LeftExtension");
            Fit("Environment/SM_Env_Concrete_Base_01","LeftExtension_Solid",new Bounds(new Vector3(174,-.5f,40),new Vector3(12,1,2)));
            for(float x=168;x<180;x+=2.5f){float w=Mathf.Min(2.5f,180-x);Fit("Assets/Synty/PolygonGeneric/Prefabs/Base/SM_Bld_Base_Wall_01.prefab","LeftExtension_Retaining",new Bounds(new Vector3(x+w/2,-.56f,39.02f),new Vector3(w,.88f,.10f)));}
            Box("LeftExtension_WalkEdge",new Vector3(174,-.035f,38.962f),new Vector3(12,.07f,.035f),Mat("Curb",new Color(.93f,.87f,.71f)));
            // Background land extends past the wall so the edge reads as a continuing town.
            Box("Left_Background_Earth",new Vector3(161,-1.2f,47),new Vector3(14,3,7),Mat("DistantEarth",new Color(.59f,.66f,.40f)));
        }
        static void BrickUnderside()
        {
            var names=(string[])typeof(ChildCourtyardFullIntegration).GetField("TerrainPaths",Flags).GetValue(null);
            foreach(string name in names){
                var b=level.Find(name).GetComponent<Collider>().bounds;
                // Floating overhang/perch clearance and the genuine puzzle gaps stay open.
                if(b.min.y>-.99f)continue;
                FillBrickBelow(b.min.x,b.max.x,b.min.y,name.Replace('/','_'));
            }
            FillBrickBelow(168,180,-1,"LeftExtension");
            FillBrickBelow(154,168,0,"LeftDistantLand");
        }
        static void FillBrickBelow(float left,float right,float top,string name)
        {
            const float bottom=-10;
            int tile=0;
            for(float x=left;x<right-.001f;x+=2.5f){float w=Mathf.Min(2.5f,right-x);
                Fit("Assets/Synty/PolygonGeneric/Prefabs/Base/SM_Bld_Base_Wall_01.prefab",name+"_BrickBelow_"+tile++,new Bounds(new Vector3(x+w/2,(bottom+top+.01f)/2,39.02f),new Vector3(w,top+.01f-bottom,.10f)));
            }
        }
        static void BuildingsAndProps(Layout layout)
        {
            Foundation(town.Find("Start_House").gameObject,0,180.05f,186,3.9f);
            Foundation(town.Find("Terrace_House").gameObject,1,189,199.4f);
            Foundation(town.Find("Corner_Cafe").gameObject,1,203.05f,210);
            Foundation(town.Find("Community_House").gameObject,3,218,223);
            Foundation(town.Find("Bookshop").gameObject,0,224,229);
            Foundation(town.Find("Campus_Cottage").gameObject,0,268,275,3.9f);
            var school=town.Find("School").gameObject;school.SetActive(true);school.transform.position+=Vector3.left*.6f;
            Foundation(school,3,276.1f,284,-1,1.4f);
            foreach(var row in layout.rows){var t=town.GetChild(row.index);if(t.name!=row.name)throw new InvalidOperationException("Original art order changed: "+row.name);
                if(row.name.StartsWith("Signboard_CORNER")||row.name.StartsWith("Lettering_CORNER")||row.name.StartsWith("Signboard_BOOKS")||row.name.StartsWith("Lettering_BOOKS"))t.position+=Vector3.up*.02f;
                if(row.name.StartsWith("Signboard_LITTLE")||row.name.StartsWith("Lettering_LITTLE")){
                    t.position=new Vector3(280f,5.9f,BoundsOf(school).min.z-(row.name.StartsWith("Lettering_")?.11f:.07f));
                    t.localScale=Vector3.Scale(t.localScale,row.name.StartsWith("Lettering_")?Vector3.one*1.18f:new Vector3(1.3f,1.15f,1));
                }
                bool prop=row.name.StartsWith("Tree_")||row.name.StartsWith("Fence_")||row.name.StartsWith("LetterBox_")||row.name.StartsWith("PotPlant_")||row.name.StartsWith("Streetlamp_")||row.name.StartsWith("ParkBench_")||row.name.StartsWith("Fountain_")||row.name.StartsWith("Outdoor_Table_")||row.name.StartsWith("Chair_")||row.name.StartsWith("VendingMachine_");
                if(prop&&row.name.StartsWith("Tree_"))Recolor(t.gameObject,new Color(1.02f,1.20f,.86f));
            }
            var left=Place("Buildings/Presets/SM_Bld_House_Preset_05","Left_New_House",173.1f,.02f,44.2f,.61f,90);
            Call("Palette",left,"04_A",.05f);Foundation(left,0,168.05f,178.1f,3.9f);
            Place("Props/SM_Prop_ParkBench_01","Left_Bench",177.9f,.02f,43.6f,.8f);
            Place("Props/SM_Prop_Streetlamp_01","Left_Streetlamp",168.8f,0,43.5f,.85f);
            Place("Props/SM_Prop_LetterBox_02","Left_Mailbox",171.2f,0,43.5f,.8f);
            Place("Props/SM_Prop_Flag_Wall_01","School_Flag_Left",277.35f,5.15f,44.7f,.75f,180);
            Place("Props/SM_Prop_Flag_Wall_01","School_Flag_Right",282.65f,5.15f,44.7f,.75f,180);
        }
        static void Background()
        {
            // Keep the camera lens and the room lights untouched; only town art uses this palette.
            var sky=town.Find("Sky_Backdrop").GetComponent<Renderer>().sharedMaterial;sky.SetColor("_BaseColor",new Color(.54f,.82f,.97f));Record(sky);
            foreach(var t in town.GetComponentsInChildren<Transform>(true).Where(t=>t.parent==town&&t.name.StartsWith("Distant_Hills")))t.gameObject.SetActive(false);
            for(int i=0;i<5;i++){
                var hills=Place("Generic/SM_Generic_Mountains_Soft_01","Sunlit_Hills_"+i,162+i*29,-2.2f,53.2f,1.2f,180,.58f);
                Recolor(hills,new Color(1.02f,1.12f,.82f),.55f);
            }
            float[] xs={160,178,190,202,214,228,239,268,281,294};
            for(int i=0;i<xs.Length;i++){
                string house=i%3==0?"09":"01";
                var go=Place("Buildings/Presets/SM_Bld_House_Preset_"+house,"Distant_Town_"+i,xs[i],-.7f+(i%3)*.45f,51.3f,i%3==0?.43f:.55f,house=="09"?270:90,.46f);
                Call("Palette",go,i%2==0?"04_A":"02_A",.46f);
            }
            // Keep the two puzzle gaps readable: no nearer ground, fences or roads bridge them.
            var trees=new[]{169f,176.8f,180.4f,187.4f,198.8f,211.7f,230.2f,234.2f,242f,263.7f,273.9f,284.7f};
            foreach(float x in trees){float y=x>278?3:x>194&&x<214?1:0;var go=Place("Environment/SM_Env_Bush_01","Bush_"+x,x,y,43.9f,.60f);Recolor(go,new Color(1,1.18f,.88f));}
            foreach(float x in new[]{172.5f,184.8f,207.7f,225.4f,240.9f,280.3f}){
                float y=x>278?3.02f:x>200&&x<214?1.02f:.02f;
                Place("Environment/SM_Env_FlowerPatch_01","Flowers_"+x,x,y,43.5f,.8f);
            }
            foreach(float x in new[]{170f,185f,196f,205f,222f,229f,241f,270f,281f}){
                float y=x>=278?3.02f:x>=218&&x<223?3.02f:x>=194&&x<214?1.02f:.02f;
                Place("Environment/SM_Env_Hedge_01","Garden_Hedge_"+x,x,y,44,.28f);
            }
            for(int i=0;i<7;i++)Place("Generic/SM_Generic_Cloud_0"+(i%3+1),"SunnyCloud_"+i,165+i*20,6.9f+(i%2)*1.1f,52.4f,.52f,180,.18f);
            // A simple faceted sun disc is a background prop, not a scene light.
            var sun=GameObject.CreatePrimitive(PrimitiveType.Sphere);sun.name="Sun_Disc";sun.transform.SetParent(root,false);sun.transform.position=new Vector3(177.5f,7.3f,53.1f);sun.transform.localScale=new Vector3(1.1f,1.1f,.12f);Object.DestroyImmediate(sun.GetComponent<Collider>());sun.GetComponent<Renderer>().sharedMaterial=Mat("Sun",new Color(1.1f,1.02f,.76f));
            int cloudIndex=0;
            foreach(var t in town.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Cloud_")||t.name.StartsWith("SunnyCloud_"))){
                var drift=t.GetComponent<ChildTownCloudDrift>();if(!drift)drift=t.gameObject.AddComponent<ChildTownCloudDrift>();
                drift.speed=-(.20f+(cloudIndex++%4)*.05f);drift.minX=140;drift.maxX=325;Record(drift);
            }
        }
        static void ExtendAndGroundPlayer(Layout layout)
        {
            var extension=level.Find("StartExtension");if(!extension){var g=new GameObject("StartExtension");g.transform.SetParent(level,false);extension=g.transform;g.AddComponent<BoxCollider>();}
            extension.position=new Vector3(174,-.5f,40);extension.rotation=Quaternion.identity;extension.localScale=Vector3.one;extension.GetComponent<BoxCollider>().size=new Vector3(12,1,2);
            var wall=level.Find("LeftBoundary");wall.position=new Vector3(167.85f,5,40);wall.rotation=Quaternion.identity;wall.localScale=Vector3.one;
            var c=wall.GetComponent<BoxCollider>();c.center=Vector3.zero;c.size=new Vector3(.3f,20,6);foreach(var r in wall.GetComponentsInChildren<Renderer>(true)){r.enabled=false;Record(r);}Record(wall);Record(c);
            var s=Object.FindFirstObjectByType<GameSession>();s.presentation.levelMinX=168;Record(s.presentation);
            var controller=level.GetComponent<LevelOneController>();if(!controller)controller=Object.FindFirstObjectByType<LevelOneController>();
            if(!controller)throw new InvalidOperationException("Level 1 controller missing");controller.cameraMinX=168;Record(controller);
            var cameraBounds=s.presentation.cameraRig.sideVirtualCamera.GetComponent<ChildTownCameraBounds>();
            if(!cameraBounds)cameraBounds=s.presentation.cameraRig.sideVirtualCamera.gameObject.AddComponent<ChildTownCameraBounds>();
            cameraBounds.outputCamera=s.sideCamera;cameraBounds.horizontalBounds=new Vector2(168,284);cameraBounds.enabled=true;Record(cameraBounds);
            var v=s.side.GetComponent<SideCharacterVisual>();v.facingRoot.localPosition=layout.playerVisualLocal+v.facingRoot.parent.InverseTransformVector(Vector3.up*layout.footDelta);Record(v.facingRoot);
        }
        public static string Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Edit Mode required");
            ChildTownSunnyProtection.CaptureBaseline();
            var s=Object.FindFirstObjectByType<GameSession>();level=s.side.transform.parent.Find("Level01_Child");town=level.parent.Find("_ChildTown_Level01");
            string path=Output+"/Original_Art_Layout.json";Layout layout;
            if(File.Exists(path))layout=JsonUtility.FromJson<Layout>(File.ReadAllText(path));else{
                layout=new Layout{rows=town.Cast<Transform>().Select(t=>new Row{name=t.name,index=t.GetSiblingIndex(),position=t.position,rotation=t.rotation,scale=t.localScale}).ToArray(),playerVisualLocal=s.side.GetComponent<SideCharacterVisual>().facingRoot.localPosition,footDelta=UnityEditor.SessionState.GetFloat("ChildTownSunny.FootOffsetWorld",-.04013446f)};
                File.WriteAllText(path,JsonUtility.ToJson(layout,true));
            }
            var old=town.Find("_SunnyPass");if(old)Object.DestroyImmediate(old.gameObject);
            foreach(var r in layout.rows){var t=town.GetChild(r.index);if(t.name!=r.name)throw new InvalidOperationException("Original art order changed");t.position=r.position;t.rotation=r.rotation;t.localScale=r.scale;}
            root=new GameObject("_SunnyPass").transform;root.SetParent(town,false);
            typeof(ChildTownLevelIntegration).GetField("root",Flags).SetValue(null,root);typeof(ChildTownLevelIntegration).GetField("level",Flags).SetValue(null,level);
            ExtendAndGroundPlayer(layout);StreetsAndGround();BrickUnderside();BuildingsAndProps(layout);Background();
            ChildTownSchoolPass.Build(town,level,root);
            ChildTownBackgroundPass.Build(town,level);
            ChildTownSunnyProtection.ValidateCurrent();AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(level.gameObject.scene);EditorSceneManager.SaveScene(level.gameObject.scene);
            return ChildTownSunnyProtection.ValidateSaved();
        }
        public static string CaptureAll()
        {
            var shots=new[]{("01_Left_Street",175f,3.1f),("02_Homes",187f,3.2f),("03_Cafe",207f,3.2f),("04_Park",241f,3.2f),("05_Gaps",258f,3.2f),("06_School",277f,4.3f)};
            foreach(var shot in shots){string source=ChildTownLevelIntegration.Capture("Sunny_"+shot.Item1,shot.Item2,shot.Item3);File.Copy(source,Output+"/"+shot.Item1+".png",true);}
            string panorama=ChildTownLevelIntegration.Capture("Sunny_Full",226,3.7f,9.5f,8100,1200);File.Copy(panorama,Output+"/00_Full.png",true);return Output;
        }
    }
}
