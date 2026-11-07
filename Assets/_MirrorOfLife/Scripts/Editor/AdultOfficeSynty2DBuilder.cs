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
    // Imports no external art. All visible geometry comes from PolygonOffice
    // meshes. Gameplay roots, colliders, references and camera lenses are fixed.
    // Only the editor owner should install and execute this draft, once.
    public static class AdultOfficeSynty2DBuilder
    {
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity";
        public const string Art = "Assets/_MirrorOfLife/Art/AdultOfficeSynty2D";
        public const string Prefabs = "Assets/_MirrorOfLife/Prefabs/Levels/Level03/OfficeSynty";
        public const string Output = "Documentation/Verification/AdultOfficeSynty_20261027";
        public const string RootName = "_AdultOfficeSynty_Level03";
        const string OldRootName = "_AdultOffice_Level03";
        static Transform world, route, root, oldRoot;
        static GameSession session;
        static BoxCollider[] terrain;
        static readonly Dictionary<string,string> paths = new Dictionary<string,string>();
        static readonly Dictionary<string,Source> sources = new Dictionary<string,Source>();
        static readonly Dictionary<string,GameObject> kit = new Dictionary<string,GameObject>();
        static readonly Dictionary<string,Material> materials = new Dictionary<string,Material>();
        static readonly HashSet<Object> owned = new HashSet<Object>();
        static readonly HashSet<Renderer> mutableRenderers = new HashSet<Renderer>();
        static readonly HashSet<MeshFilter> mutableMeshes = new HashSet<MeshFilter>();
        static readonly List<object> placements = new List<object>();
        sealed class Source { public string name; public Mesh mesh; public Material[] materials; }
        sealed class Piece { public Source source; public Matrix4x4 matrix; public string role; }
        sealed class RenderState { public Renderer r; public bool enabled; public Material[] materials; public JObject raw,refs; }
        sealed class MeshState { public MeshFilter f; public Mesh mesh; public JObject raw,refs; }
        sealed class Zone
        {
            public string id,title; public float from,to,floor,top;
            public Zone(string i,string t,float a,float b,float f,float y){id=i;title=t;from=a;to=b;floor=f;top=y;}
        }
        static readonly Zone[] Zones = {
            new Zone("01_Reception","接待大厅",0,21,0,7.4f),
            new Zone("02_Meeting","会议中心",21,42,0,7.4f),
            new Zone("03_Workstations","开放办公区",42,58,0,8.0f),
            new Zone("04_Records","档案与设备",58,70.5f,0,10.2f),
            new Zone("05_Connection","内部联系廊",70.5f,76,0,10.2f),
            new Zone("06_Manager","主管办公室",76,100,.8f,8.6f),
            new Zone("07_UpperRecords","资料阅览室",100,119.8f,2.5f,11.8f),
            new Zone("08_Atrium","采光中庭",119.8f,144.8f,0,12.0f),
            new Zone("09_Departure","人事交接",144.8f,148,.5f,9.0f)
        };

        static void Require(bool b,string message){if(!b)throw new InvalidOperationException(message);}
        static void Folder(string p){if(AssetDatabase.IsValidFolder(p))return;int n=p.LastIndexOf('/');Require(n>0,"Invalid folder "+p);Folder(p.Substring(0,n));AssetDatabase.CreateFolder(p.Substring(0,n),p.Substring(n+1));}
        static string PathOf(Transform t){return t.parent?PathOf(t.parent)+"/"+t.name:t.name;}
        static string ComponentKey(Component c){var siblings=c.GetComponents(c.GetType());return PathOf(c.transform)+"::"+c.GetType().FullName+"["+Array.IndexOf(siblings,c)+"]";}
        static JObject ReferenceFields(Component c)
        {
            var result=new JObject();var so=new SerializedObject(c);var p=so.GetIterator();
            while(p.Next(true))
            {
                if(p.propertyType!=SerializedPropertyType.ObjectReference)continue;
                if(p.propertyPath!="m_Mesh"&&!p.propertyPath.StartsWith("m_Materials.Array.data[",StringComparison.Ordinal))continue;
                var value=p.objectReferenceValue;string text="null";
                if(value){Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value,out string guid,out long id),"Expected persistent visual asset "+value.name);text="asset:"+AssetDatabase.GetAssetPath(value)+"#"+guid+":"+id;}
                result[p.propertyPath]=text;
            }
            return result;
        }
        static bool Ours(Transform t){return root&&(t==root||t.IsChildOf(root));}
        static void Record(Object o){EditorUtility.SetDirty(o);if(PrefabUtility.IsPartOfPrefabInstance(o))PrefabUtility.RecordPrefabInstancePropertyModifications(o);}
        static Transform Group(string n,Transform parent){var g=new GameObject(n);g.transform.SetParent(parent,false);return g.transform;}
        static Vector3 At(float x,float y,float depth=0){return route.TransformPoint(new Vector3(x,y,depth));}
        static void Configure(Renderer r){r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;}
        static bool ActiveUnder(Transform t,Transform stop){for(var p=t;p;p=p.parent){if(!p.gameObject.activeSelf)return false;if(p==stop)break;}return true;}
        static Mesh OwnMesh(Mesh mesh,string name)
        {
            mesh.name=name;string path=Art+"/Meshes/"+name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing){EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);mesh=existing;}
            else AssetDatabase.CreateAsset(mesh,path);owned.Add(mesh);return mesh;
        }
        static Texture SourceTexture(Material m,out string property)
        {
            foreach(string p in new[]{"_Albedo_Map","_BaseMap","_MainTex"})if(m.HasProperty(p)&&m.GetTexture(p)){property=p;return m.GetTexture(p);}
            property=null;return null;
        }
        static Material MaterialFor(Material source,string role)
        {
            Require(source,"Source material is missing.");string key=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source))+"_"+role;
            if(materials.TryGetValue(key,out var cached))return cached;
            bool glass=source.name.IndexOf("Glass",StringComparison.OrdinalIgnoreCase)>=0;
            string path=Art+"/Materials/M_"+source.name+"_"+role+".mat";
            var shader=Shader.Find(glass?"Universal Render Pipeline/Unlit":"MirrorOfLife/ChildTownPalette");Require(shader,"Required 2D shader missing.");
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(!m){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}else m.shader=shader;
            m.shaderKeywords=Array.Empty<string>();var tex=SourceTexture(source,out var prop);m.SetTexture("_BaseMap",tex);
            if(prop!=null){m.SetTextureScale("_BaseMap",source.GetTextureScale(prop));m.SetTextureOffset("_BaseMap",source.GetTextureOffset(prop));}
            Color tint=Color.white;if(source.HasProperty("_BaseColor"))tint=source.GetColor("_BaseColor");else if(source.HasProperty("_Color"))tint=source.GetColor("_Color");
            if(glass)
            {
                tint=new Color(.72f,.89f,.92f,.18f);m.SetColor("_BaseColor",tint);m.SetFloat("_Surface",1);m.SetFloat("_ZWrite",0);
                m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);m.SetFloat("_Cull",0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.SetOverrideTag("RenderType","Transparent");m.renderQueue=(int)RenderQueue.Transparent;
            }
            else
            {
                m.SetColor("_BaseColor",tint);m.SetFloat("_Haze",role=="Far"?.26f:role=="Wall"?.12f:role=="Back"?.07f:0f);m.SetFloat("_WorldBrick",0);m.renderQueue=(int)RenderQueue.Geometry;
            }
            m.SetShaderPassEnabled("ShadowCaster",false);m.enableInstancing=true;Record(m);owned.Add(m);materials[key]=m;return m;
        }
        static Source ReadSource(string name)
        {
            if(sources.TryGetValue(name,out var known))return known;
            Require(paths.TryGetValue(name,out string path),"Not in the measured PolygonOffice catalog: "+name);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Require(asset,"Missing source prefab "+path);
            var combine=new List<CombineInstance>();var mats=new List<Material>();
            foreach(var f in asset.GetComponentsInChildren<MeshFilter>(true))
            {
                var r=f.GetComponent<MeshRenderer>();if(!r||!r.enabled||!ActiveUnder(f.transform,asset.transform)||!f.sharedMesh)continue;
                Require(r.sharedMaterials.Length>=f.sharedMesh.subMeshCount,"Source material slot mismatch "+name);
                for(int i=0;i<f.sharedMesh.subMeshCount;i++)
                {
                    combine.Add(new CombineInstance{mesh=f.sharedMesh,subMeshIndex=i,transform=asset.transform.worldToLocalMatrix*f.transform.localToWorldMatrix});mats.Add(r.sharedMaterials[i]);
                }
            }
            Require(combine.Count>0,"No active static meshes in "+name);
            var mesh=new Mesh{indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(combine.ToArray(),false,true);mesh.RecalculateBounds();
            var s=new Source{name=name,mesh=OwnMesh(mesh,name),materials=mats.ToArray()};sources[name]=s;return s;
        }
        static GameObject Kit(string name,string role)
        {
            string key=name+"_"+role;if(kit.TryGetValue(key,out var known))return known;var s=ReadSource(name);var tmp=new GameObject(key);
            try
            {
                tmp.AddComponent<MeshFilter>().sharedMesh=s.mesh;var r=tmp.AddComponent<MeshRenderer>();r.sharedMaterials=s.materials.Select(m=>MaterialFor(m,role)).ToArray();Configure(r);
                var result=PrefabUtility.SaveAsPrefabAsset(tmp,Prefabs+"/Kit/PF_"+key+".prefab");Require(result,"Could not save art kit "+name);owned.Add(result);kit[key]=result;return result;
            }
            finally{Object.DestroyImmediate(tmp);}
        }
        static Bounds TransformBounds(Bounds b,Matrix4x4 m)
        {
            Vector3 first=m.MultiplyPoint3x4(b.min);var result=new Bounds(first,Vector3.zero);
            for(int i=0;i<8;i++)result.Encapsulate(m.MultiplyPoint3x4(new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z)));
            return result;
        }
        // Desired x/z are the rendered bounds center; y is the rendered bottom.
        // This accommodates off-center Synty pivots without guessing offsets.
        static GameObject Place(string asset,Transform parent,float x,float floor,float depth,float scale=1.35f,float yaw=180,string role="Near")
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(Kit(asset,role),parent);go.name=asset;
            var rotation=Quaternion.Euler(0,yaw,0);var b=TransformBounds(ReadSource(asset).mesh.bounds,Matrix4x4.TRS(Vector3.zero,rotation,Vector3.one*scale));
            go.transform.SetPositionAndRotation(At(x,floor,depth)-new Vector3(b.center.x,b.min.y,b.center.z),rotation);go.transform.localScale=Vector3.one*scale;
            Record(go.transform);placements.Add(new{asset,x,floor,depth,scale,yaw,role});return go;
        }
        static GameObject Fit(string asset,Transform parent,string name,Bounds target,Quaternion rotation,string role="Wall")
        {
            var s=ReadSource(asset);var rotated=TransformBounds(s.mesh.bounds,Matrix4x4.Rotate(rotation));
            Require(rotated.size.x>.0001f&&rotated.size.y>.0001f&&rotated.size.z>.0001f,"Cannot volume-fit planar source "+asset);
            var scale=new Vector3(target.size.x/rotated.size.x,target.size.y/rotated.size.y,target.size.z/rotated.size.z);
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            var mesh=TransformMesh(s,Matrix4x4.Translate(target.center)*Matrix4x4.Scale(scale)*Matrix4x4.Translate(-rotated.center)*Matrix4x4.Rotate(rotation),"Fit_"+name);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=s.materials.Select(m=>MaterialFor(m,role)).ToArray();Configure(r);
            // Mesh is authored in world coordinates; compensate parent only.
            go.transform.position=Vector3.zero;go.transform.rotation=Quaternion.identity;go.transform.localScale=Vector3.one;
            return go;
        }
        static Mesh TransformMesh(Source s,Matrix4x4 matrix,string name)
        {
            var list=new List<CombineInstance>();for(int i=0;i<s.mesh.subMeshCount;i++)list.Add(new CombineInstance{mesh=s.mesh,subMeshIndex=i,transform=matrix});
            var mesh=new Mesh{indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(list.ToArray(),false,true);mesh.RecalculateBounds();return OwnMesh(mesh,name);
        }
        static void Replace(MeshFilter original,IEnumerable<Piece> pieces,string name)
        {
            Require(original&&mutableMeshes.Contains(original),"Visual is not explicitly approved: "+name);
            var list=new List<CombineInstance>();var mats=new List<Material>();
            foreach(var p in pieces)for(int i=0;i<p.source.mesh.subMeshCount;i++)
            {list.Add(new CombineInstance{mesh=p.source.mesh,subMeshIndex=i,transform=p.matrix});mats.Add(MaterialFor(p.source.materials[i],p.role));}
            var mesh=new Mesh{indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(list.ToArray(),false,true);mesh.RecalculateBounds();original.sharedMesh=OwnMesh(mesh,name);Record(original);
            var r=original.GetComponent<MeshRenderer>();Require(r&&mutableRenderers.Contains(r),"Original Renderer missing: "+name);r.sharedMaterials=mats.ToArray();r.enabled=true;Record(r);
        }
        static Matrix4x4 FitWorld(Source s,Bounds target,Quaternion rotation,Transform into)
        {
            var b=TransformBounds(s.mesh.bounds,Matrix4x4.Rotate(rotation));Require(b.size.x>.0001f&&b.size.y>.0001f&&b.size.z>.0001f,"Degenerate source bounds.");
            return into.worldToLocalMatrix*Matrix4x4.Translate(target.center)*Matrix4x4.Scale(new Vector3(target.size.x/b.size.x,target.size.y/b.size.y,target.size.z/b.size.z))*Matrix4x4.Translate(-b.center)*Matrix4x4.Rotate(rotation);
        }
        static void Label(string name,string text,Transform parent,float x,float y,float depth=2.3f,float size=.030f)
        {
            var t=Group(name,parent);t.position=At(x,y,depth);var tm=t.gameObject.AddComponent<TextMesh>();tm.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");tm.text=text;
            tm.fontSize=64;tm.characterSize=size;tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.color=new Color(.11f,.16f,.18f);
            var r=tm.GetComponent<Renderer>();r.sharedMaterial=tm.font.material;Configure(r);
        }
        static bool IsTerrain(BoxCollider c)
        {
            if(!c||c.isTrigger||!c.enabled||!c.gameObject.activeInHierarchy)return false;
            var p=c.transform.parent;string n=c.name;if(p==route.Find("01_UpperRoute"))return n.StartsWith("Upper_",StringComparison.Ordinal)||n=="FirstStep_Approach"||n.StartsWith("MouseStair_",StringComparison.Ordinal);
            if(p==route.Find("02_LowerRoute"))return n.StartsWith("Lower_",StringComparison.Ordinal)||n=="LowerFirstStep_Approach"||n=="ArrivalFloor";
            return p==route.Find("03_SectionConnection")&&n.StartsWith("Descent_",StringComparison.Ordinal);
        }
        static void Terrain()
        {
            var s=ReadSource("SM_Bld_Wall_Baseboard_01");var turn=Quaternion.Euler(0,180,180);
            foreach(var c in terrain)
            {
                var b=c.bounds;var parts=new List<Piece>();int nx=Mathf.Max(1,Mathf.CeilToInt(b.size.x/2.5f));
                // Original collision silhouette is exact. Baseboard is at the
                // WALKABLE top after rotation; no independent rim/collision.
                for(int i=0;i<nx;i++)
                {
                    float width=b.size.x/nx;var tile=new Bounds(new Vector3(b.min.x+(i+.5f)*width,b.center.y,b.center.z),new Vector3(width,b.size.y,b.size.z));
                    parts.Add(new Piece{source=s,matrix=FitWorld(s,tile,turn,c.transform),role="Near"});
                }
                Replace(c.GetComponent<MeshFilter>(),parts,"Terrain_"+c.name);
            }
        }
        static void Architecture(Transform g,Zone z)
        {
            float width=z.to-z.from,baseY=z.floor-2f;int count=Mathf.Max(1,Mathf.CeilToInt(width/3.35f));float tile=width/count;
            for(int i=0;i<count;i++)
            {
                float cx=z.from+(i+.5f)*tile;
                Fit("SM_Bld_Wall_Blank_01",g,z.id+"_LowerWall_"+i,new Bounds(At(cx,(baseY+z.floor+2.1f)*.5f,9.7f),new Vector3(tile,4.1f,.15f)),Quaternion.Euler(0,180,0));
                float wy=z.floor+2.1f,wh=Mathf.Min(4.2f,z.top-wy);
                Fit(i%3==1?"SM_Bld_Wall_Baseboard_Window_02":"SM_Bld_Wall_Baseboard_Window_01",g,z.id+"_Window_"+i,new Bounds(At(cx,wy+wh*.5f,9.65f),new Vector3(tile,wh,.19f)),Quaternion.Euler(0,180,0));
                if(z.top>wy+wh+.1f)Fit("SM_Bld_Wall_Blank_01",g,z.id+"_UpperWall_"+i,new Bounds(At(cx,(wy+wh+z.top)*.5f,9.7f),new Vector3(tile,z.top-wy-wh,.15f)),Quaternion.Euler(0,180,0));
                if(i%2==0)Place("SM_Prop_Light_Fluorescent_01",g,cx,z.top-.75f,6.8f,1.4f,180,"Back");
            }
            foreach(float x in new[]{z.from+.13f,z.to-.13f})Fit("SM_Bld_Pillar_Interior_01",g,z.id+"_BoundaryColumn_"+x.ToString("F2",System.Globalization.CultureInfo.InvariantCulture),new Bounds(At(x,(baseY+z.top)*.5f,8.5f),new Vector3(.24f,z.top-baseY,.36f)),Quaternion.identity);
            Label("RoomName",z.title,g,z.from+Mathf.Min(3.4f,width*.5f),z.floor+3.8f,8.8f,.034f);
        }
        static void Workstation(Transform g,float x,float y,bool corner=false,float yaw=180)
        {
            const float s=1.35f;Place(corner?"SM_Prop_Desk_05":"SM_Prop_Desk_01",g,x,y,5.3f,s,yaw);
            Place("SM_Prop_Computer_Setup_01",g,x+.15f,y+.75f*s,5.15f,s,yaw);
            Place("SM_Prop_Chair_03",g,x+.72f,y,4.15f,1.22f,yaw-18);
            Place("SM_Prop_Paper_Pile_01",g,x-.68f,y+.75f*s,4.98f,1.0f,yaw);
        }
        static void Bookshelf(Transform g,float x,float y,float scale=1.45f)
        {
            Place("SM_Prop_Shelf_03",g,x,y,6.0f,scale,180);
            foreach(float h in new[]{.25f,.71f,1.17f,1.65f})Place("SM_Prop_Book_Group_02",g,x,y+h*scale,5.84f,scale*.84f,180);
        }
        static void Meeting(Transform g,float x,float y)
        {
            Place("SM_Prop_Table_Conference_02",g,x,y,5.7f,1.1f,180);
            Place("SM_Prop_Chair_02",g,x-1.3f,y,4.55f,1.1f,160);Place("SM_Prop_Chair_02",g,x+1.3f,y,4.55f,1.1f,200);
            Place("SM_Prop_Laptop_01",g,x+.50f,y+.75373f*1.1f,5.3f,1.1f,180);Place("SM_Prop_Phone_Conference_01",g,x-.7f,y+.75373f*1.1f,5.4f,1.1f,180);
        }
        static void Rooms()
        {
            var far=Group("00_InteriorBeyondWindows",root);
            // Rear surface is also a genuine source wall mesh, with distant haze.
            Fit("SM_Bld_Wall_Blank_01",far,"FarInterior",new Bounds(At(74,4,13.5f),new Vector3(168,30,.12f)),Quaternion.Euler(0,180,0),"Far");
            foreach(var z in Zones)
            {
                var g=Group(z.id,root);Architecture(g,z);
                switch(z.id)
                {
                    case "01_Reception":
                        Place("SM_Prop_Desk_06",g,4.8f,0,5.4f,1.30f,180);Place("SM_Prop_Computer_Monitor_01",g,5.5f,1.0f,5.4f,1.1f,0);
                        Place("SM_Prop_Couch_03",g,13.1f,0,5.3f,1.4f,180);Place("SM_Prop_CoffeeTable_01",g,13.1f,0,4.1f,1.2f,180);
                        Place("SM_Prop_Plant_14",g,1.6f,0,6.7f,1.0f,175);Place("SM_Prop_Plant_01",g,17.9f,0,5.5f,1.6f,190);
                        Place("SM_Prop_CorkBoard_01",g,11f,2.1f,9.28f,1.15f,180);Place("SM_Prop_WaterCooler_01",g,19.0f,0,6.3f,1.1f,180);
                        break;
                    case "02_Meeting":
                        Meeting(g,25.0f,0);Meeting(g,36.3f,0);
                        Place("SM_Prop_Whiteboard_01",g,25.0f,2.1f,9.25f,1.5f,180);Place("SM_Prop_Presentation_Chart_01",g,38.8f,0,6.4f,1.1f,180);
                        Place("SM_Prop_Plant_13",g,40.6f,0,6.5f,1.0f,180);Place("SM_Prop_Clock_01",g,33.7f,3.2f,9.20f,1.5f,180);
                        break;
                    case "03_Workstations":
                        Workstation(g,43.8f,0);Workstation(g,50.1f,-1.1f,true,185);Workstation(g,54.6f,0,false,175);
                        Place("SM_Prop_Photocopier_01",g,56.8f,0,6.0f,1.2f,180);Place("SM_Prop_CubicalWall_01",g,45.0f,0,7.7f,1.5f,180);
                        Place("SM_Prop_Plant_01",g,52.7f,0,6.2f,1.6f,190);break;
                    case "04_Records":
                        Bookshelf(g,60.0f,0);Bookshelf(g,63.6f,0);Place("SM_Prop_Cabinets_01",g,65.0f,1.0f,6.1f,1.4f,180);
                        Place("SM_Prop_Server_Cabinet_01_Full",g,68.1f,3.7f,6.1f,1.2f,180);Place("SM_Prop_CorkBoard_01",g,64.7f,4.7f,9.22f,1.0f,180);break;
                    case "05_Connection":
                        Place("SM_Prop_Plant_01",g,72.0f,2.8f,7.1f,1.0f,180);Place("SM_Prop_Fire_Extinguisher_01",g,74.6f,2.0f,9.15f,1.3f,180);
                        Label("NextOffice","主管办公室  →",g,73.2f,4.7f,9.0f,.027f);break;
                    case "06_Manager":
                        Bookshelf(g,79.8f,0,1.3f);Place("SM_Prop_Photocopier_02",g,83.6f,1.5f,6.0f,1.2f,180);
                        Place("SM_Prop_Desk_03",g,95.4f,.8f,5.7f,1.45f,0);Place("SM_Prop_Chair_08",g,96.1f,.8f,7.1f,1.3f,180);
                        Place("SM_Prop_Laptop_01",g,95.7f,.8f+.75f*1.45f,5.45f,1.15f,0);Place("SM_Prop_DeskLamp_06",g,94.4f,.8f+.75f*1.45f,5.4f,1.2f,0);
                        Place("SM_Prop_Plant_14",g,98.7f,.8f,6.4f,1.1f,180);
                        Fit("SM_Bld_FeatureWall_Wood_01",g,"ManagerAcousticWall",new Bounds(At(94.0f,3.35f,9.2f),new Vector3(5.4f,4.8f,.08f)),Quaternion.Euler(0,180,0),"Back");
                        Label("ManagerHint","E · 借个火",g,92.4f,4.15f,2.5f,.027f);break;
                    case "07_UpperRecords":
                        Workstation(g,101.0f,.8f);Place("SM_Prop_Cabinets_03",g,110.7f,4.9f,6.3f,1.6f,180);
                        Bookshelf(g,114.7f,2.5f,1.4f);Bookshelf(g,117.4f,2.5f,1.4f);Place("SM_Prop_Plant_03",g,110.7f,6.81f,6.25f,1.3f,180);
                        Label("ClimbHint","书本投影 · 上行",g,104.0f,6.9f,2.5f,.027f);break;
                    case "08_Atrium":
                        Place("SM_Prop_Couch_03",g,128.2f,.8f,5.3f,1.15f,180);Place("SM_Prop_Plant_14",g,131.0f,.8f,6.7f,1.1f,180);
                        Place("SM_Prop_Plant_13",g,136.3f,3.5f,6.3f,1.1f,180);Place("SM_Prop_Couch_01",g,142.6f,.5f,5.4f,1.0f,180);
                        Label("BridgeHint","书本投影 · 连起平台",g,125.0f,4.7f,2.5f,.027f);break;
                    case "09_Departure":
                        Place("SM_Prop_Desk_06",g,146.3f,.5f,5.4f,.72f,180);Place("SM_Prop_Computer_Monitor_01",g,146.65f,1.15f,5.35f,.65f,0);
                        Label("ExitHint","E · 完成交接",g,146.2f,2.35f,2.5f,.027f);break;
                }
            }
        }
        static MeshFilter MouseVisual(AdultDraggableBlock b){var t=b.transform.Find("Visual");if(!t)t=b.transform.Find("MovableBody");return t?t.GetComponent<MeshFilter>():null;}
        static void Mechanics()
        {
            var g=Group("10_MechanismWayfinding",root);
            foreach(var tm in route.GetComponentsInChildren<TextMesh>(true)){var r=tm.GetComponent<Renderer>();if(r){r.enabled=false;Record(r);}}
            foreach(string n in new[]{"LeftBoundary","RightBoundary"}){var t=route.Find(n);if(t){var r=t.GetComponent<Renderer>();if(r){r.enabled=false;Record(r);}}}
            var doorSource=ReadSource("SM_Bld_Door_02");int doorNumber=0;
            foreach(var door in route.GetComponentsInChildren<LockedDoor>(true).OrderBy(d=>d.transform.position.x))
            {
                var f=door.GetComponent<MeshFilter>();var b=door.solidCollider.bounds;
                Replace(f,new[]{new Piece{source=doorSource,matrix=FitWorld(doorSource,b,Quaternion.Euler(0,180,0),f.transform),role="Near"}},"Gate_"+door.name);
                var p=door.transform.parent.GetComponentsInChildren<WeightedPressurePlate>(true).Single();var pos=route.InverseTransformPoint(p.transform.position);
                Label("PressurePlate_"+doorNumber,"门 "+(char)('A'+doorNumber),g,pos.x,pos.y+.48f,2.5f,.022f);doorNumber++;
            }
            // Source glass door, including its frame, is merged into the exact
            // closedVisual Renderer. Breaking it removes every visual part.
            var glassSource=ReadSource("SM_Bld_Door_01");int glassNumber=0;
            foreach(var glass in route.GetComponentsInChildren<AdultBreakableGlass>(true))foreach(var r in glass.closedVisuals)
            {
                if(!r)continue;var f=r.GetComponent<MeshFilter>();Require(f,"Glass needs its original MeshFilter.");
                var b=r.bounds;Replace(f,new[]{new Piece{source=glassSource,matrix=FitWorld(glassSource,b,Quaternion.Euler(0,180,0),f.transform),role="Near"}},"Glass_"+glassNumber++);
            }
            var cabinet=ReadSource("SM_Prop_Cabinets_02");
            foreach(var block in route.GetComponentsInChildren<AdultDraggableBlock>(true))
            {
                var f=MouseVisual(block);var b=f.GetComponent<Renderer>().bounds;var pieces=new List<Piece>();
                for(int i=0;i<3;i++){var tile=new Bounds(new Vector3(b.min.x+(i+.5f)*b.size.x/3,b.center.y,b.center.z),new Vector3(b.size.x/3,b.size.y,b.size.z));pieces.Add(new Piece{source=cabinet,matrix=FitWorld(cabinet,tile,Quaternion.Euler(0,180,0),f.transform),role="Near"});}
                Replace(f,pieces,"MovableDrawerBank_"+block.name);
            }
            var arrival=route.Find("02_LowerRoute/AdultArrival/ArrivalDesk");Require(arrival,"Expected ArrivalDesk.");var af=arrival.GetComponent<MeshFilter>();var ab=arrival.GetComponent<Renderer>().bounds;
            Replace(af,new[]{new Piece{source=cabinet,matrix=FitWorld(cabinet,ab,Quaternion.Euler(0,180,0),af.transform),role="Near"}},"ArrivalDeskCabinet");
        }
        static void Boss()
        {
            var boss=route.GetComponentsInChildren<AdultBossInteraction>(true).Single();var body=boss.transform.Find("BossBody").GetComponent<MeshFilter>();var head=boss.transform.Find("BossHead").GetComponent<MeshFilter>();
            Require(paths.TryGetValue("SM_Chr_Boss_Male_01",out var path),"Synty boss source missing.");var temp=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));temp.hideFlags=HideFlags.HideAndDontSave;
            Mesh baked=null;
            try
            {
                temp.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);temp.transform.localScale=Vector3.one;
                // 18 inactive variants share this prefab. Only the named active
                // boss is allowed; never merge all SkinnedMeshRenderers.
                var skins=temp.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.name=="SM_Chr_Boss_Male_01"&&s.enabled&&ActiveUnder(s.transform,temp.transform)).ToArray();Require(skins.Length==1,"Expected one active boss skin, got "+skins.Length);
                foreach(string suffix in new[]{"L","R"})
                {
                    var shoulder=temp.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Shoulder_"+suffix);var elbow=temp.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Elbow_"+suffix);
                    var direction=elbow.position-shoulder.position;float side=Mathf.Sign(shoulder.position.x);var rest=new Vector3(.13f*side,-1,.035f).normalized;
                    Require(direction.sqrMagnitude>.001f,"Invalid source shoulder pose.");shoulder.rotation=Quaternion.FromToRotation(direction.normalized,rest)*shoulder.rotation;
                }
                var skin=skins[0];baked=new Mesh{indexFormat=IndexFormat.UInt32};skin.BakeMesh(baked);baked.RecalculateBounds();
                var normalized=new Mesh{indexFormat=IndexFormat.UInt32};var parts=new List<CombineInstance>();for(int i=0;i<baked.subMeshCount;i++)parts.Add(new CombineInstance{mesh=baked,subMeshIndex=i,transform=temp.transform.worldToLocalMatrix*skin.transform.localToWorldMatrix});
                normalized.CombineMeshes(parts.ToArray(),false,true);normalized.RecalculateBounds();var s=new Source{name="BossRestPose",mesh=OwnMesh(normalized,"BossRestPose"),materials=skin.sharedMaterials};
                var b=s.mesh.bounds;float scale=2.6f/b.size.y;var bottom=new Vector3(b.center.x,b.min.y,b.center.z);
                var matrix=body.transform.worldToLocalMatrix*Matrix4x4.TRS(boss.transform.position,Quaternion.Euler(0,180,0),Vector3.one*scale)*Matrix4x4.Translate(-bottom);
                Replace(body,new[]{new Piece{source=s,matrix=matrix,role="Near"}},"BossWholeBody");
                head.sharedMesh=OwnMesh(new Mesh(),"BossHeadEmpty");Record(head); // Renderer/reference survives, whole pose follows original body.
            }
            finally{if(baked)Object.DestroyImmediate(baked);Object.DestroyImmediate(temp);}
        }

        static Dictionary<int,string> Protect(Scene scene)
        {
            var result=new Dictionary<int,string>();
            foreach(var t in scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Transform>(true)).Where(t=>!Ours(t)))
            {
                var go=JObject.Parse(EditorJsonUtility.ToJson(t.gameObject));var gob=go.Count==1&&go.Properties().First().Value is JObject?(JObject)go.Properties().First().Value:go;
                if(t==oldRoot)gob.Remove("m_IsActive");result[t.gameObject.GetInstanceID()]=go.ToString(Formatting.None);
                foreach(var c in t.GetComponents<Component>())
                {
                    Require(c,"Missing component "+PathOf(t));var json=JObject.Parse(EditorJsonUtility.ToJson(c));var b=json.Count==1&&json.Properties().First().Value is JObject?(JObject)json.Properties().First().Value:json;
                    if(c==world)b.Remove("m_Children");if(c is Renderer r&&mutableRenderers.Contains(r)){b.Remove("m_Enabled");b.Remove("m_Materials");}
                    if(c is MeshFilter f&&mutableMeshes.Contains(f))b.Remove("m_Mesh");result[c.GetInstanceID()]=json.ToString(Formatting.None);
                }
            }
            return result;
        }
        static void AssertProtection(Dictionary<int,string> before,Scene scene)
        {
            var after=Protect(scene);var bad=before.Where(p=>!after.ContainsKey(p.Key)||after[p.Key]!=p.Value).Select(p=>p.Key).Take(12).ToArray();Require(before.Count==after.Count&&bad.Length==0,"Original scene data changed outside presentation allowlist: "+string.Join(",",bad));
        }
        static void AllowMesh(MeshFilter f){Require(f,"Expected original MeshFilter missing.");mutableMeshes.Add(f);mutableRenderers.Add(f.GetComponent<Renderer>());}
        static void GatherAllowlist()
        {
            mutableMeshes.Clear();mutableRenderers.Clear();foreach(var c in terrain)AllowMesh(c.GetComponent<MeshFilter>());
            foreach(var tm in route.GetComponentsInChildren<TextMesh>(true))mutableRenderers.Add(tm.GetComponent<Renderer>());
            foreach(string n in new[]{"LeftBoundary","RightBoundary"}){var t=route.Find(n);if(t)mutableRenderers.Add(t.GetComponent<Renderer>());}
            foreach(var d in route.GetComponentsInChildren<LockedDoor>(true))AllowMesh(d.GetComponent<MeshFilter>());
            foreach(var glass in route.GetComponentsInChildren<AdultBreakableGlass>(true))foreach(var r in glass.closedVisuals)if(r)AllowMesh(r.GetComponent<MeshFilter>());
            foreach(var block in route.GetComponentsInChildren<AdultDraggableBlock>(true))AllowMesh(MouseVisual(block));
            var boss=route.GetComponentsInChildren<AdultBossInteraction>(true).Single();foreach(string n in new[]{"BossBody","BossHead"})AllowMesh(boss.transform.Find(n).GetComponent<MeshFilter>());
            var arrival=route.Find("02_LowerRoute/AdultArrival/ArrivalDesk");Require(arrival,"ArrivalDesk missing.");AllowMesh(arrival.GetComponent<MeshFilter>());mutableRenderers.Remove(null);
        }
        static Scene RequireScene()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating,"Use settled Edit Mode.");var scene=SceneManager.GetActiveScene();Require(scene.path==ScenePath&&SceneManager.sceneCount==1,"Open formal Level03 alone.");return scene;
        }
        static void SaveOwned()
        {
            foreach(var asset in owned){if(!asset)continue;string p=AssetDatabase.GetAssetPath(asset);Require(p.StartsWith(Art+"/",StringComparison.Ordinal)||p.StartsWith(Prefabs+"/",StringComparison.Ordinal),"Refusing to save non-task asset "+p);AssetDatabase.SaveAssetIfDirty(asset);}
        }
        public static string Build()
        {
            var scene=RequireScene();Require(!scene.isDirty,"Save reviewed Level03 first.");world=scene.GetRootGameObjects().Single(o=>o.name=="_MirrorWorld").transform;route=world.Find("Level03_Adult");Require(route,"Adult route missing.");
            oldRoot=world.Find(OldRootName);Require(oldRoot,"Previous office art root must be preserved for rollback.");Require(!world.Find(RootName),"Synty office art already exists; edit it incrementally instead of rebuilding.");
            Require(Vector3.Distance(route.position,new Vector3(180,0,40))<.01f&&Quaternion.Angle(route.rotation,Quaternion.identity)<.01f&&Vector3.Distance(route.lossyScale,Vector3.one)<.001f,"Unexpected route basis.");
            session=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<GameSession>(true)).Single();terrain=route.GetComponentsInChildren<BoxCollider>(true).Where(IsTerrain).ToArray();
            Require(terrain.Length==32&&route.GetComponentsInChildren<LockedDoor>(true).Length==5&&route.GetComponentsInChildren<AdultBreakableGlass>(true).Length==7&&route.GetComponentsInChildren<AdultDraggableBlock>(true).Length==3,"Live mechanic inventory changed; review first.");
            Require(Mathf.Abs(session.sideCamera.orthographicSize-5.6f)<.01f&&session.sideCamera.farClipPlane>=35,"Unexpected camera lens/depth.");
            root=null;GatherAllowlist();var before=Protect(scene);bool wasActive=oldRoot.gameObject.activeSelf;
            var rr=mutableRenderers.Select(r=>new RenderState{r=r,enabled=r.enabled,materials=r.sharedMaterials,raw=JObject.Parse(EditorJsonUtility.ToJson(r)),refs=ReferenceFields(r)}).ToArray();
            var mr=mutableMeshes.Select(f=>new MeshState{f=f,mesh=f.sharedMesh,raw=JObject.Parse(EditorJsonUtility.ToJson(f)),refs=ReferenceFields(f)}).ToArray();
            var oldRootRaw=JObject.Parse(EditorJsonUtility.ToJson(oldRoot.gameObject));
            Folder(Art+"/Materials");Folder(Art+"/Meshes");Folder(Prefabs+"/Kit");Folder(Prefabs+"/Sections");paths.Clear();sources.Clear();kit.Clear();materials.Clear();owned.Clear();placements.Clear();
            foreach(var item in JArray.Parse(File.ReadAllText(Output+"/OfficeAssetCatalog.json"))){string n=(string)item["name"];if(!paths.ContainsKey(n))paths.Add(n,(string)item["path"]);}
            root=Group(RootName,world);
            try
            {
                oldRoot.gameObject.SetActive(false);Record(oldRoot.gameObject);Terrain();Rooms();Mechanics();Boss();AssertProtection(before,scene);ValidateArt(root);
                foreach(Transform child in root){var saved=PrefabUtility.SaveAsPrefabAssetAndConnect(child.gameObject,Prefabs+"/Sections/PF_SyntyOffice_"+child.name+".prefab",InteractionMode.AutomatedAction);Require(saved,"Could not save section.");owned.Add(saved);}
                AssertProtection(before,scene);SaveOwned();EditorSceneManager.MarkSceneDirty(scene);Directory.CreateDirectory(Output+"/Build");
                var changes=new List<object>();
                foreach(var s in rr)changes.Add(new{recordKey=ComponentKey(s.r),allowedFields=new[]{"m_Materials","m_Enabled"},rawBefore=s.raw,rawAfter=JObject.Parse(EditorJsonUtility.ToJson(s.r)),refsBefore=s.refs,refsAfter=ReferenceFields(s.r)});
                foreach(var s in mr)changes.Add(new{recordKey=ComponentKey(s.f),allowedFields=new[]{"m_Mesh"},rawBefore=s.raw,rawAfter=JObject.Parse(EditorJsonUtility.ToJson(s.f)),refsBefore=s.refs,refsAfter=ReferenceFields(s.f)});
                changes.Add(new{recordKey=PathOf(oldRoot)+"::GameObject",allowedFields=new[]{"m_IsActive"},rawBefore=oldRootRaw,rawAfter=JObject.Parse(EditorJsonUtility.ToJson(oldRoot.gameObject))});
                string json=JsonConvert.SerializeObject(new{scene=ScenePath,sceneSaved=false,root=PathOf(root),previousRootRetained=PathOf(oldRoot),previousRootActive=oldRoot.gameObject.activeSelf,sourcePrefabs=sources.Keys.OrderBy(s=>s).ToArray(),renderers=root.GetComponentsInChildren<Renderer>(true).Length,addedColliders=0,addedLights=0,addedScripts=0,protectedRecords=before.Count,placements,presentationChanges=changes,childAppend=new{recordKey=ComponentKey(world),field="m_Children",appendedPath=PathOf(root)},rendererAllowlist=mutableRenderers.Select(r=>PathOf(r.transform)).OrderBy(s=>s).ToArray(),meshAllowlist=mutableMeshes.Select(f=>PathOf(f.transform)).OrderBy(s=>s).ToArray()},Formatting.Indented);
                File.WriteAllText(Output+"/Build/SyntyOfficeInstallAudit.json",json);
                return "Synty office installed; scene intentionally unsaved. Source prefabs: "+sources.Count+", new renderers: "+root.GetComponentsInChildren<Renderer>(true).Length+", protected records: "+before.Count+". Receipt: "+Output+"/Build/SyntyOfficeInstallAudit.json";
            }
            catch
            {
                foreach(var s in mr)if(s.f){s.f.sharedMesh=s.mesh;Record(s.f);}foreach(var s in rr)if(s.r){s.r.enabled=s.enabled;s.r.sharedMaterials=s.materials;Record(s.r);}
                if(oldRoot){oldRoot.gameObject.SetActive(wasActive);Record(oldRoot.gameObject);}if(root)Object.DestroyImmediate(root.gameObject);throw;
            }
        }
        static void ValidateArt(Transform t)
        {
            Require(t.GetComponentsInChildren<Collider>(true).Length==0&&t.GetComponentsInChildren<Rigidbody>(true).Length==0,"New art introduced physics.");
            Require(t.GetComponentsInChildren<MonoBehaviour>(true).Length==0&&t.GetComponentsInChildren<Light>(true).Length==0&&t.GetComponentsInChildren<Animator>(true).Length==0&&t.GetComponentsInChildren<ParticleSystem>(true).Length==0,"Only static art and TextMesh allowed.");
            foreach(var r in t.GetComponentsInChildren<Renderer>(true)){Require(r.shadowCastingMode==ShadowCastingMode.Off&&!r.receiveShadows,"2D shadow enabled.");Require(r.sharedMaterials.All(m=>m),"Missing material "+PathOf(r.transform));Require(r.bounds.min.z>=42.0f&&r.bounds.max.z<54.5f,"Background outside reserved camera depth: "+PathOf(r.transform));}
        }
        public static string Validate(){RequireScene();var w=GameObject.Find("_MirrorWorld");Require(w,"MirrorWorld missing.");var t=w.transform.Find(RootName);Require(t,"Synty office missing.");ValidateArt(t);return "Synty background has no physics, scripts, lights or shadows; depth fits original camera.";}
        public static string SaveReviewed(){Validate();Require(EditorSceneManager.SaveScene(RequireScene()),"Could not save Level03.");return "Reviewed Level03 Synty art saved.";}
        public static string Capture(string name,float x,float y,float size=5.6f,int width=1920,int height=1080)
        {
            RequireScene();var owner=Object.FindFirstObjectByType<GameSession>();Require(owner,"GameSession missing.");var w=GameObject.Find("_MirrorWorld");var installed=w?w.transform.Find(RootName):null;Require(installed,"Synty office required.");
            var labels=installed.GetComponentsInChildren<TextMesh>(true);var fonts=labels.Select(t=>t.font).ToArray();var mats=labels.Select(t=>t.GetComponent<Renderer>().sharedMaterial).ToArray();
            Font font=null;GameObject camObject=null;RenderTexture rt=null;Texture2D image=null;var previous=RenderTexture.active;
            try
            {
                string fn=new[]{"Microsoft YaHei","Microsoft YaHei UI","SimHei","Noto Sans CJK SC","Noto Sans SC"}.FirstOrDefault(n=>Font.GetOSInstalledFontNames().Contains(n));Require(fn!=null,"CJK font unavailable.");font=Font.CreateDynamicFontFromOSFont(fn,64);
                foreach(var t in labels){t.font=font;t.GetComponent<Renderer>().sharedMaterial=font.material;font.RequestCharactersInTexture(t.text,t.fontSize);}
                camObject=new GameObject("__SyntyOfficeCapture"){hideFlags=HideFlags.HideAndDontSave};var cam=camObject.AddComponent<Camera>();cam.CopyFrom(owner.sideCamera);cam.enabled=false;cam.transform.SetPositionAndRotation(new Vector3(x,y,20),Quaternion.identity);cam.orthographic=true;cam.orthographicSize=size;cam.aspect=(float)width/height;
                var data=cam.GetUniversalAdditionalCameraData();data.SetRenderer(1);data.renderShadows=false;data.renderPostProcessing=false;data.antialiasing=AntialiasingMode.None;rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);rt.Create();RenderPipeline.SubmitRenderRequest(cam,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                RenderTexture.active=rt;image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();Directory.CreateDirectory(Output+"/Screenshots");string path=Output+"/Screenshots/"+name+".png";File.WriteAllBytes(path,image.EncodeToPNG());return Path.GetFullPath(path);
            }
            finally{for(int i=0;i<labels.Length;i++)if(labels[i]){labels[i].font=fonts[i];labels[i].GetComponent<Renderer>().sharedMaterial=mats[i];}RenderTexture.active=previous;if(image)Object.DestroyImmediate(image);if(rt){rt.Release();Object.DestroyImmediate(rt);}if(camObject)Object.DestroyImmediate(camObject);if(font)Object.DestroyImmediate(font);}
        }
        public static string CaptureAll()
        {
            Capture("01_Reception",190,3.2f);Capture("02_Meeting",211,3.2f);Capture("03_Workstations",230,3.2f);Capture("04_Records",244,4.3f);Capture("05_Connection",253,4.3f);Capture("06_Manager",273.3f,3.7f);Capture("07_UpperRecords",291,6.1f);Capture("08_Atrium",312,4.0f);Capture("09_Departure",324,3.3f);return Capture("00_FullRoute",254,3.4f,9,8192,960);
        }
    }
}
