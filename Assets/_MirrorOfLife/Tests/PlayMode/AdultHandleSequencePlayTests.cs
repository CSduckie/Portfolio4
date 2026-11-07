using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Tests
{
    // Saved Level03 input regressions. Clear room stations are fixture teleports, not route traversal.
    // E/click/Escape/C run through real InputSystem/Update. phaseTime is READ ONLY.
    // AdultSuitcaseTestFlow is reused only for waiting, never for API-driven pickup/packing.
    public sealed class AdultHandleSequencePlayTests
    {
        private const float Step = 1f / 60f;
        private const float PositionTolerance = .00002f;
        private const string ModelPath = "Assets/_MirrorOfLife/Art/AdultRoom/Models/SuitcaseConnected/Pickup_suitcase.fbx";
        private const string ModelSha = "a01326957128be896f581d31274e507da133aff22acb17052da2758ba0c12b7d";
        private static readonly FieldInfo PhaseClock = typeof(AdultSuitcasePickup).GetField("phaseTime", BindingFlags.Instance | BindingFlags.NonPublic);
        [Serializable] private sealed class MotionContract
        {
            public string sourceSHA256 = "", modelPath = "";
            public float[] closedQuaternion = new float[0], openQuaternion = new float[0];
            public float[] handleExtendedLocalPosition = new float[0], handleRetractedLocalPosition = new float[0];
            public float[] handleRetractionOffset = new float[0];
            public float handleSeconds = 0;
        }
        private GameSession session;
        private AdultSuitcaseController owner;
        private AdultSuitcasePickup pickup;
        private RoomInteractor user;
        private CharacterController actor;
        private LabInteractable caseProp, documents;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] keys = new Key[0];
        private ushort buttons;
        private int inputFrames;
        private float oldCaptureDelta, eyeHeight;
        private bool changedCaptureDelta;
        private MotionContract contract;
        private Vector3 extended, retracted;
        private Quaternion lidClosed, lidOpen;
        private float Clock { get { return (float)PhaseClock.GetValue(pickup); } }

        [UnitySetUp] public IEnumerator Setup()
        {
            oldCaptureDelta = Time.captureDeltaTime; changedCaptureDelta = true;
            Time.captureDeltaTime = Step; // Observe both .25 s stages without skipping them on a slow CI frame.
            string project = Directory.GetParent(Application.dataPath).FullName;
            string contractPath = Path.Combine(project, "Documentation/Verification/AdultCaseConnected_20261027/ImportedMotionContract.json");
            Assert.IsTrue(File.Exists(contractPath), "The measured Connected motion contract must be delivered first.");
            contract = JsonUtility.FromJson<MotionContract>(File.ReadAllText(contractPath));
            Assert.IsNotNull(contract); Assert.AreEqual(ModelPath, contract.modelPath);
            Assert.AreEqual(ModelSha, contract.sourceSHA256.ToLowerInvariant());
            using (var sha = SHA256.Create()) using (var stream = File.OpenRead(Path.Combine(project, ModelPath)))
                Assert.AreEqual(ModelSha, BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant());
            Assert.AreEqual(.25f, contract.handleSeconds, .000001f);
            extended = V(contract.handleExtendedLocalPosition); retracted = V(contract.handleRetractedLocalPosition);
            lidClosed = Q(contract.closedQuaternion); lidOpen = Q(contract.openQuaternion);
            Assert.Less(Vector3.Distance(retracted - extended, V(contract.handleRetractionOffset)), PositionTolerance);
            Assert.Greater(Vector3.Distance(extended, retracted), .1f, "Do not pass this test with a zero-length handle motion.");
            Assert.IsNotNull(PhaseClock);
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            Assert.AreEqual(LifeAge.Adult, session.State.Age); Assert.AreEqual(WorldMode.Room, session.State.Mode);
            owner = session.adultSuitcase; Assert.IsNotNull(owner); pickup = owner.roomPickup; Assert.IsNotNull(pickup);
            Assert.IsTrue(pickup.enablePackingWorkflow); Assert.IsNotNull(pickup.handleSlide);
            string reason; Assert.IsTrue(pickup.ValidateConfiguration(out reason), reason);
            Assert.Less(Vector3.Distance(pickup.retractedLocalOffset, V(contract.handleRetractionOffset)), PositionTolerance);
            Assert.Less(Quaternion.Angle(pickup.lidPivot.localRotation * Quaternion.Euler(pickup.lidOpenEuler), lidOpen), .002f);
            user = session.checkpoints.interactor; actor = session.room.GetComponent<CharacterController>();
            caseProp = pickup.GetComponent<LabInteractable>();
            documents = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None).Single(p =>
                p.gameObject.scene == session.gameObject.scene && p.itemId == owner.documentsItemId);
            session.side.enabled = false; session.room.enabled = false; // Isolated input fixture; leave interactor/animation Update enabled.
            user.enabled = true; owner.enabled = true; session.enabled = true;
            eyeHeight = session.room.view.position.y - session.room.transform.position.y;
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.onBeforeUpdate += PushInput; InputSystem.onAfterUpdate += SelectInput;
            Stand(new Vector2(3.25f, 2.3f)); Aim(caseProp.GetComponent<Collider>().bounds.center);
            yield return InputFrames(2);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.WorldClosed, pickup.Phase);
            AssertPose(lidClosed, extended); AssertUnavailable();
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            try
            {
                InputSystem.onBeforeUpdate -= PushInput; InputSystem.onAfterUpdate -= SelectInput;
                if (session != null) session.CancelAdultOperations();
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                if (mouse != null) InputSystem.RemoveDevice(mouse);
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
            finally { if (changedCaptureDelta) Time.captureDeltaTime = oldCaptureDelta; }
            yield return null;
        }

        [UnityTest] public IEnumerator RealInputRetractsBeforeOpeningAndExtendsOnlyAfterClosedBeforeCommit()
        {
            yield return BeginOpening();
            bool sawRetraction = false, sawOpeningLid = false;
            float deadline = Time.realtimeSinceStartup + pickup.openSeconds + 8f;
            while (pickup.Phase == AdultSuitcasePickup.PackingPhase.Opening && Time.realtimeSinceStartup < deadline)
            {
                AssertUnavailable(); Assert.IsTrue(pickup.OwnsRoomInput);
                if (Clock < contract.handleSeconds - .00001f)
                {
                    AssertLid(lidClosed); sawRetraction |= HandleBetweenEndpoints();
                }
                else
                {
                    AssertHandle(retracted); sawOpeningLid |= Quaternion.Angle(lidClosed, pickup.lidPivot.localRotation) > .2f;
                }
                yield return null;
            }
            Assert.IsTrue(sawRetraction, "Observe actual retracting frames, not only the final pose.");
            Assert.IsTrue(sawOpeningLid, "The lid must move after retraction.");
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Open, pickup.Phase); AssertPose(lidOpen, retracted);
            yield return TakeDocuments(); yield return BeginPacking();
            yield return AdultSuitcaseTestFlow.WaitFor(pickup, AdultSuitcasePickup.PackingPhase.Closing, pickup.packSeconds);
            bool sawClosingLid = false, sawExtension = false;
            deadline = Time.realtimeSinceStartup + pickup.closeSeconds + 8f;
            while (pickup.Phase == AdultSuitcasePickup.PackingPhase.Closing && Time.realtimeSinceStartup < deadline)
            {
                AssertUnavailable(); Assert.IsTrue(pickup.OwnsRoomInput);
                if (Clock < Mathf.Max(.05f, pickup.closeSeconds) - .00001f)
                {
                    AssertHandle(retracted);
                    sawClosingLid |= Quaternion.Angle(lidClosed, pickup.lidPivot.localRotation) > .2f &&
                        Quaternion.Angle(lidOpen, pickup.lidPivot.localRotation) > .2f;
                }
                else { AssertLid(lidClosed); sawExtension |= HandleBetweenEndpoints(); }
                yield return null;
            }
            Assert.IsTrue(sawClosingLid); Assert.IsTrue(sawExtension, "Do not commit inventory at lid-closed time.");
            AssertCollected(); AssertPose(lidClosed, extended);
        }

        [UnityTest] public IEnumerator RetractionPauseFreezesBothPartsAndRealCancelRestoresClosedExtendedHome()
        {
            Vector3 home = pickup.transform.position;
            yield return BeginOpening();
            yield return WaitClock(AdultSuitcasePickup.PackingPhase.Opening, .08f);
            Assert.IsTrue(HandleBetweenEndpoints()); AssertLid(lidClosed);
            yield return PauseAndResume(AdultSuitcasePickup.PackingPhase.Opening);
            Assert.IsTrue(HandleBetweenEndpoints());
            yield return Press(Key.C);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.WorldClosed, pickup.Phase);
            AssertPose(lidClosed, extended); AssertUnavailable();
            Assert.IsFalse(pickup.WaitingForClearHome); Assert.IsFalse(pickup.OwnsRoomInput);
            Assert.Less(Vector3.Distance(home, pickup.transform.position), .001f);
            Assert.IsTrue(caseProp.GetComponent<Collider>().enabled);
        }

        [UnityTest] public IEnumerator ExtensionPauseAndLastFrameCancelKeepFilesThenAllowExactlyOneRetryCommit()
        {
            yield return BeginOpening();
            yield return AdultSuitcaseTestFlow.WaitFor(pickup, AdultSuitcasePickup.PackingPhase.Open, pickup.openSeconds + contract.handleSeconds);
            yield return TakeDocuments(); yield return BeginPacking();
            yield return AdultSuitcaseTestFlow.WaitFor(pickup, AdultSuitcasePickup.PackingPhase.Closing, pickup.packSeconds);
            float close = Mathf.Max(.05f, pickup.closeSeconds);
            yield return WaitClock(AdultSuitcasePickup.PackingPhase.Closing, close + .035f);
            Assert.IsTrue(HandleBetweenEndpoints()); AssertLid(lidClosed);
            yield return PauseAndResume(AdultSuitcasePickup.PackingPhase.Closing);
            // Read the clock only. C is queued for the last actual Update before/at the commit boundary.
            float total = close + contract.handleSeconds;
            yield return WaitClock(AdultSuitcasePickup.PackingPhase.Closing, total - Step * 1.5f);
            Assert.Less(Clock, total); AssertUnavailable();
            yield return Press(Key.C);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Open, pickup.Phase);
            AssertPose(lidOpen, retracted); AssertUnavailable();
            Assert.IsTrue(session.State.CanUse(owner.documentsItemId)); Assert.IsFalse(pickup.OwnsRoomInput);
            yield return BeginPacking();
            yield return AdultSuitcaseTestFlow.WaitFor(pickup, AdultSuitcasePickup.PackingPhase.Collected,
                pickup.packSeconds + pickup.closeSeconds + contract.handleSeconds);
            AssertCollected(); AssertPose(lidClosed, extended);
            yield return Press(Key.E); yield return Click();
            AssertCollected(); // Repeated input cannot duplicate the committed case.
        }

        private IEnumerator BeginOpening()
        {
            Aim(caseProp.GetComponent<Collider>().bounds.center); AssertRay(caseProp);
            yield return Press(Key.E);
            Assert.IsTrue(pickup.IsHeld); Assert.IsNull(user.HeldProp); AssertUnavailable();
            AimDirection(Vector3.back); yield return Click();
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Opening, pickup.Phase);
        }
        private IEnumerator TakeDocuments()
        {
            Stand(new Vector2(2f, 2.65f)); Aim(documents.GetComponent<Collider>().bounds.center); AssertRay(documents);
            yield return Press(Key.E); Assert.IsTrue(session.State.CanUse(owner.documentsItemId));
            Assert.IsFalse(documents.GetComponent<Collider>().enabled);
            Stand(new Vector2(3.25f, 2.3f)); Aim(caseProp.GetComponent<Collider>().bounds.center); AssertRay(caseProp);
        }
        private IEnumerator BeginPacking()
        {
            Aim(caseProp.GetComponent<Collider>().bounds.center); AssertRay(caseProp); yield return Press(Key.E);
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Packing, pickup.Phase); AssertUnavailable();
        }
        private IEnumerator WaitClock(AdultSuitcasePickup.PackingPhase phase, float time)
        {
            float deadline = Time.realtimeSinceStartup + time + 8f;
            while (pickup.Phase == phase && Clock < time && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(phase, pickup.Phase); Assert.GreaterOrEqual(Clock, time);
        }
        private IEnumerator PauseAndResume(AdultSuitcasePickup.PackingPhase phase)
        {
            yield return Press(Key.Escape); Assert.IsTrue(session.MenuOpen); Assert.AreEqual(phase, pickup.Phase);
            float clock = Clock; Quaternion lid = pickup.lidPivot.localRotation; Vector3 handle = pickup.handleSlide.localPosition;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.AreEqual(phase, pickup.Phase); Assert.AreEqual(clock, Clock);
            Assert.Less(Quaternion.Angle(lid, pickup.lidPivot.localRotation), .001f);
            Assert.Less(Vector3.Distance(handle, pickup.handleSlide.localPosition), .000001f); AssertUnavailable();
            yield return Press(Key.Escape); Assert.IsFalse(session.MenuOpen); Assert.AreEqual(phase, pickup.Phase);
        }
        private void AssertUnavailable()
        {
            Assert.IsFalse(owner.IsCollected); Assert.IsFalse(pickup.IsPacked);
            Assert.IsFalse(owner.inventorySuitcase.gameObject.activeInHierarchy);
        }
        private void AssertCollected()
        {
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Collected, pickup.Phase);
            Assert.IsTrue(owner.IsCollected); Assert.IsTrue(pickup.IsPacked);
            Assert.IsFalse(caseProp.GetComponent<Collider>().enabled);
            Assert.IsTrue(session.State.CanUse(owner.documentsItemId));
            Assert.AreEqual(1, session.State.OwnedItems.Count(id => id == owner.suitcaseItemId));
            Assert.IsFalse(pickup.OwnsRoomInput);
        }
        private void AssertPose(Quaternion lid, Vector3 handle) { AssertLid(lid); AssertHandle(handle); }
        private void AssertLid(Quaternion q) { Assert.Less(Quaternion.Angle(q, pickup.lidPivot.localRotation), .002f); }
        private void AssertHandle(Vector3 p) { Assert.Less(Vector3.Distance(p, pickup.handleSlide.localPosition), PositionTolerance); }
        private bool HandleBetweenEndpoints()
        {
            Vector3 p = pickup.handleSlide.localPosition;
            return Vector3.Distance(p, extended) > .0001f && Vector3.Distance(p, retracted) > .0001f;
        }
        private void Stand(Vector2 p)
        {
            actor.enabled = false; session.room.transform.position = new Vector3(p.x, .065f, p.y);
            actor.enabled = true; Physics.SyncTransforms(); actor.Move(Vector3.down * .12f);
            Assert.IsTrue(actor.isGrounded, "The measured fixture station must have physical floor support.");
        }
        private void Aim(Vector3 target)
        {
            Vector3 eye = session.room.transform.position + Vector3.up * eyeHeight;
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(target - eye, Vector3.up));
        }
        private void AimDirection(Vector3 direction)
        {
            Vector3 eye = session.room.transform.position + Vector3.up * eyeHeight;
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(direction, Vector3.up));
        }
        private void AssertRay(LabInteractable expected)
        {
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(user.view.transform.position, user.view.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(expected, hit.collider.GetComponentInParent<LabInteractable>());
        }
        private static Vector3 V(float[] a) { Assert.AreEqual(3, a.Length); return new Vector3(a[0], a[1], a[2]); }
        private static Quaternion Q(float[] a) { Assert.AreEqual(4, a.Length); return new Quaternion(a[0], a[1], a[2], a[3]); }
        private void PushInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            if (mouse != null) InputSystem.QueueStateEvent(mouse, new MouseState { buttons = buttons });
        }
        private void SelectInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) keyboard.MakeCurrent(); if (mouse != null) mouse.MakeCurrent(); inputFrames++;
        }
        private IEnumerator InputFrames(int count)
        {
            int target = inputFrames + count; float deadline = Time.realtimeSinceStartup + 8f;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "Real input updates did not advance.");
        }
        private IEnumerator Press(params Key[] requested)
        {
            keys = requested; yield return InputFrames(2); keys = new Key[0]; yield return InputFrames(2);
        }
        private IEnumerator Click()
        {
            buttons = 1; yield return InputFrames(2); buttons = 0; yield return InputFrames(2);
        }
    }
}
