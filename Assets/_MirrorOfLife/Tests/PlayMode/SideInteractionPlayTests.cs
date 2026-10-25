using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace MirrorOfLife.Tests
{
    public sealed class SideInteractionPlayTests
    {
        private GameSession session;
        private SideInteractor interactor;
        private GameObject fixture;
        private Keyboard keyboard;
        private Key[] requestedKeys=new Key[0];
        private int inputFrames;
        private const float PlaneZ=70f;
        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene"); yield return null;
            session=Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            session.room.enabled=false; session.side.enabled=false;
            interactor=session.side.GetComponent<SideInteractor>();
            if(interactor==null) interactor=session.side.gameObject.AddComponent<SideInteractor>();
            interactor.session=session; interactor.enabled=false;
            session.State.Mode=WorldMode.Side; session.RestoreWorldView();
            session.side.Teleport(new Vector3(0,0.06f,PlaneZ));
            fixture=new GameObject("SideInteraction_TestFixture");
            keyboard=InputSystem.AddDevice<Keyboard>();
            InputSystem.onBeforeUpdate+=PushInput; InputSystem.onAfterUpdate+=SelectKeyboard;
            yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate-=PushInput; InputSystem.onAfterUpdate-=SelectKeyboard;
            if(keyboard!=null) InputSystem.RemoveDevice(keyboard);
            if(fixture!=null) Object.Destroy(fixture); yield return null;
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
            requestedKeys=new[]{key};
            int target=inputFrames+2; float deadline=Time.realtimeSinceStartup+5;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);
            requestedKeys=new Key[0]; target=inputFrames+2;
            while(inputFrames<target && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames,target);
        }
        private GameObject NewObject(string name,Vector3 position)
        {
            var go=new GameObject(name);go.transform.SetParent(fixture.transform);go.transform.position=position;return go;
        }
        private LockedDoor Door(string name,float x)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(fixture.transform);
            go.transform.position=new Vector3(x,1,PlaneZ);go.transform.localScale=new Vector3(0.25f,2,1);
            var door=go.AddComponent<LockedDoor>();door.session=session;Physics.SyncTransforms();return door;
        }
        private LevelSwitch Switch(string name,float x,params LockedDoor[] doors)
        {
            var go=NewObject(name,new Vector3(x,0.8f,PlaneZ));
            var target=go.AddComponent<LevelSwitch>();target.session=session;target.doors=doors;target.interactionRadius=1.5f;return target;
        }
        [UnityTest] public IEnumerator RealEOpensOnlyTheNearestSwitchLinkedDoorAndFDoesNotActivateIt()
        {
            var linked=Door("LinkedDoor",5);var unrelated=Door("UnrelatedDoor",8);
            var near=Switch("NearSwitch",0.7f,linked);var far=Switch("FarSwitch",5,unrelated);
            interactor.targets=new SideInteractable[]{far,near};interactor.enabled=true;
            yield return null;Assert.AreSame(near,interactor.CurrentTarget);
            yield return Press(Key.F);Assert.IsFalse(near.IsOn);Assert.IsFalse(linked.IsOpen);
            yield return Press(Key.E);
            Assert.IsTrue(near.IsOn);Assert.IsTrue(linked.IsOpen);Assert.IsFalse(linked.solidCollider.enabled);
            Assert.IsFalse(unrelated.IsOpen);Assert.IsFalse(far.IsOn);
            foreach(var renderer in linked.closedVisuals) Assert.IsFalse(renderer.enabled);
            Assert.IsFalse(near.TryInteract(session));Assert.IsFalse(near.ResetUnfinished(session));
            Assert.IsTrue(linked.IsOpen);
        }
        [UnityTest] public IEnumerator NearestInteractionRejectsOutOfRangeAndWrongModeOrAge()
        {
            var door=Door("Door",6);var target=Switch("Switch",3,door);
            interactor.targets=new SideInteractable[]{target};
            Assert.IsNull(interactor.RefreshTarget());Assert.IsFalse(interactor.InteractNearest());
            session.side.Teleport(new Vector3(2.5f,0.06f,PlaneZ));
            Assert.AreSame(target,interactor.RefreshTarget());
            session.State.Mode=WorldMode.Room;Assert.IsNull(interactor.RefreshTarget());Assert.IsFalse(target.TryInteract(session));
            session.State.Mode=WorldMode.Side;
            Assert.IsTrue(session.Advance(LifeAge.Child,"interaction-age-test"));
            session.side.Teleport(new Vector3(2.5f,0.06f,PlaneZ));
            Assert.IsFalse(target.TryInteract(session));Assert.IsFalse(door.IsOpen);yield return null;
        }
        [UnityTest] public IEnumerator ToggleCannotCloseADoorOverThePlayerAndChangesNoOtherDoor()
        {
            var first=Door("DoorOne",4);var second=Door("DoorTwo",7);
            var target=Switch("Toggle",0.5f,first,second);target.permanent=false;
            Assert.IsTrue(target.TryInteract(session));Assert.IsTrue(first.IsOpen);Assert.IsTrue(second.IsOpen);
            session.side.Teleport(new Vector3(4,0.06f,PlaneZ));Physics.SyncTransforms();
            Assert.IsFalse(target.TryInteract(session));Assert.IsTrue(target.IsOn);
            Assert.IsTrue(first.IsOpen);Assert.IsTrue(second.IsOpen,"The multi-door operation must be atomic.");
            session.side.Teleport(new Vector3(0,0.06f,PlaneZ));
            Assert.IsTrue(target.TryInteract(session));Assert.IsFalse(first.IsOpen);Assert.IsFalse(second.IsOpen);
            Assert.IsTrue(first.solidCollider.enabled);yield return null;
        }
        [UnityTest] public IEnumerator NpcDeliveryConsumesTheWandOnceAndCompletionStaysInChildAge()
        {
            var first=Switch("SwitchOne",0.5f,Door("DoorOne",4));
            var second=Switch("SwitchTwo",0.8f,Door("DoorTwo",7));
            var npc=NewObject("Npc",new Vector3(0.4f,0.8f,PlaneZ)).AddComponent<LevelGoal>();
            npc.session=session;npc.requiredSwitches=new[]{first,second};npc.goalId="fixture_child_level";
            Assert.IsFalse(npc.TryInteract(session));Assert.IsFalse(npc.IsComplete);
            Assert.IsTrue(session.State.Acquire("bubble_wand"));Assert.IsFalse(npc.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned,session.State.Item("bubble_wand"));
            Assert.IsTrue(first.TryInteract(session));Assert.IsFalse(npc.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned,session.State.Item("bubble_wand"));
            Assert.IsTrue(second.TryInteract(session));Assert.IsTrue(npc.TryInteract(session));
            Assert.AreEqual(ItemStatus.Delivered,session.State.Item("bubble_wand"));
            Assert.IsFalse(session.State.CanUse("bubble_wand"));Assert.IsFalse(npc.TryInteract(session));
            Assert.IsTrue(npc.IsComplete,"Completion and delivery commit together once both doors are open.");
            Assert.IsFalse(npc.TryComplete(session));
            Assert.IsTrue(npc.IsComplete);Assert.AreEqual(LifeAge.Child,session.State.Age);Assert.AreEqual(0,session.State.GrowthNodes.Count);
            session.checkpoints.ResetCurrentPuzzle();
            Assert.AreEqual(ItemStatus.Delivered,session.State.Item("bubble_wand"));Assert.IsTrue(npc.IsComplete);yield return null;
        }
        [UnityTest] public IEnumerator ConnectorRecordsTraversalWithoutTeleportOrGrowth()
        {
            var connector=NewObject("Connector",new Vector3(0,0.8f,PlaneZ)).AddComponent<LevelConnector>();
            connector.session=session;Vector3 before=session.side.transform.position;
            Assert.IsTrue(connector.Visit(session));Assert.IsTrue(connector.HasVisited);Assert.IsFalse(connector.Visit(session));
            Assert.Less(Vector3.Distance(before,session.side.transform.position),0.0001f);
            Assert.AreEqual(LifeAge.Child,session.State.Age);Assert.AreEqual(0,session.State.GrowthNodes.Count);yield return null;
        }
    }
}
