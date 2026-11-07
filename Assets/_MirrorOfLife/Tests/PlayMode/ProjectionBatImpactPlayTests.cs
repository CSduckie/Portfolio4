using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class ProjectionBatImpactPlayTests
    {
        private GameSession session;
        private BatController bat;
        private AdultBatSwingVisual swing;
        private GameObject fixture;
        private AdultBreakableGlass glass;
        private readonly List<InputDevice> disabledDevices = new List<InputDevice>();
        private readonly Vector3 feet = new Vector3(1200, 0, 40);

        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            foreach (var device in InputSystem.devices.ToArray())
                if (device.enabled && (device is Keyboard || device is Mouse || device is Gamepad))
                { disabledDevices.Add(device); InputSystem.DisableDevice(device); }
            yield return SceneManager.LoadSceneAsync("Level3WallProjectionTestScene");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.sideInteractor.enabled = session.checkpoints.interactor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            session.State.Acquire("baseball_bat");
            session.side.Teleport(feet);
            bat = session.GetComponent<BatController>();
            Assert.IsTrue(bat.synchronizeHitsWithSwing, "The authored Projection03 scene must opt into timed strikes.");
            bat.strikeKey = Key.None;
            swing = session.side.GetComponent<AdultBatSwingVisual>();
            Assert.IsNotNull(swing);
            swing.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            fixture = new GameObject("ProjectionImpact_TestFixture");
            Cube("Ground", feet + Vector3.down * .1f, new Vector3(12, .2f, 6));
            glass = MakeGlass("Pane", feet + new Vector3(2, .8f, 0));
            session.checkpoints.SetCheckpoint(feet + Vector3.up * .04f, "projection_impact_fixture");
            Physics.SyncTransforms();
            session.side.Tick(0, false, 0);
            yield return null;
            yield return null;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (session != null)
            {
                typeof(GameSession).GetProperty("MenuOpen").SetValue(session, false);
                typeof(GameSession).GetProperty("IsChangingScene").SetValue(session, false);
            }
            if (fixture != null) Object.Destroy(fixture);
            foreach (var device in disabledDevices) if (device.added) InputSystem.EnableDevice(device);
            disabledDevices.Clear();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            StageTransfer.Clear();
            yield return null;
        }

        private GameObject Cube(string name, Vector3 point, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(fixture.transform);
            go.transform.position = point; go.transform.localScale = scale;
            return go;
        }
        private AdultBreakableGlass MakeGlass(string name, Vector3 point)
        {
            var go = Cube(name, point, new Vector3(.2f, 1.3f, 1));
            var pane = go.AddComponent<AdultBreakableGlass>();
            pane.session = session; pane.puzzleId = "impact_" + name; pane.interactionRadius = 3;
            return pane;
        }
        private float ContactTime { get { return swing.ImpactSeconds; } }
        private IEnumerator FinishSwing()
        {
            float deadline = Time.realtimeSinceStartup + 5;
            while ((swing.IsSwinging || bat.HasPendingSwingImpact) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(swing.IsSwinging);
            Assert.IsFalse(bat.HasPendingSwingImpact);
            yield return null; // Bat clears its busy reference in LateUpdate after visual recovery.
            bat.Tick(bat.cooldown + .1f);
        }

        [UnityTest] public IEnumerator EWaitsForVisibleContactPausesAndRejectsRepeatedInputs()
        {
            int played = swing.PlayedSwingCount;
            Assert.IsTrue(glass.TryInteract(session));
            Assert.IsTrue(bat.HasPendingSwingImpact);
            Assert.IsFalse(glass.IsBroken);
            Assert.IsTrue(glass.solidColliders.All(value => value.enabled));
            Assert.IsFalse(glass.TryInteract(session));
            Assert.IsFalse(bat.TryStrike(glass.InteractionPosition));
            bat.ShowInteractionReach(glass);
            Assert.AreEqual(played + 1, swing.PlayedSwingCount, "One E action must not restart its swing.");

            typeof(GameSession).GetProperty("MenuOpen").SetValue(session, true);
            yield return null;
            float elapsed = swing.SwingElapsed;
            yield return new WaitForSecondsRealtime(.18f);
            Assert.AreEqual(elapsed, swing.SwingElapsed, .001f);
            Assert.IsFalse(glass.IsBroken);
            typeof(GameSession).GetProperty("MenuOpen").SetValue(session, false);

            int windupFrames = 0;
            float deadline = Time.realtimeSinceStartup + 4;
            while (!glass.IsBroken && Time.realtimeSinceStartup < deadline)
            {
                if (swing.SwingElapsed < ContactTime - .02f)
                { Assert.IsTrue(glass.closedVisuals.All(value => value.enabled)); windupFrames++; }
                yield return null;
            }
            Assert.Greater(windupFrames, 0);
            Assert.IsTrue(glass.IsBroken);
            Assert.GreaterOrEqual(swing.SwingElapsed + .001f, ContactTime);
            Assert.IsFalse(glass.solidColliders.Any(value => value.enabled));
            Assert.AreEqual(played + 1, swing.PlayedSwingCount);
            Assert.IsTrue(session.State.CanUse("baseball_bat"));
            Assert.IsFalse(glass.TryInteract(session));
            yield return FinishSwing();
        }

        [UnityTest] public IEnumerator PendingHitRechecksAChangedWallAndTargetRange()
        {
            Assert.IsTrue(glass.TryInteract(session));
            var wall = Cube("NewWall", feet + new Vector3(1, .8f, 0), new Vector3(.25f, 2, 2));
            Physics.SyncTransforms();
            yield return FinishSwing();
            Assert.IsFalse(glass.IsBroken, "An obstacle appearing during windup must block the hit.");
            Object.Destroy(wall); yield return null;
            Assert.IsTrue(glass.TryInteract(session));
            glass.transform.position += Vector3.right * 20;
            Physics.SyncTransforms();
            yield return FinishSwing();
            Assert.IsFalse(glass.IsBroken, "A target that left reach must not break remotely.");
        }

        [UnityTest] public IEnumerator RoomSceneChangeRespawnAndLostItemCancelPendingImpact()
        {
            foreach (var interruption in new[] { "room", "scene", "respawn", "item" })
            {
                session.side.Teleport(feet);
                session.CompleteTransition(WorldMode.Side);
                session.State.Acquire("baseball_bat");
                Physics.SyncTransforms(); yield return null;
                Assert.IsTrue(glass.TryInteract(session), interruption);
                if (interruption == "room") session.CompleteTransition(WorldMode.Room);
                if (interruption == "scene") typeof(GameSession).GetProperty("IsChangingScene").SetValue(session, true);
                if (interruption == "respawn")
                {
                    int before = session.checkpoints.RespawnCount;
                    session.checkpoints.Respawn("Impact cancellation test");
                    Assert.AreEqual(before + 1, session.checkpoints.RespawnCount);
                }
                if (interruption == "item") { session.State.ReturnToWorld("baseball_bat"); session.Notify(); }
                yield return null; yield return null;
                Assert.IsFalse(bat.HasPendingSwingImpact, interruption);
                Assert.IsFalse(glass.IsBroken, interruption);
                typeof(GameSession).GetProperty("IsChangingScene").SetValue(session, false);
                session.CompleteTransition(WorldMode.Side);
                session.State.Acquire("baseball_bat");
                yield return FinishSwing();
                Assert.IsFalse(glass.IsBroken, "Cancelled hits must not resume after returning: " + interruption);
            }
        }

        [UnityTest] public IEnumerator AimedStrikeBreaksOnlyNearestPaneAtContactAndSolidWallWins()
        {
            var behind = MakeGlass("Behind", feet + new Vector3(4, .8f, 0));
            Physics.SyncTransforms();
            Assert.IsTrue(bat.TryStrike(behind.InteractionPosition));
            Assert.IsFalse(glass.IsBroken); Assert.IsFalse(behind.IsBroken);
            yield return FinishSwing();
            Assert.IsTrue(glass.IsBroken); Assert.IsFalse(behind.IsBroken);
            Assert.AreEqual(glass.solidColliders[0], bat.LastHit);

            var wall = Cube("Wall", feet + new Vector3(3, .8f, 0), new Vector3(.2f, 2, 2));
            Physics.SyncTransforms();
            Assert.IsTrue(bat.TryStrike(behind.InteractionPosition));
            yield return FinishSwing();
            Assert.IsFalse(behind.IsBroken);
            Assert.AreEqual(wall.GetComponent<Collider>(), bat.LastHit);
        }
    }
}
