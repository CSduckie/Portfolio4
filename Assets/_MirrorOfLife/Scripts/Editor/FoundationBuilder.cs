using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MirrorOfLife.Editor
{
    public static class FoundationBuilder
    {
        public const string Root = "Assets/_MirrorOfLife";
        public const string ScenePath = Root + "/Scenes/Prototype/TestScene.unity";
        private static Material floor, wall, dark, ivory, cyan, amber, rose;
        private static GameObject blockPrefab, interactPrefab;
        private static GameSession session;
        private static readonly List<WorldLink> allLinks = new List<WorldLink>();

        [MenuItem("Mirror of Life/Build TestScene (only when missing)")]
        public static void Build()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop play mode before building.");
            if (SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Save the current scene before building.");
            if (File.Exists(ScenePath)) throw new InvalidOperationException("The acceptance scene already exists. Open it instead of overwriting edits.");
            EnsureFolders();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            allLinks.Clear();
            floor = Mat("Floor", new Color(0.14f,0.20f,0.25f));
            wall = Mat("Wall", new Color(0.32f,0.40f,0.45f));
            dark = Mat("Charcoal", new Color(0.035f,0.075f,0.10f));
            ivory = Mat("Ivory", new Color(0.77f,0.82f,0.80f));
            cyan = Mat("Cyan", new Color(0.16f,0.77f,0.76f));
            amber = Mat("Amber", new Color(0.96f,0.58f,0.18f));
            rose = Mat("Rose", new Color(0.78f,0.36f,0.44f));
            BuildTemplates();
            var systemsTemplate = new GameObject("PF_GameSystems");
            systemsTemplate.AddComponent<GameSession>();
            systemsTemplate.AddComponent<GameInput>();
            systemsTemplate.AddComponent<CheckpointService>();
            var systemsAsset = PrefabUtility.SaveAsPrefabAsset(systemsTemplate, Root + "/Prefabs/Systems/PF_GameSystems.prefab");
            UnityEngine.Object.DestroyImmediate(systemsTemplate);
            var systems = (GameObject)PrefabUtility.InstantiatePrefab(systemsAsset);
            systems.name = "_Systems";
            session = systems.GetComponent<GameSession>();
            session.input = systems.GetComponent<GameInput>();
            session.checkpoints = systems.GetComponent<CheckpointService>();
            session.checkpoints.session = session;
            session.tuning = CreateTuning();
            session.input.source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");

            var roomRoot = new GameObject("_Room3D").transform;
            var sideRoot = new GameObject("_MirrorWorld").transform;
            var presentationRoot = new GameObject("_Presentation").transform;
            var lightRoot = new GameObject("_Lighting").transform;
            var lightObject = new GameObject("Key_Directional");
            lightObject.transform.SetParent(lightRoot);
            lightObject.transform.rotation = Quaternion.Euler(48,-32,0);
            var light = lightObject.AddComponent<Light>(); light.type=LightType.Directional; light.intensity=1.6f; light.shadows=LightShadows.Soft;
            RenderSettings.ambientLight = new Color(0.55f,0.61f,0.65f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.fog = false;

            session.side = CreateSideActor(sideRoot);
            session.room = CreateRoomActor(roomRoot);
            session.roomCamera = session.room.view.GetComponent<Camera>();
            session.sideCamera = MakeCamera("Camera_Side", presentationRoot, new Vector3(7,3.2f,20), true);
            session.sideCamera.gameObject.AddComponent<AudioListener>().enabled = false;
            session.sideCamera.enabled = false;
            session.mirrorCamera = MakeCamera("Camera_MirrorFeed", presentationRoot, new Vector3(7,3.2f,20), true);
            var rt = new RenderTexture(1920,1080,24); rt.name="RT_Mirror"; rt.antiAliasing=1;
            AssetDatabase.CreateAsset(rt,Root + "/Art/RenderTextures/RT_Mirror.renderTexture");
            session.mirrorCamera.targetTexture=rt;

            var interactor = session.room.gameObject.AddComponent<RoomInteractor>();
            interactor.session=session; interactor.view=session.roomCamera;
            var preview=Cube("PlacementPreview",roomRoot,Vector3.zero,new Vector3(0.55f,0.55f,0.55f),cyan);
            UnityEngine.Object.DestroyImmediate(preview.GetComponent<Collider>());
            preview.layer=2; interactor.preview=preview.transform; interactor.previewRenderer=preview.GetComponent<Renderer>();
            preview.SetActive(false);
            session.checkpoints.interactor=interactor;

            var presentation=presentationRoot.gameObject.AddComponent<LabPresentation>();
            presentation.session=session; presentation.sideCamera=session.sideCamera.transform; presentation.mirrorCamera=session.mirrorCamera.transform;
            session.presentation=presentation;
            var bridges=new WorldLink[4]; var rotations=new WorldLink[4]; var openings=new WorldLink[4];
            var spawns=new Transform[4];
            for(int i=0;i<4;i++) BuildLane(i,sideRoot,bridges,rotations,openings,spawns);
            session.checkpoints.stageSpawns=spawns;
            session.checkpoints.links=allLinks.ToArray();
            BuildRoom(roomRoot,rt,bridges,rotations,openings,presentation);
            var indicator=Cube("PausedClockIndicator",sideRoot,new Vector3(6,3,40),Vector3.one*0.4f,rose);
            var clock=indicator.AddComponent<SideClock>(); clock.session=session; clock.indicator=indicator.transform;
            BuildHud(presentationRoot,interactor,clock);
            var diagnostics=systems.AddComponent<LabDiagnostics>(); diagnostics.session=session;

            TestSceneUpgrade.Apply();
            CameraRigUpgradeBuilder.Upgrade(session,false);

            // Record instance overrides so scene references survive saving and are inspectable.
            foreach (var component in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            EditorSceneManager.SaveScene(scene,ScenePath);
            var old = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            old.RemoveAll(s=>s.path==ScenePath); old.Insert(0,new EditorBuildSettingsScene(ScenePath,true));
            EditorBuildSettings.scenes=old.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject=systems;
            SceneView.lastActiveSceneView?.LookAt(new Vector3(0,1.8f,2),Quaternion.Euler(20,0,0),13);
            Debug.Log("M0/M1 foundation scene created: " + ScenePath);
        }

        private static void EnsureFolders()
        {
            string[] dirs={"Scenes/Prototype","Scripts/Runtime/Core","Scripts/Runtime/Player","Scripts/Runtime/Interaction","Scripts/Runtime/World","Scripts/Runtime/Presentation","Scripts/Editor","Prefabs/Player","Prefabs/Systems","Prefabs/Interactables","Prefabs/World","Prefabs/UI","Data/AgeProfiles","Data/Settings","Art/Materials","Art/Meshes","Art/RenderTextures","Tests/EditMode","Tests/PlayMode"};
            if(!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets","_MirrorOfLife");
            foreach(string d in dirs) { string current=Root; foreach(string part in d.Split('/')) { string next=current+"/"+part; if(!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current,part); current=next; } }
        }
        private static Material Mat(string name,Color color)
        {
            string path=Root+"/Art/Materials/M_"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null) { material=new Material(Shader.Find("Universal Render Pipeline/Lit")); material.name="M_"+name; AssetDatabase.CreateAsset(material,path); }
            material.SetColor("_BaseColor",color); material.SetFloat("_Smoothness",0.28f); material.EnableKeyword("_EMISSION"); return material;
        }
        private static void BuildTemplates()
        {
            var cube=GameObject.CreatePrimitive(PrimitiveType.Cube); cube.name="PF_Block"; cube.GetComponent<Renderer>().sharedMaterial=ivory;
            blockPrefab=PrefabUtility.SaveAsPrefabAsset(cube,Root+"/Prefabs/World/PF_Block.prefab");
            cube.name="PF_Interactable"; cube.AddComponent<LabInteractable>();
            interactPrefab=PrefabUtility.SaveAsPrefabAsset(cube,Root+"/Prefabs/Interactables/PF_Interactable.prefab");
            UnityEngine.Object.DestroyImmediate(cube);
        }
        private static GameObject Cube(string name,Transform parent,Vector3 p,Vector3 scale,Material material)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(blockPrefab,parent); go.name=name; go.transform.position=p; go.transform.localScale=scale; go.GetComponent<Renderer>().sharedMaterial=material; return go;
        }
        private static GameTuning CreateTuning()
        {
            var tuning=ScriptableObject.CreateInstance<GameTuning>(); tuning.ages=new AgeProfile[4];
            string[] names={"Child","Student","Adult","Elder"}; Color[] colors={new Color(0.94f,0.65f,0.25f),new Color(0.2f,0.78f,0.8f),new Color(0.45f,0.63f,0.93f),new Color(0.82f,0.50f,0.62f)};
            float[] speeds={3f,4.8f,4f,2.5f};
            for(int i=0;i<4;i++)
            {
                var a=ScriptableObject.CreateInstance<AgeProfile>(); a.age=(LifeAge)i; a.displayName=names[i]; a.moveSpeed=speeds[i]; a.maxJumps=i==1?2:i==2?1:0; a.jumpHeight=i==1?1.7f:1.4f;
                a.limitHighFalls=i==0||i==3; a.safeDrop=i==3?0.8f:1.5f; a.needsCaneForUphill=i==3; a.maxSlope=i==3?28:35; a.accent=colors[i];
                AssetDatabase.CreateAsset(a,Root+"/Data/AgeProfiles/Age_"+names[i]+".asset"); tuning.ages[i]=a;
            }
            AssetDatabase.CreateAsset(tuning,Root+"/Data/Settings/GameTuning_Prototype.asset"); return tuning;
        }
        private static SideMotor CreateSideActor(Transform parent)
        {
            var template=new GameObject("PF_Jay"); template.layer=2;
            var cc=template.AddComponent<CharacterController>(); cc.height=1.5f; cc.center=Vector3.up*0.75f; cc.radius=0.20f; cc.skinWidth=0.015f; cc.stepOffset=0.001f; cc.minMoveDistance=0;
            var body=GameObject.CreatePrimitive(PrimitiveType.Cube); body.name="Body"; body.transform.SetParent(template.transform); body.transform.localPosition=new Vector3(0,0.65f,0); body.transform.localScale=new Vector3(0.6f,1.1f,0.48f); body.layer=2;
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>()); body.GetComponent<Renderer>().sharedMaterial=amber;
            var head=GameObject.CreatePrimitive(PrimitiveType.Cube); head.name="Head"; head.transform.SetParent(template.transform); head.transform.localPosition=new Vector3(0,1.35f,0); head.transform.localScale=Vector3.one*0.43f; head.layer=2;
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>()); head.GetComponent<Renderer>().sharedMaterial=ivory;
            var motor=template.AddComponent<SideMotor>(); motor.body=body.GetComponent<Renderer>();
            SideCharacterVisualBuilder.Apply(motor);
            var asset=PrefabUtility.SaveAsPrefabAsset(template,Root+"/Prefabs/Player/PF_Jay.prefab"); UnityEngine.Object.DestroyImmediate(template);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset,parent); instance.name="Jay_Side"; instance.transform.position=new Vector3(2,0.05f,40);
            var result=instance.GetComponent<SideMotor>(); result.session=session; return result;
        }
        private static RoomMotor CreateRoomActor(Transform parent)
        {
            var template=new GameObject("PF_FirstPerson"); template.layer=2;
            var cc=template.AddComponent<CharacterController>(); cc.height=1.75f; cc.center=Vector3.up*0.875f; cc.radius=0.3f; cc.stepOffset=0.2f;
            var cam=new GameObject("Camera_Room"); cam.transform.SetParent(template.transform); cam.transform.localPosition=Vector3.up*1.65f;
            var camera=cam.AddComponent<Camera>(); camera.fieldOfView=65; camera.nearClipPlane=0.05f; camera.farClipPlane=32; camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(0.045f,0.075f,0.1f); cam.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            cam.AddComponent<AudioListener>(); cam.tag="MainCamera";
            var motor=template.AddComponent<RoomMotor>(); motor.view=cam.transform;
            var asset=PrefabUtility.SaveAsPrefabAsset(template,Root+"/Prefabs/Player/PF_FirstPerson.prefab"); UnityEngine.Object.DestroyImmediate(template);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset,parent); instance.name="Explorer_Room"; instance.transform.position=new Vector3(0,0.05f,-1.5f);
            var result=instance.GetComponent<RoomMotor>(); result.session=session; return result;
        }
        private static Camera MakeCamera(string name,Transform parent,Vector3 p,bool ortho)
        {
            var g=new GameObject(name); g.transform.SetParent(parent); g.transform.position=p;
            var c=g.AddComponent<Camera>(); c.orthographic=ortho; c.orthographicSize=5.6f; c.nearClipPlane=0.1f; c.farClipPlane=35f; c.clearFlags=CameraClearFlags.SolidColor; c.backgroundColor=new Color(0.04f,0.075f,0.11f); g.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); return c;
        }
        private static WorldLink Link(string name,Transform root,string id,Vector3 initial,Vector3 active,Vector3 scale,Vector3 rotation,bool complete)
        {
            var target=Cube(name,root,initial,scale,cyan); var l=target.AddComponent<WorldLink>();
            l.session=session; l.puzzleId=id; l.target=target.transform; l.restingPosition=initial; l.activePosition=active; l.activeEuler=rotation; l.completesPuzzle=complete; allLinks.Add(l); return l;
        }
        private static void BuildLane(int age,Transform parent,WorldLink[] bridges,WorldLink[] rotations,WorldLink[] openings,Transform[] spawns)
        {
            float x=age*36f; var root=new GameObject("Stage_"+((LifeAge)age)).transform; root.SetParent(parent);
            Cube("Floor_Start",root,new Vector3(x+4.75f,-0.3f,40),new Vector3(10.5f,0.6f,3),floor);
            Cube("Floor_End",root,new Vector3(x+22.5f,-0.3f,40),new Vector3(19,0.6f,3),floor);
            Cube("BackWall",root,new Vector3(x+15,3,42.2f),new Vector3(34,7,0.35f),dark);
            Cube("StartBoundary",root,new Vector3(x-0.9f,1.6f,40),new Vector3(0.3f,4,3),wall);
            bridges[age]=Link("Linked_Bridge",root,"bridge_"+age,new Vector3(x+11.5f,-3,40),new Vector3(x+11.5f,-0.25f,40),new Vector3(3.15f,0.5f,2.9f),Vector3.zero,true);
            rotations[age]=Link("Linked_Rotator",root,"slope_"+age,new Vector3(x+6,4.2f,40),new Vector3(x+6,4.2f,40),new Vector3(2.6f,0.22f,0.6f),new Vector3(0,0,32),false);
            openings[age]=Link("Linked_Lid",root,"slope_"+age,new Vector3(x+16,3.5f,40),new Vector3(x+16,3.5f,40),new Vector3(2,0.2f,0.6f),new Vector3(0,0,65),false);
            Ramp("Slope_Up",root,new Vector3(x+18,0,40),false);
            Cube("Slope_Top",root,new Vector3(x+23,0.6f,40),new Vector3(2,1.2f,3),wall);
            Ramp("Slope_Down",root,new Vector3(x+28,0,40),true);
            spawns[age]=Point("Spawn_"+age,root,new Vector3(x+2,0.06f,40));
            Marker(root,new Vector3(x+8,0,40),age,MarkerKind.Checkpoint,"checkpoint_"+age,"bridge_"+age);
            Marker(root,new Vector3(x+15,0,40),age,MarkerKind.CompletePuzzle,"complete_"+age,"bridge_"+age);
            Marker(root,new Vector3(x+30,0,40),age,age==3?MarkerKind.Finish:MarkerKind.Grow,"growth_"+age,"bridge_"+age);
            Cube("Growth_Arch_Left",root,new Vector3(x+29.1f,1.6f,41),new Vector3(0.16f,3.2f,0.18f),amber);
            Cube("Growth_Arch_Right",root,new Vector3(x+30.9f,1.6f,41),new Vector3(0.16f,3.2f,0.18f),amber);
            Cube("Growth_Arch_Top",root,new Vector3(x+30,3.2f,41),new Vector3(2,0.15f,0.18f),amber);
            Label("StageLabel",root,new Vector3(x+2,5.4f,41.8f),((LifeAge)age).ToString().ToUpperInvariant()+"  /  FOUNDATION TEST",0.22f,ivory.color);
            Label("BridgeHint",root,new Vector3(x+8.1f,2.4f,41.8f),"GAP\nTAB > ROOM > PLACE BLOCK",0.12f,new Color(0.8f,0.9f,0.92f));
            Label("SlopeHint",root,new Vector3(x+18,4.5f,41.8f),age==3?"ELDER: USE CANE FIRST":"SLOPE TEST",0.17f,new Color(0.85f,0.72f,0.44f));
            Label("NextLabel",root,new Vector3(x+28.4f,4.3f,41.8f),age==3?"M1 COMPLETE":"GROWTH",0.18f,new Color(0.9f,0.7f,0.35f));
        }
        private static void Ramp(string name,Transform parent,Vector3 pos,bool reverse)
        {
            var go=new GameObject(name); go.transform.SetParent(parent); go.transform.position=pos; if(reverse) go.transform.rotation=Quaternion.Euler(0,180,0);
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Root+"/Art/Meshes/Mesh_Ramp.asset");
            if(mesh==null)
            {
                mesh=new Mesh(); mesh.name="Mesh_Ramp"; mesh.vertices=new[]{new Vector3(0,0,-1.5f),new Vector3(4,0,-1.5f),new Vector3(4,1.2f,-1.5f),new Vector3(0,0,1.5f),new Vector3(4,0,1.5f),new Vector3(4,1.2f,1.5f)};
                mesh.triangles=new[]{0,1,4,0,4,3,0,2,1,3,4,5,1,2,5,1,5,4,0,5,2,0,3,5}; mesh.RecalculateNormals(); mesh.RecalculateBounds(); AssetDatabase.CreateAsset(mesh,Root+"/Art/Meshes/Mesh_Ramp.asset");
            }
            go.AddComponent<MeshFilter>().sharedMesh=mesh; go.AddComponent<MeshRenderer>().sharedMaterial=wall; go.AddComponent<MeshCollider>().sharedMesh=mesh;
            if(!reverse && !File.Exists(Root+"/Prefabs/World/PF_Ramp.prefab")) PrefabUtility.SaveAsPrefabAssetAndConnect(go,Root+"/Prefabs/World/PF_Ramp.prefab",InteractionMode.AutomatedAction);
        }
        private static Transform Point(string name,Transform parent,Vector3 p) { var g=new GameObject(name); g.transform.SetParent(parent); g.transform.position=p; return g.transform; }
        private static void Marker(Transform root,Vector3 p,int age,MarkerKind kind,string id,string puzzle)
        {
            var go=new GameObject(kind+"_"+age); go.transform.SetParent(root); go.transform.position=p;
            var m=go.AddComponent<ProgressMarker>(); m.session=session; m.age=(LifeAge)age; m.kind=kind; m.stableId=id; m.puzzleId=puzzle; m.checkpoint=Point("SafePosition",go.transform,p+Vector3.up*0.06f);
            var strip = Cube("MarkerStrip",go.transform,p+new Vector3(0,0.02f,0),new Vector3(0.35f,0.035f,2.8f),kind==MarkerKind.Grow?amber:cyan); UnityEngine.Object.DestroyImmediate(strip.GetComponent<Collider>());
        }
        private static TextMesh Label(string name,Transform parent,Vector3 p,string value,float size,Color color)
        {
            var g=new GameObject(name); g.transform.SetParent(parent); g.transform.position=p;
            var text=g.AddComponent<TextMesh>(); text.text=value; text.fontSize=64; text.characterSize=parent.name.StartsWith("Stage_") ? 0.055f : size*0.15f; text.color=color; text.anchor=TextAnchor.UpperLeft; return text;
        }
        private static LabInteractable Prop(string name,Transform parent,Vector3 p,Material material,InteractionKind kind,WorldLink[] links=null)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(interactPrefab,parent); go.name=name; go.transform.position=p; go.transform.localScale=Vector3.one*0.6f; go.GetComponent<Renderer>().sharedMaterial=material;
            var prop=go.GetComponent<LabInteractable>(); prop.session=session; prop.kind=kind; prop.displayName=name; prop.visual=go.GetComponent<Renderer>(); prop.stageLinks=links; prop.homePosition=p; return prop;
        }
        private static void BuildRoom(Transform root,RenderTexture rt,WorldLink[] bridges,WorldLink[] rotations,WorldLink[] openings,LabPresentation presentation)
        {
            Cube("Floor",root,new Vector3(0,-0.25f,0),new Vector3(16,0.5f,14),floor);
            Cube("Wall_Back",root,new Vector3(0,2.5f,6.8f),new Vector3(16,5,0.35f),wall);
            Cube("Wall_Left",root,new Vector3(-8,2.5f,0),new Vector3(0.35f,5,14),wall);
            Cube("Wall_Right",root,new Vector3(8,2.5f,0),new Vector3(0.35f,5,14),wall);
            Cube("Wall_Front",root,new Vector3(0,2.5f,-7),new Vector3(16,5,0.35f),wall);
            var strip=Cube("AgeAccent",root,new Vector3(0,4.65f,6.55f),new Vector3(15.5f,0.09f,0.05f),amber);
            presentation.roomAccents=new[]{strip.GetComponent<Renderer>()};
            var mirror=Prop("Enter the mirror",root,new Vector3(0,2.65f,6.48f),ivory,InteractionKind.Mirror);
            mirror.transform.localScale=new Vector3(6.6f,3.7f,0.12f);
            var mirrorMat=new Material(Shader.Find("Universal Render Pipeline/Unlit")); mirrorMat.name="M_MirrorFeed"; mirrorMat.SetTexture("_BaseMap",rt); mirrorMat.SetTextureScale("_BaseMap",new Vector2(-1,-1)); mirrorMat.SetTextureOffset("_BaseMap",Vector2.one);
            AssetDatabase.CreateAsset(mirrorMat,Root+"/Art/Materials/M_MirrorFeed.mat"); mirror.visual.sharedMaterial=mirrorMat;
            Cube("MirrorFrame",root,new Vector3(0,2.65f,6.65f),new Vector3(7,4.05f,0.18f),dark);
            Label("MirrorLabel",root,new Vector3(-3.1f,0.65f,6.25f),"01   /   THE MIRROR     [ E ]",0.22f,ivory.color);
            presentation.roomTitle=Label("AgeTitle",root,new Vector3(-3.2f,4.78f,6.24f),"CHILD / M1 SYSTEMS LAB",0.16f,ivory.color);
            for(int i=0;i<5;i++) Cube("FloorGuide_"+i,root,new Vector3(0,0.012f,i+0.2f),new Vector3(0.06f,0.02f,0.4f),cyan);
            Cube("Desk_LinkedObjects",root,new Vector3(-4,0.65f,2),new Vector3(4.2f,1.3f,3.1f),dark);
            var move=Prop("Move linked block",root,new Vector3(-5,1.65f,1.2f),cyan,InteractionKind.Move,bridges); move.placedPosition=new Vector3(-3,1.65f,1.2f);
            Cube("PlacementSocket",root,new Vector3(-3,1.325f,1.2f),new Vector3(1,0.035f,1),amber);
            var rot=Prop("Rotate linked platform",root,new Vector3(-5,1.65f,3),rose,InteractionKind.Rotate,rotations); rot.description="Rotation updated in the mirror world. Both appearance and collision use the same transform.";
            var open=Prop("Open linked lid",root,new Vector3(-3,1.65f,3),amber,InteractionKind.Open,openings); open.description="Open / closed state is preserved when returning to the mirror.";
            Label("DeskLabel",root,new Vector3(-6,2.65f,3.55f),"02 / LINKED OBJECTS\nMOVE     ROTATE     OPEN",0.14f,ivory.color);
            Cube("Desk_State",root,new Vector3(4,0.65f,2),new Vector3(3.3f,1.3f,3.1f),dark);
            var token=Prop("Acquire test token",root,new Vector3(3.3f,1.65f,1.2f),rose,InteractionKind.Acquire); token.itemId="test_token";
            var delivery=Prop("Delivery station",root,new Vector3(4.8f,1.65f,1.2f),amber,InteractionKind.Deliver); delivery.itemId="test_token";
            var cane=Prop("Cane",root,new Vector3(3.4f,1.65f,3),ivory,InteractionKind.Cane); cane.ageMask=8; cane.transform.localScale=new Vector3(0.14f,0.9f,0.14f);
            var inspect=Prop("Read lab instructions",root,new Vector3(4.8f,1.65f,3),cyan,InteractionKind.Inspect);
            inspect.description="M1 test fixtures: place the block into the amber socket, cross the bridge, then reach the growth arch. R resets only unfinished puzzle state.";
            Label("StateLabel",root,new Vector3(2.5f,2.65f,3.55f),"03 / STATE & AGE\nTOKEN    DELIVER    CANE",0.14f,ivory.color);
            presentation.ageDressing=new GameObject[4];
            for(int age=0;age<4;age++)
            {
                var g=new GameObject("Dressing_"+((LifeAge)age)); g.transform.SetParent(root); presentation.ageDressing[age]=g;
                for(int i=0;i<age+2;i++) Cube("MemoryBlock_"+i,g.transform,new Vector3(-7.2f+i*0.45f,0.3f+i*0.10f,5.7f),new Vector3(0.32f,0.5f+i*0.15f,0.45f),age%2==0?amber:rose);
                g.SetActive(age==0);
            }
        }
        private static Text UiText(string name,Transform parent,Vector2 anchor,Vector2 pivot,Vector2 pos,Vector2 size,int fontSize,TextAnchor alignment,Color color)
        {
            var g=new GameObject(name,typeof(RectTransform)); g.transform.SetParent(parent,false); var r=g.GetComponent<RectTransform>(); r.anchorMin=r.anchorMax=anchor; r.pivot=pivot; r.anchoredPosition=pos; r.sizeDelta=size;
            var t=g.AddComponent<Text>(); t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize=fontSize; t.alignment=alignment; t.color=color; t.raycastTarget=false; t.horizontalOverflow=HorizontalWrapMode.Wrap; t.verticalOverflow=VerticalWrapMode.Overflow; return t;
        }
        private static Image Panel(string name,Transform parent,Vector2 anchor,Vector2 pivot,Vector2 pos,Vector2 size,Color color)
        {
            var g=new GameObject(name,typeof(RectTransform)); g.transform.SetParent(parent,false); var r=g.GetComponent<RectTransform>(); r.anchorMin=r.anchorMax=anchor; r.pivot=pivot; r.anchoredPosition=pos; r.sizeDelta=size; var i=g.AddComponent<Image>(); i.color=color; i.raycastTarget=false; return i;
        }
        private static void BuildHud(Transform parent,RoomInteractor interactor,SideClock clock)
        {
            var g=new GameObject("HUD",typeof(RectTransform)); g.transform.SetParent(parent);
            var canvas=g.AddComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=g.AddComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1600,900); scaler.matchWidthOrHeight=0.5f;
            var bg=new Color(0.025f,0.06f,0.085f,0.91f); Color text=new Color(0.85f,0.92f,0.93f);
            Panel("TitleBacking",g.transform,new Vector2(0,1),new Vector2(0,1),new Vector2(24,-24),new Vector2(570,72),bg);
            var hud=g.AddComponent<LabHud>();
            hud.title=UiText("Title",g.transform,new Vector2(0,1),new Vector2(0,1),new Vector2(43,-39),new Vector2(530,50),25,TextAnchor.MiddleLeft,text);
            hud.ageLine=Panel("AgeLine",g.transform,new Vector2(0,1),new Vector2(0,1),new Vector2(24,-96),new Vector2(570,4),Color.cyan);
            Panel("ControlsBacking",g.transform,new Vector2(0,1),new Vector2(0,1),new Vector2(24,-116),new Vector2(320,160),bg);
            hud.controls=UiText("Controls",g.transform,new Vector2(0,1),new Vector2(0,1),new Vector2(42,-129),new Vector2(286,150),18,TextAnchor.UpperLeft,text);
            Panel("StatusBacking",g.transform,new Vector2(1,1),new Vector2(1,1),new Vector2(-24,-24),new Vector2(340,290),bg);
            hud.status=UiText("Status",g.transform,new Vector2(1,1),new Vector2(1,1),new Vector2(-40,-40),new Vector2(308,270),17,TextAnchor.UpperLeft,text);
            Panel("PromptBacking",g.transform,new Vector2(0.5f,0),new Vector2(0.5f,0),new Vector2(0,24),new Vector2(1100,55),bg);
            hud.prompt=UiText("Prompt",g.transform,new Vector2(0.5f,0),new Vector2(0.5f,0),new Vector2(0,33),new Vector2(1060,38),20,TextAnchor.MiddleCenter,text);
            hud.message=UiText("Message",g.transform,new Vector2(0.5f,0),new Vector2(0.5f,0),new Vector2(0,90),new Vector2(1030,60),19,TextAnchor.MiddleCenter,new Color(1,0.83f,0.47f));
            UiText("Crosshair",g.transform,new Vector2(0.5f,0.5f),new Vector2(0.5f,0.5f),Vector2.zero,new Vector2(25,25),20,TextAnchor.MiddleCenter,text).text="+";
            hud.menu=UiText("Pause",g.transform,new Vector2(0.5f,0.5f),new Vector2(0.5f,0.5f),Vector2.zero,new Vector2(900,460),24,TextAnchor.MiddleCenter,Color.white);
            hud.menu.gameObject.AddComponent<Outline>().effectColor=Color.black;
            var inventoryObject=new GameObject("Inventory",typeof(RectTransform),typeof(CanvasGroup));
            inventoryObject.transform.SetParent(g.transform,false);
            inventoryObject.AddComponent<InventoryHud>().Build();
            PrefabUtility.SaveAsPrefabAssetAndConnect(inventoryObject,Root+"/Prefabs/UI/PF_InventoryHUD.prefab",InteractionMode.AutomatedAction);
            var prefab=PrefabUtility.SaveAsPrefabAssetAndConnect(g,Root+"/Prefabs/UI/PF_LabHUD.prefab",InteractionMode.AutomatedAction);
            hud.session=session; hud.interactor=interactor; hud.clock=clock;
        }
    }
}
