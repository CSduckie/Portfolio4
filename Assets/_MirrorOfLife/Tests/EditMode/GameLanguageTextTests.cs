using NUnit.Framework;

namespace MirrorOfLife.Tests
{
    public sealed class GameLanguageTextTests
    {
        [TestCase("E / 打开衣柜双门", "E / Open wardrobe doors")]
        [TestCase("到达检查点", "Checkpoint reached")]
        [TestCase("按住 · 拖动积木", "Hold · Drag block")]
        [TestCase("工作文件已装好，公文箱已放入物品栏。在镜中按 V 取出。", "Documents packed. The case is in your inventory. Press V in the mirror to use it.")]
        public void NativeChineseInteractionAndComposedActionsHaveEnglish(string source, string expected)
        { Assert.AreEqual(expected, GameLanguage.ToEnglish(source)); }

        [TestCase("借火给主管，继续前进", "Lend the boss a light — open the route")]
        [TestCase("借火给主管", "Lend the boss a light")]
        [TestCase("上交游戏机并领取公司钥匙", "Hand in console and collect company key")]
        [TestCase("玻璃挡住了路，需要带上棒球棍", "Glass barrier — bring the baseball bat")]
        [TestCase("上移 / 下移一格", "Up / Down one cell")]
        [TestCase("戳破泡泡 / 跳跃", "Pop bubble / Jump")]
        public void IconActionsKeepTheCompleteTranslationAfterTheirKeyIsRemoved(string source, string expected)
        { Assert.AreEqual(expected, GameLanguage.ToEnglish(source)); }

        [Test] public void DecorativeHeadingsAreNotMistakenForKeyboardPrefixes()
        {
            Assert.AreEqual("CHILD / ROUTE 01", GameLanguage.ToEnglish("儿童篇 / 路线一"));
            Assert.AreEqual("路线一", GameLanguage.ToEnglish("路线一"),
                "A title split must not introduce a standalone action translation.");
        }

        [Test] public void NumericRichTextAndUnrelatedGameplayIdsArePreserved()
        {
            Assert.AreEqual("<b>Checkpoint reached</b>  03 / 04", GameLanguage.ToEnglish("<b>到达检查点</b>  03 / 04"));
            Assert.AreEqual("adult_boss_lighter", GameLanguage.ToEnglish("adult_boss_lighter"));
            Assert.AreEqual("3.2s", GameLanguage.ToEnglish("3.2s"));
        }
    }
}
