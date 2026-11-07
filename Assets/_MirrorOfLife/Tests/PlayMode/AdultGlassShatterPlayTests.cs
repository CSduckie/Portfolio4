using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
namespace MirrorOfLife.Tests
{
    // Formal Level03; measured fixture teleports, not a continuous route run.
    // E/R use real input. Gate-only setup disables plate Update, retaining the real hinge and colliders.
    public sealed class AdultGlassShatterPlayTests
    {
        GameSession session; AdultBreakableGlass left, right; LockedDoor gate;
        Keyboard keyboard; Key[] keys = new Key[0]; int frames; float oldCaptureDelta;
        [UnitySetUp] public IEnumerator Setup()
        {
            oldCaptureDelta = Time.captureDeltaTime; Time.captureDeltaTime = 1f / 60f; StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            session.side.enabled = session.room.enabled = false; session.checkpoints.interactor.enabled = false;
            foreach (var p in Object.FindObjectsByType<WeightedPressurePlate>(FindObjectsSortMode.None)) p.enabled = false;
            session.sideInteractor.enabled = session.enabled = true; session.CompleteTransition(WorldMode.Side);
            left = Named<AdultBreakableGlass>("UpperArch_LeftGlass"); right = Named<AdultBreakableGlass>("UpperArch_RightGlass");
            gate = Named<LockedDoor>("Door_B"); Assert.IsNotNull(gate.hingeMotion);
            var all = Object.FindObjectsByType<AdultBreakableGlass>(FindObjectsSortMode.None);
            Assert.AreEqual(7, all.Length); foreach (var g in all) { Assert.IsNotNull(g.shatterPrefab); Assert.IsNotNull(g.shatterOrigin); }
            Assert.IsTrue(session.State.CanUse("baseball_bat")); Assert.IsTrue(session.tuning.pauseSideWorldInRoom);
            keyboard = InputSystem.AddDevice<Keyboard>(); InputSystem.onBeforeUpdate += Push; InputSystem.onAfterUpdate += Select;
            Stand(left.transform.position.x - 1f); yield return Frames(30); // Normal Cinemachine follow settles before capture.
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= Push; InputSystem.onAfterUpdate -= Select;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            Time.captureDeltaTime = oldCaptureDelta; StageTransfer.Clear();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true; yield return null;
        }
        [UnityTest] public IEnumerator RealEGeneratesOneVisualOnlyBurstAndCapturesActualMidMotion()
        {
            yield return BreakLeft(); var burst = left.ActiveBurst;
            Assert.Greater(burst.FragmentCount, 1); Assert.AreEqual(1, Bursts().Length);
            Assert.AreEqual(0, burst.GetComponentsInChildren<Collider>(true).Length);
            Assert.AreEqual(0, burst.GetComponentsInChildren<Rigidbody>(true).Length);
            Assert.AreEqual(0, burst.GetComponentsInChildren<SideInteractable>(true).Length);
            var renderers = burst.GetComponentsInChildren<MeshRenderer>(true); Assert.AreEqual(burst.FragmentCount, renderers.Length);
            foreach (var r in renderers) { Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode); Assert.IsFalse(r.receiveShadows); }
            Assert.IsTrue(left.solidColliders.All(c => !c.enabled)); Assert.IsTrue(left.closedVisuals.All(r => !r.enabled));
            session.Notify(); left.RefreshFromState(); Assert.AreSame(burst, left.ActiveBurst);
            yield return Press(Key.E); Assert.AreSame(burst, left.ActiveBurst); Assert.AreEqual(1, Bursts().Length);
            yield return WaitElapsed(burst, .18f); Assert.Less(burst.Elapsed, .3f);
            Assert.AreEqual(WorldMode.Side, session.State.Mode); Assert.IsTrue(session.sideCamera.enabled);
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Documentation/Verification/AdultShatter_20261028/Play");
            Directory.CreateDirectory(folder); string path = Path.Combine(folder, "Shatter_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".png");
            ScreenCapture.CaptureScreenshot(path); // Real current game image, no forced camera/pose/focus or WaitForEndOfFrame.
            File.WriteAllText(path + ".json", "{\"frame\":" + Time.frameCount + ",\"elapsed\":" + burst.Elapsed.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ",\"mode\":\"Side\"}");
            yield return Frames(2); float deadline = Time.realtimeSinceStartup + 5f;
            while (!File.Exists(path) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(File.Exists(path), "The requested real mid-shatter capture must exist.");
            Assert.IsTrue(session.State.CanUse("baseball_bat")); Assert.IsFalse(left.TryInteract(session));
        }
        [UnityTest] public IEnumerator ClosedAndStillOpeningDoorBlockNearbyPaneWithoutSpawningFragments()
        {
            yield return BreakLeft(); Stand(gate.transform.position.x - 1.1f); yield return Frames(2);
            Assert.IsFalse(gate.IsOpen); Assert.IsTrue(gate.solidCollider.enabled);
            Vector3 origin = SideInteractor.InteractionOrigin(session);
            Assert.Less(Vector3.Distance(origin, right.InteractionPosition), right.interactionRadius);
            Assert.IsFalse(session.GetComponent<BatController>().CanReachInteraction(right, origin));
            int count = Bursts().Length; yield return Press(Key.E);
            Assert.IsFalse(right.IsBroken); Assert.IsTrue(right.ActiveBurst == null); Assert.AreEqual(count, Bursts().Length);
            Assert.IsTrue(gate.TrySetOpen(true, session)); Assert.IsTrue(gate.solidCollider.enabled);
            yield return Press(Key.E); Assert.IsFalse(gate.hingeMotion.IsFullyOpen); Assert.IsTrue(gate.solidCollider.enabled);
            Assert.IsFalse(right.IsBroken); Assert.IsTrue(right.ActiveBurst == null);
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!gate.hingeMotion.IsFullyOpen && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(gate.hingeMotion.IsFullyOpen, "fraction=" + gate.hingeMotion.OpenFraction.ToString("R") + " safety=" + gate.hingeMotion.IsSafetyBlocked + " requestedOpen=" + gate.IsOpen + " sideRunning=" + session.SideRunning); Assert.IsFalse(gate.solidCollider.enabled);
            Assert.AreSame(right, session.sideInteractor.RefreshTarget()); yield return Press(Key.E);
            Assert.IsTrue(right.IsBroken); Assert.IsTrue(right.ActiveBurst != null);
        }
        [UnityTest] public IEnumerator ReturningToRoomFreezesPoseScaleAndLifetimeThenResumesAndCleans()
        {
            yield return BreakLeft(); var burst = left.ActiveBurst; yield return WaitElapsed(burst, .15f);
            session.CompleteTransition(WorldMode.Room); Assert.IsFalse(session.SideRunning);
            var parts = burst.GetComponentsInChildren<MeshRenderer>().Select(r => r.transform).ToArray();
            var positions = parts.Select(t => t.position).ToArray(); var rotations = parts.Select(t => t.rotation).ToArray();
            var scales = parts.Select(t => t.localScale).ToArray(); float elapsed = burst.Elapsed;
            yield return new WaitForSecondsRealtime(.3f); Assert.IsTrue(burst != null); Assert.AreEqual(elapsed, burst.Elapsed);
            for (int i = 0; i < parts.Length; i++)
            { Assert.AreEqual(positions[i], parts[i].position); Assert.AreEqual(rotations[i], parts[i].rotation); Assert.AreEqual(scales[i], parts[i].localScale); }
            session.CompleteTransition(WorldMode.Side); yield return WaitElapsed(burst, elapsed + .1f);
            Assert.IsTrue(parts.Where((t, i) => t.position != positions[i]).Any(), "At least one real shard must move after resuming.");
            float deadline = Time.realtimeSinceStartup + burst.lifetime + 8f;
            while (burst != null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(burst == null); Assert.IsTrue(left.ActiveBurst == null); Assert.AreEqual(0, Bursts().Length);
            Assert.IsTrue(left.IsBroken); session.Notify(); yield return null; Assert.AreEqual(0, Bursts().Length);
        }
        [UnityTest] public IEnumerator PuzzleResetPreservesCompletionButRestorationDisableAndUnloadClearOldPieces()
        {
            yield return BreakLeft(); var first = left.ActiveBurst; yield return Press(Key.R);
            Assert.IsTrue(left.IsBroken, "Existing R preserves completed glass puzzles."); Assert.AreSame(first, left.ActiveBurst);
            session.Notify(); Assert.AreSame(first, left.ActiveBurst);
            Assert.IsTrue(session.State.CompletedPuzzles.Remove(left.puzzleId)); // Fixture simulates restoring an unfinished saved state, not R semantics.
            session.Notify(); yield return null; Assert.IsFalse(left.IsBroken); Assert.IsTrue(first == null); Assert.IsTrue(left.ActiveBurst == null);
            Assert.IsTrue(left.solidColliders.All(c => c.enabled)); Assert.IsTrue(left.closedVisuals.All(r => r.enabled));
            Stand(left.transform.position.x - 1f); yield return BreakLeft(); var second = left.ActiveBurst;
            Assert.AreNotSame(first, second); Assert.AreEqual(1, Bursts().Length);
            left.enabled = false; yield return null; Assert.IsTrue(second == null); Assert.AreEqual(0, Bursts().Length);
            left.enabled = true; yield return null; Assert.IsTrue(left.IsBroken); Assert.IsTrue(left.ActiveBurst == null);
            session.State.CompletedPuzzles.Remove(left.puzzleId); session.Notify(); yield return BreakLeft(); var last = left.ActiveBurst;
            StageTransfer.Clear(); yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            Assert.IsTrue(last == null); Assert.AreEqual(0, Bursts().Length);
        }
        T Named<T>(string name) where T : Component { return Object.FindObjectsByType<T>(FindObjectsSortMode.None).Single(x => x.name == name); }
        VisualShatterBurst[] Bursts() { return Object.FindObjectsByType<VisualShatterBurst>(FindObjectsInactive.Include, FindObjectsSortMode.None); }
        void Stand(float x)
        {
            session.side.Teleport(new Vector3(x, .06f, left.transform.position.z)); Physics.SyncTransforms();
            for (int i = 0; i < 150 && !session.side.Grounded; i++) session.side.Tick(0, false, .01f);
            Assert.IsTrue(session.side.Grounded, "The authored fixture station must physically support Jay.");
        }
        IEnumerator BreakLeft()
        {
            Assert.IsFalse(left.IsBroken); Assert.AreSame(left, session.sideInteractor.RefreshTarget()); yield return Press(Key.E);
            Assert.IsTrue(left.IsBroken); Assert.IsTrue(left.ActiveBurst != null);
        }
        IEnumerator WaitElapsed(VisualShatterBurst burst, float target)
        {
            float deadline = Time.realtimeSinceStartup + target + 8f;
            while (burst != null && burst.Elapsed < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(burst != null); Assert.GreaterOrEqual(burst.Elapsed, target);
        }
        void Push()
        { if (InputState.currentUpdateType == InputUpdateType.Dynamic && keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys)); }
        void Select()
        { if (InputState.currentUpdateType == InputUpdateType.Dynamic) { if (keyboard != null) keyboard.MakeCurrent(); frames++; } }
        IEnumerator Frames(int count)
        {
            int target = frames + count; float deadline = Time.realtimeSinceStartup + 8f;
            while (frames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(frames, target);
        }
        IEnumerator Press(params Key[] value) { keys = value; yield return Frames(2); keys = new Key[0]; yield return Frames(2); }
    }
}
