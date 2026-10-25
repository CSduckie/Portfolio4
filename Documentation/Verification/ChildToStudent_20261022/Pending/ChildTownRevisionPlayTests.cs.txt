using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Runs against the revised, saved scene. No isolated replacement geometry or tuning.
    public sealed class ChildTownRevisionPlayTests
    {
        private const float Step = .02f;
        private GameSession session;
        private LevelOneController level;
        private Transform town;

        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            Assert.IsFalse(StageTransfer.HasPending);
            Assert.IsNull(StageSceneTransition.Active, "Previous tests must not leave an active scene handoff.");
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null;
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            level = Object.FindFirstObjectByType<LevelOneController>();
            Assert.IsNotNull(session);
            Assert.IsNotNull(level);
            town = level.transform.parent.Find("_ChildTown_Level01");
            Assert.IsNotNull(town);
            Assert.AreEqual(LifeAge.Child, session.State.Age);
            // Exercise the real motors/interactor explicitly; physical keyboard activity
            // in another chat must not drive this authored-scene test between assertions.
            session.enabled = false;
            session.room.enabled = false;
            session.side.enabled = false;
            session.sideInteractor.enabled = false;
            if (session.bubbles != null) session.bubbles.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(session.SideInputActive);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            StageTransfer.Clear();
            if (session != null && session.bubbles != null) session.bubbles.ClearBubble();
            yield return null;
        }

        private Transform Map(string path)
        {
            var value = level.transform.Find(path);
            Assert.IsNotNull(value, "Missing authored gameplay object: " + path);
            return value;
        }

        private CheckpointPoint Market()
        {
            var point = Map("Checkpoint_TownMarket").GetComponent<CheckpointPoint>();
            Assert.IsNotNull(point);
            Assert.AreSame(session, point.session);
            Assert.AreEqual(1, point.ageMask);
            Assert.IsFalse(point.useCurrentPuzzle);
            Assert.AreEqual("level1_blocks", point.puzzleId);
            Assert.IsTrue(point.requireGrounded);
            Assert.IsNotNull(point.respawnPoint);
            var volume = point.GetComponent<BoxCollider>();
            Assert.IsTrue(volume.enabled && volume.isTrigger);
            Assert.IsTrue(point.GetComponentsInChildren<Collider>(true)
                .All(c => c == volume || !c.enabled || c.isTrigger),
                "Checkpoint artwork must not obstruct Jay or projected blocks.");
            Assert.AreEqual(233.1f, point.RespawnPosition.x, .02f);
            Assert.AreEqual(.06f, point.RespawnPosition.y, .01f);
            Assert.AreEqual(40f, point.RespawnPosition.z, .001f);
            return point;
        }

        private void StandAt(Vector3 feet)
        {
            session.side.Teleport(feet);
            session.side.Tick(0f, false, Step);
            Assert.IsTrue(session.side.Grounded, "The actual route must support the configured feet position.");
        }

        private IEnumerator Observe()
        {
            yield return null;
            yield return null;
        }

        private void AssertSaved(CheckpointPoint point)
        {
            Assert.IsTrue(point.IsActivated);
            Assert.Less(Vector3.Distance(point.RespawnPosition, session.checkpoints.CurrentPosition), .001f);
            Assert.AreEqual("level1_blocks", session.checkpoints.CurrentPuzzle);
        }

        private void AssertReturned(CheckpointPoint point)
        {
            // SafeRespawn may adjust tiny vertical clearance; horizontal checkpoint identity
            // and the gameplay plane must remain exact on this unobstructed flat ground.
            Assert.AreEqual(point.RespawnPosition.x, session.side.transform.position.x, .01f);
            Assert.AreEqual(point.RespawnPosition.z, session.side.transform.position.z, .001f);
            Assert.Less(Mathf.Abs(point.RespawnPosition.y - session.side.transform.position.y), .12f);
            session.side.Tick(0f, false, Step);
            Assert.IsTrue(session.side.Grounded);
        }

        [UnityTest] public IEnumerator TownMarketGroundedArrivalSavesAndRespawnKeepsRunProgress()
        {
            var point = Market();
            var shop = town.Find("_SunnyPass/Town_Market_Shop02");
            Assert.IsNotNull(shop);
            Assert.AreEqual(shop.position.x, point.RespawnPosition.x, .02f);
            Assert.IsFalse(point.IsActivated);
            StandAt(point.RespawnPosition);
            yield return Observe(); // Real CheckpointPoint.LateUpdate, never TryActivate().
            AssertSaved(point);
            Assert.AreEqual(1, point.ActivationCount);
            yield return Observe();
            Assert.AreEqual(1, point.ActivationCount, "Standing still must not keep re-saving.");
            Assert.IsTrue(session.State.Acquire("bubble_wand"));
            session.State.CompletedPuzzles.Add("town_revision_completed_progress");
            int before = session.checkpoints.RespawnCount;
            session.side.Teleport(new Vector3(234.5f, 2f, 40f));
            session.checkpoints.Respawn("Town Market authored checkpoint regression");
            Assert.AreEqual(before + 1, session.checkpoints.RespawnCount);
            AssertReturned(point);
            AssertSaved(point);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("bubble_wand"));
            Assert.IsTrue(session.State.CompletedPuzzles.Contains("town_revision_completed_progress"));
        }

        [UnityTest] public IEnumerator TownMarketAirborneAndRoomVisitsDoNotSaveUntilGroundedInSideWorld()
        {
            var point = Market();
            Vector3 previous = session.checkpoints.CurrentPosition;
            session.side.Teleport(point.RespawnPosition + Vector3.up);
            session.side.Tick(0f, false, Step);
            Assert.IsFalse(session.side.Grounded);
            Assert.IsTrue(point.ContainsPlayer(session), "Positive control: airborne feet are inside this trigger.");
            yield return Observe();
            Assert.IsFalse(point.IsActivated);
            Assert.AreEqual(previous, session.checkpoints.CurrentPosition);
            session.CompleteTransition(WorldMode.Room);
            StandAt(point.RespawnPosition);
            yield return Observe();
            Assert.IsFalse(point.IsActivated);
            Assert.AreEqual(previous, session.checkpoints.CurrentPosition);
            session.CompleteTransition(WorldMode.Side);
            StandAt(point.RespawnPosition);
            yield return Observe();
            AssertSaved(point);
        }

        [UnityTest] public IEnumerator BookDoorArtUsesOriginalIndependentSwitchAndGoalBindings()
        {
            var goal = Map("Section_02/SchoolNPC").GetComponent<LevelGoal>();
            var switches = new[] {
                Map("Section_01/Switch_A").GetComponent<LevelSwitch>(),
                Map("Section_02/Switch_B").GetComponent<LevelSwitch>()
            };
            var doors = new[] {
                Map("Section_01/Door_A").GetComponent<LockedDoor>(),
                Map("Section_02/Door_B").GetComponent<LockedDoor>()
            };
            CollectionAssert.AreEquivalent(switches, goal.requiredSwitches);
            for (int i = 0; i < 2; i++)
            {
                var gate = town.Find(i == 0 ? "Gate_A" : "Gate_B");
                Assert.IsNotNull(gate, "The replacement book visual retains the gate's scene root.");
                var leaves = gate.GetComponentsInChildren<Renderer>(true);
                Assert.IsNotEmpty(leaves);
                Assert.IsTrue(leaves.All(r => doors[i].closedVisuals.Contains(r)),
                    "Every book leaf must follow this door; no orphan visual may remain closed.");
                Assert.IsTrue(leaves.All(r => r.enabled && r.gameObject.activeInHierarchy));
                Assert.IsTrue(gate.GetComponentsInChildren<Collider>(true).All(c => !c.enabled || c.isTrigger),
                    "Book artwork must not add a second blocker after the original door opens.");
                Assert.AreEqual(1, switches[i].doors.Length);
                Assert.AreSame(doors[i], switches[i].doors[0]);
                Assert.IsTrue(switches[i].permanent);
                Assert.IsFalse(doors[i].IsOpen);
                Assert.IsTrue(doors[i].solidCollider.enabled);
                Vector3 feet = switches[i].InteractionPosition -
                    session.side.transform.TransformVector(session.side.GetComponent<CharacterController>().center);
                session.side.Teleport(feet);
                Assert.AreSame(switches[i], session.sideInteractor.RefreshTarget());
                Assert.IsTrue(session.sideInteractor.InteractNearest());
                Assert.IsTrue(switches[i].IsOn);
                Assert.IsTrue(doors[i].IsOpen);
                Assert.IsFalse(doors[i].solidCollider.enabled);
                Assert.IsTrue(doors[i].closedVisuals.All(r => r != null && !r.enabled));
                if (i == 0) Assert.IsFalse(doors[1].IsOpen, "Gate A must not operate gate B.");
            }
            Assert.AreEqual("bubble_wand", goal.itemId);
            Assert.AreEqual("child_level_01", goal.goalId);
            Assert.IsFalse(goal.IsComplete, "Opening both doors alone must not hand in the wand.");
            yield return null;
        }

        [UnityTest] public IEnumerator SchoolMovesSixUnitsAndEndExtendsEightWithoutChangingGoalRequirements()
        {
            var school = town.Find("_SunnyPass/LittleOakSchool_Blender");
            var teacher = town.Find("Teacher_Synty_Static");
            Assert.IsNotNull(school);
            Assert.IsNotNull(teacher);
            Assert.AreEqual(286f, school.position.x, .01f);
            Assert.AreEqual(3.02f, school.position.y, .01f);
            Assert.AreEqual(289f, teacher.position.x, .01f);
            var goal = Map("Section_02/SchoolNPC").GetComponent<LevelGoal>();
            Assert.AreEqual(289f, goal.transform.position.x, .01f);
            Assert.AreEqual(3.9f, goal.transform.position.y, .01f);
            Assert.Contains(goal, session.sideInteractor.targets);
            var platform = Map("Section_02/SchoolPlatform").GetComponent<Collider>();
            Assert.AreEqual(278f, platform.bounds.min.x, .01f);
            Assert.AreEqual(292f, platform.bounds.max.x, .01f);
            Assert.AreEqual(3f, platform.bounds.max.y, .01f);
            var wall = Map("RightBoundary").GetComponent<Collider>();
            Assert.IsTrue(wall.enabled && !wall.isTrigger);
            Assert.That(wall.bounds.min.x, Is.InRange(291.95f, 292.5f));
            Assert.Greater(wall.bounds.max.y, 4.8f);
            Assert.AreEqual(292f, level.cameraMaxX, .001f);
            Assert.AreEqual(292f, session.presentation.levelMaxX, .001f);
            var cameraBounds = session.presentation.cameraRig.sideVirtualCamera.GetComponent<ChildTownCameraBounds>();
            Assert.IsNotNull(cameraBounds);
            Assert.IsTrue(cameraBounds.enabled);
            Assert.AreSame(session.sideCamera, cameraBounds.outputCamera);
            Assert.AreEqual(new Vector2(168f, 292f), cameraBounds.horizontalBounds);
            foreach (var target in goal.requiredSwitches)
            {
                session.side.Teleport(target.InteractionPosition -
                    session.side.transform.TransformVector(session.side.GetComponent<CharacterController>().center));
                Assert.IsTrue(session.sideInteractor.InteractNearest());
            }
            Assert.IsTrue(session.State.Acquire("bubble_wand"));
            StandAt(new Vector3(289f, 3.06f, 40f));
            Assert.AreSame(goal, session.sideInteractor.RefreshTarget(), "The teacher's visible position must still reach the goal.");
            Assert.IsTrue(session.sideInteractor.InteractNearest());
            // This geometry test confirms that the moved NPC starts the production handoff.
            // The dedicated ChildStageTransferPlayTests verify delivery and arrival under black.
            Assert.IsTrue(session.IsChangingScene);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("bubble_wand"));
            Assert.IsFalse(goal.IsComplete, "Closing keeps the original child state until full black.");
            StageTransfer.Clear();
            yield return null;
            Assert.IsFalse(session.IsChangingScene);
        }

        [UnityTest] public IEnumerator RealSideCameraTracksNewEndAndOriginalRightWallStillBlocksJay()
        {
            float aspect = session.sideCamera.aspect;
            StandAt(new Vector3(291.25f, 3.06f, 40f));
            for (int i = 0; i < 5; i++) yield return null;
            var camera = session.sideCamera;
            Assert.IsTrue(camera.enabled && camera.orthographic);
            float right = camera.transform.position.x + camera.orthographicSize * aspect;
            Assert.AreEqual(292f, right, .04f, "The actual composited side view must clamp to the new endpoint.");
            var actor = session.side.GetComponent<CharacterController>();
            var wall = Map("RightBoundary").GetComponent<Collider>();
            for (int i = 0; i < 60; i++) session.side.Tick(1f, false, Step);
            Assert.Greater(session.side.transform.position.x, 291.3f);
            Assert.LessOrEqual(actor.bounds.max.x, wall.bounds.min.x + .04f);
            Assert.IsTrue(session.side.Grounded);
            Assert.Greater(session.side.transform.position.y, 2.95f);
            yield return null;
        }

        [UnityTest] public IEnumerator ChildHighLandingIsSafeButOutOfBoundsStillReturnsToMarket()
        {
            var point = Market();
            StandAt(point.RespawnPosition);
            yield return Observe();
            AssertSaved(point);
            int before = session.checkpoints.RespawnCount;
            float height = Mathf.Max(5f, session.Profile.safeDrop + 2f);
            session.side.Teleport(point.RespawnPosition + Vector3.up * height);
            Assert.IsFalse(session.side.Grounded,
                "Teleport must clear the prior grounded state so this test performs the full fall.");
            Assert.Greater(session.side.transform.position.y - point.RespawnPosition.y, session.Profile.safeDrop);
            for (int i = 0; i < 300 && !session.side.Grounded; i++)
            {
                session.side.Tick(0f, false, Step);
                Assert.AreEqual(before, session.checkpoints.RespawnCount,
                    "Only child landing damage is disabled; a high landing on safe market ground must not respawn.");
                yield return null;
            }
            Assert.IsTrue(session.side.Grounded);
            Assert.Greater(session.side.LastLandingDrop, session.Profile.safeDrop);
            Assert.AreEqual(point.RespawnPosition.x, session.side.transform.position.x, .01f);
            session.side.Teleport(new Vector3(248f, session.tuning.outOfBoundsY - 1f, 40f));
            session.side.Tick(0f, false, Step);
            Assert.AreEqual(before + 1, session.checkpoints.RespawnCount);
            AssertReturned(point);
            AssertSaved(point);
        }
    }
}
