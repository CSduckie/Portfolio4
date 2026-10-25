using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MirrorOfLife.Tests
{
    public sealed class TetrominoGridTests
    {
        private static void Land(TetrominoGrid grid)
        {
            Assert.IsTrue(grid.TryDrop());
            int limit = grid.Rows + 2;
            while (grid.IsFalling && limit-- > 0) grid.StepDown();
            Assert.IsFalse(grid.IsFalling);
        }

        [Test] public void SevenShapesHaveFourConnectedCellsAndReturnAfterFourTurns()
        {
            CollectionAssert.AreEqual(new[] { "I", "O", "T", "S", "Z", "J", "L" },
                Enumerable.Range(0, TetrominoShape.Count).Select(TetrominoShape.Name).ToArray());
            for (int shape = 0; shape < TetrominoShape.Count; shape++)
            {
                for (int rotation = 0; rotation < 4; rotation++)
                {
                    var cells = TetrominoShape.Cells(shape, rotation);
                    Assert.AreEqual(4, cells.Distinct().Count());
                    var connected = new HashSet<Vector2Int> { cells[0] };
                    for (int pass = 0; pass < 4; pass++)
                        foreach (var cell in cells)
                            if (connected.Any(p => Mathf.Abs(p.x - cell.x) + Mathf.Abs(p.y - cell.y) == 1)) connected.Add(cell);
                    Assert.AreEqual(4, connected.Count, TetrominoShape.Name(shape));
                }
                CollectionAssert.AreEquivalent(TetrominoShape.Cells(shape, 0), TetrominoShape.Cells(shape, 4));
            }
            CollectionAssert.AreEquivalent(TetrominoShape.Cells(1, 0), TetrominoShape.Cells(1, 1));
        }

        [Test] public void ReadyPieceDoesNotDescendUntilSpaceStartsItAndCannotBeReplacedDuringFall()
        {
            var grid = new TetrominoGrid(10, 12);
            var initial = grid.PreviewCells;
            Assert.AreEqual(TetrominoStep.Idle, grid.StepDown());
            CollectionAssert.AreEqual(initial, grid.PreviewCells);
            Assert.IsTrue(grid.TryDrop());
            Assert.IsFalse(grid.TryDrop());
            Assert.IsFalse(grid.TryCyclePiece());
            Assert.AreEqual(TetrominoStep.Moved, grid.StepDown());
            CollectionAssert.AreEqual(initial.Select(p => p + Vector2Int.down).ToArray(), grid.PreviewCells);
            Assert.AreEqual(0, grid.LockedCellCount);
        }

        [Test] public void CycleVisitsAllSevenTypesAndReturnsToTheFirstReadyPiece()
        {
            var grid = new TetrominoGrid(10, 12);
            for (int i = 1; i <= TetrominoShape.Count; i++)
            {
                Assert.IsTrue(grid.TryCyclePiece());
                Assert.AreEqual(i % TetrominoShape.Count, grid.SelectedIndex);
                Assert.IsFalse(grid.IsFalling);
                Assert.IsTrue(grid.HasActivePiece);
            }
        }

        [Test] public void HorizontalMovementStopsAtBothBoardEdgesWithoutChangingTheRejectedPose()
        {
            var grid = new TetrominoGrid(10, 12);
            for (int i = 0; i < 20; i++) grid.TryMove(-1);
            Assert.AreEqual(0, grid.PreviewCells.Min(p => p.x));
            var left = grid.PreviewCells;
            Assert.IsFalse(grid.TryMove(-1));
            CollectionAssert.AreEqual(left, grid.PreviewCells);
            for (int i = 0; i < 20; i++) grid.TryMove(1);
            Assert.AreEqual(9, grid.PreviewCells.Max(p => p.x));
            var right = grid.PreviewCells;
            Assert.IsFalse(grid.TryMove(1));
            CollectionAssert.AreEqual(right, grid.PreviewCells);
        }

        [Test] public void InitialTopRotationAndRightWallRotationUseSmallLegalKicks()
        {
            var grid = new TetrominoGrid(10, 12);
            Assert.IsTrue(grid.TryRotate(), "The horizontal I must be rotatable at its initial top preview.");
            Assert.AreEqual(1, grid.Rotation);
            Assert.AreEqual(1, grid.PreviewCells.Select(p => p.x).Distinct().Count());
            Assert.IsTrue(grid.PreviewCells.All(p => p.y >= 0 && p.y < grid.Rows));
            for (int i = 0; i < 20; i++) grid.TryMove(1);
            Assert.AreEqual(9, grid.PreviewCells.Max(p => p.x));
            Assert.IsTrue(grid.TryRotate());
            Assert.AreEqual(2, grid.Rotation);
            Assert.AreEqual(9, grid.PreviewCells.Max(p => p.x));
            Assert.AreEqual(4, grid.PreviewCells.Select(p => p.x).Distinct().Count());
        }

        [Test] public void ObstructedRotationKeepsTheOriginalPieceAndOrientation()
        {
            HashSet<Vector2Int> allowed = null;
            var grid = new TetrominoGrid(10, 12, cells => allowed == null || cells.All(allowed.Contains));
            allowed = new HashSet<Vector2Int>(grid.PreviewCells);
            var before = grid.PreviewCells;
            Assert.IsFalse(grid.TryRotate());
            Assert.AreEqual(0, grid.Rotation);
            CollectionAssert.AreEqual(before, grid.PreviewCells);
            Assert.IsTrue(grid.HasActivePiece);
        }

        [Test] public void LandedPiecesStackWithoutOverwritingCellsAndNextPieceNeedsAnotherDrop()
        {
            var grid = new TetrominoGrid(10, 12);
            Land(grid);
            Assert.AreEqual(4, grid.LockedCellCount);
            for (int x = 3; x < 7; x++) Assert.AreEqual(0, grid.CellAt(x, 0));
            Assert.IsTrue(grid.HasActivePiece);
            Assert.AreEqual(TetrominoStep.Idle, grid.StepDown());
            Land(grid);
            Assert.AreEqual(8, grid.LockedCellCount);
            for (int x = 3; x < 7; x++) Assert.AreEqual(0, grid.CellAt(x, 1));
        }

        [Test] public void AuthoredObstacleSupportsThePieceAndThinObstacleTravelIsAlsoRejected()
        {
            var grid = new TetrominoGrid(10, 8, cells => cells.All(p => p.y != 1));
            Land(grid);
            Assert.AreEqual(4, grid.LockedCellCount);
            for (int x = 3; x < 7; x++) { Assert.AreEqual(0, grid.CellAt(x, 2)); Assert.AreEqual(-1, grid.CellAt(x, 0)); }

            var swept = new TetrominoGrid(10, 8, null, (from, to) => to.All(p => p.y >= 3));
            Land(swept);
            for (int x = 3; x < 7; x++) Assert.AreEqual(0, swept.CellAt(x, 3));
        }

        [Test] public void NewObstacleInsideAFallingPieceBlocksSafelyWithoutLockingIntersectingCells()
        {
            bool blocked = false;
            var grid = new TetrominoGrid(10, 12, cells => !blocked);
            Assert.IsTrue(grid.TryDrop());
            blocked = true;
            Assert.AreEqual(TetrominoStep.Blocked, grid.StepDown());
            Assert.IsFalse(grid.IsFalling);
            Assert.IsTrue(grid.IsBlocked);
            Assert.IsFalse(grid.HasActivePiece);
            Assert.AreEqual(0, grid.LockedCellCount);
            blocked = false;
            Assert.IsTrue(grid.TryDrop());
        }

        [Test] public void FullBoardRejectsTheNextDropAndResetRecoversWithoutAutomaticFalling()
        {
            var grid = new TetrominoGrid(4, 4);
            for (int i = 0; i < 4; i++) Land(grid);
            Assert.AreEqual(16, grid.LockedCellCount);
            Assert.IsTrue(grid.IsBlocked);
            Assert.IsFalse(grid.HasActivePiece);
            Assert.IsFalse(grid.TryDrop());
            Assert.AreEqual(TetrominoStep.Idle, grid.StepDown());
            grid.Reset();
            Assert.AreEqual(0, grid.LockedCellCount);
            Assert.IsTrue(grid.HasActivePiece);
            Assert.IsFalse(grid.IsBlocked);
            Assert.IsFalse(grid.IsFalling);
            Assert.AreEqual(0, grid.SelectedIndex);
        }

        [Test] public void PuzzleDefaultKeepsFullRowsWhileOptionalRowClearingRemovesThem()
        {
            var puzzle = new TetrominoGrid(4, 4);
            Land(puzzle);
            Assert.AreEqual(4, puzzle.LockedCellCount);
            var classic = new TetrominoGrid(4, 4) { ClearFullRows = true };
            Land(classic);
            Assert.AreEqual(0, classic.LockedCellCount);
            Assert.IsTrue(classic.HasActivePiece);
        }

        [Test] public void OptionalClearRemovesTwoAdjacentFullRowsInOneLock()
        {
            var grid = new TetrominoGrid(4, 6) { ClearFullRows = true };
            Assert.IsTrue(grid.TryCyclePiece()); // O, positioned across the centre two columns.
            Assert.IsTrue(grid.TryMove(-1));
            Land(grid);
            Assert.AreEqual(4, grid.LockedCellCount);
            Assert.IsTrue(grid.TryMove(1));
            Land(grid);
            Assert.AreEqual(0, grid.LockedCellCount);
            Assert.IsTrue(grid.HasActivePiece);
        }
    }
}
