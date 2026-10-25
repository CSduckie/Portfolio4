using UnityEngine;

namespace MirrorOfLife
{
    public static class TetrominoShape
    {
        public const int Count = 7;
        private static readonly string[] names = { "I", "O", "T", "S", "Z", "J", "L" };
        private static readonly Vector2Int[][] shapes =
        {
            new[] { new Vector2Int(0,1), new Vector2Int(1,1), new Vector2Int(2,1), new Vector2Int(3,1) },
            new[] { new Vector2Int(1,1), new Vector2Int(2,1), new Vector2Int(1,2), new Vector2Int(2,2) },
            new[] { new Vector2Int(0,1), new Vector2Int(1,1), new Vector2Int(2,1), new Vector2Int(1,2) },
            new[] { new Vector2Int(0,1), new Vector2Int(1,1), new Vector2Int(1,2), new Vector2Int(2,2) },
            new[] { new Vector2Int(1,1), new Vector2Int(2,1), new Vector2Int(0,2), new Vector2Int(1,2) },
            new[] { new Vector2Int(0,2), new Vector2Int(0,1), new Vector2Int(1,1), new Vector2Int(2,1) },
            new[] { new Vector2Int(2,2), new Vector2Int(0,1), new Vector2Int(1,1), new Vector2Int(2,1) }
        };

        public static int Normalize(int index) { return ((index % Count) + Count) % Count; }
        public static string Name(int index) { return names[Normalize(index)]; }
        public static Vector2Int[] Cells(int index, int rotation)
        {
            index = Normalize(index);
            var cells = (Vector2Int[])shapes[index].Clone();
            if (index == 1) return cells; // The square's footprint never changes.
            int turns = ((rotation % 4) + 4) % 4;
            int pivotSum = index == 0 ? 3 : 2;
            for (int turn = 0; turn < turns; turn++)
                for (int i = 0; i < cells.Length; i++) cells[i] = new Vector2Int(cells[i].y, pivotSum - cells[i].x);
            return cells;
        }
    }
}
