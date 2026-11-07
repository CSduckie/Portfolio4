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
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // First installation only. The active Level03 is the geometry authority, not
    // LevelThreeRouteBuilder's older drawing coordinates. Does not save the scene.
    // Install this draft in an Editor folder only after the editor owner is ready.
    public static class AdultOffice2DArtBuilder
    {
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
        public const string Art = "Assets/_MirrorOfLife/Art/AdultOffice2D";
        public const string Prefabs = "Assets/_MirrorOfLife/Prefabs/Levels/Level03/OfficeArt";
        public const string Output = "Documentation/Verification/AdultOfficeArt_20261027";
        public const string RootName = "_AdultOffice_Level03";
        static Transform world, route, root;
        static GameSession session;
        static BoxCollider[] terrain;
        static Mesh cube;
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static readonly Dictionary<string, GameObject> kit = new Dictionary<string, GameObject>();
        static readonly HashSet<Object> generatedAssets = new HashSet<Object>();
        static readonly HashSet<Renderer> mutableRenderers = new HashSet<Renderer>();
        static readonly HashSet<MeshFilter> mutableMeshes = new HashSet<MeshFilter>();
        static readonly Color Cream = new Color(.91f,.895f,.83f), Chalk = new Color(.975f,.96f,.91f);
        static readonly Color Ink = new Color(.20f,.27f,.29f), Sage = new Color(.60f,.70f,.66f);
        static readonly Color Apricot = new Color(.84f,.66f,.52f), Blue = new Color(.45f,.65f,.70f);
        sealed class RenderState { public Renderer r; public bool enabled; public Material[] materials; }
        sealed class MeshState { public MeshFilter f; public Mesh mesh; }
        sealed class PartSpec
        {
            public Vector3 p, s; public string m;
            public PartSpec(Vector3 position, Vector3 size, string material) { p=position; s=size; m=material; }
        }
        sealed class Zone
        {
            public string id, title; public float from, to, floor, ceiling; public string accent;
            public Zone(string id, string title, float from, float to, float floor, float ceiling, string accent)
            { this.id=id; this.title=title; this.from=from; this.to=to; this.floor=floor; this.ceiling=ceiling; this.accent=accent; }
        }
        static readonly Zone[] Zones = {
            new Zone("01_Reception", "01  接待大厅",0,21,0,8.4f,"Sage"),
            new Zone("02_MeetingRooms", "02  会议中心",21,42,0,8.4f,"Apricot"),
            new Zone("03_Workstations", "03  开放办公区",42,58,0,8.6f,"Blue"),
            new Zone("04_Records", "04  档案与设备间",58,70.5f,0,10.4f,"Sage"),
            new Zone("05_ConnectingGallery", "内部联系廊",70.5f,76,0,10.4f,"Apricot"),
            new Zone("06_Manager", "05  主管办公室",76,100,.8f,9.2f,"Clay"),
            new Zone("07_UpperRecords", "06  资料阅览室",100,119.8f,2.5f,12,"Sage"),
            new Zone("08_Atrium", "07  采光中庭",119.8f,144.8f,0,12,"Blue"),
            new Zone("09_Departure", "08  人事交接",144.8f,148,.5f,10.2f,"Apricot")
        };

        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int i=path.LastIndexOf('/'); Require(i>0,"Invalid asset folder: "+path);
            Folder(path.Substring(0,i)); AssetDatabase.CreateFolder(path.Substring(0,i),path.Substring(i+1));
        }
        static void Record(Object value)
        {
            EditorUtility.SetDirty(value);
            if (PrefabUtility.IsPartOfPrefabInstance(value)) PrefabUtility.RecordPrefabInstancePropertyModifications(value);
        }
        static string PathOf(Transform t) { return t.parent ? PathOf(t.parent)+"/"+t.name : t.name; }
        static bool Ours(Transform t) { return root && (t==root || t.IsChildOf(root)); }
        static Transform Group(string name, Transform parent)
        {
            var go=new GameObject(name); go.layer=route.gameObject.layer; go.transform.SetParent(parent,false); return go.transform;
        }
        static Vector3 At(float x,float y,float z=0) { return route.TransformPoint(new Vector3(x,y,z)); }
        static void Configure(Renderer r)
        {
            r.shadowCastingMode=ShadowCastingMode.Off; r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off; r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
        static Material Mat(string name, Color color, bool flat=false)
        {
            Material m; if(materials.TryGetValue(name,out m)) return m;
            string path=Art+"/Materials/M_Office2D_"+name+".mat";
            m=AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader=Shader.Find(flat ? "Universal Render Pipeline/Unlit" : "MirrorOfLife/ChildTownPalette");
            Require(shader,"Office palette shader missing.");
            if (!m) { m=new Material(shader); AssetDatabase.CreateAsset(m,path); }
            m.SetColor("_BaseColor",color); if(m.HasProperty("_Color"))m.SetColor("_Color",color);
            if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",null);
            if(m.HasProperty("_WorldBrick"))m.SetFloat("_WorldBrick",0);
            if(m.HasProperty("_Haze"))m.SetFloat("_Haze",0);
            m.SetShaderPassEnabled("ShadowCaster",false); Record(m); generatedAssets.Add(m); materials[name]=m; return m;
        }
        static Material M(string name) { return materials[name]; }
        static void Palette()
        {
            Mat("Concrete",Cream); Mat("Chalk",Chalk); Mat("Ink",Ink); Mat("Sage",Sage);
            Mat("Apricot",Apricot); Mat("Blue",Blue); Mat("Clay",new Color(.70f,.52f,.47f));
            Mat("Oak",new Color(.72f,.61f,.46f)); Mat("Metal",new Color(.43f,.49f,.48f));
            Mat("Paper",new Color(.96f,.94f,.85f)); Mat("Screen",new Color(.24f,.38f,.41f));
            Mat("Leaf",new Color(.35f,.50f,.40f)); Mat("LeafLight",new Color(.55f,.65f,.45f));
            Mat("Door",new Color(.60f,.29f,.29f)); Mat("Glass",new Color(.49f,.79f,.82f));
            Mat("Skin",new Color(.77f,.60f,.46f)); Mat("Hair",new Color(.28f,.29f,.29f));
            Mat("MoveBlue",new Color(.37f,.57f,.66f)); Mat("MoveLabel",new Color(.70f,.86f,.85f));
            Mat("Wall",new Color(.86f,.86f,.80f),true); Mat("WallWarm",new Color(.89f,.85f,.78f),true);
            Mat("WallCool",new Color(.81f,.85f,.83f),true); Mat("Reveal",new Color(.70f,.76f,.74f),true);
            Mat("Window",new Color(.71f,.82f,.81f),true); Mat("WindowLight",new Color(.87f,.91f,.85f),true);
            Mat("Skyline",new Color(.66f,.76f,.76f),true); Mat("Light",new Color(.99f,.96f,.78f),true);
            Mat("DeepWell",new Color(.55f,.64f,.65f),true);
        }
        static GameObject Box(string name, Transform parent, Vector3 p, Vector3 size, string mat)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)); go.layer=route.gameObject.layer;
            go.transform.SetParent(parent,false); go.transform.localPosition=p; go.transform.localScale=size;
            go.GetComponent<MeshFilter>().sharedMesh=cube;
            var r=go.GetComponent<MeshRenderer>(); r.sharedMaterial=M(mat); Configure(r); return go;
        }
        static GameObject WorldBox(string name,Transform parent,Vector3 p,Vector3 size,string mat)
        { return Box(name,parent,parent.InverseTransformPoint(p),size,mat); }
        static void MeshPart(string name,Transform parent,Mesh mesh,Vector3 p,Vector3 size,string mat)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.layer=route.gameObject.layer;
            go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=size;
            go.GetComponent<MeshFilter>().sharedMesh=mesh;var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=M(mat);Configure(r);
        }
        static Mesh Faceted(string name,bool cylinder)
        {
            string path=Art+"/Meshes/"+name+".asset"; var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh)return mesh;
            var v=new List<Vector3>();var tris=new List<int>();
            Action<Vector3,Vector3,Vector3> tri=(a,b,c)=>{int i=v.Count;v.Add(a);v.Add(b);v.Add(c);tris.Add(i);tris.Add(i+1);tris.Add(i+2);};
            int n=cylinder?10:4;
            for(int i=0;i<n;i++)
            {
                float a=i*Mathf.PI*2/n,b=(i+1)*Mathf.PI*2/n;
                Vector3 lo=new Vector3(Mathf.Cos(a)*.5f,-.5f,Mathf.Sin(a)*.5f),next=new Vector3(Mathf.Cos(b)*.5f,-.5f,Mathf.Sin(b)*.5f);
                if(cylinder){var hi=lo+Vector3.up;var hn=next+Vector3.up;tri(lo,hi,hn);tri(lo,hn,next);tri(Vector3.up*.5f,hn,hi);tri(Vector3.down*.5f,lo,next);}
                else{lo.y=next.y=0;tri(Vector3.up*.5f,next,lo);tri(Vector3.down*.5f,lo,next);}
            }
            mesh=new Mesh{name=name};mesh.SetVertices(v);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);generatedAssets.Add(mesh);return mesh;
        }
        static void SaveKit(string name,Action<Transform> build)
        {
            var temp=Group("__Kit_"+name,root);
            try{build(temp);var saved=PrefabUtility.SaveAsPrefabAsset(temp.gameObject,Prefabs+"/Kit/PF_Office2D_"+name+".prefab");Require(saved,"Kit save failed: "+name);kit[name]=saved;generatedAssets.Add(saved);}
            finally{Object.DestroyImmediate(temp.gameObject);}
        }
        static GameObject Place(string name,Transform parent,float x,float floor,float depth=5f,float scale=1,float angle=0)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(kit[name],parent);go.name=name+"_"+x.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
            go.transform.SetPositionAndRotation(At(x,floor,depth),Quaternion.Euler(0,angle,0));go.transform.localScale=Vector3.one*scale;return go;
        }
        static void BuildKit()
        {
            SaveKit("TaskChair",t=>{
                Box("Seat",t,new Vector3(0,.51f,0),new Vector3(.70f,.15f,.65f),"Sage");
                Box("Back",t,new Vector3(0,.95f,.26f),new Vector3(.70f,.72f,.12f),"Sage");
                Box("Stem",t,new Vector3(0,.25f,0),new Vector3(.09f,.4f,.09f),"Metal");
                Box("FootX",t,new Vector3(0,.06f,0),new Vector3(.7f,.07f,.1f),"Ink");Box("FootZ",t,new Vector3(0,.06f,0),new Vector3(.1f,.07f,.65f),"Ink");
            });
            SaveKit("Workstation",t=>{
                Box("DeskTop",t,new Vector3(0,.93f,0),new Vector3(2.5f,.12f,1.05f),"Chalk");
                foreach(float x in new[]{-1.04f,1.04f})Box("Leg",t,new Vector3(x,.44f,.15f),new Vector3(.10f,.88f,.70f),"Metal");
                Box("ModestyPanel",t,new Vector3(0,.67f,.40f),new Vector3(2.25f,.45f,.10f),"Sage");
                Box("Monitor",t,new Vector3(-.20f,1.45f,.24f),new Vector3(.86f,.56f,.09f),"Ink");
                Box("Display",t,new Vector3(-.20f,1.45f,.187f),new Vector3(.74f,.43f,.018f),"Screen");
                Box("MonitorStand",t,new Vector3(-.20f,1.08f,.24f),new Vector3(.12f,.20f,.12f),"Metal");
                Box("Keyboard",t,new Vector3(-.20f,1.01f,-.20f),new Vector3(.66f,.04f,.22f),"Ink");
                Box("Mouse",t,new Vector3(.36f,1.02f,-.20f),new Vector3(.14f,.06f,.20f),"Ink");
                for(int i=0;i<3;i++)Box("Paper_"+i,t,new Vector3(.79f,1.015f+i*.033f,.04f),new Vector3(.44f,.03f,.37f),i==2?"Apricot":"Paper");
            });
            SaveKit("ReceptionCounter",t=>{
                Box("Counter",t,new Vector3(0,.64f,0),new Vector3(3.5f,1.28f,1.1f),"Concrete");
                Box("OakFront",t,new Vector3(0,.63f,-.56f),new Vector3(3.30f,1.06f,.04f),"Oak");
                for(int i=0;i<12;i++)Box("Flute_"+i,t,new Vector3(-1.48f+i*.27f,.63f,-.59f),new Vector3(.025f,1.0f,.018f),"Apricot");
                Box("WorkTop",t,new Vector3(0,1.34f,0),new Vector3(3.65f,.12f,1.17f),"Chalk");
                Box("Monitor",t,new Vector3(.72f,1.62f,.25f),new Vector3(.72f,.48f,.10f),"Ink");
                Box("DeskSign",t,new Vector3(-.75f,1.51f,-.10f),new Vector3(.6f,.26f,.05f),"Sage");
            });
            SaveKit("ArchiveCabinet",t=>{
                Box("Carcass",t,new Vector3(0,1.45f,.12f),new Vector3(1.58f,2.9f,.75f),"Concrete");
                for(int row=0;row<5;row++)for(int col=0;col<2;col++)
                {
                    float x=(col-.5f)*.73f,y=.32f+row*.55f;
                    Box("Drawer_"+row+"_"+col,t,new Vector3(x,y,-.275f),new Vector3(.68f,.48f,.05f),"Sage");
                    Box("Index_"+row+"_"+col,t,new Vector3(x-.10f,y+.08f,-.309f),new Vector3(.24f,.07f,.02f),"Paper");
                    Box("Handle_"+row+"_"+col,t,new Vector3(x+.16f,y-.04f,-.32f),new Vector3(.17f,.035f,.04f),"Ink");
                }
            });
            SaveKit("OpenFileShelf",t=>{
                foreach(float x in new[]{-.78f,.78f})Box("Upright",t,new Vector3(x,1.5f,.20f),new Vector3(.09f,3,.65f),"Metal");
                for(int row=0;row<4;row++)
                {
                    float y=.08f+row*.78f;Box("Shelf_"+row,t,new Vector3(0,y,.20f),new Vector3(1.65f,.09f,.70f),"Concrete");
                    for(int i=0;i<6;i++){float h=.43f+((i+row)%3)*.07f;Box("Binder_"+row+"_"+i,t,new Vector3(-.62f+i*.24f,y+.05f+h*.5f,.14f),new Vector3(.18f,h,.48f),(i+row)%3==0?"Apricot":(i+row)%3==1?"Sage":"Blue");
                        Box("BinderIndex_"+row+"_"+i,t,new Vector3(-.62f+i*.24f,y+.26f,-.105f),new Vector3(.07f,.11f,.012f),"Paper");}
                }
            });
            SaveKit("MeetingTable",t=>{
                Box("Top",t,new Vector3(0,.96f,0),new Vector3(4.1f,.13f,1.35f),"Oak");
                foreach(float x in new[]{-1.3f,1.3f})Box("Pedestal",t,new Vector3(x,.45f,0),new Vector3(.15f,.9f,.80f),"Metal");
                for(int i=0;i<3;i++)Box("Agenda_"+i,t,new Vector3(-1.15f+i*1.15f,1.04f,-.12f),new Vector3(.52f,.025f,.38f),"Paper");
                Box("ConferenceSpeaker",t,new Vector3(0,1.08f,.32f),new Vector3(.40f,.09f,.25f),"Ink");
            });
            SaveKit("Printer",t=>{
                Box("Base",t,new Vector3(0,.57f,0),new Vector3(1.25f,1.14f,.85f),"Concrete");
                Box("Lid",t,new Vector3(0,1.20f,0),new Vector3(1.32f,.15f,.89f),"Ink");
                Box("PaperOut",t,new Vector3(.12f,.85f,-.44f),new Vector3(.76f,.22f,.04f),"Ink");
                Box("PrintedSheets",t,new Vector3(.10f,.77f,-.53f),new Vector3(.62f,.035f,.25f),"Paper");
                Box("Control",t,new Vector3(-.38f,1.28f,-.24f),new Vector3(.29f,.08f,.25f),"Blue");
            });
            SaveKit("Bench",t=>{
                Box("Seat",t,new Vector3(0,.50f,0),new Vector3(2.6f,.19f,.70f),"Apricot");
                Box("Back",t,new Vector3(0,.90f,.28f),new Vector3(2.6f,.65f,.12f),"Apricot");
                foreach(float x in new[]{-1f,1f})Box("Leg",t,new Vector3(x,.22f,0),new Vector3(.11f,.45f,.54f),"Ink");
            });
            SaveKit("Planter",t=>{
                MeshPart("Pot",t,Faceted("Planter10",true),new Vector3(0,.30f,0),new Vector3(.58f,.60f,.58f),"Concrete");
                Box("Stem",t,new Vector3(0,.94f,0),new Vector3(.05f,1.1f,.05f),"Oak");
                for(int i=0;i<5;i++){float a=i*2.4f;MeshPart("Leaf_"+i,t,Faceted("LeafOcta",false),new Vector3(Mathf.Cos(a)*.28f,1.00f+i*.10f,Mathf.Sin(a)*.23f),new Vector3(.57f,.88f,.40f),i%2==0?"Leaf":"LeafLight");}
            });
            SaveKit("CeilingStrip",t=>{
                Box("Reflector",t,Vector3.zero,new Vector3(3.6f,.12f,.34f),"Concrete");
                Box("Diffuser",t,new Vector3(0,-.07f,-.04f),new Vector3(3.3f,.045f,.18f),"Light");
                foreach(float x in new[]{-1.25f,1.25f})Box("Suspension",t,new Vector3(x,.35f,0),new Vector3(.025f,.65f,.025f),"Metal");
            });
            SaveKit("WindowBay",t=>{
                Box("Reveal",t,Vector3.zero,new Vector3(3.55f,3.55f,.18f),"Reveal");
                Box("Glazing",t,new Vector3(0,0,-.11f),new Vector3(3.27f,3.27f,.05f),"Window");
                Box("LightPane",t,new Vector3(-.86f,.20f,-.145f),new Vector3(1.33f,2.76f,.025f),"WindowLight");
                for(int i=0;i<4;i++){float h=.45f+(i%3)*.25f;Box("DistantBlock_"+i,t,new Vector3(-1.18f+i*.74f,-1.52f+h*.5f,-.17f),new Vector3(.52f,h,.018f),"Skyline");}
                Box("VerticalMullion",t,new Vector3(0,0,-.20f),new Vector3(.07f,3.40f,.08f),"Chalk");
                Box("HorizontalMullion",t,new Vector3(0,-.52f,-.20f),new Vector3(3.40f,.07f,.08f),"Chalk");
                Box("Sill",t,new Vector3(0,-1.82f,-.13f),new Vector3(3.75f,.12f,.42f),"Chalk");
            });
            SaveKit("NoticeBoard",t=>{
                Box("Frame",t,Vector3.zero,new Vector3(2.20f,1.20f,.13f),"Oak");
                Box("PinBoard",t,new Vector3(0,0,-.075f),new Vector3(2.04f,1.04f,.04f),"Sage");
                for(int i=0;i<4;i++){var p=Box("Sheet_"+i,t,new Vector3(-.71f+i*.47f,(i%2==0?.08f:-.06f),-.105f),new Vector3(.35f,.62f,.01f),"Paper");p.transform.localRotation=Quaternion.Euler(0,0,(i%3-1)*4f);}
            });
        }

        static void Sign(string name,string text,Transform parent,float x,float y,float width=5.2f,float depth=2.15f)
        {
            int lines=text.Split('\n').Length;float h=lines==1?.64f:1.02f;
            WorldBox(name+"_Board",parent,At(x,y,depth),new Vector3(width,h,.06f),"Chalk");
            WorldBox(name+"_Index",parent,At(x-width*.5f+.045f,y,depth-.037f),new Vector3(.09f,h,.02f),"Sage");
            var go=Group(name+"_Chinese",parent);go.position=At(x,y,depth-.045f);
            var tm=go.gameObject.AddComponent<TextMesh>();tm.text=text;tm.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.fontSize=64;tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.color=Ink;
            tm.characterSize=Mathf.Min(.065f,(width-.35f)/(6.4f*Mathf.Max(1,text.Split('\n').Max(s=>s.Length))));
            var r=tm.GetComponent<Renderer>();r.sharedMaterial=tm.font.material;Configure(r);
            // The scene owner's explicit adultWorldRoot localization scope supplies
            // the Chinese runtime font. Capture() supplies it temporarily in Edit Mode.
        }
        static bool IsTerrain(BoxCollider c)
        {
            if(!c || c.isTrigger || !c.enabled || !c.gameObject.activeInHierarchy) return false;
            var p=c.transform.parent;string n=c.name;
            if(p==route.Find("01_UpperRoute"))return n.StartsWith("Upper_",StringComparison.Ordinal)||n=="FirstStep_Approach"||n.StartsWith("MouseStair_",StringComparison.Ordinal);
            if(p==route.Find("02_LowerRoute"))return n.StartsWith("Lower_",StringComparison.Ordinal)||n=="LowerFirstStep_Approach"||n=="ArrivalFloor";
            return p==route.Find("03_SectionConnection")&&n.StartsWith("Descent_",StringComparison.Ordinal);
        }
        static void TerrainArt()
        {
            var group=Group("00_ExactTerrainShells",root);group.position=route.position;
            foreach(var c in terrain)
            {
                Bounds b=c.bounds;var old=c.GetComponent<Renderer>();if(old){old.enabled=false;Record(old);}
                var g=Group(c.name,group);g.position=b.center;
                // Every shell is bounded by the ORIGINAL collider. Never span gaps,
                // change roof clearance, extend a platform, or add a floor collider.
                Box("ConcreteBody",g,Vector3.zero,b.size,"Concrete");
                float cap=Mathf.Min(.12f,b.size.y*.18f),edge=Mathf.Min(.032f,cap*.3f);
                // Camera looks +Z. Front faces sit 5-7 mm ahead of the solid's
                // front face; their complete XY silhouette stays inside its bounds.
                Box("WalkableRim",g,new Vector3(0,b.extents.y-cap*.5f,-b.extents.z+.025f),new Vector3(b.size.x,cap,.06f),"Chalk");
                Box("RimJoint",g,new Vector3(0,b.extents.y-cap-edge*.5f,-b.extents.z+.0165f),new Vector3(b.size.x,edge,.045f),"Ink");
                if(b.size.y>.55f)
                    for(float x=-b.extents.x+2.2f;x<b.extents.x-.2f;x+=2.2f)
                        Box("ConcreteJoint",g,new Vector3(x,-cap*.5f,-b.extents.z+.008f),new Vector3(.018f,b.size.y-cap-.015f,.03f),"Reveal");
                if(b.min.y>.3f)Box("Soffit",g,new Vector3(0,-b.extents.y+.035f,-b.extents.z+.029f),new Vector3(b.size.x,.065f,.07f),"Metal");
            }
        }
        static void Architecture(Transform g,Zone z)
        {
            float w=z.to-z.from,mid=(z.from+z.to)*.5f;
            // Camera looks +Z from z20; ALL walls and office furnishings are behind
            // the z40 playable plane. This is an open-front architectural cutaway.
            WorldBox("RearWall",g,At(mid,(z.ceiling-6)*.5f,9.9f),new Vector3(w,z.ceiling+6,.18f),z.accent=="Apricot"?"WallWarm":z.accent=="Blue"?"WallCool":"Wall");
            WorldBox("WallColourBand",g,At(mid,z.floor+1.10f,9.77f),new Vector3(w,2.20f,.05f),z.accent);
            WorldBox("WallDado",g,At(mid,z.floor+2.25f,9.70f),new Vector3(w,.10f,.06f),"Chalk");
            WorldBox("UpperCornice",g,At(mid,z.ceiling-.20f,8.8f),new Vector3(w,.28f,1.2f),"Concrete");
            foreach(float x in new[]{z.from+.11f,z.to-.11f})
                WorldBox("RearColumn",g,At(x,(z.ceiling-2)*.5f,8.5f),new Vector3(.22f,z.ceiling+2,.48f),"Chalk");
            for(float x=z.from+3f;x<z.to-1.8f;x+=5.4f)
            {
                Place("WindowBay",g,x,z.floor+4.45f,9.56f);
                Place("CeilingStrip",g,x,z.ceiling-1.0f,5.6f);
            }
            if(w>=6)Sign("Department",z.title,g,z.from+Mathf.Min(5,w*.5f),z.floor+5.9f,Mathf.Min(7,w-.7f),3.0f);
            else Sign("Department",z.title,g,mid,6.0f,Mathf.Max(2.8f,w-.30f),3.0f);
        }
        static void Desk(Transform g,float x,float y,float depth=5.2f)
        { Place("Workstation",g,x,y,depth);Place("TaskChair",g,x,y,depth-1.0f); }
        static void Rooms()
        {
            var backdrop=Group("10_DeepInterior",root);backdrop.position=route.position;
            WorldBox("InteriorBeyondRoute",backdrop,At(74,3.0f,13.8f),new Vector3(166,29,.14f),"WallCool");
            WorldBox("ServiceVoidBelowPlatforms",backdrop,At(74,-5.0f,11.8f),new Vector3(156,6,.12f),"DeepWell");
            foreach(var z in Zones)
            {
                var g=Group(z.id,root);g.position=At(z.from,0);Architecture(g,z);
                switch(z.id)
                {
                    case "01_Reception":
                        Place("ReceptionCounter",g,4.1f,0,5.3f);Place("Bench",g,13.4f,0,5.8f);
                        Place("Planter",g,1.3f,0,4.6f,1.15f);Place("Planter",g,18.5f,0,5.4f);
                        Place("NoticeBoard",g,11.9f,3.3f,8.8f);Sign("Reception","欢迎来到办公楼",g,4.4f,3.35f,5.7f);
                        break;
                    case "02_MeetingRooms":
                        foreach(float x in new[]{25.1f,36.8f}){Place("MeetingTable",g,x,0,5.6f);Place("TaskChair",g,x-1.25f,0,4.4f);Place("TaskChair",g,x+1.25f,0,4.4f);}
                        Place("NoticeBoard",g,25.8f,3.5f,8.8f);Place("Planter",g,40.7f,0,5.4f);
                        Sign("GlassNotice","玻璃隔断\nE · 使用棒球棍",g,33.5f,4.65f,5.2f);
                        break;
                    case "03_Workstations":
                        Desk(g,43.7f,0);Desk(g,49.4f,0);Desk(g,54.3f,0);
                        Place("Printer",g,56.6f,0,5.4f);Place("Planter",g,51.7f,0,6.4f);
                        break;
                    case "04_Records":
                        Place("ArchiveCabinet",g,59.8f,0,5.1f);Place("OpenFileShelf",g,63.4f,0,5.2f);
                        Place("ArchiveCabinet",g,68.0f,3.7f,5.4f);Place("NoticeBoard",g,68.0f,7.45f,8.8f);
                        break;
                    case "05_ConnectingGallery":
                        Sign("NextDepartment","主管办公室  →",g,73.3f,4.9f,4.7f);
                        for(int i=0;i<3;i++)WorldBox("VerticalWayfinding_"+i,g,At(72.1f+i*.48f,1.7f,8.9f),new Vector3(.22f,3.4f,.04f),"Apricot");
                        break;
                    case "06_Manager":
                        Place("OpenFileShelf",g,79.5f,0,6.6f);Place("Printer",g,84.3f,0,5.2f);
                        Place("MeetingTable",g,94.7f,.8f,5.3f);Place("TaskChair",g,96.3f,.8f,6.25f);
                        Place("Planter",g,98.0f,.8f,5.0f,1.2f);Place("NoticeBoard",g,87.0f,3.7f,8.9f);
                        for(int i=0;i<12;i++)WorldBox("AcousticFin_"+i,g,At(91.5f+i*.43f,3.3f,8.9f),new Vector3(.09f,4.3f,.14f),"Oak");
                        Sign("Manager","E · 给主管借个火\n打火机仍会保留",g,92.0f,5.7f,6.0f);
                        break;
                    case "07_UpperRecords":
                        Desk(g,101.1f,.8f,5.2f);Place("ArchiveCabinet",g,111.8f,4.9f,5.1f);
                        Place("OpenFileShelf",g,114.6f,2.5f,5.2f);Place("OpenFileShelf",g,117.5f,2.5f,5.3f);
                        Sign("Climb","在房间内摆放书本\n投影形成上行通道",g,105.2f,7.45f,6.2f);
                        Sign("GlassNotice","玻璃隔断\nE · 使用棒球棍",g,116.0f,8.1f,4.8f);
                        break;
                    case "08_Atrium":
                        // Props occupy the ACTUAL islands only. No fake bridge or
                        // floor decoration is drawn between their walkable edges.
                        Place("Bench",g,128.2f,.8f,5.1f);Place("Planter",g,131.0f,.8f,5.5f,1.25f);
                        Place("Planter",g,136.4f,3.5f,5.3f);Place("Bench",g,142.8f,.5f,5.2f,.75f);
                        for(float x=121.5f;x<144;x+=4.3f)
                            WorldBox("AtriumWindowPier",g,At(x,3.8f,8.65f),new Vector3(.17f,15,.35f),"Chalk");
                        Sign("Bridge","书本投影 · 连起中庭平台",g,125.4f,6.6f,7.2f);
                        break;
                    case "09_Departure":
                        Place("ReceptionCounter",g,146.35f,.5f,5.2f,.68f);
                        Sign("Exit","E · 完成交接",g,146.1f,3.3f,3.2f);
                        break;
                }
            }
        }

        static Mesh Compound(string name,PartSpec[] parts,Bounds target)
        {
            string path=Art+"/Meshes/"+name+".asset";var m=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(m)return m;
            var combinations=parts.Select(p=>new CombineInstance{mesh=cube,transform=Matrix4x4.TRS(target.center+Vector3.Scale(p.p,target.size),Quaternion.identity,Vector3.Scale(p.s,target.size))}).ToArray();
            m=new Mesh{name=name};m.CombineMeshes(combinations,false,true);m.RecalculateBounds();AssetDatabase.CreateAsset(m,path);generatedAssets.Add(m);return m;
        }
        static void ReplaceVisual(MeshFilter filter,string meshName,PartSpec[] parts)
        {
            Require(filter&&filter.sharedMesh,"Missing mechanic visual mesh: "+meshName);var r=filter.GetComponent<Renderer>();Require(r,"Mechanic needs its original renderer.");
            Require(mutableMeshes.Contains(filter)&&mutableRenderers.Contains(r),"Visual not on the protection allowlist.");
            filter.sharedMesh=Compound(meshName,parts,filter.sharedMesh.bounds);
            r.sharedMaterials=parts.Select(p=>M(p.m)).ToArray();Record(filter);Record(r);
        }
        static PartSpec P(float x,float y,float z,float sx,float sy,float sz,string material)
        { return new PartSpec(new Vector3(x,y,z),new Vector3(sx,sy,sz),material); }
        static MeshFilter MouseVisual(AdultDraggableBlock block)
        { var named=block.transform.Find("Visual");if(!named)named=block.transform.Find("MovableBody");return named?named.GetComponent<MeshFilter>():null; }
        static void MechanicArt()
        {
            var g=Group("11_MechanicWayfinding",root);g.position=route.position;
            foreach(var label in route.GetComponentsInChildren<TextMesh>(true))
            {var r=label.GetComponent<Renderer>();if(r){r.enabled=false;Record(r);}}
            foreach(string n in new[]{"LeftBoundary","RightBoundary"})
            {var t=route.Find(n);if(t){var r=t.GetComponent<Renderer>();if(r){r.enabled=false;Record(r);}}}
            foreach(var d in route.GetComponentsInChildren<LockedDoor>(true))
            {
                var f=d.GetComponent<MeshFilter>();
                ReplaceVisual(f,"GateLeaf_"+d.name,new[]{P(0,0,.02f,1,1,.96f,"Door"),P(0,.02f,-.475f,.74f,.90f,.04f,"Apricot"),P(0,.24f,-.499f,.46f,.018f,.002f,"Paper"),P(0,-.23f,-.499f,.46f,.018f,.002f,"Paper")});
                var b=d.solidCollider.bounds;float x=route.InverseTransformPoint(b.center).x;
                // A shallow frame is on the BACK wall, not on the runtime door leaf.
                foreach(float side in new[]{-1f,1f})WorldBox(d.name+"_WallJamb",g,new Vector3(b.center.x+side*.42f,b.center.y,42.65f),new Vector3(.14f,b.size.y+.25f,.08f),"Metal");
                WorldBox(d.name+"_WallHeader",g,new Vector3(b.center.x,b.max.y+.12f,42.65f),new Vector3(.98f,.14f,.08f),"Metal");
                var plate=d.transform.parent.GetComponentsInChildren<WeightedPressurePlate>(true).Single();
                Vector3 pp=route.InverseTransformPoint(plate.transform.position);
                Sign(d.name+"_Instructions","行李箱压住按钮\n通过后按 V 收回",g,pp.x-1.7f,pp.y+2.70f,5.5f);
                float left=Mathf.Min(pp.x,x),right=Mathf.Max(pp.x,x);
                WorldBox(d.name+"_ConnectionDiagram",g,At((left+right)*.5f,pp.y+.35f,2.2f),new Vector3(Mathf.Max(.03f,right-left),.035f,.025f),"Clay");
            }
            foreach(var glass in route.GetComponentsInChildren<AdultBreakableGlass>(true))
                foreach(var r in glass.closedVisuals)if(r){r.sharedMaterial=M("Glass");Record(r);}
            foreach(var mouse in route.GetComponentsInChildren<AdultDraggableBlock>(true))
            {
                var f=MouseVisual(mouse);
                ReplaceVisual(f,"MovableOfficeModule_"+mouse.name,new[]{
                    P(0,0,.025f,1,1,.95f,"MoveBlue"),P(0,.25f,-.472f,.86f,.39f,.045f,"Blue"),P(0,-.25f,-.472f,.86f,.39f,.045f,"Blue"),
                    P(-.20f,.25f,-.498f,.19f,.10f,.004f,"Paper"),P(-.20f,-.25f,-.498f,.19f,.10f,.004f,"Paper"),
                    P(.22f,.25f,-.498f,.23f,.038f,.004f,"Ink"),P(.22f,-.25f,-.498f,.23f,.038f,.004f,"Ink")});
                var p=route.InverseTransformPoint(mouse.transform.position);
                Sign(mouse.name+"_Guide","鼠标 · 拖动蓝色文件模块\nSHIFT · 关闭吸附",g,p.x-1.2f,Mathf.Max(4.8f,p.y+2.1f),6.1f);
            }
            var boss=route.GetComponentsInChildren<AdultBossInteraction>(true).Single();
            ReplaceVisual(boss.transform.Find("BossBody").GetComponent<MeshFilter>(),"ManagerBody",new[]{
                P(-.20f,-.30f,0,.28f,.40f,.22f,"Ink"),P(.20f,-.30f,0,.28f,.40f,.22f,"Ink"),
                P(0,.14f,0,.72f,.72f,.23f,"Ink"),P(-.44f,.13f,0,.12f,.55f,.16f,"Ink"),P(.44f,.13f,0,.12f,.55f,.16f,"Ink"),
                P(0,.32f,-.123f,.22f,.34f,.012f,"Paper"),P(0,.22f,-.134f,.065f,.35f,.008f,"Clay")});
            ReplaceVisual(boss.transform.Find("BossHead").GetComponent<MeshFilter>(),"ManagerHead",new[]{
                P(0,0,0,.84f,.88f,.78f,"Skin"),P(0,.37f,.02f,.91f,.23f,.83f,"Hair"),
                P(-.20f,.04f,-.398f,.10f,.055f,.014f,"Ink"),P(.20f,.04f,-.398f,.10f,.055f,.014f,"Ink"),
                P(0,-.22f,-.398f,.22f,.025f,.014f,"Clay")});
            // Same original renderers are still owned by the boss, door, glass and
            // mouse scripts. Moving/stepping aside/hiding does not leave art behind.
        }

        static Dictionary<int,string> Protect(Scene scene)
        {
            var result=new Dictionary<int,string>();
            foreach(var t in scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Transform>(true)).Where(t=>!Ours(t)))
            {
                result[t.gameObject.GetInstanceID()]=EditorJsonUtility.ToJson(t.gameObject);
                foreach(var component in t.GetComponents<Component>())
                {
                    Require(component,"Missing original component: "+PathOf(t));
                    var json=JObject.Parse(EditorJsonUtility.ToJson(component));
                    var body=json.Count==1&&json.Properties().First().Value is JObject?(JObject)json.Properties().First().Value:json;
                    if(component==world)body.Remove("m_Children");
                    var r=component as Renderer;if(r&&mutableRenderers.Contains(r)){body.Remove("m_Enabled");body.Remove("m_Materials");}
                    var f=component as MeshFilter;if(f&&mutableMeshes.Contains(f))body.Remove("m_Mesh");
                    result[component.GetInstanceID()]=json.ToString(Formatting.None);
                }
            }
            return result;
        }
        static void AssertProtection(Dictionary<int,string> before,Scene scene)
        {
            var after=Protect(scene);var bad=before.Where(p=>!after.ContainsKey(p.Key)||p.Value!=after[p.Key]).Select(p=>p.Key).Take(12).ToArray();
            Require(before.Count==after.Count&&bad.Length==0,"Protected original scene component changed: "+string.Join(",",bad));
        }
        static void GatherAllowlist()
        {
            mutableRenderers.Clear();mutableMeshes.Clear();
            foreach(var c in terrain){var r=c.GetComponent<Renderer>();if(r)mutableRenderers.Add(r);}
            foreach(var label in route.GetComponentsInChildren<TextMesh>(true))mutableRenderers.Add(label.GetComponent<Renderer>());
            foreach(string n in new[]{"LeftBoundary","RightBoundary"}){var t=route.Find(n);if(t)mutableRenderers.Add(t.GetComponent<Renderer>());}
            foreach(var door in route.GetComponentsInChildren<LockedDoor>(true)){mutableMeshes.Add(door.GetComponent<MeshFilter>());foreach(var r in door.closedVisuals)mutableRenderers.Add(r);}
            foreach(var glass in route.GetComponentsInChildren<AdultBreakableGlass>(true))foreach(var r in glass.closedVisuals)mutableRenderers.Add(r);
            foreach(var mouse in route.GetComponentsInChildren<AdultDraggableBlock>(true)){var f=MouseVisual(mouse);Require(f,"Expected existing mouse Visual mesh.");mutableMeshes.Add(f);mutableRenderers.Add(f.GetComponent<Renderer>());}
            var boss=route.GetComponentsInChildren<AdultBossInteraction>(true).Single();
            foreach(string n in new[]{"BossBody","BossHead"}){var t=boss.transform.Find(n);Require(t,"Expected authored boss visual.");mutableMeshes.Add(t.GetComponent<MeshFilter>());mutableRenderers.Add(t.GetComponent<Renderer>());}
            mutableRenderers.Remove(null);mutableMeshes.Remove(null);
        }
        static Scene RequireScene()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating,"Use settled Edit Mode.");
            var scene=SceneManager.GetActiveScene();Require(scene.path==ScenePath&&SceneManager.sceneCount==1,"Open formal Level03 alone; this builder never opens scenes.");return scene;
        }
        static void SaveGeneratedAssets()
        {
            foreach(var asset in generatedAssets)
            {
                if(!asset)continue;
                string path=AssetDatabase.GetAssetPath(asset);
                Require(path.StartsWith(Art+"/",StringComparison.Ordinal)||path.StartsWith(Prefabs+"/",StringComparison.Ordinal),"Refusing to save an asset outside this artwork: "+path);
                AssetDatabase.SaveAssetIfDirty(asset);
            }
        }
        public static string Build()
        {
            var scene=RequireScene();Require(!scene.isDirty,"Save the reviewed Level03 before installing artwork.");
            world=scene.GetRootGameObjects().Single(o=>o.name=="_MirrorWorld").transform;route=world.Find("Level03_Adult");Require(route,"Authored adult route missing.");
            Require(!world.Find(RootName),"Office art is already installed. Edit its prefabs incrementally; do not rebuild the route.");
            Require(Vector3.Distance(route.position,new Vector3(180,0,40))<.01f&&Quaternion.Angle(route.rotation,Quaternion.identity)<.01f&&Vector3.Distance(route.lossyScale,Vector3.one)<.001f,"Unexpected route basis.");
            session=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<GameSession>(true)).Single();
            terrain=route.GetComponentsInChildren<BoxCollider>(true).Where(IsTerrain).ToArray();Require(terrain.Length==32,"Expected 32 live static terrain segments, got "+terrain.Length);
            Require(route.GetComponentsInChildren<LockedDoor>(true).Length==5&&route.GetComponentsInChildren<AdultBreakableGlass>(true).Length==7&&route.GetComponentsInChildren<AdultDraggableBlock>(true).Length==3,"Review the current adult mechanic inventory first.");
            Require(Mathf.Abs(session.sideCamera.orthographicSize-5.6f)<.01f&&session.sideCamera.farClipPlane>=35,"Unexpected 2D view/depth; do not change its lens to fit artwork.");
            root=null;GatherAllowlist();var before=Protect(scene);
            var renderRollback=mutableRenderers.Select(r=>new RenderState{r=r,enabled=r.enabled,materials=r.sharedMaterials}).ToArray();
            var meshRollback=mutableMeshes.Select(f=>new MeshState{f=f,mesh=f.sharedMesh}).ToArray();
            Directory.CreateDirectory(Output+"/Build");if(!File.Exists(Output+"/Build/Level03.BeforeArt.unity.txt"))File.Copy(scene.path,Output+"/Build/Level03.BeforeArt.unity.txt");
            Folder(Art+"/Materials");Folder(Art+"/Meshes");Folder(Prefabs+"/Kit");Folder(Prefabs+"/Sections");materials.Clear();kit.Clear();generatedAssets.Clear();
            root=Group(RootName,world);
            try
            {
                var primitive=GameObject.CreatePrimitive(PrimitiveType.Cube);cube=primitive.GetComponent<MeshFilter>().sharedMesh;Object.DestroyImmediate(primitive);
                Palette();BuildKit();TerrainArt();Rooms();MechanicArt();AssertProtection(before,scene);ValidateArt(root);
                foreach(Transform group in root)
                {
                    string path=Prefabs+"/Sections/PF_Office2D_"+group.name+".prefab";
                    var saved=PrefabUtility.SaveAsPrefabAssetAndConnect(group.gameObject,path,InteractionMode.AutomatedAction);
                    Require(saved,"Section save failed: "+path);generatedAssets.Add(saved);
                }
                AssertProtection(before,scene);ValidateArt(root);SaveGeneratedAssets();EditorSceneManager.MarkSceneDirty(scene);
                var audit=new {
                    scene=ScenePath,sceneSaved=false,root=PathOf(root),route=new{minX=180,maxX=328,planeZ=40,terrainSegments=terrain.Length},
                    sections=Zones.Select(z=>new{z.id,z.title,from=180+z.from,to=180+z.to}).ToArray(),
                    colliderCountAdded=0,lightsAdded=0,gameplayBindingsChanged=0,originalTransformsChanged=0,
                    protectedRecords=before.Count,renderersAdded=root.GetComponentsInChildren<Renderer>(true).Length,
                    allowedRendererFields=new[]{"m_Enabled","m_Materials"},allowedMeshFilterFields=new[]{"m_Mesh"},
                    rendererAllowlist=mutableRenderers.Select(r=>PathOf(r.transform)).OrderBy(s=>s).ToArray(),
                    meshAllowlist=mutableMeshes.Select(f=>PathOf(f.transform)).OrderBy(s=>s).ToArray(),
                    fontNote="Existing scene localizer must opt in to adultWorldRoot=_MirrorWorld; this builder does not alter that component."
                };
                string json=JsonConvert.SerializeObject(audit,Formatting.Indented);File.WriteAllText(Output+"/Build/ArtInstallAudit.json",json);
                return "Office art installed; scene intentionally unsaved. "+json;
            }
            catch
            {
                foreach(var s in meshRollback)if(s.f){s.f.sharedMesh=s.mesh;Record(s.f);}
                foreach(var s in renderRollback)if(s.r){s.r.enabled=s.enabled;s.r.sharedMaterials=s.materials;Record(s.r);}
                if(root)Object.DestroyImmediate(root.gameObject);throw;
            }
        }
        static void ValidateArt(Transform artRoot)
        {
            Require(artRoot.GetComponentsInChildren<Collider>(true).Length==0,"Decorative art must not add colliders.");
            Require(artRoot.GetComponentsInChildren<Rigidbody>(true).Length==0&&artRoot.GetComponentsInChildren<Light>(true).Length==0,"Art must not add physics or lights.");
            Require(artRoot.GetComponentsInChildren<MonoBehaviour>(true).Length==0,"The static office art must not introduce gameplay behaviours.");
            foreach(var r in artRoot.GetComponentsInChildren<Renderer>(true))
            {
                Require(r.shadowCastingMode==ShadowCastingMode.Off&&!r.receiveShadows,"2D art must not cast or receive shadows.");
                Require(r.sharedMaterials.All(m=>m!=null),"Missing art material: "+PathOf(r.transform));
                Require(r.bounds.max.z<54.5f,"Artwork exceeds the existing camera far plane: "+PathOf(r.transform));
            }
        }
        public static string Validate()
        {
            RequireScene();var w=GameObject.Find("_MirrorWorld");Require(w,"MirrorWorld missing.");var installed=w.transform.Find(RootName);Require(installed,"Office art missing.");ValidateArt(installed);
            return "Office art has no added colliders/physics/lights/scripts, no casting or receiving shadows, and fits existing camera depth.";
        }
        public static string SaveReviewed()
        { Validate();var scene=RequireScene();Require(EditorSceneManager.SaveScene(scene),"Could not save Level03.");return "Reviewed office artwork saved in Level03."; }
        public static string Capture(string name,float x,float y,float size=5.6f,int width=1920,int height=1080)
        {
            RequireScene();var owner=Object.FindFirstObjectByType<GameSession>();Require(owner,"GameSession missing.");
            var w=GameObject.Find("_MirrorWorld");var installed=w?w.transform.Find(RootName):null;Require(installed,"Office artwork required.");
            var labels=installed.GetComponentsInChildren<TextMesh>(true);var fonts=labels.Select(t=>t.font).ToArray();var mats=labels.Select(t=>t.GetComponent<Renderer>().sharedMaterial).ToArray();
            Font font=null;GameObject cameraObject=null;RenderTexture rt=null;Texture2D image=null;var previous=RenderTexture.active;
            try
            {
                string fontName=new[]{"Microsoft YaHei","Microsoft YaHei UI","SimHei","Noto Sans CJK SC","Noto Sans SC"}.FirstOrDefault(n=>Font.GetOSInstalledFontNames().Contains(n));
                Require(fontName!=null,"Install an available CJK font before taking Chinese sign screenshots.");font=Font.CreateDynamicFontFromOSFont(fontName,64);
                foreach(var t in labels){t.font=font;t.GetComponent<Renderer>().sharedMaterial=font.material;font.RequestCharactersInTexture(t.text,t.fontSize);}
                cameraObject=new GameObject("__OfficeArtCapture"){hideFlags=HideFlags.HideAndDontSave};var camera=cameraObject.AddComponent<Camera>();camera.CopyFrom(owner.sideCamera);camera.enabled=false;
                camera.transform.SetPositionAndRotation(new Vector3(x,y,20),Quaternion.identity);camera.orthographic=true;camera.orthographicSize=size;camera.aspect=(float)width/height;
                var data=camera.GetUniversalAdditionalCameraData();data.SetRenderer(1);data.renderShadows=false;data.renderPostProcessing=false;data.antialiasing=AntialiasingMode.None;
                rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);rt.Create();RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                RenderTexture.active=rt;image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
                Directory.CreateDirectory(Output+"/Screenshots");string path=Output+"/Screenshots/"+name+".png";File.WriteAllBytes(path,image.EncodeToPNG());return Path.GetFullPath(path);
            }
            finally
            {
                for(int i=0;i<labels.Length;i++)if(labels[i]){labels[i].font=fonts[i];labels[i].GetComponent<Renderer>().sharedMaterial=mats[i];}
                RenderTexture.active=previous;if(image)Object.DestroyImmediate(image);if(rt){rt.Release();Object.DestroyImmediate(rt);}if(cameraObject)Object.DestroyImmediate(cameraObject);if(font)Object.DestroyImmediate(font);
            }
        }
        public static string CaptureAll()
        {
            Capture("01_Reception",190,3.2f);Capture("02_Meeting",211,3.2f);Capture("03_Workstations",230,3.2f);
            Capture("04_Records",244,4.3f);Capture("05_Connection",253,4.3f);Capture("06_Manager",273.3f,3.7f);
            Capture("07_UpperRecords",291,6.1f);Capture("08_Atrium",312,4.0f);Capture("09_Departure",324,3.3f);
            return Capture("00_FullRoute",254,3.4f,9,8192,960);
        }
    }
}

