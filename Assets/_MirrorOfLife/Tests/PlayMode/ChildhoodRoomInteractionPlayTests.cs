#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    /// <summary>Exercises the imported controller through the normal room E interaction.</summary>
    public sealed class ChildhoodRoomInteractionPlayTests
    {
        private const string DrawerControllerPath =
            "Assets/_MirrorOfLife/Art/ChildhoodRoom/UnityIndependent/Generated/Controllers/Child_BedsideTable_Drawer.controller";
        private static readonly Vector3 FixturePosition = new Vector3(1000, 10, 1000);
        private GameSession session;
        private RoomInteractor interactor;
        private GameObject fixture;
        private Camera aimCamera, originalView;
        private RuntimeAnimatorController drawerController;
        private Keyboard keyboard, originalKeyboard;
        private Key[] requestedKeys = new Key[0];
        private int inputFrames;
        private bool originalInteractorEnabled, originalRoomEnabled, originalSideEnabled;

        private sealed class Drawer
        {
            public Transform Root, Motion;
            public Animator Animator;
            public Collider Hit;
            public LabInteractable Lab;
            public AnimatedRoomFurniture Furniture;
        }

        [UnitySetUp]
        public IEnumerator Setup()
        {
            keyboard = null;
            originalKeyboard = null;
            fixture = null;
            interactor = null;
            originalView = null;
            session = null;
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level1TestScene");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            Assert.AreEqual(LifeAge.Child, session.State.Age);
            Assert.AreEqual(WorldMode.Room, session.State.Mode);
            Assert.IsTrue(session.RoomInputActive);
            drawerController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(DrawerControllerPath);
            Assert.IsNotNull(drawerController,
                "Import the childhood UnityIndependent package before running this regression suite: " + DrawerControllerPath);

            originalRoomEnabled = session.room.enabled;
            originalSideEnabled = session.side.enabled;
            session.room.enabled = false;
            session.side.enabled = false;
            interactor = session.checkpoints.interactor;
            Assert.IsNotNull(interactor);
            originalView = interactor.view;
            originalInteractorEnabled = interactor.enabled;
            fixture = new GameObject("ChildhoodRoomInteraction_TestFixture");
            fixture.transform.position = FixturePosition;
            aimCamera = NewChild("IsolatedRaycastCamera", fixture.transform).AddComponent<Camera>();
            aimCamera.enabled = false;
            interactor.view = aimCamera;
            interactor.enabled = true;
            originalKeyboard = Keyboard.current;
            keyboard = InputSystem.AddDevice<Keyboard>();
            requestedKeys = new Key[0];
            inputFrames = 0;
            InputSystem.onBeforeUpdate += PushInput;
            InputSystem.onAfterUpdate += SelectKeyboard;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput;
            InputSystem.onAfterUpdate -= SelectKeyboard;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (originalKeyboard != null && originalKeyboard.added) originalKeyboard.MakeCurrent();
            if (interactor != null)
            {
                interactor.view = originalView;
                interactor.enabled = originalInteractorEnabled;
            }
            if (session != null && originalView != null)
            {
                session.room.enabled = originalRoomEnabled;
                session.side.enabled = originalSideEnabled;
            }
            if (fixture != null) Object.Destroy(fixture);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RealETogglesOnlyTheAimedPartAndRepeatedPressesSetTheFinalPose()
        {
            var first = MakeDrawer("FirstDrawer", Vector3.zero);
            var second = MakeDrawer("SecondDrawer", Vector3.right * 3);
            yield return AimAt(first.Hit);
            Assert.IsTrue(first.Furniture.IsConfigured);
            Vector3 closed = first.Motion.localPosition;
            Vector3 secondClosed = second.Motion.localPosition;

            yield return Press(Key.E);
            Assert.IsTrue(first.Furniture.IsOpen);
            Assert.IsFalse(second.Furniture.IsOpen);
            Settle(first, "OpenIdle");
            Assert.That(Vector3.Distance(closed, first.Motion.localPosition), Is.GreaterThan(.2f),
                "E must play the imported drawer motion, rather than only change a bool.");
            AssertPosition(secondClosed, second.Motion.localPosition, "The other drawer must remain closed.");
            Assert.That(Quaternion.Angle(Quaternion.identity, first.Motion.localRotation), Is.LessThan(.01f));

            yield return AimAt(first.Hit);
            yield return Press(Key.E);
            Assert.IsFalse(first.Furniture.IsOpen);
            Settle(first, "Closed");
            AssertPosition(closed, first.Motion.localPosition, "A second E must return to the closed pose.");

            // Freeze this fixture's clock so even a slow runner sends E before the clip ends.
            // The imported controller finishes Opening, then honors the requested close.
            first.Animator.speed = 0;
            yield return Press(Key.E);
            first.Animator.Update(0);
            Assert.IsTrue(first.Animator.GetCurrentAnimatorStateInfo(0).IsName("Opening"));
            yield return Press(Key.E);
            Assert.IsFalse(first.Furniture.IsOpen);
            first.Animator.speed = 1;
            Settle(first, "Closed");
            AssertPosition(closed, first.Motion.localPosition, "An E during opening must eventually close the drawer.");

            first.Animator.speed = 0;
            yield return Press(Key.E);
            yield return Press(Key.E);
            yield return Press(Key.E);
            Assert.IsTrue(first.Furniture.IsOpen);
            first.Animator.speed = 1;
            Settle(first, "OpenIdle");
            yield return AimAt(first.Hit);
            yield return Press(Key.E);
            Settle(first, "Closed");
            AssertPosition(closed, first.Motion.localPosition, "The last E must win after queued toggles.");
            Assert.IsFalse(second.Furniture.IsOpen);
            AssertPosition(secondClosed, second.Motion.localPosition, "Repeated E must not animate sibling parts.");
        }

        [UnityTest]
        public IEnumerator RealEOnEitherCabinetDoorSynchronizesOnlyItsPairAndReversesTogether()
        {
            const string controllers = "Assets/_MirrorOfLife/Art/ChildhoodRoom/UnityIndependent/Generated/Controllers/";
            var leftController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllers + "Child_Wardrobe_Door_L.controller");
            var rightController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllers + "Child_Wardrobe_Door_R.controller");
            Assert.IsNotNull(leftController); Assert.IsNotNull(rightController);
            var left = MakeDrawer("WardrobeLeft", Vector3.zero, leftController);
            var right = MakeDrawer("WardrobeRight", Vector3.right * 3, rightController);
            var drawer = MakeDrawer("WardrobeDrawer", Vector3.right * 6);
            var otherLeft = MakeDrawer("ToyCabinetLeft", Vector3.right * 9, leftController);
            var otherRight = MakeDrawer("ToyCabinetRight", Vector3.right * 12, rightController);
            var cabinet = NewChild("Wardrobe", fixture.transform).transform;
            var otherCabinet = NewChild("ToyCabinet", fixture.transform).transform;
            Pair(left, right, cabinet, ChildhoodCabinetDoor.WardrobeLeft, ChildhoodCabinetDoor.WardrobeRight);
            Pair(otherLeft, otherRight, otherCabinet, ChildhoodCabinetDoor.ToyCabinetLeft, ChildhoodCabinetDoor.ToyCabinetRight);
            drawer.Root.SetParent(cabinet, true);
            Quaternion leftClosed = left.Motion.localRotation, rightClosed = right.Motion.localRotation;

            yield return AimAt(left.Hit);
            yield return Press(Key.E);
            Assert.IsTrue(left.Furniture.IsOpen); Assert.IsTrue(right.Furniture.IsOpen);
            Assert.IsFalse(drawer.Furniture.IsOpen);
            Assert.IsFalse(otherLeft.Furniture.IsOpen); Assert.IsFalse(otherRight.Furniture.IsOpen);
            Settle(left, "OpenIdle"); Settle(right, "OpenIdle");
            Assert.Greater(Quaternion.Angle(leftClosed, left.Motion.localRotation), 20f);
            Assert.Greater(Quaternion.Angle(rightClosed, right.Motion.localRotation), 20f);

            yield return AimAt(right.Hit);
            left.Animator.speed = right.Animator.speed = 0f;
            yield return Press(Key.E);
            Assert.IsFalse(left.Furniture.IsOpen); Assert.IsFalse(right.Furniture.IsOpen);
            yield return Press(Key.E);
            Assert.IsTrue(left.Furniture.IsOpen); Assert.IsTrue(right.Furniture.IsOpen);
            yield return Press(Key.E);
            Assert.IsFalse(left.Furniture.IsOpen); Assert.IsFalse(right.Furniture.IsOpen);
            left.Animator.speed = right.Animator.speed = 1f;
            Settle(left, "Closed"); Settle(right, "Closed");
            Assert.Less(Quaternion.Angle(leftClosed, left.Motion.localRotation), .01f);
            Assert.Less(Quaternion.Angle(rightClosed, right.Motion.localRotation), .01f);
            Assert.IsTrue(drawer.Lab.Interact(interactor));
            Assert.IsTrue(drawer.Furniture.IsOpen, "The same cabinet's drawer stays independently interactive.");
            Assert.IsFalse(left.Furniture.IsOpen); Assert.IsFalse(right.Furniture.IsOpen);
            Assert.IsFalse(otherLeft.Furniture.IsOpen); Assert.IsFalse(otherRight.Furniture.IsOpen);
        }

        [UnityTest]
        public IEnumerator InvalidDoorPairRejectsAtomicallyInsteadOfOpeningAnotherCabinetOrDrawer()
        {
            var left = MakeDrawer("Left", Vector3.zero);
            var right = MakeDrawer("Right", Vector3.right * 3);
            var firstCabinet = NewChild("CabinetOne", fixture.transform).transform;
            var secondCabinet = NewChild("CabinetTwo", fixture.transform).transform;
            Pair(left, right, firstCabinet, ChildhoodCabinetDoor.WardrobeLeft, ChildhoodCabinetDoor.WardrobeRight);
            right.Root.SetParent(secondCabinet, true);
            right.Furniture.cabinetRoot = secondCabinet;
            yield return null;
            Assert.IsFalse(left.Lab.Interact(interactor), "An explicit reference must not bridge different cabinets.");
            Assert.IsFalse(left.Furniture.IsOpen); Assert.IsFalse(right.Furniture.IsOpen);

            right.Root.SetParent(firstCabinet, true);
            right.Furniture.cabinetRoot = firstCabinet;
            right.Furniture.doorRole = ChildhoodCabinetDoor.None;
            Assert.IsFalse(left.Lab.Interact(interactor), "A drawer cannot be an opposite door.");
            Assert.IsFalse(left.Furniture.IsOpen); Assert.IsFalse(right.Furniture.IsOpen);
            right.Furniture.doorRole = ChildhoodCabinetDoor.ToyCabinetRight;
            Assert.IsFalse(left.Lab.Interact(interactor), "Different cabinet door families cannot be paired.");
            right.Furniture.doorRole = ChildhoodCabinetDoor.WardrobeRight;
            right.Furniture.pairedDoor = null;
            Assert.IsFalse(left.Lab.Interact(interactor), "A one-way stale reference is rejected before changing either Animator.");
            Assert.IsFalse(left.Furniture.IsOpen); Assert.IsFalse(right.Furniture.IsOpen);
        }

        [UnityTest]
        public IEnumerator ChildhoodSelectionUsesLocalSilhouetteWithoutRecoloringTheMeshAndLeavesOtherAgesAlone()
        {
            var drawer = MakeDrawer("OutlinedDrawer", Vector3.zero);
            var renderer = drawer.Hit.GetComponent<Renderer>();
            drawer.Lab.visual = renderer;
            var source = drawer.Hit.GetComponent<MeshFilter>().sharedMesh;
            var normals = source.normals;
            var originalMaterial = renderer.sharedMaterial;
            var highlight = drawer.Motion.gameObject.AddComponent<ChildhoodRoomHighlight>();
            highlight.session = session;
            highlight.outlineShader = AssetDatabase.LoadAssetAtPath<Shader>(
                "Assets/_MirrorOfLife/Art/ChildhoodRoom/Shaders/ChildhoodInteractionOutline.shader");
            Assert.IsNotNull(highlight.outlineShader);
            Assert.AreEqual(1.25f, highlight.widthPixels);
            Assert.IsFalse(highlight.IsSelected, "Unselected imported props must have no outline.");
            var before = new MaterialPropertyBlock(); renderer.GetPropertyBlock(before);
            drawer.Lab.Highlight(true);
            Assert.IsTrue(highlight.IsSelected);
            yield return null;
            var after = new MaterialPropertyBlock(); renderer.GetPropertyBlock(after);
            Assert.AreEqual(before.GetColor("_EmissionColor"), after.GetColor("_EmissionColor"));
            Assert.AreSame(originalMaterial, renderer.sharedMaterial);
            CollectionAssert.AreEqual(normals, source.normals, "Smoothing must only affect the private outline copy.");
            drawer.Lab.Highlight(false);
            Assert.IsFalse(highlight.IsSelected);
            Assert.IsTrue(session.State.TryGrow(LifeAge.Child, "outline-age-isolation"));
            drawer.Lab.Highlight(true);
            Assert.IsFalse(highlight.OwnsHighlight);
            Assert.IsFalse(highlight.IsSelected);
            renderer.GetPropertyBlock(after);
            Assert.That(Vector4.Distance((Vector4)new Color(.2f, .45f, .45f),
                (Vector4)after.GetColor("_EmissionColor")), Is.LessThan(0.0001f),
                "Existing non-child highlighting must retain its previous behavior.");
        }

        [UnityTest]
        public IEnumerator PairedDoorHighlightFollowsEitherRayTargetAndClearsWithoutAffectingDrawers()
        {
            var left = MakeDrawer("OutlinePairLeft", Vector3.zero);
            var right = MakeDrawer("OutlinePairRight", Vector3.right * 3);
            var drawer = MakeDrawer("IndependentOutlinedDrawer", Vector3.right * 6);
            var cabinet = NewChild("OutlinedWardrobe", fixture.transform).transform;
            Pair(left, right, cabinet, ChildhoodCabinetDoor.WardrobeLeft, ChildhoodCabinetDoor.WardrobeRight);
            drawer.Root.SetParent(cabinet, true);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(
                "Assets/_MirrorOfLife/Art/ChildhoodRoom/Shaders/ChildhoodInteractionOutline.shader");
            Assert.IsNotNull(shader);
            var leftHighlight = left.Motion.gameObject.AddComponent<ChildhoodRoomHighlight>();
            var rightHighlight = right.Motion.gameObject.AddComponent<ChildhoodRoomHighlight>();
            var drawerHighlight = drawer.Motion.gameObject.AddComponent<ChildhoodRoomHighlight>();
            foreach (var highlight in new[] { leftHighlight, rightHighlight, drawerHighlight })
            { highlight.session = session; highlight.outlineShader = shader; }

            yield return AimAt(left.Hit); yield return null;
            Assert.IsTrue(leftHighlight.IsSelected);
            Assert.IsFalse(rightHighlight.IsSelected, "Existing prefabs must retain independent highlighting until opted in.");
            leftHighlight.highlightPairedDoor = rightHighlight.highlightPairedDoor = true;
            yield return AimAt(right.Hit); yield return null;
            Assert.IsTrue(leftHighlight.IsSelected); Assert.IsTrue(rightHighlight.IsSelected);
            Assert.IsFalse(drawerHighlight.IsSelected);
            yield return AimAt(left.Hit); yield return null;
            Assert.IsTrue(leftHighlight.IsSelected); Assert.IsTrue(rightHighlight.IsSelected);
            yield return AimAt(drawer.Hit); yield return null;
            Assert.IsFalse(leftHighlight.IsSelected); Assert.IsFalse(rightHighlight.IsSelected);
            Assert.IsTrue(drawerHighlight.IsSelected, "A drawer sharing the cabinet is still independent.");

            yield return AimAt(right.Hit); yield return null;
            Assert.IsTrue(leftHighlight.IsSelected); Assert.IsTrue(rightHighlight.IsSelected);
            leftHighlight.enabled = false;
            Assert.IsFalse(leftHighlight.IsSelected); Assert.IsFalse(rightHighlight.IsSelected,
                "Disabling either component must immediately clear the whole paired selection.");
            leftHighlight.enabled = true;
            yield return AimAt(drawer.Hit); yield return null;
            yield return AimAt(left.Hit); yield return null;
            Assert.IsTrue(leftHighlight.IsSelected); Assert.IsTrue(rightHighlight.IsSelected);
            right.Furniture.pairedDoor = null;
            yield return null; yield return null;
            Assert.IsFalse(leftHighlight.IsSelected); Assert.IsFalse(rightHighlight.IsSelected,
                "A broken pair must not leave the previously linked door outlined.");
        }

        [UnityTest]
        public IEnumerator LegacyRefreshAndSessionNotifyCannotOverwriteTheAnimatedMotionOrRootPose()
        {
            var drawer = MakeDrawer("DrawerWithLegacyLink", Vector3.zero);
            var link = NewChild("LegacyWorldLink", fixture.transform).AddComponent<WorldLink>();
            link.session = session;
            link.target = NewChild("SeparateLegacyTarget", fixture.transform).transform;
            link.restingPosition = FixturePosition + Vector3.right * 20;
            link.activePosition = FixturePosition + Vector3.right * 21;
            drawer.Lab.stageLinks = new[] { link };
            yield return AimAt(drawer.Hit);
            yield return Press(Key.E);
            drawer.Animator.Update(.35f);
            Vector3 motionPosition = drawer.Motion.localPosition;
            Quaternion motionRotation = drawer.Motion.localRotation;
            Vector3 rootPosition = drawer.Root.position;
            Quaternion rootRotation = drawer.Root.rotation;

            Assert.IsTrue(link.TrySet(1), "The legacy link must reach its nonzero state for this regression.");
            drawer.Lab.Refresh();
            session.Notify();
            AssertPosition(motionPosition, drawer.Motion.localPosition, "Refresh must leave animator translation untouched.");
            Assert.That(Quaternion.Angle(motionRotation, drawer.Motion.localRotation), Is.LessThan(.01f),
                "A legacy WorldLink state of 1 must never replace Motion with a world-space 45 degree rotation.");
            AssertPosition(rootPosition, drawer.Root.position, "The placed furniture root must remain fixed.");
            Assert.That(Quaternion.Angle(rootRotation, drawer.Root.rotation), Is.LessThan(.01f));
            Assert.IsTrue(drawer.Furniture.IsOpen);
            Settle(drawer, "OpenIdle");
            Assert.That(Vector3.Distance(Vector3.zero, drawer.Motion.localPosition), Is.GreaterThan(.2f));
        }

        [UnityTest]
        public IEnumerator RealEOnConsoleShowsExactDenialWithoutAcquiringItemsOrTouchingAnotherSession()
        {
            var other = MakeOtherSession();
            var otherSubtitle = ChildhoodRoomSubtitle.For(other);
            var subtitle = ChildhoodRoomSubtitle.For(session);
            subtitle.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var console = MakeConsole("ChildConsole", Vector3.zero);
            console.subtitle = otherSubtitle; // A stale cross-session reference must be corrected.
            session.State.Acquire("bubble_wand");
            var ownedBefore = new System.Collections.Generic.List<string>(session.State.OwnedItems);
            var otherOwnedBefore = new System.Collections.Generic.List<string>(other.State.OwnedItems);
            ItemStatus consoleBefore = session.State.Item("game_console");
            ItemStatus wandBefore = session.State.Item("bubble_wand");
            string messageBefore = other.Message;
            yield return AimAt(console.GetComponentInChildren<Collider>());
            yield return Press(Key.E);

            Assert.AreSame(subtitle, console.subtitle);
            Assert.IsTrue(subtitle.IsVisible);
            Assert.IsNotNull(subtitle.Label);
            Assert.AreEqual("你现在没做完作业，不可以玩。", ChildhoodGameConsole.DenialMessage);
            Assert.AreEqual(ChildhoodGameConsole.DenialMessage, subtitle.Label.text);
            Assert.IsFalse(subtitle.Label.raycastTarget);
            Assert.AreEqual(consoleBefore, session.State.Item("game_console"), "A room console must bypass legacy Acquire.");
            Assert.AreEqual(wandBefore, session.State.Item("bubble_wand"));
            CollectionAssert.AreEqual(ownedBefore, session.State.OwnedItems);
            CollectionAssert.AreEqual(otherOwnedBefore, other.State.OwnedItems);
            Assert.AreEqual(ItemStatus.Owned, other.State.Item("game_console"));
            Assert.AreEqual(LifeAge.Student, other.State.Age);
            Assert.AreEqual(messageBefore, other.Message);
            Assert.IsNull(otherSubtitle.Label, "Another session must not receive a subtitle canvas.");

            subtitle.Show(ChildhoodGameConsole.DenialMessage, .1f);
            yield return new WaitForSecondsRealtime(.15f);
            yield return null;
            Assert.IsFalse(subtitle.IsVisible, "The temporary reminder must expire.");
            yield return Press(Key.E);
            Assert.IsTrue(subtitle.IsVisible, "The console remains interactable after its reminder expires.");
            CollectionAssert.AreEqual(ownedBefore, session.State.OwnedItems);
        }

        [UnityTest]
        public IEnumerator FurnitureAndConsoleRejectWrongWorldAgeOwnerAndBlockedRoomInput()
        {
            var drawer = MakeDrawer("GuardedDrawer", Vector3.zero);
            var console = MakeConsole("GuardedConsole", Vector3.right * 3);
            var subtitle = ChildhoodRoomSubtitle.For(session);
            subtitle.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            console.subtitle = subtitle;
            yield return AimAt(drawer.Hit);
            session.State.Mode = WorldMode.Side;
            Assert.IsFalse(drawer.Furniture.TryInteract(interactor));
            Assert.IsFalse(console.TryInteract(interactor));
            yield return Press(Key.E);
            Assert.IsFalse(drawer.Furniture.IsOpen);
            Assert.IsFalse(subtitle.IsVisible);

            session.State.Mode = WorldMode.Room;
            yield return Press(Key.Escape);
            Assert.IsTrue(session.MenuOpen);
            Assert.IsFalse(session.RoomInputActive);
            Assert.IsFalse(drawer.Lab.Interact(interactor));
            Assert.IsFalse(console.GetComponent<LabInteractable>().Interact(interactor));
            Assert.IsFalse(drawer.Furniture.TryInteract(interactor));
            Assert.IsFalse(console.TryInteract(interactor));
            subtitle.Show(ChildhoodGameConsole.DenialMessage);
            yield return Press(Key.E);
            Assert.IsFalse(drawer.Furniture.IsOpen);
            Assert.IsFalse(subtitle.IsVisible);
            yield return Press(Key.Escape);
            Assert.IsFalse(session.MenuOpen);

            var foreignUser = NewChild("ForeignInteractor", fixture.transform).AddComponent<RoomInteractor>();
            foreignUser.enabled = false;
            foreignUser.session = MakeOtherSession();
            Assert.IsFalse(drawer.Furniture.TryInteract(foreignUser));
            Assert.IsFalse(console.TryInteract(foreignUser));
            Assert.IsTrue(session.State.TryGrow(LifeAge.Child, "childhood-room-test-only"));
            Assert.IsFalse(drawer.Furniture.TryInteract(interactor));
            Assert.IsFalse(console.TryInteract(interactor));
            Assert.IsFalse(drawer.Lab.Interact(interactor));
            Assert.IsFalse(console.GetComponent<LabInteractable>().Interact(interactor));
            yield return Press(Key.E);
            Assert.IsFalse(drawer.Furniture.IsOpen);
            Assert.IsFalse(subtitle.IsVisible);
            Assert.AreEqual(ItemStatus.Available, session.State.Item("game_console"));
        }

        private Drawer MakeDrawer(string name, Vector3 offset, RuntimeAnimatorController controller = null)
        {
            var root = NewChild(name, fixture.transform);
            root.SetActive(false);
            root.transform.localPosition = offset;
            root.transform.localRotation = Quaternion.Euler(0, 31, 0);
            var motion = NewChild("Motion", root.transform);
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh.name = "MeshWithChildCollider";
            mesh.transform.SetParent(motion.transform, false);
            mesh.transform.localScale = new Vector3(.7f, .6f, .5f);
            var animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller != null ? controller : drawerController;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            var lab = motion.AddComponent<LabInteractable>();
            lab.session = session;
            lab.kind = InteractionKind.Open;
            lab.displayName = name;
            var furniture = motion.AddComponent<AnimatedRoomFurniture>();
            furniture.animator = animator;
            furniture.displayName = "抽屉";
            root.SetActive(true);
            animator.Rebind();
            animator.Update(0);
            return new Drawer
            {
                Root = root.transform, Motion = motion.transform, Animator = animator,
                Hit = mesh.GetComponent<Collider>(), Lab = lab, Furniture = furniture
            };
        }

        private static void Pair(Drawer left, Drawer right, Transform cabinet,
            ChildhoodCabinetDoor leftRole, ChildhoodCabinetDoor rightRole)
        {
            left.Root.SetParent(cabinet, true); right.Root.SetParent(cabinet, true);
            left.Furniture.doorRole = leftRole; right.Furniture.doorRole = rightRole;
            left.Furniture.pairedDoor = right.Furniture; right.Furniture.pairedDoor = left.Furniture;
            left.Furniture.cabinetRoot = right.Furniture.cabinetRoot = cabinet;
        }

        private ChildhoodGameConsole MakeConsole(string name, Vector3 offset)
        {
            var root = NewChild(name, fixture.transform);
            root.SetActive(false);
            root.transform.localPosition = offset;
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh.transform.SetParent(root.transform, false);
            mesh.transform.localScale = Vector3.one * .6f;
            var lab = root.AddComponent<LabInteractable>();
            lab.session = session;
            lab.kind = InteractionKind.Acquire;
            lab.itemId = "game_console";
            lab.displayName = "游戏机";
            var console = root.AddComponent<ChildhoodGameConsole>();
            console.session = session;
            root.SetActive(true);
            return console;
        }

        private GameSession MakeOtherSession()
        {
            var root = NewChild("UnrelatedStudentSession", fixture.transform);
            root.SetActive(false);
            var other = root.AddComponent<GameSession>();
            other.enabled = false; // Awake owns state; no scene motors are needed for this independent owner.
            other.startingAge = LifeAge.Student;
            other.initialInventory = new[] { "game_console", "bubble_wand" };
            root.SetActive(true);
            Assert.IsNotNull(other.State);
            return other;
        }

        private IEnumerator AimAt(Collider target)
        {
            Physics.SyncTransforms();
            aimCamera.transform.SetPositionAndRotation(target.bounds.center - Vector3.forward * 2, Quaternion.identity);
            yield return null;
            Physics.SyncTransforms();
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(aimCamera.transform.position, aimCamera.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(target, hit.collider, "The isolated fixture camera must hit the intended child collider.");
        }

        private static void Settle(Drawer drawer, string state)
        {
            // Advance the real imported state machine without changing its clips, controller or speed.
            for (int i = 0; i < 80; i++)
            {
                drawer.Animator.Update(.1f);
                if (drawer.Animator.GetCurrentAnimatorStateInfo(0).IsName(state) && !drawer.Animator.IsInTransition(0))
                {
                    drawer.Animator.Update(.1f);
                    return;
                }
            }
            Assert.Fail("Imported drawer controller did not reach " + state + " after eight simulated seconds.");
        }

        private static GameObject NewChild(string name, Transform parent)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        private static void AssertPosition(Vector3 expected, Vector3 actual, string message)
        {
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(.001f), message);
        }

        private void PushInput()
        {
            if (keyboard != null && InputState.currentUpdateType == InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(requestedKeys));
        }

        private void SelectKeyboard()
        {
            if (keyboard != null && InputState.currentUpdateType == InputUpdateType.Dynamic)
            {
                keyboard.MakeCurrent();
                inputFrames++;
            }
        }

        private IEnumerator Press(Key key)
        {
            requestedKeys = new[] { key };
            int target = inputFrames + 2;
            float deadline = Time.realtimeSinceStartup + 5;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "The test keyboard did not receive a dynamic press update.");
            requestedKeys = new Key[0];
            target = inputFrames + 2;
            deadline = Time.realtimeSinceStartup + 5;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "The test keyboard did not receive a dynamic release update.");
        }
    }
}
#endif
