using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
namespace MirrorOfLife.Editor
{
    public static class LevelOneBuilder
    {
        const string Root=FoundationBuilder.Root;
        const float Z=40f, StartX=180f, XScale=0.05f, YScale=0.035f;
        static Material terrain,red,blue,amber,white,roomBlock;
        static GameObject blockPrefab,doorPrefab,switchPrefab,npcPrefab;
        [MenuItem("Mirror of Life/Build Child Level 01 in Level1TestScene")]
        public static void Build()
        {
            if(Application.isPlaying) throw new InvalidOperationException("Stop Play Mode.");
            var session=UnityEngine.Object.FindFirstObjectByType<GameSession>();
            if(session==null || session.gameObject.scene.name!="Level1TestScene") throw new InvalidOperationException("Open Level1TestScene.");
            Ensure("Prefabs/Levels/Level01");Ensure("Prefabs/Items");Ensure("Prefabs/Puzzles");Ensure("Data/Items");Ensure("Art/Materials/Level01");
            terrain=Mat("M_Level01_Terrain",new Color(.43f,.47f,.64f));
            red=Mat("M_Level01_Red",new Color(1f,.29f,.35f));
            blue=Mat("M_Level01_Bubble",new Color(.32f,.81f,1f,.08f),true);
            amber=Mat("M_Level01_Amber",new Color(1f,.73f,.32f));
            white=Mat("M_Level01_White",new Color(.91f,.96f,1f));
            roomBlock=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Art/Materials/M_Cyan.mat");
            blockPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/World/PF_Block.prefab");
            BuildItemPrefabs(session);
            BuildInteractionPrefabs();
            var mirrorWorld=GameObject.Find("_MirrorWorld").transform;
            var room=GameObject.Find("_Room3D").transform;
            var legacy=mirrorWorld.Find("_LegacyAcceptance");
            if(legacy==null) legacy=new GameObject("_LegacyAcceptance").transform;
            legacy.SetParent(mirrorWorld,true);
            foreach(var stage in mirrorWorld.Cast<Transform>().Where(t=>t.name.StartsWith("Stage_")).ToArray()) stage.SetParent(legacy,true);
            var platformRoot=mirrorWorld.Find("ProjectionPlatforms");if(platformRoot==null) {platformRoot=new GameObject("ProjectionPlatforms").transform;platformRoot.SetParent(mirrorWorld,true);}
            foreach(var platform in session.projection.platforms) if(platform!=null) platform.transform.SetParent(platformRoot,true);
            var oldRoom=room.Find("_LegacyInteractions");
            if(oldRoom==null) oldRoom=new GameObject("_LegacyInteractions").transform;
            oldRoom.SetParent(room,true);
            foreach(var p in room.GetComponentsInChildren<LabInteractable>(true).Where(p=>p.kind!=InteractionKind.Move && p.kind!=InteractionKind.Mirror && p.itemId!="bubble_wand").ToArray())
                if(p.transform.parent!=oldRoom) p.transform.SetParent(oldRoom,true);
            var root=mirrorWorld.Find("Level01_Child");
            if(root==null)
            {
                var template=new GameObject("PF_Level01_Child");template.transform.position=new Vector3(StartX,0,Z);
                BuildRoute(template.transform);
                var ctl=template.AddComponent<LevelOneController>();
                ctl.spawn=template.transform.Find("Spawn");
                ctl.cameraMinX=StartX;ctl.cameraMaxX=284f;
                var asset=PrefabUtility.SaveAsPrefabAsset(template,Root+"/Prefabs/Levels/Level01/PF_Level01_Child.prefab");
                UnityEngine.Object.DestroyImmediate(template);
                root=((GameObject)PrefabUtility.InstantiatePrefab(asset,mirrorWorld)).transform;
                root.name="Level01_Child";root.position=new Vector3(StartX,0,Z);
            }
            var controller=root.GetComponent<LevelOneController>();controller.session=session;
            controller.legacyChildSpawn=session.checkpoints.stageSpawns[0];controller.legacyStages=legacy.Cast<Transform>().Select(t=>t.gameObject).ToArray();
            controller.legacyRoomItems=oldRoom.gameObject;
            foreach(var stage in controller.legacyStages) stage.SetActive(false);
            oldRoom.gameObject.SetActive(false);
            foreach(var target in root.GetComponentsInChildren<SideInteractable>(true)) target.session=session;
            foreach(var door in root.GetComponentsInChildren<LockedDoor>(true)) door.session=session;
            foreach(var connector in root.GetComponentsInChildren<LevelConnector>(true)) connector.session=session;
            foreach(var cp in root.GetComponentsInChildren<ProgressMarker>(true)) cp.session=session;
            foreach(var cp in root.GetComponentsInChildren<CheckpointPoint>(true)) cp.session=session;
            session.side.transform.position=controller.spawn.position;
            session.presentation.useLevelBounds=true;session.presentation.levelMinX=StartX;session.presentation.levelMaxX=284f;
            session.sideCamera.transform.position=new Vector3(StartX+6f,3.2f,Z-20f);
            session.presentation.SyncMirrorView();
            var items=room.Find("Level01Items");if(items==null) { items=new GameObject("Level01Items").transform;items.SetParent(room); }
            ConfigureRoomItems(session,items);
            var bubble=session.side.GetComponent<BubbleController>(); if(bubble==null) bubble=session.side.gameObject.AddComponent<BubbleController>();
            bubble.session=session; bubble.tuning=AssetDatabase.LoadAssetAtPath<BubbleTuning>(Root+"/Data/Items/Bubble_Prototype.asset");
            bubble.bubblePrefab=AssetDatabase.LoadAssetAtPath<BubblePlatform>(Root+"/Prefabs/Items/PF_Bubble.prefab");bubble.bubbleRoot=mirrorWorld;
            session.bubbles=bubble;session.side.bubbles=bubble;
            var interaction=session.side.GetComponent<SideInteractor>();if(interaction==null) interaction=session.side.gameObject.AddComponent<SideInteractor>();
            interaction.session=session;interaction.targets=root.GetComponentsInChildren<SideInteractable>(true);session.sideInteractor=interaction;
            var hud=UnityEngine.Object.FindFirstObjectByType<LabHud>();hud.sideInteractor=interaction;
            var controls=hud.controls.rectTransform;controls.sizeDelta=new Vector2(286,190);
            var backing=hud.transform.Find("ControlsBacking");if(backing!=null) backing.GetComponent<RectTransform>().sizeDelta=new Vector2(320,210);
            if(hud.status!=null) hud.status.rectTransform.sizeDelta=new Vector2(308,290);
            var statusBacking=hud.transform.Find("StatusBacking");if(statusBacking!=null) statusBacking.GetComponent<RectTransform>().sizeDelta=new Vector2(340,310);
            var label=room.Find("DeskLabel");if(label!=null) label.GetComponent<TextMesh>().text="BUILDING BLOCKS\nE PICK UP > CLICK PLACE";
            label=room.Find("StateLabel");if(label!=null) label.GetComponent<TextMesh>().text="LEVEL 01 / SUPPLY TABLE";
            foreach(var component in UnityEngine.Object.FindObjectsByType<Component>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(component!=null && PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            EditorUtility.SetDirty(session.tuning);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
            EditorSceneManager.SaveScene(session.gameObject.scene);
            LevelOneGridBuilder.Apply();
            CameraRigUpgradeBuilder.Upgrade(session,true);
            Debug.Log("Child Level 01 built with a continuous two-part route, 2 linked doors, bubble wand/NPC and multiple projection blocks.");
        }
        static void BuildItemPrefabs(GameSession session)
        {
            var tuning=AssetDatabase.LoadAssetAtPath<BubbleTuning>(Root+"/Data/Items/Bubble_Prototype.asset");
            if(tuning==null) { tuning=ScriptableObject.CreateInstance<BubbleTuning>();tuning.radius=.9f;tuning.riseSpeed=.25f;tuning.horizontalSpeed=3.2f;tuning.lifetimeSeconds=3f;AssetDatabase.CreateAsset(tuning,Root+"/Data/Items/Bubble_Prototype.asset"); }
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/Items/PF_Bubble.prefab")==null)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name="PF_Bubble";go.layer=2;
                go.GetComponent<Renderer>().sharedMaterial=blue;
                var bubble=go.AddComponent<BubblePlatform>();bubble.solid=go.GetComponent<SphereCollider>();
                var text=Label("Countdown",go.transform,new Vector3(0,.58f,-.02f),"3.0",.035f);text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;
                bubble.countdown=text;
                var ring=new GameObject("Rim").AddComponent<LineRenderer>();ring.transform.SetParent(go.transform,false);
                ring.useWorldSpace=false;ring.loop=true;ring.positionCount=48;ring.widthMultiplier=.018f;ring.sharedMaterial=Mat("M_Bubble_Rim",new Color(.6f,.93f,1f));
                ring.shadowCastingMode=ShadowCastingMode.Off;ring.receiveShadows=false;
                for(int i=0;i<48;i++) { float angle=i*Mathf.PI*2/48;ring.SetPosition(i,new Vector3(Mathf.Cos(angle)*.5f,Mathf.Sin(angle)*.5f,-.52f)); }
                foreach(var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false; }
                PrefabUtility.SaveAsPrefabAsset(go,Root+"/Prefabs/Items/PF_Bubble.prefab");UnityEngine.Object.DestroyImmediate(go);
            }
            var original=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/Interactables/PF_CarryableBlock.prefab");
            var content=PrefabUtility.LoadPrefabContents(Root+"/Prefabs/Interactables/PF_CarryableBlock.prefab");
            if(content.GetComponent<CarryableBlock>()==null) content.AddComponent<CarryableBlock>();
            content.GetComponent<CarryableBlock>().blockId="block_bar_01";content.GetComponent<CarryableBlock>().puzzleId="bridge_0";
            var rb=content.GetComponent<Rigidbody>();if(rb==null) rb=content.AddComponent<Rigidbody>();rb.mass=.5f;rb.isKinematic=false;rb.useGravity=true;rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            PrefabUtility.SaveAsPrefabAsset(content,Root+"/Prefabs/Interactables/PF_CarryableBlock.prefab");PrefabUtility.UnloadPrefabContents(content);
            var source=session.projection.source;
            if(source.GetComponent<CarryableBlock>()==null) source.gameObject.AddComponent<CarryableBlock>();
            source.GetComponent<CarryableBlock>().blockId="block_bar_01";source.GetComponent<CarryableBlock>().puzzleId="bridge_0";
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/Items/PF_BuildingBlock_Cube.prefab")==null)
            {
                var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);cube.name="PF_BuildingBlock_Cube";cube.transform.localScale=Vector3.one/LevelOneGridBuilder.DefaultProjectionWorldScale;
                cube.GetComponent<Renderer>().sharedMaterial=roomBlock;
                var prop=cube.AddComponent<LabInteractable>();prop.kind=InteractionKind.Move;prop.displayName="Pick up building block";prop.visual=cube.GetComponent<Renderer>();prop.stageLinks=new WorldLink[0];
                cube.AddComponent<CarryableBlock>();PrefabUtility.SaveAsPrefabAsset(cube,Root+"/Prefabs/Items/PF_BuildingBlock_Cube.prefab");UnityEngine.Object.DestroyImmediate(cube);
            }
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/Items/PF_BuildingBlock_Ramp.prefab")==null)
            {
                var mesh=new Mesh();mesh.name="Mesh_BuildingWedge";
                mesh.vertices=new[]{new Vector3(-.5f,-.5f,-.5f),new Vector3(.5f,-.5f,-.5f),new Vector3(.5f,.5f,-.5f),new Vector3(-.5f,-.5f,.5f),new Vector3(.5f,-.5f,.5f),new Vector3(.5f,.5f,.5f)};
                mesh.triangles=new[]{0,2,1,3,4,5,0,1,4,0,4,3,1,2,5,1,5,4,0,3,5,0,5,2};mesh.RecalculateNormals();mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh,Root+"/Art/Meshes/Mesh_BuildingWedge.asset");
                var ramp=new GameObject("PF_BuildingBlock_Ramp",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));
                ramp.transform.localScale=Vector3.one/LevelOneGridBuilder.DefaultProjectionWorldScale;ramp.GetComponent<MeshFilter>().sharedMesh=mesh;ramp.GetComponent<Renderer>().sharedMaterial=roomBlock;
                ramp.GetComponent<MeshCollider>().sharedMesh=mesh;ramp.GetComponent<MeshCollider>().convex=true;
                var prop=ramp.AddComponent<LabInteractable>();prop.kind=InteractionKind.Move;prop.displayName="Pick up ramp block";prop.visual=ramp.GetComponent<Renderer>();prop.stageLinks=new WorldLink[0];
                ramp.AddComponent<CarryableBlock>();PrefabUtility.SaveAsPrefabAsset(ramp,Root+"/Prefabs/Items/PF_BuildingBlock_Ramp.prefab");UnityEngine.Object.DestroyImmediate(ramp);
            }
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/Items/PF_BubbleWand.prefab")==null)
            {
                var wand=GameObject.CreatePrimitive(PrimitiveType.Cube);wand.name="PF_BubbleWand";wand.transform.localScale=new Vector3(.15f,.65f,.15f);wand.GetComponent<Renderer>().sharedMaterial=amber;
                var p=wand.AddComponent<LabInteractable>();p.kind=InteractionKind.Acquire;p.itemId="bubble_wand";p.displayName="Pick up bubble wand";p.ageMask=1;p.visual=wand.GetComponent<Renderer>();p.stageLinks=new WorldLink[0];
                PrefabUtility.SaveAsPrefabAsset(wand,Root+"/Prefabs/Items/PF_BubbleWand.prefab");UnityEngine.Object.DestroyImmediate(wand);
            }
        }
        static void BuildInteractionPrefabs()
        {
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/Puzzles/PF_LockedDoor.prefab");
            if(existing==null)
            {
                var door=GameObject.CreatePrimitive(PrimitiveType.Cube);door.name="PF_LockedDoor";door.transform.localScale=new Vector3(.22f,2f,2f);door.GetComponent<Renderer>().sharedMaterial=red;
                var d=door.AddComponent<LockedDoor>();d.solidCollider=door.GetComponent<Collider>();d.closedVisuals=new[]{door.GetComponent<Renderer>()};
                existing=PrefabUtility.SaveAsPrefabAsset(door,Root+"/Prefabs/Puzzles/PF_LockedDoor.prefab");UnityEngine.Object.DestroyImmediate(door);
            }doorPrefab=existing;
            existing=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/Puzzles/PF_LevelSwitch.prefab");
            if(existing==null)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="PF_LevelSwitch";go.transform.localScale=Vector3.one*.28f;go.transform.rotation=Quaternion.Euler(0,0,45);
                go.GetComponent<Collider>().isTrigger=true;go.GetComponent<Renderer>().sharedMaterial=red;
                var s=go.AddComponent<LevelSwitch>();s.visual=go.GetComponent<Renderer>();s.displayName="Activate switch";
                existing=PrefabUtility.SaveAsPrefabAsset(go,Root+"/Prefabs/Puzzles/PF_LevelSwitch.prefab");UnityEngine.Object.DestroyImmediate(go);
            }switchPrefab=existing;
            existing=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/Interactables/PF_SchoolNPC.prefab");
            if(existing==null)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="PF_SchoolNPC";go.transform.localScale=new Vector3(.65f,1.8f,.6f);go.GetComponent<Renderer>().sharedMaterial=amber;
                go.GetComponent<Collider>().isTrigger=true;
                var npc=go.AddComponent<LevelGoal>();npc.displayName="School NPC";npc.itemId="bubble_wand";npc.goalId="child_level_01";
                existing=PrefabUtility.SaveAsPrefabAsset(go,Root+"/Prefabs/Interactables/PF_SchoolNPC.prefab");UnityEngine.Object.DestroyImmediate(go);
            }npcPrefab=existing;
        }
        static void ConfigureRoomItems(GameSession session,Transform root)
        {
            var room=root.parent;
            var legacy=room.Find("_LegacyInteractions");
            if(legacy==null) { legacy=new GameObject("_LegacyInteractions").transform;legacy.SetParent(room,false); }
            // The original long bar remains available to the old acceptance setup, outside Level 01's supply.
            foreach(var prop in room.GetComponentsInChildren<LabInteractable>(true))
                if(prop.GetComponent<CarryableBlock>()!=null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(prop.gameObject)==Root+"/Prefabs/Interactables/PF_CarryableBlock.prefab")
                    prop.transform.SetParent(legacy,true);
            legacy.gameObject.SetActive(false);
            var names=new[]{"BuildingBlock_Cube_01","BuildingBlock_Cube_02","BuildingBlock_Ramp_01","BuildingBlock_Ramp_02","BuildingBlock_Ramp_03"};
            var previous=new[]{"BuildingBlock_0","BuildingBlock_1","BuildingBlock_4","BuildingBlock_5","BuildingBlock_6"};
            var ids=new[]{"cube_0","cube_1","ramp_4","ramp_5","ramp_6"};
            var supply=new CarryableBlock[names.Length];
            for(int i=0;i<names.Length;i++)
            {
                var t=root.Find(names[i]);if(t==null) t=root.Find(previous[i]);
                string assetPath=Root+"/Prefabs/Items/"+(i<2?"PF_BuildingBlock_Cube":"PF_BuildingBlock_Ramp")+".prefab";
                if(t!=null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)!=assetPath)
                { UnityEngine.Object.DestroyImmediate(t.gameObject);t=null; }
                if(t==null)
                {
                    var asset=AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                    t=((GameObject)PrefabUtility.InstantiatePrefab(asset,root)).transform;
                    t.position=new Vector3(-7.5f+(i%3)*1.3f,1.32f+.5f/LevelOneGridBuilder.DefaultProjectionWorldScale,2.05f+(i/3)*1.4f);
                }
                t.name=names[i];t.gameObject.SetActive(true);
                var prop=t.GetComponent<LabInteractable>();prop.session=session;prop.homePosition=t.position;
                prop.displayName=i<2?"Pick up square block":"Pick up triangular ramp";
                var block=t.GetComponent<CarryableBlock>();block.blockId=ids[i];block.puzzleId="level1_blocks";supply[i]=block;
            }
            // Remove superseded supply instances so rerunning the builder cannot grow the stock.
            foreach(var child in root.Cast<Transform>().Where(t=>t.name.StartsWith("BuildingBlock_") && !names.Contains(t.name)).ToArray())
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            session.projection.source=supply[0].GetComponent<LabInteractable>();
            var wand=root.Find("BubbleWand");
            if(wand==null) { wand=((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/Items/PF_BubbleWand.prefab"),root)).transform;wand.name="BubbleWand";wand.position=new Vector3(1.3f,1.125f,.2f); }
            var stand=root.Find("BubbleWandStand");
            var standPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/World/PF_BubbleWandStand.prefab");
            if(stand==null && standPrefab!=null) { stand=((GameObject)PrefabUtility.InstantiatePrefab(standPrefab,root)).transform;stand.name="BubbleWandStand";stand.position=new Vector3(1.3f,0,.2f); }
            wand.GetComponent<LabInteractable>().session=session;wand.GetComponent<LabInteractable>().homePosition=wand.position;
            session.projection.blocks=supply;
            session.projection.platformPrefab=AssetDatabase.LoadAssetAtPath<ProjectedPlatform>(Root+"/Prefabs/Projection/PF_ProjectedPlatform.prefab");
        }
        static float UX(float x) { return (x-29f)*XScale; }
        static float UY(float y) { return (120f-y)*YScale; }
        static float LowerStart { get { return UX(1063f)+4f; } }
        static float LX(float x) { return LowerStart+(x-25f)*XScale; }
        static float LY(float y) { return (315f-y)*YScale; }
        static void Upper(Transform root,float left,float right,float y,string name) { Plateau(root,UX(left),UX(right),UY(y),name); }
        static void Lower(Transform root,float left,float right,float y,string name) { Plateau(root,LX(left),LX(right),LY(y),name); }
        static void BuildRoute(Transform root)
        {
            var a=new GameObject("Section_01").transform;a.SetParent(root,false);
            Upper(a,29,149,120,"Start");Upper(a,149,202,91,"Step_01");Upper(a,202,303,120,"Low_01");Upper(a,303,356,91,"Step_02");Upper(a,356,409,62,"Step_03");Upper(a,409,462,91,"Middle_01");Upper(a,462,495,120,"Notch_01");Upper(a,495,602,91,"Middle_02");Upper(a,602,635,120,"Notch_02");Upper(a,635,669,62,"Step_04");Upper(a,669,722,91,"Middle_03");Upper(a,722,795,120,"SwitchApproach");
            Upper(a,795,861,33,"HighPlatform");Upper(a,861,894,91,"DescentStep");Upper(a,894,989,120,"Low_02");Upper(a,989,1030,91,"FinalStep");Upper(a,1030,1063,120,"End");
            Cube("HighPlatformOverhang",a,new Vector3((UX(755)+UX(795))*.5f,UY(33)-.4f,0),new Vector3(UX(795)-UX(755),.8f,2f),terrain);
            var connectorRoot=new GameObject("ContinuousConnector").transform;connectorRoot.SetParent(root,false);
            Plateau(connectorRoot,UX(1063),LowerStart,0,"WalkThrough");
            var connector=new GameObject("SectionBoundary",typeof(BoxCollider),typeof(LevelConnector));connector.transform.SetParent(connectorRoot,false);connector.transform.localPosition=new Vector3(LowerStart-1,1,0);connector.GetComponent<BoxCollider>().size=new Vector3(1,2.5f,2f);
            var b=new GameObject("Section_02").transform;b.SetParent(root,false);
            Lower(b,25,152,315,"Start");Lower(b,152,218,286,"DoorPlatform");Lower(b,303,335,286,"BubbleIsland_01");Lower(b,507,539,286,"BubbleIsland_02");Lower(b,539,624,315,"WallApproach");Lower(b,624,657,230,"HighWall");Lower(b,657,723,286,"WallExit");Lower(b,723,807,315,"StairApproach");Lower(b,872,990,200,"SchoolPlatform");
            var switchPerch=Cube("SwitchPerch",b,new Vector3((LX(41)+LX(93))*.5f,LY(287)+.3f,0),new Vector3((93-41)*XScale,.6f,2),terrain);
            // The final staircase is a recess for projected building blocks, with a safe lower floor.
            Lower(b,807,872,315,"StairBase");
            var doorA=Instance(doorPrefab,"Door_A",a,new Vector3(UX(800),UY(33)+1f,0)).GetComponent<LockedDoor>();
            var switchA=Instance(switchPrefab,"Switch_A",a,new Vector3(UX(787),.8f,-.05f)).GetComponent<LevelSwitch>();switchA.displayName="Switch A";switchA.doors=new[]{doorA};
            var doorB=Instance(doorPrefab,"Door_B",b,new Vector3(LX(181),LY(286)+1f,0)).GetComponent<LockedDoor>();
            var switchB=Instance(switchPrefab,"Switch_B",b,switchPerch.transform.localPosition+new Vector3(0,switchPerch.transform.localScale.y*.5f+.8f,-.05f)).GetComponent<LevelSwitch>();switchB.displayName="Switch B";switchB.doors=new[]{doorB};
            var npc=Instance(npcPrefab,"SchoolNPC",b,new Vector3(LX(960),LY(200)+.9f,0)).GetComponent<LevelGoal>();npc.requiredSwitches=new[]{switchA,switchB};
            npc.advanceToStudent=true;npc.growthNodeId="child_level_01_complete";npc.nextSceneName="Level02";
            Point("Spawn",root,new Vector3(2,.06f,0));
            Checkpoint(root,new Vector3(UX(720),.06f,0),"Checkpoint_Upper");
            Checkpoint(root,new Vector3(LX(530),LY(286)+.06f,0),"Checkpoint_BubbleIslands");
            Checkpoint(root,new Vector3(LX(790),.06f,0),"Checkpoint_FinalStair");
            Cube("LeftBoundary",root,new Vector3(-.5f,1.5f,0),new Vector3(.3f,4f,2),terrain);
            Cube("RightBoundary",root,new Vector3(LX(990)+.5f,LY(200)+1.5f,0),new Vector3(.3f,4f,2),terrain);
            Label("Route01_Title",a,new Vector3(1,4.7f,1),"CHILD / ROUTE 01",.22f);
            Label("Route02_Title",b,new Vector3(LX(25)+1,4.7f,1),"CHILD / ROUTE 02",.22f);
            Label("BuildHint",a,new Vector3(UX(109),2.8f,1),"TAB > ROOM > E BLOCK\nCLICK > AIM / ROTATE > CLICK\nE MIRROR",.13f);
            Label("BubbleHint",b,new Vector3(LX(203),3.7f,1),"F / BUBBLE AROUND JAY\nA / D STEER\n3 SECOND TIMER",.14f);
            Label("SchoolHint",b,new Vector3(LX(881),LY(200)+3f,1),"SCHOOL / E HAND IN WAND",.15f);
            foreach(var renderer in root.GetComponentsInChildren<Renderer>()) { renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false; }
        }
        static void Checkpoint(Transform root,Vector3 p,string name)
        {
            var go=new GameObject(name);go.transform.SetParent(root,false);go.transform.localPosition=p;
            var m=go.AddComponent<CheckpointPoint>();m.ageMask=1;m.useCurrentPuzzle=false;
            m.puzzleId="level1_blocks";m.respawnPoint=Point("SafePosition",go.transform,Vector3.zero);m.requireGrounded=true;
            var volume=go.GetComponent<BoxCollider>();volume.isTrigger=true;volume.center=new Vector3(0,.9f,0);volume.size=new Vector3(1.8f,2,1.4f);
            // Checkpoint strips are decoration, not platforms or construction obstacles.
            var strip=Cube("Strip",go.transform,new Vector3(0,-.02f,0),new Vector3(.25f,.04f,2),amber);
            strip.GetComponent<Collider>().enabled=false;
            m.indicators=new[]{strip.GetComponent<Renderer>()};
        }
        static void Plateau(Transform root,float left,float right,float top,string name) { Cube(name,root,new Vector3((left+right)*.5f,(top-1)*.5f,0),new Vector3(right-left,top+1,2),terrain); }
        static GameObject Cube(string name,Transform root,Vector3 p,Vector3 scale,Material mat)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(blockPrefab,root);go.name=name;go.transform.localPosition=p;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=mat;return go;
        }
        static GameObject Instance(GameObject prefab,string name,Transform root,Vector3 p) { var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root);go.name=name;go.transform.localPosition=p;return go; }
        static Transform Point(string name,Transform root,Vector3 p) { var go=new GameObject(name);go.transform.SetParent(root,false);go.transform.localPosition=p;return go.transform; }
        static TextMesh Label(string name,Transform parent,Vector3 p,string text,float size)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=p;int layer=LayerMask.NameToLayer("MirrorWorldText");go.layer=layer<0?2:layer;
            var t=go.AddComponent<TextMesh>();t.text=text;t.characterSize=size;t.fontSize=64;t.color=new Color(.9f,.95f,1f);t.anchor=TextAnchor.UpperLeft;go.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;go.GetComponent<Renderer>().receiveShadows=false;return t;
        }
        static Material Mat(string name,Color color,bool transparent=false)
        {
            string path=Root+"/Art/Materials/Level01/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m==null) { m=new Material(Shader.Find("Universal Render Pipeline/Unlit"));m.name=name;AssetDatabase.CreateAsset(m,path); }
            m.SetColor("_BaseColor",color);
            if(transparent) { m.SetFloat("_Surface",1);m.SetFloat("_ZWrite",0);m.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=3000; }
            return m;
        }
        static void Ensure(string relative)
        {
            string current=Root;foreach(string part in relative.Split('/')) { string next=current+"/"+part;if(!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current,part);current=next; }
        }
    }
}
