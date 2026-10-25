using System;
using UnityEngine;

namespace MirrorOfLife
{
    public enum TetrominoStep { Idle, Moved, Locked, Blocked }

    // Grid rules do not depend on scene objects, physics, input, or the frame clock.
    public sealed class TetrominoGrid
    {
        private readonly int[,] cells;
        private readonly Func<Vector2Int[], bool> externalPlacement;
        private readonly Func<Vector2Int[], Vector2Int[], bool> externalTravel;
        private static readonly Vector2Int[] kicks =
        {
            Vector2Int.zero, Vector2Int.left, Vector2Int.right,
            Vector2Int.left * 2, Vector2Int.right * 2,
            Vector2Int.down, Vector2Int.down * 2, Vector2Int.up, Vector2Int.up * 2
        };
        public int Columns { get; private set; }
        public int Rows { get; private set; }
        public int SelectedIndex { get; private set; }
        public int Rotation { get; private set; }
        public Vector2Int Position { get; private set; }
        public bool IsFalling { get; private set; }
        public bool IsBlocked { get; private set; }
        public bool HasActivePiece { get { return !IsBlocked; } }
        public int LockedCellCount { get; private set; }
        public int Version { get; private set; }
        public bool ClearFullRows { get; set; }
        public Vector2Int[] PreviewCells { get { return At(Position, Rotation); } }

        public TetrominoGrid(int columns, int rows, Func<Vector2Int[], bool> placement = null,
            Func<Vector2Int[], Vector2Int[], bool> travel = null)
        {
            Columns = Mathf.Max(4, columns); Rows = Mathf.Max(4, rows);
            cells = new int[Columns, Rows]; externalPlacement = placement; externalTravel = travel;
            Reset();
        }
        public int CellAt(int x, int y) { return x >= 0 && x < Columns && y >= 0 && y < Rows ? cells[x, y] : -1; }
        private Vector2Int[] At(Vector2Int position, int rotation)
        {
            var result = TetrominoShape.Cells(SelectedIndex, rotation);
            for (int i = 0; i < result.Length; i++) result[i] += position;
            return result;
        }
        public bool CanOccupy(Vector2Int[] candidate)
        {
            foreach (var p in candidate)
                if (p.x < 0 || p.x >= Columns || p.y < 0 || p.y >= Rows || cells[p.x, p.y] >= 0) return false;
            return externalPlacement == null || externalPlacement(candidate);
        }
        public void RefreshActive() { IsBlocked = !CanOccupy(PreviewCells); }
        private void Spawn()
        {
            Rotation = 0; IsFalling = false;
            var shape = TetrominoShape.Cells(SelectedIndex, 0);
            int minX = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (var p in shape) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); maxY = Mathf.Max(maxY, p.y); }
            Position = new Vector2Int((Columns - (maxX - minX + 1)) / 2 - minX, Rows - 1 - maxY);
            RefreshActive();
        }
        // A blocked preview remains selectable and movable; no occupied cells are overwritten.
        public bool TryCyclePiece()
        {
            if (IsFalling) return false;
            SelectedIndex = (SelectedIndex + 1) % TetrominoShape.Count; Spawn(); return true;
        }
        public bool TryMove(int direction)
        {
            if (direction == 0) return false;
            Vector2Int next = Position + Vector2Int.right * (direction < 0 ? -1 : 1);
            var candidate = At(next, Rotation);
            if (!CanOccupy(candidate)) { RefreshActive(); return false; }
            if (!IsBlocked && externalTravel != null && !externalTravel(PreviewCells, candidate)) return false;
            Position = next; IsBlocked = false; return true;
        }
        public bool TryRotate()
        {
            int next = (Rotation + 1) % 4;
            foreach (var kick in kicks)
            {
                if (!CanOccupy(At(Position + kick, next))) continue;
                Position += kick; Rotation = next; IsBlocked = false; return true;
            }
            RefreshActive(); return false;
        }
        public bool TryDrop()
        {
            if (IsFalling) return false;
            RefreshActive();
            if (IsBlocked) return false;
            IsFalling = true; return true;
        }
        public TetrominoStep StepDown()
        {
            if (!IsFalling) return TetrominoStep.Idle;
            RefreshActive();
            if (IsBlocked) { IsFalling = false; return TetrominoStep.Blocked; }
            var current = PreviewCells;
            var candidate = At(Position + Vector2Int.down, Rotation);
            if (CanOccupy(candidate) && (externalTravel == null || externalTravel(current, candidate)))
            { Position += Vector2Int.down; return TetrominoStep.Moved; }
            foreach (var p in current) { cells[p.x, p.y] = SelectedIndex; LockedCellCount++; }
            if (ClearFullRows) RemoveFullRows();
            Version++; Spawn(); return TetrominoStep.Locked;
        }
        private void RemoveFullRows()
        {
            for (int y = 0; y < Rows; y++)
            {
                bool full = true;
                for (int x = 0; x < Columns; x++) if (cells[x, y] < 0) { full = false; break; }
                if (!full) continue;
                for (int moveY = y; moveY < Rows - 1; moveY++)
                    for (int x = 0; x < Columns; x++) cells[x, moveY] = cells[x, moveY + 1];
                for (int x = 0; x < Columns; x++) cells[x, Rows - 1] = -1;
                LockedCellCount -= Columns; y--;
            }
        }
        public void Reset()
        {
            for (int y = 0; y < Rows; y++) for (int x = 0; x < Columns; x++) cells[x, y] = -1;
            LockedCellCount = 0; SelectedIndex = 0; Version++; Spawn();
        }
    }
}
