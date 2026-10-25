using NUnit.Framework;
using UnityEngine;
namespace MirrorOfLife.Tests
{
    // Inventory transitions are checked independently of scene and presentation state.
    public sealed class StateRuleTests
    {
        [Test] public void DefaultSessionStillStartsAsChildInTheRoom()
        {
            var state = new SessionState();
            Assert.AreEqual(LifeAge.Child, state.Age);
            Assert.AreEqual(WorldMode.Room, state.Mode);
            Assert.IsEmpty(state.GrowthNodes);
        }
        [Test] public void StudentStartDoesNotFabricateProgressAndUsesNormalGrowthRules()
        {
            var state = new SessionState(LifeAge.Student);
            Assert.AreEqual(LifeAge.Student, state.Age);
            Assert.AreEqual(WorldMode.Room, state.Mode);
            Assert.IsEmpty(state.GrowthNodes);
            Assert.IsEmpty(state.CompletedPuzzles);
            Assert.IsEmpty(state.OwnedItems);
            Assert.IsFalse(state.CaneEquipped);
            Assert.IsFalse(state.TryGrow(LifeAge.Child, "child-end"));
            Assert.IsTrue(state.TryGrow(LifeAge.Student, "student-end"));
            Assert.AreEqual(LifeAge.Adult, state.Age);
            CollectionAssert.AreEquivalent(new[] { "student-end" }, state.GrowthNodes);
            Assert.IsFalse(state.TryGrow(LifeAge.Student, "student-end"));
        }
        [Test] public void StudentGetsExactlyOneAdditionalAirJump()
        {
            var air=new AirborneState(); air.Reset(0);
            Assert.IsTrue(air.TryJump(true,2)); air.Observe(1);
            Assert.IsTrue(air.TryJump(false,2)); Assert.IsFalse(air.TryJump(false,2));
            air.Land(0); Assert.AreEqual(0,air.JumpsUsed);
        }
        [Test] public void WalkingOffAnEdgeDoesNotGrantAFirstAirJump()
        { var air=new AirborneState(); air.Observe(3); Assert.IsFalse(air.TryJump(false,2)); }
        [Test] public void FallTrackingUsesTheAirbornePeak()
        { var air=new AirborneState(); air.Observe(1); air.Observe(5); air.Observe(3); Assert.AreEqual(4,air.Land(1),0.001f); }
        [Test] public void WorldSwitchDoesNotTouchAirborneState()
        {
            var state=new SessionState(); var air=new AirborneState(); air.Reset(2); air.TryJump(true,2); air.Observe(4);
            state.Mode=WorldMode.Side; state.Mode=WorldMode.Room; state.Mode=WorldMode.Side;
            Assert.AreEqual(1,air.JumpsUsed); Assert.AreEqual(4,air.PeakFeetY);
        }
        [TestCase(LifeAge.Child,0,true)]
        [TestCase(LifeAge.Student,2,false)]
        [TestCase(LifeAge.Adult,1,false)]
        [TestCase(LifeAge.Elder,0,true)]
        public void AgeRulesKeepConfirmedBoundaries(LifeAge age,int jumps,bool limited)
        {
            var p=ScriptableObject.CreateInstance<AgeProfile>(); p.age=age; p.maxJumps=1; p.limitHighFalls=true;
            Assert.AreEqual(jumps,p.AllowedJumps); Assert.AreEqual(limited,p.HasFallLimit);
            Object.DestroyImmediate(p);
        }
        [Test] public void ReturningOwnedItemsToTheWorldAllowsOnePickupWithoutRevivingDeliveries()
        {
            var state = new SessionState(LifeAge.Student);
            Assert.IsFalse(state.ReturnToWorld("student_weight_1"));
            Assert.IsTrue(state.Acquire("student_weight_1"));
            Assert.IsTrue(state.Acquire("lighter"));
            var before = state.Clone();
            Assert.IsTrue(state.ReturnToWorld("student_weight_1"));
            Assert.AreEqual(ItemStatus.Available, state.Item("student_weight_1"));
            CollectionAssert.AreEqual(new[] { "lighter" }, state.OwnedItems);
            Assert.IsTrue(before.CanUse("student_weight_1"));
            Assert.IsFalse(state.ReturnToWorld("student_weight_1"));
            Assert.IsTrue(state.Acquire("student_weight_1"));
            Assert.IsFalse(state.Acquire("student_weight_1"));
            Assert.IsTrue(state.Deliver("student_weight_1"));
            Assert.IsFalse(state.ReturnToWorld("student_weight_1"));
            Assert.AreEqual(ItemStatus.Delivered, state.Item("student_weight_1"));
        }
        [Test] public void DeliveryIsPermanentForTheRun()
        {
            var s=new SessionState(); Assert.IsTrue(s.Acquire("token")); Assert.IsTrue(s.Deliver("token"));
            Assert.IsFalse(s.Acquire("token")); Assert.IsFalse(s.Deliver("token")); Assert.IsFalse(s.CanUse("token"));
            s.TryGrow(LifeAge.Child,"child-end"); Assert.AreEqual(ItemStatus.Delivered,s.Item("token"));
        }
        [Test] public void InventoryListsOwnedItemsInPickupOrderAndRemovesDeliveredItems()
        {
            var state = new SessionState();
            var inventory = state.OwnedItems;
            Assert.IsEmpty(inventory);
            Assert.IsTrue(state.Acquire("bubble_wand"));
            Assert.IsTrue(state.Acquire("cane"));
            Assert.IsFalse(state.Acquire("bubble_wand"));
            CollectionAssert.AreEqual(new[] { "bubble_wand", "cane" }, inventory);
            Assert.IsTrue(state.Deliver("bubble_wand"));
            state.Mode = WorldMode.Side;
            state.TryGrow(LifeAge.Child, "inventory-growth");
            CollectionAssert.AreEqual(new[] { "cane" }, inventory);
            Assert.IsFalse(state.Acquire("bubble_wand"));
            Assert.Throws<System.NotSupportedException>(() =>
                ((System.Collections.Generic.IList<string>)inventory).Add("forged_item"));
            Assert.IsFalse(state.CanUse("forged_item"));
        }
        [Test] public void GrowthRequiresExpectedAgeAndRunsOnce()
        {
            var s=new SessionState(); Assert.IsFalse(s.TryGrow(LifeAge.Student,"wrong"));
            Assert.IsTrue(s.TryGrow(LifeAge.Child,"child-end"));
            Assert.IsFalse(s.TryGrow(LifeAge.Child,"child-end")); Assert.AreEqual(LifeAge.Student,s.Age);
        }
        [Test] public void CanePermissionDoesNotCarryToNewAge()
        {
            var s=new SessionState(); s.CaneEquipped=true; s.TryGrow(LifeAge.Child,"end");
            Assert.IsFalse(s.CaneEquipped);
        }
        [Test] public void StudentFallRuleCannotBeAccidentallyEnabled()
        {
            var p=ScriptableObject.CreateInstance<AgeProfile>(); p.age=LifeAge.Student; p.limitHighFalls=true; p.safeDrop=0;
            Assert.IsFalse(p.HasFallLimit); Object.DestroyImmediate(p);
        }
    }
}
