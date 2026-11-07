using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Real authored-route segments and controller operations; not a full end-to-end recording.
    public sealed class AdultRoutePlayTests
    {
        private GameSession session;
        private const float StartX = 180f, LowerX = 256f, PlaneZ = 40f, Step = .01f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level03");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = false; session.side.enabled = false; session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
            session.sideInteractor.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            Assert.AreEqual(LifeAge.Adult, session.State.Age);
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (session != null)
            {
                if (session.adultMouse != null) session.adultMouse.CancelDrag();
                if (session.adultSuitcase != null) session.adultSuitcase.CancelHolding();
            }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            yield return null;
        }

        private T Named<T>(string name) where T : Component
        {
            var result = Object.FindObjectsByType<T>(FindObjectsSortMode.None).SingleOrDefault(value => value.name == name);
            Assert.IsNotNull(result, "Missing scene component: " + name); return result;
        }
        private void Settle(float x, float floor)
        {
            session.side.Teleport(new Vector3(x, floor + .06f, PlaneZ));
            Physics.SyncTransforms();
            for (int i = 0; i < 120 && !session.side.Grounded; i++)
            { session.projection.TickGravity(Step); session.side.Tick(0, false, Step); }
            Assert.IsTrue(session.side.Grounded, "No safe floor at " + x + ", " + floor);
        }
        private void Walk(float x, int steps = 700)
        {
            int respawns = session.checkpoints.RespawnCount;
            for (int i = 0; i < steps && Mathf.Abs(session.side.transform.position.x - x) > .04f; i++)
            { session.projection.TickGravity(Step); session.side.Tick(Mathf.Sign(x - session.side.transform.position.x), false, Step); }
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount, "Route walk silently respawned.");
            Assert.AreEqual(x, session.side.transform.position.x, .12f, "Route walk blocked at " + session.side.transform.position);
        }
        private void Jump(float x, float expectedFloor, float tolerance = .14f)
        {
            Assert.IsTrue(session.side.Grounded); Assert.IsTrue(session.side.TryJump());
            int respawns = session.checkpoints.RespawnCount;
            for (int i = 0; i < 400; i++)
            {
                float delta = x - session.side.transform.position.x;
                session.projection.TickGravity(Step);
                session.side.Tick(Mathf.Abs(delta) > .025f ? Mathf.Sign(delta) : 0, false, Step);
                if (i > 3 && session.side.Grounded) break;
            }
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
            Assert.IsTrue(session.side.Grounded, "Jump did not land.");
            Assert.AreEqual(x, session.side.transform.position.x, .13f, "Jump blocked at " + session.side.transform.position);
            Assert.AreEqual(expectedFloor, session.side.transform.position.y, tolerance);
        }
        private void FinishLanding(float floor)
        {
            int respawns = session.checkpoints.RespawnCount;
            for (int i = 0; i < 400 && !session.side.Grounded; i++)
            { session.projection.TickGravity(Step); session.side.Tick(0, false, Step); }
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount, "The short-book route must not hide a fall reset.");
            Assert.IsTrue(session.side.Grounded); Assert.AreEqual(floor, session.side.transform.position.y, .16f);
        }
        private void BreakSceneGlass()
        {
            foreach (var glass in Object.FindObjectsByType<AdultBreakableGlass>(FindObjectsSortMode.None))
            {
                var solid = glass.solidColliders[0];
                float floor = solid.bounds.min.y;
                float approach = glass.name == "UpperArch_RightGlass" ? .9f : -.9f;
                Settle(glass.transform.position.x + approach, floor);
                Assert.IsTrue(glass.TryInteract(session), "The inherited bat could not break " + glass.name);
                Assert.IsTrue(glass.IsBroken);
            }
        }
        private void AcquireRoomItem(string itemId)
        {
            session.CompleteTransition(WorldMode.Room);
            var pickup = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None)
                .Single(value => value.kind == InteractionKind.Acquire && value.itemId == itemId);
            Assert.IsTrue(pickup.GetComponent<Collider>().enabled, "The room pickup must be physically available.");
            Assert.IsTrue(pickup.Interact(session.checkpoints.interactor));
            Assert.IsTrue(session.State.CanUse(itemId));
            Assert.IsFalse(pickup.GetComponent<Collider>().enabled);
            session.CompleteTransition(WorldMode.Side);
        }
        private IEnumerator CollectAndPackSingleSuitcase()
        {
            yield return AdultSuitcaseTestFlow.CollectAndPack(session);
            session.CompleteTransition(WorldMode.Side);
        }
        private AdultWorkSuitcase PlaceSingleSuitcaseOn(WeightedPressurePlate plate, float floor)
        {
            var owner = session.adultSuitcase;
            Settle(plate.transform.position.x - 1.2f, floor);
            Assert.IsTrue(owner.TryDeploy(), "V deployment failed at " + plate.name);
            var bag = owner.inventorySuitcase;
            Assert.AreSame(bag, owner.Held); Assert.IsTrue(bag.IsHeld);
            Vector3 abovePad = new Vector3(plate.transform.position.x,
                Mathf.Max(bag.transform.position.y, floor + .4f), PlaneZ);
            Assert.IsTrue(owner.TryMoveTo(abovePad), "Cannot move the single case over " + plate.name);
            Assert.IsTrue(owner.TryMoveTo(new Vector3(abovePad.x, floor + .4f, PlaneZ)));
            Assert.IsTrue(owner.TryPlace());
            for (int i = 0; i < 80; i++) bag.TickGravity(Step);
            Physics.SyncTransforms();
            plate.Evaluate();
            Assert.IsTrue(bag.IsFilled); Assert.IsTrue(bag.IsSettled);
            Assert.AreEqual(3f, plate.DetectedMass, .01f, plate.name + " must detect the deployed suitcase.");
            Assert.IsTrue(plate.IsPressed); Assert.IsTrue(plate.doors[0].IsOpen);
            return bag;
        }
        private void MoveBlock(string id, params Vector3[] points)
        {
            var block = Named<AdultDraggableBlock>(id);
            Assert.IsTrue(session.adultMouse.TryBeginDrag(block), "Cannot begin " + id);
            foreach (var point in points) session.adultMouse.UpdateDrag(point);
            Assert.IsTrue(session.adultMouse.PreviewValid, "Authored mouse destination/path is blocked: " + id);
            Assert.IsTrue(session.adultMouse.TryRelease(), "Cannot release " + id);
            Physics.SyncTransforms();
        }

        [UnityTest] public IEnumerator AuthoredAdultSceneUsesIndependentReferencesAndAllConfirmedMechanisms()
        {
            Assert.AreEqual(1, session.Profile.AllowedJumps);
            Assert.IsNotNull(session.adultMouse); Assert.IsNotNull(session.adultSuitcase);
            Assert.IsTrue(session.GetComponent<BatController>().enabled);
            Assert.IsTrue(session.GetComponent<BatController>().ExtendsInteractionRange);
            Assert.AreEqual(5, Object.FindObjectsByType<WeightedPressurePlate>(FindObjectsSortMode.None).Length);
            var suitcases = Object.FindObjectsByType<AdultWorkSuitcase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(1, suitcases.Length, "Level03 owns one reusable suitcase instance.");
            Assert.AreSame(session.adultSuitcase.inventorySuitcase, suitcases[0]);
            Assert.IsFalse(suitcases[0].gameObject.activeInHierarchy);
            Assert.AreEqual(0, Object.FindObjectsByType<AdultWorkSuitcase>(FindObjectsSortMode.None).Length);
            Assert.IsFalse(suitcases[0].weight.ContributesWeight);
            Assert.IsFalse(session.adultSuitcase.HasDeployed); Assert.IsFalse(session.adultSuitcase.IsCollected);
            Assert.IsFalse(session.adultSuitcase.TryDeploy(), "Entering Level03 must not bypass the room pickup.");
            Assert.AreEqual(0, Object.FindObjectsByType<AdultCompanyEntrance>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            Assert.IsNull(GameObject.Find("CompanyDoor")); Assert.IsNull(GameObject.Find("CompanyHint"));
            Assert.That(Named<AdultLevelGoal>("AdultArrival").requiredPuzzleIds, Does.Not.Contain("adult_company_entry"));
            Assert.AreEqual(7, Object.FindObjectsByType<AdultBreakableGlass>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(3, session.adultMouse.targets.Length);
            Assert.AreEqual(0, Object.FindObjectsByType<AdultBookProjection>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            Assert.AreEqual(2, Object.FindObjectsByType<BookProjectionSource>(FindObjectsSortMode.None).Length);
            Assert.IsFalse(Object.FindObjectsByType<LabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Any(prop => prop.kind == InteractionKind.Acquire && prop.itemId == "book"), "The book must be its physical movable source, not an abstract pickup.");
            Assert.IsTrue(session.projection.confirmedPlatformsUseGravity); Assert.IsTrue(session.projection.gravityOnlyInSide);
            foreach (var plate in Object.FindObjectsByType<WeightedPressurePlate>(FindObjectsSortMode.None))
            {
                Assert.IsFalse(plate.latch); Assert.IsFalse(plate.allowPlayer);
                Assert.AreEqual(1, plate.doors.Length); Assert.IsNotNull(plate.doors[0]);
            }
            foreach (var book in Object.FindObjectsByType<BookProjectionSource>(FindObjectsSortMode.None))
            {
                var carryable = book.GetComponent<CarryableBlock>(); Assert.IsNotNull(carryable);
                Assert.That(session.projection.blocks, Does.Contain(carryable));
                Assert.AreEqual(InteractionKind.Move, book.GetComponent<LabInteractable>().kind);
                Assert.IsTrue(book.storeInMirror); Assert.AreEqual(2.962963f, book.worldUnitsPerSourceUnit, .00001f);
                Assert.Less(Vector3.Distance(new Vector3(.525f, .084f, .385f), book.GetComponent<BoxCollider>().size), .00001f,
                    "Both physical books use the agreed 30 percent smaller dimensions.");
                float expectedLength = carryable.blockId == "adult_book_climb" ? AdultBookTestFlow.ClimbLength : AdultBookTestFlow.IslandLength;
                Assert.AreEqual(expectedLength,
                    book.GetComponent<BoxCollider>().size.x * book.projectionScale.x * book.worldUnitsPerSourceUnit, .0001f,
                    "Only the shadow was reduced by a further 30 percent; the physical source dimensions stay unchanged.");
                Assert.IsFalse(carryable.IsStoredInMirror); Assert.IsTrue(carryable.Body.useGravity);
            }
            yield return null;
        }

        [UnityTest] public IEnumerator OrdinaryApproachStepsFitTheAdultsSingleJump()
        {
            Settle(StartX + 6f, 0f); Jump(StartX + 6.95f, .95f); Jump(StartX + 8.3f, 1.9f);
            Settle(LowerX + 4.9f, 0f); Jump(LowerX + 5.7f, .65f); Walk(LowerX + 6.1f); Jump(LowerX + 7f, 1.5f);
            yield return null;
        }

        [UnityTest] public IEnumerator OneRoomSuitcaseIsReusedToOpenCrossAndReleaseAllFivePressureDoors()
        {
            BreakSceneGlass(); yield return CollectAndPackSingleSuitcase(); var single = session.adultSuitcase.inventorySuitcase;
            foreach (string id in new[] { "A", "B", "C", "D", "E" })
            {
                var plate = Named<WeightedPressurePlate>("Pressure_" + id);
                float floor = id == "D" ? 3.7f : id == "E" ? 4.9f : 0f;
                Assert.AreSame(single, PlaceSingleSuitcaseOn(plate, floor));
                Assert.IsFalse(session.adultSuitcase.TryDeploy(), "A deployed case cannot create another case.");
                yield return null; // Confirmation owns its input frame before Jay may jump.
                yield return AdultDoorTestFlow.WaitOpen(plate.doors[0]);
                Assert.IsTrue(session.side.TryJump(), "Cannot start crossing gate " + id);
                float exitX = AdultDoorTestFlow.SafeExitX(plate.doors[0], session.side.GetComponent<CharacterController>());
                float expectedFloor = floor;
                if (id == "D")
                {
                    // The complete hinged-leaf clearance extends beyond D's original 3.7m
                    // shelf onto the existing first descent step. Keep the placement floor
                    // at 3.7m and verify the actual authored supporting surface at this exit.
                    var step = GameObject.Find("_MirrorWorld/Level03_Adult/03_SectionConnection/Descent_01");
                    Assert.IsNotNull(step, "D's safe exit must use the original Descent_01 platform.");
                    var support = step.GetComponent<BoxCollider>(); Assert.IsNotNull(support);
                    Assert.IsTrue(support.enabled && support.gameObject.activeInHierarchy);
                    Bounds supportBounds = support.bounds;
                    Assert.That(exitX, Is.InRange(supportBounds.min.x, supportBounds.max.x),
                        "D's hinge-clear exit must remain inside the original first descent step.");
                    expectedFloor = supportBounds.max.y;
                }
                Walk(exitX, 450);
                // A short door segment can reach its X target before the jump lands.
                // Finish its real vertical movement without relocating the actor.
                int respawns = session.checkpoints.RespawnCount;
                for (int i = 0; i < 200 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
                string landing = "Gate " + id + " exit landing at " + session.side.transform.position;
                Assert.AreEqual(respawns, session.checkpoints.RespawnCount, landing + " respawned.");
                Assert.IsTrue(session.side.Grounded, landing + " did not land within two simulated seconds.");
                Assert.AreEqual(exitX, session.side.transform.position.x, .12f, landing + " left the exit column.");
                Assert.AreEqual(expectedFloor, session.side.transform.position.y, .16f, landing + " has the wrong supporting floor.");
                Assert.IsTrue(session.adultSuitcase.TryRecall(), "V must bring the same case to the next gate.");
                plate.Evaluate();
                Assert.IsFalse(plate.IsPressed); Assert.IsFalse(plate.doors[0].IsOpen);
                yield return AdultDoorTestFlow.WaitClosed(plate.doors[0]);
                Assert.IsFalse(single.gameObject.activeInHierarchy); Assert.IsFalse(single.weight.ContributesWeight);
                Assert.IsFalse(session.adultSuitcase.TryRecall(), "Repeated recall must not add another inventory copy.");
                Assert.AreEqual(1, Object.FindObjectsByType<AdultWorkSuitcase>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
                Assert.IsTrue(session.State.CanUse("suitcase"));
                yield return null; // A new V press belongs to a later frame than recall.
            }
            yield return null;
        }

        [UnityTest] public IEnumerator ArchLuggageGalleryStepAndSectionDescentHaveRealPlayerClearance()
        {
            BreakSceneGlass(); yield return CollectAndPackSingleSuitcase();
            PlaceSingleSuitcaseOn(Named<WeightedPressurePlate>("Pressure_B"), 0f);
            yield return AdultDoorTestFlow.WaitOpen(Named<WeightedPressurePlate>("Pressure_B").doors[0]);
            yield return null;
            Settle(StartX + 28.2f, 0f);
            Assert.IsTrue(session.side.TryJump());
            Walk(StartX + 32.2f, 400);
            Assert.AreEqual(0f, session.side.transform.position.y, .15f);
            Assert.IsTrue(session.adultSuitcase.TryRecall());
            yield return null;
            Walk(StartX + 39.9f, 400); Jump(StartX + 41.1f, 1.3f); Walk(StartX + 43.2f, 200);
            Settle(StartX + 70.1f, 3.7f); Walk(LowerX + .9f, 500);
            Assert.IsTrue(session.side.Grounded); Assert.AreEqual(0f, session.side.transform.position.y, .12f);
            yield return null;
        }

        [UnityTest] public IEnumerator MouseRecessIsFlushAndCrossableWithoutJumping()
        {
            AcquireRoomItem("mouse"); Settle(StartX + 44f, 0f);
            MoveBlock("MouseBlock_01", new Vector3(StartX + 50.25f, .56f, PlaneZ),
                new Vector3(StartX + 50.25f, -.55f, PlaneZ));
            yield return null;
            var block = Named<AdultDraggableBlock>("MouseBlock_01");
            Assert.AreEqual(0, block.solid.bounds.max.y, .005f);
            Settle(StartX + 48f, 0f); Walk(StartX + 52f);
            Assert.AreEqual(0, session.side.Air.JumpsUsed); Assert.AreEqual(0, session.side.transform.position.y, .12f);
        }

        [UnityTest] public IEnumerator MouseStairAndLowerMouseStepProvideReachableLandings()
        {
            AcquireRoomItem("mouse"); Settle(StartX + 59f, 0f);
            MoveBlock("MouseBlock_02", new Vector3(StartX + 60.3f, .61f, PlaneZ),
                new Vector3(StartX + 60.3f, 4.5f, PlaneZ), new Vector3(StartX + 66f, 4.5f, PlaneZ),
                new Vector3(StartX + 66f, 1.61f, PlaneZ));
            yield return null;
            Settle(StartX + 64.8f, 0f); Jump(StartX + 65.25f, 1f);
            Jump(StartX + 66f, 2.21f); Jump(StartX + 66.65f, 2.6f); Jump(StartX + 67.2f, 3.7f);
            Settle(LowerX + 8.2f, 1.5f);
            MoveBlock("MouseBlock_03", new Vector3(LowerX + 13f, 3.86f, PlaneZ),
                new Vector3(LowerX + 13f, -.54f, PlaneZ));
            yield return null;
            Settle(LowerX + 11.8f, -1.1f); Jump(LowerX + 13f, .01f); Jump(LowerX + 14.5f, .8f);
        }

        [UnityTest] public IEnumerator PhysicalBooksArePlacedAtEachObstacleAndTheirFallingHullsSupportTheRoute()
        {
            BreakSceneGlass();
            var climb = AdultBookTestFlow.Book(session, "BookProjector_Climb");
            var islands = AdultBookTestFlow.Book(session, "BookProjector_Islands");
            Settle(LowerX + 20.05f, .8f);
            yield return AdultBookTestFlow.PlaceForRoute(session, climb, AdultBookTestFlow.ClimbCenter, AdultBookTestFlow.ClimbAngle);
            Assert.AreEqual(1, session.projection.GetPlatforms(LifeAge.Adult).Length);
            Walk(LowerX + 24.5f); Jump(LowerX + 26.1f, 1.49f, .25f);
            Walk(LowerX + 29.9f, 550);
            Assert.AreSame(session.projection.GetPlatform(climb.blockId, LifeAge.Adult).solid, session.side.SupportCollider);
            Jump(LowerX + 32.05f, 4.9f);
            var climbingPlatform = session.projection.GetPlatform(climb.blockId, LifeAge.Adult);
            Settle(LowerX + 43.15f, 2.5f);
            yield return AdultBookTestFlow.PlaceForRoute(session, islands, AdultBookTestFlow.IslandCenter, AdultBookTestFlow.IslandAngle);
            Assert.IsFalse(climbingPlatform.HasSnapshot, "Returning to prepare the next book must clear the earlier projection.");
            Assert.IsFalse(climb.IsStoredInMirror, "The earlier source must eject back into the room.");
            Assert.AreEqual(1, session.projection.GetPlatforms(LifeAge.Adult).Length);
            Walk(LowerX + 54f, 900); FinishLanding(.898f);
            Assert.AreSame(session.projection.GetPlatform(islands.blockId, LifeAge.Adult).solid, session.side.SupportCollider);
            Walk(LowerX + 55.5f); FinishLanding(.8f);
            Assert.AreNotSame(session.projection.GetPlatform(islands.blockId, LifeAge.Adult).solid, session.side.SupportCollider);
            var original = islands;
            yield return AdultBookTestFlow.PlaceForRoute(session, islands, AdultBookTestFlow.IslandReuseCenter, AdultBookTestFlow.IslandReuseAngle);
            Assert.AreSame(original, AdultBookTestFlow.Book(session, "BookProjector_Islands"));
            Assert.AreEqual(1, session.projection.GetPlatforms(LifeAge.Adult).Length);
            Jump(LowerX + 56.15f, 1.97f, .2f);
            Walk(LowerX + 64.5f, 900);
            Assert.AreSame(session.projection.GetPlatform(islands.blockId, LifeAge.Adult).solid, session.side.SupportCollider);
            Walk(LowerX + 65.8f); FinishLanding(.5f);
            Walk(LowerX + 69.8f, 350);
            Assert.IsTrue(session.side.Grounded); Assert.AreEqual(.5f, session.side.transform.position.y, .12f);
            yield return null;
        }

        [UnityTest] public IEnumerator LegacySameSceneGoalHandsOffToExplicitSafeElderGroundAfterBossInteraction()
        {
            var goal = Named<AdultLevelGoal>("AdultArrival");
            // Preserve coverage of the legacy same-scene arrival after the production exit adopts Level04.
            goal.nextSceneName = "";
            goal.requiredInventoryIds = new string[0];
            Assert.IsFalse(goal.RequirementsMet(session));
            Assert.IsFalse(session.State.CompletedPuzzles.Contains("adult_company_entry"));
            Assert.IsFalse(session.State.CanUse("company_key"));
            var boss = Named<AdultBossInteraction>("Boss_BorrowsFire");
            Settle(LowerX + 16.1f, .8f); Assert.IsTrue(boss.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            Settle(LowerX + 69.8f, .5f);
            Assert.IsTrue(goal.RequirementsMet(session)); Assert.IsTrue(goal.TryInteract(session));
            Assert.AreEqual(LifeAge.Elder, session.State.Age);
            Assert.AreEqual(goal.elderSpawn.position.x, session.side.transform.position.x, .01f);
            for (int i = 0; i < 100 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded); Assert.AreEqual(.5f, session.side.transform.position.y, .12f);
            Assert.AreEqual(ItemStatus.Owned, session.State.Item("lighter"));
            yield return null;
        }
    }
}
