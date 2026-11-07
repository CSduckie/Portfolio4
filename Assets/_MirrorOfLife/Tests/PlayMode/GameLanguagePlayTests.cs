using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MirrorOfLife.Tests
{
    public sealed class GameLanguagePlayTests
    {
        private Keyboard keyboard;
        private bool pressed;
        private float originalTimeScale;
        private GameObject hiddenFixture;
        [UnitySetUp] public IEnumerator Setup()
        {
            originalTimeScale = Time.timeScale;
            Time.timeScale = 1;
            StageTransfer.Clear(); GameLanguage.SetEnglish(false);
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.onBeforeUpdate += SendInput;
            InputSystem.onAfterUpdate += SelectInput;
            yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= SendInput;
            InputSystem.onAfterUpdate -= SelectInput;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (hiddenFixture != null) Object.Destroy(hiddenFixture);
            GameLanguage.SetEnglish(false); StageTransfer.Clear(); Time.timeScale = originalTimeScale;
            yield return null;
        }
        private void SendInput()
        {
            if (InputState.currentUpdateType == InputUpdateType.Dynamic && keyboard != null)
                InputSystem.QueueStateEvent(keyboard, pressed ? new KeyboardState(Key.F10) : new KeyboardState());
        }
        private void SelectInput()
        { if (InputState.currentUpdateType == InputUpdateType.Dynamic && keyboard != null) keyboard.MakeCurrent(); }
        private IEnumerator PressF10()
        {
            pressed = true; yield return null; yield return null;
            pressed = false; yield return null; yield return null;
        }
        private static void FreezeInput(GameSession session)
        {
            session.enabled = session.room.enabled = session.side.enabled = false;
            if (session.sideInteractor != null) session.sideInteractor.enabled = false;
            if (session.checkpoints.interactor != null) session.checkpoints.interactor.enabled = false;
        }
        private static void AssertEnglishControls()
        {
            var hud = Object.FindFirstObjectByType<ContextualControlsHud>(); Assert.IsNotNull(hud);
            var icons = hud.GetComponent<ControlPromptIcons>(); Assert.IsNotNull(icons);
            Assert.IsFalse(icons.HasControlIcon("keyboard_f10_outline"),
                "The F10 shortcut works without advertising it in the controls HUD.");
            var rows = hud.transform.Find("ControlIconRows"); Assert.IsNotNull(rows);
            var actions = rows.GetComponentsInChildren<Text>().Where(value => value.name == "ActionLabel").ToArray();
            Assert.IsNotEmpty(actions);
            foreach (var label in actions) Assert.IsFalse(EnglishTextCatalog.ContainsChinese(label.text), label.text);
            Assert.IsTrue(actions.Any(value => value.text == "Move"));
            Assert.IsFalse(hud.transform.Find("Title").gameObject.activeSelf);
            Assert.IsFalse(hud.transform.Find("Status").gameObject.activeSelf);
        }

        [UnityTest] public IEnumerator ActualF10WorksWhilePausedAndSurvivesSceneChangeThenRestoresChinese()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene"); yield return null; yield return null;
            var session = Object.FindFirstObjectByType<GameSession>(); FreezeInput(session);
            session.CompleteTransition(WorldMode.Room);
            hiddenFixture = new GameObject("LanguageHiddenWorldLabel", typeof(TextMesh));
            var hiddenText = hiddenFixture.GetComponent<TextMesh>(); hiddenText.text = "到达检查点";
            hiddenFixture.SetActive(false);
            Time.timeScale = 0;
            yield return PressF10();
            Assert.IsTrue(GameLanguage.IsEnglish, "Use the real F10 Input System path while time is paused.");
            Assert.AreEqual("Checkpoint reached", hiddenText.text);
            Assert.IsFalse(hiddenFixture.activeSelf, "Language switching must not reveal hidden world signs.");
            AssertEnglishControls();
            Time.timeScale = 1;
            yield return SceneManager.LoadSceneAsync("Level02"); yield return null; yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); FreezeInput(session);
            session.CompleteTransition(WorldMode.Room);
            yield return null; yield return null;
            Assert.IsTrue(GameLanguage.IsEnglish, "The language belongs to the session, not a scene.");
            AssertEnglishControls();
            var toast = Object.FindFirstObjectByType<CheckpointToastHud>(); Assert.IsNotNull(toast);
            Assert.AreEqual("Checkpoint reached", toast.DisplayedText);
            yield return PressF10();
            Assert.IsFalse(GameLanguage.IsEnglish);
            Assert.AreEqual("到达检查点", toast.DisplayedText);
            var hud = Object.FindFirstObjectByType<ContextualControlsHud>();
            Assert.IsTrue(hud.transform.Find("ControlIconRows").GetComponentsInChildren<Text>()
                .Any(value => value.name == "ActionLabel" && value.text == "移动"));
            Assert.IsTrue(hud.GetComponent<ControlPromptIcons>().HasControlIcon("keyboard_w_outline"));
        }

        [UnityTest] public IEnumerator EnglishAndChineseRoundTripPreservesOneShotTextAndDynamicSubtitle()
        {
            yield return SceneManager.LoadSceneAsync("Level1TestScene"); yield return null; yield return null;
            var session = Object.FindFirstObjectByType<GameSession>(); FreezeInput(session);
            session.CompleteTransition(WorldMode.Room);
            hiddenFixture = new GameObject("LanguageStaticText", typeof(TextMesh));
            var text = hiddenFixture.GetComponent<TextMesh>(); text.text = "E / 打开衣柜双门";
            GameLanguage.SetEnglish(true); yield return null;
            Assert.AreEqual("E / Open wardrobe doors", text.text);
            var subtitle = ChildhoodRoomSubtitle.For(session);
            subtitle.Show(ChildhoodGameConsole.DenialMessage, 5);
            Assert.AreEqual("Finish your homework before playing.", subtitle.Label.text,
                "Newly created text must be translated on its first displayed frame.");
            GameLanguage.SetEnglish(false); yield return null; yield return null;
            Assert.AreEqual("E / 打开衣柜双门", text.text);
            Assert.AreEqual(ChildhoodGameConsole.DenialMessage, subtitle.Label.text);
            GameLanguage.SetEnglish(true); yield return null; yield return null;
            Assert.AreEqual("E / Open wardrobe doors", text.text);
            Assert.AreEqual("Finish your homework before playing.", subtitle.Label.text);
        }
    }
}
