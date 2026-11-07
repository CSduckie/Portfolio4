using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Uses the authored exits and iris. Preparing prerequisites and teleporting to
    // each exit deliberately isolates the handoff, rather than claiming a route playthrough.
    public sealed class ProjectionStageChainPlayTests
    {
        private readonly List<InputDevice> disabledDevices = new List<InputDevice>();
        private float previousTimeScale;

        private static string SceneName(int stage) { return "Level" + stage + "WallProjectionTestScene"; }

        [UnitySetUp] public IEnumerator Setup()
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            StageTransfer.Clear();
            disabledDevices.Clear();
            foreach (var device in InputSystem.devices.ToArray())
                if (device.enabled && (device is Keyboard || device is Mouse || device is Gamepad))
                { disabledDevices.Add(device); InputSystem.DisableDevice(device); }
            yield return null;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            StageTransfer.Clear();
            float deadline = Time.realtimeSinceStartup + 30f;
            while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline) yield return null;
            StageTransfer.Clear();
            Time.timeScale = previousTimeScale;
            foreach (var device in disabledDevices) if (device.added) InputSystem.EnableDevice(device);
            disabledDevices.Clear();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private static GameSession Session()
        {
            var value = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(value);
            Assert.IsTrue(value.HasStarted);
            // Keep the real camera rig, models and presentation; ignore desktop input.
            value.enabled = value.side.enabled = value.room.enabled = false;
            value.sideInteractor.enabled = value.checkpoints.interactor.enabled = false;
            return value;
        }

        private static void CheckAdultRoomTools(GameSession adult, params string[] inheritedIds)
        {
            adult.CompleteTransition(WorldMode.Room);
            var pickups = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Where(p => p.session == adult && p.AgeAllowed && p.kind == InteractionKind.Acquire).ToArray();
            foreach (string id in new[] { "baseball_bat", "lighter" })
            {
                var pickup = pickups.Single(p => p.itemId == id);
                bool inherited = inheritedIds.Contains(id);
                Assert.AreEqual(inherited ? ItemStatus.Owned : ItemStatus.Available, adult.State.Item(id), id);
                var renderers = pickup.GetComponentsInChildren<Renderer>();
                var colliders = pickup.GetComponentsInChildren<Collider>();
                Assert.AreEqual(!inherited, renderers.Any(r => r.enabled), "Room model on arrival: " + id);
                Assert.AreEqual(!inherited, colliders.Any(c => c.enabled), "Pickup target on arrival: " + id);
                if (!inherited)
                    Assert.IsTrue(pickup.Interact(adult.checkpoints.interactor), "Collect missing room item: " + id);
                Assert.AreEqual(1, adult.State.OwnedItems.Count(item => item == id), id);
                Assert.IsFalse(renderers.Any(r => r.enabled), "Owned model must disappear: " + id);
                Assert.IsFalse(colliders.Any(c => c.enabled), "Owned item must stop intercepting aim: " + id);
            }
            adult.CompleteTransition(WorldMode.Side);
        }

        private static void StandNear(GameSession user, SideInteractable target)
        {
            var actor = user.side.GetComponent<CharacterController>();
            user.side.Teleport(target.InteractionPosition - user.side.transform.TransformVector(actor.center)
                + Vector3.left * .2f);
            Physics.SyncTransforms();
            Assert.Less(Vector3.Distance(SideInteractor.InteractionOrigin(user), target.InteractionPosition), target.interactionRadius);
        }

        private static void Activate(GameSession user, LevelSwitch[] switches)
        {
            if (switches == null) return;
            foreach (var target in switches)
            {
                Assert.IsNotNull(target);
                if (target.IsOn) continue;
                StandNear(user, target);
                Assert.IsTrue(target.TryInteract(user), "Authored prerequisite switch: " + target.name);
            }
        }

        private static void AssertLocked(GameSession user)
        {
            Assert.IsTrue(user.IsChangingScene);
            Assert.IsFalse(user.SideInputActive);
            Assert.IsFalse(user.RoomInputActive);
            Assert.IsFalse(user.SideRunning);
        }

        private static Vector2 VisiblePlayerViewport(GameSession user)
        {
            var visual = user.side.GetComponent<SideCharacterVisual>();
            Assert.IsNotNull(visual);
            var renderers = visual.animator.GetComponentsInChildren<Renderer>()
                .Where(value => value.enabled && value.gameObject.activeInHierarchy).ToArray();
            Assert.IsNotEmpty(renderers);
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            Vector3 screen = user.sideCamera.WorldToScreenPoint(bounds.center);
            return new Vector2(Mathf.Clamp01(screen.x / Screen.width), Mathf.Clamp01(screen.y / Screen.height));
        }

        private static IEnumerator Cross(GameSession source, SideInteractable goal, int nextStage)
        {
            string destination = SceneName(nextStage);
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(destination), "Projection scene must be enabled in Build Settings.");
            Assert.IsNotNull(source.tuning.stageTransitionPrefab);
            StandNear(source, goal);
            var original = source.State;
            int sourceHandle = source.gameObject.scene.handle;
            LifeAge oldAge = source.State.Age;
            bool loadedUnderBlack = false, sawClosing = false, sawOpening = false;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> loaded = (scene, mode) =>
            {
                if (scene.name != destination) return;
                var iris = StageSceneTransition.Active;
                loadedUnderBlack = iris != null && iris.CurrentPhase == StageSceneTransition.Phase.Black && iris.Aperture <= .0001f;
            };
            SceneManager.sceneLoaded += loaded;
            try
            {
                Assert.IsTrue(goal.TryInteract(source), "Authored goal must start the projection handoff.");
                Assert.IsNotNull(StageSceneTransition.Active);
                AssertLocked(source);
                Assert.AreSame(original, source.State);
                Assert.IsFalse(StageTransfer.CanLoad(destination), "Repeated input must not queue a second handoff.");
                float deadline = Time.realtimeSinceStartup + 60f;
                while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline)
                {
                    yield return new WaitForEndOfFrame();
                    var iris = StageSceneTransition.Active;
                    if (iris == null) break;
                    if (iris.CurrentPhase == StageSceneTransition.Phase.Closing)
                    {
                        sawClosing |= iris.Aperture > .001f && iris.Aperture < .999f;
                        Assert.AreEqual(sourceHandle, SceneManager.GetActiveScene().handle);
                        Assert.AreSame(original, source.State);
                        Assert.AreEqual(oldAge, source.State.Age);
                        AssertLocked(source);
                        Assert.Less(Vector2.Distance(VisiblePlayerViewport(source), iris.FocusViewport), .02f);
                    }
                    else if (iris.CurrentPhase == StageSceneTransition.Phase.Black)
                        Assert.AreEqual(0f, iris.Aperture, .0001f);
                    else if (iris.CurrentPhase == StageSceneTransition.Phase.Opening)
                    {
                        sawOpening |= iris.Aperture > .001f && iris.Aperture < .999f;
                        var arrival = Session();
                        Assert.AreEqual(destination, arrival.gameObject.scene.name);
                        Assert.AreEqual((LifeAge)(nextStage - 1), arrival.State.Age);
                        Assert.AreEqual(WorldMode.Side, arrival.State.Mode);
                        Assert.IsTrue(arrival.ReceivedStageTransfer);
                        AssertLocked(arrival);
                        Assert.Less(Vector2.Distance(VisiblePlayerViewport(arrival), iris.FocusViewport), .02f);
                    }
                }
                Assert.IsNull(StageSceneTransition.Active, "Projection iris must finish and release its overlay.");
                Assert.IsTrue(loadedUnderBlack);
                Assert.IsTrue(sawClosing);
                Assert.IsTrue(sawOpening);
                var current = Session();
                Assert.AreEqual(destination, current.gameObject.scene.name);
                Assert.IsFalse(current.IsChangingScene);
                Assert.IsTrue(current.SideInputActive);
                Assert.IsTrue(current.sideCamera.enabled);
                Assert.IsFalse(current.roomCamera.enabled);
                Assert.IsFalse(StageTransfer.HasPending);
            }
            finally { SceneManager.sceneLoaded -= loaded; }
        }

        [UnityTest] public IEnumerator AuthoredProjectionGoalsCrossAllFourScenesWithIris()
        {
            yield return SceneManager.LoadSceneAsync(SceneName(1));
            yield return null; yield return null;
            var child = Session();
            child.CompleteTransition(WorldMode.Side);
            var childGoal = Object.FindFirstObjectByType<LevelGoal>();
            Assert.IsNotNull(childGoal);
            Assert.IsTrue(childGoal.advanceToStudent);
            Assert.AreEqual(SceneName(2), childGoal.nextSceneName);
            child.State.Acquire(childGoal.itemId);
            Activate(child, childGoal.requiredSwitches);
            yield return Cross(child, childGoal, 2);

            var student = Session();
            Assert.IsTrue(student.State.CompletedPuzzles.Contains("child_level_01"));
            var studentGoal = Object.FindFirstObjectByType<StudentLevelGoal>();
            Assert.IsNotNull(studentGoal);
            Assert.IsTrue(studentGoal.advanceToAdult);
            Assert.AreEqual(SceneName(3), studentGoal.nextSceneName);
            Assert.IsEmpty(studentGoal.requiredInventoryIds);
            student.State.Acquire(studentGoal.itemId);
            Activate(student, studentGoal.requiredSwitches);
            yield return Cross(student, studentGoal, 3);

            var adult = Session();
            Assert.IsTrue(adult.State.CompletedPuzzles.Contains("student_level_02"));
            Assert.AreEqual(ItemStatus.Delivered, adult.State.Item("game_console"));
            Assert.AreEqual(ItemStatus.Available, adult.State.Item("suitcase"));
            CheckAdultRoomTools(adult);
            var adultGoal = Object.FindFirstObjectByType<AdultLevelGoal>();
            Assert.IsNotNull(adultGoal);
            Assert.IsTrue(adultGoal.advanceToElder);
            Assert.AreEqual(SceneName(4), adultGoal.nextSceneName);
            Assert.IsNotNull(adultGoal.boss);
            adult.State.CompletedPuzzles.Add(adultGoal.boss.puzzleId);
            adultGoal.boss.RefreshFromState();
            foreach (string id in adultGoal.requiredPuzzleIds) adult.State.CompletedPuzzles.Add(id);
            foreach (string id in adultGoal.requiredInventoryIds) adult.State.Acquire(id);
            yield return Cross(adult, adultGoal, 4);

            var elder = Session();
            Assert.AreEqual(0, elder.State.OwnedItems.Count, "Projection04 must require room pickups even after a chapter transfer.");
            foreach (string id in new[] { "child_level_01", "student_level_02", "adult_level_03" })
                Assert.IsTrue(elder.State.CompletedPuzzles.Contains(id), "Earlier completion must survive: " + id);
            Assert.AreEqual(ItemStatus.Delivered, elder.State.Item("bubble_wand"));
            Assert.AreEqual(ItemStatus.Delivered, elder.State.Item("game_console"));
            Assert.IsNotNull(Object.FindFirstObjectByType<ElderMemorialEnding>(), "The last projection keeps its authored memorial ending.");
        }

        [UnityTest] public IEnumerator TransferredToolsOnlyAppearInTheAdultRoomWhenMissing()
        {
            foreach (var inherited in new[] { new[] { "baseball_bat" }, new[] { "lighter" }, new[] { "baseball_bat", "lighter" } })
            {
                yield return SceneManager.LoadSceneAsync(SceneName(2));
                yield return null; yield return null;
                var student = Session();
                student.CompleteTransition(WorldMode.Side);
                var goal = Object.FindFirstObjectByType<StudentLevelGoal>();
                Assert.IsTrue(student.State.Acquire(goal.itemId));
                foreach (var id in inherited) Assert.IsTrue(student.State.Acquire(id));
                Activate(student, goal.requiredSwitches);
                yield return Cross(student, goal, 3);
                CheckAdultRoomTools(Session(), inherited);
            }
        }

        [UnityTest] public IEnumerator DirectAdultProjectionStartRequiresBothRoomPickups()
        {
            yield return SceneManager.LoadSceneAsync(SceneName(3));
            yield return null; yield return null;
            var adult = Session();
            Assert.IsFalse(adult.ReceivedStageTransfer);
            CheckAdultRoomTools(adult);
        }

        [UnityTest] public IEnumerator FreshElderProjectionStartsEmptyAndCollectsAuthoredRoomItems()
        {
            yield return SceneManager.LoadSceneAsync(SceneName(4));
            yield return null; yield return null;
            var elder = Session();
            Assert.AreEqual(0, elder.initialInventory.Length);
            Assert.AreEqual(0, elder.State.OwnedItems.Count);
            Assert.AreEqual(LifeAge.Elder, elder.State.Age);
            elder.CompleteTransition(WorldMode.Room);
            foreach (string id in new[] { "baseball_bat", "mouse", "lighter" })
            {
                var pickup = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                    .Single(value => value.gameObject.scene == elder.gameObject.scene && value.itemId == id && value.AgeAllowed);
                Assert.AreEqual(ItemStatus.Available, elder.State.Item(id));
                Assert.IsTrue(pickup.GetComponentsInChildren<Renderer>().Any(value => value.enabled), "World model visible before pickup: " + id);
                Assert.IsTrue(pickup.Interact(elder.checkpoints.interactor), "Actual pickup interaction: " + id);
                yield return null;
                Assert.IsTrue(elder.State.CanUse(id));
                Assert.AreEqual(1, elder.State.OwnedItems.Count(value => value == id));
                Assert.IsFalse(pickup.GetComponentsInChildren<Renderer>().Any(value => value.enabled), "Picked model must disappear: " + id);
                Assert.IsFalse(pickup.GetComponentsInChildren<Collider>().Any(value => value.enabled), "Picked collider must stop intercepting aim: " + id);
            }
            Assert.IsTrue(elder.State.CaneEquipped, "Collecting the cane must also enable the elder's slope support.");
            elder.CompleteTransition(WorldMode.Side);
            elder.CompleteTransition(WorldMode.Room);
            Assert.AreEqual(3, elder.State.OwnedItems.Count, "Mirror crossings must keep the explicitly collected inventory.");
        }
    }
}
