using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class ElderBookSceneAcceptanceTests
    {
        private GameSession session;
        private Keyboard keyboard;
        private Mouse pointer;
        private Vector2 pointerPosition;
        private ushort pointerButtons;
        private Key[] held = new Key[0];
        private int frames;
        private void Input()
        {
            if (InputState.currentUpdateType == InputUpdateType.Dynamic)
            {
                if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(held));
                if (pointer != null) InputSystem.QueueStateEvent(pointer, new MouseState { position = pointerPosition, buttons = pointerButtons });
            }
        }
        private void SelectKeyboard()
        {
            if (InputState.currentUpdateType == InputUpdateType.Dynamic && keyboard != null)
            { keyboard.MakeCurrent(); if (pointer != null) pointer.MakeCurrent(); frames++; }
        }
        private IEnumerator InputFrames(int count)
        {
            int until = frames + count;
            float deadline = Time.realtimeSinceStartup + 15;
            while (frames < until && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(frames, until); yield return null;
        }
        private IEnumerator KeyPress(Key key)
        {
            held = new[] { key }; yield return InputFrames(2);
            held = new Key[0]; yield return InputFrames(2);
        }
        [UnityTest]
        public IEnumerator RealLevelBookShowsFourScreenshotsAndOnlyClickedPassageOpens()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level04"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            var clue = Object.FindFirstObjectByType<ElderBookClue>();
            Assert.AreEqual(4, clue.pages.Length);
            Assert.IsTrue(clue.pages.All(p => p.screenshot != null));
            var routes = Object.FindObjectsByType<ElderHiddenRoute>(FindObjectsSortMode.None)
                .OrderBy(r => r.closedBlockers.Min(b => b.GetComponent<Collider>().bounds.center.x)).ToArray();
            Assert.AreEqual(4, routes.Length);
            keyboard = InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent();
            InputSystem.onBeforeUpdate += Input;
            InputSystem.onAfterUpdate += SelectKeyboard;
            session.room.enabled = false;
            // Only arrange the room view to test the real E interaction, not the walking route.
            var target = clue.GetComponent<Collider>().bounds.center;
            // The canonical room places this cabinet on the south wall; observe it from inside.
            var eye = target + new Vector3(0, .85f, 1.8f);
            var look = Quaternion.LookRotation(target - eye);
            session.room.AdoptViewPose(eye, look);
            AdultBookTestFlow.AimRoomView(session, eye, look);
            yield return InputFrames(2);
            var view = session.checkpoints.interactor.view;
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(view.transform.position, view.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(clue, hit.collider.GetComponentInParent<ElderBookClue>(), "The real E ray must hit the authored room book.");
            yield return KeyPress(Key.E);
            var reader = session.elderBookReader;
            Assert.IsNotNull(reader); Assert.IsTrue(reader.IsOpen);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsFalse(clue.IsRead, "Opening the book cannot reveal passages.");
            Assert.IsFalse(session.RoomInputActive);
            Assert.AreSame(clue.pages[0].screenshot, reader.PageImage.texture);
            Directory.CreateDirectory("Documentation/Verification/ElderScale_20261020");
            ScreenCapture.CaptureScreenshot("Documentation/Verification/ElderScale_20261020/05_Book_Open.png");
            yield return null; yield return null;
            for (int i = 1; i < 4; i++)
            {
                yield return KeyPress(Key.RightArrow);
                Assert.AreEqual(i, reader.PageIndex);
                Assert.AreSame(clue.pages[i].screenshot, reader.PageImage.texture);
                Assert.IsFalse(clue.IsRead);
            }
            yield return KeyPress(Key.E);
            Assert.IsTrue(clue.IsRead); Assert.IsFalse(reader.IsOpen);
            foreach (var route in routes)
            {
                Assert.IsTrue(route.IsDiscovered); Assert.IsFalse(route.IsRevealed);
                Assert.IsTrue(route.closedBlockers.All(b => b.activeInHierarchy));
            }
            session.CompleteTransition(WorldMode.Side);
            // Place the observer camera at the first passage for click and fade verification.
            // This test deliberately makes no full-route traversal claim.
            session.side.enabled = false;
            if (session.presentation.cameraRig != null) session.presentation.cameraRig.enabled = false;
            session.presentation.enabled = false;
            var brain = session.sideCamera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            if (brain != null) brain.enabled = false;
            var block = routes[0].closedBlockers[0];
            var center = block.GetComponent<Collider>().bounds.center;
            session.sideCamera.transform.SetPositionAndRotation(center + Vector3.back * 20, Quaternion.identity);
            session.sideCamera.orthographic = true; session.sideCamera.orthographicSize = 6;
            Physics.SyncTransforms(); yield return null;
            var screen = session.sideCamera.WorldToScreenPoint(center);
            pointer = InputSystem.AddDevice<Mouse>(); pointerPosition = screen; pointerButtons = 0;
            yield return InputFrames(2);
            pointerButtons = 1; yield return InputFrames(1);
            pointerButtons = 0;
            Assert.IsTrue(routes[0].IsFading, "The actual left mouse event must start this passage's fade.");
            Assert.IsTrue(block.activeInHierarchy);
            Assert.IsTrue(block.GetComponent<Collider>().enabled);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.IsFalse(routes[0].IsRevealed);
            ScreenCapture.CaptureScreenshot("Documentation/Verification/ElderScale_20261020/06_Passage_Fading.png");
            float deadline = Time.realtimeSinceStartup + 20;
            while (!routes[0].IsRevealed && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(routes[0].IsRevealed); Assert.IsFalse(block.activeInHierarchy);
            Assert.IsTrue(routes.Skip(1).All(r => !r.IsRevealed));
            ScreenCapture.CaptureScreenshot("Documentation/Verification/ElderScale_20261020/07_Passage_Open.png");
            yield return null; yield return null;
        }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= Input;
            InputSystem.onAfterUpdate -= SelectKeyboard;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (pointer != null) InputSystem.RemoveDevice(pointer);
            if (session != null && session.elderBookReader != null) session.elderBookReader.Close();
            StageTransfer.Clear(); Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }
    }
}
