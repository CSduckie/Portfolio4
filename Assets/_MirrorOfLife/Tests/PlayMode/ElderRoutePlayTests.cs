using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Authored-route acceptance includes both a continuous original-spawn-to-End run
    // and focused tests that explicitly arrange segment starts.
    public sealed class ElderRoutePlayTests
    {
        private const float Step = .02f;
        private GameSession session;
        private RoomInteractor user;
        private CheckpointPoint[] checkpoints;
        private Keyboard keyboard;
        private Mouse pointer;
        private ushort pointerButtons;
        private Vector3 pointerWorld;
        private Key[] requestedKeys = new Key[0];
        private int inputFrames, startingRespawns;
        private float planeZ;
        private Vector3 lastMotorPosition;
        private string lastMotorSupport;
        private readonly HashSet<Collider> visitedSupport = new HashSet<Collider>();
        private readonly Dictionary<CarryableBlock, int> projectionUses = new Dictionary<CarryableBlock, int>();

        [UnitySetUp] public IEnumerator Setup()
        {
            StageTransfer.Clear();
            yield return SceneManager.LoadSceneAsync("Level04");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = session.side.enabled = session.room.enabled = false;
            user = session.checkpoints.interactor;
            user.enabled = session.sideInteractor.enabled = false;
            checkpoints = Object.FindObjectsByType<CheckpointPoint>(FindObjectsSortMode.None);
            startingRespawns = session.checkpoints.RespawnCount;
            planeZ = session.side.transform.position.z;
            Assert.AreEqual(LifeAge.Elder, session.State.Age);
            Assert.AreEqual(0, session.Profile.AllowedJumps);
            Assert.IsFalse(session.State.CaneEquipped);
            keyboard = InputSystem.AddDevice<Keyboard>();
            requestedKeys = new Key[0]; inputFrames = 0; visitedSupport.Clear(); projectionUses.Clear();
            pointer = null; pointerButtons = 0;
            InputSystem.onBeforeUpdate += PushInput;
            InputSystem.onAfterUpdate += SelectInput;
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            InputSystem.onBeforeUpdate -= PushInput;
            InputSystem.onAfterUpdate -= SelectInput;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (pointer != null) InputSystem.RemoveDevice(pointer);
            if (session != null)
            {
                session.CancelAdultOperations();
                if (user != null) { user.ReturnHeld(); user.enabled = false; }
            }
            StageTransfer.Clear();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }

        private T Named<T>(string name) where T : Component
        {
            var value = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .SingleOrDefault(item => item.name == name);
            Assert.IsNotNull(value, "Missing authored elder object: " + name);
            return value;
        }

        private string Context { get { return "position=" + session.side.transform.position +
            ", grounded=" + session.side.Grounded + ", checkpoint=" + session.checkpoints.CurrentPosition +
            ", message=" + session.Message; } }

        private float ActorClearance { get { var actor = session.side.GetComponent<CharacterController>();
            return actor.radius + actor.skinWidth + .12f; } }

        private float LeftInterior(Bounds ground)
        {
            Assert.Greater(ground.size.x, 2 * ActorClearance, "The landing must contain the unchanged player capsule.");
            return ground.min.x + Mathf.Min(ground.size.x * .5f, ActorClearance + .1f);
        }

        private float RightInterior(Bounds ground)
        {
            Assert.Greater(ground.size.x, 2 * ActorClearance, "The landing must contain the unchanged player capsule.");
            return ground.max.x - Mathf.Min(ground.size.x * .5f, ActorClearance + .25f);
        }

        private void AssertNoJumpOrRespawn()
        {
            Assert.AreEqual(startingRespawns, session.checkpoints.RespawnCount, "Unexpected recovery: " + Context);
            Assert.AreEqual(0, session.side.Air.JumpsUsed, "Elder route steps must never use a jump.");
            Assert.AreEqual(planeZ, session.side.transform.position.z, .001f);
        }

        private void Tick(float horizontal = 0)
        {
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            session.adultMouse.Tick();
            foreach (var block in session.adultMouse.targets) block.TickGravity(Step);
            session.projection.TickGravity(Step);
            lastMotorPosition = session.side.transform.position;
            lastMotorSupport = session.side.SupportCollider != null ? session.side.SupportCollider.name : "none";
            session.side.Tick(horizontal, false, Step);
            foreach (var point in checkpoints) point.Evaluate();
            if (session.side.SupportCollider != null) visitedSupport.Add(session.side.SupportCollider);
            AssertNoJumpOrRespawn();
        }

        private void Land()
        {
            for (int i = 0; i < 250 && !session.side.Grounded; i++) Tick();
            Assert.IsTrue(session.side.Grounded, "No safe landing: " + Context);
            AssertNoJumpOrRespawn();
        }

        private void Walk(float x)
        {
            Assert.IsTrue(session.SideInputActive, Context);
            int stalled = 0;
            for (int i = 0; i < 4000 && Mathf.Abs(session.side.transform.position.x - x) > .035f; i++)
            {
                float before = session.side.transform.position.x;
                Tick(Mathf.Sign(x - before));
                stalled = Mathf.Abs(session.side.transform.position.x - before) < .0005f ? stalled + 1 : 0;
                Assert.Less(stalled, 80, "Walking was blocked before x=" + x + ": " + Context);
            }
            Assert.AreEqual(x, session.side.transform.position.x, .09f, "Walk did not reach its target: " + Context);
            Land();
        }

        private IEnumerator WalkRecorded(float x, string stage)
        {
            string failure = null;
            try { Walk(x); }
            catch (AssertionException exception) { failure = exception.Message; }
            if (failure == null) { yield return null; yield break; }
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Documentation/Verification/ElderScale_20261020"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "blocked_" + stage);
            var actor = session.side.GetComponent<CharacterController>();
            string nearby = string.Join("\n", Physics.OverlapBox(lastMotorPosition + Vector3.up,
                new Vector3(2, 3, 2), Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore)
                .Select(c => c.name + ": " + c.bounds));
            File.WriteAllText(path + ".txt", stage + "\n" + failure + "\n" + Context +
                "\nLast pre-step position=" + lastMotorPosition + "; support=" + lastMotorSupport +
                "; landingDrop=" + session.side.LastLandingDrop + "; safeDrop=" + session.Profile.safeDrop +
                "; maxSlope=" + session.Profile.maxSlope + "; capsuleHeight=" + actor.height + "\nNearby solids:\n" + nearby);
            float until = Time.realtimeSinceStartup + .8f;
            while (Time.realtimeSinceStartup < until) { session.presentation.SyncMirrorView(); yield return null; }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path + ".png");
            yield return null; yield return null;
            Assert.Fail(failure + "\nBlocking evidence: " + path + ".txt / .png");
        }

        private void ArrangeSegmentStart(Vector3 feet)
        {
            session.CompleteTransition(WorldMode.Side);
            session.side.Teleport(feet + Vector3.up * .06f);
            Land();
            TestContext.Progress.WriteLine("Segment fixture begins at " + session.side.transform.position);
        }

        private void PushInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(requestedKeys));
            if (pointer != null && session != null && session.sideCamera != null)
                InputSystem.QueueStateEvent(pointer, new MouseState
                {
                    position = session.sideCamera.WorldToScreenPoint(pointerWorld),
                    buttons = pointerButtons
                });
        }

        private void SelectInput()
        {
            if (keyboard == null || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            keyboard.MakeCurrent();
            if (pointer != null) pointer.MakeCurrent();
            inputFrames++;
        }

        private IEnumerator InputFrames(int count)
        {
            int target = inputFrames + count;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (inputFrames < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(inputFrames, target, "The real keyboard/mouse input did not receive Dynamic input updates.");
            yield return null;
        }

        private void AimAtRoomProp(LabInteractable prop)
        {
            Physics.SyncTransforms();
            var solid = prop.GetComponent<Collider>();
            Assert.IsTrue(solid.enabled);
            var floor = Named<BoxCollider>("Floor").bounds;
            var actor = session.room.GetComponent<CharacterController>();
            Vector3 scale = session.room.transform.lossyScale;
            float radius = actor.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float height = actor.height * Mathf.Abs(scale.y);
            float eyeHeight = session.room.view.position.y - session.room.transform.position.y;
            Vector3 target = solid.bounds.center, eye = Vector3.zero;
            Quaternion look = Quaternion.identity;
            var targets = new List<Vector3> { target };
            var box = solid as BoxCollider;
            if (box != null)
            {
                targets.Add(box.transform.TransformPoint(box.center + Vector3.right * box.size.x * .3f));
                targets.Add(box.transform.TransformPoint(box.center - Vector3.right * box.size.x * .3f));
            }
            // Ejected sources keep their physical room positions and can occlude each
            // other. Arrange the fixture in a nearby clear aisle, as a player can do.
            var offsets = new[] { new Vector3(0, 0, -1.25f), new Vector3(-.8f, 0, -1.25f),
                new Vector3(.8f, 0, -1.25f), new Vector3(-1.25f, 0, -.65f),
                new Vector3(1.25f, 0, -.65f), new Vector3(-1.25f, 0, 0), new Vector3(1.25f, 0, 0) };
            bool found = false;
            var blockers = new HashSet<string>();
            foreach (Vector3 offset in offsets)
            {
                Vector3 feet = target + offset; feet.y = floor.max.y + .06f;
                if (feet.x - radius <= floor.min.x || feet.x + radius >= floor.max.x ||
                    feet.z - radius <= floor.min.z || feet.z + radius >= floor.max.z) continue;
                Vector3 center = feet + Vector3.Scale(actor.center, scale);
                float halfAxis = Mathf.Max(0, height * .5f - radius);
                var obstacles = Physics.OverlapCapsule(center - Vector3.up * halfAxis, center + Vector3.up * halfAxis,
                    radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Where(c => !c.transform.IsChildOf(session.room.transform)).ToArray();
                if (obstacles.Length > 0)
                {
                    foreach (var obstacle in obstacles) blockers.Add("standing: " + obstacle.name);
                    continue;
                }
                Vector3 candidateEye = feet + Vector3.up * eyeHeight;
                if (Physics.CheckSphere(candidateEye, .05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                foreach (Vector3 aim in targets)
                {
                    RaycastHit candidateHit;
                    if (!Physics.Raycast(candidateEye, (aim - candidateEye).normalized, out candidateHit,
                        session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (candidateHit.collider.GetComponentInParent<LabInteractable>() != prop)
                    { blockers.Add("view: " + candidateHit.collider.name); continue; }
                    eye = candidateEye; look = Quaternion.LookRotation(aim - eye, Vector3.up); found = true; break;
                }
                if (found) break;
            }
            Assert.IsTrue(found, "No clear nearby floor viewpoint for " + prop.name + " at " + target +
                ". Actual blockers: " + string.Join(", ", blockers));
            session.room.AdoptViewPose(eye, look);
            AdultBookTestFlow.AimRoomView(session, eye, look);
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(user.view.transform.position, user.view.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(prop, hit.collider.GetComponentInParent<LabInteractable>(), "The actual room E ray must hit " + prop.name);
        }

        private IEnumerator RoomE(string name)
        {
            session.CompleteTransition(WorldMode.Room);
            var prop = Named<LabInteractable>(name);
            AimAtRoomProp(prop);
            user.enabled = true;
            requestedKeys = new Key[0]; yield return InputFrames(2);
            requestedKeys = new[] { Key.E }; yield return InputFrames(2);
            requestedKeys = new Key[0]; yield return InputFrames(2);
            user.enabled = false;
            AssertNoJumpOrRespawn();
        }

        private IEnumerator EquipAndRead()
        {
            Vector3 sidePosition = session.side.transform.position;
            yield return RoomE("InheritedBat_WalkingSupport");
            Assert.IsTrue(session.State.CaneEquipped);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("baseball_bat"));
            Assert.AreEqual(ItemStatus.Available, session.State.Item("cane"), "The inherited bat supplies support without a duplicate cane item.");
            yield return RoomE("BookAnnotations");
            var clue = Named<ElderBookClue>("BookAnnotations");
            var reader = session.elderBookReader;
            Assert.IsNotNull(reader, "The actual E ray must open the book reader.");
            Assert.IsTrue(reader.IsOpen);
            Assert.IsFalse(clue.IsRead, "Opening the book alone must not complete the clue.");
            float deadline = Time.realtimeSinceStartup + 8;
            while (!reader.IsReady && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(reader.IsReady);
            while (reader.PageIndex < reader.PageCount - 1)
            {
                requestedKeys = new[] { Key.RightArrow }; yield return InputFrames(2);
                requestedKeys = new Key[0]; yield return InputFrames(2);
            }
            requestedKeys = new[] { Key.E }; yield return InputFrames(2);
            requestedKeys = new Key[0]; yield return InputFrames(2);
            Assert.IsFalse(reader.IsOpen);
            Assert.IsTrue(clue.IsRead);
            StringAssert.Contains(clue.clueText, session.Message);
            user.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            Assert.Less(Vector3.Distance(sidePosition, session.side.transform.position), .001f,
                "Room tool interactions must preserve the side actor's route position.");
            Land();
        }

        private Bounds PassageBounds(ElderHiddenRoute route)
        {
            var boxes = route.closedBlockers.Select(w => w.GetComponent<BoxCollider>()).ToArray();
            Assert.IsTrue(boxes.All(box => box != null));
            var bounds = new Bounds(boxes[0].transform.TransformPoint(boxes[0].center), Vector3.zero);
            foreach (var box in boxes)
            {
                Vector3 half = box.size * .5f;
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                            bounds.Encapsulate(box.transform.TransformPoint(box.center + Vector3.Scale(half, new Vector3(x, y, z))));
            }
            return bounds;
        }

        private IEnumerator ClickHiddenPassage(ElderHiddenRoute route)
        {
            Assert.IsTrue(route.IsDiscovered, "Read every book page before clicking " + route.name);
            Assert.IsFalse(route.IsRevealed);
            if (pointer == null) pointer = InputSystem.AddDevice<Mouse>();
            pointerWorld = route.closedBlockers[0].GetComponent<Collider>().bounds.center;
            pointerButtons = 0; requestedKeys = new Key[0];
            yield return WaitForComposition("hidden passage " + route.name);
            AssertPointerVisible(pointerWorld);
            Physics.SyncTransforms();
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(session.sideCamera.ScreenPointToRay(session.sideCamera.WorldToScreenPoint(pointerWorld)),
                out hit, session.sideCamera.farClipPlane, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.IsTrue(route.closedBlockers.Any(w => hit.collider.transform.IsChildOf(w.transform)),
                "The actual pointer ray is blocked by " + hit.collider.name + " before " + route.name);
            yield return InputFrames(2);
            pointerButtons = 1; yield return InputFrames(2);
            pointerButtons = 0; yield return InputFrames(2);
            Assert.IsTrue(route.IsFading || route.IsRevealed, "The actual mouse press did not start the passage fade: " + Context);
            float deadline = Time.realtimeSinceStartup + 10;
            while (!route.IsRevealed && Time.realtimeSinceStartup < deadline) { AssertNoJumpOrRespawn(); yield return null; }
            Assert.IsTrue(route.IsRevealed, "The clicked passage did not finish its production fade.");
            Assert.IsTrue(route.closedBlockers.All(w => !w.activeInHierarchy));
            AssertNoJumpOrRespawn();
        }

        private IEnumerator ContinuousSpawnThroughThirdPassage()
        {
            Vector3 spawn = session.checkpoints.stageSpawns[(int)LifeAge.Elder].position;
            Assert.Less(Vector3.Distance(spawn, session.side.transform.position), .01f);
            session.CompleteTransition(WorldMode.Side); Land();
            var firstSlope = Named<MeshCollider>("Upper_FirstAscent");
            bool sawUphillBlock = false;
            for (int i = 0; i < 120; i++) { Tick(1); sawUphillBlock |= session.side.UphillBlocked; }
            Assert.IsTrue(sawUphillBlock, "The actual first slope must require walking support.");
            Assert.Less(session.side.transform.position.x, firstSlope.bounds.max.x - .5f);
            yield return EquipAndRead();
            for (int index = 1; index <= 3; index++)
            {
                var route = Named<ElderHiddenRoute>("Upper_HiddenPassage_0" + index);
                Bounds opening = PassageBounds(route);
                yield return WalkRecorded(opening.min.x - ActorClearance - .25f, "upper_passage_" + index + "_approach");
                yield return ClickHiddenPassage(route);
                yield return WalkRecorded(opening.max.x + ActorClearance + .2f, "upper_passage_" + index + "_crossing");
            }
            Assert.IsTrue(visitedSupport.Contains(firstSlope));
            Assert.IsTrue(visitedSupport.Contains(Named<MeshCollider>("Upper_SecondAscent")));
            AssertNoJumpOrRespawn();
        }

        private IEnumerator WaitForMirrorMode(WorldMode mode, Vector3 preservedSide)
        {
            Assert.IsTrue(session.IsTransitioning || session.State.Mode == mode,
                "The keyboard interaction must start the real mirror crossing: " + Context);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (session.IsTransitioning && Time.realtimeSinceStartup < deadline)
            {
                AssertNoJumpOrRespawn();
                yield return null;
            }
            Assert.IsFalse(session.IsTransitioning, "Mirror crossing timed out: " + Context);
            Assert.AreEqual(mode, session.State.Mode, Context);
            Assert.Less(Vector3.Distance(preservedSide, session.side.transform.position), .001f,
                "The mirror round trip must preserve the continuous side route position.");
            AssertNoJumpOrRespawn();
        }

        private IEnumerator ClearCrossingThroughMirrorRoundTrip(CarryableBlock source)
        {
            Assert.IsTrue(session.side.Grounded);
            Assert.IsNotNull(session.side.SupportCollider);
            Assert.IsNull(session.side.SupportCollider.GetComponentInParent<ProjectedPlatform>(),
                "Reach ordinary low-island ground before returning to clear the cutout projection.");
            Assert.IsTrue(session.projection.CanRemoveBlock(source));
            var oldProjection = session.projection.GetPlatform(source.blockId, LifeAge.Elder);
            Assert.IsNotNull(oldProjection);
            Assert.IsTrue(oldProjection.HasSnapshot);
            Vector3 preservedSide = session.side.transform.position;
            bool sessionEnabled = session.enabled, userEnabled = user.enabled;
            try
            {
                session.enabled = true;
                requestedKeys = new Key[0]; yield return InputFrames(2);
                requestedKeys = new[] { Key.Tab }; yield return InputFrames(2);
                requestedKeys = new Key[0]; yield return InputFrames(2);
                yield return WaitForMirrorMode(WorldMode.Room, preservedSide);
                Assert.IsFalse(source.IsStoredInMirror, "Normal room return must eject the physical source.");
                Assert.IsFalse(oldProjection.HasSnapshot, "Normal room return must clear the old crossing.");

                var mirror = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                    .Single(prop => prop.kind == InteractionKind.Mirror && prop.AgeAllowed);
                AimAtRoomProp(mirror);
                user.enabled = true;
                yield return InputFrames(2);
                requestedKeys = new[] { Key.E }; yield return InputFrames(2);
                requestedKeys = new Key[0]; yield return InputFrames(2);
                yield return WaitForMirrorMode(WorldMode.Side, preservedSide);
                Assert.IsFalse(oldProjection.HasSnapshot, "Reentry must not restore the cleared crossing.");
                Assert.IsFalse(source.IsStoredInMirror);
            }
            finally
            {
                requestedKeys = new Key[0];
                user.enabled = userEnabled;
                session.enabled = sessionEnabled;
            }
            AssertNoJumpOrRespawn();
        }

        private IEnumerator WaitForComposition(string stage)
        {
            float earliest = Time.realtimeSinceStartup + .7f;
            float deadline = Time.realtimeSinceStartup + 15f;
            Vector3 previous = session.sideCamera.transform.position;
            Vector3 initial = previous;
            int firstFrame = Time.frameCount, samples = 0;
            float lastStep = 0, maxStep = 0;
            TestContext.Progress.WriteLine("Composition wait: " + stage + "; " + Context);
            while (Time.realtimeSinceStartup < deadline)
            {
                session.presentation.SyncMirrorView();
                yield return null;
                Vector3 current = session.sideCamera.transform.position;
                lastStep = Vector3.Distance(previous, current);
                maxStep = Mathf.Max(maxStep, lastStep); samples++;
                if (Time.realtimeSinceStartup >= earliest && lastStep < .02f) yield break;
                previous = current;
            }
            var rig = session.presentation.cameraRig;
            Assert.Fail("The authored side camera did not settle. Stage=" + stage + "; " + Context +
                "; mode=" + session.State.Mode + "; transitioning=" + session.IsTransitioning +
                "; cameraInitial=" + initial.ToString("F5") + "; cameraCurrent=" + previous.ToString("F5") +
                "; cameraRotation=" + session.sideCamera.transform.eulerAngles.ToString("F5") +
                "; followTarget=" + (rig != null && rig.sideFollowTarget != null ? rig.sideFollowTarget.position.ToString("F5") : "none") +
                "; held=" + (user.HeldProp != null ? user.HeldProp.name : "none") + "; placing=" + user.IsPlacing +
                "; lastStep=" + lastStep + "; maxStep=" + maxStep + "; samples=" + samples +
                "; frames=" + firstFrame + ".." + Time.frameCount);
        }

        private IEnumerator PlaceProjection(string sourceName, Vector2 center, float angle)
        {
            var block = Named<CarryableBlock>(sourceName);
            var previousPlatform = session.projection.GetPlatform(block.blockId, LifeAge.Elder);
            bool wasStored = block.IsStoredInMirror;
            Assert.IsTrue(session.side.Grounded, "Return for projection tools only after reaching safe ground.");
            Assert.IsTrue(session.projection.CanRemoveBlock(block), "The actor must leave this source's projection before recycling it.");
            session.CompleteTransition(WorldMode.Room);
            if (wasStored)
            {
                Assert.IsFalse(block.IsStoredInMirror, "Room return must eject the same physical source for reuse.");
                Assert.IsNotNull(previousPlatform);
                Assert.IsFalse(previousPlatform.HasSnapshot, "Room return must clear the old projection before reusing the source.");
            }
            var prop = block.GetComponent<LabInteractable>();
            var source = block.GetComponent<BookProjectionSource>();
            AimAtRoomProp(prop);
            Assert.IsTrue(prop.Interact(user));
            Assert.AreSame(prop, user.HeldProp);
            var mirror = session.projection.mirrorSurface;
            Vector3 eye = mirror.position - mirror.forward * 3f;
            session.room.AdoptViewPose(eye, Quaternion.LookRotation(mirror.position - eye, Vector3.up));
            Assert.IsTrue(user.BeginPlacement());
            yield return WaitForComposition("projection " + sourceName + " center=" + center + " angle=" + angle);
            Vector3 target = AdultBookTestFlow.RoomPosition(session, center, source.placementMirrorDistance);
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(target - eye, Vector3.up));
            Assert.IsTrue(user.UpdatePlacementPose(), "The real aiming ray must intersect the fixed source plane.");
            Quaternion world = mirror.rotation * Quaternion.Euler(0, 0, angle);
            Quaternion local = prop.transform.parent != null ? Quaternion.Inverse(prop.transform.parent.rotation) * world : world;
            Assert.IsTrue(user.RotateHeld((Quaternion.Inverse(prop.transform.localRotation) * local).eulerAngles));
            Physics.SyncTransforms();
            List<Vector2> hull;
            Assert.IsTrue(session.projection.TryGetProjectedHull(prop, out hull));
            Assert.Less(Vector2.Distance(center, AdultBookTestFlow.Center(hull)), .02f);
            string reason;
            Assert.IsTrue(ProjectedPlacementValidator.CanPlace(session, prop, hull, out reason), reason);
            Assert.IsTrue(user.ConfirmPlacement(), "Real source placement was rejected: " + session.Message);
            Assert.IsTrue(block.IsStoredInMirror);
            projectionUses[block] = projectionUses.ContainsKey(block) ? projectionUses[block] + 1 : 1;
            var motion = session.projection.GetGravity(block.blockId, LifeAge.Elder);
            Assert.IsNotNull(motion);
            AdultBookTestFlow.AssertHullMatches(hull, motion.WorldHull);
            session.CompleteTransition(WorldMode.Side);
            for (int i = 0; i < 150 && !motion.IsSettled; i++) Tick();
            Assert.IsTrue(motion.IsSettled, "The real projected hull must settle against the authored terrain.");
            Assert.IsTrue(motion.Platform.solid.enabled);
            AssertNoJumpOrRespawn();
        }

        private Vector2 SourceProjectionSize(string sourceName)
        {
            var block = Named<CarryableBlock>(sourceName);
            var source = block.GetComponent<BookProjectionSource>();
            Vector3 size = block.GetComponent<BoxCollider>().size;
            float length = size.x * block.transform.lossyScale.x * source.projectionScale.x * source.worldUnitsPerSourceUnit;
            float thickness = size.y * block.transform.lossyScale.y * source.projectionScale.y * source.worldUnitsPerSourceUnit;
            Assert.Greater(length, 0); Assert.Greater(thickness, 0);
            return new Vector2(length, thickness);
        }

        private Vector2 SourceCenterFromLeftTop(string sourceName, Vector2 leftTop, float angle)
        {
            Vector2 size = SourceProjectionSize(sourceName);
            float length = size.x, thickness = size.y;
            float radians = angle * Mathf.Deg2Rad;
            return leftTop + new Vector2(Mathf.Cos(radians) * length * .5f + Mathf.Sin(radians) * thickness * .5f,
                Mathf.Sin(radians) * length * .5f - Mathf.Cos(radians) * thickness * .5f);
        }

        private Vector2 FlatBridgeCenter(string sourceName, Bounds departure, Bounds arrival)
        {
            Vector2 size = SourceProjectionSize(sourceName);
            float gap = arrival.min.x - departure.max.x;
            Assert.Greater(size.x, gap + .1f, "The real source must overlap both sides of the gap.");
            Assert.AreEqual(departure.max.y, arrival.max.y, .001f);
            return new Vector2((departure.max.x + arrival.min.x) * .5f,
                departure.max.y - size.y * .5f - .015f);
        }

        private IEnumerator Capture(string name)
        {
            yield return WaitForComposition("capture " + name);
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Documentation/Verification/ElderScale_20261020"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, name + ".png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            float deadline = Time.realtimeSinceStartup + 20f;
            while ((!File.Exists(path) || new FileInfo(path).Length == 0) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(File.Exists(path) && new FileInfo(path).Length > 0, "GameView screenshot was not written: " + path);
            TestContext.Progress.WriteLine("Actual GameView evidence: " + path);
            AssertNoJumpOrRespawn();
        }

        private IEnumerator ContinuousUpperToLowerEntry()
        {
            yield return ContinuousSpawnThroughThirdPassage();
            yield return UpperProjectionToLowerEntry();
        }

        private IEnumerator UpperProjectionToLowerEntry()
        {
            var handover = Named<ElderLighterHandover>("LighterHandover");
            yield return WalkRecorded(handover.transform.position.x, "lighter_approach");
            yield return SideE(handover);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("lighter"));
            var ledge = Named<BoxCollider>("Upper_HandoverPlateau").bounds;
            var island = Named<BoxCollider>("Upper_Island").bounds;
            Vector2 center = FlatBridgeCenter("ProjectionBlock_Long", ledge, island);
            yield return PlaceProjection("ProjectionBlock_Long", center, 0);
            var bridge = session.projection.GetPlatform("elder_long_block", LifeAge.Elder).solid;
            yield return WalkRecorded(island.center.x, "upper_projected_gap");
            Assert.IsTrue(visitedSupport.Contains(bridge), "The upper gap must be crossed on the actual confirmed projection.");
            var passage = Named<ElderHiddenRoute>("Lower_HiddenPassage_04");
            yield return ClickHiddenPassage(passage);
            var lowerStart = Named<CheckpointPoint>("Checkpoint_LowerStart");
            yield return WalkRecorded(lowerStart.transform.position.x, "fourth_passage_entry");
            Assert.AreEqual(lowerStart.transform.position.y, session.side.transform.position.y, .14f);
            Assert.IsTrue(lowerStart.IsActivated);
            Assert.IsFalse(session.side.TryJump());
        }

        private IEnumerator SideE(SideInteractable target)
        {
            Assert.AreSame(target, session.sideInteractor.RefreshTarget());
            bool enabled = session.sideInteractor.enabled;
            session.sideInteractor.enabled = true;
            requestedKeys = new Key[0]; yield return InputFrames(2);
            requestedKeys = new[] { Key.E }; yield return InputFrames(2);
            requestedKeys = new Key[0]; yield return InputFrames(2);
            session.sideInteractor.enabled = enabled;
            AssertNoJumpOrRespawn();
        }

        [UnityTest] public IEnumerator OriginalSpawnReadsEveryBookPageClicksThreePassagesAndWalksThroughWithoutJumpOrRespawn()
        {
            yield return ContinuousSpawnThroughThirdPassage();
            yield return Capture("10_continuous_third_passage");
        }

        [UnityTest] public IEnumerator UpperProjectionSegmentWalksFromHandoverAcrossIslandIntoFourthPassage()
        {
            yield return EquipAndRead();
            var handover = Named<ElderLighterHandover>("LighterHandover");
            ArrangeSegmentStart(handover.transform.position + Vector3.left * .8f);
            yield return UpperProjectionToLowerEntry();
            yield return Capture("11_upper_projection_fourth_entry");
        }

        private Vector3 FreeRampDropPosition(AdultDraggableBlock ramp)
        {
            var low = Named<BoxCollider>("Lower_LowIsland_Right").bounds;
            var high = Named<BoxCollider>("Lower_RampIsland").bounds;
            Assert.IsFalse(ramp.snapToSlots, "The current drawing requires free dragging, without a hidden snap slot.");
            Assert.IsTrue(ramp.placementSlots == null || ramp.placementSlots.Length == 0);
            Vector3 rightBottom = ramp.transform.TransformVector(ramp.solid.center +
                new Vector3(ramp.solid.size.x * .5f, -ramp.solid.size.y * .5f, 0));
            // Release above the ledge so the sloping bottom edge also clears it.
            // Production gravity determines the resting pose before walking is tested.
            return new Vector3((low.max.x + high.min.x) * .5f,
                high.max.y + .124f - rightBottom.y, planeZ);
        }

        private IEnumerator RealMouseRampPlacement(bool exerciseCancel)
        {
            var controller = session.adultMouse;
            var ramp = Named<AdultDraggableBlock>("MouseRamp_LowerGap");
            Vector3 home = ramp.transform.position, size = ramp.solid.size;
            Quaternion rotation = ramp.transform.rotation;
            Vector3 destination = FreeRampDropPosition(ramp);
            Vector3 corner = new Vector3(destination.x, home.y, planeZ);
            if (pointer == null) pointer = InputSystem.AddDevice<Mouse>();
            requestedKeys = new Key[0]; pointerButtons = 0;
            pointerWorld = ramp.solid.bounds.center;
            yield return WaitForComposition("screen mouse ramp; cancel=" + exerciseCancel);
            yield return InputFrames(2);
            Assert.IsTrue(controller.isActiveAndEnabled);
            Assert.IsTrue(session.sideCamera.isActiveAndEnabled);
            Assert.IsNull(session.sideCamera.targetTexture);

            int attempts = exerciseCancel ? 2 : 1;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                pointerWorld = ramp.solid.bounds.center;
                AssertPointerVisible(pointerWorld);
                pointerButtons = 0; yield return InputFrames(2);
                pointerButtons = 1; yield return InputFrames(2);
                Assert.AreSame(pointer, Mouse.current);
                Assert.IsTrue(pointer.leftButton.isPressed);
                Assert.IsTrue(controller.IsDragging, "The real screen click must start a ramp drag: " + Context);
                Assert.AreSame(ramp, controller.DraggedBlock);
                pointerWorld = corner;
                AssertPointerVisible(pointerWorld);
                yield return InputFrames(3);
                Assert.IsTrue(controller.PreviewValid, "The real pointer must travel above the ledge before descending: " + controller.Prompt);
                Assert.Less(Vector3.Distance(corner, controller.PreviewPosition), .025f);
                Assert.AreEqual(home, ramp.transform.position, "Only the preview moves while the mouse is held.");
                if (exerciseCancel && attempt == 0)
                {
                    requestedKeys = new[] { Key.C }; yield return InputFrames(2);
                    Assert.IsFalse(controller.IsDragging, "Real C input must cancel the held preview.");
                    Assert.AreEqual(home, ramp.transform.position);
                    Assert.AreEqual(rotation, ramp.transform.rotation);
                    requestedKeys = new Key[0]; pointerButtons = 0; yield return InputFrames(2);
                    continue;
                }
                pointerWorld = destination;
                AssertPointerVisible(pointerWorld);
                yield return InputFrames(3);
                Assert.IsTrue(controller.PreviewValid, "The real screen pointer must reach the free bridge pose: " +
                    destination.ToString("F5") + "; " + controller.Prompt);
                Assert.Less(Vector3.Distance(destination, controller.PreviewPosition), .025f);
                Assert.AreEqual(home, ramp.transform.position);
                pointerButtons = 0;
                yield return InputFrames(3);
                Assert.IsFalse(controller.IsDragging, "Real mouse release must commit the preview.");
                Assert.IsTrue(ramp.HasBeenPlaced);
                Assert.AreEqual(destination.x, ramp.transform.position.x, .025f);
                Assert.AreEqual(rotation, ramp.transform.rotation);
                Assert.AreEqual(size, ramp.solid.size);
            }
            for (int i = 0; i < 150 && !ramp.IsSettled; i++) Tick();
            Assert.IsTrue(ramp.IsSettled, "The screen-placed ramp must land under its real gravity.");
            AssertNoJumpOrRespawn();
            yield return null;
        }

        private void AssertPointerVisible(Vector3 world)
        {
            Vector3 viewport = session.sideCamera.WorldToViewportPoint(world);
            Assert.IsTrue(viewport.z > 0 && viewport.x > 0 && viewport.x < 1 && viewport.y > 0 && viewport.y < 1,
                "A real mouse click/drop must be inside the live camera viewport: " + viewport + "; " + Context);
        }

        [UnityTest] public IEnumerator RealScreenMouseCancelsThenPlacesTheRotatedRampAndAllowsWalkingAcrossIt()
        {
            yield return EquipAndRead();
            var low = Named<BoxCollider>("Lower_LowIsland_Right").bounds;
            var high = Named<BoxCollider>("Lower_RampIsland").bounds;
            ArrangeSegmentStart(new Vector3(RightInterior(low), low.max.y, planeZ));
            yield return RealMouseRampPlacement(true);
            var ramp = Named<AdultDraggableBlock>("MouseRamp_LowerGap");
            yield return WalkRecorded(LeftInterior(high), "screen_mouse_free_ramp_crossing");
            Assert.IsTrue(visitedSupport.Contains(ramp.solid));
            Assert.AreEqual(high.max.y, session.side.transform.position.y, .15f);
            AssertNoJumpOrRespawn();
        }

        [UnityTest] public IEnumerator OriginalSpawnToEndReusesPhysicalProjectionsAndScreenDragsRampWithoutTeleportJumpOrRespawn()
        {
            // This entire side-world route uses only Walk/Tick, retaining the original spawn.
            // Room interaction poses are arranged, while the side actor remains at its actual route position.
            var source = Named<CarryableBlock>("ProjectionBlock_Long");
            var secondSource = Named<CarryableBlock>("ProjectionBlock_Longer");
            int sourceCount = session.projection.blocks.Length;
            yield return ContinuousUpperToLowerEntry();
            yield return LowerTowerAndCutout();
            yield return ClearCrossingThroughMirrorRoundTrip(source);
            yield return RealMouseRampPlacement(false);
            var ramp = Named<AdultDraggableBlock>("MouseRamp_LowerGap");
            var high = Named<BoxCollider>("Lower_RampIsland").bounds;
            yield return WalkRecorded(LeftInterior(high), "full_free_mouse_ramp_crossing");
            Assert.IsTrue(visitedSupport.Contains(ramp.solid));
            yield return RoofDoorAndFinalDescent();
            Assert.AreSame(source, Named<CarryableBlock>("ProjectionBlock_Long"));
            Assert.AreSame(secondSource, Named<CarryableBlock>("ProjectionBlock_Longer"));
            Assert.AreEqual(sourceCount, session.projection.blocks.Length, "Recycling must not create substitute projection sources.");
            Assert.GreaterOrEqual(projectionUses[source], 2, "The same shorter source must be retrieved and reused.");
            Assert.GreaterOrEqual(projectionUses[secondSource], 2, "The same longer source must descend the tower and reach the roof.");
            var goal = Named<ElderLevelGoal>("ElderChapterEnd");
            yield return WalkRecorded(goal.transform.position.x - .8f, "full_final_goal");
            yield return SideE(goal);
            Assert.IsTrue(goal.IsComplete);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("lighter"));
            Assert.AreEqual(LifeAge.Elder, session.State.Age);
            Assert.IsTrue(Named<ElderBookClue>("BookAnnotations").IsRead);
            Assert.AreEqual(checkpoints.Length, checkpoints.Count(point => point.IsActivated),
                "The complete walk must activate every authored checkpoint in route order.");
            AssertNoJumpOrRespawn();
            yield return Capture("03_full_elder_completion");

            // Record the actual room tools after completion, without altering the finished side route.
            Vector3 finalSidePosition = session.side.transform.position;
            session.CompleteTransition(WorldMode.Room);
            var bat = Named<LabInteractable>("InheritedBat_WalkingSupport");
            var book = Named<LabInteractable>("BookAnnotations");
            Vector3 toolsCenter = (bat.transform.position + book.transform.position) * .5f;
            Vector3 eye = toolsCenter + new Vector3(0, .55f, -2f);
            Quaternion look = Quaternion.LookRotation(toolsCenter - eye, Vector3.up);
            session.room.AdoptViewPose(eye, look);
            AdultBookTestFlow.AimRoomView(session, eye, look);
            yield return Capture("04_room_tools");
            Assert.IsTrue(goal.IsComplete);
            Assert.Less(Vector3.Distance(finalSidePosition, session.side.transform.position), .001f);
            AssertNoJumpOrRespawn();
        }

        [UnityTest] public IEnumerator LowerEntrySegmentUsesTwoRealProjectionPlacementsToDescendAndCrossTheCutout()
        {
            yield return EquipAndRead();
            var tower = Named<BoxCollider>("Lower_EntryTower_Base").bounds;
            var upperIsland = Named<BoxCollider>("Upper_Island").bounds;
            ArrangeSegmentStart(new Vector3(RightInterior(upperIsland), upperIsland.max.y, planeZ));
            yield return ClickHiddenPassage(Named<ElderHiddenRoute>("Lower_HiddenPassage_04"));
            ArrangeSegmentStart(new Vector3(tower.center.x, tower.max.y, planeZ));
            yield return LowerTowerAndCutout();
            yield return Capture("12_lower_tower_and_cutout");
        }

        private IEnumerator LowerTowerAndCutout()
        {
            var tower = Named<BoxCollider>("Lower_EntryTower_Base").bounds;
            var lowLeft = Named<BoxCollider>("Lower_LowIsland_Left").bounds;
            var lowRight = Named<BoxCollider>("Lower_LowIsland_Right").bounds;
            Vector2 sourceSize = SourceProjectionSize("ProjectionBlock_Longer");
            float overlap = Mathf.Min(sourceSize.x * .08f, tower.size.x * .25f);
            Vector2 leftTop = new Vector2(tower.max.x - overlap, tower.max.y + .015f);
            float departureX = leftTop.x - ActorClearance;
            Assert.Greater(departureX, tower.min.x + ActorClearance);
            yield return WalkRecorded(departureX, "tower_projection_departure");
            AssertOrdinaryGround("Stand on the entry tower before returning for the longer source.");
            float contactX = lowLeft.min.x + Mathf.Min(lowLeft.size.x * .1f,
                session.side.GetComponent<CharacterController>().radius * .5f);
            float angle = Mathf.Atan2(lowLeft.max.y - .015f - leftTop.y, contactX - leftTop.x) * Mathf.Rad2Deg;
            Assert.Less(Mathf.Abs(angle), session.Profile.maxSlope);
            float endX = leftTop.x + sourceSize.x * Mathf.Cos(angle * Mathf.Deg2Rad);
            Assert.Greater(endX, LeftInterior(lowLeft), "The actual longer source must reach past the ordinary-ground landing.");
            yield return PlaceProjection("ProjectionBlock_Longer", SourceCenterFromLeftTop("ProjectionBlock_Longer", leftTop, angle), angle);
            yield return WalkRecorded(LeftInterior(lowLeft), "longer_source_tower_descent");
            Assert.AreEqual(lowLeft.max.y, session.side.transform.position.y, .12f);
            var first = session.projection.GetPlatform("elder_longer_block", LifeAge.Elder).solid;
            Assert.IsTrue(visitedSupport.Contains(first));
            AssertOrdinaryGround("Reach the low island before the normal room return clears the descent projection.");
            Vector2 center = FlatBridgeCenter("ProjectionBlock_Long", lowLeft, lowRight);
            yield return PlaceProjection("ProjectionBlock_Long", center, 0);
            yield return WalkRecorded(RightInterior(lowRight), "shorter_source_cutout_crossing");
            Assert.IsTrue(visitedSupport.Contains(session.projection.GetPlatform("elder_long_block", LifeAge.Elder).solid));
            Assert.AreEqual(lowRight.max.y, session.side.transform.position.y, .12f);
            AssertOrdinaryGround("Leave the cutout bridge before retrieving it.");
            AssertNoJumpOrRespawn();
        }

        private void AssertOrdinaryGround(string message)
        {
            Assert.IsTrue(session.side.Grounded, message + "; " + Context);
            Assert.IsNotNull(session.side.SupportCollider, message + "; " + Context);
            Assert.IsNull(session.side.SupportCollider.GetComponentInParent<ProjectedPlatform>(), message + "; " + Context);
        }

        [UnityTest] public IEnumerator MouseRampSegmentRejectsOutsideAndCancelThenWalksTheConfirmedRotatedRamp()
        {
            yield return EquipAndRead();
            var low = Named<BoxCollider>("Lower_LowIsland_Right").bounds;
            var high = Named<BoxCollider>("Lower_RampIsland").bounds;
            ArrangeSegmentStart(new Vector3(RightInterior(low), low.max.y, planeZ));
            var mouse = session.adultMouse;
            var ramp = Named<AdultDraggableBlock>("MouseRamp_LowerGap");
            Vector3 home = ramp.transform.position, size = ramp.solid.size;
            Quaternion rotation = ramp.transform.rotation;
            Assert.Greater(Quaternion.Angle(Quaternion.identity, rotation), 10f);
            Assert.IsTrue(mouse.TryBeginDrag(ramp));
            Vector3 outside = ramp.movementBounds.transform.TransformPoint(ramp.movementBounds.center + Vector3.right * ramp.movementBounds.size.x * 2);
            Assert.IsFalse(mouse.UpdateDrag(outside, false));
            Assert.IsTrue(mouse.PreviewOutsideMovementBounds);
            Assert.IsFalse(mouse.TryRelease());
            Assert.AreEqual(home, ramp.transform.position);
            Assert.AreEqual(rotation, ramp.transform.rotation);
            yield return null;
            Vector3 destination = FreeRampDropPosition(ramp);
            Vector3 corner = new Vector3(destination.x, home.y, planeZ);
            Assert.IsTrue(mouse.TryBeginDrag(ramp));
            Assert.IsTrue(mouse.UpdateDrag(corner, false));
            mouse.CancelDrag();
            Assert.AreEqual(home, ramp.transform.position);
            Assert.AreEqual(rotation, ramp.transform.rotation);
            yield return null;
            Assert.IsTrue(mouse.TryBeginDrag(ramp));
            Assert.IsTrue(mouse.UpdateDrag(corner, false));
            Assert.IsTrue(mouse.UpdateDrag(destination, false), "The free bridge pose must pass the actual box sweep and overlap checks.");
            Assert.IsTrue(mouse.TryRelease(), "A free drag must commit without an authored placement slot.");
            Assert.AreEqual(rotation, ramp.transform.rotation); Assert.AreEqual(size, ramp.solid.size);
            for (int i = 0; i < 150 && !ramp.IsSettled; i++) Tick();
            Assert.IsTrue(ramp.IsSettled);
            yield return null;
            yield return WalkRecorded(LeftInterior(high), "api_free_mouse_ramp_crossing");
            Assert.IsTrue(visitedSupport.Contains(ramp.solid), "Walking must use the confirmed rotated collider.");
            Assert.AreEqual(high.max.y, session.side.transform.position.y, .15f);
            Assert.AreEqual(rotation, ramp.transform.rotation); Assert.AreEqual(size, ramp.solid.size);
            yield return Capture("02_rotated_mouse_ramp_segment");
        }

        private IEnumerator RoofDoorAndFinalDescent()
        {
            var high = Named<BoxCollider>("Lower_RampIsland").bounds;
            var roof = Named<BoxCollider>("Lower_DoorRoof").bounds;
            var source = Named<CarryableBlock>("ProjectionBlock_Longer");
            float length = SourceProjectionSize(source.name).x;
            float leftY = high.max.y + .015f, rightY = roof.max.y + .035f;
            Assert.Greater(length, rightY - leftY, "The real source must be long enough to reach the roof height.");
            float angle = Mathf.Asin((rightY - leftY) / length) * Mathf.Rad2Deg;
            Assert.Less(angle, session.Profile.maxSlope);
            Vector2 leftTop = new Vector2(roof.min.x + .03f - length * Mathf.Cos(angle * Mathf.Deg2Rad), leftY);
            float safeStandX = leftTop.x - ActorClearance;
            Assert.Greater(safeStandX, high.min.x + ActorClearance, "The roof placement must leave ordinary standing room on the high island.");
            yield return WalkRecorded(Named<CheckpointPoint>("Checkpoint_AfterMouseRamp").transform.position.x,
                "high_island_checkpoint");
            yield return WalkRecorded(safeStandX, "roof_bridge_departure");
            AssertOrdinaryGround("Reach the high island before collecting the roof bridge source.");
            yield return PlaceProjection(source.name, SourceCenterFromLeftTop(source.name, leftTop, angle), angle);
            var diamond = Named<HitSwitch>("ElderDoorDiamond");
            var door = Named<LockedDoor>("ElderFinalDoor");
            Assert.IsFalse(door.IsOpen);
            yield return WalkRecorded(diamond.transform.position.x, "roof_lock_approach");
            Assert.IsTrue(visitedSupport.Contains(session.projection.GetPlatform(source.blockId, LifeAge.Elder).solid));
            Assert.AreEqual(roof.max.y, session.side.transform.position.y, .12f);
            Assert.AreSame(diamond, session.sideInteractor.RefreshTarget());
            Assert.IsTrue(session.GetComponent<BatController>().CanReachInteraction(diamond,
                SideInteractor.InteractionOrigin(session)), "The inherited bat must have a clear interaction ray to the roof lock.");
            yield return SideE(diamond);
            Assert.IsTrue(door.IsOpen);
            yield return WalkRecorded(safeStandX, "roof_bridge_return");
            AssertOrdinaryGround("Walk back off the roof bridge before retrieving its physical source.");
            yield return ClearCrossingThroughMirrorRoundTrip(source);
            var ground = Named<BoxCollider>("Lower_FinalGround").bounds;
            float downLength = SourceProjectionSize("ProjectionBlock_Long").x;
            float drop = high.max.y + .015f - (ground.max.y + .035f);
            Assert.IsTrue(drop > 0 && drop < downLength, "The real short source must span the final drop.");
            float downAngle = -Mathf.Asin(drop / downLength) * Mathf.Rad2Deg;
            Assert.Less(Mathf.Abs(downAngle), session.Profile.maxSlope);
            float overlap = Mathf.Min(downLength * .1125f, high.size.x * .2f);
            leftTop = new Vector2(high.max.x - overlap, high.max.y + .015f);
            float rightTopX = leftTop.x + downLength * Mathf.Cos(downAngle * Mathf.Deg2Rad);
            Assert.Greater(rightTopX, ground.min.x + ActorClearance,
                "The calculated final bridge must overlap enough ordinary ground for the unchanged capsule.");
            Assert.Less(rightTopX + ActorClearance, ground.max.x);
            yield return PlaceProjection("ProjectionBlock_Long", SourceCenterFromLeftTop("ProjectionBlock_Long", leftTop, downAngle), downAngle);
            yield return WalkRecorded(rightTopX + ActorClearance, "final_projected_descent");
            Assert.IsTrue(visitedSupport.Contains(session.projection.GetPlatform("elder_long_block", LifeAge.Elder).solid));
            Assert.AreEqual(ground.max.y, session.side.transform.position.y, .12f);
            AssertNoJumpOrRespawn();
        }

        [UnityTest] public IEnumerator FinalSegmentProjectsToRoofHitsDoorReturnsAndDescendsWithRequiredHandover()
        {
            yield return EquipAndRead();
            var goal = Named<ElderLevelGoal>("ElderChapterEnd");
            Assert.IsFalse(goal.RequirementsMet(session), "Reading alone cannot replace the lighter hand-in.");
            var handover = Named<ElderLighterHandover>("LighterHandover");
            ArrangeSegmentStart(handover.transform.position + Vector3.left * .8f);
            yield return SideE(handover);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("lighter"));
            var high = Named<BoxCollider>("Lower_RampIsland").bounds;
            ArrangeSegmentStart(new Vector3(high.center.x, high.max.y, planeZ));
            yield return RoofDoorAndFinalDescent();
            yield return WalkRecorded(goal.transform.position.x - .8f, "final_segment_goal");
            yield return SideE(goal);
            Assert.IsTrue(goal.IsComplete);
            Assert.IsFalse(goal.TryInteract(session));
            Assert.AreEqual(LifeAge.Elder, session.State.Age);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("lighter"));
            AssertNoJumpOrRespawn();
        }
    }
}
