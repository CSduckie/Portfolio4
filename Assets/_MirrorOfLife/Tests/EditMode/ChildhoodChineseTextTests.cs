using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MirrorOfLife.Tests
{
    public sealed class ChildhoodChineseTextTests
    {
        [TestCase("E / Pick up bubble wand", "E / 拾取泡泡棒")]
        [TestCase("E / Switch B / Open linked door", "E / 开关 B / 打开关联门")]
        [TestCase("E / Talk to School NPC", "E / 与老师交谈")]
        [TestCase("MIRROR OF LIFE / CHILD / LEVEL 01", "生命之镜 / 儿童 / 第一关")]
        [TestCase("Bubble wand cooldown: 3.7s.", "泡泡棒冷却：3.7 秒")]
        [TestCase("Unsafe fall (1.75m): checkpoint restored.", "跌落高度过大（1.75 米），已返回检查点。")]
        [TestCase("Safe drop 1.50m / checkpoint", "安全落差 1.50 米 / 返回检查点")]
        [TestCase("Mode Side\nWand Owned\nBubble 2.9s\nCompleted 2", "世界 镜中世界\n泡泡棒 已持有\n泡泡 2.9 秒\n已完成 2")]
        [TestCase("CHILD / ROUTE 02", "儿童篇 / 路线二")]
        [TestCase("F / BUBBLE AROUND JAY\nA / D STEER\n3 SECOND TIMER", "F / 用泡泡包裹角色\nA / D 控制方向\n泡泡倒计时 3 秒")]
        [TestCase("01 / MIRROR  [ E ]", "01 / 镜子 [ E ]")]
        public void KnownPlayerTextKeepsItsActionsAndNumbers(string source, string expected)
        {
            Assert.AreEqual(expected, ChildhoodRoomChinese.TranslateLabel(source));
            Assert.AreEqual(expected, ChildhoodRoomChinese.TranslateLabel(expected), "Repeated rendering must not translate an already translated label again.");
        }

        [Test]
        public void UnknownCustomTextAndNullRemainUnchanged()
        {
            const string custom = "A custom sign / written by the designer";
            Assert.AreEqual(custom, ChildhoodRoomChinese.TranslateLabel(custom));
            Assert.IsNull(ChildhoodRoomChinese.TranslateLabel(null));
            Assert.AreEqual("", ChildhoodRoomChinese.TranslateLabel(""));
            Assert.AreEqual("F / 你现在没做完作业，不可以玩。", ChildhoodRoomChinese.TranslateLabel("F / 你现在没做完作业，不可以玩。"));
        }

        [Test]
        public void OptInAffectsOnlyTheBoundSessionAndLeavesItsGameplayMessageIntact()
        {
            var owner = new GameObject("Chinese session test");
            var other = new GameObject("Untranslated session test");
            var presentation = new GameObject("Chinese HUD test");
            ChildhoodRoomChinese localizer = null;
            try
            {
                var session = owner.AddComponent<GameSession>();
                var otherSession = other.AddComponent<GameSession>();
                EnsureState(session);
                const string source = "Returned to the checkpoint.";
                session.Tell(source);
                Assert.AreEqual(source, ChildhoodRoomChinese.Translate(session, source));
                localizer = presentation.AddComponent<ChildhoodRoomChinese>();
                localizer.session = session;
                // Call the managed callback directly; Unity's SendMessage dispatch asserts in EditMode.
                InvokeLocalizerLifecycle(localizer, "OnEnable");
                Assert.AreEqual("已返回最近的检查点。", ChildhoodRoomChinese.Translate(session, source));
                Assert.AreEqual(source, ChildhoodRoomChinese.Translate(otherSession, source));
                Assert.AreEqual(source, ChildhoodRoomChinese.Translate(null, source));
                Assert.AreEqual(source, session.Message, "Presentation must not mutate the gameplay message.");
                session.State.Mode = WorldMode.Side;
                Assert.AreEqual(source, ChildhoodRoomChinese.Translate(session, source), "2D text must remain unchanged.");
                session.State.Mode = WorldMode.Room;
                localizer.enabled = false;
                Assert.AreEqual(source, ChildhoodRoomChinese.Translate(session, source));
            }
            finally
            {
                // Balance registration even when an assertion fails; EditMode callbacks are not guaranteed.
                if (localizer != null) InvokeLocalizerLifecycle(localizer, "OnDisable");
                Object.DestroyImmediate(presentation);
                Object.DestroyImmediate(other);
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void OnlyBoundRoomLabelsChangeAndEnteringSideRestoresHud()
        {
            var owner = new GameObject("Chinese room scope test");
            var room = new GameObject("3D room");
            var side = new GameObject("2D world");
            var hudObject = new GameObject("Room HUD", typeof(RectTransform));
            try
            {
                var session = owner.AddComponent<GameSession>(); EnsureState(session);
                var roomLabel = room.AddComponent<TextMesh>(); roomLabel.text = "BUBBLE WAND";
                var sideLabel = side.AddComponent<TextMesh>(); sideLabel.text = "CHILD / ROUTE 02";
                var hud = hudObject.AddComponent<LabHud>(); hud.session = session;
                var uiObject = new GameObject("Hint", typeof(RectTransform), typeof(CanvasRenderer));
                uiObject.transform.SetParent(hudObject.transform);
                var ui = uiObject.AddComponent<Text>(); ui.text = "E / Pick up bubble wand";
                Font originalFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); ui.font = originalFont;
                var localizer = owner.AddComponent<ChildhoodRoomChinese>();
                localizer.session = session; localizer.roomRoot = room.transform; localizer.hud = hud;
                localizer.chineseFont = originalFont; // Avoid requiring an OS font in this logic-only test.
                localizer.RefreshPresentation(true);
                Assert.AreEqual("泡泡棒", roomLabel.text);
                Assert.AreEqual("E / 拾取泡泡棒", ui.text);
                Assert.AreEqual("CHILD / ROUTE 02", sideLabel.text);
                session.State.Mode = WorldMode.Side;
                ui.text = "MIRROR WORLD"; // The normal HUD has already rendered its new 2D content.
                localizer.RefreshPresentation(true);
                Assert.AreEqual("MIRROR WORLD", ui.text, "Restoring the room must not overwrite new Side-mode HUD content.");
                Assert.AreSame(originalFont, ui.font);
                Assert.AreEqual("BUBBLE WAND", roomLabel.text);
                Assert.AreEqual("CHILD / ROUTE 02", sideLabel.text);
            }
            finally
            {
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(hudObject);
                Object.DestroyImmediate(side);
                Object.DestroyImmediate(room);
            }
        }

        private static void InvokeLocalizerLifecycle(ChildhoodRoomChinese localizer, string callback)
        {
            var method = typeof(ChildhoodRoomChinese).GetMethod(callback, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "Expected localizer lifecycle callback: " + callback);
            method.Invoke(localizer, null);
        }

        private static void EnsureState(GameSession session)
        {
            if (session.State == null)
                typeof(GameSession).GetProperty(nameof(GameSession.State)).SetValue(session, new SessionState());
        }
    }
}
