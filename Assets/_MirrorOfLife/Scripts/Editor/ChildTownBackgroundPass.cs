using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    public static class ChildTownBackgroundPass
    {
        public const string Output="Documentation/Verification/ChildTownParallax_20261022";
        const BindingFlags Flags=BindingFlags.Static|BindingFlags.NonPublic;
        static Transform root;
        static GameSession session;
        static object Call(string name,params object[] args)
        {
            try{return typeof(ChildTownLevelIntegration).GetMethod(name,Flags).Invoke(null,args);}
            catch(TargetInvocationException e){throw e.InnerException??e;}
        }
        static Bounds BoundsOf(GameObject go)
        {
            var rs=go.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;
            foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);return b;
        }
        static Transform Layer(string name,float x,float y)
        {
            var g=new GameObject(name);g.transform.SetParent(root,false);g.transform.position=Vector3.zero;
            var p=g.AddComponent<ChildTownParallaxLayer>();p.cameraTransform=session.sideCamera.transform;
            p.followFactor=new Vector2(x,y);p.referenceCameraPosition=new Vector3(186,3.2f,20);p.referenceWorldPosition=g.transform.position;
            return g.transform;
        }
        static GameObject Place(Transform layer,string asset,string name,float x,float y,float z,float scale,float angle,float haze)
        {
            var go=(GameObject)Call("Place",asset,name,x,y,z,scale,angle,haze);go.transform.SetParent(layer,true);return go;
        }
        static GameObject House(Transform layer,string asset,string name,float x,float floor,float height,float z,float angle,string palette,float haze)
        {
            // Start at unit size to measure the complete native silhouette, then fit by height.
            var go=Place(layer,asset,name,0,0,z,1,angle,haze);var b=BoundsOf(go);
            go.transform.localScale*=Mathf.Min(height/b.size.y,(haze>.4f?6f:7.2f)/b.size.x);b=BoundsOf(go);
            // Re-compress only depth after the uniform height fit; leave the silhouette proportions intact.
            var depthScale=Quaternion.Inverse(go.transform.rotation)*new Vector3(1,1,.65f/b.size.z);
            go.transform.localScale=Vector3.Scale(go.transform.localScale,new Vector3(Mathf.Abs(depthScale.x),Mathf.Abs(depthScale.y),Mathf.Abs(depthScale.z)));
            b=BoundsOf(go);go.transform.position+=new Vector3(x-b.center.x,floor-b.min.y,z-b.min.z);
            Call("Palette",go,palette,haze);return go;
        }
        static void DistantGround(Transform layer,string name,float top,float z,float haze)
        {
            var material=(Material)Call("Solid",name,new Color(.52f,.65f,.46f));material.SetFloat("_Haze",haze);EditorUtility.SetDirty(material);
            var go=(GameObject)Call("Box",name,new Vector3(235,top-6,z),new Vector3(230,12,.08f),material);go.transform.SetParent(layer,true);
        }
        public static void Build(Transform town,Transform level)
        {
            session=Object.FindFirstObjectByType<GameSession>();var sunny=town.Find("_SunnyPass");
            var old=sunny.Find("_BackgroundParallax");if(old)Object.DestroyImmediate(old.gameObject);
            // Keep the prior layout recoverable and its original sibling indices stable.
            foreach(Transform t in sunny)
                if(t.name.StartsWith("Sunlit_Hills_")||t.name.StartsWith("Distant_Town_")||t.name.StartsWith("SunnyCloud_")||t.name=="Sun_Disc")t.gameObject.SetActive(false);
            foreach(Transform t in town)if(t.name.StartsWith("Cloud_"))t.gameObject.SetActive(false);
            root=new GameObject("_BackgroundParallax").transform;root.SetParent(sunny,false);
            typeof(ChildTownLevelIntegration).GetField("root",Flags).SetValue(null,root);
            typeof(ChildTownLevelIntegration).GetField("level",Flags).SetValue(null,level);
            var hills=Layer("01_DistantHills",.85f,.12f);
            var far=Layer("02_FarNeighborhood",.60f,.10f);
            var near=Layer("03_BackStreet",.32f,.05f);
            var clouds=Layer("04_Clouds",.92f,.25f);
            var sunLayer=Layer("05_Sun",.98f,.30f);
            DistantGround(far,"FarNeighborhoodGround",-.69f,53.2f,.56f);
            DistantGround(near,"BackStreetGround",-.59f,51.7f,.47f);
            for(int i=0;i<5;i++)Place(hills,"Generic/SM_Generic_Mountains_Soft_01","SoftHill_"+i,145+i*30,-2.6f,53.8f,1.2f,180,.58f);
            string[] assets={
                "Buildings/Presets/SM_Bld_House_Preset_05","Buildings/Presets/SM_Bld_House_Preset_09",
                "Buildings/SM_Bld_Shop_03","Buildings/Presets/SM_Bld_House_Preset_10",
                "Buildings/Presets/SM_Bld_House_Preset_01","Buildings/Presets/SM_Bld_House_Preset_Garage_01",
                "Buildings/SM_Bld_GardenShed_01","Buildings/SM_Bld_Shop_01"};
            float[] angles={90,0,180,180,90,90,180,180};
            string[] palettes={"04_A","02_A","03_A","01_B"};
            for(int i=0;i<15;i++){
                int kind=(i*3+1)%assets.Length;
                float h=kind==5||kind==6?1.4f:kind==1||kind==3?3.25f:2.15f;
                House(far,assets[kind],"Far_House_"+i,145+i*10.7f,-.7f,h,52.4f,angles[kind],palettes[(i+1)%4],.48f);
            }
            float[] xs={154,165,177,189,201,214,226,239,252,265,279,292};
            for(int i=0;i<xs.Length;i++){
                int kind=i%assets.Length;
                float h=kind==5||kind==6?1.9f:kind==1||kind==3?4.05f:2.65f;
                House(near,assets[kind],"Backstreet_House_"+i,xs[i],-.6f,h,50.8f,angles[kind],palettes[i%4],.31f);
            }
            for(int i=0;i<14;i++){
                var cloud=Place(clouds,"Generic/SM_Generic_Cloud_0"+(i%3+1),"DriftingCloud_"+i,145+i*12.5f,6.9f+(i%3)*.65f,53.5f,.43f+(i%3)*.07f,180,.16f);
                var drift=cloud.AddComponent<ChildTownCloudDrift>();drift.speed=-(.20f+(i%4)*.05f);drift.minX=130;drift.maxX=330;drift.useLocalSpace=true;
            }
            var sun=Object.Instantiate(sunny.Find("Sun_Disc").gameObject,sunLayer,true);sun.name="Sun";sun.SetActive(true);
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output+"/Background_Layout.txt","Parallax world follow X/Y: hills .85/.12, far houses .60/.10, back street .32/.05, clouds .92/.25, sun .98/.30.\n"+
                "27 background buildings, 8 native silhouettes; clouds drift in parent-local space.\n"+string.Join("\n",assets));
        }
        public static string Capture(string name,float x,float y,float size=5.6f)
        {
            var layers=Object.FindObjectsByType<ChildTownParallaxLayer>(FindObjectsSortMode.None);
            var positions=layers.Select(p=>p.transform.position).ToArray();
            try{
                foreach(var p in layers){var d=new Vector3(x,y,20)-p.referenceCameraPosition;p.transform.position=p.referenceWorldPosition+new Vector3(d.x*p.followFactor.x,d.y*p.followFactor.y,0);}
                string source=ChildTownLevelIntegration.Capture("Parallax_"+name,x,y,size);
                string path=Output+"/"+name+".png";File.Copy(source,path,true);return Path.GetFullPath(path);
            }finally{for(int i=0;i<layers.Length;i++)layers[i].transform.position=positions[i];}
        }
    }
}
