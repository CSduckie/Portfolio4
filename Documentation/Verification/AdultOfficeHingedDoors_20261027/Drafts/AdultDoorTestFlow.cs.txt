using System.Collections;
using NUnit.Framework;
using UnityEngine;

namespace MirrorOfLife.Tests
{
    internal static class AdultDoorTestFlow
    {
        public static IEnumerator WaitOpen(LockedDoor door)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (door.hingeMotion != null && !door.hingeMotion.IsFullyOpen && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsTrue(door.IsOpen, door.name + " must retain its open request.");
            if (door.hingeMotion != null) Assert.IsTrue(door.hingeMotion.IsFullyOpen,
                door.name + " did not finish opening; fraction=" + door.hingeMotion.OpenFraction + ", blocked=" + door.hingeMotion.IsSafetyBlocked);
            Assert.IsFalse(door.solidCollider.enabled, door.name + " still physically blocks the route.");
        }
        public static IEnumerator WaitClosed(LockedDoor door)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (door.hingeMotion != null && door.hingeMotion.OpenFraction > .00001f && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsFalse(door.IsOpen, door.name + " still has an open request.");
            if (door.hingeMotion != null) Assert.AreEqual(0, door.hingeMotion.OpenFraction, .00001f,
                door.name + " did not finish closing; blocked=" + door.hingeMotion.IsSafetyBlocked);
            Assert.IsTrue(door.solidCollider.enabled);
        }
        public static float SafeExitX(LockedDoor door, CharacterController actor)
        {
            // A hinged door occupies real visual space to the right of the old thin barrier.
            // Walk beyond the complete sweep plus the actual actor radius, not the old x+.6.
            if (door.hingeMotion == null) return door.transform.position.x + .6f;
            return door.hingeMotion.SweptWorldBounds.max.x + actor.bounds.extents.x + .1f;
        }
    }
}
