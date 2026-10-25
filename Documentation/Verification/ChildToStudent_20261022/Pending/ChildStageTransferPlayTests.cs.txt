using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Authored NPC interaction / scene handoff isolation. Teleports below deliberately
    // isolate each interaction and do not claim to walk the entire childhood route.
    public sealed class ChildStageTransferPlayTests
    {
        private GameSession source;
        private LevelGoal goal;
        private float priorTimeScale;

        [UnitySetUp] public IEnumerator Setup()
        {
            priorTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            StageTransfer.Clear();
            yield return null;
            Assert.IsNull(StageSceneTransition.Active);
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null; yield return null;
            source = Object.FindFirstObjectByType<GameSession>();
            var level = Object.FindFirstObjectByType<LevelOneController>();
            Assert.IsNotNull(source); Assert.IsNotNull(level);
            Assert.IsTrue(source.HasStarted);
            goal = level.transform.Find("Section_02/SchoolNPC").GetComponent<LevelGoal>();
            Assert.IsNotNull(goal);
            Assert.IsTrue(goal.advanceToStudent);
            Assert.AreEqual("Level02", goal.nextSceneName);
            Assert.AreEqual("child_level_01_complete", goal.growthNodeId);
            Assert.AreEqual(2, goal.requiredSwitches.Length);
            Assert.IsNotNull(source.tuning.stageTransitionPrefab);
            Assert.IsTrue(StageTransfer.CanLoad(goal.nextSceneName));
            // Keep authored cameras and every goal, item, door, and scene load. Disable
            // desktop-driven updates so the test is independent of window keyboard focus.
            source.enabled = source.side.enabled = source.room.enabled = false;
            source.sideInteractor.enabled = false;
            source.CompleteTransition(WorldMode.Side);
            Assert.AreEqual(LifeAge.Child, source.State.Age);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = priorTimeScale;
            StageTransfer.Clear();
            float deadline = Time.realtimeSinceStartup + 20f;
            while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline)
                yield return null;
            StageTransfer.Clear();
            yield return null;
        }

        private void StandNear(SideInteractable target)
        {
            var actor = source.side.GetComponent<CharacterController>();
            source.side.Teleport(target.InteractionPosition - source.side.transform.TransformVector(actor.center)
                + Vector3.left * .45f);
            Physics.SyncTransforms();
            Assert.AreSame(target, source.sideInteractor.RefreshTarget());
        }

        private void AcquireAuthoredWand()
        {
            var wand = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.kind == InteractionKind.Acquire && value.itemId == "bubble_wand");
            Assert.AreEqual(ItemStatus.Available, source.State.Item("bubble_wand"));
            Assert.IsTrue(wand.Interact(source.checkpoints.interactor));
            Assert.AreEqual(ItemStatus.Owned, source.State.Item("bubble_wand"));
        }

        private void ActivateSwitch(LevelSwitch target)
        {
            StandNear(target);
            Assert.IsTrue(source.sideInteractor.InteractNearest());
            Assert.IsTrue(target.IsOn);
            Assert.IsTrue(target.doors.All(door => door != null && door.IsOpen));
        }

        private void ReadyGoal()
        {
            AcquireAuthoredWand();
            foreach (var target in goal.requiredSwitches) ActivateSwitch(target);
            StandNear(goal);
        }

        private static Vector2 VisiblePlayerViewport(GameSession session)
        {
            var visual = session.side.GetComponent<SideCharacterVisual>();
            var renderers = visual != null && visual.animator != null
                ? visual.animator.GetComponentsInChildren<Renderer>(false)
                    .Where(value => value.enabled && value.gameObject.activeInHierarchy).ToArray()
                : new Renderer[0];
            Vector3 center;
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                center = bounds.center;
            }
            else
            {
                var controller = session.side.GetComponent<CharacterController>();
                center = controller.transform.TransformPoint(controller.center);
            }
            var screen = session.sideCamera.WorldToScreenPoint(center);
            return new Vector2(Mathf.Clamp01(screen.x / Screen.width), Mathf.Clamp01(screen.y / Screen.height));
        }

        private static void AssertLocked(GameSession session)
        {
            Assert.IsTrue(session.IsChangingScene);
            Assert.IsFalse(session.SideInputActive);
            Assert.IsFalse(session.RoomInputActive);
            Assert.IsFalse(session.SideRunning);
        }

        private static void AssertStudentArrival(GameSession session)
        {
            Assert.IsNotNull(session);
            Assert.AreEqual("Level02", session.gameObject.scene.name);
            Assert.IsTrue(session.HasStarted);
            Assert.IsTrue(session.ReceivedStageTransfer);
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            Assert.IsTrue(session.sideCamera.enabled);
            Assert.IsFalse(session.roomCamera.enabled);
            Assert.AreEqual(2, session.Profile.AllowedJumps);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("bubble_wand"));
            Assert.IsFalse(session.State.CanUse("bubble_wand"));
            Assert.IsTrue(session.State.CompletedPuzzles.Contains("child_level_01"));
            Assert.IsTrue(session.State.CompletedPuzzles.Contains("child_existing_progress"));
            Assert.IsTrue(session.State.GrowthNodes.Contains("child_level_01_complete"));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("transfer_owned_fixture"));
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("transfer_delivered_fixture"));
            Assert.AreEqual(ItemStatus.Available, session.State.Item("game_console"));
            Assert.AreEqual(session.State.OwnedItems.Count, session.State.OwnedItems.Distinct().Count());
        }

        private static void CaptureEvidence(string name, StageSceneTransition transition)
        {
            var directory = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,
                "../Documentation/Verification/ChildToStudent_20261022"));
            System.IO.Directory.CreateDirectory(directory);
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try { System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory, name + ".png"), image.EncodeToPNG()); }
            finally { Object.Destroy(image); }
            System.IO.File.WriteAllText(System.IO.Path.Combine(directory, name + ".txt"),
                "scene=" + SceneManager.GetActiveScene().name + "\nphase=" + transition.CurrentPhase +
                "\naperture=" + transition.Aperture + "\nfocus=" + transition.FocusViewport +
                "\nloadStarted=" + transition.LoadStarted + "\npending=" + StageTransfer.HasPending);
        }

        [UnityTest] public IEnumerator MissingWandOrAnUnopenedLinkedDoorKeepsChildSceneAndInventory()
        {
            StandNear(goal);
            Assert.IsFalse(source.sideInteractor.InteractNearest());
            Assert.AreEqual(ItemStatus.Available, source.State.Item("bubble_wand"));
            AcquireAuthoredWand();
            Assert.IsFalse(source.sideInteractor.InteractNearest());
            Assert.AreEqual(ItemStatus.Owned, source.State.Item("bubble_wand"));
            ActivateSwitch(goal.requiredSwitches[0]);
            StandNear(goal);
            Assert.IsFalse(source.sideInteractor.InteractNearest());
            yield return null;
            Assert.AreEqual(ItemStatus.Owned, source.State.Item("bubble_wand"));
            Assert.AreEqual(LifeAge.Child, source.State.Age);
            Assert.IsFalse(goal.IsComplete);
            Assert.IsFalse(source.State.GrowthNodes.Contains(goal.growthNodeId));
            Assert.AreEqual("Level1TestScene", SceneManager.GetActiveScene().name);
            Assert.IsFalse(StageTransfer.HasPending);
            Assert.IsNull(StageSceneTransition.Active);
            Assert.IsFalse(source.IsChangingScene);
        }

        [UnityTest] public IEnumerator InvalidDestinationDoesNotConsumeTheWandAndCanBeCorrected()
        {
            ReadyGoal();
            var original = source.State;
            goal.nextSceneName = "Missing_Child_Transfer_Fixture";
            Assert.IsFalse(source.sideInteractor.InteractNearest());
            yield return null;
            Assert.AreSame(original, source.State);
            Assert.AreEqual(ItemStatus.Owned, source.State.Item("bubble_wand"));
            Assert.AreEqual(LifeAge.Child, source.State.Age);
            Assert.IsFalse(goal.IsComplete);
            Assert.IsFalse(StageTransfer.HasPending);
            Assert.IsNull(StageSceneTransition.Active);
            Assert.IsFalse(source.IsChangingScene);
            goal.nextSceneName = "Level02";
            Assert.IsTrue(source.sideInteractor.InteractNearest());
            AssertLocked(source);
            StageTransfer.Clear();
            yield return null;
            Assert.AreSame(original, source.State);
            Assert.AreEqual(ItemStatus.Owned, source.State.Item("bubble_wand"));
        }

        [UnityTest] public IEnumerator PreviouslyDeliveredWandCannotAutoTransferInRoomButCanResumeFromTheSideWorld()
        {
            ReadyGoal();
            Assert.IsTrue(source.State.Deliver("bubble_wand"));
            source.CompleteTransition(WorldMode.Room);
            Assert.IsFalse(goal.TryComplete(source));
            yield return null; yield return null;
            Assert.IsNull(StageSceneTransition.Active);
            Assert.IsFalse(StageTransfer.HasPending);
            Assert.IsFalse(goal.IsComplete);
            Assert.AreEqual(LifeAge.Child, source.State.Age);
            source.CompleteTransition(WorldMode.Side);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (StageSceneTransition.Active == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(StageSceneTransition.Active, "The existing delivered-state completion path should resume in 2D.");
            Assert.AreEqual(StageSceneTransition.Phase.Closing, StageSceneTransition.Active.CurrentPhase);
            AssertLocked(source);
            Assert.AreEqual(ItemStatus.Delivered, source.State.Item("bubble_wand"));
            Assert.AreEqual(LifeAge.Child, source.State.Age);
            Assert.IsFalse(goal.TryComplete(source));
            StageTransfer.Clear();
            source.CompleteTransition(WorldMode.Room);
            yield return null;
            Assert.AreEqual("Level1TestScene", SceneManager.GetActiveScene().name);
        }

        [UnityTest] public IEnumerator CancellingTheChildClosingIrisPreservesUncommittedDeliveryAndGrowth()
        {
            ReadyGoal();
            var original = source.State;
            Assert.IsTrue(source.sideInteractor.InteractNearest());
            Assert.AreEqual(StageSceneTransition.Phase.Closing, StageSceneTransition.Active.CurrentPhase);
            Assert.IsFalse(goal.TryInteract(source), "Repeated interaction must not start another handoff.");
            Assert.IsFalse(goal.TryComplete(source), "Automatic completion must not commit during closing.");
            StageTransfer.Clear();
            yield return null;
            yield return new WaitForSecondsRealtime(source.tuning.stageCloseSeconds + .1f);
            Assert.AreEqual("Level1TestScene", SceneManager.GetActiveScene().name);
            Assert.AreSame(original, source.State);
            Assert.AreEqual(ItemStatus.Owned, source.State.Item("bubble_wand"));
            Assert.AreEqual(LifeAge.Child, source.State.Age);
            Assert.IsFalse(goal.IsComplete);
            Assert.IsFalse(source.State.GrowthNodes.Contains(goal.growthNodeId));
            Assert.IsTrue(source.SideInputActive);
            Assert.IsFalse(source.IsChangingScene);
            Assert.IsNull(StageSceneTransition.Active);
            Assert.IsFalse(StageTransfer.HasPending);
        }

        [UnityTest] public IEnumerator AuthoredSchoolNpcClosesOnChildLoadsOnlyUnderBlackAndRevealsStudentAtLevel02Spawn()
        {
            ReadyGoal();
            source.State.CompletedPuzzles.Add("child_existing_progress");
            source.State.Acquire("transfer_owned_fixture");
            source.State.Acquire("transfer_delivered_fixture");
            source.State.Deliver("transfer_delivered_fixture");
            var original = source.State;
            int sourceHandle = source.gameObject.scene.handle;
            int loadedCount = 0;
            bool blackAtLoad = false, closing = false, opening = false, checkedArrivalDuplicate = false;
            bool closeCaptured = false, blackCaptured = false, openCaptured = false;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> loaded = (scene, mode) =>
            {
                if (scene.name != "Level02") return;
                loadedCount++;
                var iris = StageSceneTransition.Active;
                blackAtLoad = iris != null && iris.CurrentPhase == StageSceneTransition.Phase.Black && iris.Aperture <= .0001f;
            };
            SceneManager.sceneLoaded += loaded;
            try
            {
                Assert.IsTrue(source.sideInteractor.InteractNearest());
                AssertLocked(source);
                Assert.AreSame(original, source.State);
                Assert.AreEqual(ItemStatus.Owned, source.State.Item("bubble_wand"));
                Assert.IsFalse(goal.IsComplete);
                Assert.IsFalse(goal.TryInteract(source));
                Assert.IsFalse(goal.TryComplete(source));
                Assert.AreEqual(1, Object.FindObjectsByType<StageSceneTransition>(FindObjectsSortMode.None).Length);
                float deadline = Time.realtimeSinceStartup + 30f;
                while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline)
                {
                    yield return new WaitForEndOfFrame();
                    var iris = StageSceneTransition.Active;
                    if (iris == null) break;
                    if (iris.CurrentPhase == StageSceneTransition.Phase.Closing)
                    {
                        closing |= iris.Aperture > .001f && iris.Aperture < .999f;
                        Assert.AreEqual(sourceHandle, SceneManager.GetActiveScene().handle);
                        Assert.AreSame(original, source.State);
                        Assert.AreEqual(LifeAge.Child, source.State.Age);
                        Assert.AreEqual(ItemStatus.Owned, source.State.Item("bubble_wand"));
                        Assert.Less(Vector2.Distance(VisiblePlayerViewport(source), iris.FocusViewport), .015f);
                        AssertLocked(source);
                        if (!closeCaptured && iris.Aperture > .1f && iris.Aperture < .9f)
                        { CaptureEvidence("01_Child_Closing", iris); closeCaptured = true; }
                    }
                    else if (iris.CurrentPhase == StageSceneTransition.Phase.Black)
                    {
                        Assert.AreEqual(0f, iris.Aperture, .0001f);
                        if (!blackCaptured)
                        { CaptureEvidence("02_Fully_Black", iris); blackCaptured = true; }
                    }
                    else if (iris.CurrentPhase == StageSceneTransition.Phase.Opening)
                    {
                        opening |= iris.Aperture > .001f && iris.Aperture < .999f;
                        var destination = Object.FindFirstObjectByType<GameSession>();
                        AssertStudentArrival(destination);
                        AssertLocked(destination);
                        Assert.IsFalse(StageTransfer.HasPending);
                        Assert.Less(Vector3.Distance(destination.side.transform.position,
                            destination.checkpoints.stageSpawns[(int)LifeAge.Student].position), .02f);
                        Assert.Less(Vector2.Distance(VisiblePlayerViewport(destination), iris.FocusViewport), .015f);
                        if (!openCaptured && iris.Aperture > .1f && iris.Aperture < .9f)
                        { CaptureEvidence("03_Student_Opening", iris); openCaptured = true; }
                        if (!checkedArrivalDuplicate)
                        {
                            checkedArrivalDuplicate = true;
                            Assert.IsFalse(StageTransfer.CanLoad("Level02"));
                            Assert.IsFalse(StageTransfer.TryLoad(destination, "Level02", destination.State.Clone()));
                            Assert.AreEqual(1, Object.FindObjectsByType<StageSceneTransition>(FindObjectsSortMode.None).Length);
                        }
                    }
                }
                Assert.IsNull(StageSceneTransition.Active);
                Assert.AreEqual(1, loadedCount, "The authored goal must activate Level02 exactly once.");
                Assert.IsTrue(blackAtLoad);
                Assert.IsTrue(closing, "Observe intermediate closing radii, not a hard cut.");
                Assert.IsTrue(opening, "Observe intermediate reveal radii, not a hard cut.");
                Assert.IsTrue(checkedArrivalDuplicate);
                var incoming = Object.FindFirstObjectByType<GameSession>();
                AssertStudentArrival(incoming);
                Assert.IsFalse(incoming.IsChangingScene);
                Assert.IsTrue(incoming.SideInputActive);
                Assert.IsTrue(incoming.SideRunning);
                Assert.IsTrue(StageTransfer.CanLoad("Level03"));
                yield return null;
                Assert.AreEqual(0, Object.FindObjectsByType<StageSceneTransition>(FindObjectsSortMode.None).Length);
                Assert.AreEqual(0, Object.FindObjectsByType<StageIrisGraphic>(FindObjectsSortMode.None).Length);
            }
            finally { SceneManager.sceneLoaded -= loaded; }
        }
    }
}
