using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Editor
{
    // A separate visual study using the project's existing PolygonTown prefabs.
    public static class Town2DStudyBuilder
    {
        public const string ScenePath = "Assets/_MirrorOfLife/Scenes/ArtStudies/Town2DStudy.unity";
        public const string Output = "Documentation/Verification/Town2DStudy_20261022";
        const string Kit = "Assets/Synty/PolygonTown/Prefabs/";
        static Transform root;
        static Camera camera;

        static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit mode required");
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            bool ownAtlas = string.IsNullOrEmpty(active.path) && active.GetRootGameObjects().Length == 3 && GameObject.Find("Town_2D_Study");
            if (active.isDirty && active.path != ScenePath && !ownAtlas) throw new InvalidOperationException("Save current work before creating the study");
            if (active.isDirty && active.path == ScenePath) EditorSceneManager.SaveScene(active);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            root = new GameObject("Town_2D_Study").transform;
            camera = new GameObject("Town_Side_Camera").AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.tag = "MainCamera";
            camera.orthographic = true; camera.nearClipPlane = .1f; camera.farClipPlane = 200;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.72f, .84f, .87f);
            var cd = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cd.SetRenderer(0); cd.renderShadows = true; cd.renderPostProcessing = false;
            cd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var light = new GameObject("Warm_Afternoon_Sun").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.65f;
            light.color = new Color(1f, .94f, .82f);
            light.transform.rotation = Quaternion.Euler(42, -35, 0);
            light.shadows = LightShadows.Soft; light.shadowStrength = .65f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.64f, .74f, .83f);
            RenderSettings.ambientEquatorColor = new Color(.52f, .58f, .61f);
            RenderSettings.ambientGroundColor = new Color(.32f, .34f, .32f);
            RenderSettings.sun = light;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = camera.backgroundColor;
            RenderSettings.fogStartDistance = 45; RenderSettings.fogEndDistance = 95;
            Directory.CreateDirectory(Output);
        }

        public static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var bounds = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        // Placement is based on visible bounds: x center, y bottom, z front.
        static GameObject Place(string relative, string name, float x, float y, float front, float scale = 1, float angle = 180)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + relative + ".prefab");
            if (!prefab) throw new InvalidOperationException("Missing kit prefab: " + relative);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name; go.transform.SetParent(root);
            go.transform.localScale = Vector3.one * scale;
            go.transform.rotation = Quaternion.Euler(0, angle, 0);
            var b = BoundsOf(go);
            go.transform.position += new Vector3(x - b.center.x, y - b.min.y, front - b.min.z);
            return go;
        }

        static void Palette(GameObject go, string variant)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Synty/PolygonTown/Materials/Alts/PolygonTown_"+variant+".mat");
            if (!mat) throw new InvalidOperationException("Missing palette "+variant);
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var materials = r.sharedMaterials;
                for(int i=0;i<materials.Length;i++) if(materials[i] && materials[i].name.StartsWith("PolygonTown_01_A")) materials[i]=mat;
                r.sharedMaterials=materials;
            }
        }

        static void Label(string text, float x, float y, float z, float size, Color color)
        {
            var go=new GameObject("Sign_"+text); go.transform.SetParent(root);
            go.transform.position=new Vector3(x,y,z);
            var tm=go.AddComponent<TextMesh>(); tm.text=text; tm.anchor=TextAnchor.MiddleCenter;
            tm.alignment=TextAlignment.Center; tm.fontSize=90; tm.characterSize=size; tm.color=color.linear;
            tm.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial=tm.font.material;
        }

        static GameObject P(string name, float x, float y, float z, float scale=1, float angle=180)
            => Place("Props/SM_Prop_"+name,name,x,y,z,scale,angle);
        static GameObject E(string name, float x, float y, float z, float scale=1, float angle=180)
            => Place("Environment/SM_Env_"+name,name,x,y,z,scale,angle);

        static void ShopSign(string name,float x,float y,float width,float front,float height)
        {
            const string path="Assets/_MirrorOfLife/Art/Town2DStudy/M_ShopSign_Teal.mat";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.SetColor("_BaseColor",new Color(.19f,.32f,.31f));mat.SetFloat("_Smoothness",0);AssetDatabase.CreateAsset(mat,path);}
            var panel=GameObject.CreatePrimitive(PrimitiveType.Cube);panel.name="Shop_Signboard_"+name;panel.transform.SetParent(root);
            panel.transform.position=new Vector3(x,y,front);panel.transform.localScale=new Vector3(width,height,.06f);
            panel.GetComponent<Renderer>().sharedMaterial=mat;
            Label(name,x,y,front-.04f,.048f,new Color(.98f,.94f,.84f));
        }

        [MenuItem("Mirror of Life/Art Studies/Build Town 2D Study")]
        public static void BuildFromMenu() => Build();

        public static string Build()
        {
            Begin();
            var lawn=E("Grass_01",0,-.3f,-65);
            lawn.name="Continuous_Foreground_Lawn";lawn.transform.localScale=new Vector3(22,1,19);
            var lawnBounds=BoundsOf(lawn);lawn.transform.position+=new Vector3(-lawnBounds.center.x,0,-65-lawnBounds.min.z);
            var skirt=E("Grass_01",0,0,0);skirt.name="Foreground_2D_Grass_Backdrop";
            skirt.transform.rotation=Quaternion.Euler(-90,0,0);skirt.transform.localScale=new Vector3(22,1,3);
            var skirtBounds=BoundsOf(skirt);skirt.transform.position+=new Vector3(-skirtBounds.center.x,-.2f-skirtBounds.max.y,-8.2f-skirtBounds.min.z);
            var hills=Place("Generic/SM_Generic_Mountains_Soft_01","Soft_Background_Hills",0,-5,32);
            hills.transform.localScale=new Vector3(3.2f,1.6f,.5f);
            var hb=BoundsOf(hills);hills.transform.position+=new Vector3(-hb.center.x,-5-hb.min.y,32-hb.min.z);
            // Street lies along X; background facades begin behind the walkable strip.
            for(int i=0;i<20;i++)
            {
                float x=-47.5f+i*5;
                E(i==15?"Road_Crossing_01":"Road_01",x,-.18f,-8,1,90);
                E("Sidewalk_Straight_01",x,-.165f,-3,1,0);
                E("Grass_01",x,-.04f,2);
                E("Grass_01",x,-.06f,7);
                E("Grass_01",x,-.08f,12);
                E("Grass_01",x,-.1f,17);
            }
            var home=Place("Buildings/Presets/SM_Bld_House_Preset_01","01_Warm_Cottage",-31,-.55f,4.8f,1,90);
            Palette(home,"04_A");
            home=Place("Buildings/Presets/SM_Bld_House_Preset_09","02_Teal_Family_Home",-18,-.55f,4.2f,.85f,270);
            Palette(home,"02_A");
            home=Place("Buildings/Presets/SM_Bld_House_Preset_01","03_Cream_Cottage",-6.6f,-.55f,4.8f,.88f,90);
            var cafe=Place("Buildings/SM_Bld_Shop_01","04_Corner_Cafe",5.1f,.02f,3,.92f,180);
            var shop=Place("Buildings/SM_Bld_Shop_02","05_General_Store",17.8f,.02f,3,.83f,180);
            Palette(shop,"02_A");
            Place("Buildings/SM_Bld_Church_01","Distant_Town_Landmark",33,-.1f,18,.48f,180);
            home=Place("Buildings/Presets/SM_Bld_House_Preset_10","Distant_Rooftops_West",-35,0,20,.85f,180);
            Palette(home,"02_A");
            Place("Buildings/Presets/SM_Bld_House_Preset_09","Distant_Rooftops_Center",1,0,21,.78f,90);

            // Small front gardens; fences do not cross the foreground walking lane.
            foreach(float x in new[]{-35f,-32.5f,-27.5f,-25f,-21.2f,-18.7f,-13.7f,-11.2f,-9.5f,-4.5f,-2f})
                E("Fence_White_Straight_01",x,0,2.4f,.78f);
            E("Fence_White_Gate_01",-30,.0f,2.4f,.78f);
            E("Fence_White_Gate_01",-16.2f,.0f,2.4f,.78f);
            E("Fence_White_Gate_01",-6.8f,.0f,2.4f,.78f);
            foreach(float x in new[]{-36f,-25.2f,-21.8f,-11.8f,-10.3f,-2.5f})
            {
                E("Bush_01",x,.02f,3.1f,.8f);
                E("FlowerPatch_01",x+.5f,.02f,2.8f,.75f);
            }
            P("LetterBox_01",-28.6f,0,2.1f);
            P("LetterBox_02",-14.8f,0,2.1f);
            P("LetterBox_03",-5.3f,0,2.1f);
            P("Playground_Swing_01",-39.5f,0,5.5f,.85f,0);
            E("Tree_Large_01",-42.5f,-.3f,10,.8f);
            E("Tree_Tall_01",-23.9f,0,8,1.35f,70);
            E("Tree_01",-11,0,9,1.35f,50);
            E("Tree_Tall_02",-.5f,0,9,1.2f,30);
            E("Tree_Tall_02",28.8f,-.05f,7,1.3f,40);
            E("Tree_Large_01",40.3f,-.55f,9,.8f,160);
            E("Tree_DirtPile_01",40.38f,-.05f,13.7f,2.3f);

            // Cafe terrace, book stall, and a small fountain square.
            P("PotPlant_01",1.2f,0,2.7f,1.1f);
            P("PotPlant_02",9,0,2.7f,1.1f);
            P("Outdoor_Table_01",2.5f,0,.9f,.9f);
            P("Outdoor_Table_01",7.8f,0,1.0f,.9f);
            P("Chair_03",1.3f,0,.95f,.9f,90);
            P("Chair_03",3.7f,0,1.1f,.9f,270);
            P("Chair_03",6.6f,0,.95f,.9f,90);
            P("Chair_03",9,0,1.1f,.9f,270);
            P("Book_Group_01",2.5f,.76f,1.2f,.9f);
            P("PotPlant_03",12,0,2.4f,1.1f);
            P("PotPlant_04",23.7f,0,2.4f,1.1f);
            P("VendingMachine_01",23,.0f,3,1,180);
            P("BikeStand_01",11,0,1.6f,.9f,90);
            for(int i=0;i<3;i++) E("Concrete_Base_01",28+i*5,.03f,2);
            for(int i=0;i<3;i++) {var path=E("Concrete_Base_01",33,.03f,7+i*4);path.transform.localScale=new Vector3(.4f,1,.8f);var pb=BoundsOf(path);path.transform.position+=new Vector3(33-pb.center.x,0,7+i*4-pb.min.z);}
            E("Hedge_03",28.1f,-.02f,6,.75f);
            E("Hedge_03",37.7f,-.02f,6,.75f);
            P("Fountain_Base_01",32.2f,.105f,3.5f,1.0f);
            P("Fountain_01",32.2f,.155f,3.5f,1.0f);
            P("ParkBench_01",27.1f,0,1.8f,1,180);
            P("ParkBench_01",37.5f,0,1.8f,1,180);
            P("RubbishBin_01",39.4f,0,1.8f,.9f);
            E("Gardenbox_Double_01",29,0,1.9f,.65f);
            E("Gardenbox_Double_01",35.4f,0,1.9f,.65f);
            E("FlowerPatch_02",29,.48f,2.15f,.9f);
            E("FlowerPatch_03",35.4f,.48f,2.15f,.9f);
            P("Sign_BusStop_01",25,0,.3f,1,180);
            foreach(float x in new[]{-37f,-23f,-10f,0f,11f,25f,40f}) P("Streetlamp_01",x,0,.3f,.82f,90);
            foreach(float x in new[]{-46f,-28f,-8f,14f,38f,46f})
                E("Tree_Pine_01",x,0,24,1.2f,70);
            Place("Generic/SM_Generic_Cloud_01","Cloud_West",-27,3.5f,35,1.1f,0);
            Place("Generic/SM_Generic_Cloud_03","Cloud_Center",-3,4.5f,38,.9f,0);
            Place("Generic/SM_Generic_Cloud_02","Cloud_East",22,3.8f,35,1.1f,0);

            ShopSign("CORNER CAFE",5.1f,4.43f,8.6f,3.78f,.48f);
            ShopSign("GENERAL STORE",17.8f,2.94f,11.8f,3.37f,.35f);
            foreach(var c in root.GetComponentsInChildren<Collider>(true)) c.enabled=false;
            var walk=new GameObject("Continuous_2D_Walking_Strip");walk.transform.SetParent(root);
            walk.transform.position=new Vector3(0,-.15f,-.65f);
            walk.AddComponent<BoxCollider>().size=new Vector3(100,.3f,2.4f);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            AssetDatabase.Refresh();
            Capture("Town_Overview",0,4.6f,9.4f,4800,1000);
            Capture("Town_01_Homes",-24,3.35f,6.8f);
            Capture("Town_02_Shops",10.4f,3.4f,6.6f);
            Capture("Town_03_Square",32,4.3f,7.8f);
            Capture("Town_04_Pure_Side",11.4f,4.4f,7.6f,1920,1080,0);
            Capture("Town_Hero",11.4f,3.8f,7.5f,2560,1440);
            camera.aspect=16f/9;
            foreach(var component in root.GetComponentsInChildren<Component>(true))
                if(component && PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            AssetDatabase.SaveAssets();
            if(SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.LookAt(new Vector3(0,4,2),Quaternion.Euler(10,0,0),42,true,true);
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),ScenePath);
            return "Saved "+ScenePath+"; "+root.GetComponentsInChildren<Renderer>().Length+" renderers";
        }

        public static string Atlas()
        {
            Begin();
            var names = new[]{"Buildings/Presets/SM_Bld_House_Preset_01", "Buildings/Presets/SM_Bld_House_Preset_05", "Buildings/Presets/SM_Bld_House_Preset_09", "Buildings/Presets/SM_Bld_House_Preset_10", "Buildings/SM_Bld_Shop_01", "Buildings/SM_Bld_Shop_02", "Buildings/SM_Bld_Shop_03", "Buildings/SM_Bld_Church_01"};
            foreach (var name in names)
            {
                var go = Place(name, "AtlasSubject", 0, 0, 0);
                var b = BoundsOf(go);
                float size = Mathf.Max(b.size.y * .66f, b.size.x * .49f);
                Capture(Path.GetFileName(name), b.center.x, b.center.y, size, 800, 600, 8);
                Object.DestroyImmediate(go);
            }
            return Output;
        }

        public static string Capture(string name, float x, float y, float size, int width=1920, int height=1080, float tilt=10)
        {
            if (!camera) camera = GameObject.Find("Town_Side_Camera").GetComponent<Camera>();
            var rot = Quaternion.Euler(tilt, 0, 0);
            camera.transform.SetPositionAndRotation(new Vector3(x, y, 2) - rot * Vector3.forward * 35, rot);
            camera.orthographicSize = size; camera.aspect = (float)width / height;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                rt.Create(); camera.targetTexture = rt;
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest{ destination=rt });
                var read = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32); read.WaitForCompletion();
                if (read.hasError) throw new InvalidOperationException("Capture failed");
                image.LoadRawTextureData(read.GetData<byte>()); image.Apply();
                string path = Path.GetFullPath(Path.Combine(Output, name + ".png"));
                File.WriteAllBytes(path, image.EncodeToPNG()); return path;
            }
            finally {camera.targetTexture=null; Object.DestroyImmediate(image); rt.Release(); Object.DestroyImmediate(rt);}
        }
    }
}
