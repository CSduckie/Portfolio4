using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class BatInteractionRangePlayTests
    {
        private GameSession session;
        private SideInteractor interactor;
        private BatController bat;
        private GameObject fixture;
        private Vector3 origin;
        private Keyboard keyboard;
        private Key[] requestedKeys = new Key[0];
        private int inputFrames;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            session.side.Teleport(new Vector3(1200, 0, 40));
            origin = SideInteractor.InteractionOrigin(session);
            interactor = session.sideInteractor;
            Assert.IsNotNull(interactor);
            interactor.enabled = false;
            bat = session.GetComponent<BatController>();
            if (bat == null) bat = session.gameObject.AddComponent<BatController>();
            bat.session = session; bat.showStrike = false; bat.strikeKey = Key.None; bat.enabled = true;
            fixture = new GameObject("BatInteractionRange_Fixture");
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.onBeforeUpdate += PushInput;
            InputSystem.onAfterUpdate += SelectKeyboard;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput;
            InputSystem.onAfterUpdate -= SelectKeyboard;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }

        private void PushInput()
        {
            if (keyboard != null && InputState.currentUpdateType == InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(requestedKeys));
        }

        private void SelectKeyboard()
        {
            if (keyboard != null && InputState.currentUpdateType == InputUpdateType.Dynamic)
            { keyboard.MakeCurrent(); inputFrames++; }
        }

        private IEnumerator PressE()
        {
            requestedKeys = new[] { Key.E };
            int end = inputFrames + 2;
            float deadline = Time.realtimeSinceStartup + 5;
            while (inputFrames < end && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, end);
            requestedKeys = new Key[0];
            end = inputFrames + 2;
            while (inputFrames < end && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, end);
        }

        private GameObject NewObject(string name, Vector3 offset, bool solid = false)
        {
            var go = solid ? GameObject.CreatePrimitive(PrimitiveType.Cube) : new GameObject(name);
            go.name = name; go.transform.SetParent(fixture.transform);
            go.transform.position = origin + offset;
            if (solid) go.transform.localScale = Vector3.one * .4f;
            return go;
        }

        private LockedDoor Door(string name)
        {
            var door = NewObject(name, new Vector3(20, 0, 0), true).AddComponent<LockedDoor>();
            door.session = session;
            return door;
        }

        private LevelSwitch Switch(string name, Vector3 offset)
        {
            var target = NewObject(name, offset).AddComponent<LevelSwitch>();
            target.session = session; target.ageMask = 6; target.interactionRadius = 1.8f;
            target.doors = new[] { Door(name + "_Door") };
            return target;
        }

        private HitSwitch BatSwitch(string name, Vector3 offset)
        {
            var target = NewObject(name, offset, true).AddComponent<HitSwitch>();
            target.session = session; target.doors = new[] { Door(name + "_Door") };
            return target;
        }

        [UnityTest] public IEnumerator RealEWithOwnedBatOperatesRemoteSwitchWithoutAnAimedAttack()
        {
            var target = BatSwitch("RemoteDiamond", Vector3.right * 4);
            interactor.targets = new SideInteractable[] { target };
            interactor.enabled = true;
            yield return PressE();
            Assert.IsFalse(target.IsOn, "The bat must first be acquired in the room.");
            session.State.Acquire(bat.itemId);
            Assert.AreSame(target, interactor.RefreshTarget());
            Assert.IsTrue(interactor.CurrentTargetUsesBatReach);
            StringAssert.Contains("Bat reach", interactor.Prompt);
            yield return PressE();
            Assert.IsTrue(target.IsOn); Assert.IsTrue(target.doors[0].IsOpen);
            Assert.AreEqual(0, bat.CooldownRemaining, "Passive reach does not require a G strike or attack cooldown.");
        }

        [UnityTest] public IEnumerator ClosestActionableMechanismWinsAndCompletedSwitchDoesNotMaskTheNextOne()
        {
            var near = Switch("NearSwitch", Vector3.left * 3);
            var far = Switch("FarSwitch", Vector3.left * 6);
            var diamond = BatSwitch("Diamond", Vector3.right * 4);
            interactor.targets = new SideInteractable[] { far, diamond, near };
            Assert.IsNull(interactor.RefreshTarget());
            session.State.Acquire(bat.itemId);
            Assert.AreSame(near, interactor.RefreshTarget());
            Assert.IsTrue(interactor.InteractNearest());
            Assert.IsTrue(near.IsOn); Assert.IsFalse(far.IsOn); Assert.IsFalse(diamond.IsOn);
            Assert.IsTrue(bat.TryStrike(origin + Vector3.up * 5));
            Assert.Greater(bat.CooldownRemaining, 0);
            Assert.AreSame(diamond, interactor.RefreshTarget());
            Assert.IsTrue(interactor.InteractNearest(), "E range enhancement remains available during G cooldown.");
            Assert.AreSame(far, interactor.RefreshTarget());
            Assert.IsTrue(interactor.InteractNearest());
            Assert.IsNull(interactor.RefreshTarget());
            yield return null;
        }

        [UnityTest] public IEnumerator WallsBlockExtendedReachAndBlockedNearerTargetsDoNotMaskVisibleTargets()
        {
            session.State.Acquire(bat.itemId);
            var near = BatSwitch("BlockedDiamond", Vector3.right * 3);
            var far = Switch("VisibleSwitch", Vector3.left * 5);
            var wall = NewObject("Wall", Vector3.right * 1.5f, true).GetComponent<Collider>();
            wall.transform.localScale = new Vector3(.1f, 2, 2);
            interactor.targets = new SideInteractable[] { near, far };
            Assert.IsFalse(near.TryInteract(session), "Calling the switch directly cannot bypass bat line of sight.");
            Assert.AreSame(far, interactor.RefreshTarget());
            wall.isTrigger = true;
            Assert.AreSame(near, interactor.RefreshTarget(), "Ordinary trigger zones do not block the bat's reach.");
            wall.isTrigger = false; wall.transform.position = origin;
            Assert.IsNull(interactor.RefreshTarget(), "An origin inside a wall cannot reach out through it.");
            Assert.IsFalse(interactor.InteractNearest());
            yield return null;
        }

        [UnityTest] public IEnumerator TotalRangeOwnershipAgeAndModeAreEnforcedWithoutShrinkingOrdinaryReach()
        {
            var target = Switch("RangeSwitch", Vector3.right * (bat.range + .2f));
            interactor.targets = new SideInteractable[] { target };
            session.State.Acquire(bat.itemId);
            Assert.IsNull(interactor.RefreshTarget(), "Bat range is a total radius, not an additive bonus.");
            target.transform.position = origin + Vector3.right * bat.range;
            Assert.AreSame(target, interactor.RefreshTarget());
            bat.enabled = false; Assert.IsNull(interactor.RefreshTarget());
            bat.enabled = true;
            session.State.Mode = WorldMode.Room; Assert.IsNull(interactor.RefreshTarget());
            session.State.Mode = WorldMode.Side;
            Assert.AreSame(target, interactor.RefreshTarget());
            Assert.IsTrue(session.State.TryGrow(LifeAge.Student, "bat_range_age_test"));
            Assert.IsNull(interactor.RefreshTarget(), "A retained bat must not extend adult reach.");
            target.interactionRadius = bat.range + 1;
            Assert.AreSame(target, interactor.RefreshTarget(), "The bat never shrinks a target's larger ordinary radius.");
            Assert.IsFalse(interactor.CurrentTargetUsesBatReach);
            yield return null;
        }

        [UnityTest] public IEnumerator DeliveredBatStopsExtendingReachAndLocalInteractionsRemainAvailable()
        {
            var far = Switch("FarSwitch", Vector3.right * 4);
            var near = Switch("NearSwitch", Vector3.left);
            interactor.targets = new SideInteractable[] { far };
            session.State.Acquire(bat.itemId);
            Assert.AreSame(far, interactor.RefreshTarget());
            Assert.IsTrue(session.State.Deliver(bat.itemId));
            Assert.IsNull(interactor.RefreshTarget());
            interactor.targets = new SideInteractable[] { far, near };
            Assert.AreSame(near, interactor.RefreshTarget());
            Assert.IsTrue(interactor.InteractNearest());
            Assert.IsTrue(near.IsOn); Assert.IsFalse(far.IsOn);
            yield return null;
        }

        [UnityTest] public IEnumerator BatDoesNotExtendNpcDeliveryOrOtherItemUseDistances()
        {
            session.State.Acquire(bat.itemId);
            session.State.Acquire("lighter");
            var grass = NewObject("Grass", Vector3.right * 3).AddComponent<BurnableGrass>();
            grass.session = session;
            var goal = NewObject("Delivery", Vector3.left * 3).AddComponent<StudentLevelGoal>();
            goal.session = session;
            interactor.targets = new SideInteractable[] { grass, goal };
            Assert.IsTrue(grass.CanInteract(session)); Assert.IsTrue(goal.CanInteract(session));
            Assert.IsNull(interactor.RefreshTarget());
            Assert.IsFalse(interactor.InteractNearest());
            Assert.IsFalse(grass.HasBurned); Assert.IsFalse(goal.IsComplete);
            yield return null;
        }
    }
}
