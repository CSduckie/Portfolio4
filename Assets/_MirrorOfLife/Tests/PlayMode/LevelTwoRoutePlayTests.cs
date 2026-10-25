using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MirrorOfLife.Tests
{
    // Authored-route acceptance: uses the real motor and block colliders. These are
    // independent route segments, not a claim of a complete end-to-end playthrough.
    public sealed class LevelTwoRoutePlayTests
    {
        private GameSession session;
        private const float Step = .01f;

        [UnitySetUp] public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Level02");
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsNotNull(session);
            session.enabled = false;
            session.side.enabled = false;
            session.room.enabled = false;
            session.checkpoints.interactor.enabled = false;
            if (session.sideInteractor != null) session.sideInteractor.enabled = false;
            foreach (var balance in Object.FindObjectsByType<BalancePlatform>(FindObjectsSortMode.None)) balance.enabled = false;
            session.CompleteTransition(WorldMode.Side);
            Assert.IsTrue(session.SideRunning);
        }

        private T Named<T>(string name) where T : Component
        {
            var target = Object.FindObjectsByType<T>(FindObjectsSortMode.None).SingleOrDefault(o => o.name == name);
            Assert.IsNotNull(target, name + " must be present in the authored scene.");
            return target;
        }

        private void Settle(Vector3 feet)
        {
            session.side.Teleport(feet + Vector3.up * .06f);
            for (int i = 0; i < 150 && !session.side.Grounded; i++) session.side.Tick(0, false, Step);
            Assert.IsTrue(session.side.Grounded, "No safe support at " + feet);
        }

        private void JumpTowards(float targetX, bool doubleJump, float landingHeight)
        {
            Assert.IsTrue(session.side.Grounded);
            Assert.IsTrue(session.side.TryJump());
            bool usedSecond = false;
            int respawns = session.checkpoints.RespawnCount;
            for (int i = 0; i < 450; i++)
            {
                if (doubleJump && !usedSecond && !session.side.Grounded && session.side.VerticalSpeed <= 0)
                { Assert.IsTrue(session.side.TryJump()); usedSecond = true; }
                float delta = targetX - session.side.transform.position.x;
                float input = Mathf.Abs(delta) > .025f ? Mathf.Sign(delta) : 0;
                session.side.Tick(input, false, Step);
                if (session.side.Grounded && i > 3) break;
            }
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount, "Traversal must not silently respawn.");
            Assert.IsTrue(session.side.Grounded, "Jump failed to land at " + targetX);
            Assert.AreEqual(targetX, session.side.transform.position.x, .16f);
            Assert.AreEqual(landingHeight, session.side.transform.position.y, .12f);
            if (doubleJump) Assert.IsTrue(usedSecond);
        }

        [UnityTest] public IEnumerator StudentRouteKeepsItsSharedSystemsAndWiredMechanisms()
        {
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            Assert.AreEqual(2, session.Profile.AllowedJumps);
            Assert.IsNotNull(session.transition.mirrorSurface);
            Assert.IsNotNull(session.presentation.cameraRig);
            Assert.IsNotNull(session.projection.mirrorSurface);
            Assert.IsEmpty(session.projection.blocks);
            Assert.IsNull(session.projection.source);
            Assert.IsNotNull(session.weights);
            Assert.IsNotNull(session.weights.weightPrefab);
            Assert.AreEqual(3, session.weights.itemIds.Distinct().Count());
            foreach (string id in session.weights.itemIds)
            {
                var pickup = Object.FindObjectsByType<LabInteractable>(FindObjectsSortMode.None).Single(p => p.itemId == id);
                Assert.AreEqual(InteractionKind.Acquire, pickup.kind);
                Assert.AreEqual(session, pickup.session);
                Assert.IsNotNull(pickup.GetComponent<StudentWeightRoomPickup>(), "The original pickup shares M1 ejection but stays an inventory interaction.");
                Assert.IsFalse(session.projection.blocks.Contains(pickup.GetComponent<CarryableBlock>()));
            }
            foreach (var balance in Object.FindObjectsByType<BalancePlatform>(FindObjectsSortMode.None))
            {
                Assert.AreEqual(session, balance.session);
                Assert.IsTrue(balance.includePlayer);
                Assert.Greater(balance.playerMass, 0);
                Assert.IsNotNull(balance.leftPan); Assert.IsNotNull(balance.rightPan);
                Assert.IsNotNull(balance.leftSurface); Assert.IsNotNull(balance.rightSurface);
                Assert.AreEqual(Vector3.one, balance.leftPan.lossyScale, "Pan roots preserve sensor dimensions.");
                Assert.AreEqual(Vector3.one, balance.rightPan.lossyScale);
            }
            foreach (var door in Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None))
            { Assert.IsNotNull(door.solidCollider); Assert.AreEqual(session, door.session); }
            // Only confirmed A-D links are asserted here. Later remote-hit/suitcase
            // integrations need their own acceptance checks once their design is set.
            foreach (string suffix in new[] { "A", "B", "C", "D" })
            {
                var plate = Named<WeightedPressurePlate>("Pressure_" + suffix);
                Assert.AreEqual(session, plate.session);
                Assert.IsNotNull(plate.sensor);
                Assert.That(plate.doors, Does.Contain(Named<LockedDoor>("Door_" + suffix)));
                Assert.IsFalse(plate.allowPlayer);
            }
            foreach (var grass in Object.FindObjectsByType<BurnableGrass>(FindObjectsSortMode.None))
            { Assert.IsNotNull(grass.updraftVolume); Assert.AreEqual(session, grass.session); Assert.Greater(grass.duration, 0); }
            var board = Named<TetrominoBoard>("ConstructionBoard");
            Assert.AreEqual(session.side, board.protectedPlayer);
            Assert.IsTrue(session.studentConsole.zones.Any(z => z != null && z.board == board));
            Assert.IsEmpty(session.State.GrowthNodes);
            yield return null;
        }

        [UnityTest] public IEnumerator UpperEndingDescendsContinuouslyIntoLowerBeginning()
        {
            var upper = Named<Collider>("Upper_Pillar_03").bounds;
            var lower = Named<Collider>("Lower_Ground_01").bounds;
            Assert.Greater(lower.min.x, upper.max.x);
            float previousEdge = upper.max.x;
            foreach (string name in new[] { "Descent_01", "Descent_02", "Descent_03" })
            {
                var step = Named<Collider>(name).bounds;
                Assert.AreEqual(previousEdge, step.min.x, .005f);
                previousEdge = step.max.x;
            }
            Assert.AreEqual(lower.min.x, previousEdge, .005f);
            Settle(new Vector3(upper.center.x, upper.max.y, upper.center.z));
            int respawns = session.checkpoints.RespawnCount;
            for (int i = 0; i < 600; i++)
            {
                float delta = lower.center.x - session.side.transform.position.x;
                session.side.Tick(Mathf.Abs(delta) > .025f ? Mathf.Sign(delta) : 0, false, Step);
                if (Mathf.Abs(delta) < .08f && session.side.Grounded) break;
            }
            Assert.AreEqual(respawns, session.checkpoints.RespawnCount);
            Assert.AreEqual(lower.center.x, session.side.transform.position.x, .12f);
            Assert.AreEqual(lower.max.y, session.side.transform.position.y, .12f);
            yield return null;
        }

        [UnityTest] public IEnumerator StudentDoubleJumpReachesAuthoredThreeMetreStep()
        {
            var step = Named<Collider>("Upper_Step_02").bounds;
            Vector3 approach = new Vector3(step.min.x - .65f, 0, step.center.z);
            Settle(approach);
            Assert.IsTrue(session.side.TryJump());
            for (int i = 0; i < 250; i++)
            {
                session.side.Tick(1, false, Step);
                if (session.side.Grounded && i > 3) break;
            }
            Assert.Less(session.side.transform.position.x, step.min.x,
                "One jump must not clear the authored double-jump step.");
            Settle(approach);
            JumpTowards(step.min.x + .72f, true, step.max.y);
            Assert.AreEqual(0, session.side.Air.JumpsUsed, "Only successful landing replenishes jumps.");
            yield return null;
        }

        [UnityTest] public IEnumerator RaisedBalancePanAllowsRealJumpOntoHighPillar()
        {
            var balance = Named<BalancePlatform>("Balance_01");
            var fixture = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fixture.name = "RouteTestWeight";
            fixture.transform.SetParent(balance.leftPan, true);
            fixture.transform.localScale = Vector3.one * .25f;
            var pan = balance.leftSurface.bounds;
            fixture.transform.position = new Vector3(pan.center.x, pan.max.y + .125f, pan.center.z);
            var weight = fixture.AddComponent<StudentWeight>(); weight.mass = 2;
            balance.weights = new[] { weight };
            Physics.SyncTransforms();
            for (int i = 0; i < 400; i++) balance.Tick(Step);
            Assert.AreEqual(balance.maximumTravel, balance.Offset, .02f);
            var raised = balance.rightSurface.bounds;
            var pillar = Named<Collider>("Upper_Pillar_01").bounds;
            Settle(new Vector3(raised.center.x, raised.max.y, raised.center.z));
            JumpTowards(pillar.min.x + .65f, false, pillar.max.y);
            Object.Destroy(fixture);
            yield return null;
        }

        private void PlaceSquare(TetrominoBoard board, int leftColumn)
        {
            for (int i = 0; i < 7 && board.SelectedIndex != 1; i++) Assert.IsTrue(board.TryCyclePiece());
            Assert.AreEqual(1, board.SelectedIndex, "Select the O piece through the public controls.");
            for (int i = 0; i < 10; i++)
            {
                int left = board.PreviewCells.Min(c => c.x);
                if (left == leftColumn) break;
                Assert.IsTrue(board.TryMove(leftColumn > left ? 1 : -1));
            }
            Assert.AreEqual(leftColumn, board.PreviewCells.Min(c => c.x));
            Assert.IsTrue(board.TryDrop());
            for (int i = 0; i < board.rows + 2 && board.IsFalling; i++) board.Tick(board.fallInterval);
            Assert.IsFalse(board.IsFalling);
        }

        [UnityTest] public IEnumerator ConsoleBlocksBuildAClimbableStairToFourMetrePlateau()
        {
            var board = Named<TetrominoBoard>("ConstructionBoard");
            var plateau = Named<Collider>("Lower_Plateau_01").bounds;
            Assert.AreEqual(plateau.min.x, board.transform.position.x + board.ViewWidth, .005f);
            Settle(board.transform.position + Vector3.left * .6f);
            board.ResetBoard();
            PlaceSquare(board, 0);
            PlaceSquare(board, 2); PlaceSquare(board, 2); PlaceSquare(board, 2);
            Assert.AreEqual(16, board.LockedCellCount);
            JumpTowards(board.transform.position.x + board.cellSize, false, board.transform.position.y + 2 * board.cellSize);
            JumpTowards(board.transform.position.x + 3 * board.cellSize, true, board.transform.position.y + 6 * board.cellSize);
            JumpTowards(plateau.min.x + .65f, false, plateau.max.y);
            yield return null;
        }

        [UnityTest] public IEnumerator ReturningConsoleTransfersToAdultSceneAndKeepsInheritedInventory()
        {
            var goal = Named<StudentLevelGoal>("WorkArrival");
            Assert.IsTrue(goal.advanceToAdult);
            Assert.AreEqual("Level03", goal.nextSceneName, "Production Level02 must explicitly connect to the new adult scene.");
            CollectionAssert.AreEquivalent(new[] { "baseball_bat", "lighter", "suitcase" }, goal.requiredInventoryIds);
            Settle(goal.transform.position + Vector3.left * 1.2f);
            Assert.Less(Vector3.Distance(session.side.transform.position + Vector3.up * .8f,
                goal.InteractionPosition), goal.interactionRadius);
            Assert.IsTrue(session.State.Acquire(goal.itemId));
            foreach (var id in new[] { "baseball_bat", "lighter", "suitcase" }) Assert.IsTrue(session.State.Acquire(id));
            Assert.IsTrue(goal.RequirementsMet(session));
            string goalId = goal.goalId, growthNode = goal.growthNodeId;
            Assert.IsTrue(goal.TryInteract(session));
            Assert.AreEqual(ItemStatus.Owned, session.State.Item(goal.itemId));
            Assert.AreEqual(LifeAge.Student, session.State.Age);
            Assert.IsTrue(session.IsChangingScene);
            Assert.IsFalse(goal.TryInteract(session));
            float deadline = Time.realtimeSinceStartup + 15;
            while (SceneManager.GetActiveScene().name != "Level03" && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual("Level03", SceneManager.GetActiveScene().name);
            yield return null;
            session = Object.FindFirstObjectByType<GameSession>();
            Assert.IsTrue(session.ReceivedStageTransfer);
            Assert.AreEqual(LifeAge.Adult, session.State.Age);
            Assert.AreEqual(ItemStatus.Delivered, session.State.Item("game_console"));
            Assert.IsFalse(session.State.CanUse("game_console"));
            Assert.IsTrue(session.State.CompletedPuzzles.Contains(goalId));
            Assert.IsTrue(session.State.GrowthNodes.Contains(growthNode));
            foreach (var id in new[] { "baseball_bat", "lighter", "suitcase" })
                Assert.AreEqual(ItemStatus.Owned, session.State.Item(id));
            Assert.Less(Vector3.Distance(session.checkpoints.stageSpawns[(int)LifeAge.Adult].position,
                session.side.transform.position), .01f);
            while (StageSceneTransition.Active != null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(StageSceneTransition.Active);
        }
    }
}
