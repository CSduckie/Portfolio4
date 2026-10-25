using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    public sealed class ElderHiddenRouteClickTests
    {
        private GameObject fixture, wall;
        private GameSession session;
        private ElderHiddenRoute route;
        private Camera view;
        private Material shared;
        private Renderer wallRenderer;
        private BoxCollider wallCollider;
        private const string ClueId = "elder_click_test_book";
        private static readonly MethodInfo FadeStep = typeof(ElderHiddenRoute).GetMethod("AdvanceFade", BindingFlags.Instance | BindingFlags.NonPublic);

        [SetUp] public void Setup()
        {
            StageTransfer.Clear();
            fixture = new GameObject("ElderHiddenRouteClick_TestFixture");
            fixture.SetActive(false);
            fixture.transform.position = new Vector3(1700, 1700, 1700);
            session = Child("Session").AddComponent<GameSession>();
            session.enabled = false; session.startingAge = LifeAge.Elder;
            view = Child("ActiveSideView").AddComponent<Camera>();
            view.transform.localPosition = new Vector3(0, 1, -10);
            view.orthographic = true; view.orthographicSize = 3;
            view.pixelRect = new Rect(0, 0, 800, 600);
            view.nearClipPlane = .1f; view.farClipPlane = 50;
            session.sideCamera = view;
            shared = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            shared.SetColor("_BaseColor", new Color(.6f, .3f, .15f, 1));
            shared.SetFloat("_Surface", 0); shared.SetFloat("_ZWrite", 1);
            wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "ConcealedSolidWall";
            wall.transform.SetParent(fixture.transform, false);
            wall.transform.localPosition = new Vector3(0, 1, 0);
            wall.transform.localScale = new Vector3(2, 2, .5f);
            wallRenderer = wall.GetComponent<Renderer>(); wallRenderer.sharedMaterial = shared;
            wallCollider = wall.GetComponent<BoxCollider>();
            route = Child("AlwaysActiveRouteObserver").AddComponent<ElderHiddenRoute>();
            route.session = session; route.requiredClueId = ClueId; route.routeId = "elder_click_test_route_a";
            route.routeRoot = Child("RevealedFloor");
            route.routeRoot.transform.localPosition = new Vector3(0, -.25f, 0);
            route.routeRoot.AddComponent<BoxCollider>().size = new Vector3(5, .5f, 3);
            route.closedBlockers = new[] { wall };
            fixture.SetActive(true);
            session.State.Mode = WorldMode.Side;
            route.Refresh(); Physics.SyncTransforms();
        }

        [TearDown] public void Cleanup()
        {
            if (fixture != null) Object.DestroyImmediate(fixture);
            if (shared != null) Object.DestroyImmediate(shared);
            StageTransfer.Clear();
        }
        private GameObject Child(string name)
        {
            var child = new GameObject(name); child.transform.SetParent(fixture.transform, false); return child;
        }
        private Vector2 Click { get { return view.WorldToScreenPoint(wallCollider.bounds.center); } }
        private void Discover()
        {
            // This is the contract emitted only when the reader finishes its final page.
            session.State.CompletedPuzzles.Add(ClueId); session.Notify(); Physics.SyncTransforms();
        }
        private void Tick(float seconds) { FadeStep.Invoke(route, new object[] { seconds }); Physics.SyncTransforms(); }
        private static void SetSessionFlag(GameSession actor, string property, object value)
        { typeof(GameSession).GetProperty(property).SetValue(actor, value); }

        [Test] public void FinishedBookOnlyAddsIndependentOutlineAndLeavesCollisionSolid()
        {
            Assert.IsFalse(route.TryReveal(session, Click));
            Assert.IsEmpty(route.GetComponentsInChildren<LineRenderer>());
            Discover();
            Assert.IsTrue(route.IsDiscovered); Assert.IsFalse(route.IsRevealed); Assert.IsFalse(route.IsFading);
            Assert.IsTrue(wall.activeInHierarchy); Assert.IsFalse(route.routeRoot.activeSelf);
            var lines = route.GetComponentsInChildren<LineRenderer>();
            Assert.AreEqual(1, lines.Length); Assert.IsTrue(lines[0].enabled);
            Assert.IsFalse(lines[0].transform.IsChildOf(wall.transform));
            Assert.IsFalse(lines[0].transform.IsChildOf(route.routeRoot.transform));
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(view.ScreenPointToRay(Click), out hit, 50));
            Assert.AreSame(wallCollider, hit.collider);
            Assert.IsFalse(session.State.CompletedPuzzles.Contains(route.routeId));
        }

        [Test] public void ClickFadesInstanceWhileRealCapsuleRemainsBlockedUntilCompletion()
        {
            Discover();
            var walker = Child("CollisionProbe").AddComponent<CharacterController>();
            walker.height = 1.5f; walker.radius = .3f; walker.center = Vector3.up * .75f;
            walker.skinWidth = .02f; walker.stepOffset = .01f;
            walker.transform.localPosition = new Vector3(-3, .05f, 0);
            Physics.SyncTransforms();
            Assert.IsTrue(route.TryReveal(session, Click));
            Assert.IsFalse(route.TryReveal(session, Click));
            var instance = wallRenderer.sharedMaterial;
            Assert.AreNotSame(shared, instance);
            Assert.AreEqual(1f, instance.GetFloat("_Surface"));
            Assert.AreEqual(0f, instance.GetFloat("_ZWrite"));
            Assert.AreEqual((int)RenderQueue.Transparent, instance.renderQueue);
            Assert.IsTrue(instance.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"));
            Tick(.6f);
            Assert.That(instance.GetColor("_BaseColor").a, Is.EqualTo(.5f).Within(.01f));
            Assert.AreEqual(1f, shared.GetColor("_BaseColor").a);
            Assert.AreEqual(0f, shared.GetFloat("_Surface"));
            Assert.IsTrue(wall.activeInHierarchy); Assert.IsTrue(wallCollider.enabled);
            Assert.IsTrue((walker.Move(Vector3.right * 6) & CollisionFlags.Sides) != 0);
            Assert.Less(walker.transform.localPosition.x, -1.2f);
            Assert.IsFalse(session.State.CompletedPuzzles.Contains(route.routeId));
            Tick(.61f);
            Assert.IsTrue(route.IsRevealed); Assert.IsFalse(route.IsFading);
            Assert.IsFalse(wall.activeInHierarchy); Assert.IsTrue(route.routeRoot.activeInHierarchy);
            Assert.AreSame(shared, wallRenderer.sharedMaterial);
            Assert.IsTrue(session.State.CompletedPuzzles.Contains(route.routeId));
            walker.Move(Vector3.right * 3);
            Assert.Greater(walker.transform.localPosition.x, 1.1f);
            Assert.IsTrue((walker.Move(Vector3.down * .3f) & CollisionFlags.Below) != 0);
        }

        [Test] public void OnlyFirstCameraHitCanStartFadeAndDisabledOrForeignCameraCannot()
        {
            Discover();
            var occluder = Child("VisibleFrontObstacle").AddComponent<BoxCollider>();
            occluder.transform.localPosition = new Vector3(0, 1, -2);
            Physics.SyncTransforms();
            Assert.IsFalse(route.TryReveal(session, Click));
            occluder.gameObject.SetActive(false); Physics.SyncTransforms();
            Assert.IsFalse(route.TryReveal(session, new Vector2(-1, -1)));
            Assert.IsFalse(route.TryReveal(session, new Vector2(float.NaN, 1)));
            view.enabled = false; Assert.IsFalse(route.TryReveal(session, Click)); view.enabled = true;
            view.cullingMask = 0; Assert.IsFalse(route.TryReveal(session, Click)); view.cullingMask = -1;
            Assert.IsFalse(route.TryReveal(null, Click));
            Assert.IsTrue(route.TryReveal(session, Click));
        }

        [Test] public void RoomMenuTransitionAgeAndDraggingOwnInputBeforePassageClick()
        {
            Discover();
            session.State.Mode = WorldMode.Room; Assert.IsFalse(route.TryReveal(session, Click));
            session.State.Mode = WorldMode.Side;
            SetSessionFlag(session, "MenuOpen", true); Assert.IsFalse(route.TryReveal(session, Click));
            SetSessionFlag(session, "MenuOpen", false);
            SetSessionFlag(session, "IsChangingScene", true); Assert.IsFalse(route.TryReveal(session, Click));
            SetSessionFlag(session, "IsChangingScene", false);
            var transitionObject = Child("InactiveTransitionStub"); transitionObject.SetActive(false);
            session.transition = transitionObject.AddComponent<MirrorTransition>();
            typeof(MirrorTransition).GetProperty("IsActive").SetValue(session.transition, true);
            Assert.IsFalse(route.TryReveal(session, Click));
            typeof(MirrorTransition).GetProperty("IsActive").SetValue(session.transition, false);
            var ramp = Child("DraggingStub"); ramp.SetActive(false);
            var block = ramp.AddComponent<AdultDraggableBlock>();
            var mouseObject = Child("MouseControllerStub"); mouseObject.SetActive(false);
            session.adultMouse = mouseObject.AddComponent<AdultMouseController>();
            typeof(AdultMouseController).GetProperty("DraggedBlock").SetValue(session.adultMouse, block);
            Assert.IsFalse(route.TryReveal(session, Click));
            typeof(AdultMouseController).GetProperty("DraggedBlock").SetValue(session.adultMouse, null);
            var elder = session.State;
            var adult = new SessionState(LifeAge.Adult) { Mode = WorldMode.Side };
            adult.CompletedPuzzles.Add(ClueId);
            SetSessionFlag(session, "State", adult); Assert.IsFalse(route.TryReveal(session, Click));
            SetSessionFlag(session, "State", elder);
            Assert.IsTrue(route.TryReveal(session, Click));
        }

        [Test] public void RoomReturnAndNotifyPauseFadeWithoutDroppingCollisionOrRestartingProgress()
        {
            Discover(); Assert.IsTrue(route.TryReveal(session, Click)); Tick(.4f);
            float alpha = wallRenderer.sharedMaterial.GetColor("_BaseColor").a;
            session.State.Mode = WorldMode.Room; session.Notify(); Tick(5f);
            Assert.IsTrue(route.IsFading); Assert.IsTrue(wall.activeSelf);
            Assert.AreEqual(alpha, wallRenderer.sharedMaterial.GetColor("_BaseColor").a);
            session.State.Mode = WorldMode.Side; session.Notify(); Tick(.4f);
            Assert.IsTrue(route.IsFading); Assert.IsTrue(wall.activeSelf);
            Tick(.41f); Assert.IsTrue(route.IsRevealed);
        }

        [Test] public void CompletionSurvivesRestoredStateAndRepeatedNotificationsWithoutReopening()
        {
            Discover();
            int notifications = 0; session.Changed += () => notifications++;
            Assert.IsTrue(route.TryReveal(session, Click)); Tick(1.21f);
            Assert.AreEqual(1, notifications);
            SetSessionFlag(session, "State", session.State.Clone());
            wall.SetActive(true); route.routeRoot.SetActive(false);
            session.Notify(); session.Notify();
            Assert.IsTrue(route.IsRevealed); Assert.IsFalse(wall.activeSelf);
            Assert.IsTrue(route.routeRoot.activeSelf);
            Assert.IsFalse(route.TryReveal(session, Click));
            Tick(5); Assert.AreEqual(3, notifications);
            Assert.AreEqual(2, session.State.CompletedPuzzles.Count);
        }

        [Test] public void TwoDiscoveredRoutesRequireTheirOwnClicksAndStableCompletionIds()
        {
            var other = Child("SecondObserver").AddComponent<ElderHiddenRoute>();
            other.session = session; other.requiredClueId = ClueId; other.routeId = "elder_click_test_route_b";
            other.routeRoot = Child("SecondMarks");
            var otherWall = Child("SecondWall");
            otherWall.transform.localPosition = new Vector3(3, 1, 0); otherWall.AddComponent<BoxCollider>();
            other.closedBlockers = new[] { otherWall };
            other.Refresh(); Discover();
            Assert.IsTrue(other.IsDiscovered); Assert.IsFalse(other.TryReveal(session, Click));
            Assert.IsTrue(route.TryReveal(session, Click)); Tick(1.21f);
            Assert.IsFalse(other.IsRevealed); Assert.IsTrue(otherWall.activeSelf);
            Physics.SyncTransforms();
            Assert.IsTrue(other.TryReveal(session, view.WorldToScreenPoint(otherWall.transform.position)));
            FadeStep.Invoke(other, new object[] { 1.21f });
            Assert.IsTrue(other.IsRevealed);
            Assert.IsTrue(session.State.CompletedPuzzles.Contains(other.routeId));
        }

        [Test] public void EmptyOrClueAliasedRouteIdCannotUnlockAndUnsafeRootNeverDisablesObserver()
        {
            Discover(); route.routeId = "";
            Assert.IsFalse(route.TryReveal(session, Click));
            route.routeId = ClueId; Assert.IsFalse(route.TryReveal(session, Click)); Assert.IsFalse(route.IsRevealed);
            route.routeId = "elder_click_test_route_a";
            var realRoot = route.routeRoot; route.routeRoot = fixture;
            route.Refresh(); Assert.IsTrue(fixture.activeSelf); Assert.IsFalse(route.TryReveal(session, Click));
            route.routeRoot = realRoot; route.closedBlockers = new[] { fixture };
            route.Refresh(); Assert.IsTrue(fixture.activeSelf); Assert.IsFalse(route.TryReveal(session, Click));
        }

        [Test] public void DisablingDuringFadeRestoresSharedMaterialAndRetainsUncompletedWall()
        {
            Discover(); Assert.IsTrue(route.TryReveal(session, Click)); Tick(.5f);
            route.enabled = false;
            Assert.AreSame(shared, wallRenderer.sharedMaterial);
            Assert.IsTrue(wall.activeSelf); Assert.IsFalse(route.IsFading);
            Assert.IsFalse(session.State.CompletedPuzzles.Contains(route.routeId));
            route.enabled = true; Assert.IsTrue(route.TryReveal(session, Click)); Tick(1.21f);
            Assert.IsTrue(route.IsRevealed);
        }

        [UnityTest] public IEnumerator ForeignSessionAndCameraCannotControlThisScenesWall()
        {
            Discover();
            var foreign = SceneManager.CreateScene("ElderHiddenRouteForeign_" + System.Guid.NewGuid().ToString("N"));
            var foreignObject = new GameObject("ForeignSession"); foreignObject.SetActive(false);
            SceneManager.MoveGameObjectToScene(foreignObject, foreign);
            var foreignSession = foreignObject.AddComponent<GameSession>(); foreignSession.enabled = false;
            foreignSession.startingAge = LifeAge.Elder;
            foreignObject.SetActive(true); foreignSession.State.Mode = WorldMode.Side;
            foreignSession.State.CompletedPuzzles.Add(ClueId);
            Assert.IsFalse(route.TryReveal(foreignSession, Click));
            var original = route.session; route.session = foreignSession;
            Assert.IsFalse(route.TryReveal(foreignSession, Click)); route.session = original;
            var foreignCamera = foreignObject.AddComponent<Camera>();
            session.sideCamera = foreignCamera;
            Assert.IsFalse(route.TryReveal(session, Click)); session.sideCamera = view;
            Assert.IsTrue(wall.activeSelf);
            Object.Destroy(foreignObject);
            yield return SceneManager.UnloadSceneAsync(foreign);
        }

        [Test] public void CancelShortcutWinsEvenWhenWallClickHits()
        {
            Discover();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R)); InputSystem.Update();
                Assert.IsFalse(route.TryReveal(session, Click));
                Assert.IsFalse(route.IsFading); Assert.IsTrue(wall.activeSelf);
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }
    }
}
