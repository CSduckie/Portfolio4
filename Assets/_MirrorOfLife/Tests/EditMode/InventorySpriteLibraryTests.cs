using NUnit.Framework;
using UnityEngine;

namespace MirrorOfLife.Tests
{
    public sealed class InventorySpriteLibraryTests
    {
        [Test]
        public void EveryKnownInventoryTypeResolvesAPersistentSprite()
        {
            var library = UiIconLibrary.Default;
            Assert.IsNotNull(library, "The UI icon library must be included in player builds via Resources.");
            foreach (var id in new[] { "bubble_wand", "game_console", "lighter", "suitcase", "work_suitcase",
                "baseball_bat", "mouse", "book", "work_documents", "company_key", "student_weight_1",
                "student_weight_2", "student_weight_3", "cane", "test_token" })
            {
                var sprite = library.GetItemSprite(id);
                Assert.IsNotNull(sprite, "Missing inventory sprite for " + id);
                Assert.IsTrue(UnityEditor.EditorUtility.IsPersistent(sprite), id + " must not depend on a temporary editor texture.");
                Assert.Greater(sprite.rect.width, 0);
                Assert.Greater(sprite.rect.height, 0);
            }
            Assert.AreSame(library.GetItemSprite("student_weight_1"), library.GetItemSprite("student_weight_3"));
            Assert.AreNotSame(library.GetItemSprite("suitcase"), library.GetItemSprite("work_suitcase"));
        }

        [Test]
        public void SwitchingAReusedSlotChangesTextureAndUnknownItemsRetainFallback()
        {
            var root = new GameObject("InventorySpriteTest", typeof(RectTransform));
            try
            {
                var icon = root.AddComponent<InventoryItemIcon>();
                icon.SetItem("bubble_wand");
                var first = UiIconLibrary.Default.GetItemSprite("bubble_wand");
                Assert.AreSame(first, icon.DisplayedSprite);
                Assert.AreSame(first.texture, icon.mainTexture);
                icon.SetItem("lighter");
                var second = UiIconLibrary.Default.GetItemSprite("lighter");
                Assert.AreSame(second, icon.DisplayedSprite);
                Assert.AreSame(second.texture, icon.mainTexture, "Reused slots must update their material texture.");
                icon.SetItem("future_unknown_item");
                Assert.IsNull(icon.DisplayedSprite);
                Assert.AreSame(Texture2D.whiteTexture, icon.mainTexture);
                Assert.AreEqual("future_unknown_item", icon.ItemId);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
