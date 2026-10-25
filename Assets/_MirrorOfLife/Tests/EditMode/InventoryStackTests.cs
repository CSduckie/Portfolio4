using System.Linq;
using NUnit.Framework;

namespace MirrorOfLife.Tests
{
    public sealed class InventoryStackTests
    {
        [Test] public void ExplicitSameTypeItemsShareOneStackAndOtherTypesKeepTheirPickupOrder()
        {
            var state = new SessionState();
            foreach (var id in new[] { "lighter", "student_weight_2", "book", "student_weight_1", "student_weight_3",
                "unknown_a", "unknown_b", "student_weight_custom" }) Assert.IsTrue(state.Acquire(id));
            var stacks = new InventoryStackCollection();
            Assert.IsTrue(stacks.Refresh(state.OwnedItems));
            CollectionAssert.AreEqual(new[] { "lighter", "student_weight", "book", "unknown_a", "unknown_b", "student_weight_custom" },
                stacks.Items.Select(value => value.TypeId));
            Assert.AreEqual(3, stacks.Items[1].Count);
            CollectionAssert.AreEqual(new[] { "student_weight_2", "student_weight_1", "student_weight_3" }, stacks.Items[1].ItemIds);
            Assert.AreEqual("student_weight_1", InventoryItemCatalog.IconId(stacks.Items[1].TypeId));
            Assert.AreEqual(8, state.OwnedItems.Count, "Grouping must retain every owned identity.");
        }

        [Test] public void DuplicatePickupAndPermanentDeliveryKeepUniqueQuestItemsUnique()
        {
            var state = new SessionState(); var stacks = new InventoryStackCollection();
            Assert.IsTrue(state.Acquire("lighter")); Assert.IsFalse(state.Acquire("lighter"));
            stacks.Refresh(state.OwnedItems);
            Assert.AreEqual(1, stacks.Items.Count); Assert.AreEqual(1, stacks.Items[0].Count);
            Assert.IsTrue(state.Deliver("lighter")); Assert.IsFalse(state.Acquire("lighter"));
            Assert.IsFalse(state.Deliver("lighter")); stacks.Refresh(state.OwnedItems);
            Assert.IsEmpty(stacks.Items); Assert.AreEqual(ItemStatus.Delivered, state.Item("lighter"));
        }

        [Test] public void SameCountInventoryReplacementRefreshesGroupsAndUnchangedInventoryDoesNotRebuild()
        {
            var state = new SessionState(); var stacks = new InventoryStackCollection();
            state.Acquire("student_weight_1"); state.Acquire("test_token");
            Assert.IsTrue(stacks.Refresh(state.OwnedItems)); Assert.AreEqual(2, stacks.Items.Count);
            Assert.IsTrue(stacks.Matches(state.OwnedItems)); Assert.IsFalse(stacks.Refresh(state.OwnedItems));
            Assert.IsTrue(state.Deliver("test_token")); Assert.IsTrue(state.Acquire("student_weight_2"));
            Assert.AreEqual(2, state.OwnedItems.Count);
            Assert.IsFalse(stacks.Matches(state.OwnedItems)); Assert.IsTrue(stacks.Refresh(state.OwnedItems));
            Assert.AreEqual(1, stacks.Items.Count); Assert.AreEqual(2, stacks.Items[0].Count);
        }

        [Test] public void CloningPreservesStackQuantitiesWithoutSharingOwnershipOrRevivingDeliveredItems()
        {
            var original = new SessionState(LifeAge.Student);
            foreach (var id in new[] { "student_weight_1", "student_weight_2", "student_weight_3", "lighter" }) original.Acquire(id);
            original.Deliver("lighter");
            var copy = original.Clone(); var stacks = new InventoryStackCollection(); stacks.Refresh(copy.OwnedItems);
            Assert.AreEqual(1, stacks.Items.Count); Assert.AreEqual(3, stacks.Items[0].Count);
            Assert.IsFalse(copy.Acquire("lighter")); Assert.IsFalse(copy.Acquire("student_weight_1"));
            copy.Deliver("student_weight_2"); stacks.Refresh(copy.OwnedItems);
            Assert.AreEqual(2, stacks.Items[0].Count);
            Assert.IsTrue(original.CanUse("student_weight_2")); Assert.AreEqual(3, original.OwnedItems.Count);
        }
    }
}
