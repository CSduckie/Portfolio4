using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MirrorOfLife.Tests
{
    // Continuous integration acceptance, not a synthetic keyboard replay. Only
    // input-driven Updates are disabled: real controllers, colliders, gravity,
    // checkpoints, room walking, interaction rays and mirror transitions remain.
    public sealed class AdultContinuousRoutePlayTests
    {
        private const float Dt = .02f, Z = 40f, Upper = 180f, Lower = 256f;
        private GameSession session;
        private RoomInteractor user;
        private CharacterController roomActor;
        private CheckpointPoint[] checkpoints;
        private WeightedPressurePlate[] plates;
        private readonly List<string> trace = new List<string>();
        private readonly HashSet<string> crossedDoors = new HashSet<string>();
        private readonly Dictionary<string, int> releases = new Dictionary<string, int>();
        private string stage, outputDirectory;
        private int startingRespawns;
        private float simulatedSeconds, roomEyeHeight;
        private Vector3 previousCheckpoint, initialSidePosition;

        [UnitySetUp] public IEnumerator Setup()
        {
            outputDirectory = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../Documentation/Verification/AdultContinuousRoute_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")));
            Directory.CreateDirectory(outputDirectory);
            yield return SceneManager.LoadSceneAsync("Level03"); yield return null;
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            user = session.checkpoints.interactor; roomActor = session.room.GetComponent<CharacterController>();
            session.enabled = session.side.enabled = session.room.enabled = false;
            user.enabled = session.sideInteractor.enabled = false;
            Assert.AreEqual(LifeAge.Adult, session.State.Age); Assert.AreEqual(WorldMode.Room, session.State.Mode);
            Assert.IsTrue(session.transition.isActiveAndEnabled);
            checkpoints = Object.FindObjectsByType<CheckpointPoint>(FindObjectsSortMode.None);
            plates = Object.FindObjectsByType<WeightedPressurePlate>(FindObjectsSortMode.None);
            startingRespawns = session.checkpoints.RespawnCount;
            previousCheckpoint = session.checkpoints.CurrentPosition;
            initialSidePosition = session.side.transform.position;
            roomEyeHeight = session.room.view.position.y - session.room.transform.position.y;
            Assert.Greater(roomEyeHeight, 1f);
            AssertMousePrefabRegions();
            Trace("Loaded untouched Level03; initial side spawn=" + initialSidePosition);
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (session != null)
            {
                Trace("Final observed state");
                if (session.IsTransitioning) session.transition.enabled = false;
                session.CancelAdultOperations(); if (user != null) user.ReturnHeld();
            }
            if (outputDirectory != null)
            {
                File.WriteAllLines(Path.Combine(outputDirectory, "route-trace.txt"), trace);
                TestContext.Progress.WriteLine("Continuous route evidence: " + outputDirectory);
            }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }
        private T Named<T>(string name) where T : Component
        {
            var result = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .SingleOrDefault(item => item.name == name);
            Assert.IsNotNull(result, "Missing authored object: " + name); return result;
        }
        private void AssertMousePrefabRegions()
        {
            var all = Object.FindObjectsByType<AdultDraggableBlock>(FindObjectsSortMode.None);
            Assert.AreEqual(3, all.Length, "The scene migration must replace the three original blocks, not add duplicates.");
            Assert.AreEqual(3, session.adultMouse.targets.Length);
            CollectionAssert.AreEquivalent(all, session.adultMouse.targets,
                "All three prefab blocks must register with the actual scene mouse controller exactly once.");
            var areas = new HashSet<BoxCollider>();
            foreach (var block in all)
            {
                var area = block.movementBounds;
                Assert.IsNotNull(area, block.name + " must retain its prefab movement area.");
                Assert.IsTrue(area.isTrigger, block.name + " movement bounds must not become a physical wall.");
                Assert.IsNotNull(block.transform.parent);
                Assert.AreSame(block.transform.parent, area.transform.parent,
                    "Block and MovementBounds must remain siblings so dragging cannot move the area.");
                Assert.IsFalse(area.transform.IsChildOf(block.transform));
                Assert.IsTrue(areas.Add(area), "Each puzzle requires its own movement area, not a shared reference.");
                Assert.IsTrue(block.IsWithinMovementBounds(block.HomePosition, block.transform.rotation),
                    block.name + " initial full collider must fit its authored area.");
                Assert.AreEqual(1, block.placementSlots.Length, block.name + " must preserve its existing optional slot.");
                foreach (var slot in block.placementSlots)
                {
                    Assert.IsNotNull(slot);
                    Assert.IsTrue(block.IsWithinMovementBounds(slot.position, block.transform.rotation),
                        block.name + " area excludes its required landing slot at " + slot.position);
                }
            }
        }
        private string Context
        {
            get { return "stage=" + stage + ", side=" + session.side.transform.position + ", room=" + session.room.transform.position +
                ", grounded=" + session.side.Grounded + ", respawns=" + session.checkpoints.RespawnCount +
                ", checkpoint=" + session.checkpoints.CurrentPosition + ", message=" + session.Message; }
        }
        private void Trace(string label)
        {
            stage = label;
            string row = simulatedSeconds.ToString("F2") + "s | " + label + " | " + Context +
                " | doors=" + string.Join(",", crossedDoors.OrderBy(value => value)) +
                " | mouseReleases=" + string.Join(",", releases.Select(pair => pair.Key + ":" + pair.Value)) +
                " | owned=" + string.Join(",", session.State.OwnedItems);
            trace.Add(row); TestContext.Progress.WriteLine(row);
        }
        private void NoRespawn()
        { Assert.AreEqual(startingRespawns, session.checkpoints.RespawnCount, "Unexpected respawn: " + Context); }
        private void SideStep(float horizontal = 0)
        {
            Assert.AreEqual(WorldMode.Side, session.State.Mode, Context);
            Assert.IsFalse(session.IsTransitioning, Context);
            session.adultMouse.Tick();
            foreach (var block in session.adultMouse.targets) block.TickGravity(Dt);
            var bag = session.adultSuitcase.inventorySuitcase;
            if (bag != null && bag.gameObject.activeInHierarchy) bag.TickGravity(Dt);
            session.projection.TickGravity(Dt);
            foreach (var plate in plates) plate.Evaluate();
            session.side.Tick(horizontal, false, Dt);
            foreach (var point in checkpoints) point.Evaluate();
            foreach (var plate in plates) plate.Evaluate();
            simulatedSeconds += Dt; NoRespawn();
            Assert.AreEqual(Z, session.side.transform.position.z, .001f, Context);
            if ((previousCheckpoint - session.checkpoints.CurrentPosition).sqrMagnitude > .00001f)
            { previousCheckpoint = session.checkpoints.CurrentPosition; Trace("Checkpoint reached at " + previousCheckpoint); }
        }
        private void Land(float expectedFloor, float tolerance = .16f)
        {
            for (int i = 0; i < 250 && !session.side.Grounded; i++) SideStep();
            Assert.IsTrue(session.side.Grounded, "Landing timeout: " + Context);
            Assert.AreEqual(expectedFloor, session.side.transform.position.y, tolerance, Context);
        }
        private void Walk(float x, float? floor = null, int limit = 1200)
        {
            Assert.IsTrue(session.SideInputActive, "Movement must not bypass blocked player input: " + Context);
            int stalled = 0;
            for (int i = 0; i < limit && Mathf.Abs(session.side.transform.position.x - x) > .045f; i++)
            {
                float previous = session.side.transform.position.x;
                SideStep(Mathf.Sign(x - previous));
                stalled = Mathf.Abs(session.side.transform.position.x - previous) < .0005f ? stalled + 1 : 0;
                Assert.Less(stalled, 80, "Continuous walk blocked before x=" + x + ": " + Context);
            }
            Assert.AreEqual(x, session.side.transform.position.x, .12f, "Walk timeout: " + Context);
            if (floor.HasValue) Land(floor.Value);
        }
        private void Jump(float x, float floor, float tolerance = .16f)
        {
            Assert.IsTrue(session.side.Grounded, Context); Assert.IsTrue(session.SideInputActive, Context);
            Assert.IsTrue(session.side.TryJump(), "Jump failed: " + Context);
            for (int i = 0; i < 300; i++)
            {
                float delta = x - session.side.transform.position.x;
                SideStep(Mathf.Abs(delta) > .035f ? Mathf.Sign(delta) : 0);
                if (i > 2 && session.side.Grounded) break;
            }
            Assert.AreEqual(x, session.side.transform.position.x, .13f, "Jump missed its landing: " + Context);
            Land(floor, tolerance);
        }
        private IEnumerator RoomSegment(Vector2 destination)
        {
            Assert.AreEqual(WorldMode.Room, session.State.Mode); Assert.IsFalse(session.IsTransitioning);
            Assert.IsFalse(user.BlocksRoomMovement, "The continuous fixture must not bypass placement's room movement lock.");
            Assert.IsTrue(roomActor.enabled);
            float maximum = session.tuning.roomMoveSpeed * Dt;
            int stalled = 0;
            for (int i = 0; i < 1200; i++)
            {
                Vector3 p = session.room.transform.position;
                Vector3 delta = new Vector3(destination.x - p.x, 0, destination.y - p.z);
                if (delta.magnitude < .001f) break;
                Vector3 movement = Vector3.ClampMagnitude(delta, maximum);
                roomActor.Move(movement + Vector3.down * .04f);
                Physics.SyncTransforms(); simulatedSeconds += Dt;
                stalled = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(session.room.transform.position.x,
                    session.room.transform.position.z)) < .0005f ? stalled + 1 : 0;
                Assert.Less(stalled, 60, "Room walk hit a real obstacle en route to " + destination + ": " + Context);
                if (i % 40 == 0) yield return null;
            }
            Assert.Less(Vector2.Distance(destination, new Vector2(session.room.transform.position.x,
                session.room.transform.position.z)), .006f, "Room walking timeout: " + Context);
            roomActor.Move(Vector3.down * .08f); Assert.IsTrue(roomActor.isGrounded, "Room approach has no real ground: " + Context);
            NoRespawn();
        }
        private IEnumerator RoomCorridorTo(Vector2 destination)
        {
            // Authored furniture is behind z=1.25. Walk its open front aisle;
            // every displacement still goes through CharacterController.Move.
            yield return RoomSegment(new Vector2(session.room.transform.position.x, -1f));
            yield return RoomSegment(new Vector2(destination.x, -1f));
            yield return RoomSegment(destination);
        }
        private void AimAndVerify(LabInteractable prop, Vector3 target)
        {
            Vector3 eye = session.room.transform.position + Vector3.up * roomEyeHeight;
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(target - eye, Vector3.up));
            Assert.LessOrEqual(Vector3.Distance(eye, target), session.tuning.interactionDistance, "Room interaction is out of reach: " + prop.name);
            RaycastHit hit;
            Assert.IsTrue(Physics.Raycast(user.view.transform.position, user.view.transform.forward, out hit,
                session.tuning.interactionDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                "No interaction ray at " + prop.name + ": " + Context);
            Assert.AreSame(prop, hit.collider.GetComponentInParent<LabInteractable>(),
                prop.name + " is hidden by " + hit.collider.name + ": " + Context);
        }
        private IEnumerator TakeRoomProp(LabInteractable prop)
        {
            var solid = prop.GetComponent<Collider>(); Assert.IsNotNull(solid); Assert.IsTrue(solid.enabled);
            Vector3 target = solid.bounds.center;
            yield return RoomCorridorTo(new Vector2(target.x, target.z - 1.2f));
            AimAndVerify(prop, solid.bounds.center);
            Assert.IsTrue(prop.Interact(user), "Physical room interaction failed: " + prop.name + ": " + Context);
            Trace("Room tool collected: " + prop.name); yield return null;
        }
        private IEnumerator CollectAndPackRoomSuitcaseContinuous()
        {
            var pickup = session.adultSuitcase.roomPickup; Assert.IsNotNull(pickup);
            var prop = pickup.GetComponent<LabInteractable>();
            // Stations reuse the previously measured clear canonical room aisle; every move uses the real CC.
            yield return RoomCorridorTo(new Vector2(3.25f, 2.3f));
            AimAndVerify(prop, prop.GetComponent<Collider>().bounds.center);
            Assert.IsTrue(prop.Interact(user)); Assert.IsTrue(pickup.IsHeld);
            Assert.IsFalse(pickup.IsCollected); Assert.IsNull(user.HeldProp);
            Vector3 eye = session.room.transform.position + Vector3.up * roomEyeHeight;
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(Vector3.back, Vector3.up));
            Assert.IsTrue(pickup.TryPlaceOnFloor(user), "The actual case must fit in the clear floor aisle.");
            float deadline = Time.realtimeSinceStartup + pickup.openSeconds + 8f;
            while (pickup.Phase != AdultSuitcasePickup.PackingPhase.Open && Time.realtimeSinceStartup < deadline)
            { NoRespawn(); Assert.IsFalse(pickup.IsCollected); yield return null; }
            Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Open, pickup.Phase);
            Assert.IsFalse(pickup.IsPacked); Trace("Carried case placed on real floor and opened");
            // Step sideways before approaching the files; do not walk through the newly placed case.
            yield return RoomSegment(new Vector2(2f, 2.3f));
            yield return RoomSegment(new Vector2(2f, 2.65f));
            var documents = Named<LabInteractable>("WorkDocuments");
            AimAndVerify(documents, documents.GetComponent<Collider>().bounds.center);
            Assert.IsTrue(documents.Interact(user)); Assert.IsTrue(session.State.CanUse("work_documents"));
            Assert.IsFalse(pickup.IsCollected);
            yield return RoomSegment(new Vector2(3.25f, 2.3f));
            AimAndVerify(prop, prop.GetComponent<Collider>().bounds.center);
            Assert.IsTrue(prop.Interact(user)); Assert.AreEqual(AdultSuitcasePickup.PackingPhase.Packing, pickup.Phase);
            deadline = Time.realtimeSinceStartup + pickup.packSeconds + pickup.closeSeconds + 8f;
            bool closingSeen = false;
            while (!pickup.IsCollected && Time.realtimeSinceStartup < deadline)
            {
                NoRespawn(); Assert.IsFalse(pickup.IsPacked);
                if (pickup.Phase == AdultSuitcasePickup.PackingPhase.Closing) closingSeen = true;
                yield return null;
            }
            Assert.IsTrue(closingSeen); Assert.IsTrue(pickup.IsCollected); Assert.IsTrue(pickup.IsPacked);
            Assert.IsFalse(prop.GetComponent<Collider>().enabled);
            Assert.AreEqual(1, session.State.OwnedItems.Count(value => value == "suitcase"));
            Trace("Work files entered the real open case; closed case unlocked inventory");
            yield return null;
        }
        private IEnumerator WaitForTransition(WorldMode mode, Vector3 preservedSide)
        {
            Assert.IsTrue(session.IsTransitioning, "The real mirror transition did not start: " + Context);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (session.IsTransitioning && Time.realtimeSinceStartup < deadline) { NoRespawn(); yield return null; }
            Assert.IsFalse(session.IsTransitioning, "Mirror transition timeout: " + Context);
            Assert.AreEqual(mode, session.State.Mode, Context);
            Assert.Less(Vector3.Distance(preservedSide, session.side.transform.position), .01f,
                "A room transition must retain the continuous side-world position.");
            NoRespawn();
        }
        private IEnumerator EnterMirror()
        {
            var mirror = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(prop => prop.kind == InteractionKind.Mirror && prop.AgeAllowed);
            Vector3 surface = session.projection.mirrorSurface.position;
            Vector3 approach = surface - session.projection.mirrorSurface.forward * 2.4f;
            yield return RoomCorridorTo(new Vector2(approach.x, approach.z));
            AimAndVerify(mirror, surface);
            Vector3 preservedSide = session.side.transform.position;
            Assert.IsTrue(mirror.Interact(user));
            yield return WaitForTransition(WorldMode.Side, preservedSide);
            Trace("Entered mirror through actual room interaction");
        }
        private IEnumerator ReturnToRoom()
        {
            Vector3 preservedSide = session.side.transform.position;
            Assert.IsTrue(session.side.Grounded, "Return from a verified route landing: " + Context);
            session.EnterRoom(); yield return WaitForTransition(WorldMode.Room, preservedSide);
            Trace("Returned through mirror; side position preserved");
        }
        private void BreakGlass(string name)
        {
            var glass = Named<AdultBreakableGlass>(name);
            Assert.IsFalse(glass.IsBroken); Assert.IsTrue(glass.TryInteract(session), "Bat reach/line of sight failed at " + name + ": " + Context);
            Assert.IsTrue(glass.IsBroken); Trace("Glass cleared from current actor position: " + name);
        }
        private IEnumerator Gate(string id, float floor)
        {
            var plate = Named<WeightedPressurePlate>("Pressure_" + id);
            Walk(plate.transform.position.x - 1.2f, floor);
            var owner = session.adultSuitcase; var single = owner.inventorySuitcase;
            Assert.IsFalse(owner.HasDeployed); Assert.IsTrue(owner.TryDeploy(), "Suitcase deploy failed: " + id + ": " + Context);
            Assert.AreSame(single, owner.Held);
            Vector3 above = new Vector3(plate.transform.position.x, Mathf.Max(single.transform.position.y, floor + .4f), Z);
            Assert.IsTrue(owner.TryMoveTo(above), "Cannot move the case over " + id + ": " + Context);
            Assert.IsTrue(owner.TryMoveTo(new Vector3(above.x, floor + .4f, Z)));
            Assert.IsTrue(owner.TryPlace()); yield return null;
            for (int i = 0; i < 150 && !single.IsSettled; i++) SideStep();
            plate.Evaluate(); Assert.IsTrue(single.IsSettled); Assert.IsTrue(plate.IsPressed); Assert.IsTrue(plate.doors[0].IsOpen);
            Assert.AreEqual(3f, plate.DetectedMass, .01f);
            yield return AdultDoorTestFlow.WaitOpen(plate.doors[0]);
            if (id == "B") BreakGlass("UpperArch_RightGlass");
            Assert.IsTrue(session.side.TryJump(), "Cannot jump past the deployed case at " + id + ": " + Context);
            Walk(AdultDoorTestFlow.SafeExitX(plate.doors[0], session.side.GetComponent<CharacterController>()), floor);
            Assert.IsTrue(owner.TryRecall()); plate.Evaluate();
            Assert.IsFalse(plate.IsPressed); Assert.IsFalse(plate.doors[0].IsOpen, "Door did not close behind Jay: " + id);
            yield return AdultDoorTestFlow.WaitClosed(plate.doors[0]);
            Assert.IsFalse(single.gameObject.activeInHierarchy);
            Assert.AreEqual(1, Object.FindObjectsByType<AdultWorkSuitcase>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            crossedDoors.Add(id); Trace("Crossed and released gate " + id); yield return null;
        }
        private IEnumerator DragAndLand(string name, params Vector3[] points)
        {
            yield return null;
            var block = Named<AdultDraggableBlock>(name);
            var area = block.movementBounds; Assert.IsNotNull(area);
            Vector3 areaPosition = area.transform.position, areaScale = area.transform.lossyScale;
            Quaternion areaRotation = area.transform.rotation;
            Vector3 areaCenter = area.center, areaSize = area.size;
            Assert.IsTrue(session.adultMouse.TryBeginDrag(block), "Cannot re-drag " + name + ": " + Context);
            foreach (var point in points)
            {
                Assert.IsTrue(block.IsWithinMovementBounds(point, block.transform.rotation),
                    "The unchanged route requires the entire " + name + " collider inside its area at " + point);
                Assert.IsTrue(session.adultMouse.UpdateDrag(point), "Blocked mouse path for " + name + " to " + point + ": " + Context);
                Assert.IsFalse(session.adultMouse.PreviewOutsideMovementBounds,
                    "The real drag preview must accept the unchanged route inside its authored area.");
            }
            Assert.IsTrue(session.adultMouse.TryRelease(), "Mouse release failed: " + name + ": " + Context);
            if (!releases.ContainsKey(name)) releases[name] = 0;
            releases[name]++;
            yield return null;
            for (int i = 0; i < 250 && !block.IsSettled; i++) SideStep();
            Assert.IsTrue(block.IsSettled, "Released mouse block did not land: " + name + " at " + block.transform.position);
            Assert.IsFalse(block.RecoveryPending); Assert.AreEqual(Z, block.transform.position.z, .001f);
            Assert.IsTrue(block.IsWithinMovementBounds(block.transform.position, block.transform.rotation),
                "The area's lower edge must include the actual gravity landing for " + name);
            Assert.AreSame(area, block.movementBounds);
            Assert.AreEqual(areaPosition, area.transform.position, "Dragging must not move the movement area.");
            Assert.AreEqual(areaRotation, area.transform.rotation); Assert.AreEqual(areaScale, area.transform.lossyScale);
            Assert.AreEqual(areaCenter, area.center); Assert.AreEqual(areaSize, area.size);
            Trace("Mouse release and landing " + name + " #" + releases[name] + " at " + block.transform.position);
        }
        private IEnumerator PlaceBook(string name, Vector2 center, float angle, bool reusing = false)
        {
            var original = reusing ? AdultBookTestFlow.Book(session, name) : null;
            var previous = original != null ? session.projection.GetPlatform(original.blockId, LifeAge.Adult) : null;
            if (reusing) { Assert.IsTrue(original.IsStoredInMirror); Assert.IsNotNull(previous); Assert.IsTrue(previous.HasSnapshot); }
            yield return ReturnToRoom();
            var book = AdultBookTestFlow.Book(session, name); var prop = book.GetComponent<LabInteractable>();
            if (reusing)
            {
                Assert.AreSame(original, book); Assert.IsFalse(book.IsStoredInMirror);
                Assert.IsFalse(previous.HasSnapshot, "Returning from Island01 must clear the first shadow before the second placement.");
                Assert.IsFalse(previous.solid.enabled);
                Trace("Original island book ejected and its first shadow cleared before reuse");
            }
            yield return TakeRoomProp(prop); Assert.AreSame(prop, user.HeldProp);
            var mirror = session.projection.mirrorSurface;
            Vector3 approach = mirror.position - mirror.forward * 4f;
            yield return RoomCorridorTo(new Vector2(approach.x, approach.z));
            Vector3 placedFrom = session.room.transform.position;
            Vector3 eye = placedFrom + Vector3.up * roomEyeHeight;
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(mirror.position - eye, Vector3.up));
            Assert.IsTrue(user.BeginPlacement()); yield return null; yield return null;
            Assert.IsTrue(user.BlocksRoomMovement);
            session.presentation.SyncMirrorView();
            Vector3 target = AdultBookTestFlow.RoomPosition(session, center,
                book.GetComponent<BookProjectionSource>().placementMirrorDistance);
            AdultBookTestFlow.AimRoomView(session, eye, Quaternion.LookRotation(target - eye, Vector3.up));
            // Use the runtime fixed-plane intersection, not a test-assigned source
            // position. All room walking finished before placement locked movement.
            Assert.IsTrue(user.UpdatePlacementPose(), "The real book placement ray did not reach its fixed plane.");
            Assert.Less(Vector3.Distance(target, prop.transform.position), .005f,
                "The fixed-depth runtime placement did not reach the route's physical source centre.");
            Assert.AreEqual(book.GetComponent<BookProjectionSource>().placementMirrorDistance,
                -Vector3.Dot(prop.transform.position - session.projection.mirrorSurface.position,
                    session.projection.mirrorSurface.forward), .001f);
            Quaternion desired = session.projection.mirrorSurface.rotation * Quaternion.Euler(0, 0, angle);
            Quaternion local = prop.transform.parent != null ? Quaternion.Inverse(prop.transform.parent.rotation) * desired : desired;
            Assert.IsTrue(user.RotateHeld((Quaternion.Inverse(prop.transform.localRotation) * local).eulerAngles));
            Physics.SyncTransforms(); List<Vector2> hull;
            Assert.IsTrue(session.projection.TryGetProjectedHull(prop, out hull));
            Assert.Less(Vector2.Distance(center, AdultBookTestFlow.Center(hull)), .08f, "Physical book aim missed its route projection.");
            Assert.IsTrue(book.CanOccupyCurrentPose(), "The room book overlaps a real room solid.");
            string reason;
            Assert.IsTrue(ProjectedPlacementValidator.CanPlace(session, prop, hull, out reason), "Book projection rejected: " + reason);
            Assert.Less(Vector3.Distance(placedFrom, session.room.transform.position), .001f,
                "Aiming and rotating the book must not move the room actor.");
            Assert.IsTrue(user.ConfirmPlacement(), Context); Assert.IsTrue(book.IsStoredInMirror);
            Assert.IsFalse(user.BlocksRoomMovement);
            Assert.Less(Vector3.Distance(placedFrom, session.room.transform.position), .001f);
            var motion = session.projection.GetGravity(book.blockId, LifeAge.Adult); Assert.IsNotNull(motion);
            AdultBookTestFlow.AssertHullMatches(hull, motion.WorldHull);
            Trace("Physical book stored through normal placement: " + name);
            yield return EnterMirror();
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            Assert.IsTrue(motion.Platform.solid.enabled); Assert.IsTrue(motion.Platform.HasSnapshot);
            // Wait in the unchanged safe arrival position while gravity lands the
            // actual hull. This is essential for the first short island bridge.
            for (int i = 0; i < 150 && !motion.IsSettled; i++) SideStep();
            Assert.IsTrue(motion.IsSettled, "The placed book did not reach real support: " + Context);
            Trace("Confirmed book settled on real terrain: " + name);
        }
        private IEnumerator Capture(string name)
        {
            Trace("Screenshot " + name);
            // Controller steps can traverse several metres inside one render
            // frame. Let the authored camera follow naturally before capture;
            // never cut, relocate, or replace the camera for evidence.
            session.presentation.SyncMirrorView();
            float earliest = Time.realtimeSinceStartup + 1f;
            float followDeadline = Time.realtimeSinceStartup + 15f;
            Vector3 previousCamera = session.sideCamera.transform.position;
            bool composed = false;
            while (Time.realtimeSinceStartup < followDeadline)
            {
                yield return null;
                NoRespawn(); Assert.IsTrue(session.side.Grounded, "The screenshot wait must preserve its verified landing: " + Context);
                Vector3 view = session.sideCamera.WorldToViewportPoint(session.side.GetComponent<CharacterController>().bounds.center);
                float cameraMotion = Vector3.Distance(previousCamera, session.sideCamera.transform.position);
                previousCamera = session.sideCamera.transform.position;
                composed = Time.realtimeSinceStartup >= earliest && cameraMotion < .025f && view.z > 0 &&
                    view.x > .05f && view.x < .95f && view.y > .05f && view.y < .95f;
                if (composed) break;
            }
            Assert.IsTrue(composed, "The real camera did not bring the stationary actor into frame within 15 seconds: " + Context);
            string path = Path.Combine(outputDirectory, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            float deadline = Time.realtimeSinceStartup + 30;
            while ((!File.Exists(path) || new FileInfo(path).Length == 0) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(File.Exists(path) && new FileInfo(path).Length > 0, "Actual frame screenshot was not written: " + path);
        }

        [UnityTest] public IEnumerator InitialSpawnToAdultGoalUsesEveryToolWithoutTeleportingOrRespawning()
        {
            yield return TakeRoomProp(Named<LabInteractable>("MousePickup"));
            yield return CollectAndPackRoomSuitcaseContinuous();
            Assert.IsTrue(session.State.CanUse("mouse")); Assert.IsTrue(session.adultSuitcase.IsCollected);
            Assert.IsTrue(session.State.CanUse("work_documents"));
            yield return EnterMirror(); Assert.AreEqual(initialSidePosition, session.side.transform.position);
            Land(0); yield return Capture("01_initial_spawn");
            Walk(Upper + 6f, 0); Jump(Upper + 6.95f, .95f); Jump(Upper + 8.3f, 1.9f);
            Walk(Upper + 14.8f, 0); yield return Gate("A", 0);
            Walk(Upper + 27.3f, 0); BreakGlass("UpperArch_LeftGlass");
            yield return Gate("B", 0);
            Walk(Upper + 33.6f, 0); BreakGlass("UpperGallery_Glass01");
            BreakGlass("UpperGallery_Glass02"); BreakGlass("UpperGallery_Glass03");
            Walk(Upper + 39.9f, 0); Jump(Upper + 41.1f, 1.3f); Walk(Upper + 44f, 0);
            yield return DragAndLand("MouseBlock_01", new Vector3(227.85f, .7f, Z));
            yield return DragAndLand("MouseBlock_01", new Vector3(230.25f, .56f, Z), new Vector3(230.25f, -.55f, Z));
            Walk(232.1f, 0);
            // Reopen the completed recess from its far bank, then restore it. Jay
            // stays on ordinary ground throughout; a flush fit must not lock it.
            yield return DragAndLand("MouseBlock_01", new Vector3(230.25f, .56f, Z), new Vector3(227.85f, .7f, Z));
            yield return DragAndLand("MouseBlock_01", new Vector3(230.25f, .56f, Z), new Vector3(230.25f, -.55f, Z));
            yield return Capture("02_repeated_mouse_recess");
            yield return Gate("C", 0); Walk(Upper + 59f, 0);
            yield return DragAndLand("MouseBlock_02", new Vector3(240.3f, .8f, Z));
            yield return DragAndLand("MouseBlock_02", new Vector3(240.3f, 4.5f, Z),
                new Vector3(246f, 4.5f, Z), new Vector3(246f, 1.61f, Z));
            Walk(Upper + 64.8f, 0); Jump(Upper + 65.25f, 1f);
            Jump(Upper + 66f, 2.21f); Jump(Upper + 66.65f, 2.6f); Jump(Upper + 67.2f, 3.7f);
            yield return Capture("03_mouse_stair"); yield return Gate("D", 3.7f);
            Walk(Lower + .9f, 0); Trace("Upper-to-lower descent completed continuously");
            Walk(Lower + 4.9f, 0); Jump(Lower + 5.7f, .65f); Walk(Lower + 6.1f, .65f); Jump(Lower + 7f, 1.5f);
            Walk(Lower + 8.2f, 1.5f);
            yield return DragAndLand("MouseBlock_03", new Vector3(Lower + 9.8f, 3.86f, Z));
            yield return DragAndLand("MouseBlock_03", new Vector3(Lower + 13f, -.54f, Z));
            Walk(Lower + 11.8f, -1.1f); Jump(Lower + 13f, .01f); Jump(Lower + 14.5f, .8f);
            Walk(Lower + 16.1f, .8f);
            var boss = Named<AdultBossInteraction>("Boss_BorrowsFire");
            Assert.IsTrue(boss.TryInteract(session), "Boss interaction failed from the real route approach: " + Context);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            Walk(Lower + 20.05f, .8f); yield return Capture("04_boss_and_climb_approach");
            yield return PlaceBook("BookProjector_Climb", AdultBookTestFlow.ClimbCenter, AdultBookTestFlow.ClimbAngle);
            Walk(Lower + 24.5f, .8f); Jump(Lower + 26.1f, 1.49f, .25f);
            Walk(Lower + 29.9f, 4.05f);
            Assert.AreSame(session.projection.GetPlatform(AdultBookTestFlow.Book(session, "BookProjector_Climb").blockId,
                LifeAge.Adult).solid, session.side.SupportCollider);
            Jump(Lower + 32.05f, 4.9f);
            Trace("Short climbing book plus one real jump reached the high landing");
            yield return Capture("05_book_climb_completed"); yield return Gate("E", 4.9f);
            Walk(Lower + 37.6f, 2.5f); BreakGlass("LowerArch_LeftGlass"); BreakGlass("LowerArch_RightGlass");
            Walk(Lower + 43.15f, 2.5f);
            var firstBook = AdultBookTestFlow.Book(session, "BookProjector_Climb");
            var firstPlatform = session.projection.GetPlatform(firstBook.blockId, LifeAge.Adult);
            yield return PlaceBook("BookProjector_Islands", AdultBookTestFlow.IslandCenter, AdultBookTestFlow.IslandAngle);
            Assert.IsFalse(firstBook.IsStoredInMirror); Assert.IsFalse(firstPlatform.HasSnapshot);
            Walk(Lower + 54f, .898f); Assert.IsTrue(session.side.Grounded);
            var islands = AdultBookTestFlow.Book(session, "BookProjector_Islands");
            Assert.AreSame(session.projection.GetPlatform(islands.blockId, LifeAge.Adult).solid, session.side.SupportCollider);
            Walk(Lower + 55.5f, .8f);
            Assert.AreNotSame(session.projection.GetPlatform(islands.blockId, LifeAge.Adult).solid, session.side.SupportCollider,
                "Return to the room only after reaching ordinary Island01 ground beyond the first short bridge.");
            Trace("Landed on Island01 before clearing and reusing the same island book");
            int sourceCount = Object.FindObjectsByType<BookProjectionSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            yield return PlaceBook("BookProjector_Islands", AdultBookTestFlow.IslandReuseCenter, AdultBookTestFlow.IslandReuseAngle, true);
            Assert.AreSame(islands, AdultBookTestFlow.Book(session, "BookProjector_Islands"));
            Assert.AreEqual(sourceCount, Object.FindObjectsByType<BookProjectionSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            Assert.AreEqual(1, session.projection.GetPlatforms(LifeAge.Adult).Length, "Reusing the book replaces its old shadow.");
            Jump(Lower + 56.15f, 1.97f, .2f);
            Walk(Lower + 64.5f); Assert.IsTrue(session.side.Grounded);
            Assert.AreSame(session.projection.GetPlatform(islands.blockId, LifeAge.Adult).solid, session.side.SupportCollider);
            Walk(Lower + 65.8f, .5f);
            Trace("The reused short island book crossed Island02 and landed on ordinary Island03 ground");
            yield return Capture("06_reused_book_crossed_islands");
            Walk(Lower + 69.8f, .5f);
            var goal = Named<AdultLevelGoal>("AdultArrival");
            // All adult-scene references must be checked before its real exit unloads them.
            NoRespawn();
            Assert.AreEqual(5, crossedDoors.Count);
            foreach (var block in session.adultMouse.targets) Assert.GreaterOrEqual(releases[block.name], 2);
            Assert.IsTrue(Object.FindObjectsByType<AdultBreakableGlass>(FindObjectsSortMode.None).All(value => value.IsBroken));
            Assert.GreaterOrEqual(checkpoints.Count(point => point.IsActivated), 8, "The route must activate real checkpoints along the walk.");
            Assert.IsFalse(session.adultSuitcase.HasDeployed); Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            Assert.AreEqual("Level04", goal.nextSceneName);
            string adultGoalId = goal.goalId;
            string adultGrowthNodeId = goal.growthNodeId;
            Trace("Verified the completed adult route before the real Level04 transfer");
            Assert.IsTrue(goal.TryInteract(session), "Final interaction rejected after the continuous route: " + Context);
            Assert.AreEqual(LifeAge.Adult, session.State.Age, "The outgoing adult model remains unchanged while the iris closes.");
            float arrivalDeadline = Time.realtimeSinceStartup + 30f;
            while ((SceneManager.GetActiveScene().name != "Level04" || StageSceneTransition.Active != null) &&
                Time.realtimeSinceStartup < arrivalDeadline) yield return null;
            Assert.AreEqual("Level04", SceneManager.GetActiveScene().name);
            Assert.IsNull(StageSceneTransition.Active, "The elder arrival iris must finish before route capture.");
            session = Object.FindFirstObjectByType<GameSession>(); Assert.IsNotNull(session);
            user = session.checkpoints.interactor;
            session.enabled = session.side.enabled = session.room.enabled = false;
            user.enabled = session.sideInteractor.enabled = false;
            Assert.IsTrue(session.ReceivedStageTransfer);
            Assert.AreEqual(WorldMode.Side, session.State.Mode);
            Assert.AreEqual(LifeAge.Elder, session.State.Age);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            Assert.IsTrue(session.State.CompletedPuzzles.Contains(adultGoalId));
            Assert.IsTrue(session.State.GrowthNodes.Contains(adultGrowthNodeId));
            startingRespawns = session.checkpoints.RespawnCount;
            Assert.AreEqual(0, startingRespawns, "The incoming elder must not respawn during arrival.");
            for (int i = 0; i < 250 && !session.side.Grounded; i++) session.side.Tick(0, false, Dt);
            Assert.IsTrue(session.side.Grounded, "The elder arrival must have safe supporting ground.");
            NoRespawn();
            yield return Capture("07_completed_elder_arrival");
            Trace("PASS: complete adult route and real Level04 arrival; no manual side relocation and no respawn");
        }
    }
}
