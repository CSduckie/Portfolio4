using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // Art-only revision. The source school mesh is authored and exported in Blender.
    public static class ChildTownSchoolPass
    {
        const string Art = "Assets/_MirrorOfLife/Art/ChildTownSchool";
        const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
        [Serializable] class Palette { public Entry[] colors; }
        [Serializable] class Entry { public string name; public float[] rgba; }
        static object Call(string name, params object[] args)
        {
            try { return typeof(ChildTownLevelIntegration).GetMethod(name, Flags).Invoke(null, args); }
            catch (TargetInvocationException e) { throw e.InnerException ?? e; }
        }
        static Bounds BoundsOf(GameObject go)
        {
            var rs=go.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;
            foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);return b;
        }
        static void AlignHouseBase(Transform house)
        {
            // Both native houses share this measured grey-skirt upper edge.
            // Renderer.minY also includes drainpipes and differs between models.
            const float localSkirtTop=.9427853f, ground=.05f, roof=3.9f;
            var mf=house.GetComponent<MeshFilter>();
            float anchor=mf.transform.TransformPoint(new Vector3(0,localSkirtTop,0)).y;
            float factor=(roof-ground)/(BoundsOf(house.gameObject).max.y-anchor);
            var scale=house.localScale;scale.y*=factor;house.localScale=scale;
            anchor=mf.transform.TransformPoint(new Vector3(0,localSkirtTop,0)).y;
            house.position+=Vector3.up*(ground-anchor);
            EditorUtility.SetDirty(house);
        }
        public static void Build(Transform town, Transform level, Transform root)
        {
            typeof(ChildTownLevelIntegration).GetField("root",Flags).SetValue(null,root);
            typeof(ChildTownLevelIntegration).GetField("level",Flags).SetValue(null,level);
            AlignHouseBase(town.Find("Start_House"));
            AlignHouseBase(root.Find("Left_New_House"));

            var palette=JsonUtility.FromJson<Palette>(File.ReadAllText(Art+"/SchoolPalette.json"));
            var materials=palette.colors.ToDictionary(e=>e.name,e=>{
                string path=Art+"/Materials/"+e.name+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!mat){mat=new Material(Shader.Find("MirrorOfLife/ChildTownPalette"));AssetDatabase.CreateAsset(mat,path);}
                mat.shader=Shader.Find("MirrorOfLife/ChildTownPalette");
                mat.SetTexture("_BaseMap",null);mat.SetColor("_BaseColor",new Color(e.rgba[0],e.rgba[1],e.rgba[2],e.rgba[3]));
                mat.SetFloat("_Haze",.035f);EditorUtility.SetDirty(mat);return mat;
            });
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/LittleOakSchool.fbx");
            if(!model)throw new InvalidOperationException("Export LittleOakSchool.fbx from Blender first.");
            var school=(GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(school,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            school.name="LittleOakSchool_Blender";school.transform.SetParent(root,false);
            school.transform.rotation=Quaternion.Euler(0,180,0);
            foreach(var t in school.GetComponentsInChildren<Transform>())t.gameObject.layer=level.gameObject.layer;
            foreach(var r in school.GetComponentsInChildren<Renderer>()){
                r.sharedMaterials=r.sharedMaterials.Select(m=>materials[m.name]).ToArray();
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
            foreach(var c in school.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
            var sb=BoundsOf(school);school.transform.position+=new Vector3(280-sb.center.x,3.02f-sb.min.y,44.8f-sb.min.z);
            school.transform.Find("School_Lettering_Mesh").localPosition+=Vector3.down*.035f;
            // Keep original direct children and their indices for the established rebuild layout.
            foreach(var child in town.Cast<Transform>().Where(t=>t.name=="School"||t.name=="Signboard_LITTLE OAK SCHOOL"||t.name=="Lettering_LITTLE OAK SCHOOL"))child.gameObject.SetActive(false);
            foreach(var child in root.Cast<Transform>().Where(t=>t.name.StartsWith("School_Flag_")))child.gameObject.SetActive(false);
            // Open the decorative school entrance while retaining the gameplay route and NPC.
            foreach(var fence in town.Cast<Transform>().Where(t=>t.name=="Fence_White_Straight_01"&&t.position.x>278&&t.position.x<281)){
                var position=fence.position;position.x=277.35f;fence.position=position;
            }
            var schoolHedge=root.Find("Garden_Hedge_281");
            if(schoolHedge)schoolHedge.position+=Vector3.right*.6f;

            var shop=(GameObject)Call("Native","Buildings/SM_Bld_Shop_02","Town_Market_Shop02",.06f);
            shop.transform.rotation=Quaternion.Euler(0,180,0);
            var b=BoundsOf(shop);shop.transform.localScale=new Vector3(6.2f/b.size.x,2.85f/b.size.y,3.8f/b.size.z);
            b=BoundsOf(shop);shop.transform.position+=new Vector3(233.1f-b.center.x,.025f-b.min.y,44.9f-b.min.z);
            Call("Sign","TOWN MARKET",233.1f,2.49f,44.82f,5.55f,.44f,.068f);
            Call("Fit","Assets/Synty/PolygonGeneric/Prefabs/Base/SM_Bld_Base_Wall_01.prefab","Market_Foundation",new Bounds(new Vector3(233.1f,-.25f,46.8f),new Vector3(6.2f,.55f,3.8f)),Quaternion.identity);
            // This decorative tree occupied the new storefront; keep its source object recoverable.
            foreach(var tree in town.Cast<Transform>().Where(t=>t.name=="Tree_01"&&t.position.x>231.5f&&t.position.x<233.5f))tree.gameObject.SetActive(false);
        }
    }
}
