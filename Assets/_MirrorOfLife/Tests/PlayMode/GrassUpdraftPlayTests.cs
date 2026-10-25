using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class GrassUpdraftPlayTests
    {
        private GameSession session;
        private GameObject fixture, flames;
        private BurnableGrass grass;
        private Keyboard keyboard;
        private Key[] requestedKeys = new Key[0];
        private int inputFrames;
        private readonly Vector3 feet = new Vector3(0, .06f, 90);

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level2Test"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.room.enabled = false; session.side.enabled = false;
            session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            fixture = new GameObject("GrassUpdraft_TestFixture");
            fixture.transform.position = new Vector3(0, 0, 90);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(fixture.transform, false);
            floor.transform.localPosition = new Vector3(0, -.5f, 0);
            floor.transform.localScale = new Vector3(20, 1, 4);
            var pile = new GameObject("Grass"); pile.transform.SetParent(fixture.transform, false);
            var wind = new GameObject("UpdraftVolume", typeof(BoxCollider));
            wind.transform.SetParent(pile.transform, false);
            var volume = wind.GetComponent<BoxCollider>();
            volume.center = new Vector3(0, 4, 0); volume.size = new Vector3(4, 8, 2);
            grass = pile.AddComponent<BurnableGrass>();
            grass.session = session; grass.updraftVolume = volume;
            flames = new GameObject("FlameVisual"); flames.transform.SetParent(pile.transform, false);
            grass.burningVisuals = new[] { flames }; grass.ResetEffect();
            session.sideInteractor.targets = new SideInteractable[] { grass };
            session.side.Teleport(feet); Physics.SyncTransforms();
            for (int i = 0; i < 10 && !session.side.Grounded; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded);
            keyboard = InputSystem.AddDevice<Keyboard>();
            requestedKeys = new Key[0]; inputFrames = 0;
            InputSystem.onBeforeUpdate += PushInput; InputSystem.onAfterUpdate += SelectKeyboard;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput; InputSystem.onAfterUpdate -= SelectKeyboard;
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
        private IEnumerator Press(Key key)
        {
            requestedKeys = new[] { key }; int target = inputFrames + 2;
            float deadline = Time.realtimeSinceStartup + 5;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target);
            requestedKeys = new Key[0]; target = inputFrames + 2;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target);
        }
        private void Ignite()
        {
            session.State.Acquire("lighter");
            Assert.IsTrue(grass.TryInteract(session));
        }

        [UnityTest] public IEnumerator RealERequiresTheLighterAndIgnitesWithoutConsumingIt()
        {
            Assert.AreEqual(2, grass.ageMask);
            Assert.IsFalse(grass.TryInteract(session)); Assert.IsFalse(grass.IsBurning);
            Assert.IsFalse(flames.activeSelf);
            session.State.Acquire("lighter");
            session.sideInteractor.enabled = true;
            yield return Press(Key.E);
            Assert.IsTrue(grass.IsBurning); Assert.IsTrue(flames.activeSelf);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            float remaining = grass.RemainingSeconds;
            Assert.IsFalse(grass.TryInteract(session), "Repeated interaction must not renew an already burning pile.");
            Assert.AreEqual(remaining, grass.RemainingSeconds);
        }

        [UnityTest] public IEnumerator UpdraftLiftsTheStudentWithoutResettingJumpsAndStopsApplyingOutsideItsBox()
        {
            Assert.IsTrue(session.side.TryJump());
            for (int i = 0; i < 30; i++) session.side.Tick(0, false, .02f);
            Assert.AreEqual(1, session.side.Air.JumpsUsed);
            Ignite(); float before = session.side.transform.position.y;
            for (int i = 0; i < 20; i++) { grass.Tick(.02f); session.side.Tick(0, false, .02f); }
            Assert.Greater(session.side.transform.position.y, before + .5f);
            Assert.AreEqual(1, session.side.Air.JumpsUsed);
            Assert.IsTrue(grass.ContainsPlayer());
            session.side.Teleport(feet + new Vector3(5, 2, 0));
            Assert.IsFalse(grass.ContainsPlayer());
            grass.Tick(.02f); session.side.Tick(0, false, .02f);
            Assert.Less(session.side.VerticalSpeed, 0);
            Assert.IsTrue(grass.updraftVolume.isTrigger);
            Assert.IsTrue(grass.GetComponent<BoxCollider>().isTrigger);
            yield return null;
        }

        [UnityTest] public IEnumerator UpdraftUsesCharacterCollisionAndCannotPushTheStudentThroughACeiling()
        {
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.transform.SetParent(fixture.transform, false);
            roof.transform.localPosition = new Vector3(0, 3, 0);
            roof.transform.localScale = new Vector3(4, .2f, 3);
            Physics.SyncTransforms(); Ignite();
            for (int i = 0; i < 120; i++) { grass.Tick(.02f); session.side.Tick(0, false, .02f); }
            var actor = session.side.GetComponent<CharacterController>();
            Assert.LessOrEqual(actor.bounds.max.y, roof.GetComponent<Collider>().bounds.min.y + .08f);
            Assert.Greater(session.side.transform.position.y, feet.y + .5f);
            Assert.AreEqual(0, session.side.Air.JumpsUsed);
            yield return null;
        }

        [UnityTest] public IEnumerator ExpirationCooldownReuseAndResetNeverConsumeTheLighterOrCreateASolidWall()
        {
            grass.duration = .2f; grass.cooldown = .1f;
            Ignite(); grass.Tick(.25f);
            Assert.IsFalse(grass.IsBurning); Assert.AreEqual(0, grass.RemainingSeconds);
            Assert.AreEqual(.05f, grass.CooldownRemaining, .001f);
            Assert.IsFalse(flames.activeSelf); Assert.IsFalse(grass.TryInteract(session));
            grass.Tick(.1f); Assert.IsTrue(grass.TryInteract(session));
            grass.reusable = false; grass.Tick(.5f);
            Assert.IsFalse(grass.TryInteract(session));
            grass.ResetEffect();
            Assert.IsFalse(grass.HasBurned); Assert.AreEqual(0, grass.CooldownRemaining);
            Assert.IsFalse(flames.activeSelf); Assert.IsTrue(grass.updraftVolume.isTrigger);
            Assert.IsTrue(grass.GetComponent<BoxCollider>().isTrigger);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            Assert.IsTrue(grass.TryInteract(session));
            yield return null;
        }

        [UnityTest] public IEnumerator RoomReturnAndConsoleOperationFreezeRemainingTimeAndDoNotAddLift()
        {
            Ignite(); grass.Tick(.2f);
            session.CompleteTransition(WorldMode.Room);
            float remaining = grass.RemainingSeconds, velocity = session.side.VerticalSpeed;
            grass.Tick(5);
            Assert.AreEqual(remaining, grass.RemainingSeconds); Assert.AreEqual(velocity, session.side.VerticalSpeed);
            Assert.IsFalse(grass.TryInteract(session));
            session.CompleteTransition(WorldMode.Side);
            var console = session.studentConsole; Assert.IsNotNull(console);
            Assert.Greater(console.zones.Length, 0);
            var zone = console.zones[0]; var volume = zone.useVolume;
            Vector3 usePoint = volume.transform.TransformPoint(volume.center);
            usePoint.y = session.checkpoints.stageSpawns[(int)LifeAge.Student].position.y;
            session.side.Teleport(usePoint);
            for (int i = 0; i < 30 && !session.side.Grounded; i++) session.side.Tick(0, false, .02f);
            Assert.IsTrue(session.side.Grounded);
            session.State.Acquire("game_console"); Assert.IsTrue(console.TryBegin(zone));
            remaining = grass.RemainingSeconds; velocity = session.side.VerticalSpeed;
            grass.Tick(5);
            Assert.AreEqual(remaining, grass.RemainingSeconds); Assert.AreEqual(velocity, session.side.VerticalSpeed);
            console.ForceExit();
            yield return null;
        }

        [UnityTest] public IEnumerator EscapePausesAndResumesTheSameBurnTimer()
        {
            Ignite();
            yield return Press(Key.Escape); Assert.IsTrue(session.MenuOpen);
            float remaining = grass.RemainingSeconds, velocity = session.side.VerticalSpeed;
            grass.Tick(3); yield return null;
            Assert.AreEqual(remaining, grass.RemainingSeconds); Assert.AreEqual(velocity, session.side.VerticalSpeed);
            yield return Press(Key.Escape); Assert.IsFalse(session.MenuOpen);
            Assert.Less(grass.RemainingSeconds, remaining);
            Assert.IsTrue(grass.IsBurning);
        }
    }
}
