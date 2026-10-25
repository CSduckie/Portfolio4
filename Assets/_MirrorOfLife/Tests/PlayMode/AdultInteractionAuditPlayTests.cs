using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class AdultInteractionAuditPlayTests
    {
        [UnityTest]
        public IEnumerator ClosedDoorDoesNotOfferNearbyGlassThatTheBatCannotReach()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level03");
            yield return null;
            var session = Object.FindFirstObjectByType<GameSession>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            session.checkpoints.interactor.enabled = session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            var bat = session.GetComponent<BatController>();
            var left = Object.FindObjectsByType<AdultBreakableGlass>(FindObjectsSortMode.None)
                .Single(value => value.name == "UpperArch_LeftGlass");
            var right = Object.FindObjectsByType<AdultBreakableGlass>(FindObjectsSortMode.None)
                .Single(value => value.name == "UpperArch_RightGlass");
            var door = Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None)
                .Single(value => value.name == "Door_B");
            Assert.IsTrue(session.State.CanUse("baseball_bat"));

            // Enter the actual arch through its left pane, then approach its closed door.
            Settle(session, new Vector3(left.transform.position.x - 1, 0, left.transform.position.z));
            Assert.IsTrue(left.TryInteract(session));
            Settle(session, new Vector3(door.transform.position.x - 1.1f, 0, door.transform.position.z));
            Assert.IsFalse(door.IsOpen);
            var origin = SideInteractor.InteractionOrigin(session);
            Assert.Less(Vector3.Distance(origin, right.InteractionPosition), right.interactionRadius,
                "This exercises the ordinary-radius branch, not the extended-range branch.");
            Assert.IsFalse(bat.CanReachInteraction(right, origin), "The real closed door blocks the pane.");
            var blockedTarget = session.sideInteractor.RefreshTarget();
            Assert.IsFalse(session.sideInteractor.InteractNearest());
            Assert.IsFalse(right.IsBroken);

            // The same position can operate the pane as soon as the gate opens.
            Assert.IsTrue(door.TrySetOpen(true, session));
            Assert.AreSame(right, session.sideInteractor.RefreshTarget());
            Assert.IsTrue(session.sideInteractor.InteractNearest());
            Assert.IsTrue(right.IsBroken);
            Assert.IsNull(blockedTarget,
                "A pane behind the closed gate must not advertise an E interaction that always fails.");
        }

        private static void Settle(GameSession session, Vector3 feet)
        {
            session.side.Teleport(feet + Vector3.up * .06f);
            for (int i = 0; i < 150 && !session.side.Grounded; i++) session.side.Tick(0, false, .01f);
            Assert.IsTrue(session.side.Grounded, "The authored approach must support the player.");
        }
    }
}
