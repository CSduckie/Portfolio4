using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class StageIrisTransitionPlayTests
    {
        private GameSession source;
        private GameTuning originalTuning;
        private GameTuning localTuning;
        private float previousTimeScale;

        [UnitySetUp] public IEnumerator Setup()
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            StageTransfer.Clear();
            yield return null;
            yield return SceneManager.LoadSceneAsync("Level2Test");
            yield return null;
            source = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(source);
            Assert.IsTrue(source.HasStarted);
            // Avoid dependence on desktop keyboard focus while keeping real scene, model and cameras.
            source.enabled = source.side.enabled = source.room.enabled = false;
            source.CompleteTransition(WorldMode.Side);
            originalTuning = source.tuning;
            localTuning = Object.Instantiate(originalTuning);
            localTuning.stageCloseSeconds = .4f;
            localTuning.stageBlackSeconds = .12f;
            localTuning.stageOpenSeconds = .5f;
            source.tuning = localTuning;
            source.State.Acquire("game_console");
            source.State.Acquire("baseball_bat");
            source.State.Acquire("lighter");
            source.State.Deliver("lighter");
            source.State.CompletedPuzzles.Add("iris_existing_progress");
            yield return null;
            yield return new WaitForEndOfFrame();
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = previousTimeScale;
            StageTransfer.Clear();
            if (source != null) source.tuning = originalTuning;
            if (localTuning != null) Object.Destroy(localTuning);
            yield return null;
        }

        private StudentLevelGoal Goal(string sceneName = "Level03")
        {
            var holder = new GameObject("IrisTransition_TestGoal");
            var goal = holder.AddComponent<StudentLevelGoal>();
            goal.session = source;
            goal.advanceToAdult = true;
            goal.nextSceneName = sceneName;
            return goal;
        }

        private static Vector2 VisiblePlayerViewport(GameSession session)
        {
            var visual = session.side.GetComponent<SideCharacterVisual>();
            var renderers = visual != null && visual.animator != null
                ? visual.animator.GetComponentsInChildren<Renderer>(false)
                    .Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray()
                : new Renderer[0];
            Vector3 center;
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                center = bounds.center;
            }
            else if (session.side.body != null && session.side.body.enabled && session.side.body.gameObject.activeInHierarchy)
                center = session.side.body.bounds.center;
            else
            {
                var capsule = session.side.GetComponent<CharacterController>();
                center = capsule.transform.TransformPoint(capsule.center);
            }
            Vector3 viewport = session.sideCamera.WorldToViewportPoint(center);
            return new Vector2(Mathf.Clamp01(viewport.x), Mathf.Clamp01(viewport.y));
        }

        private static void AssertLocked(GameSession session)
        {
            Assert.IsTrue(session.IsChangingScene);
            Assert.IsFalse(session.SideInputActive);
            Assert.IsFalse(session.RoomInputActive);
            Assert.IsFalse(session.SideRunning);
        }

        private static void AssertTransferred(GameSession session)
        {
            Assert.IsTrue(session.HasStarted);
            Assert.IsTrue(session.ReceivedStageTransfer);
            Assert.AreEqual(LifeAge.Adult, session.State.Age);
            Assert.AreEqual(WorldMode.Side, session.State.Mode, "A 2D stage exit must reveal the next 2D player.");
            Assert.IsTrue(session.sideCamera.enabled);
            Assert.IsFalse(session.roomCamera.enabled);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("game_console"));
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("lighter"));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("baseball_bat"));
            Assert.AreEqual(ItemStatus.Available, session.State.Item("suitcase"), "Direct-entry defaults must not overwrite transferred inventory.");
            Assert.IsTrue(session.State.CompletedPuzzles.Contains("iris_existing_progress"));
            Assert.IsTrue(session.State.CompletedPuzzles.Contains("student_level_02"));
            Assert.IsTrue(session.State.GrowthNodes.Contains("student_level_02_complete"));
            Assert.AreEqual(session.State.OwnedItems.Count, session.State.OwnedItems.Distinct().Count());
        }

        [UnityTest] public IEnumerator IrisClosesOnCurrentModelLoadsOnlyUnderBlackThenRevealsIncomingPlayerAndUnlocks()
        {
            var original = source.State;
            int sourceHandle = source.gameObject.scene.handle;
            bool observedLoad = false, blackAtLoad = false;
            bool sawClosing = false, sawOpening = false, checkedIncomingDuplicate = false;
            GameSession destination = null;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> loaded = (scene, mode) =>
            {
                if (scene.name != "Level03") return;
                observedLoad = true;
                var active = StageSceneTransition.Active;
                blackAtLoad = active != null && active.CurrentPhase == StageSceneTransition.Phase.Black && active.Aperture <= .0001f;
            };
            SceneManager.sceneLoaded += loaded;
            try
            {
                Assert.IsTrue(Goal().TryInteract(source));
                var runner = StageSceneTransition.Active;
                Assert.IsNotNull(runner);
                AssertLocked(source);
                Assert.AreSame(original, source.State, "Closing must keep the current-age state and visible model.");
                Assert.AreEqual(LifeAge.Student, source.State.Age);
                Assert.AreEqual(ItemStatus.Owned, source.State.Item("game_console"));
                Assert.AreEqual(sourceHandle, SceneManager.GetActiveScene().handle);
                Assert.IsFalse(StageTransfer.CanLoad("Level03"));
                Assert.IsFalse(StageTransfer.TryLoad(source, "Level03", source.State.Clone()));
                Assert.AreEqual(1, Object.FindObjectsByType<StageSceneTransition>(FindObjectsSortMode.None).Length);

                float deadline = Time.realtimeSinceStartup + 20f;
                while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline)
                {
                    yield return new WaitForEndOfFrame();
                    runner = StageSceneTransition.Active;
                    if (runner == null) break;
                    if (runner.CurrentPhase == StageSceneTransition.Phase.Closing)
                    {
                        if (runner.Aperture > .001f && runner.Aperture < .999f) sawClosing = true;
                        Assert.AreEqual(sourceHandle, SceneManager.GetActiveScene().handle, "Loading must wait for full black.");
                        Assert.IsNotNull(source);
                        Assert.AreSame(original, source.State);
                        Assert.AreEqual(LifeAge.Student, source.State.Age);
                        Assert.AreEqual(ItemStatus.Owned, source.State.Item("game_console"));
                        Assert.Less(Vector2.Distance(VisiblePlayerViewport(source), runner.FocusViewport), .015f,
                            "Closing aperture should surround the rendered 2D model, rather than the screen centre or player feet.");
                        AssertLocked(source);
                    }
                    else if (runner.CurrentPhase == StageSceneTransition.Phase.Black)
                        Assert.AreEqual(0f, runner.Aperture, .0001f);
                    else if (runner.CurrentPhase == StageSceneTransition.Phase.Opening)
                    {
                        if (runner.Aperture > .001f && runner.Aperture < .999f) sawOpening = true;
                        destination = Object.FindFirstObjectByType<GameSession>();
                        Assert.IsNotNull(destination);
                        Assert.AreEqual("Level03", destination.gameObject.scene.name);
                        AssertTransferred(destination);
                        AssertLocked(destination);
                        Assert.IsFalse(StageTransfer.HasPending);
                        Assert.Less(Vector2.Distance(VisiblePlayerViewport(destination), runner.FocusViewport), .015f,
                            "Reveal must use the initialized incoming model and the final incoming camera.");
                        Assert.Less(Vector3.Distance(destination.side.transform.position,
                            destination.checkpoints.stageSpawns[(int)LifeAge.Adult].position), .02f);
                        if (!checkedIncomingDuplicate)
                        {
                            checkedIncomingDuplicate = true;
                            Assert.IsFalse(StageTransfer.CanLoad("Level2Test"), "The consumed handoff must remain guarded while revealing.");
                            Assert.IsFalse(StageTransfer.TryLoad(destination, "Level2Test", destination.State.Clone()));
                            Assert.AreEqual(1, Object.FindObjectsByType<StageSceneTransition>(FindObjectsSortMode.None).Length);
                        }
                    }
                }
                Assert.IsTrue(observedLoad);
                Assert.IsTrue(blackAtLoad, "Scene activation must never expose an uninitialized next scene.");
                Assert.IsTrue(sawClosing, "Close must contain intermediate visible radii.");
                Assert.IsTrue(sawOpening, "Open must contain intermediate visible radii.");
                Assert.IsTrue(checkedIncomingDuplicate);
                Assert.IsNull(StageSceneTransition.Active, "Transition must finish within the bounded timeout.");
                destination = Object.FindFirstObjectByType<GameSession>();
                AssertTransferred(destination);
                Assert.IsFalse(destination.IsChangingScene);
                Assert.IsTrue(destination.SideInputActive);
                Assert.IsTrue(destination.SideRunning);
                Assert.IsTrue(StageTransfer.CanLoad("Level2Test"));
                yield return null;
                Assert.AreEqual(0, Object.FindObjectsByType<StageSceneTransition>(FindObjectsSortMode.None).Length);
                Assert.AreEqual(0, Object.FindObjectsByType<StageIrisGraphic>(FindObjectsSortMode.None).Length,
                    "The persistent blackout canvas must be removed after reveal.");
            }
            finally { SceneManager.sceneLoaded -= loaded; }
        }

        [UnityTest] public IEnumerator CancellingDuringCloseKeepsCurrentSceneInventoryAndAgeAndReleasesInput()
        {
            var original = source.State;
            int sourceHandle = source.gameObject.scene.handle;
            Assert.IsTrue(Goal().TryInteract(source));
            AssertLocked(source);
            Assert.AreEqual(StageSceneTransition.Phase.Closing, StageSceneTransition.Active.CurrentPhase);
            StageTransfer.Clear();
            yield return null;
            yield return new WaitForSecondsRealtime(localTuning.stageCloseSeconds + .15f);
            Assert.AreEqual(sourceHandle, SceneManager.GetActiveScene().handle);
            Assert.AreSame(original, source.State);
            Assert.AreEqual(LifeAge.Student, source.State.Age);
            Assert.AreEqual(ItemStatus.Owned, source.State.Item("game_console"));
            Assert.IsFalse(source.State.CompletedPuzzles.Contains("student_level_02"));
            Assert.IsFalse(source.IsChangingScene);
            Assert.IsTrue(source.SideInputActive);
            Assert.IsFalse(StageTransfer.HasPending);
            Assert.IsNull(StageSceneTransition.Active);
            Assert.AreEqual(0, Object.FindObjectsByType<StageIrisGraphic>(FindObjectsSortMode.None).Length);
            Assert.IsTrue(StageTransfer.CanLoad("Level03"));
        }

        [UnityTest] public IEnumerator InvalidDestinationDoesNotCreateAnIrisOrMutateProgress()
        {
            var original = source.State;
            int sourceHandle = source.gameObject.scene.handle;
            Assert.IsFalse(Goal("Missing_Stage_Iris_Fixture").TryInteract(source));
            yield return null;
            Assert.AreEqual(sourceHandle, SceneManager.GetActiveScene().handle);
            Assert.AreSame(original, source.State);
            Assert.AreEqual(LifeAge.Student, source.State.Age);
            Assert.AreEqual(ItemStatus.Owned, source.State.Item("game_console"));
            Assert.IsFalse(source.State.CompletedPuzzles.Contains("student_level_02"));
            Assert.IsFalse(StageTransfer.HasPending);
            Assert.IsFalse(source.IsChangingScene);
            Assert.IsTrue(source.SideInputActive);
            Assert.IsNull(StageSceneTransition.Active);
            Assert.AreEqual(0, Object.FindObjectsByType<StageIrisGraphic>(FindObjectsSortMode.None).Length);
        }

        [UnityTest] public IEnumerator IrisAndSceneHandoffCompleteWhenScaledGameplayTimeIsPaused()
        {
            localTuning.stageCloseSeconds = .15f;
            localTuning.stageBlackSeconds = .05f;
            localTuning.stageOpenSeconds = .2f;
            Time.timeScale = 0f;
            Assert.IsTrue(Goal().TryInteract(source));
            AssertLocked(source);
            float deadline = Time.realtimeSinceStartup + 20f;
            while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(StageSceneTransition.Active, "Transition timings must use unscaled time.");
            Assert.AreEqual("Level03", SceneManager.GetActiveScene().name);
            var destination = Object.FindFirstObjectByType<GameSession>();
            AssertTransferred(destination);
            Assert.IsFalse(destination.IsChangingScene);
            Assert.IsTrue(destination.SideInputActive);
            Assert.AreEqual(0f, Time.timeScale, "The animation must not overwrite the caller's pause setting.");
        }
    }
}
