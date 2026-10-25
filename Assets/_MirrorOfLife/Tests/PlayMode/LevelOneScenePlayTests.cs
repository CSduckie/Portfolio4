using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace MirrorOfLife.Tests
{
    public sealed class LevelOneScenePlayTests
    {
        private GameSession session;
        private LevelOneController level;
        private Keyboard keyboard;
        private Key[] requestedKeys=new Key[0];
        private int inputFrames;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene");yield return null;
            session=Object.FindFirstObjectByType<GameSession>();level=Object.FindFirstObjectByType<LevelOneController>();
            Assert.IsNotNull(session);Assert.IsNotNull(level);session.room.enabled=false;session.side.enabled=false;
            keyboard=InputSystem.AddDevice<Keyboard>();requestedKeys=new Key[0];inputFrames=0;
            InputSystem.onBeforeUpdate+=PushInput;InputSystem.onAfterUpdate+=SelectKeyboard;yield return null;
        }
        [UnityTest] public IEnumerator DefaultSceneWiresChildOnlyRouteIndependentDoorsNpcAndRoomItems()
        {
            Assert.AreEqual(LifeAge.Child,session.State.Age);Assert.AreEqual(0,session.Profile.AllowedJumps);
            Assert.Less(Vector3.Distance(session.side.transform.position,level.spawn.position),0.05f);
            foreach(var legacy in level.legacyStages) Assert.IsFalse(legacy.activeInHierarchy);
            Assert.IsFalse(level.GetComponentsInChildren<ProgressMarker>(true).Any(m=>m.kind==MarkerKind.Grow));
            var switches=level.GetComponentsInChildren<LevelSwitch>();var doors=level.GetComponentsInChildren<LockedDoor>();
            Assert.AreEqual(2,switches.Length);Assert.AreEqual(2,doors.Length);
            Assert.AreEqual(2,switches.SelectMany(s=>s.doors).Distinct().Count());
            foreach(var target in switches)
            {
                Assert.AreEqual(1,target.ageMask);Assert.AreEqual(1,target.doors.Length);Assert.Contains(target.doors[0],doors);
                Assert.IsFalse(target.IsOn);Assert.IsFalse(target.doors[0].IsOpen);
            }
            var npc=level.GetComponentInChildren<LevelGoal>();Assert.IsNotNull(npc);Assert.AreEqual("bubble_wand",npc.itemId);
            CollectionAssert.AreEquivalent(switches,npc.requiredSwitches);
            Assert.IsNotNull(session.bubbles);Assert.IsNotNull(session.bubbles.bubblePrefab);Assert.IsNotNull(session.bubbles.tuning);
            Assert.IsNotNull(session.sideInteractor);
            CollectionAssert.AreEquivalent(level.GetComponentsInChildren<SideInteractable>(),session.sideInteractor.targets);
            var blocks=session.projection.blocks;Assert.AreEqual(5,blocks.Length);
            Assert.AreEqual(2,blocks.Count(b=>b.GetComponent<BoxCollider>()!=null));
            Assert.AreEqual(3,blocks.Count(b=>b.GetComponent<MeshCollider>()!=null));
            Assert.IsTrue(blocks.All(b=>b.gameObject.activeInHierarchy && b.transform.parent.name=="Level01Items"));
            Assert.AreEqual(5,Object.FindObjectsByType<CarryableBlock>(FindObjectsSortMode.None).Length,
                "Only the five Level 01 supply blocks may remain interactable; the old long bar stays hidden.");
            foreach(var square in blocks.Where(b=>b.GetComponent<BoxCollider>()!=null))
                Assert.AreEqual(square.transform.lossyScale.x,square.transform.lossyScale.y,0.001f,"Square blocks must have a square frontal outline.");
            Assert.AreEqual(blocks.Length,blocks.Select(b=>b.blockId).Distinct().Count());
            Assert.IsTrue(blocks.All(b=>!string.IsNullOrEmpty(b.blockId)));
            var wand=Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None).Where(p=>p.kind==InteractionKind.Acquire && p.itemId=="bubble_wand").ToArray();
            Assert.AreEqual(1,wand.Length);Assert.AreEqual(ItemStatus.Available,session.State.Item("bubble_wand"));
            foreach(var renderer in level.GetComponentsInChildren<Renderer>())
            {
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off,renderer.shadowCastingMode);Assert.IsFalse(renderer.receiveShadows);
            }
            yield return null;
        }

        [UnityTest] public IEnumerator UnitSupplyMatchesOneMetreConstructionSocketsAndChildWalkingLimit()
        {
            Assert.AreEqual("GameTuning_Level01",session.tuning.name,"The level uses its own settings asset.");
            Assert.AreEqual("Age_Child_Level01",session.Profile.name);
            Assert.AreEqual(45,session.Profile.maxSlope,.001f);Assert.AreEqual(0,session.Profile.AllowedJumps);
            foreach(var block in session.projection.blocks)
            {
                Assert.Less(Vector3.Distance(Vector3.one*.3375f,block.transform.localScale),.001f);
                var mesh=block.GetComponent<MeshFilter>().sharedMesh;Assert.IsNotNull(mesh);
                Assert.Less(Vector3.Distance(Vector3.one,mesh.bounds.size),.001f,
                    "Square and wedge use a unit mesh scaled to a compact .3375m room piece.");
            }
#if UNITY_EDITOR
            foreach(string shape in new[]{"Cube","Ramp"})
            {
                var asset=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_MirrorOfLife/Prefabs/Items/PF_BuildingBlock_"+shape+".prefab");
                Assert.IsNotNull(asset);Assert.Less(Vector3.Distance(Vector3.one*.3375f,asset.transform.localScale),.001f);
            }
#endif
            Assert.AreEqual(80f/27f,session.presentation.projectionWorldScale,.0001f);
            float originalAspect=session.sideCamera.aspect;
            try
            {
                session.sideCamera.aspect=16f/9f;session.presentation.SyncMirrorView();
                Assert.AreEqual(5.6f,session.sideCamera.orthographicSize,.003f,"At 16:9 the default view must return to its original zoom.");
            }
            finally { session.sideCamera.aspect=originalAspect;session.presentation.SyncMirrorView(); }
            var slots=new[]{"Section_01/Notch_01","Section_01/Notch_02","Section_02/StairBase",
                "Section_02/StairSupport_01","Section_02/StairSupport_02"};
            foreach(string path in slots)
            {
                var slot=level.transform.Find(path);Assert.IsNotNull(slot,path);
                Assert.AreEqual(1,slot.GetComponent<Collider>().bounds.size.x,.001f,path+" must fit one unit construction piece.");
            }
            var comparisons=new[]{
                new[]{"Section_01/Notch_01","Section_01/Middle_02"},
                new[]{"Section_01/Notch_02","Section_01/Step_04"},
                new[]{"Section_02/StairBase","Section_02/StairSupport_01"},
                new[]{"Section_02/StairSupport_01","Section_02/StairSupport_02"},
                new[]{"Section_02/StairSupport_02","Section_02/SchoolPlatform"}
            };
            foreach(var pair in comparisons)
            {
                float lower=level.transform.Find(pair[0]).GetComponent<Collider>().bounds.max.y;
                float upper=level.transform.Find(pair[1]).GetComponent<Collider>().bounds.max.y;
                Assert.AreEqual(1,upper-lower,.001f,"A 1m triangle must meet the next platform without stretching: "+pair[0]);
            }
            yield return null;
        }

        [UnityTest] public IEnumerator ChildWalksAcrossTheSectionSeamContinuouslyWithoutJumpOrTeleport()
        {
            var connector=level.GetComponentInChildren<LevelConnector>();Assert.IsNotNull(connector);
            var walk=level.transform.Find("ContinuousConnector/WalkThrough");Assert.IsNotNull(walk);
            var floor=walk.GetComponent<Collider>();Physics.SyncTransforms();Bounds bounds=floor.bounds;
            session.EnterSide();float deadline=Time.realtimeSinceStartup+10;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.AreEqual(WorldMode.Side,session.State.Mode);Assert.IsFalse(session.IsTransitioning);
            session.side.Teleport(new Vector3(bounds.min.x-0.2f,bounds.max.y+0.06f,bounds.center.z));
            int respawns=session.checkpoints.RespawnCount;float priorX=session.side.transform.position.x;
            for(int i=0;i<150 && session.side.transform.position.x<bounds.max.x+0.5f;i++)
            {
                session.side.Tick(1,false,0.02f);float x=session.side.transform.position.x;
                Assert.GreaterOrEqual(x,priorX-0.002f);
                Assert.Less(x-priorX,session.Profile.moveSpeed*0.02f+0.02f,"No transfer may teleport the actor.");
                Assert.Less(Mathf.Abs(session.side.transform.position.y-bounds.max.y),0.12f);
                Assert.AreEqual(0,session.side.Air.JumpsUsed);priorX=x;yield return null;
            }
            Assert.Greater(session.side.transform.position.x,bounds.max.x+0.4f);
            Assert.IsTrue(connector.HasVisited);Assert.AreEqual(respawns,session.checkpoints.RespawnCount);
            Assert.AreEqual(LifeAge.Child,session.State.Age);Assert.AreEqual(0,session.State.GrowthNodes.Count);
        }

        [UnityTearDown] public IEnumerator CleanupInput()
        {
            InputSystem.onBeforeUpdate-=PushInput;InputSystem.onAfterUpdate-=SelectKeyboard;
            if(keyboard!=null) InputSystem.RemoveDevice(keyboard);keyboard=null;yield return null;
        }
        private void PushInput()
        {
            if(keyboard!=null && InputState.currentUpdateType==InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(requestedKeys));
        }
        private void SelectKeyboard()
        {
            if(keyboard!=null && InputState.currentUpdateType==InputUpdateType.Dynamic) {keyboard.MakeCurrent();inputFrames++;}
        }
        private IEnumerator Press(Key key)
        {
            requestedKeys=new[]{key};int target=inputFrames+2;float deadline=Time.realtimeSinceStartup+5;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);requestedKeys=new Key[0];target=inputFrames+2;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);
        }
        private IEnumerator WaitForCrossing()
        {
            float deadline=Time.realtimeSinceStartup+10;
            while(session.IsTransitioning && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.IsFalse(session.IsTransitioning);
        }
        [UnityTest] public IEnumerator RealRoomPickupAndNpcDeliveryControlWhetherFCanCreateABubble()
        {
            var bubbles=session.bubbles;Assert.IsNotNull(bubbles);
            var wand=Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(p=>p.kind==InteractionKind.Acquire && p.itemId=="bubble_wand");
            var pickupCollider=wand.GetComponent<Collider>();Assert.IsNotNull(pickupCollider);
            Assert.AreEqual(ItemStatus.Available,session.State.Item("bubble_wand"));
            Assert.IsTrue(wand.visual.enabled);Assert.IsTrue(pickupCollider.enabled);
            session.EnterSide();yield return WaitForCrossing();
            yield return Press(Key.F);
            Assert.IsFalse(session.State.CanUse("bubble_wand"));Assert.IsNull(bubbles.ActiveBubble);
            session.EnterRoom();yield return WaitForCrossing();
            Vector3 target=pickupCollider.bounds.center;
            Vector3 eye=new Vector3(target.x,session.room.view.position.y,target.z-1.2f);
            session.room.AdoptViewPose(eye,Quaternion.LookRotation(target-eye,Vector3.up));
            session.room.view.LookAt(target);session.presentation.cameraRig.SyncRoomView(true);
            Physics.SyncTransforms();yield return null;yield return null;
            // The authored room stores the wand behind the paired toy-cabinet doors.
            // Open them through the same raycast and E input used by the player.
            var roomView=session.checkpoints.interactor.view.transform;
            RaycastHit cupboardHit;
            Assert.IsTrue(Physics.Raycast(roomView.position,roomView.forward,out cupboardHit,
                session.tuning.interactionDistance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore));
            var cupboard=cupboardHit.collider.GetComponentInParent<AnimatedRoomFurniture>();
            Assert.IsNotNull(cupboard,"The closed toy cupboard must block the stored wand.");
            Assert.IsTrue(cupboard.doorRole==ChildhoodCabinetDoor.ToyCabinetLeft ||
                cupboard.doorRole==ChildhoodCabinetDoor.ToyCabinetRight);
            Assert.IsNotNull(cupboard.pairedDoor);Assert.IsFalse(cupboard.IsOpen);
            yield return Press(Key.E);
            Assert.IsTrue(cupboard.IsOpen);Assert.IsTrue(cupboard.pairedDoor.IsOpen);
            Assert.AreEqual(ItemStatus.Available,session.State.Item("bubble_wand"));
            yield return new WaitForSeconds(1.2f);
            // The wand is inside the small coral box, so approach and open its front flap.
            var boxFlap=Object.FindObjectsByType<AnimatedRoomFurniture>(FindObjectsSortMode.None)
                .Single(value=>value.displayName=="泡泡棒盒前盖");
            eye.z=target.z-.75f;
            session.room.AdoptViewPose(eye,Quaternion.identity);
            var flapCollider=boxFlap.GetComponentInChildren<Collider>();Assert.IsNotNull(flapCollider);
            session.room.view.LookAt(flapCollider.bounds.center);
            session.presentation.cameraRig.SyncRoomView(true);
            Physics.SyncTransforms();yield return null;yield return null;
            StringAssert.Contains(boxFlap.displayName,session.checkpoints.interactor.Prompt);
            yield return Press(Key.E);Assert.IsTrue(boxFlap.IsOpen);
            float cupboardDeadline=Time.realtimeSinceStartup+5f;
            bool wandVisible=false;
            string lastPickupHit="none";
            while(Time.realtimeSinceStartup<cupboardDeadline)
            {
                session.room.view.LookAt(pickupCollider.bounds.center);
                session.presentation.cameraRig.SyncRoomView(true);
                Physics.SyncTransforms();yield return null;
                RaycastHit pickupHit;
                wandVisible=Physics.Raycast(roomView.position,roomView.forward,out pickupHit,
                    session.tuning.interactionDistance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                    pickupHit.collider.GetComponentInParent<LabInteractable>()==wand;
                lastPickupHit=pickupHit.collider!=null ? pickupHit.collider.name+" at "+pickupHit.point : "none";
                if(wandVisible) break;
            }
            Assert.IsTrue(wandVisible,"Opening the toy cupboard must expose the wand to the room raycast. Last hit: "+lastPickupHit);
            yield return null;yield return null;
            StringAssert.Contains(wand.displayName,session.checkpoints.interactor.Prompt);
            yield return Press(Key.E);
            Assert.AreEqual(ItemStatus.Owned,session.State.Item("bubble_wand"));
            Assert.IsTrue(session.State.CanUse("bubble_wand"));
            Assert.IsFalse(session.checkpoints.interactor.IsHolding,"The wand belongs to inventory rather than the building-block hand.");
            Assert.IsFalse(wand.visual.enabled);Assert.IsFalse(pickupCollider.enabled);
            Assert.IsTrue(wand.GetComponentsInChildren<Renderer>(true).All(r=>!r.enabled),"Picking up the wand must hide its handle and ring together.");
            yield return Press(Key.F);Assert.IsNull(bubbles.ActiveBubble,"F can only use the inventory item in the 2D world.");
            session.EnterSide();yield return WaitForCrossing();
            yield return Press(Key.F);Assert.IsTrue(bubbles.IsCarrying);Assert.IsNotNull(bubbles.ActiveBubble);
            var npc=level.GetComponentInChildren<LevelGoal>();Assert.IsNotNull(npc);
            // Isolate the existing wand/bubble lifecycle without leaving its scene midway.
            // Production scene transfer is exercised separately through the authored NPC.
            Assert.IsTrue(npc.advanceToStudent); Assert.AreEqual("Level02", npc.nextSceneName);
            npc.advanceToStudent=false; npc.nextSceneName="";
            foreach(var targetSwitch in npc.requiredSwitches) Assert.IsTrue(targetSwitch.TryInteract(session));
            var actor=session.side.GetComponent<CharacterController>();
            session.side.Teleport(npc.InteractionPosition-Vector3.up*actor.center.y+Vector3.left*0.8f);
            yield return Press(Key.F);
            Assert.IsFalse(bubbles.IsCarrying,"Teleport clears the old bubble; the four-second wand cooldown must still prevent immediate reuse.");
            Assert.IsTrue(bubbles.IsOnCooldown);Assert.IsNull(bubbles.ActiveBubble);
            // Advance only the wand gameplay clock so this interaction test does not wait in real time.
            bubbles.TickCooldown(bubbles.CooldownRemaining);
            yield return Press(Key.F);Assert.IsTrue(bubbles.IsCarrying);
            var carried=bubbles.ActiveBubble;
            yield return null;Assert.AreSame(npc,session.sideInteractor.RefreshTarget());
            yield return Press(Key.E);
            Assert.AreEqual(ItemStatus.Delivered,session.State.Item("bubble_wand"));
            Assert.IsTrue(npc.IsComplete,"The real NPC delivery must complete the child level once both linked doors are open.");
            Assert.IsFalse(session.State.CanUse("bubble_wand"));Assert.IsFalse(bubbles.IsCarrying);
            Assert.IsNull(bubbles.ActiveBubble);Assert.IsTrue(carried==null || !carried.IsAlive);
            yield return Press(Key.F);Assert.IsNull(bubbles.ActiveBubble);
            Assert.AreEqual(LifeAge.Child,session.State.Age);
            session.checkpoints.ResetCurrentPuzzle();
            Assert.AreEqual(ItemStatus.Delivered,session.State.Item("bubble_wand"));
            Assert.IsTrue(npc.IsComplete,"The real NPC delivery must complete the child level once both linked doors are open.");
            session.EnterRoom();yield return WaitForCrossing();
            Assert.IsFalse(wand.visual.enabled);Assert.IsFalse(pickupCollider.enabled);
            Assert.IsTrue(wand.GetComponentsInChildren<Renderer>(true).All(r=>!r.enabled),"Picking up the wand must hide its handle and ring together.");
        }
    }
}
