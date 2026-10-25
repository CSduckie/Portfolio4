using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class ElderBookReaderPlayTests
    {
        private GameSession session;
        private RoomInteractor user;
        private ElderBookClue clue;
        private Texture2D[] pictures;
        private Keyboard keyboard;
        private Mouse pointer;
        private Vector2 pointerPosition;
        private ushort pointerButtons;
        private Key[] keys = new Key[0];
        private int inputFrames;

        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            session.side.enabled = session.room.enabled = false;
            typeof(GameSession).GetProperty("State").SetValue(session, new SessionState(LifeAge.Elder));
            session.CompleteTransition(WorldMode.Room);
            user = session.checkpoints.interactor; user.enabled = true;
            var book = new GameObject("ReaderTestBook", typeof(BoxCollider), typeof(LabInteractable), typeof(ElderBookClue));
            book.transform.position = new Vector3(1200, 1200, 1202);
            book.GetComponent<BoxCollider>().size = Vector3.one * .4f;
            var prop = book.GetComponent<LabInteractable>(); prop.session = session;
            prop.kind = InteractionKind.Inspect; prop.ageMask = 8;
            clue = book.GetComponent<ElderBookClue>(); clue.session = session;
            clue.clueId = "reader_test_clue"; clue.clueText = "Four remembered passages.";
            pictures = new Texture2D[4]; clue.pages = new ElderBookPage[4];
            for (int i = 0; i < pictures.Length; i++)
            {
                pictures[i] = new Texture2D(16 + i, 8);
                clue.pages[i] = new ElderBookPage { screenshot = pictures[i], title = "Passage " + (i + 1), caption = "Scene location " + (i + 1) };
            }
            Vector3 eye = new Vector3(1200, 1200, 1200);
            session.room.AdoptViewPose(eye, Quaternion.identity);
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.identity);
            Physics.SyncTransforms();
            keyboard = InputSystem.AddDevice<Keyboard>(); keys = new Key[0]; inputFrames = 0;
            pointer = null; pointerButtons = 0; pointerPosition = Vector2.zero;
            InputSystem.onBeforeUpdate += PushInput;
            InputSystem.onAfterUpdate += SelectKeyboard;
            yield return InputFrames(2);
        }

        private void PushInput()
        {
            if (InputState.currentUpdateType == InputUpdateType.Dynamic)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                if (pointer != null) InputSystem.QueueStateEvent(pointer, new MouseState { position = pointerPosition, buttons = pointerButtons });
            }
        }
        private void SelectKeyboard()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            keyboard.MakeCurrent(); inputFrames++;
            if (pointer != null) pointer.MakeCurrent();
        }
        private IEnumerator InputFrames(int count)
        {
            int expected = inputFrames + count;
            float deadline = Time.realtimeSinceStartup + 10;
            while (inputFrames < expected && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, expected);
            yield return null;
        }
        private IEnumerator Press(params Key[] pressed)
        {
            keys = pressed; yield return InputFrames(2);
            keys = new Key[0]; yield return InputFrames(2);
        }
        private IEnumerator Click(string button)
        {
            var target = session.elderBookReader.ReadingCanvas.transform.Find("OpenBook/" + button) as RectTransform;
            Assert.IsNotNull(target);
            pointerPosition = RectTransformUtility.WorldToScreenPoint(null, target.position);
            pointerButtons = 0; yield return InputFrames(2);
            pointerButtons = 1; yield return InputFrames(2);
            pointerButtons = 0; yield return InputFrames(2);
        }
        private IEnumerator OpenBook()
        {
            Assert.IsTrue(clue.TryRead(session));
            Assert.IsFalse(clue.IsRead);
            var reader = session.elderBookReader;
            Assert.IsTrue(reader.IsOpen);
            Assert.IsFalse(reader.FinishReading());
            float deadline = Time.realtimeSinceStartup + 5;
            while (!reader.IsReady && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(reader.IsReady); yield return null;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput; InputSystem.onAfterUpdate -= SelectKeyboard;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (pointer != null) InputSystem.RemoveDevice(pointer);
            if (session != null && session.elderBookReader != null) Object.Destroy(session.elderBookReader);
            if (clue != null) Object.Destroy(clue.gameObject);
            if (pictures != null) foreach (var picture in pictures) if (picture != null) Object.Destroy(picture);
            StageTransfer.Clear(); Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }

        [UnityTest] public IEnumerator ActualKeysShowOrderedSceneImagesAndOnlyLastPageConfirmationCompletesReading()
        {
            yield return OpenBook();
            var reader = session.elderBookReader;
            Assert.AreEqual(4, reader.PageCount);
            Assert.IsTrue(reader.ReadingCanvas.isActiveAndEnabled);
            Assert.AreSame(pictures[0], reader.PageImage.texture);
            Assert.IsFalse(reader.PreviousPage());
            yield return Press(Key.RightArrow);
            Assert.AreEqual(1, reader.PageIndex); Assert.AreSame(pictures[1], reader.PageImage.texture);
            yield return Press(Key.LeftArrow);
            Assert.AreEqual(0, reader.PageIndex); Assert.AreSame(pictures[0], reader.PageImage.texture);
            for (int i = 1; i < 4; i++)
            {
                yield return Press(Key.RightArrow);
                Assert.AreEqual(i, reader.PageIndex); Assert.AreSame(pictures[i], reader.PageImage.texture);
                Assert.IsFalse(clue.IsRead, "Turning to a page is not the final completion action.");
            }
            Assert.IsFalse(reader.NextPage());
            yield return Press(Key.E);
            Assert.IsTrue(clue.IsRead); Assert.IsFalse(reader.IsOpen);
            Assert.IsFalse(reader.ReadingCanvas.gameObject.activeInHierarchy);
            Assert.AreEqual(1, session.State.CompletedPuzzles.Count);
            Assert.AreEqual(clue.clueText, session.Message);
            Assert.IsTrue(session.RoomInputActive); Assert.IsTrue(user.enabled);
        }

        [UnityTest] public IEnumerator ModalBlocksWorldShortcutsAndEscapeClosesWithoutPausingOrCompleting()
        {
            int respawns = session.checkpoints.RespawnCount;
            Vector3 roomPosition = session.room.transform.position, sidePosition = session.side.transform.position;
            yield return OpenBook();
            var reader = session.elderBookReader;
            Assert.IsFalse(session.RoomInputActive); Assert.IsFalse(session.SideInputActive); Assert.IsFalse(session.SideRunning);
            Assert.IsFalse(user.enabled); Assert.IsTrue(Cursor.visible);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
            session.EnterSide(); Assert.IsFalse(session.IsTransitioning); Assert.AreEqual(WorldMode.Room, session.State.Mode);
            yield return Press(Key.R, Key.Backspace, Key.W);
            Assert.IsTrue(reader.IsOpen); Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
            Assert.AreEqual(roomPosition, session.room.transform.position); Assert.AreEqual(sidePosition, session.side.transform.position);
            yield return Press(Key.Escape);
            Assert.IsFalse(reader.IsOpen); Assert.IsFalse(session.MenuOpen); Assert.IsFalse(clue.IsRead);
            Assert.IsTrue(session.RoomInputActive); Assert.IsTrue(user.enabled);
            Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState); Assert.IsFalse(Cursor.visible);
            yield return OpenBook(); Assert.AreEqual(0, reader.PageIndex, "An unfinished book must reopen at its first page.");
        }

        [UnityTest] public IEnumerator DisablingSourceOrDestroyingBookAndReaderRestoresInteractorAndCursor()
        {
            yield return OpenBook();
            var reader = session.elderBookReader;
            clue.gameObject.SetActive(false); yield return null;
            Assert.IsFalse(reader.IsOpen); Assert.IsFalse(session.BookInputBlocked); Assert.IsTrue(user.enabled);
            Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState); Assert.IsFalse(clue.IsRead);
            clue.gameObject.SetActive(true); Physics.SyncTransforms();
            yield return OpenBook();
            Object.Destroy(reader); yield return null;
            Assert.IsNull(session.elderBookReader); Assert.IsTrue(user.enabled); Assert.IsTrue(session.RoomInputActive);
            Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState); Assert.IsFalse(clue.IsRead);
            yield return OpenBook();
            Object.Destroy(clue.gameObject); yield return null;
            Assert.IsFalse(session.elderBookReader.IsOpen); Assert.IsTrue(user.enabled);
            Assert.IsFalse(session.State.CompletedPuzzles.Contains("reader_test_clue"));
            Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState);
        }

        [UnityTest] public IEnumerator ActualPointerClicksTheVisiblePageButtonsAndFinalConfirmation()
        {
            pointer = InputSystem.AddDevice<Mouse>(); pointerButtons = 0;
            yield return OpenBook();
            var reader = session.elderBookReader;
            yield return Click("NextPage"); Assert.AreEqual(1, reader.PageIndex);
            yield return Click("PreviousPage"); Assert.AreEqual(0, reader.PageIndex);
            for (int i = 1; i < 4; i++) { yield return Click("NextPage"); Assert.AreEqual(i, reader.PageIndex); }
            Assert.IsFalse(clue.IsRead);
            yield return Click("NextPage"); Assert.IsFalse(reader.IsOpen); Assert.IsTrue(clue.IsRead);
        }

        [UnityTest] public IEnumerator CancelOnFinalPageStillDoesNotReadAndKeepsAnInitiallyDisabledInteractorDisabled()
        {
            user.enabled = false;
            yield return OpenBook();
            var reader = session.elderBookReader;
            for (int i = 1; i < 4; i++) { Assert.IsTrue(reader.NextPage()); yield return null; }
            Assert.IsTrue(reader.CanFinish);
            yield return Press(Key.Tab);
            Assert.IsFalse(clue.IsRead); Assert.IsFalse(reader.IsOpen); Assert.IsFalse(user.enabled);
            Assert.AreEqual(WorldMode.Room, session.State.Mode); Assert.IsFalse(session.IsTransitioning);
        }

        [Test] public void MissingScreenshotCannotOpenOrCreateProgress()
        {
            clue.pages[2].screenshot = null;
            Assert.IsFalse(clue.TryRead(session)); Assert.IsFalse(clue.IsRead);
            Assert.IsTrue(user.enabled); Assert.IsFalse(session.BookInputBlocked);
        }
    }
}
