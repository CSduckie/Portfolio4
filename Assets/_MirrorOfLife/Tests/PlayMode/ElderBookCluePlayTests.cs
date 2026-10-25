using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class ElderBookCluePlayTests
    {
        private GameObject fixture;
        private GameSession session;
        private GameTuning tuning;
        private RoomInteractor user;
        private ElderBookClue clue;
        private ElderHiddenRoute route;
        private Texture2D screenshot;

        [SetUp] public void Setup()
        {
            StageTransfer.Clear();
            fixture = new GameObject("ElderBookClue_TestFixture");
            fixture.SetActive(false);
            fixture.transform.position = new Vector3(1200, 1200, 1200);
            session = Child("Session").AddComponent<GameSession>();
            session.enabled = false;
            session.startingAge = LifeAge.Elder;
            tuning = ScriptableObject.CreateInstance<GameTuning>();
            tuning.interactionDistance = 3;
            session.tuning = tuning;
            session.checkpoints = session.gameObject.AddComponent<CheckpointService>();
            session.checkpoints.session = session;
            user = Child("RoomInteractor").AddComponent<RoomInteractor>();
            user.enabled = false;
            user.session = session;
            user.view = Child("RoomView").AddComponent<Camera>();
            user.view.enabled = false;
            session.checkpoints.interactor = user;

            var book = Child("AuthoredBook");
            book.transform.localPosition = Vector3.forward * 2;
            book.AddComponent<BoxCollider>().size = Vector3.one * .4f;
            var interaction = book.AddComponent<LabInteractable>();
            interaction.session = session;
            interaction.kind = InteractionKind.Inspect;
            interaction.ageMask = 8;
            clue = book.AddComponent<ElderBookClue>();
            clue.session = session;
            clue.clueId = "elder_test_annotation";
            clue.clueText = "[TEST CLUE] The folded page marks the low passage beside the shelf.";
            screenshot = new Texture2D(4, 4);
            clue.pages = new[] { new ElderBookPage { screenshot = screenshot, title = "Shelf passage", caption = clue.clueText } };
            route = Child("HiddenRouteController").AddComponent<ElderHiddenRoute>();
            route.session = session;
            route.requiredClueId = clue.clueId;
            route.routeId = "elder_test_passage";
            route.routeRoot = Child("HiddenRouteGeometry");
            route.routeRoot.transform.localPosition = Vector3.right * 8;
            route.routeRoot.AddComponent<BoxCollider>();
            fixture.SetActive(true);
            route.Refresh();
            Physics.SyncTransforms();
        }

        [TearDown] public void Cleanup()
        {
            if (fixture != null) Object.DestroyImmediate(fixture);
            if (tuning != null) Object.DestroyImmediate(tuning);
            if (screenshot != null) Object.DestroyImmediate(screenshot);
            StageTransfer.Clear();
        }

        private GameObject Child(string name)
        {
            var value = new GameObject(name);
            value.transform.SetParent(fixture.transform, false);
            return value;
        }

        private static void SetState(GameSession actor, SessionState state)
        {
            // Model a new/restored session without invoking unrelated scene or camera transitions.
            typeof(GameSession).GetProperty("State").SetValue(actor, state);
        }

        private IEnumerator ReadToEnd()
        {
            Assert.IsTrue(clue.TryRead(session));
            var reader = session.elderBookReader;
            Assert.IsNotNull(reader);
            float deadline = Time.realtimeSinceStartup + 5;
            while (!reader.IsReady && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(reader.IsReady);
            yield return null;
            while (reader.PageIndex < reader.PageCount - 1)
            { Assert.IsTrue(reader.NextPage()); yield return null; }
            Assert.IsTrue(reader.FinishReading());
            yield return null;
        }

        [UnityTest] public IEnumerator ReadingAllPagesDiscoversOnlyItsMatchingRouteWithoutRemovingCollision()
        {
            var unrelated = Child("UnrelatedController").AddComponent<ElderHiddenRoute>();
            unrelated.session = session;
            unrelated.requiredClueId = "other_book_annotation";
            unrelated.routeId = "other_passage";
            unrelated.routeRoot = Child("UnrelatedGeometry");
            unrelated.Refresh();
            Assert.IsFalse(route.routeRoot.activeInHierarchy);
            yield return ReadToEnd();
            Assert.AreEqual(clue.clueText, session.Message);
            Assert.IsTrue(clue.IsRead);
            Assert.IsTrue(route.IsDiscovered);
            Assert.IsFalse(route.IsRevealed);
            Assert.IsFalse(route.routeRoot.GetComponent<Collider>().gameObject.activeInHierarchy);
            Assert.IsFalse(unrelated.IsDiscovered);
            Assert.IsFalse(unrelated.routeRoot.activeInHierarchy);
        }

        [UnityTest] public IEnumerator ReadingAndRestoringTheClueKeepsThePhysicalBarrierUntilItsOwnClick()
        {
            var floor = route.routeRoot.GetComponent<BoxCollider>();
            floor.transform.localPosition = new Vector3(8, -.25f, 0);
            floor.size = new Vector3(4, .5f, 2);
            var barrier = Child("UnreadPassageBarrier").AddComponent<BoxCollider>();
            barrier.transform.localPosition = new Vector3(8, 1, 0);
            barrier.size = new Vector3(.3f, 2, 2);
            route.closedBlockers = new[] { barrier.gameObject };
            route.Refresh();

            var walker = Child("PassageCollisionProbe").AddComponent<CharacterController>();
            walker.height = 1.5f; walker.radius = .3f;
            walker.center = Vector3.up * .75f;
            walker.skinWidth = .02f; walker.stepOffset = .01f;
            walker.transform.localPosition = new Vector3(6, .05f, 0);
            Physics.SyncTransforms();
            var blocked = walker.Move(Vector3.right * 4);
            Assert.IsTrue((blocked & CollisionFlags.Sides) != 0, "The unread barrier must stop a real capsule sweep.");
            Assert.Less(walker.transform.localPosition.x, 7.7f);
            RaycastHit hit;
            Vector3 passageProbe = fixture.transform.TransformPoint(new Vector3(9, 1, .75f));
            Assert.IsFalse(Physics.Raycast(passageProbe, Vector3.down, out hit, 2,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "The concealed route must not have active floor collision.");

            yield return ReadToEnd();
            Physics.SyncTransforms();
            Assert.IsTrue(route.IsDiscovered);
            Assert.IsTrue(barrier.gameObject.activeInHierarchy);
            Assert.IsFalse(floor.gameObject.activeInHierarchy);
            walker.Move(Vector3.right * 1.8f);
            Assert.Less(walker.transform.localPosition.x, 7.7f, "Reading discovers the location but does not remove its physical barrier.");

            var saved = session.State.Clone();
            SetState(session, saved);
            // Reconstruct stale visuals, then let the saved completion and Changed event reconcile both colliders.
            barrier.gameObject.SetActive(false);
            floor.gameObject.SetActive(true);
            session.Notify(); session.Notify();
            Physics.SyncTransforms();
            Assert.IsTrue(route.IsDiscovered);
            Assert.IsFalse(route.IsRevealed);
            Assert.IsTrue(barrier.gameObject.activeInHierarchy);
            Assert.IsFalse(Physics.Raycast(passageProbe, Vector3.down, out hit, 2,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Vector3 barrierProbe = fixture.transform.TransformPoint(new Vector3(6, 1, .75f));
            Assert.IsTrue(Physics.Raycast(barrierProbe, Vector3.right, out hit, 4,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "Restoring the book clue must keep the passage's separate click requirement.");
            Assert.IsTrue(clue.IsRead);
            Assert.AreEqual(1, session.State.CompletedPuzzles.Count);
        }

        [UnityTest] public IEnumerator RereadingAllPagesRepeatsTheTextWithoutDuplicatingProgressOrEquippingACane()
        {
            session.State.Acquire("baseball_bat");
            int notifications = 0;
            session.Changed += () => notifications++;
            yield return ReadToEnd();
            session.Tell("A later unrelated message");
            yield return ReadToEnd();
            Assert.AreEqual(1, notifications);
            Assert.AreEqual(1, session.State.CompletedPuzzles.Count);
            Assert.AreEqual(clue.clueText, session.Message);
            Assert.IsFalse(session.State.CaneEquipped);
            Assert.AreEqual(ItemStatus.Available, session.State.Item("cane"));
            Assert.AreEqual(1, session.State.OwnedItems.Count);
            StringAssert.Contains("Read again", clue.Prompt);
        }

        [Test] public void BecomingElderDoesNotAutomaticallyReadOrRevealAnything()
        {
            SetState(session, new SessionState(LifeAge.Adult));
            session.Notify();
            Assert.IsFalse(clue.TryRead(session));
            Assert.IsTrue(session.State.TryGrow(LifeAge.Adult, "test_growth"));
            session.Notify();
            Assert.IsFalse(clue.IsRead);
            Assert.IsFalse(route.IsRevealed);
            Assert.IsFalse(route.routeRoot.activeSelf);
            Assert.IsTrue(clue.TryRead(session));
        }

        [Test] public void SideWorldAndDisabledClueCannotRead()
        {
            session.State.Mode = WorldMode.Side;
            Assert.IsFalse(clue.TryRead(session));
            session.State.Mode = WorldMode.Room;
            clue.enabled = false;
            Assert.IsFalse(clue.TryRead(session));
            clue.enabled = true;
            Assert.IsEmpty(session.State.CompletedPuzzles);
            Assert.IsTrue(clue.TryRead(session));
        }

        [TestCase("MenuOpen")]
        [TestCase("IsChangingScene")]
        public void SessionInputLocksPreventReading(string lockProperty)
        {
            typeof(GameSession).GetProperty(lockProperty).SetValue(session, true);
            Assert.IsFalse(clue.TryRead(session));
            Assert.IsEmpty(session.State.CompletedPuzzles);
            typeof(GameSession).GetProperty(lockProperty).SetValue(session, false);
            Assert.IsTrue(clue.TryRead(session));
        }

        [Test] public void MirrorTransitionAndPlacementPreventReading()
        {
            // Only the session's transition lock is under test. Keep this stub inactive
            // so MirrorTransition.Awake does not require an unrelated camera/UI rig.
            var transitionObject = Child("InactiveTransition");
            transitionObject.SetActive(false);
            var transition = transitionObject.AddComponent<MirrorTransition>();
            transition.session = session;
            transition.enabled = false;
            session.transition = transition;
            typeof(MirrorTransition).GetProperty("IsActive").SetValue(transition, true);
            Assert.IsFalse(clue.TryRead(session));
            typeof(MirrorTransition).GetProperty("IsActive").SetValue(transition, false);
            typeof(RoomInteractor).GetProperty("IsPlacing").SetValue(user, true);
            Assert.IsFalse(clue.TryRead(session));
            typeof(RoomInteractor).GetProperty("IsPlacing").SetValue(user, false);
            Assert.IsEmpty(session.State.CompletedPuzzles);
            Assert.IsTrue(clue.TryRead(session));
        }

        [Test] public void RangeAndAimUseTheRoomInteractionRay()
        {
            clue.transform.localPosition = Vector3.forward * 4;
            Physics.SyncTransforms();
            Assert.IsFalse(clue.TryRead(session));
            clue.transform.localPosition = Vector3.forward * 2;
            user.view.transform.localRotation = Quaternion.Euler(0, 90, 0);
            Physics.SyncTransforms();
            Assert.IsFalse(clue.TryRead(session));
            user.view.transform.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
            Assert.IsTrue(clue.TryRead(session));
        }

        [Test] public void SolidOccludersBlockTheBookButTriggersDoNot()
        {
            var blocker = Child("RoomOccluder").AddComponent<BoxCollider>();
            blocker.transform.localPosition = Vector3.forward;
            blocker.size = Vector3.one * .5f;
            Physics.SyncTransforms();
            Assert.IsFalse(clue.TryRead(session));
            blocker.isTrigger = true;
            Physics.SyncTransforms();
            Assert.IsTrue(clue.TryRead(session));
        }

        [Test] public void MissingAuthoredTextOrStableIdCannotCreateProgress()
        {
            string text = clue.clueText;
            clue.clueText = "   ";
            Assert.IsFalse(clue.TryRead(session));
            clue.clueText = text;
            clue.clueId = "";
            Assert.IsFalse(clue.TryRead(session));
            Assert.IsEmpty(session.State.CompletedPuzzles);
            Assert.IsFalse(route.IsRevealed);
        }

        [Test] public void WrongSessionCannotReadTheBook()
        {
            var otherObject = Child("OtherSession");
            otherObject.SetActive(false);
            var other = otherObject.AddComponent<GameSession>();
            other.enabled = false;
            other.startingAge = LifeAge.Elder;
            otherObject.SetActive(true);
            Assert.IsFalse(clue.TryRead(other));
            Assert.IsEmpty(session.State.CompletedPuzzles);
            Assert.IsEmpty(other.State.CompletedPuzzles);
            Assert.IsTrue(clue.TryRead(session));
        }

        [UnityTest] public IEnumerator BookFromAnotherLoadedSceneCannotRead()
        {
            var sourceScene = clue.gameObject.scene;
            var otherScene = SceneManager.CreateScene("ElderClueForeignScene");
            clue.transform.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(clue.gameObject, otherScene);
            bool readFromOtherScene = clue.TryRead(session);
            int completions = session.State.CompletedPuzzles.Count;
            SceneManager.MoveGameObjectToScene(clue.gameObject, sourceScene);
            clue.transform.SetParent(fixture.transform, true);
            yield return SceneManager.UnloadSceneAsync(otherScene);
            Assert.IsFalse(readFromOtherScene);
            Assert.AreEqual(0, completions);
            Physics.SyncTransforms();
            Assert.IsTrue(clue.TryRead(session));
        }

        [UnityTest] public IEnumerator SavedClueSurvivesModeChangesAndDiscoversARecreatedRoute()
        {
            yield return ReadToEnd();
            var saved = session.State.Clone();
            session.State.Mode = WorldMode.Side;
            session.Notify();
            Assert.IsTrue(route.IsDiscovered);
            Assert.IsFalse(route.IsRevealed);
            SetState(session, saved);
            Object.DestroyImmediate(route);
            route = Child("RestoredRouteController").AddComponent<ElderHiddenRoute>();
            route.session = session;
            route.requiredClueId = clue.clueId;
            route.routeId = "elder_test_passage";
            route.routeRoot = Child("RestoredRouteGeometry");
            route.routeRoot.SetActive(false);
            route.Refresh();
            Assert.IsTrue(route.IsDiscovered);
            Assert.IsFalse(route.IsRevealed);
            Assert.IsFalse(route.routeRoot.activeSelf);
            Assert.IsTrue(clue.IsRead);
        }

        [UnityTest] public IEnumerator DisabledRouteUnsubscribesAndReenablingRestoresSavedDiscovery()
        {
            route.enabled = false;
            yield return ReadToEnd();
            Assert.IsFalse(route.routeRoot.activeSelf);
            route.enabled = true;
            Assert.IsFalse(route.routeRoot.activeSelf);
            Assert.IsTrue(route.IsDiscovered);
            Assert.IsFalse(route.IsRevealed);
        }

        [Test] public void MisconfiguredRootCannotDisableItsOwnObserverOrItsParent()
        {
            route.routeRoot = route.gameObject;
            route.Refresh();
            Assert.IsTrue(route.gameObject.activeInHierarchy);
            Assert.IsFalse(route.IsRevealed);
            route.routeRoot = fixture;
            route.Refresh();
            Assert.IsTrue(fixture.activeInHierarchy);
            Assert.IsTrue(route.isActiveAndEnabled);
        }
    }
}
